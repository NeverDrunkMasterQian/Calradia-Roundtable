using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;                                    // 取名要走反射（Campaign.NameGenerator 是 internal）
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;                     // ChangeOwnerOfSettlementAction / DestroyClanAction
using TaleWorlds.CampaignSystem.CharacterDevelopment;        // DefaultTraits（显式补五特质）
using TaleWorlds.CampaignSystem.ComponentInterfaces;         // ClanTierModel（Tier=2 用原生常数）
using TaleWorlds.CampaignSystem.Extensions;                  // MBEquipmentRosterExtensions（GetBattleEquipments/GetCivilianEquipments）
using TaleWorlds.CampaignSystem.Party;                        // MobileParty.NavigationType（建队落点按陆上选点）
using TaleWorlds.CampaignSystem.Party.PartyComponents;        // LordPartyComponent（⑮ 族长独立化：建领主队伍）
using TaleWorlds.CampaignSystem.Settlements;                 // Settlement
using TaleWorlds.Core;                                       // Banner / Occupation
using TaleWorlds.Library;                                    // MBReadOnlyList<T>（文化旗帜图标池）
using TaleWorlds.Localization;                               // TextObject（族名）
using TaleWorlds.ObjectSystem;                               // MBObjectManager（取定制模板）
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 立族核心（**纯逻辑：禁持状态、禁依赖 UI**，与 <see cref="ClanMeetingEngine"/> / <see cref="RoundtableEngine"/> 同规）。
    ///
    /// 变更案《两级会议体系》§3.5 把立族拆成**两次会**，本类按批次分两段落地：
    ///   · **P3a（本批）**：**动议链**的判据与取人 —— 王国级准入 <see cref="ShouldAiPropose"/>、
    ///     家族级准入 <see cref="ShouldClanFoundAsSource"/>、候选遴选 <see cref="CollectCandidates"/>、
    ///     家族内挑夫妻 <see cref="PickCouple"/>、随迁集合 <see cref="BuildMigrateSet"/>。
    ///   · **P3b（未开工）**：<c>Found()</c> 统一装配序列（迁移成员 / 注入定制 NPC / Tier 2 / 封地划拨 / **整段回滚**）。
    ///
    /// ⚠️ **本类在 P3a 阶段不产生任何游戏对象**：它只回答"该不该提"与"带谁走"，
    /// **真正建族是 P3b 的事**（红线 8「只加权不代行」）。
    ///
    /// 取数口径全部照《立族稿》§4.3.1 / §4.9 / §4.10，**不发明新口径**。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        // ══════════════════════════════════════════════════════════════════
        //  §4.10 B · AI 提议阈值（**默认命名常量**；MCM 仍只暴露总开关，保持暴露面最小）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>「国家够大」门槛：封地数 ≥ 此值即满足**规模**维（§4.10 B）。</summary>
        private const int AiProposeFiefGate = 4;

        /// <summary>「战局激烈」门槛之一：同时交战王国数 ≥ 此值（§4.10 B）。</summary>
        private const int AiProposeWarCountGate = 2;

        /// <summary>「战局激烈」门槛之二：<see cref="KingdomState.WarFatigue"/> ≥ 此值（量程 0–100，§4.10 B）。</summary>
        private const float AiProposeFatigueGate = 40f;

        /// <summary>
        /// **主家的资金支援**（用户 2026-09-21 口径，暂定 **5 万第纳尔**）。
        ///
        /// 由来：立族的封地**恒由君主自有封地划拨**（<c>FiefCouncilUI.CandidateSettlements</c> 只给
        /// `OwnerClan == kingdom.RulingClan` 的城镇 / 城堡）⇒ **主家不付出领地**。封臣身份下又允许
        /// "不满足封地条件也申请分家"（封地由君主决定给不给、给哪块）⇒ 若不加约束就是"**空手分家**"。
        /// 故用户拍板：**主家的代价落在资金上**——主家族长**转给**新家族族长一笔立族启动金。
        ///
        /// ⚠️ 与 <see cref="AiProposeFiefGate"/> 同规：**默认命名常量，不进 MCM**（暴露面最小）。
        /// </summary>
        public const int SourceSupportGold = 50000;

        /// <summary>
        /// **地轨门槛**（**双轨制 · 2026-09-21**）：主家的城镇 / 城堡数 ≥ 本值，才"**拿得出一块地**"
        /// 给新家族（拆出一块后主家仍留 ≥ 2 —— §4.9 C-1"必须给原家族留一块"的**加强口径**）。
        ///
        /// ⚠️ 与 <see cref="ShouldClanFoundAsSource"/> 里的"封地 ≥ 2"**不是同一件事**：
        /// 那是"够不够格分家"（家族别立成无地家族），这是"能不能**真的拿出**一块地"。
        /// **两条并存**：封地 = 2 的家族照样能分家，但只走**钱轨**。
        /// </summary>
        public const int SourceOfferFiefMinFiefs = 3;

        /// <summary>
        /// **受理时限**（**2026-09-25 二次订正 · 用户裁决**）：动议提出后满本天数，**AI 君主即裁决**
        /// （批准 / 否决），**不再等"御前会议窗口"**。
        ///
        /// 由来：原设计把"受理"绑在会议窗口上（红线 7：立族只搭会议的顺风车），但实机证明
        /// **会议节奏与动议完全脱节**——和平期兜底会议间隔 **84 天**（`84 × PeaceCouncilIntervalYears`），
        /// 战时也只在"新开战线 / 目标失效 / 大远征到期"才开会 ⇒ 封臣提的动议**要么等到过期、
        /// 要么等上几个月**（实测：用户 14:47 提，诺德上次开会 14:26，而下次可能很远）。
        /// 用户 2026-09-25 裁决：**改为"提出后 3 天审批"**。
        ///
        /// ⚠️ **红线 7 由此"修订"而非"被无视"**，修订后的口径是：
        ///   · **AI 提议**：仍然**只在会议窗口**产出（<see cref="ProduceAiPropose"/>）——不新增开会理由；
        ///   · **受理（裁决 ＋ 执行）**：**每日**按本时限结算（`RoundtableBehavior.OnDailyTick`）。
        /// 即：**"开会"决定要不要提；"提了之后多久给答复"与会议解耦**。
        /// </summary>
        public const int MotionApprovalDelayDays = 3;

        /// <summary>
        /// **动议时效**（2026-09-25 订正）：提出后超过本天数仍**未被裁决** ⇒ **超时作废**。
        ///
        /// ⚠️ 在"提出后 3 天即裁"（<see cref="MotionApprovalDelayDays"/>）之下，本条已**退化为兜底**：
        /// 只对"排不上队"（<see cref="MaxMotionsPerSweep"/> 上限挤压）或**裁决不了**的动议生效。
        /// 保留它是因为"没人裁的动议"必须有个终点，不该无限期挂在待批里。
        /// 作废后族中可随时重提（不设冷却，同 §3.5）。
        /// </summary>
        private const int MotionExpiryDays = 10;

        /// <summary>
        /// **每次受理每国的裁决上限**（2026-09-25 订正）：一次受理最多裁决并执行这么多条动议。
        ///
        /// 口径来自用户裁决（2026-09-25）：**2 条**。防的是"积压一次性爆发"——若一次把
        /// 几百条存量全批下去，世界上会凭空冒出几百个家族。
        /// ⚠️ 受理现为**每日**跑，故上限口径是"**每国每日** 2 条"（**不是**"每场会议"）。
        /// </summary>
        private const int MaxMotionsPerSweep = 2;

        /// <summary>
        /// **君主划地后必须自留的封地数**（2026-09-25 订正）：钱轨下君主从自己名下划地，
        /// 划完至少还要留这么多块——否则"为了给别人立族，把自己变成无地家族"，
        /// 与 §4.9 C-1（必须给原家族留一块）的立意正好相反。
        /// ⚠️ 划不出 ⇒ 动议**否决**，不再记"已批准（封地未定，待执行时补选）"——执行侧没有"补选"这一步。
        /// </summary>
        private const int RulerFiefKeepMin = 1;

        /// <summary>
        /// AI 准入判据的**求值结果**——把"算过什么值"一并带出来。
        ///
        /// 为什么不让判据只返回 `bool`（**红线 4：日志必须打印真正算出的数**）：
        /// 验收要求 `grep "立族·AI 提议"` 能看见 `Fiefs=N / warCount=N / WarFatigue=N.N` 这三项
        /// **真正命中的判据值**，并标明命中的是**规模**还是**战局**维（§6.3）。只回 bool 就只能编数字。
        /// </summary>
        public struct AiProposeVerdict
        {
            /// <summary>最终裁决：是否提议立族。</summary>
            public bool ShouldPropose;

            /// <summary>是否命中**规模**维（疆域够宽 ⇒ 有**余粮**分得出封地）。</summary>
            public bool ByScale;

            /// <summary>是否命中**战局**维（吃紧 ⇒ 想多要一支能立即开战的家族）。</summary>
            public bool ByWar;

            // —— 下列三项是**实测值**，用于留痕（不参与任何再计算）——
            public int Fiefs;
            public int WarCount;
            public float WarFatigue;

            /// <summary>没有合规候选家族时的否决原因（非空即"判据过了但没人可分"）。</summary>
            public bool NoCandidate;

            /// <summary>命中维的可读标注（日志与界面共用）。</summary>
            public string HitDimension =>
                ByScale && ByWar ? "规模+战局" : ByScale ? "规模" : ByWar ? "战局" : "无";
        }

        /// <summary>
        /// **王国级准入**：AI 是否该把"立族"摆上桌（《立族稿》§4.10 B）。
        ///
        /// 触发 = 「规模」**OR**「战局」：
        ///   · 规模 = 资源前提——疆域够宽，才有余粮分得出封地（§4.9）；
        ///   · 战局 = 动机——吃紧才想多要一支能立即开战的家族（§4.8：新家族恒有 ≥ 3 名成年定制 NPC）。
        ///
        /// ⚠️ **前置：须有合规候选**（§4.10 B 末条）——判据过了但一家都挑不出，就不该提。
        ///
        /// ⚠️ **本方法只决定"议题是否摆上桌"，不代 AI 决策、不伪造输入**（红线 7 / 8）。
        /// </summary>
        public static AiProposeVerdict EvaluateAiPropose(Kingdom kingdom)
        {
            var v = new AiProposeVerdict();
            if (kingdom == null) return v;

            var state = RoundtableEngine.GetState(kingdom);
            v.Fiefs = kingdom.Fiefs?.Count ?? 0;
            v.WarCount = CountEnemyKingdoms(kingdom);
            v.WarFatigue = state?.WarFatigue ?? 0f;

            v.ByScale = v.Fiefs >= AiProposeFiefGate;
            v.ByWar = v.WarCount >= AiProposeWarCountGate || v.WarFatigue >= AiProposeFatigueGate;

            // 前置：候选池不能是空的（"判据过了但没人可分"是另一种否决，须与"判据没过"区分留痕）
            v.NoCandidate = CollectCandidates(kingdom).Count == 0;

            v.ShouldPropose = (v.ByScale || v.ByWar) && !v.NoCandidate;
            return v;
        }

        /// <summary>
        /// 交战王国数——与 <c>StateManager</c> 的既有算法同口径（"排除自己 + <see cref="Kingdom.IsAtWarWith"/> 计数"）。
        /// 自带一份是因为原实现是局部用法，而本判据需要独立取数口（**不改既有代码**）。
        /// </summary>
        private static int CountEnemyKingdoms(Kingdom kingdom)
        {
            if (kingdom == null) return 0;
            int n = 0;
            foreach (var k in Kingdom.All)
                if (k != null && k != kingdom && kingdom.IsAtWarWith(k)) n++;
            return n;
        }

        /// <summary>
        /// **家族级准入**（《两级体系》§3.6）：AI 家族**是否够格分家**——纯逻辑，无 UI。
        ///
        /// 口径 = "能满足 §4.3.1 A 的取人条件" ＋ "封地 ≥ 2"（§4.9 C-1：**必须给原家族留一块**，
        /// 否则原家族立成**无地家族**，会引出新的政治问题）＋ **"拿得出代价"**。
        ///
        /// **代价 = 双轨（2026-09-21 订正）**：**出地**（<see cref="SourceCanOfferFief"/>：自家封地 ≥
        /// <see cref="SourceOfferFiefMinFiefs"/>）**或** **出钱**（<see cref="SourceCanAffordSupport"/>：
        /// 族长金库 ≥ <see cref="SourceSupportGold"/>）。
        /// ⚠️ **两条轨都不通 ⇒ 不许立族**——否则会产出一条注定批不了的空转动议。
        /// </summary>
        public static bool ShouldClanFoundAsSource(Clan clan)
        {
            if (clan == null) return false;
            if ((clan.Fiefs?.Count() ?? 0) < 2) return false;
            // **2026-09-30（用户口径）**：**同一家族内至少要有两个完整家庭**才可走立族动议
            //（＝分家后源家族至少还留一户夫妻）；**玩家自己的家族除外**——玩家是自愿分家，允许掏空。
            // 目的：根绝"新立族的家族（领袖是生成 NPC）被再次分家 ⇒ 族内最后只剩生成 NPC"的连锁。
            if (clan != Clan.PlayerClan && CountIntactFamilies(clan) < 2) return false;
            // 2026-09-21 双轨：能出地**或**能出钱，有一条通即可。
            if (!SourceCanOfferFief(clan) && !SourceCanAffordSupport(clan)) return false;
            return PickCouple(clan, out _, out _);
        }

        /// <summary>
        /// **主家是否付得起资金支援**（《立族稿》§4.9 · 2026-09-21 口径：主家须给新家族资金支援）。
        ///
        /// 与 <see cref="ResolutionCost.CanAfford"/> 同一条理由：**代价必须是约束，不是装饰**——
        /// 扣费若只被 clamp 到 0，提案照样成立，"代价"就成了一句空话。付不起 ⇒ 不许立族。
        /// ⚠️ 判据取**族长的个人金库**：扣费只能走 `Hero.ChangeHeroGold`（`Clan.Gold` 只读）。
        /// </summary>
        public static bool SourceCanAffordSupport(Clan source)
            => source?.Leader != null && source.Leader.Gold >= SourceSupportGold;

        /// <summary>主家可动用资金（**仅用于日志留痕**；判据口径见 <see cref="SourceCanAffordSupport"/>）。</summary>
        public static int SourceWealth(Clan source) => source?.Leader?.Gold ?? 0;

        /// <summary>
        /// **主家能不能"拿出一块自家封地"**（**双轨制 · 2026-09-21**）——**地轨**的资格判据。
        ///
        /// 门槛 = <see cref="SourceOfferFiefMinFiefs"/>（**3**）。拿不出 ⇒ 该主家只能走**钱轨**。
        /// ⚠️ 判据只看"**拿得出**"，不看"愿不愿"——愿不愿由家族会议选地表达
        /// （`ClanMotionRecord.OfferedSettlementId`），准不准由君主定（同记录的 `CostPaidInGold`）。
        /// </summary>
        public static bool SourceCanOfferFief(Clan source)
            => SourceOwnFiefs(source).Count >= SourceOfferFiefMinFiefs;

        /// <summary>
        /// 主家自家的**城镇 / 城堡**列表（地轨选地的候选池）。
        /// 按 `StringId` **稳定排序** ⇒ 同一存档两次求值结果一致（否则动议内容会飘，存档往返对不上）。
        /// </summary>
        public static List<Settlement> SourceOwnFiefs(Clan source)
        {
            var list = new List<Settlement>();
            if (source?.Fiefs == null) return list;
            // ⚠️ `Clan.Fiefs` 的元素类型是 **`Town`**（含城市与城堡），不是 `Settlement`——
            //    要的是 `Town.Settlement` 这层壳（与 `FiefAuctionEngine` 第 400 行同口径）。
            foreach (var fief in source.Fiefs)
            {
                var s = fief?.Settlement;
                if (s != null && (s.IsTown || s.IsCastle)) list.Add(s);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.StringId, b.StringId));
            return list;
        }

        /// <summary>
        /// **候选遴选**（§4.3.1 A 第 1 级）：家族级排序 —— 有战功按军功排，无战功回落影响力，
        /// 与 <c>FiefAuctionEngine.RankContributors</c> **逐字同口径**（复用 <see cref="WarMeritTracker.RankMeritClans"/>，不另造）。
        ///
        /// ⚠️ **口径须知**：军功账本的 key 是 `settlementId → clanId`、**无 hero 粒度**，
        /// 且跨据点汇总出的是"**各城最近一场之和**"、**不是生涯总战功**（§4.3）。
        /// ⚠️ 另一处既有取舍：`RankMeritClans` 现按 `Take(5)` 截断（与既有榜同口径）——
        /// 对"分家"这一用途足够（一国不会有更多的大族同时够格），故**本批不动它**（留档备查）。
        /// </summary>
        public static List<Clan> CollectCandidates(Kingdom kingdom)
        {
            var result = new List<Clan>();
            if (kingdom == null) return result;

            var ranked = WarMeritTracker.RankMeritClans(kingdom);
            var pool = new List<Clan>();
            foreach (var id in ranked)
            {
                var c = FindClan(kingdom, id);
                if (c != null) pool.Add(c);
            }

            // 排序表里没有的家族（一例战功都查不到、影响力又排不进前列）也纳入扫描——
            // 判据是"够不够格"，不是"排不排得进榜"；排序只决定顺序，不该决定资格。
            foreach (var c in kingdom.Clans)
                if (c != null && !pool.Contains(c)) pool.Add(c);

            foreach (var c in pool)
                if (ShouldClanFoundAsSource(c)) result.Add(c);

            return result;
        }

        /// <summary>按 StringId 在王国里找家族（不遍历全库 `Clan.All`，避免捞到别国同名者）。</summary>
        private static Clan FindClan(Kingdom kingdom, string clanId)
        {
            if (kingdom == null || string.IsNullOrEmpty(clanId)) return null;
            foreach (var c in kingdom.Clans)
                if (c != null && c.StringId == clanId) return c;
            return null;
        }

        /// <summary>
        /// **家族内取"一对夫妻"**（§4.3.1 A 第 2 级 + 共同随迁集合）——口径就是"分出去的是一对夫妻"。
        ///
        /// 硬约束（缺一不可，全部来自 §4.3.1 / §九 风险 11 / 14）：
        ///   · `h != clan.Leader`——**挑走领袖会让原家族无主**；
        ///   · `!h.IsChild`——成年；
        ///   · `h.PartyBelongedTo?.Army == null`——其部队**不在军团中**，避免军团成分跨家族撕裂；
        ///   · **有同族配偶**（`Spouse != null && Spouse.Clan == clan`）——外族配偶是联姻的另一家，不动。
        ///
        /// ⚠️ 取数用 `AliveLords` 而**不是** `Clan.Heroes`：后者的 `_heroesCache` 里同伴也会加人
        /// （`OnCompanionAdded`），会把同伴误当家族成员（§4.3.1 A 的显式告诫）。
        ///
        /// ⚠️⚠️ **2026-09-26 三条硬判据（用户裁决，同日三次追加）**：
        ///   · **涉及族长的家庭整户不可分**：上面只排除了"**被挑中的那一位**是族长"，
        ///     却漏了"**配偶是族长**"——而 `BuildMigrateSet` 会把"本人 ＋ 配偶 ＋ 子女"**整户**带走
        ///     ⇒ 族长的配偶一旦被挑中，**族长本人就被一起迁走**。
        ///     实证（09-25 15:19 `拉西律斯`）：提议"夫妻 阿林匹娅 × 约戎"，而 **约戎 正是源家族
        ///     `列奥尼帕得斯` 的族长**；当日 16:33 的自愈日志显示 `约戎` 已属 `拉西律斯` ⇒ 源家族当场
        ///     失去族长（`Clan.Leader` 仍指向他、人已在他族 = 悬空；其后为空则是"残壳"，
        ///     而 `Clan.Leader == null` 正是让原版 `OnClanChangedKingdom` 必崩的那颗地雷）。
        ///   · **新族长取家庭内的男性角色**（用户原话："以家庭内的男性角色为新家族族长，这样逻辑才通顺"）：
        ///     旧实现按"等级最高"挑 `best` 并把 `best` 当 `husband` ⇒ 挑中女性时会出现
        ///     "**女主当家、源家族族长当配偶被带走**"的错位。现要求 `best` **必须是男性**，
        ///     `migrated[0]`（= `best`）即新族长，配偶与子女随迁。
        ///   · **本户迁走后源家族至少还得剩一个完整家庭**（用户原话："分家以后源家族**至少要保留一个
        ///     完整家庭**，如果不能满足的话**不能提起动议**"）⇒ 见 <see cref="CountIntactFamilies"/>。
        ///     这条是"分家的下限"：**宁可这个家族本次不分家，也不许把它掏成没有家庭可言的残壳**
        ///     （只剩族长一个光杆、或只剩孩子 —— 那正是"莫名被灭族"的温床）。
        /// </summary>
        public static bool PickCouple(Clan clan, out Hero husband, out Hero wife)
        {
            husband = null;
            wife = null;
            if (clan == null) return false;

            Hero best = null;
            foreach (var h in clan.AliveLords)
            {
                if (h == null || h == clan.Leader) continue;   // 硬约束：不得迁走领袖
                if (h.IsChild) continue;                       // 成年
                if (h.IsFemale) continue;                      // 2026-09-26：新族长取家庭内**男性**（见上）
                if (h.PartyBelongedTo?.Army != null) continue; // 部队不在军团中
                if (h.Spouse == null || h.Spouse.Clan != clan) continue;  // 必须"有同族配偶"
                if (h.Spouse == clan.Leader) continue;         // 2026-09-26：配偶是族长 ⇒ **整户不可分**（见上）
                if (h.Spouse.IsChild) continue;

                // 2026-09-26 第三条硬判据：**本户整户迁走后，源家族必须还剩 ≥1 个完整家庭**。
                // 逐候选判定（不同候选带走的户不同）⇒ 不满足就跳过这一户、看下一户；
                // 全部候选都不满足 ⇒ 返回 false ⇒ AI 不提这条动议 / 界面显示"不可立族"。
                if (CountIntactFamilies(clan, new HashSet<Hero>(BuildMigrateSet(h, clan))) < 1) continue;

                if (best == null || h.Level > best.Level) best = h;       // 同条件按等级降序
            }

            if (best == null) return false;
            husband = best;
            wife = best.Spouse;
            return true;
        }

        /// <summary>
        /// **源家族"完整家庭"计数**（**2026-09-26 用户裁决**）——
        /// 「分家以后源家族**至少要保留一个完整家庭**，如果不能满足的话**不能提起动议**」。
        ///
        /// 口径：**完整家庭 = 同族夫妻**（`h.Spouse != null && h.Spouse.Clan == clan`，双方都在
        /// `AliveLords` 里）。凡是"有任一成员被本次随迁带走"的家庭**一律不计**——
        /// 只迁走一半同样叫拆散，也不完整。
        /// ⚠️ 只看夫妻、**不数子女**：子女随户走（`BuildMigrateSet` 整户迁），
        ///    若把子女也当"户"，就会出现"留下一个只剩孩子的残户也算数"的误判。
        /// ⚠️ **只做判据、不改数据**：本方法纯读（`AliveLords` ＋ `Spouse`），可在提议、界面提示、
        ///    执行前复查等任意位置调用。
        /// </summary>
        /// <param name="clan">源家族。</param>
        /// <param name="leaving">本次分家要迁走的人；`null` = 只数"现在有几户"（不扣减）。</param>
        public static int CountIntactFamilies(Clan clan, ICollection<Hero> leaving = null)
        {
            if (clan?.AliveLords == null) return 0;

            int count = 0;
            var seen = new HashSet<Hero>();
            foreach (var h in clan.AliveLords)
            {
                if (h == null || seen.Contains(h)) continue;
                var spouse = h.Spouse;
                if (spouse == null || spouse.Clan != clan) continue;   // 外族配偶不算"本族一户"
                seen.Add(h);
                seen.Add(spouse);
                if (leaving != null && (leaving.Contains(h) || leaving.Contains(spouse)))
                    continue;                                          // 这一户会被整户迁走 ⇒ 不计
                count++;
            }
            return count;
        }

        /// <summary>
        /// **随迁集合**（§4.3.1 共同条）：主候选本人 ＋ 同族配偶 ＋ 同族的子女（**成年与未成年一律随迁**）。
        ///
        /// ⚠️ **两条排除条件**：
        ///   ① `Clan == 原家族`——Bannerlord 里外嫁 / 入赘会改家族归属，故"已成年的子女若已外嫁"的
        ///      `Clan` 已非原家族、**天然被这条排除**，无需另写分支（正是口径四的本意）；
        ///   ② **`h != sourceClan.Leader`（2026-09-26 新增 · 硬闸）**——**族长永不随迁**，
        ///      哪怕被别的路径带进候选集。这是"整户不可分"之外的第二道保险：
        ///      第一道在 <see cref="PickCouple"/>（选家庭时就避开涉及族长的家庭），这一道保证**任何调用方**
        ///      都带不走族长。
        ///      ⚠️ 缺了它的后果（实证）：源家族当场失去族长 ⇒ `Clan.Leader` 悬空 / 为空 ⇒ 轻则家族被
        ///      原版判为待清理（百科上"莫名被灭族"、成员"已失踪"），重则触发原版
        ///      `OnClanChangedKingdom` 的空首领 NRE（见 `ClanChangedKingdomNullGuardPatch`）。
        ///
        /// B 路径（玩家指定同伴）走**同一份逻辑**，不写第二套——两道排除对它同样生效。
        /// </summary>
        public static List<Hero> BuildMigrateSet(Hero main, Clan sourceClan)
        {
            var set = new List<Hero>();
            if (main == null || sourceClan == null) return set;

            void Add(Hero h)
            {
                if (h == null || !h.IsAlive || h.Clan != sourceClan) return;
                if (h == sourceClan.Leader) return;             // 2026-09-26 硬闸：族长永不随迁
                if (!set.Contains(h)) set.Add(h);
            }

            Add(main);
            Add(main.Spouse);                 // 仅当同族——Add 里已用 `Clan == sourceClan` 兜住

            foreach (var c in main.Children) Add(c);
            if (main.Spouse != null)
                foreach (var c in main.Spouse.Children) Add(c);

            return set;
        }

        /// <summary>
        /// 玩家提议路径的取人（§4.3.1 B）：把玩家**指定的同伴**展开成随迁集合。
        /// 同伴通常无家族、无配偶子女，故结果一般就是他们本人；
        /// 若其中有人**已有同族配偶 / 子女**，用 <see cref="BuildMigrateSet"/> 一并带走（同一份逻辑）。
        /// </summary>
        public static List<Hero> BuildMigrateSetForCompanions(IEnumerable<Hero> companions)
        {
            var set = new List<Hero>();
            if (companions == null) return set;

            foreach (var h in companions)
            {
                if (h == null) continue;
                // ⚠️ 同伴的 `Clan` getter 是 `CompanionOf ?? _clan`（《立族稿》§4.3.1 B），
                //    这里只做"集合展开"，**不动归属**——清 `CompanionOf` 是 P3b 迁移时的必做前置。
                var sub = BuildMigrateSet(h, h.Clan);
                foreach (var x in sub) if (!set.Contains(x)) set.Add(x);
            }
            return set;
        }

        /// <summary>
        /// 动议可行性的一句话描述（日志与界面共用）——
        /// 回答"这个家族现在能不能分家、卡在哪一条"。
        /// </summary>
        public static string DescribeCandidateGate(Clan clan)
        {
            if (clan == null) return "?";
            if ((clan.Fiefs?.Count() ?? 0) < 2) return "封地不足 2（须给原家族留一块）";
            // **2026-09-30（用户口径）**：族内至少两户完整家庭（玩家除外）——与 `ShouldClanFoundAsSource` 同口径
            if (clan != Clan.PlayerClan && CountIntactFamilies(clan) < 2)
                return $"族内完整家庭不足 2 户（现有 {CountIntactFamilies(clan)} 户；玩家自己的家族除外）";
            if (!PickCouple(clan, out _, out _))
                return "找不到合规的一对夫妻（领袖 / 未成年 / **涉及族长的家庭** / 女性候选 / 军团中 / 无同族配偶"
                     + " / **分家后将留不下一个完整家庭**）";
            return "可立族";
        }

        // ══════════════════════════════════════════════════════════════════
        //  AI 侧动议产出（《两级体系》§3.6 / 《立族稿》§4.10 D）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **AI 侧的动议产出**——由 `RoundtableEngine.TriggerCouncil` 在**已有会议的窗口内**调用。
        ///
        /// ⚠️ **红线 7「触发源唯一」（2026-09-25 二次修订）**：立族**不新增开会理由**，
        /// 故**提议**这一半仍然只**搭已有会议的顺风车**、在会议窗口内竞争议题位；
        /// 但**受理**那一半已按用户裁决**与会议解耦**（每日按 `MotionApprovalDelayDays` 结算，
        /// 见 <see cref="ResolvePendingMotions"/>）——理由：会议节奏与动议需求完全脱节
        /// （和平期兜底会议 84 天；战时也只在"开新战线 / 目标失效 / 大远征到期"才开会）。
        ///
        /// 做两件事：
        ///   ① 评估王国级判据 <see cref="EvaluateAiPropose"/>，并把**真正算出的判据值**写进日志（红线 4）；
        ///   ② 为真则挑**一个**合规 AI 家族产出动议（**一次会议最多一条**——"滥封刷屏"由这个上限兜住）。
        ///
        /// ⚠️ **不含玩家家族**：玩家自己的立族由他在家族会议里发起（B 路径），AI 不代劳。
        /// ⚠️ **产出之后谁来批**（§3.6 · 2026-09-25 二次订正）：
        ///     · 玩家是该国**君主** ⇒ **留在待批**——玩家的御前会议随即出现「待批动议」项，
        ///       这正是用户口径一"**玩家是君主时能感知 AI 的想法**"的验收点（**AI 不代行**）；
        ///     · 否则（AI 王国 / 玩家只是封臣）⇒ **满 <see cref="MotionApprovalDelayDays"/> 天后
        ///       由 AI 君主裁决**（每日受理，**并当场执行建族**）——不再"产出即自批"。
        /// </summary>
        /// <param name="kingdom">开会的王国。</param>
        /// <param name="isReload">true = 读档 / 开局首帧的静默补齐——**不是真开会**，不评估。</param>
        public static void ProduceAiMotions(Kingdom kingdom, bool isReload)
        {
            if (kingdom == null || isReload) return;  // 读档首帧只重算，不算会议窗口

            // ⚠️ **只做"产出"**（2026-09-25 二次订正）：**裁决不在这里**——动议提出后满
            // `MotionApprovalDelayDays` 天，由**每日受理**结算（`RoundtableBehavior.OnDailyTick`
            // → `ResolvePendingMotions`）。曾把受理挂在本方法尾部，但会议节奏与动议完全脱节
            // （和平期兜底会议 84 天），封臣的动议等不起——用户 2026-09-25 裁决改为"3 天审批"。
            ProduceAiPropose(kingdom);
        }

        // ══════════════════════════════════════════════════════════════════
        //  §4.11 **降触发面**（B 项 · 2026-09-26 收口：限速 ＋ 退盟保护期）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **立族限速天数**：同一王国在这么多天内**已成立过新家族** ⇒ 不再产出 AI 立族动议。
        ///
        /// 为什么需要：立族一旦成立就**永久改变世界结构**（多一个家族 ＋ 一份封地归属 ＋ 3 名定制 NPC），
        /// 而"**降触发面**"是用户 2026-09-26 的口径。实测成立日确实成簇（`26602/26605/26607` 三天三家、
        /// `26663/26666/26667/26670` 四天四家）⇒ 没有限速时观感就是"**新家族一窝蜂冒出来**"。
        ///
        /// ⚠️ **只限 AI 提议**：玩家自己的动议（`ClanMeetingUI` 那条路）**不受本闸约束**——
        ///    限速目的是降 AI 触发面，不是替玩家做决定（同 §3.5"玩家不受冷却限制"的口径）。
        /// ⚠️ 计数依据是**成立记录**（<see cref="ClanFoundationRecord.KingdomIdAtFounding"/> ＋ `FoundedDay`），
        ///    随存档持久化 ⇒ 读档后依然有效；旧档里没有该字段的旧记录**一律跳过**（值空 = 不匹配）。
        /// </summary>
        private const int FoundRateLimitDays = 7;

        /// <summary>
        /// **新家族退盟保护期**（天）：新立的家族在这段时间内不得退盟
        /// （写 `Clan.ShouldStayInKingdomUntil`——**反射实证 get / set 均为 public**，类型 `CampaignTime`）。
        ///
        /// 直接由来（实证）：用户那一族 **`巴努·亚塔什`** —— 09-25 23:17 成立，
        /// **13 小时后**（09-26 12:30）就退了瓦兰迪亚（`Kingdom = null`）、且当时**该家族没有首领**，
        /// 正是被「退盟加固」补丁拦下的那次**原版必崩**（`council_debug.log` L108268）。
        /// 30 天 = 覆盖"新家族刚立、族长与成员都还没站稳"的危险期。
        /// ⚠️ 该字段只影响原版"要不要走"的判据，**不是绝对禁止**（君主驱逐等路径不受它约束）
        ///    ⇒ 口径是"**显著降低**刚立族就退盟"，不是"杜绝"。
        /// </summary>
        private const int LeaveProtectionDays = 30;

        /// <summary>
        /// 限速判据（**纯读**）：允许 ⇒ true；被限 ⇒ false，并经 `out` 带出"最近一次成立"的家族 id 与日子
        /// （供调用方留痕——红线 4：打印**真正算出的**值，而不是"被限了"三个字）。
        /// </summary>
        private static bool RateLimitAllows(Kingdom kingdom, out string lastClanId, out int lastFoundDay)
        {
            lastClanId = null;
            lastFoundDay = int.MinValue;
            if (kingdom == null || string.IsNullOrEmpty(kingdom.StringId)) return true;

            foreach (var r in ClanFoundationRegistry.All)
            {
                if (r == null || r.KingdomIdAtFounding != kingdom.StringId) continue;
                if (r.FoundedDay > lastFoundDay)
                {
                    lastFoundDay = r.FoundedDay;
                    lastClanId = r.NewClanId;
                }
            }

            if (lastFoundDay == int.MinValue) return true;      // 该王国还没立过族（或旧记录无王国字段）
            return (int)CampaignTime.Now.ToDays - lastFoundDay >= FoundRateLimitDays;
        }

        // ══════════════════════════════════════════════════════════════════
        //  §4.12 **立族 · 初始关系生成**（**2026-09-27 用户拍板六条**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **每一遍奖惩的幅度**（三遍各最多 ±10）⇒ 合计**天然落在 [−30, +30]**。
        ///
        /// 用户 2026-09-27 拍板原话：「数值太低，我建议是从 **+30 到 −30** 这个区间，一般玩家在不玩砍头流
        /// 的基础上就是这个好感度范围，**超过 −50 会触发血仇**，处理麻烦而且有损耗」。
        /// ⇒ 用"三遍各 ±10"让 **±30 成为结构性结果**（而不是靠事后夹取）；要整体缩放只改这一个数。
        /// </summary>
        private const int RelationPassMax = 10;

        /// <summary>对外关系的**总封顶**（＝用户给的 ±30）。**保险丝**：三遍之和本身不会越界。</summary>
        private const int RelationTotalCap = 30;

        /// <summary>
        /// **源家族 ↔ 每名迁走者**（含新族长）固定为 **50**（**覆写**）。
        ///
        /// 用户 2026-09-27 拍板原话：「**不动，固定 50**，分家关系再差也不可能立马反目成仇」
        /// ⇒ 不做"分家伤感情 −X"，而是把这一支的亲情**明确定成 +50**（热情档）。
        /// ⚠️ 这是本方案**唯一覆写**（其余一律增量）——它表达的是"**关系给定**"而非"关系变化"。
        /// ⚠️ 副作用（须知）：+50 &gt; 自动结盟门槛 `ProactivePactRelation = 30` ⇒ 新家族与**母家**
        ///    会在下一个每日 tick **自动结成私盟**（双方都还有名额时）。这符合"分家不分心"，
        ///    但会**占掉母家 2 个私盟名额之一**（若不要这个副产物，把它降到 29 即可）。
        /// </summary>
        private const int MotherClanRelation = 50;

        /// <summary>
        /// **亲属扩散**（用户 2026-09-27 答复"扩散"）：对**目标族长的配偶与子女**施加**同向、减半**
        /// （Δ ÷ 2，向零取整）的变化 —— 原版给玩家加关系时即带亲属扩散（`affectRelatives`），这里对齐同一口径。
        /// ⚠️ 只扩**一层**（配偶 ＋ 子女）：不扩"子女的子女"、不扩同族旁支——否则一次立族会改写上百对关系，
        ///    而那些关系与"这一支的恩怨"并无因果。
        /// </summary>
        private const int RelationSpreadDivisor = 2;

        /// <summary>
        /// **关系值 → 态度五档**的本地化键（用户 2026-09-27 口径：**仇恨 / 敌视 / 中立 / 友善 / 热情**）。
        ///
        /// 分界取 ±15 / ±50：−50 以下即用户所说的"**血仇**"区、+50 以上是挚友区。
        /// 我们的新家族最多 ±30 ⇒ 正常只会见到 敌视 / 中立 / 友善 三档；**母家 ＋50 落在"热情"**。
        /// </summary>
        public static string AttitudeKeyOf(int relation)
        {
            if (relation <= -50) return "attitude_hate";
            if (relation <= -15) return "attitude_hostile";
            if (relation < 15) return "attitude_neutral";
            if (relation < 50) return "attitude_friendly";
            return "attitude_warm";
        }

        /// <summary>玩家家族族长 ↔ 指定家族族长之间的关系值（公告里"对你家的态度"用它取数）。</summary>
        public static int RelationWithPlayerClan(Clan other)
        {
            var mine = Clan.PlayerClan?.Leader;
            var him = other?.Leader;
            if (mine == null || him == null || mine == him) return 0;
            return him.GetRelation(mine);
        }

        /// <summary>**第一遍 · 私盟/仇敌**（源家族侧的人情账）。⚠️ 私盟表按**王国**存 ⇒ 只有同王国才读得到。</summary>
        private static int RelationPassPact(Kingdom kingdom, Clan source, Clan other)
        {
            if (kingdom == null || source == null || other == null) return 0;
            var st = RoundtableEngine.GetOrCreateState(kingdom);
            if (RoundtableEngine.HasPact(st, source, other)) return RelationPassMax;    // 母家的盟友 ⇒ 友善
            if (RoundtableEngine.AreRivals(source, other)) return -RelationPassMax;     // 母家的死对头 ⇒ 敌视
            return 0;
        }

        /// <summary>
        /// **第二遍 · 战争状态**（用户拍板：**同国和平 −10 / 同国战时 +10**）。
        /// 理由就是用户给的那条：新家族在王国里是**权力稀释**、是**新的搅局者** ⇒ 和平期各家天然警惕；
        /// 而外敌当前时，本国多一个家族＝多一份力 ⇒ 转正。
        /// </summary>
        private static int RelationPassWar(Kingdom kingdom, Clan other)
        {
            var otherKingdom = other?.Kingdom;
            if (kingdom == null || otherKingdom == null) return 0;                    // 无国者：不关心
            if (otherKingdom == kingdom)
                return StrategicCulture.IsKingdomAtWar(kingdom) ? RelationPassMax : -RelationPassMax;
            return otherKingdom.IsAtWarWith(kingdom) ? -RelationPassMax : 0;           // 敌国 ⇒ 新敌人；中立国 ⇒ 0
        }

        /// <summary>
        /// **第三遍 · 性格耦合**：两家族长五维画像的**相近度** → ±10。
        ///
        /// 相近度取 `TraitProfile.Dot`（现成、单一数据源；放大系数也用现成的 `DecisionSpreadFactor`），
        /// 中性值 `TraitProfile.Neutral = 1/5`。
        /// ⚠️ 点积在 [0,1] 上**两侧不对称**（中性 0.2 以下只剩 0.2 的空间）⇒ **分段线性**：
        ///    高于中性按 (1 − 0.2) 缩放、低于中性按 (0.2 − 0) 缩放，两侧各自拉满到 ±10。
        ///    若一律按同一比例，则"性格相悖"最多只能扣到 −2 —— 这一遍就等于**只会加分**。
        /// </summary>
        private static int RelationPassTrait(Clan a, Clan b)
        {
            if (a?.Leader == null || b?.Leader == null) return 0;

            var pa = RoundtableEngine.GetClanTraitProfile(a).Spread(DraftGenerator.DecisionSpreadFactor);
            var pb = RoundtableEngine.GetClanTraitProfile(b).Spread(DraftGenerator.DecisionSpreadFactor);
            float dot = pa.Dot(pb);
            float neutral = TraitProfile.Neutral;

            float ratio = dot >= neutral
                ? (dot - neutral) / (1f - neutral)
                : (dot - neutral) / neutral;

            return (int)Math.Round(ratio * RelationPassMax, MidpointRounding.AwayFromZero);
        }

        /// <summary>**亲属扩散**：把 Δ 的**一半**同向施加到目标族长的**配偶与子女**（见 <see cref="RelationSpreadDivisor"/>）。</summary>
        private static void SpreadRelationToRelatives(Hero newLeader, Hero target, int delta, Clan newClan)
        {
            int half = delta / RelationSpreadDivisor;
            if (newLeader == null || target == null || half == 0) return;

            void One(Hero r)
            {
                if (r == null || r == newLeader || r == target) return;
                if (r.Clan == newClan) return;   // 不碰新家族内部：那是"自己人"，与外部观感无关
                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(newLeader, r, half, false);
            }

            One(target.Spouse);
            if (target.Children != null)
                foreach (var c in target.Children) One(c);
        }

        /// <summary>
        /// **立族后的初始关系生成**（§4.12 · **2026-09-27 用户拍板**）——把"新家族对外一片空白"填成"自然生成的关系"。
        ///
        /// 用户原话要点：① 新家族立族后**关系一片空白**；② **不选**"继承源家族的关系"（与其他 mod 耦合麻烦、
        /// 也不合道理）；③ 新家族在王国里是**权力稀释 / 新的搅局者** ⇒ 本国与他国家族对它天然有好恶；
        /// ④ 生成顺序：**先看源家族的私盟、再看当前战争状态、最后看性格耦合**。
        ///
        /// 六条拍板 → 口径：三遍**各 ±10（合计 ∈ [−30, +30]）**｜亲属**扩散**（配偶与子女同向减半）｜
        /// 同国**和平 −10 / 战时 +10**｜源家族侧**固定 +50（覆写）**｜**不回填老档**（本方法只在成立时调一次）｜
        /// 公告只提"**新家族对玩家家族的态度**"（仇恨 / 敌视 / 中立 / 友善 / 热情）。
        ///
        /// ⚠️ **一律增量写入**（`ApplyRelationChangeBetweenHeroes`，不覆写其他 mod 已改的值）——
        ///    用户否掉"继承关系网"的理由之一就是耦合；本方法唯一的覆写是源家族那一支的固定 +50。
        /// ⚠️ 关系是**领袖对领袖**的一个数（`Clan.GetRelationWithClan` 即两家族长之间的关系）⇒
        ///    按"**新族长 × 各家族长**"逐对写入；新家族**成员**的私人关系网不动
        ///    （他们与母家的旧关系迁移时本就没被清 —— 这就是"血缘那条线"不需要继承的原因）。
        /// ⚠️ 跳过**小派系 / 无领袖**的家族：小派系不参与国政与私盟，给它们生成态度没有机制意义。
        /// </summary>
        private static void GenerateInitialRelations(Kingdom kingdom, Clan source, Clan newClan, List<Hero> migrated)
        {
            try
            {
                var newLeader = newClan?.Leader;
                if (kingdom == null || newClan == null || newLeader == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·关系] 未生成：{(newClan == null ? "新家族缺失" : "新族长缺失")}");
                    return;
                }

                // ── ① 源家族侧：**固定 +50**（覆写；本方案唯一一处覆写，理由见 MotherClanRelation）──
                var sourceLeader = source?.Leader;
                if (sourceLeader != null)
                {
                    int kin = 0;
                    foreach (var h in migrated)
                    {
                        if (h == null || h == sourceLeader) continue;
                        sourceLeader.SetPersonalRelation(h, MotherClanRelation);
                        kin++;
                    }
                    RoundtableDiagnostics.LogError(
                        $"[立族·关系] **源家族侧**：{source.Name}（族长 {sourceLeader.Name}）↔ 随迁 {kin} 人"
                        + $" 一律设为 **{MotherClanRelation}**（固定：分家不反目）"
                        + $"｜⚠️ 副作用：{MotherClanRelation} ≥ 自动结盟门槛，母家与新家族下次每日 tick 会结私盟");
                }

                // ── ② 对外：四遍合成（第一遍只同国可读，见 RelationPassPact）──
                //   第 ④ 遍（政治轴立场）要读**各家族自己所在国**的派系 ⇒ 在循环内按 `other.Kingdom` 现取；
                //   不能在循环外取一次"**新家族所在国**"的状态——那样**他国家族**永远查不到自己的派系（见下）。
                //   ⚠️ 用**只读的 `GetState`**（不是 `GetOrCreateState`）：不给"只是被扫到的国家"凭空建出空 state。
                int pairs = 0, sumDelta = 0, hostile = 0, neutral = 0, friendly = 0;
                foreach (var other in Clan.All)
                {
                    if (other == null || other == newClan || other == source) continue;
                    if (other.IsMinorFaction) continue;                    // 小派系不入国政
                    var otherLeader = other.Leader;
                    if (otherLeader == null || otherLeader == newLeader) continue;

                    bool sameKingdom = other.Kingdom == kingdom;
                    int p1 = sameKingdom ? RelationPassPact(kingdom, source, other) : 0;
                    int p2 = RelationPassWar(kingdom, other);
                    int p3 = RelationPassTrait(newClan, other);

                    // **第 ④ 遍 · 政治轴立场**（**2026-09-27 派系立场体系 · ④-4** · 开关默认关）：
                    //   立族对王国内其他家族是"**权力稀释**"（多一个家族抢话语权/封地）——
                    //   **集权派**（政治轴 −1）反对 ⇒ 对新家族 **−5**；**分权派**（+1）欢迎 ⇒ **+5**；中庸 0。
                    //   ⚠️ 与前三遍**无交集**（那三遍读的是私盟/战争/性格），故直接相加；总封顶仍是 ±30。
                    //   ⚠️⚠️ **2026-09-27 实机复核修正**：旧写法读的是 `stanceState`（= **新家族所在国**）——
                    //     而**他国家族**的派系存在**他们自己王国**的 state 里 ⇒ `FactionOf` 查不到 ⇒
                    //     **p4 对跨国恒为 0**，政治轴实际只在同国生效（设计要的是"王国内的其他家族
                    //     **及其他国家家族**"都要吃这一项）。现改为按 `other.Kingdom` 现取（只读，见上）。
                    int p4 = 0;
                    if (other.Kingdom != null)
                    {
                        var fOther = RoundtableEngine.FactionOf(
                            RoundtableEngine.GetState(other.Kingdom), other);
                        if (fOther != null && fOther.StancePol != 0)
                            p4 = fOther.StancePol > 0 ? RelationPassMax / 2 : -(RelationPassMax / 2);
                    }

                    int delta = p1 + p2 + p3 + p4;
                    if (delta > RelationTotalCap) delta = RelationTotalCap;
                    else if (delta < -RelationTotalCap) delta = -RelationTotalCap;
                    if (delta == 0) { neutral++; continue; }

                    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(newLeader, otherLeader, delta, false);
                    SpreadRelationToRelatives(newLeader, otherLeader, delta, newClan);

                    int now = newLeader.GetRelation(otherLeader);
                    pairs++;
                    sumDelta += delta;
                    if (delta < 0) hostile++; else friendly++;

                    // 红线 4：每对一行，**四遍分项必须能核对**（**2026-09-27 补"立场"项**——
                    // 此前 p4 已参与总账（`delta = p1+p2+p3+p4`）却不出现在分项里 ⇒ 三项之和与 Δ 对不上，
                    // 事后无法核对（实机日志里 Δ=-3 配 0+0-3 只是**碰巧** p4=0 才相等）⇒ 正是红线 4 要防的那类）。
                    RoundtableDiagnostics.LogError(
                        $"[立族·关系] {newClan.Name} ↔ {other.Name}"
                        + $"（{(sameKingdom ? "同国" : other.Kingdom?.Name?.ToString() ?? "无国")}）"
                        + $"：Δ={(delta > 0 ? "+" : "")}{delta}"
                        + $"（盟/敌 {(p1 > 0 ? "+" : "")}{p1} ＋ 战 {(p2 > 0 ? "+" : "")}{p2}"
                        + $" ＋ 性格 {(p3 > 0 ? "+" : "")}{p3}"
                        + $" ＋ 立场 {(p4 > 0 ? "+" : "")}{p4}）"
                        + $" ⇒ 现关系 {now}（{Localizer.Get(AttitudeKeyOf(now))}）");
                }

                int withPlayer = RelationWithPlayerClan(newClan);
                RoundtableDiagnostics.LogError(
                    $"[立族·关系] 汇总：{newClan.Name} 共改动 {pairs} 家"
                    + $"（友善向 {friendly} / 敌视向 {hostile} / 未动 {neutral}）"
                    + $"｜Δ 合计 {(sumDelta > 0 ? "+" : "")}{sumDelta}"
                    + $"｜均值 {(pairs > 0 ? (float)sumDelta / pairs : 0f):F1}"
                    + $"｜**对玩家家族（{Clan.PlayerClan?.Name}）关系 {withPlayer}"
                    + $"（{Localizer.Get(AttitudeKeyOf(withPlayer))}）**");
            }
            catch (Exception ex)
            {
                // 关系生成失败**不得影响立族本身**（家族已经建出来了，关系只是修饰）
                RoundtableDiagnostics.LogError(
                    $"[立族·关系] 生成异常（已忽略，不影响立族）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>AI 侧的**动议产出**（<see cref="ProduceAiMotions"/> 的第 ① 步）。</summary>
        private static void ProduceAiPropose(Kingdom kingdom)
        {
            var verdict = EvaluateAiPropose(kingdom);

            // 红线 4：打印**真正算出的**判据值，并标明命中的是规模还是战局维（§6.3 的验收要求）
            RoundtableDiagnostics.LogError(
                $"[立族·AI 提议] {kingdom.Name}｜Fiefs={verdict.Fiefs} / warCount={verdict.WarCount}"
                + $" / WarFatigue={verdict.WarFatigue:F1}｜命中维={verdict.HitDimension}"
                + $"｜有候选={(verdict.NoCandidate ? "否" : "是")}"
                + $"｜结论={(verdict.ShouldPropose ? "提议" : "不提议")}");

            if (!verdict.ShouldPropose) return;

            // **降触发面 ①：立族限速**（B 项 · 2026-09-26）——同一王国 N 天内已成立过新家族 ⇒ 不提议。
            // 位置刻意放在"判据说该提议"**之后**：这样日志能区分"不该提"与"该提但被限速"两种情形
            // （若把闸放在判据日志之前，`结论=提议` 那一行会被一起吞掉，事后分不清是世界条件不足还是被闸住）。
            if (!RateLimitAllows(kingdom, out var lastClanId, out var lastFoundDay))
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·AI 提议] {kingdom.Name}｜**限速**：{FoundRateLimitDays} 天内已成立过新家族"
                    + $"（最近一家 `{lastClanId}`，第 {lastFoundDay} 天；今天第 {(int)CampaignTime.Now.ToDays} 天）"
                    + "⇒ 本窗口不提议（⚠️ 限速只约束 AI；玩家自己的动议不受此闸影响）");
                return;
            }

            // 挑一个合规家族——**排除玩家家族**（那是玩家自己的 B 路径）
            Clan source = null;
            foreach (var c in CollectCandidates(kingdom))
            {
                if (c == null || c == Clan.PlayerClan) continue;
                source = c;
                break;
            }
            if (source == null) return;

            // **2026-09-30（用户口径）**：族内**至少要有两个完整家庭**才许走立族动议（玩家除外）。
            // 这是"根绝连锁分家"的**总闸**：新建家族（领袖是生成 NPC）只有一户时，AI 不再对它提动议，
            // 于是不会出现"源家族分出的家庭又被分走、族内只剩生成 NPC"。
            // 注：`PickCouple` 逐候选的第三条硬判据（迁走这户后 ≥1 户）仍保留——那是"按户"的判据，
            //     本闸是"按家族"的前置判据，两者**不同层**，都要有（前者管"挑哪一户"，后者管"这家还能不能分"）。
            if (source != Clan.PlayerClan)
            {
                int intactBefore = CountIntactFamilies(source);
                if (intactBefore < 2)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·AI 提议] 跳过 {source.Name}：族内完整家庭只有 {intactBefore} 户"
                        + "（用户口径「同一家族内至少要有两个家庭才可立族；玩家除外」）");
                    return;
                }
            }

            // 取人：一对夫妻 ＋ 其同族子女（§4.3.1 A）
            if (!PickCouple(source, out var husband, out var wife)) return;
            var members = BuildMigrateSet(husband, source);
            if (members.Count == 0) return;

            int day = (int)CampaignTime.Now.ToDays;

            // ── **双轨 · ① 家主提议**：拿得出一块自家封地 ⇒ 动议**带地**（地轨）；否则下退**钱轨**（空串）─
            string offered = PickOfferFief(source);

            var motion = ClanMotionRegistry.Create(source, source.Leader, members, day, offered);
            if (motion == null) return;

            RoundtableDiagnostics.LogError(
                $"[立族·AI 提议] {source.Name} 的分家动议已产出：{motion.Id}"
                + $"｜夫妻 {husband.Name} × {wife.Name}｜随迁 {members.Count} 人｜提案日 {day}"
                + $"｜**代价轨 {(string.IsNullOrEmpty(offered) ? $"钱（{SourceSupportGold}）" : $"地（{offered}）")}**"
                + $"｜主家封地 {SourceOwnFiefs(source).Count} / 门槛 {SourceOfferFiefMinFiefs}"
                + $"｜族长金库 {SourceWealth(source)}");

            // **产出即止：裁决不在这里**（2026-09-25 二次订正）——动议提出后满
            // `MotionApprovalDelayDays` 天，由 AI 君主裁决（**每日受理**，见 ResolvePendingMotions）。
            // 玩家是君主时同理留作待批，等他在御前会议裁决（AI 不代行）。
            RoundtableDiagnostics.LogError(
                $"[立族·待裁] {kingdom.Name} 的动议 {motion.Id} 已产出、待君裁决｜来源 {source.Name}"
                + $"｜提案日 {day}｜**满 {MotionApprovalDelayDays} 天即裁**"
                + (RoundtableEngine.IsPlayerRuler(kingdom)
                    ? "｜玩家是君主 ⇒ 留待他在御前会议裁决（AI 不代行）"
                    : "｜AI 君主受理（每日结算）"));
        }

        // ══════════════════════════════════════════════════════════════════
        //  两级链第二级 · **AI 君主受理待批动议**（2026-09-25 订正 · 补齐断链）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **AI 君主受理待批动议**——两级链第二级在"非玩家君主"一侧的落地。
        ///
        /// ⚠️ **为什么必须有**（2026-09-25 实测断链）：修复前，AI 侧唯一的裁决点是
        /// <see cref="ProduceAiPropose"/> 里那句"自己产、自己批"，而它挑源家族时**显式跳过
        /// `Clan.PlayerClan`**；玩家侧的审批界面又要 `IsPlayerRuler` 才出现（`PrivyCouncilUI`
        /// 的「待批动议」项）⇒ **玩家（封臣）提的立族动议没有任何审批者**，永远停在"待批"
        /// （实测 `player_faction_26481_6` / `player_faction_26489_8`，提案日 26481 与 26489）。
        ///
        /// 受理口径（用户 2026-09-25 **两次**裁决）：
        ///   · **时限**：动议**提出后满 <see cref="MotionApprovalDelayDays"/> 天**才受理
        ///     （未到期的留在待批——那是正常等待期，**不是积压**）；
        ///   · **玩家是该国君主时一律不介入**——审批权在玩家手上，AI 不得代行；
        ///   · **每国每次至多裁决 <see cref="MaxMotionsPerSweep"/> 条**，其余顺延**次日**；
        ///   · **玩家家族的动议优先**——否则 AI 的历史积压会把玩家的请求一直挤在队尾；
        ///   · **地轨**：准其拆（主家出地、不出钱）；**钱轨**：君主划得出地才批，划不出**否决**；
        ///   · **超时作废**（**兜底**）：<see cref="MotionExpiryDays"/> 内仍未被裁决 ⇒ 过期
        ///     （**不是"否决"**：没人裁与君主不准，责任方不同，故状态分开记）。
        ///
        /// ⚠️ **调用点**：`RoundtableBehavior.OnDailyTick`（**每日**、对所有王国）。
        /// **红线 7 由此修订**：AI **提议**仍只在会议窗口产出（<see cref="ProduceAiMotions"/>），
        /// **受理**与会议解耦——理由见 <see cref="MotionApprovalDelayDays"/> 注释。
        /// </summary>
        public static void ResolvePendingMotions(Kingdom kingdom)
        {
            if (kingdom == null) return;
            if (RoundtableEngine.IsPlayerRuler(kingdom)) return;   // 审批权在玩家手上，AI 不代行

            int day = RoundtableEngine.CurrentDay;

            // ── ⓪ 时限闸门：**只受理"提出后满 MotionApprovalDelayDays 天"的**（2026-09-25 二次订正）──
            //    未到期的留在待批：那是**正常等待期**，不是积压——到点那天的每日 tick 就会被裁。
            var pending = new List<ClanMotionRecord>();
            int waiting = 0;
            foreach (var m in ClanMotionRegistry.PendingFor(kingdom))
            {
                if (day - m.ProposedDay >= MotionApprovalDelayDays) pending.Add(m);
                else waiting++;
            }
            if (pending.Count == 0)
            {
                if (waiting > 0)
                {
                    // 排出"**最早一条何时开裁**"（2026-09-25 二次订正）：否则玩家看着"待批"却不知道排期，
                    // 会把**正常等待**误判成"没反应"（用户反馈原话："等了三天没反应"）。
                    ClanMotionRecord soonest = null;
                    foreach (var m in ClanMotionRegistry.PendingFor(kingdom))
                        if (soonest == null || m.ProposedDay < soonest.ProposedDay) soonest = m;

                    int due = soonest != null ? soonest.ProposedDay + MotionApprovalDelayDays : day;
                    RoundtableDiagnostics.LogError(
                        $"[立族·受理] {kingdom.Name} 有 {waiting} 条动议未到时限"
                        + $"（须满 {MotionApprovalDelayDays} 天，本日不裁决）"
                        + (soonest != null
                            ? $"｜最早一条 {soonest.Id}（提案日 {soonest.ProposedDay}）"
                              + $"**第 {due} 天开裁**（还需 {due - day} 天）"
                            : ""));
                }
                return;
            }

            // ── ① 排序：玩家家族优先（他被 AI 积压挤到队尾，就等于这条断链没修），同级**先提先裁** ──
            var live = new List<ClanMotionRecord>(pending);
            live.Sort((a, b) =>
            {
                int mine = (b.IsFromPlayerClan ? 1 : 0).CompareTo(a.IsFromPlayerClan ? 1 : 0);
                return mine != 0 ? mine : a.ProposedDay.CompareTo(b.ProposedDay);
            });

            // ── ② 逐条裁决并**立即执行**（为什么必须执行，见 ExecuteMotion 注释）──
            // ⚠️ **先裁、后清**（顺序不可颠倒）：本方法**每日跑一次**，若把"超时作废"排在裁决之前，
            //    一条等了很久、**今天终于轮到**的动议会被**先作废掉**——那就永远轮不到它。
            int acted = 0;
            foreach (var m in live)
            {
                if (acted >= MaxMotionsPerSweep)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·受理] {kingdom.Name} 本日已达上限 {MaxMotionsPerSweep} 条，"
                        + $"余 {live.Count - acted} 条顺延至明日（防积压一次性爆发）");
                    break;
                }

                var source = ClanMotionRegistry.ResolveClan(m.SourceClanId);
                bool payInGold = string.IsNullOrEmpty(m.OfferedSettlementId);
                string fiefId = payInGold ? PickRulerFief(kingdom) : m.OfferedSettlementId;

                if (string.IsNullOrEmpty(fiefId))
                {
                    ClanMotionRegistry.Decide(m, false, null, day);
                    RoundtableDiagnostics.LogError(
                        $"[立族·审批] {kingdom.Name} 的 AI 君主**否决**动议 {m.Id}"
                        + $"｜来源 {source?.Name}｜**钱轨**但君主名下无可划拨的封地"
                        + $"（须自留 ≥ {RulerFiefKeepMin} 块）｜**否决**"
                        + (m.IsFromPlayerClan ? "｜**玩家家族所提**" : ""));
                    if (m.IsFromPlayerClan)
                        RoundtableDiagnostics.Notify(Localizer.Get("motion_ruler_rejected",
                            kingdom.Name, Localizer.Get("motion_reason_no_ruler_fief")));
                    acted++;
                    continue;
                }

                ClanMotionRegistry.Decide(m, true, fiefId, day, payInGold);
                RoundtableDiagnostics.LogError(
                    $"[立族·审批] {kingdom.Name} 的 AI 君主自批通过动议 {m.Id}"
                    + $"｜来源 {source?.Name}｜随迁 {m.MemberIds.Count} 人｜授封地 {fiefId}"
                    + $"｜**代价轨 {(payInGold ? $"主家出钱 {SourceSupportGold}" : "主家出地（准其拆）")}**"
                    + "｜**执行建族**"
                    + (m.IsFromPlayerClan ? "｜**玩家家族所提**" : ""));
                ExecuteMotion(kingdom, m, fiefId, payInGold);
                acted++;
            }

            // ── ③ 清"排不上队且已超期"的（**必须在本轮裁决之后**，见 ② 的顺序说明）──
            //    口径：家族会议的决定只该在**下一次**御前会议被处理；玩家家族的动议排在最前、
            //    不受上限挤压，故这条只对 AI 积压生效。超期即作废，族中可再提（不设冷却）。
            int expired = 0;
            foreach (var m in live)
            {
                // ⚠️ **2026-09-27 订正（实机日志取证 · 修"僵尸动议"死循环）**：此处旧版还有一句
                //    `if (handled.Contains(m.Id)) continue;`（"本轮已裁的不再作废"）。它与 ② 的
                //    "**批了但没建成 ⇒ `Revert` 回待批**"合起来成了**死循环**：
                //      失败件回到待批 ⇒ 它是**最老**的 ⇒ 每轮都排在最前被"自批" ⇒ 又进 `handled`
                //      ⇒ **永远轮不到作废**；同时**每轮吃掉 `MaxMotionsPerSweep` 的配额**，
                //      把新动议挤成"顺延至明日"。
                //    实证（`council_debug.log` 09-26 22:40 ~ 09-27 03:58，新 dll 窗口）：
                //      5 条动议（`clan_empire_north_3_26528_15` / `_26529_16` / `clan_battania_4_26604_6`
                //      / `clan_battania_3_26640_6` / `clan_nord_4_26691_25`）各被"自批→中止→退回" **49 次**，
                //      而它们的提案日是 **26528 / 26529 / 26604 / 26640 / 26691**（距今数百天）；
                //      同窗口 `立族·作废` **0 次**、`超期` 仅 3 条（都是别的动议）。
                //      ⇒ 这正是用户 B 项①「**地轨失效 ⇒ 不再无限重试**」**未被真正满足**的证据。
                //    ⇒ 现改为**只看状态**：`Pending` 且超期 ⇒ 作废。
                //      「先裁、后清」的本意（让等了很久的动议**先拿到它那一次机会**）已由 ② 保证：
                //      它在本轮**已被裁决过一次**，成功了就不再是 `Pending`（本行自然跳过），
                //      失败了说明**条件仍然不成立**，此时按部就班作废才是对的。
                if (!m.IsPending) continue;             // 别的原因已非待批（含本轮成功执行的）
                int age = day - m.ProposedDay;
                if (age <= MotionExpiryDays) continue;

                ClanMotionRegistry.Expire(m, day);
                expired++;
                RoundtableDiagnostics.LogError(
                    $"[立族·审批] {kingdom.Name} 的动议 {m.Id} **超时作废**"
                    + $"｜来源 {ClanMotionRegistry.ResolveClan(m.SourceClanId)?.Name}"
                    + $"｜提案日 {m.ProposedDay}（距今 {age} 天 > 时效 {MotionExpiryDays} 天）"
                    + "｜族中可再提，不设冷却");
                if (m.IsFromPlayerClan)
                    RoundtableDiagnostics.Notify(
                        Localizer.Get("motion_ruler_expired", m.ProposedDay, MotionExpiryDays));
            }
            if (expired > 0)
                RoundtableDiagnostics.LogError(
                    $"[立族·审批] {kingdom.Name} 本轮另清掉 {expired} 条超期动议（时效 {MotionExpiryDays} 天）");
        }

        /// <summary>
        /// **AI 裁决后的执行**——`Found()` 的**第二个调用点**（第一个是玩家审批界面
        /// `ClanMotionUI.DecideApprove`）。
        ///
        /// ⚠️ **为什么必须有**：修复前 `Found()` 全仓**只有一个调用点**（玩家界面），而 AI 那一路
        /// 只 `Decide()` 一句就写"待执行" ⇒ **354 条自批全是空头批文、一条家族都没建出来**
        /// （实测 `[立族·成立]` 自 2026-09-21 起归零，而动议积到 342 条）。
        ///
        /// 执行失败的处置：`Found` 内部**整段回滚**，动议**退回待批**（`ClanMotionRegistry.Revert`）——
        /// 下次会议重试、超时效则作废；**不留"已批准却永不执行"的死批文**（2026-09-25 订正：
        /// 旧版保留"已批准"，而 `PendingFor` 只筛待批 ⇒ 那条批文谁都再也看不到，正是"批了没动静"）。
        /// 来源是玩家家族时**同时告知玩家**。
        /// </summary>
        private static void ExecuteMotion(Kingdom kingdom, ClanMotionRecord motion, string fiefId, bool payInGold)
        {
            var fief = Settlement.All.FirstOrDefault(s => s != null && s.StringId == fiefId);
            if (fief == null)
            {
                // 封地解析不到 ⇒ 未执行：**退回待批**（下次会议重试），且**不静默改授别的封地**。
                ClanMotionRegistry.Revert(motion);
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 中止：动议 {motion.Id} 的封地 {fiefId} 解析不到——**未执行，已退回待批**"
                    + "（不静默改授别的封地）");
                if (motion.IsFromPlayerClan) RoundtableDiagnostics.Notify(Localizer.Get("motion_exec_failed"));
                return;
            }

            bool ok = false;
            try
            {
                ok = Found(kingdom, motion, fief, payInGold);
            }
            catch (Exception ex)
            {
                // Found 内部已回滚；这里兜住"连回滚都抛"的极端情况，绝不冒泡进会议主流程
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 执行异常（Found 内部应已回滚）：{ex.GetType().Name}: {ex.Message}");
            }

            // 没建成 ⇒ **退回待批**（下次会议重试；超过时效会被清掉），不留死批文
            if (!ok)
            {
                ClanMotionRegistry.Revert(motion);
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 动议 {motion.Id} 执行未成功 ⇒ **已退回待批**"
                    + $"（下次会议重试；超过时效 {MotionExpiryDays} 天则作废）");
            }

            // AI 家族的成立不必逐个打扰玩家（会议播报会带出）；只有**玩家自己提的**才必须回报。
            if (!motion.IsFromPlayerClan) return;

            string fiefName = fief.Name?.ToString() ?? fiefId;
            RoundtableDiagnostics.Notify(ok
                ? (payInGold
                    ? Localizer.Get("motion_ruler_approved_gold", kingdom.Name, fiefName, SourceSupportGold)
                    : Localizer.Get("motion_ruler_approved_fief", kingdom.Name, fiefName))
                : Localizer.Get("motion_exec_failed"));
        }

        /// <summary>
        /// **主家提议拆出的自家封地**（**双轨制 · 2026-09-21**）——动议"带地"的取数口。
        ///
        /// 拿得出（<see cref="SourceCanOfferFief"/>）⇒ 返回自家一块地（**稳定取 `StringId` 最小者**，
        /// 不随意挑：同存档两次求值必须同结果，否则动议内容会飘）；拿不出 ⇒ 空串（⇒ **钱轨**）。
        ///
        /// ⚠️ 这只是**提议**——是否真的拆由审批方（君主）定，落在 `ClanMotionRecord.CostPaidInGold`。
        /// </summary>
        private static string PickOfferFief(Clan source)
        {
            var own = SourceOwnFiefs(source);
            return own.Count >= SourceOfferFiefMinFiefs ? own[0].StringId : "";
        }

        /// <summary>
        /// **君主从自己的封地里划一块**（**钱轨专用 · 2026-09-21 订正**）。
        ///
        /// ⚠️ **旧版 `PickAutoFief` 先从主家封地挑**——等于把"地轨"的语义**写死在了 AI 自批里**，
        /// 而玩家审批路径根本没有这一条 ⇒ 就是用户指出的断点。现按双轨拆开：
        /// **主家出不出地由动议的 `OfferedSettlementId` 表达**，本方法**只管君主自己出地**。
        ///
        /// 选不出时返回空串：动议仍记为已批准，**封地留待执行序列 ⓪ 拦截**——
        /// 不在此处硬造一块地（那会越权改世界，违反红线 8）。
        /// </summary>
        private static string PickRulerFief(Kingdom kingdom)
        {
            // ⚠️⚠️ **2026-09-25 订正（一次真的坏过事的口径错）**：`Clan.Fiefs` 的元素是 **`Town`**，
            //    而 `Town.StringId` **不是**据点的 `StringId` —— 实测（NavalDLC 地图）
            //    `castle_V4`（据点）↔ `castle_comp_V4`（Town）；旧版直接取 `Town.StringId` 会得到一个
            //    **任何 `Settlement` 都不匹配**的 id ⇒ `ExecuteMotion` 只能中止。
            //    实机证据：`[立族·成立] 中止：动议 … 的封地 castle_comp_B8 / castle_comp_V4 解析不到`
            //    （2026-09-25 14:45:56，两条钱轨动议双双未执行）。
            //    口径与 `SourceOwnFiefs` / `FiefAuctionEngine` 一致：**要的是 `Town.Settlement` 这层壳**。
            var ruler = kingdom?.RulingClan?.Fiefs?
                .Where(s => s != null && (s.IsTown || s.IsCastle) && s.Settlement != null)
                .Select(s => s.Settlement)
                .ToList();
            // 2026-09-25 订正：**划完仍须自留 <see cref="RulerFiefKeepMin"/> 块**——君主只剩一座城时，
            // 不该为了给别人立族而把自己变成无地家族（用户 2026-09-25 指出的场景）。
            // 划不出 ⇒ 返回空串 ⇒ 调用方**否决**动议（不写空头批文）。
            if (ruler != null && ruler.Count > RulerFiefKeepMin)
            {
                ruler.Sort((a, b) => string.CompareOrdinal(a.StringId, b.StringId));
                return ruler[0].StringId;
            }
            return "";
        }

        // ══════════════════════════════════════════════════════════════════
        //  P3b · 统一装配序列（《立族稿》§4.4.2 的 ⓪~⑭ ＋ **整段回滚**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>每族注入的定制 NPC 数（口径一：**固定 3 名，不随移入数浮动**）。</summary>
        private const int CustomNpcCount = 3;

        /// <summary>注入时的年龄——**必须成年**，否则"保底成年 ≥ 3"失效、整个设计目的落空（§4.8 A）。</summary>
        private const int CustomNpcAge = 24;

        /// <summary>
        /// 兜底模板 id —— **壳也取不到时**的最后一档（旧模板 A 通用兜底，仍在册，见 XML【冻结区】）。
        ///
        /// ⚠️ 兜底优先级（2026-09-25 重构后）：4 个壳 → 本兜底 → **报错中止**（不静默造白板人）。
        /// 它只提供"能造人的骨架"：技能由 <see cref="ApplyComposedSkills"/> 整段覆盖。
        /// </summary>
        private const string FallbackTemplateId = "clanfound_lord_template";

        /// <summary>
        /// 4 个**壳**的 id 前缀（**2026-09-25 重构**）——完整 id = 前缀 ＋ 编队后缀。
        ///
        /// ⚠️ 必须与 <see cref="CustomNpcTemplatePrefix"/>（`clanfound_lord`）**同前缀**：
        /// <see cref="IsOurInjectedNpc"/> 靠它认领"我们自己造的英雄"（空名 / 头像 / 性格自愈）。
        /// 新壳若另起前缀，老档自愈会**静默漏掉**新造的人。
        /// </summary>
        private const string ShellTemplatePrefix = "clanfound_lord_shell_";

        /// <summary>诺德文化 id（`Culture.nord` · War Sails DLC 的独立王国）——**海战技能只发这一家**。</summary>
        private const string NordCultureId = "nord";

        /// <summary>
        /// 海战三技能的真 id（**水兵 / 大副 / 船长**）。
        /// ⚠️ 由 **`NavalDLC.dll` 注册**：反射实证 `TaleWorlds.Core.DefaultSkills` 里**只有原版 18 项**，
        /// 没有这三项 ⇒ 未装 DLC 时 `GetObject` 回 **null**，必须整组跳过（口径同装备红线）。
        /// ⚠️ 用户口中的"船长"对应 id 是 **`Shipmaster`**（不是 `Captain`——那是物品名 `captain_sword`）。
        /// </summary>
        private static readonly string[] NavalSkillIds = { "Mariner", "Boatswain", "Shipmaster" };

        /// <summary>诺德专用**自带**装备集 id（不引 DLC 独有对象，见 ModuleData/clanfound_equipment_sets.xml）。</summary>
        private const string NordEquipmentRosterId = "clanfound_nord_equipment";

        /// <summary>定制 NPC 模板 id 的公共前缀（`clanfound_lord_&lt;cultureId&gt;` 与兜底 `clanfound_lord_template` 都带它）。
        /// 自愈时用它**认领我们自己造的英雄**，见 <see cref="IsOurInjectedNpc"/>。</summary>
        private const string CustomNpcTemplatePrefix = "clanfound_lord";

        /// <summary>
        /// 中立文化 id（SandBoxCore/spcultures.xml 原生定义）。**只用于家族旗图标池的兜底**：
        /// 母家文化的 `possible_clan_banner_icon_ids` 被现有家族占满时改取它这一池
        /// （用户 2026-09-21 口径："如果没有可用的，再从中立里面随机"）。
        /// </summary>
        private const string NeutralCultureId = "neutral_culture";

        /// <summary>
        /// 三名定制 NPC 的**档位**——一把尺子同时管住"技能模板"与"装备风味"，
        /// 保证两边不会各说各话（技能模板 B 拿了战将的重甲就会四不像）。
        /// 口径照《设计-立族NPC加点表》：三套模板 Σ 技能值都是 1920，只差**投向**。
        /// </summary>
        private enum NpcRole
        {
            /// <summary>战将档 —— 主模板 A（文化近战/骑兵取向）；装备复刻本文化的 **步兵 / 骑兵** 顶级兵。</summary>
            Vanguard = 0,

            /// <summary>游侠档 —— 装备复刻本文化的 **骑兵 / 弓骑兵 / 弓箭手** 顶级兵；
            /// **技能模板随装备类别选**（远程类 → 模板 B 弓手统领；近战类 → 主模板 A，
            /// 见 <see cref="PickTemplateForRole"/>，2026-09-25 订正）。</summary>
            Ranger = 1,

            /// <summary>总管档 —— 模板 C 内政总管（文治拉满、战力仅基础值）；装备复刻本文化的 **弓骑兵 / 弓箭手** 顶级兵。</summary>
            Steward = 2,
        }

        /// <summary>
        /// **档位 → 本文化兵种类别的优先序**（单一数据源：改这一张表就改掉三档取向）。
        ///
        /// 口径来自用户 2026-09-21 口述：「三个角色分别是战将、统帅、总管，他们的装备应该对应的是
        /// **步兵/骑兵，骑兵/弓骑兵，弓骑兵/弓箭手**」——即
        ///   · **战将 Vanguard** → 步兵 / 骑兵；
        ///   · **统帅 Ranger**（代码内名 `Ranger`、界面文案"弓手统领"）→ 骑兵 / 弓骑兵；
        ///   · **总管 Steward** → 弓骑兵 / 弓箭手。
        ///
        /// ⚠️ **2026-09-21 实机订正（㉞）——每档末位必须补上"与该档技能取向同族"的类别**：
        /// 原表只照用户口述的"骑兵 / 弓骑兵"排，遇上**天生缺骑兵与弓骑**的文化（诺德，见下）
        /// 便整档掉进兜底，于是 **`Ranger` 档（模板 B，弓 210）复刻到了 `nord_berserkr`（Infantry，
        /// 主手狂熊斧）——技能表给足弓、装备里却没有弓**：实机表现就是"一个新家族成员挂着 200+ 弓术
        /// 却抱着斧头穿步兵甲"。现每档末位都补技能同族类别：`Ranger` 补 `Ranged`（他本就该拿弓）、
        /// `Steward` 补 `Infantry`（诺德只有 1 个 `Ranged` 兵种，三人都挤远程类就只能撞同一套装备）。
        /// **顺序依然有意义**：用户口述的偏好在前，技能同族的兜底在后。
        ///
        /// ⚠️ 两份候选是**有序回落**，不是"二选一随便挑"：先在**第一类**里找顶级兵，找不到才退**第二类**。
        /// ⚠️ **有的文化天生缺类**——诺德（War Sails DLC）兵种树**只有 Infantry 与 Ranged**
        /// （顶级 = `nord_huscarl` 31 级 / `nord_skathi` 26 级；**没有任何骑兵与弓骑**，
        /// 见 `NavalDLC\ModuleData\naval_characters.xml`）⇒ 三档都可能出现"候选类别一个都取不到"的情况，
        /// 由 <see cref="PickTopTroopForRole"/> 末段的"本文化等级最高的可用兵"兜底，**不会留空**；
        /// 该兜底**会打告警**（㉞ 补），因为它是"技能取向与装备不符"的唯一残余来源。
        /// </summary>
        private static readonly Dictionary<NpcRole, FormationClass[]> RoleTroopClassPreference =
            new Dictionary<NpcRole, FormationClass[]>
            {
                // 战将：近战（模板 A 单手/双手/长杆 100，弓 10）
                { NpcRole.Vanguard, new[] { FormationClass.Infantry,    FormationClass.Cavalry     } },
                // 统帅：远程（模板 B 弓 210）——末位 `Ranged` 专防"缺类文化把弓手配成斧头兵"
                { NpcRole.Ranger,   new[] { FormationClass.Cavalry,     FormationClass.HorseArcher,
                                            FormationClass.Ranged      } },
                // 总管：弓骑/弓手（模板 C 含弓弩基础）——末位 `Infantry` 是"缺类文化不撞款"的退路
                { NpcRole.Steward,  new[] { FormationClass.HorseArcher, FormationClass.Ranged,
                                            FormationClass.Infantry    } },
            };

        // ══════════════════════════════════════════════════════════════════
        //  §4.8 E · 定制 NPC **技能合成**（**2026-09-25 重构** · 正交两表交互）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **战斗面**（4 套）——只写"战斗八项"，与 <see cref="CivilProfile"/> **正交**。
        ///
        /// 用户 2026-09-25 口径原文：「模板只需要四套……**步兵一套、骑兵一套、弓手一套、弓骑兵一套**，
        /// 这是**战斗技能模板**；然后是**内政模板三套**既战将、总管、统帅，这样就可以**两套模板交互**，
        /// 自然产生不同的变化」。
        ///
        /// ⇒ 4 × 3 = **12 种组合由代码交叉产生**，XML 只留 4 个壳（壳要 4 个的唯一原因见
        ///   `ModuleData/clanfound_npc_templates.xml`【现行】段：`default_group` 运行时改不了）。
        ///
        /// ⚠️ 决策沿革（**勿按废案改码**）：2026-09-25 上午的方案是"11 套模板、一套写满 18 项技能，
        ///    由 `PickTemplatesForCulture` / `PickTemplateForRole` 按文化 / 兵种类别挑一套"——它有两个病：
        ///    ① 组合数（4 战斗 × 3 内政 = 12）一旦要全撑开就得写 12 套 XML；② 每套都是 18 项重复数值，
        ///    改一次口径要动 N 处。用户当日裁决改为"**技能运行时套用**"（反编译实证
        ///    `Hero.ClearSkills()` / `Hero.SetSkillValue()` 都是 public，与装备复刻同构）。
        /// </summary>
        private enum CombatProfile
        {
            /// <summary>步兵面 —— 单手 / 双手 / 长杆 ＋ 跑动。</summary>
            Infantry = 0,

            /// <summary>骑兵面 —— 长杆 / 骑术 ＋ 单手。</summary>
            Cavalry = 1,

            /// <summary>弓手面 —— 弓 / 弩 ＋ 投掷。</summary>
            Ranged = 2,

            /// <summary>弓骑面 —— 弓 / 投掷 ＋ 骑术。</summary>
            HorseArcher = 3,
        }

        /// <summary>
        /// **内政面**（3 套）——只写"内政十项"，与 <see cref="CombatProfile"/> 正交，
        /// 与档位 <see cref="NpcRole"/> **一一对位**（战将 / 统帅 / 总管），见 <see cref="CivilProfileOf"/>。
        /// </summary>
        private enum CivilProfile
        {
            /// <summary>战将 —— 战术 · 统御 · 魅力为主。</summary>
            General = 0,

            /// <summary>统帅 —— 统御 · 战术 · 侦察 · 流氓为主。</summary>
            Marshal = 1,

            /// <summary>总管 —— 管理 · 医疗 · 工程 · 交易为主。</summary>
            Steward = 2,
        }

        /// <summary>战斗面总预算（每套 Σ；四套**同预算**，只差投向）。</summary>
        private const int CombatBudget = 540;

        /// <summary>内政面总预算（每套 Σ）。战斗 540 ＋ 内政 1380 = **1920**，与旧模板 A **同预算**（强弱不变）。</summary>
        private const int CivilBudget = 1380;

        /// <summary>海战三技能的**总额上限**（**额外加** · **仅诺德**；用户 2026-09-25："总和不超过 350"）。</summary>
        private const int NavalSkillBudget = 350;

        /// <summary>海战三技能的**每项下限**（随机分配时保底，避免"一项 350、另两项 0"这种一眼假的分配）。</summary>
        private const int NavalSkillFloor = 40;

        /// <summary>
        /// **文化 → 允许的战斗面**（2026-09-25 新增）。**不在表里**的文化 = 四类全允许。
        ///
        /// 用户口径（2026-09-25）：「如果文化为**诺德**，就在调用模板的时候**去掉骑兵和弓骑兵**」。
        /// 事实依据（当日实测 `NavalDLC/ModuleData/naval_characters.xml` 的 `default_group` 分布）：
        /// 诺德兵种 **步兵 124 / 弓手 13 / 骑兵 1 / 弓骑 0** —— 本条几乎是把"自然结果"写死。
        /// 但仍**显式白名单**：否则将来 DLC 补了骑兵兵种，这里会**无声漂移**
        /// （"诺德突然冒出骑兵统领"这类症状最难查，而且技能与装备会一起漂）。
        /// </summary>
        private static readonly Dictionary<string, FormationClass[]> CultureCombatWhitelist =
            new Dictionary<string, FormationClass[]>
            {
                { NordCultureId, new[] { FormationClass.Infantry, FormationClass.Ranged } },
            };

        /// <summary>该文化是否允许这个兵种类别 / 战斗面（白名单缺省 = 全允许）。</summary>
        private static bool IsCombatClassAllowed(CultureObject culture, FormationClass cls)
        {
            if (culture == null || string.IsNullOrEmpty(culture.StringId)) return true;
            if (!CultureCombatWhitelist.TryGetValue(culture.StringId, out var allowed) || allowed == null)
                return true;
            return allowed.Contains(cls);
        }

        /// <summary>兵种类别 → **战斗面**（`General` 等非战斗编队一律按步兵面处理）。</summary>
        private static CombatProfile CombatProfileOf(FormationClass cls)
        {
            if (cls == FormationClass.Cavalry) return CombatProfile.Cavalry;
            if (cls == FormationClass.HorseArcher) return CombatProfile.HorseArcher;
            if (cls == FormationClass.Ranged) return CombatProfile.Ranged;
            return CombatProfile.Infantry;
        }

        /// <summary>
        /// 档位 → **内政面**（战将 / 统帅 / 总管）。
        /// ⚠️ **与战斗面正交**：同一档位的三个人可能落到不同战斗面（装备取向决定），
        /// 同一种兵也可能配不同内政面 —— 这正是用户要的"**两套模板交互，自然产生变化**"。
        /// </summary>
        private static CivilProfile CivilProfileOf(NpcRole role)
        {
            if (role == NpcRole.Ranger) return CivilProfile.Marshal;    // 统帅
            if (role == NpcRole.Steward) return CivilProfile.Steward;   // 总管
            return CivilProfile.General;                                // 战将
        }

        /// <summary>
        /// 战斗面 → **壳 id**（取不到壳时退 <see cref="FallbackTemplateId"/>；再取不到返回 null，
        /// 由调用方**报错中止**——不静默造白板人）。
        /// </summary>
        private static string PickShellId(CombatProfile combat)
        {
            string suffix;
            switch (combat)
            {
                case CombatProfile.Cavalry: suffix = "cavalry"; break;
                case CombatProfile.Ranged: suffix = "ranged"; break;
                case CombatProfile.HorseArcher: suffix = "horsearcher"; break;
                default: suffix = "infantry"; break;
            }
            string expected = ShellTemplatePrefix + suffix;
            string id = ResolveTemplateId(expected);
            if (id != null) return id;

            id = ResolveTemplateId(FallbackTemplateId);
            // **P2-22（2026-10-01 交叉审核）**：**走兜底必须留痕** —— 兜底模板在 prefab 侧是
            // `default_group="Cavalry"`，而 `default_group` **运行时不可改**（§十八 E 已实证）⇒
            // 战将/游侠/总管会**全部落到骑兵编队**，技能与装备却仍按代码写对：又一处"取向脱钩"，
            // 而原先**完全无痕迹**（告警只在"连兜底都取不到"时才打，文案也与实际路径不符）。
            if (id != null)
                RoundtableDiagnostics.LogError(
                    $"[立族·壳] 战斗面 {combat} 的壳取不到（期望 id={expected}）⇒ 回落兜底壳「{id}」"
                    + "（该壳 default_group=Cavalry ⇒ **编队取向会与技能/装备脱钩**）。"
                    + "多半是只换 DLL 未换 XML，或 SubModule.xml 的 prefab 注册写歪。");
            // 连兜底也取不到 ⇒ 返回 null，由调用方报错中止（不静默造白板人）
            return id;
        }

        /// <summary>
        /// **战斗面数值表**（**单一数据源**；四套 Σ 均为 <see cref="CombatBudget"/>）。
        ///
        /// 改这里即改"战斗取向"——**不必动 XML**（壳里的同名八项只用于造人时反推等级 / 属性，会被本表覆盖）。
        /// ⚠️ 八项之外**一律不写**：清单外的技能由 <see cref="CivilTable"/> 负责，两张表**无交集**。
        /// </summary>
        private static Dictionary<SkillObject, int> CombatTable(CombatProfile profile)
        {
            var t = new Dictionary<SkillObject, int>();
            switch (profile)
            {
                case CombatProfile.Cavalry:      // 长杆 / 骑术双高；弓弩不练；跑动最低（骑在马上）
                    t[DefaultSkills.OneHanded] = 110; t[DefaultSkills.TwoHanded] = 40;
                    t[DefaultSkills.Polearm] = 160;   t[DefaultSkills.Bow] = 10;
                    t[DefaultSkills.Crossbow] = 10;   t[DefaultSkills.Throwing] = 30;
                    t[DefaultSkills.Riding] = 140;    t[DefaultSkills.Athletics] = 40;
                    break;
                case CombatProfile.Ranged:       // 弓 / 弩 / 投掷三高；近战仅自保
                    t[DefaultSkills.OneHanded] = 60;  t[DefaultSkills.TwoHanded] = 30;
                    t[DefaultSkills.Polearm] = 20;    t[DefaultSkills.Bow] = 170;
                    t[DefaultSkills.Crossbow] = 120;  t[DefaultSkills.Throwing] = 40;
                    t[DefaultSkills.Riding] = 20;     t[DefaultSkills.Athletics] = 80;
                    break;
                case CombatProfile.HorseArcher:  // 弓 / 投掷 ＋ 骑术（马上火力）；近战最低
                    t[DefaultSkills.OneHanded] = 40;  t[DefaultSkills.TwoHanded] = 20;
                    t[DefaultSkills.Polearm] = 40;    t[DefaultSkills.Bow] = 170;
                    t[DefaultSkills.Crossbow] = 10;   t[DefaultSkills.Throwing] = 110;
                    t[DefaultSkills.Riding] = 130;    t[DefaultSkills.Athletics] = 20;
                    break;
                default:                         // Infantry：单手 / 双手 / 长杆 ＋ 跑动
                    t[DefaultSkills.OneHanded] = 130; t[DefaultSkills.TwoHanded] = 120;
                    t[DefaultSkills.Polearm] = 100;   t[DefaultSkills.Bow] = 10;
                    t[DefaultSkills.Crossbow] = 10;   t[DefaultSkills.Throwing] = 20;
                    t[DefaultSkills.Riding] = 30;     t[DefaultSkills.Athletics] = 120;
                    break;
            }
            return t;
        }

        /// <summary>**内政面数值表**（**单一数据源**；三套 Σ 均为 <see cref="CivilBudget"/>）。</summary>
        private static Dictionary<SkillObject, int> CivilTable(CivilProfile profile)
        {
            var t = new Dictionary<SkillObject, int>();
            switch (profile)
            {
                case CivilProfile.Steward:   // 总管：管理 / 医疗 / 工程 / 交易
                    t[DefaultSkills.Tactics] = 100;     t[DefaultSkills.Scouting] = 100;
                    t[DefaultSkills.Roguery] = 10;      t[DefaultSkills.Leadership] = 100;
                    t[DefaultSkills.Charm] = 150;       t[DefaultSkills.Trade] = 200;
                    t[DefaultSkills.Steward] = 240;     t[DefaultSkills.Medicine] = 230;
                    t[DefaultSkills.Engineering] = 240; t[DefaultSkills.Crafting] = 10;
                    break;
                case CivilProfile.Marshal:   // 统帅：统御 / 战术 / 侦察 / 流氓
                    t[DefaultSkills.Tactics] = 220;     t[DefaultSkills.Scouting] = 220;
                    t[DefaultSkills.Roguery] = 150;     t[DefaultSkills.Leadership] = 240;
                    t[DefaultSkills.Charm] = 180;       t[DefaultSkills.Trade] = 20;
                    t[DefaultSkills.Steward] = 150;     t[DefaultSkills.Medicine] = 100;
                    t[DefaultSkills.Engineering] = 90;  t[DefaultSkills.Crafting] = 10;
                    break;
                default:                     // General 战将：战术 / 统御 / 魅力
                    t[DefaultSkills.Tactics] = 240;     t[DefaultSkills.Scouting] = 180;
                    t[DefaultSkills.Roguery] = 20;      t[DefaultSkills.Leadership] = 240;
                    t[DefaultSkills.Charm] = 200;       t[DefaultSkills.Trade] = 20;
                    t[DefaultSkills.Steward] = 160;     t[DefaultSkills.Medicine] = 160;
                    t[DefaultSkills.Engineering] = 150; t[DefaultSkills.Crafting] = 10;
                    break;
            }
            return t;
        }

        /// <summary>
        /// **海战三技能随机分配**（用户 2026-09-25 口径：**仅诺德** · **额外加** · Σ ≤ <see cref="NavalSkillBudget"/>）。
        ///
        /// ⚠️ 三个技能（`Mariner` / `Boatswain` / `Shipmaster`）**由 `NavalDLC.dll` 注册** —— 反射实证
        /// `TaleWorlds.Core.DefaultSkills` 里**只有原版 18 项**，没有这三项 ⇒ 未装 War Sails 时
        /// `GetObject` 回 **null**，此时**整组跳过**（不是"给 0"）。口径同装备红线：
        /// **绝不引用只在一个版本存在的对象**。
        /// ⚠️ 分配法：每项先保底 <see cref="NavalSkillFloor"/>，余量"随机切两刀"分三份后**洗牌**——
        /// 若不洗牌，第一项总是拿 `[0,余量]` 上的均匀值，后两项只是残差 ⇒ "水兵系统性偏高"。
        /// </summary>
        /// <returns>三项技能 → 值；**不该发 / 发不了**（非诺德、未装 DLC）时返回 null。</returns>
        private static Dictionary<SkillObject, int> RollNavalSkills(CultureObject culture)
        {
            if (culture == null || culture.StringId != NordCultureId) return null;

            var objs = new SkillObject[NavalSkillIds.Length];
            for (int i = 0; i < NavalSkillIds.Length; i++)
            {
                objs[i] = MBObjectManager.Instance?.GetObject<SkillObject>(NavalSkillIds[i]);
                if (objs[i] == null) return null;   // 未装 DLC（或技能被改名）⇒ 整组跳过
            }

            int rest = NavalSkillBudget - NavalSkillFloor * objs.Length;
            int a = rest > 0 ? MBRandom.RandomInt(rest + 1) : 0;
            int b = rest - a > 0 ? MBRandom.RandomInt(rest - a + 1) : 0;
            int c = rest - a - b;
            var extra = new[] { a, b, c };
            for (int i = extra.Length - 1; i > 0; i--)          // Fisher–Yates 洗牌（见上面"⚠️ 分配法"）
            {
                int j = MBRandom.RandomInt(i + 1);
                int tmp = extra[i]; extra[i] = extra[j]; extra[j] = tmp;
            }

            var result = new Dictionary<SkillObject, int>();
            for (int i = 0; i < objs.Length; i++)
                result[objs[i]] = NavalSkillFloor + extra[i];
            return result;
        }

        /// <summary>**P2-23**：`Hero.SetPerkValueInternal` 的缓存（**internal** ⇒ 只能反射；取不到则为 null）。</summary>
        private static System.Reflection.MethodInfo _setPerkValue;

        /// <summary>**P2-23**：「无该 API」的说明只写一次。</summary>
        private static bool _perkApiLogged;

        /// <summary>
        /// **按最终技能值补 perk**（**P2-23 / 2026-10-01 交叉审核**）。
        ///
        /// 为什么必须补：反编译实证 `ClearSkills()` / `SetSkillValue()` **只写 `Hero._heroSkills`**、
        /// **不触发 `PerkHelper`** ⇒ 技能 Σ1920 的定制 NPC 原先**一个 perk 都没有**，而同技能值的原版领主
        /// **满 perk**（perk 是 Bannerlord 主要的战力／内政来源）⇒ 观感与战力都明显弱于"同级真人"。
        ///
        /// 规则（照原版语义）：遍历 `PerkObject.All`，**技能值 ≥ `RequiredSkillValue`** 即授予；
        /// **同层二选一**（`AlternativePerk`）只授先满足的那一条（免得同层两条互斥 perk 同时挂上）；
        /// 跳过 `IsTrash` 项。
        ///
        /// ⚠️ 授予走**反射**：公开侧只有 `GetPerkValue` / `ClearPerks`，写入的
        ///    `Hero.SetPerkValueInternal(PerkObject,Bool)` 是 **internal**（已反射实证）⇒ 用缓存的
        ///    `MethodInfo` 调用；取不到或单条失败都**不影响造人**，只留痕（与 §七"反射 + 留痕"体例一致）。
        /// </summary>
        private static void GrantPerksForSkills(Hero hero, Dictionary<SkillObject, int> skills)
        {
            if (hero == null || skills == null || skills.Count == 0) return;

            try
            {
                var all = PerkObject.All;
                if (all == null || all.Count == 0) return;      // 战役未就绪（DefaultPerks 尚未初始化）

                if (_setPerkValue == null)
                {
                    _setPerkValue = typeof(Hero).GetMethod("SetPerkValueInternal",
                        System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Public);
                }
                if (_setPerkValue == null)
                {
                    if (!_perkApiLogged)
                    {
                        _perkApiLogged = true;
                        RoundtableDiagnostics.LogError(
                            "[立族·成立] 本版本取不到 `Hero.SetPerkValueInternal` ⇒ 定制 NPC **只清 perk、不补 perk**"
                            + "（技能仍正确）。这条偏差记在 §十八 的已知偏差里，供日后复核游戏 API。");
                    }
                    return;
                }

                int granted = 0, skippedAlt = 0, failed = 0;
                var taken = new HashSet<PerkObject>();
                foreach (var perk in all)
                {
                    if (perk == null || perk.IsTrash || perk.Skill == null) continue;
                    if (!skills.TryGetValue(perk.Skill, out int val) || val < perk.RequiredSkillValue) continue;
                    if (perk.AlternativePerk != null && taken.Contains(perk.AlternativePerk)) { skippedAlt++; continue; }

                    try { _setPerkValue.Invoke(hero, new object[] { perk, true }); taken.Add(perk); granted++; }
                    catch { failed++; }
                }

                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 已按最终技能补 perk：{hero.Name} 授 **{granted}** 条"
                    + (skippedAlt > 0 ? $"（同层二选一另跳过 {skippedAlt} 条）" : "")
                    + (failed > 0 ? $"，**{failed} 条授予失败**" : ""));
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 补 perk 异常（已吞，不影响造人）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **把两张表合成后写进英雄**（2026-09-25 新增）——`InjectCustomNpcs` 里"文化覆盖"之后的第二步。
        ///
        /// 为什么改成运行时写：反编译实证 `Hero.ClearSkills()` / `Hero.SetSkillValue(SkillObject,int)`
        /// 都是 **public** ⇒ 技能与装备**一样可以"造人后整体套用"**，不必"每个组合一个 XML 模板"
        /// （旧方案 11 套模板 = 11 份重复的 18 项数值，改一次口径要动 N 处）。
        ///
        /// 顺序：**清空** → 战斗面 → 内政面 → 海战（仅诺德）→ 返回读数串（供日志核对）。
        /// ⚠️ 两张表**无交集**（战斗八项 ∩ 内政十项 = ∅）⇒ 是"拼"，不存在"谁覆盖谁"的隐式规则；
        ///    若日后往某张表里塞进另一张也有的技能，**后者静默覆盖前者**——故新增技能项必须归口一处。
        /// ⚠️ **等级 / 属性 / 专精不重算**：`HeroDeveloper.SetInitialLevelFromSkills()` /
        ///    `DistributeUnspentFocusPoints()` 都是 **internal**（调不到）。造人时游戏已按**壳里的战斗八项**
        ///    反推过一次（Σ 540）⇒ 等级 / 属性比"按 Σ1920 反推"**略低但有界**，属**保守**偏差，
        ///    不会造出超强 NPC。要精确对齐需另补常数（刻意未做，见 docs/设计-立族NPC加点表.md §6）。
        /// </summary>
        private static string ApplyComposedSkills(Hero hero, CultureObject culture, NpcRole role, CombatProfile combat)
        {
            if (hero == null) return "技能未写（hero 为 null）";

            var civil = CivilProfileOf(role);
            var combatTable = CombatTable(combat);
            var civilTable = CivilTable(civil);
            var naval = RollNavalSkills(culture);

            try
            {
                hero.ClearSkills();
                // **P2-23（2026-10-01 交叉审核）**：**连壳模板可能残留的 perk 一并清掉** ——
                // `ClearSkills()` / `SetSkillValue()` 只碰 `Hero._heroSkills`（反编译实证），而 perk 是逐条
                // 记在 `Hero._heroPerks` 上的 ⇒ 壳模板带进来的 perk 会**与新技能错配**（例如"弓 25 解锁"的
                // perk 挂在弓被改成 5 的英雄身上）。清空之后由 `GrantPerksForSkills` 按新技能重补。
                hero.ClearPerks();
                foreach (var kv in combatTable) if (kv.Key != null) hero.SetSkillValue(kv.Key, kv.Value);
                foreach (var kv in civilTable) if (kv.Key != null) hero.SetSkillValue(kv.Key, kv.Value);
                if (naval != null)
                    foreach (var kv in naval) if (kv.Key != null) hero.SetSkillValue(kv.Key, kv.Value);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 技能合成失败（{hero.Name}）：{ex.GetType().Name}: {ex.Message}");
                return $"技能合成**失败**（战斗面 {combat} / 内政面 {civil}）——见上一行日志";
            }

            // **P2-23（2026-10-01 交叉审核）**：技能写完后**按最终技能值补 perk**（壳模板残留的 perk 已在上面清掉）。
            var finalSkills = new Dictionary<SkillObject, int>();
            foreach (var kv in combatTable) if (kv.Key != null) finalSkills[kv.Key] = kv.Value;
            foreach (var kv in civilTable) if (kv.Key != null) finalSkills[kv.Key] = kv.Value;
            if (naval != null) foreach (var kv in naval) if (kv.Key != null) finalSkills[kv.Key] = kv.Value;
            GrantPerksForSkills(hero, finalSkills);

            int sumCombat = combatTable.Values.Sum();
            int sumCivil = civilTable.Values.Sum();

            // **预算配平保险丝**（2026-09-25）：两张表的 Σ 必须各自等于预算，否则"改数值时漏配平"
            // 会让 NPC 强弱**无声漂移**（Σ 涨了=凭空变强，Σ 掉了=变弱），而这种漂移在游戏里看不出来。
            if (sumCombat != CombatBudget || sumCivil != CivilBudget)
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] ⚠️ 技能表预算不符：战斗 {sumCombat}/{CombatBudget}、内政 {sumCivil}/{CivilBudget}"
                    + $"（战斗面 {combat} / 内政面 {civil}）——改数值时忘了配平，强弱会漂，请对照 CombatTable / CivilTable");

            string head = $"战斗面 {combat}(Σ{sumCombat})＋内政面 {civil}(Σ{sumCivil})＝Σ{sumCombat + sumCivil}";
            if (naval == null)
                return head + "｜海战 未发（非诺德 或 未装 War Sails）";

            return head
                 + $"｜海战额外 {string.Join("+", naval.Select(kv => $"{kv.Key.StringId} {kv.Value}"))}"
                 + $"（Σ{naval.Values.Sum()}）";
        }

        /// <summary>`Campaign.NameGenerator` 是 **`internal`**（`Campaign.cs:464`），MOD 在外部程序集够不着
        /// ⇒ 只能反射取。缓存在静态字段上（属性本身不会换实例）。</summary>
        private static readonly PropertyInfo NameGeneratorProp =
            typeof(Campaign).GetProperty("NameGenerator",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        /// <summary>`Clan.Tier` 的**私有 setter**（见 <see cref="Found"/> ⑦ 处说明：该属性外部只读）。</summary>
        private static readonly PropertyInfo TierProp =
            typeof(Clan).GetProperty("Tier",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>
        /// 设家族等级——走 `Tier` 的 **private setter**。
        /// 那里自带 `[MinClanTier, MaxClanTier]` 钳位，故调用方**不必**再自行做范围检查。
        /// </summary>
        private static void SetClanTier(Clan clan, int tier)
        {
            if (clan == null) return;
            try
            {
                var setter = TierProp?.GetSetMethod(nonPublic: true);
                if (setter != null)
                    setter.Invoke(clan, new object[] { tier });
                else
                    RoundtableDiagnostics.LogError(
                        "[立族·成立] 设 Tier 失败：取不到 Clan.Tier 的 setter（家族将保持默认等级）");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 设 Tier 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **按文化造一面新家族旗**（2026-09-21 新增，修"每次立族旗帜都是同一个"）。
        ///
        /// 口径（用户 2026-09-21 指定）：**按文化类型选 → 去重 → 随机 → 中立兜底**。
        ///
        /// **为什么只换"图标"、不自己安排配色**：⑥ 紧接着就 `newClan.Kingdom = kingdom`，而原生
        /// `Clan.UpdateBannerColorsAccordingToKingdom()`（`Clan.OnKingdomChanged` 内调、读档时还会再调一次）
        /// 会把旗帜**配色刷成王国配色**（`ChangePrimaryColor` / `ChangeIconColors`）——
        /// 见本文件 ⑤ 的留档。⇒ 配色本来就"随王国"，同国各家族之间**能长期区分的只有图标**（与底纹）。
        /// 故图标取**文化**池，这正是用户要的"按文化类型选"。
        ///
        /// **建旗写法抄原生 `Clan.CreateSettlementRebelClan`**（本机反编译实证）：
        /// `Banner.CreateOneColoredBannerWithOneIcon(banner.GetFirstIconColor(), banner.GetPrimaryColor(), iconMeshId)`
        /// ——原版自己就用"**指定图标 + 单色底**"造家族旗，本方法只把图标换成"按文化去重后随机"。
        ///
        /// **2026-09-21 修玩家报的"标志上下颠倒"**：实证根因**不是定位**——
        /// `CreateOneColoredBannerWithOneIcon` 出来的旗是 `rotationValue 0 / mirror false`，图标 512 居中于
        /// (764,764)，与 6 国（`spcultures.xml faction_banner_key`）及诺德（`NavalDLC/kingdoms.xml`）的家族旗
        /// **完全同构**，不可能"上下颠倒"。颠倒来自**建旗整方法抛异常后退回
        /// `Banner.CreateRandomClanBanner`**：那套走 `CentralPositionedOneIcon`，是**随机镜像 + 随机旋转**
        /// （rotationValue 0.25/0.5/0.75，反编译实证），0.5 即 180°。⇒ 见下方 ① ② 的两处收口。
        /// </summary>
        /// <param name="culture">母家文化，其 `PossibleClanBannerIconsIDs` 即"文化图标池"。</param>
        /// <param name="kingdom">只用来借底色（非 null，见 <see cref="Found"/> 的入参守卫）。</param>
        private static Banner CreateCultureBanner(CultureObject culture, Kingdom kingdom)
        {
            // ① 选图标：**单独兜异常**。
            //    去重要遍历 `Clan.All` 的**每一面**旗，而 `Banner.GetIconMeshId()` 内部是
            //    `_bannerDataList[1].MeshId`——**没有越界保护**（反编译 Banner.cs:218 实证），
            //    碰上"只有底纹、没有图标"的旗就会抛 `ArgumentOutOfRangeException`。
            //    **选图标失败绝不该拖垮整面家族旗**：整方法一旦抛出去，外层 catch 会退回
            //    `CreateRandomClanBanner`，那正是"标志上下颠倒"的来源。iconId 留 -1 ⇒ 见 ② 的哨兵约定。
            int iconId = -1;
            try
            {
                iconId = PickCultureBannerIconId(culture);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 选家族旗图标失败（文化 `{culture?.StringId}`），改用原版随机图标：{ex.GetType().Name}: {ex.Message}");
            }

            // ② 建旗：`iconMeshId == -1` 是**原版自己的哨兵**（`CreateOneColoredBannerWithOneIcon`
            //    内部对它自取随机图标，反编译 Banner.cs:336 实证），所以"取不到文化图标"时
            //    **继续走这条路**，而**不是**退回随机旗——这条路出来的旗 rotation 0 / mirror false，
            //    方向永远端正（图标 512 居中于 764,764，与 6 国 + 诺德家族旗同构）。
            try
            {
                var kingdomBanner = kingdom?.Banner;
                if (kingdomBanner != null)
                {
                    var banner = Banner.CreateOneColoredBannerWithOneIcon(
                        kingdomBanner.GetFirstIconColor(), kingdomBanner.GetPrimaryColor(), iconId);
                    RoundtableDiagnostics.LogError(iconId >= 0
                        ? $"[立族·成立] 家族旗：图标 {iconId}（文化 `{culture?.StringId}` 池内去重后随机）"
                        : $"[立族·成立] 家族旗：文化 `{culture?.StringId}` 池无可用图标，已用原版随机图标（方向仍端正）");
                    return banner;
                }

                // 没有王国旗可借色（`Found` 已守卫 kingdom 非 null，此处只作防御）：
                // 原版随机旗 + 覆盖文化图标（**至少图标是对的**）
                var fallback = Banner.CreateRandomClanBanner(MBRandom.RandomInt());
                if (iconId >= 0) fallback.SetIconMeshId(iconId);
                return fallback;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 造家族旗失败，退回原版随机旗：{ex.GetType().Name}: {ex.Message}");
                return Banner.CreateRandomClanBanner(MBRandom.RandomInt());
            }
        }

        /// <summary>
        /// 按"**文化池 → 去重 → 随机 → 中立兜底**"选一个家族旗图标 id；无任何候选时返回 -1。
        ///
        /// "已占用"口径 = 现有家族旗帜的**图标 mesh id**（`Banner.GetIconMeshId()`）。
        /// ⚠️ 必须读 `Clan.ClanOriginalBanner` 而**不是** `Clan.Banner`：反编译 `Clan.Banner` getter 实证，
        /// 当"本家族 == 王国统治家族"时它**返回王国旗**——那样会把一堆不同家族误判成同一面旗，去重全错。
        /// `ClanOriginalBanner` 取的是本家族自己那一面（可能为 null，已判空）。
        /// </summary>
        private static int PickCultureBannerIconId(CultureObject culture)
        {
            var used = CollectUsedBannerIconIds();
            var neutral = MBObjectManager.Instance?.GetObject<CultureObject>(NeutralCultureId);

            int iconId = PickUnusedIcon(culture?.PossibleClanBannerIconsIDs, used);
            if (iconId >= 0) return iconId;

            if (neutral != null && !ReferenceEquals(neutral, culture))
            {
                iconId = PickUnusedIcon(neutral.PossibleClanBannerIconsIDs, used);
                if (iconId >= 0)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 文化 `{culture?.StringId}` 的旗帜图标池已用尽，改用**中立文化**图标 {iconId}");
                    return iconId;
                }
            }

            // 文化池与中立池都被占满：**放弃去重**，优先保住"图标仍出自本文化"（观感 > 唯一性）
            iconId = PickAnyIcon(culture?.PossibleClanBannerIconsIDs);
            if (iconId < 0) iconId = PickAnyIcon(neutral?.PossibleClanBannerIconsIDs);
            if (iconId >= 0)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 文化与中立的旗帜图标池均已占满，本次**放弃去重**（图标 {iconId}）");
            }
            return iconId;
        }

        /// <summary>现有家族已占用的旗帜图标 id 集合（只读 `ClanOriginalBanner`，理由见上）。</summary>
        private static HashSet<int> CollectUsedBannerIconIds()
        {
            var used = new HashSet<int>();
            foreach (var clan in Clan.All)
            {
                var banner = clan?.ClanOriginalBanner;
                if (banner == null) continue;

                // ⚠️ **必须先量长度再取 id**：`Banner.GetIconMeshId()` 内部是 `_bannerDataList[1].MeshId`，
                //    **没有越界保护**（反编译 Banner.cs:218 实证）。原版确实存在"只有底纹、没有图标"的旗
                //    （小派系/模板派系的 `banner_key` 只写第一段，如 `24.193.116.1536.1536.768.768.1.0.0`），
                //    直接取就抛 `ArgumentOutOfRangeException` ⇒ `CreateCultureBanner` 整个失败 ⇒
                //    退回**随机镜像 + 随机旋转**的原版随机旗 ⇒ 玩家看到的"家族旗标志上下颠倒"。
                //    `GetBannerDataListCount()` 是 `Banner` 的 public 方法，用它判空最省事。
                if (banner.GetBannerDataListCount() > 1) used.Add(banner.GetIconMeshId());
            }
            return used;
        }

        /// <summary>从图标池里随机取一个**未被占用**的；池子为空、或全被占用时返回 -1。</summary>
        private static int PickUnusedIcon(MBReadOnlyList<int> pool, HashSet<int> used)
        {
            if (pool == null || pool.Count == 0) return -1;
            var free = new List<int>();
            foreach (var id in pool)
                if (id >= 0 && !used.Contains(id)) free.Add(id);
            return free.Count == 0 ? -1 : free[MBRandom.RandomInt(free.Count)];
        }

        /// <summary>忽略去重，从图标池里随机取一个（兜底用）；池子为空返回 -1。</summary>
        private static int PickAnyIcon(MBReadOnlyList<int> pool)
        {
            return (pool == null || pool.Count == 0) ? -1 : pool[MBRandom.RandomInt(pool.Count)];
        }

        /// <summary>
        /// **立族执行**——两级链的终点：御前会议批准后由 `ClanMotionUI.DecideApprove` 调用。
        ///
        /// 装配序列照《立族稿》§4.4.2（**原生权威写法**：`CreateCompanionToLordClan` 的装配顺序
        /// ＋ `Clan` 读档的随机旗写法）。**两条路径共用这一条**，差异只收口在"入口取人"与"封地来源"，
        /// 而这两件事**都已在动议里定好**（`MemberIds` / 审批方指定的封地），故此处不再分支。
        ///
        /// ⚠️ **多步外部副作用必须成事务**（红线）：建对象 → 入国 → 设领袖 → 广播，
        /// **任一步抛异常都整段回滚**——绝不允许留下 `Leader == null` 的**野家族**
        /// 污染 `Kingdom.Clans` 与一切政治集合（§4.4.2 末段）。
        ///
        /// ⚠️ **本方法不依赖 UI、不读界面状态**（Core 层红线）；返回 false 时调用方只需照常收尾。
        /// </summary>
        /// <param name="payInGold">
        /// **代价轨**（**双轨制 · 2026-09-21**）：true = **钱轨**（主家出 `SourceSupportGold`，封地由**君主**划）；
        /// false = **地轨**（封地**从主家自家封地拆** ⇒ 主家**不出钱**）。
        /// ⚠️ 由审批方（君主）决定，落在 `ClanMotionRecord.CostPaidInGold`；此处**显式入参**、不从动议反读。
        /// </param>
        public static bool Found(
            Kingdom kingdom, ClanMotionRecord motion, Settlement settlement, bool payInGold = true)
        {
            if (kingdom == null || motion == null || settlement == null) return false;

            var source = ClanMotionRegistry.ResolveClan(motion.SourceClanId);
            if (source == null)
            {
                RoundtableDiagnostics.LogError($"[立族·成立] 中止：动议 {motion.Id} 的来源家族已不存在");
                return false;
            }

            // 这次易主前的**原主**（封地回滚要还回去，见 Rollback）——必须在 ⑭ 之前取。
            var fiefOwnerBefore = settlement.OwnerClan;

            // **是否真的收钱**：钱轨才收；但主家**就是君主家族**时（ruling clan 自己分家），
            // "君主划地"与"主家出地"是**同一件事** ⇒ 再收钱等于"出地又出钱"，与用户口径（二者**择一**）
            // 冲突 ⇒ 这种情况按**地轨**结算（不收钱）。本段下面 ⓪ / ⑯ / 日志**全部**只用这一个判据。
            bool chargeGold = payInGold && kingdom.RulingClan != source;

            // ⓪ 主家代价（**双轨制 · 2026-09-21**）：新家族**必得一块封地**，而主家的代价**二选一**——
            //    · **地轨**：地**从主家自家封地拆**（主家不出钱）；· **钱轨**：地由**君主**划（主家出钱）。
            //    两条轨都是**硬约束**（同 ResolutionCost.CanAfford）⇒ 不满足就**在动任何东西之前**拦下，
            //    免得"建到一半才发现"而白走一趟回滚（回滚能退钱还地，但总不如压根不建）。
            if (payInGold)
            {
                if (chargeGold && !SourceCanAffordSupport(source))
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 中止：**钱轨**但主家 {source.Name} 付不起资金支援 {SourceSupportGold}"
                        + $"（族长 {source.Leader?.Name} 持有 {SourceWealth(source)}）——动议 {motion.Id} 未执行");
                    return false;
                }

                // 钱轨的封地**必须出自君主自有封地**——否则"主家出钱、君主却没出地"，账对不上。
                if (settlement.OwnerClan != kingdom.RulingClan && settlement.OwnerClan != source)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 中止：**钱轨**的封地须由**君主**划出，而 {settlement.Name}"
                        + $" 现属 {settlement.OwnerClan?.Name}（君主 {kingdom.RulingClan?.Name}）"
                        + $"——动议 {motion.Id} 未执行");
                    return false;
                }
            }
            else
            {
                // 地轨：那块地必须**此刻仍在主家手里**（动议提出后可能被打走 / 已被别的分配拿走）。
                // ⚠️ **不静默降级成钱轨**：代价的性质变了（出地 vs 出 5 万第纳尔），必须由审批方重新决定。
                if (settlement.OwnerClan != source)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 中止：**地轨**拟拆的 {settlement.Name} 已不在主家 {source.Name} 手里"
                        + $"（现属 {settlement.OwnerClan?.Name}）——动议 {motion.Id} 未执行；"
                        + "如需改走钱轨，须由审批方**重新裁决**");
                    return false;
                }

                // 拆出去之后主家不能变成**无地家族**（§4.9 C-1：必须给原家族留一块）。
                // ⚠️ 门槛与**提议期**同源（<see cref="SourceCanOfferFief"/> = <see cref="SourceOfferFiefMinFiefs"/>）：
                //    地轨判据<u>不能</u>比**家主自称拿得出地**的那条更松，否则会出现"动议带了地、
                //    执行时才发现拆完只剩 1 块"的错位（那时只能中止 + 回滚，白走一趟）。
                //    此处是**易主前**的计数 ⇒ 要求 ≥ 门槛，才等价于"拆完仍余 ≥ 门槛 − 1 块"。
                if (SourceOwnFiefs(source).Count < SourceOfferFiefMinFiefs)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 中止：**地轨**拆出 {settlement.Name} 后主家 {source.Name} 封地过少"
                        + $"（现有 {SourceOwnFiefs(source).Count} 块，不足门槛 {SourceOfferFiefMinFiefs}，§4.9 C-1 须留一块）"
                        + $"——动议 {motion.Id} 未执行");
                    return false;
                }
            }

            // 随迁成员：动议里存的是 StringId，此刻回解析（人可能已阵亡 / 已被移出队伍）
            var members = new List<Hero>();
            foreach (var hid in motion.MemberIds ?? new List<string>())
            {
                var h = ClanMotionRegistry.ResolveHero(hid);
                if (h != null) members.Add(h);
            }
            if (members.Count == 0)
            {
                RoundtableDiagnostics.LogError($"[立族·成立] 中止：动议 {motion.Id} 的随迁成员已全部不在");
                return false;
            }

            // **执行期复查：拆出后源家族仍须留一个完整家庭**（**2026-09-26 收口**）。
            // 提议期已在两处把关（A 路径 `PickCouple` / B 路径 `ClanMeetingUI.CreateFoundMotion`）；
            // 这里补的是**动议提出后那 3 天窗口里的状态漂移**（有人阵亡 / 再婚 ⇒ 家庭数变了）。
            // ⚠️ 触发条件与提议期**逐字同规**："**本来有、迁完没了**"（`before ≥ 1 && after < 1`），
            //    **不是** `after < 1`——后者会在"源家族本来就没有完整家庭"时误拦（那时随迁者多是无家的
            //    同伴，根本不是在掏空家庭，而"禁止孤身贵族立族"会把 B 路径直接堵死）。
            // ⚠️ 失败**沿用既有预检的处置**（与上面地轨两条同规）：**不执行 → 退回待批**，不另造机制。
            //    条件若已永久消失，重试会继续失败、直至时效作废；若只是本次人选不合适，重试即可能通过。
            int familiesBefore = CountIntactFamilies(source);
            int familiesAfter = CountIntactFamilies(source, members);
            if (familiesBefore >= 1 && familiesAfter < 1)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 中止：拆出后主家 {source.Name} 将**不剩一个完整家庭**"
                    + $"（完整家庭 {familiesBefore} → {familiesAfter}｜随迁 {members.Count} 人："
                    + $"{string.Join(",", members.Select(m => m.Name?.ToString()))}）"
                    + $"——动议 {motion.Id} 未执行；如需继续，应由提议方**改选一户**再提");
                return false;
            }

            // ③ 用哪门文化：**认家主（新族长）的文化**（**2026-09-25 订正**）。
            //
            //    ⚠️ **旧口径 `source.Culture`（母家文化）是错的**——它默认"家主 = 母家一员、文化同源"，
            //    而有三条路能打破这个假设（用户 2026-09-25 实机命中的是第 ② 条）：
            //      ① **外嫁 / 入赘**：家主本人是外族嫁进来的，族谱上仍属本家；
            //      ② **B 路径（玩家指派同伴）**：同伴可以是**任意文化**——用户家族是诺德、指派的却是
            //         **库赛特同伴** ⇒ 旧口径下**新族名 / 家族旗 / 三名注入 NPC 全按诺德生成，而家主是库赛特**
            //         （用户原话："不能家主是库塞特文化的，家里其他人还是诺德人"）；
            //      ③ 立族前文化被改动的其它罕见路径。
            //    ⇒ 现在**认家主本人**：`members[0]` 既是 ⑧ 的第一位随迁者、又是 ⑩ `SetLeader(migrated[0])`
            //    的那一位（`BuildMigrateSet` 把主候选放在首位，见其注释）⇒ **它就是新族长**。
            //    ⚠️ 拿不到时退回母家文化：下游 `GenerateClanName` / `PickTemplatesForCulture` 都不接受 null。
            //    ⚠️ **随迁的真实英雄一律不动文化**（他们带着自己的出身文化进来，改名 / 改貌 / 改文化都不做）；
            //    本条**只管新家族的族性**：族名、家族旗、`Clan.Culture`、以及**我们凭空造的 3 名定制 NPC**。
            var culture = members[0].Culture ?? source.Culture;

            Clan newClan = null;
            var migrated = new List<Hero>();
            var injected = new List<Hero>();
            int supportPaid = 0;      // ⑯ 实付的资金支援额（回滚时按此原路退款）

            try
            {
                // ① 建对象（只建并注册进 CampaignObjectManager；名字 / 文化 / 旗帜 / 归属一概不设）
                string newClanId = $"clanfound_{source.StringId}_{motion.ProposedDay}";
                newClan = Clan.CreateClan(newClanId);

                // ①.5 ⚠️⚠️ **必须先落一个非空占位名，才能去取名** —— 这是本方法最要命的一处时序：
                //   `Clan.CreateClan` 只建对象、**立刻**把它注册进 `CampaignObjectManager`
                //   （⇒ 它**立刻**出现在 `Clan.All` 里），但名字一概不设（`Name` 仍是 **null**）。
                //   而 `NameGenerator.GenerateClanName` 内部要遍历 `Clan.All` 做重名加权：
                //       `Clan.All.Count(t => t.Name.Equals(clanNameElement))`
                //   ⇒ **撞上自己这个 null 就当场 NRE**。
                //   2026-09-21 实测后果：一个空名家族把 **"取名"与"注入定制 NPC"（内部同样要取名字）
                //   一起打挂**（三个 NRE），并让百科家族页在 `clan.Name.ToString()` 处崩溃
                //   ⇒ 玩家看到的就是"**一开和新家族相关的页面就卡死**"。
                //   占位名用 **StringId 本身**：唯一、且一眼看得出是内部标识——万一取名再失败，
                //   玩家看到的是**明显的异常值**，而不是一个像模像样的假名（那样更难发现）。
                var placeholder = new TextObject(newClanId);
                newClan.ChangeClanName(placeholder, placeholder);

                // ② 随机取名（原生权威：NameGenerator 加权随机，尽量不与现存家族重名）
                //    ⚠️ 必须传**真实据点**：瓦兰迪亚族名模板含 {ORIGIN_SETTLEMENT}，传 null 直接 NRE。
                var clanName = GenerateClanName(culture, settlement);
                if (clanName != null) newClan.ChangeClanName(clanName, clanName);
                else RoundtableDiagnostics.LogError("[立族·成立] 取名失败，沿用原生空名（不阻断成立）");

                // ③ 文化
                newClan.Culture = culture;

                // ④ 家族旗（2026-09-21 重写：**按文化选图标 → 去重 → 随机 → 中立兜底**）
                //    ⚠️ 旧写法 `Banner.CreateRandomClanBanner(DeterministicSeed(newClanId))` 的**出发点就是错的**：
                //    "同一 ClanId 得到同一面旗（便于复现）"这条诉求，与玩家要的"**每次立族都不一样**"直接冲突——
                //    只要 ClanId 撞车（同一天、同一母家再立一次族），旗帜必然逐位相同，而随机旗一旦撞车
                //    在观感上就是"每次都用同一个"。新口径与实现见 CreateCultureBanner。
                newClan.Banner = CreateCultureBanner(culture, kingdom);

                // ⑤ ⚠️ **不手工回填"地图色三字段"**——《立族稿》§4.4.1 说要回填，但 2026-09-21 反编译实证：
                //    那三个字段（`BannerBackgroundColorPrimary` / `...Secondary` / `BannerIconColor`）
                //    都是 **`private uint`**，**外部根本赋不了值**；且它们只在
                //    `UpdateBannerColorsAccordingToKingdom` 的"**`Kingdom == null`**"分支里才参与显示——
                //    而本路径 ⑥ 立刻入国，该函数随即走 `Kingdom != null` 分支、**直接按王国配色刷
                //    `Banner` 对象本身**（`ChangePrimaryColor` / `ChangeIconColors`），三字段不参与。
                //    ⇒ 照文档回填既编译不过、对最终呈现也无影响。**留档备查。**

                // ⑥ 入国（public setter 自带全套副作用：AddClanInternal / OnHeroAdded / 领地与部队登记 /
                //    **旗色按王国配色刷新**（内部调 UpdateBannerColorsAccordingToKingdom）/ 记 LastFactionChangeTime）
                newClan.Kingdom = kingdom;

                // ⑥.5 **退盟保护期**（**降触发面 ②** · B 项 · 2026-09-26）——新家族在
                //     `LeaveProtectionDays` 天内不得退盟（原版 `Clan.ShouldStayInKingdomUntil`，
                //     **反射实证 get / set 均 public**、类型 `CampaignTime`；工厂 `CampaignTime.DaysFromNow`）。
                //     实证由来：用户那一族 `巴努·亚塔什` 09-25 23:17 成立、**13 小时后**就退了瓦兰迪亚
                //     （`Kingdom = null`）而当时**该家族无首领** ⇒ 原版 `OnClanChangedKingdom` 空首领必崩，
                //     被「退盟加固」补丁拦下（`council_debug.log` L108268）——本行是**从源头**少制造这种局面。
                //     ⚠️ **刻意排在 ⑥ 之后**：入国是一整套副作用（`EnterKingdomInternal` 等），本字段放在
                //     **最后设**可确保不被入国流程中的任何写入覆盖（顺序写反会**静默失效**：字段被覆盖 ⇒
                //     保护期等于没设，且日志上完全看不出来）。
                newClan.ShouldStayInKingdomUntil = CampaignTime.DaysFromNow(LeaveProtectionDays);

                // ⑦ 等级 = 2（**用原生常数，不写魔数**；这是口径 7 的必要条件，不是装饰值）
                //    ⚠️ `Clan.Tier` 实为 **`public int Tier { get; private set; }`——外部只读**
                //    （《立族稿》§4.5 写"public 可写"，是把它"**类内部**可写"误读成了公开可写；
                //      2026-09-21 反编译实证：`_tier` 全类只有 Tier 的 private setter 这一个赋值点）。
                //    原生两条建族路径能"直接赋值"是因为它们在 `Clan` 类**内部**；MOD 在外部，
                //    故只能反射调那个 private setter。**这是本路径第二处也是最后一处反射。**
                SetClanTier(newClan,
                    Campaign.Current?.Models?.ClanTierModel?.CompanionToLordClanStartingTier ?? 2);

                // ⑧ 迁移来源成员（**必须排在 ⑫ 之前**）
                foreach (var h in members)
                    if (MigrateHero(h, newClan, source)) migrated.Add(h);

                if (migrated.Count == 0)
                    throw new InvalidOperationException("随迁成员一个都没迁成");

                // ⑩ 设领袖（内部 leader.Clan = this）
                newClan.SetLeader(migrated[0]);

                // ⑩.5 **族长唯一化护栏**（**2026-09-28 · 用户口径**）：一个英雄**只能是**一个家族的族长。
                //      ⚠️ 病根就在这一行附近：迁移只改了**英雄本人的 `Clan`**，**没有清原家族的 `_leader` 指针**
                //      ⇒ 若 `migrated[0]` 原本还是别家的族长（2026-09-25 的 `约戎` 即是），当场就成了"一人两家"
                //      （实机后果：南帝国「波罗斯」30 个游戏年无人管理）。
                //      ⚠️ 源头已由 2026-09-26 的三条硬判据堵住（**涉及族长的家庭整户不可分**），
                //      这里是**保险丝**：真出现"他还在别家当家"，**当场把那一家的族长换成本族活人**。
                ClanFoundationEngine.EnsureLeaderUnique(newClan.Leader);

                // ⑪ 贵族标记（原生同伴晋升路径必设 true）
                newClan.IsNoble = true;

                // ⑫ 主页据点——**必须在 ⑧ 之后**：它遍历 `Heroes` 更新各人的 homeSettlement，
                //    新家族 `Heroes` 若还是空的，一个都更新不到（§4.4.2 顺序订正 ①）
                newClan.SetInitialHomeSettlement(settlement);

                // ⑨ 注入 3 名定制 NPC（口径一：不论随迁几人，一律再注入 3 名 ⇒ 成年保底恒 ≥ 3）
                //    ⚠️ **顺序沿革**：本步曾从原位置（⑧ 之后）挪到 ⑫ 之后；2026-09-21 二次实机取证后，
                //    **"挪到据点之后"并不是那次 NRE 的解法**——真正的炸点不在这里，故位置仅供参考。
                //
                //    真正的根因（实机堆栈 + 反编译求证）：`HeroCreator.CreateSpecialHero` 的装配顺序是
                //    **先 `hero.Clan = clan`（→ 立刻进 `clan.AliveLords`）、后取名**；取名要走
                //    `NameGenerator.CalculateNameScore` 拿候选名跟 **`hero.Clan.AliveLords`** 逐个比对：
                //      `name.HasSameValue(item.Name)`／`name.HasSameValue(item.FirstName)`
                //    而 `TextObject.HasSameValue` ＝ `Value == to.Value`（不对实参做 null 保护），
                //    新英雄此刻的 `Name`／`FirstName` **还是 null**（尚未 `SetName`）⇒ **NRE**。
                //      `CalculateNameScore → SelectNameIndex → GenerateHeroFirstName → CreateSpecialHero`
                //    结果就是 **3 名定制 NPC 一个都造不出来**（成年保底落空），
                //    且崩在取名里 ⇒ `SetName` 永不执行 ⇒ **留下"空名英雄"**（百科英雄页随之每次必崩）。
                //    ⇒ 根治点不在调用顺序，而在取名链路的空引用加固：
                //      `HarmonyPatches/TextObjectNullGuardPatch.cs`（只在实参为 null 时接管，
                //      语义上"没有名字"本就与任何名字都不相同）。
                //
                //    仍然保留在 ⑫ 之后：注入者不在 `SetInitialHomeSettlement` 的"遍历 Heroes 更新
                //    homeSettlement"名单里——但 `Hero.HomeSettlement` 是**惰性求值**的
                //    （`_homeSettlement == null` 时自行 `UpdateHomeSettlement()`），首次访问即算对，
                //    故此顺序既无必要也无害，不再作为"修复手段"记录。
                injected.AddRange(InjectCustomNpcs(newClan, culture, settlement));

                // ⑬ 系统广播（不调则百科 / AI / 各 campaign behavior 不认这个家族）
                CampaignEventDispatcher.Instance.OnClanCreated(newClan, false);

                // ⑭ 封地划拨——**必须在 ⑬ 之后**：未广播前家族尚未被各 behavior 认领，
                //    此时易主等于给"影子家族"发地（§4.4.2 顺序订正 ②）
                ChangeOwnerOfSettlementAction.ApplyByDefault(newClan.Leader, settlement);

                // ⑭.5 **与分封圆桌对账**（**2026-09-28**）：这块地**可能还挂在"待处置表"里**
                //      （若它先前是一次真实攻城的战果、圆桌尚未落槌）⇒ 必须**当场撤下**，否则每日
                //      `FiefAuctionEngine.ReassertCrownOwnership` 会把它拉回王室、再由圆桌拍给别家
                //      ⇒ 新家族**刚拿到地就变无地**（实机：`芬·布拉查` 14:06:46 成立拿到「雷索斯堡」，
                //      14:09:31 被拉回王室、14:14:13 被 `森民` 拍走 ⇒ 14:10:49 `[族观测]` 封地=0）。
                //      ⚠️ 顺序：必须在 ⑭ 易主**之后**（此时归属者才是新家族，日志读得出真值）。
                FiefAuctionEngine.CancelPendingDistribution(
                    kingdom, settlement, newClan, "立族授地即落定（地轨/钱轨同规）");

                // ⑮ 族长独立化（2026-09-21 新增）——**脱队 ＋ 给族长建一支领主队伍**。
                //    **必须放在这里**：B 路径族长来自**玩家队伍**，⑧ 迁移只改了他的 Clan / Occupation，
                //    人还在 `MobileParty.MainParty` 花名册里 ⇒ 进场景仍跟在玩家身边，不像独立贵族。
                //    ⚠️ 顺序理由：本步一旦能让 `Clan` / `Occupation` 变更失效就会破坏一致性，
                //    故**排在 ⑬ 广播与 ⑭ 易主之后、记账之前**——此处之后已无会抛异常的关键装配，
                //    方法内部亦全程 try-catch 不抛（失败只是"没队伍"，不该拖累整段立族）。
                IndependentizeClanLeader(newClan, migrated, settlement);

                // ⑯ 主家代价结算（**双轨制 · 2026-09-21**）——**排在最后**：此处之后已无会抛异常的关键装配。
                //    · **钱轨**（`chargeGold`）：主家族长**转出** `SourceSupportGold` 给新家族族长——
                //      封地已在 ⑭ 由**君主**划出（`settlement` 就是君主名下那块），主家的代价落在钱上；
                //    · **地轨**：`settlement` **就是主家自家拆出的那一块**（⑭ 已易主）⇒ **分文不取**——
                //      主家的代价已经付在"家里少一块地"上；再收钱就是"出地**又**出钱"，
                //      与用户口径（**二择一**）相悖，故地轨**一律不转账**。
                //    ⚠️ 转的是**族长的个人金库**：`Clan.Gold` 只读，扣费只能走 `Hero.ChangeHeroGold`。
                if (chargeGold)
                {
                    supportPaid = PaySourceSupport(source, newClan);
                }
                else
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·代价] **地轨**：主家 {source.Name}（族长 {source.Leader?.Name}）"
                        + $"拆出自家封地 {settlement.Name} 予新家族 {newClan.Name} ⇒ **主家不出钱**"
                        + $"｜拆分后主家自有封地 {SourceOwnFiefs(source).Count} 块（§4.9 C-1 须留一块）");
                }

                // ———— 记账（只作事后追溯与验收读数，不参与任何判定）————
                int day = (int)CampaignTime.Now.ToDays;
                int adults = CountAdults(newClan);
                var record = new ClanFoundationRecord
                {
                    // **P0-3（2026-10-01 交叉审核）**：必须记**实际** StringId，不能记"请求 id"——
                    // `Clan.CreateClan` 首行即 `FindNextUniqueStringId<Clan>(...)`，**撞号会自动加数字后缀**。
                    // 记请求 id 的后果：真家族（`..._1`）**不入账** ⇒ 保命补丁 `IsOurs` 判"不是我们的"（真家族
                    // 失去 28 天兜底）、自救/自愈/观测/分封认领全部作用在**僵尸壳**上，而僵尸壳还永久占 id。
                    NewClanId = newClan.StringId,
                    SourceClanId = source.StringId ?? "",
                    LeaderHeroId = newClan.Leader?.StringId ?? "",
                    GrantedSettlementId = settlement.StringId ?? "",
                    FoundedDay = day,
                    Tier = newClan.Tier,
                    MotionId = motion.Id ?? "",
                    AdultCountAtFounding = adults,
                    // **成立当时的王国**（2026-09-26 新增）：立族限速按它计数——不能拿 `newClan.Kingdom` 现算，
                    // 家族后来会退盟 / 转投，那样"同一份存档两次求值"就会不同（违反可复现口径）。
                    KingdomIdAtFounding = kingdom.StringId ?? "",
                };
                foreach (var h in migrated) if (h?.StringId != null) record.MigratedMemberIds.Add(h.StringId);
                foreach (var h in injected) if (h?.StringId != null)
                {
                    record.InjectedNpcIds.Add(h.StringId);
                    // **P3 §6.5（2026-10-01 交叉审核）**：**造人时即登记"性格已按新口径处理"** ——
                    // 此后 `HealInjectedNpcKnowledge` 的第 ⓷ 步只看登记、不再用"负值个数"反推重刷
                    // （那个数值会被玩法改动 ⇒ 每次读档都会覆盖玩家的世界演化）。
                    // 语义与理由见 `ClanFoundationRecord.TraitHealedNpcIds` 的注释。
                    record.TraitHealedNpcIds.Add(h.StringId);
                }
                ClanFoundationRegistry.Add(record);

                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 「{newClan.Name}」｜Tier={newClan.Tier}｜Kingdom={kingdom.Name}"
                    + $"｜族长 {newClan.Leader?.Name}｜随迁 {migrated.Count} 人 ＋ 注入 {injected.Count} 名定制 NPC"
                    + $"｜成年 {adults} 人｜封地 {settlement.Name}（OwnerClan={settlement.OwnerClan?.Name}）"
                    // 文化留痕（2026-09-25 订正）：**认家主**之后必须能一眼核对"族性是否跟家主走"，
                    // 故把"采用的族性 / 家主是谁 / 母家文化"三者一并打印（红线 4：打印真正算出的值）。
                    + $"｜**族性文化 {culture?.StringId}（认家主 {members[0]?.Name}／母家 {source.Culture?.StringId}）**"
                    + $"｜成立日 {day}｜由动议 {motion.Id} 执行"
                    // 退盟保护期留痕（2026-09-26）：**读回字段本身**（而不是打印 `day + 常量`）——
                    // 这样"字段真被写进去了"当场可验（若 ⑥.5 的顺序写错、被入国流程覆盖，读数会立刻对不上）。
                    + $"｜**退盟保护至第 {(int)newClan.ShouldStayInKingdomUntil.ToDays} 天**"
                    + $"（成立第 {day} 天 ＋ {LeaveProtectionDays}）"
                    + (chargeGold
                        ? $"｜**钱轨**：主家资金支援 {supportPaid}/{SourceSupportGold}（{source.Name} → {newClan.Name}）"
                        : $"｜**地轨**：主家出地（{source.Name} 拆 {settlement.Name}），不出钱"));

                // **初始关系生成**（§4.12 · **2026-09-27 用户拍板六条**）：把"新家族对外一片空白"填成
                // **自然生成的关系**（源家族私盟 → 战争状态 → 性格耦合 三遍；源家族侧固定 +50）。
                // ⚠️ 位置：**必须在本行之前的所有归属/族长设定之后**（要用 `newClan.Leader`，⑩ 已设），
                //    且**在下方公告之前**（公告要念"新家族对玩家家族的态度"）。
                // ⚠️ 失败只留痕、**不影响立族本身**（异常在方法内部兜住，已建出的家族不回滚）。
                GenerateInitialRelations(kingdom, source, newClan, migrated);

                // **成立公告**（**2026-09-27 用户要求**）。用户原话："新家族建立以后我只是认识了新家族的新 NPC 成员，
                // 但是**我不知道具体是哪个国家的哪个家族成立了**"。
                // 根因：此前立族对玩家只有两处输出——`MarkKnownToPlayer`（把 NPC 加进"已知悉"名单 ⇒ 头像不再空白）
                // 与**日志**（`LogError` 只写文件）。于是玩家"认识了几个人"，却**没有一条消息告诉他谁在哪儿立了家**。
                // ⇒ 这里补一条**面向玩家的公告**，五项齐全（王国 ＋ 新家族 ＋ 母家 ＋ 族长 ＋ 封地）——
                //   缺任何一项都回答不了"**哪个国家的哪个家族**"这个问题。
                // ⚠️ **仅在不涉及玩家自家时播**：玩家自己提的立族（B 路径 / 族中动议）他本已一屏屏点过，
                //    而且 `ExecuteMotion` 末尾已按轨回报（`motion_ruler_approved_fief` / `_gold`）⇒ 再播一次是重复打扰。
                // ⚠️ 频率安全：立族是**低频大事件**（实测 ≈ 1 家/天量级），全图播报不会刷屏
                //    （这正是它不同于"私盟缔结"那种高频事件的地方）。
                if (source != Clan.PlayerClan)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_clan_founded",
                        kingdom.Name, newClan.Name, source.Name,
                        newClan.Leader?.Name?.ToString() ?? "?", settlement.Name,
                        // 第 6 项 = **新家族对你家的态度**（2026-09-27 用户拍板：只提这一句，
                        // 用 仇恨 / 敌视 / 中立 / 友善 / 热情 描述；取数见 §4.12 `RelationWithPlayerClan`）。
                        Localizer.Get(AttitudeKeyOf(RelationWithPlayerClan(newClan)))));

                return true;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 装配失败，**整段回滚**：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                Rollback(newClan, migrated, source, supportPaid, settlement, fiefOwnerBefore);
                return false;
            }
        }

        /// <summary>
        /// **迁移一名英雄到新家族**（§4.4.2 ⑧）。B 路径（同伴）与 A 路径共用这一份实现。
        ///
        /// ⚠️ **必做前置 `CompanionOf = null`**：同伴的 `Hero.Clan` getter 是 `CompanionOf ?? _clan`
        /// （`Hero.cs:501`），而 `Clan` 的 setter **只写 `_clan`、不碰 `_companionOf`** ⇒ 不清它就会
        /// "副作用全执行了、但读出来还是旧主家"，**家族缓存与实际归属当场分裂**（§九 风险 14）。
        /// 该 setter 会正确触发 `OnCompanionRemoved`，是原生支持的路径。
        /// </summary>
        private static bool MigrateHero(Hero hero, Clan newClan, Clan sourceClan)
        {
            if (hero == null || newClan == null) return false;
            try
            {
                if (hero.CompanionOf != null) hero.CompanionOf = null;

                hero.Clan = newClan;    // 原生迁移通道：内部清 homeSettlement → 旧 OnLordRemoved → 新 OnLordAdded → 广播

                // 同伴转领主：`Occupation` 是 private set，只能走 SetNewOccupation（Hero.cs:1349）
                if (hero.Occupation != Occupation.Lord)
                    hero.SetNewOccupation(Occupation.Lord);

                // 部队跟随：`LordPartyComponent` **只在初始化时**设 `ActualClan = Owner.Clan`，
                // **不会自动跟随迁移** ⇒ **他自己带的那支队伍**必须显式补（§4.4.1 副作用 ①）。
                //
                // ⚠️ **2026-09-21 实机订正（原写法有严重副作用）**：原代码只要
                // `hero.PartyBelongedTo != null` 就改 `ActualClan`。但 B 路径迁的就是**同伴**，
                // 而同伴的 `PartyBelongedTo` 正是 **`MobileParty.MainParty`** ⇒ 那一行等于
                // **把玩家队伍的家族归属改成了新家族**，而人**仍留在玩家队伍的花名册里**
                // （`MemberRoster` 一动没动）—— 玩家实测："被册封的 NPC 进场景还跟在我身边，
                // 没真正成为独立贵族"。
                // ⇒ 现在**只对"他自己当队长的队伍"改归属**；寄居在别人队伍里的成员，
                //    迁移阶段一概不动，统一交给 ⑮ 脱队（那里失败已不会触发回滚）。
                var party = hero.PartyBelongedTo;
                if (party != null && party.LeaderHero == hero && party.ActualClan != newClan)
                    party.ActualClan = newClan;

                return true;
            }
            catch (Exception ex)
            {
                // 记**全堆栈**：迁移失败会让"随迁人数"悄悄变少（实机出现过"动议 2 人、只迁成 1 人"），
                // 只有堆栈能指出是 `CompanionOf` / `Clan` / `SetNewOccupation` / `ActualClan` 哪一步挂的。
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 迁移 {hero.Name} 失败：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// **族长独立化**（2026-09-21 新增，§4.4.2 ⑮）——**脱队 ＋ 给他一支自己的领主队伍**。
        ///
        /// **为什么必须有**：B 路径（同伴）的族长是从**玩家队伍**里迁出来的，`MigrateHero`
        /// 只改了他的 `Clan` / `Occupation`，**人还留在 `MobileParty.MainParty` 的花名册里**
        /// ⇒ 实机表现："被册封的 NPC 进场景仍跟在玩家身边，不像真正的独立贵族"。
        /// 原版同伴转领主（`RemoveCompanionAction.RemoveCompanionDetail.ByTurningToLord`）之所以
        /// **刻意不清花名册**，是因为它假设那名同伴**本来就有自己的队伍**（同类的
        /// `ConvertPartyToLordParty` 就是为这条路径准备的）；而我们从玩家队伍里迁人，队伍得自己建。
        ///
        /// **两步都走原生通道，语义才对**：
        ///   ① **脱队**——把 `MemberRoster` 减 1。这是**唯一正确姿势**：`Hero.PartyBelongedTo` 是
        ///      **private set**，外部根本赋不了值；但罗册变动会回调
        ///      `PartyBase.OnHeroRemoved` → `MobileParty.OnHeroRemoved` → `Hero.OnRemovedFromParty`，
        ///      由原版自己把归属置 null（`Hero.cs:2244`）。**绝不反射去写 `_partyBelongedTo`**。
        ///   ② **建队**——`LordPartyComponent.CreateLordParty`，其
        ///      `InitializeLordPartyProperties` 会按 `owner.Clan.DefaultPartyTemplate` 配初始兵员，
        ///      并把 owner `AddElementToMemberRoster` 进新队伍（归属随之落到新队伍上）。
        ///
        /// **只给族长建队**：其余随迁成员脱队后**留在封地**（原版小家族的非族长成员同样如此），
        /// 免得一次凭空冒出好几支队伍。若他迁移时**本就带着自己的队伍**（`MigrateHero` 保住了），
        /// 则不重复建队。
        /// </summary>
        private static void IndependentizeClanLeader(Clan newClan, List<Hero> migrated, Settlement settlement)
        {
            // ——— ① 随迁成员：脱离"别人的队伍"（典型 = 玩家队伍）———
            foreach (var hero in migrated)
            {
                try
                {
                    if (hero == null) continue;
                    var party = hero.PartyBelongedTo;
                    // 他自己当队长的队伍已在迁移阶段改好归属，不动；这里只管"寄居在别人队里"的
                    if (party == null || party.LeaderHero == hero) continue;

                    var from = party.IsMainParty ? "玩家队伍" : ("原队伍「" + party.Name + "」");
                    party.MemberRoster.AddToCounts(hero.CharacterObject, -1);
                    RoundtableDiagnostics.LogError(
                        $"[立族·独立] {hero.Name} 已脱离{from}"
                        + $"｜PartyBelongedTo 现为 {(hero.PartyBelongedTo == null ? "null" : "已变更")}"
                        + $"｜旧队该兵员数 {party.MemberRoster.GetElementNumber(hero.CharacterObject)}");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·独立] {hero?.Name} 脱队失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            // ——— ② 族长：没有自己的队伍，就给他建一支 ———
            var leader = newClan?.Leader;
            if (leader == null) return;
            try
            {
                if (leader.PartyBelongedTo != null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·独立] 族长 {leader.Name} 已带队伍「{leader.PartyBelongedTo.Name}」，不重复建队");
                    return;
                }
                if (settlement == null)
                {
                    RoundtableDiagnostics.LogError("[立族·独立] 无封地可作集结点，族长暂不建队（留在原地）");
                    return;
                }

                // 集结点：**城门外**取一个"可通行且不在水里"的随机落点。
                // ⚠️ 不能直接用 `settlement.Position`（城中心）——`CreateLordParty` 内部只在传入点
                //    周围 `spawnRadius`（此处 1f）内找可达点，而 `FindReachablePointAroundPosition`
                //    还会把 maxDistance 再压到"到地图边界距离的一半"，因此实际采样圈近乎为 0：
                //    点一旦落在城内不可通行区或水面上，队伍就**生成即卡死、永远动不了**（2026-09-21 实测）。
                // 口径：
                //    · 圆心取 `Settlement.GatePosition`（城门，必在陆地，且是原版"聚落→地图"的出口）；
                //    · `NavigationType.Default`（陆上）会排除海洋面 ⇒ 天然"不在水里"；
                //    · 内部走 `GetPathDistanceBetweenAIFaces` 判可达 ⇒ 保证从城门口**走得到**该点；
                //    · 半径 4~10 个地图单位 = "城附近"但已离开城墙碰撞区；
                //    · 250 次采样全失败时原生返回圆心自身（= 城门口），仍是合法落点，不会比原来更差。
                var anchor = settlement.GatePosition;
                var spawnPosition = Helpers.NavigationHelper.FindReachablePointAroundPosition(
                    anchor, MobileParty.NavigationType.Default, 10f, 4f);
                if (!spawnPosition.IsOnLand) spawnPosition = anchor;   // 兜底：退回城门口（必在陆地）

                var lordParty = LordPartyComponent.CreateLordParty(
                    (leader.StringId ?? "clanfound_leader") + "_clanfound",  // 原生会再拼 "_party_1" 并保证唯一
                    leader,
                    spawnPosition,         // 城门外随机可达点（**不是**城中心）
                    1f,                    // spawnRadius：已在落点附近，取最小值即可
                    settlement,
                    leader);

                RoundtableDiagnostics.LogError(
                    $"[立族·独立] 已为族长 {leader.Name} 建立领主队伍「{lordParty?.Name}」"
                    + $"（{lordParty?.MemberRoster?.TotalManCount ?? 0} 人）"
                    + $"｜落点 ({spawnPosition.X:F1},{spawnPosition.Y:F1})（锚点 {settlement.Name} 城门"
                    + $" ({anchor.X:F1},{anchor.Y:F1})，偏移 ≥4 单位）"
                    + $"｜队伍实际位置 ({lordParty?.Position.X:F1},{lordParty?.Position.Y:F1})"
                    + $"｜在陆地 {lordParty?.Position.IsOnLand}");
            }
            catch (Exception ex)
            {
                // 不抛：队伍没建起来，比"整段立族回滚"轻得多，但必须留痕（否则又变成静默失败）
                RoundtableDiagnostics.LogError(
                    $"[立族·独立] 为族长 {leader.Name} 建领主队伍失败：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  外貌绑文化（2026-09-21 新增）——修"换了文化不换脸"
        // ══════════════════════════════════════════════════════════════════

        /// <summary>脸型插值的额外抖动幅度，取原版 `DefaultHeroCreationModel.GetStaticBodyProperties` 的同一数值。</summary>
        private const float CultureFaceVariation = 0.2f;

        /// <summary>
        /// **把新造 NPC 的外貌绑到母家文化**（2026-09-21 新增）。
        ///
        /// **根因**（本机反编译实证）：`HeroCreator.InitializeHeroFromSettings` 里那一行
        ///   `hero.StaticBodyProperties = … HeroCreationModel.GetStaticBodyProperties(hero, isOffspring)`
        /// 对"无父母"英雄走的是 `DefaultHeroCreationModel` 的无父母分支：
        ///   `FaceGen.GetRandomBodyProperties(race, isFemale, template.GetBodyPropertiesMin(true),
        ///                                    template.GetBodyPropertiesMax(true), 0, seed,
        ///                                    template.BodyPropertyRange.HairTags, …)`
        /// ⇒ **脸是在 min↔max 之间插值出来的**，而本 MOD 的模板 `<face>` **只写了一个 key**
        /// （min == max）⇒ 插值区间退化成一个点 ⇒ **七个文化的人脸完全一样**；
        /// 再叠加后备模板 B/C 把毛发标签写死成 `khuzait` / `empire` ⇒ 观感就是"换了文化不换脸"。
        ///
        /// **修法**（照抄原版 `HeroCreator.CreateRelativeNotableHero` 的口径——它也是"两个不同的人各出一端"）：
        ///   ① **上界 / 下界各取一名同文化、同性别的原版模板**，让插值区间天然落在"这个文化的人"的长相里；
        ///   ② **毛发标签直接用 `culture.StringId`**：这正是原版
        ///      `DefaultBodyPropertiesModel.GetHairIndicesForCulture` 内部做的事
        ///      （`FaceGen.GetHairIndicesByTag(race, gender, age, culture.StringId)`，两者等价）——
        ///      所以诺德拿到的是 DLC `skins.xml` 里 `nord` 标签的维京发型与络腮胡，帝国拿帝国的；
        ///   ③ 结果写回 **`hero.StaticBodyProperties`**（`SaveableProperty`，public setter，与原生同一处写），
        ///      并把 `Weight` / `Build` 一并取用，使 `hero.BodyProperties` 自洽。
        ///
        /// ⚠️ **绝不去改 `hero.CharacterObject.BodyPropertyRange`**：它是**模板级共享对象**
        /// （`CharacterObject.FillFrom` 只复制引用），一改会污染该模板造出的**所有**人并跨存档残留；
        /// 只写 hero 自己的 `StaticBodyProperties` 才是"每人一份"的正确粒度。
        /// （反编译还可见原生 `BasicCharacterObject.Deserialize` 在改标签前会先 `MBBodyProperty.CreateFrom`
        ///   造一份副本——同一个道理。）
        ///
        /// ⚠️ **失败不阻断**：外貌只是观感，比"少一个人"轻得多 ⇒ 记全堆栈后放行，沿用模板占位观感。
        /// </summary>
        private static void ApplyCultureAppearance(Hero hero, CultureObject culture)
        {
            if (hero == null || culture == null) return;

            try
            {
                var character = hero.CharacterObject;
                if (character == null) return;

                var refs = PickCultureFaceTemplates(culture, character.Race, character.IsFemale);
                if (refs.Count == 0)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 文化 `{culture.StringId}` 取不到同性别脸型参照模板，外貌沿用模板占位值");
                    return;
                }

                // 上/下界各随机一名（各自独立随机 ⇒ 同名文化不同人也能拿到不同区间）
                var lower = refs[MBRandom.RandomInt(refs.Count)];
                var upper = refs[MBRandom.RandomInt(refs.Count)];

                var body = FaceGen.GetRandomBodyProperties(
                    character.Race, character.IsFemale,
                    lower.GetBodyPropertiesMin(returnBaseValue: true),
                    upper.GetBodyPropertiesMax(returnBaseValue: true),
                    0, MBRandom.RandomInt(),
                    culture.StringId, culture.StringId,
                    lower.BodyPropertyRange?.TattooTags ?? string.Empty,
                    CultureFaceVariation);

                hero.StaticBodyProperties = body.StaticProperties;
                hero.Weight = body.Weight;
                hero.Build = body.Build;

                // 验收读数：文化 / 参照模板 / 毛发标签池 一起打 —— 下次只看这一行即可判定"换文化是否换了脸"。
                // ⚠️ 不打印"实际选中的毛发索引"：`BodyProperties` 把它们打包进 KeyPart1~8，
                //    公开面上**没有 getter**（反射实证），能拿到的是"该标签下允许的候选池"；
                //    打印池子规模同样能验收"诺德拿的是 nord 标签"，且不编数字（红线 4）。
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 外貌已绑文化 `{culture.StringId}`"
                    + $"｜脸型区间参照 {lower.StringId} ↔ {upper.StringId}"
                    + $"｜毛发标签 `{culture.StringId}`（{DescribeHairPool(character, culture.StringId)}）");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 按文化重设外貌失败（不阻断成立）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 只给日志用：数一下某标签下**发型 / 胡须 / 纹身**各有几个候选（失败返回 <c>?</c>，不影响外貌结果）。
        ///
        /// 为什么用 `FaceGen.GetHairIndicesByTag` 而不是去解析 `BodyProperties`：
        /// 选中的索引存在 `KeyPart1~8` 里，公开面没有 getter；而"标签 → 候选池"是公开 API，
        /// 池子非空即可证明"确实按该文化的标签在挑毛"，正是要验收的那件事。
        /// </summary>
        private static string DescribeHairPool(CharacterObject character, string tag)
        {
            try
            {
                int race = character.Race;
                float age = character.Age;
                int hair = (character.IsFemale
                    ? FaceGen.GetHairIndicesByTag(race, 1, age, tag)
                    : FaceGen.GetHairIndicesByTag(race, 0, age, tag))?.Length ?? 0;
                int beard = character.IsFemale
                    ? 0
                    : (FaceGen.GetFacialIndicesByTag(race, 0, age, tag)?.Length ?? 0);
                return $"发型候选 {hair} / 胡须候选 {beard}";
            }
            catch
            {
                return "候选池读取失败";
            }
        }

        /// <summary>
        /// 取"**同文化同性别**的脸型参照模板"清单。
        ///
        /// 数据源是 `CultureObject` 上由 `spcultures.xml` **显式列出**的三张表
        /// （`lord_templates` / `rebellion_hero_templates` / `notable_templates`），
        /// 而**不是**"扫全表再按 culture 过滤"——后者会把本 MOD 自己的模板也算进去，
        /// 而它们写死了同一个 key，等于**拿自己的脸当参照**，正是要修的病。
        /// </summary>
        private static List<CharacterObject> PickCultureFaceTemplates(CultureObject culture, int race, bool isFemale)
        {
            var result = new List<CharacterObject>();
            var seen = new HashSet<string>();
            var pools = new[]
            {
                culture.LordTemplates, culture.RebelliousHeroTemplates, culture.NotableTemplates,
            };

            foreach (var pool in pools)
            {
                if (pool == null) continue;
                foreach (var template in pool)
                {
                    if (template == null || string.IsNullOrEmpty(template.StringId)) continue;
                    if (seen.Contains(template.StringId)) continue;
                    if (!IsUsableFaceTemplate(template, race, isFemale)) continue;
                    seen.Add(template.StringId);
                    result.Add(template);
                }
            }
            return result;
        }

        /// <summary>
        /// 一个模板能否当脸型参照：**同类同性别**，且**脸 key 不是全零**。
        ///
        /// 后者防的是 `MBObjectManager` 的**占位对象**：`spcultures.xml` 里引用的对象若没加载成功
        /// （典型情形是 DLC 文化被引用、而对象本身缺失），读引用时会建一个空壳，它的脸是全零——
        /// 拿空壳当插值端会造出畸形脸。空壳通常连 `BodyPropertyRange` 都没有，故一并 try 住。
        /// </summary>
        private static bool IsUsableFaceTemplate(CharacterObject template, int race, bool isFemale)
        {
            if (template.Race != race || template.IsFemale != isFemale) return false;
            try
            {
                return template.GetBodyPropertiesMin(returnBaseValue: true).StaticProperties
                       != default(StaticBodyProperties);
            }
            catch
            {
                return false;   // 空壳 / 残值对象：无 BodyPropertyRange 会在此被挡掉（**刻意静默**）
            }
        }

        /// <summary>
        /// **注入定制 NPC**（§4.8 ⑨）——按文化取模板造人，并**显式补五特质**。
        ///
        /// ⚠️ **为什么必须显式补特质**：`DefaultHeroCreationModel.GetTraitsForHero` **只在
        /// `hero.Mother != null` 时**补特质，而这些是**无父母**的新造英雄 ⇒ 不补就**性格全 0**，
        /// 在政治上完全不可预测（§4.8 F）。这正是模板 XML **刻意不写 `<Traits>`** 的原因。
        ///
        /// ⚠️ **文化赋值是幂等保险**：模板 culture 天然等于母家文化，但若母家文化判定与模板选取
        /// 出现不一致，这一行能兜住（§4.8 E）。
        ///
        /// **三名各占一档**（2026-09-21 修正）：此前三人**共用一个模板 id** ⇒ 技能完全同构、
        /// 装备也一模一样，等于三个克隆人。现按《设计-立族NPC加点表》对位：
        ///   ① `Vanguard` 战将（主模板 A）／② `Ranger` 游侠（模板 B 弓手统领）／③ `Steward` 总管（模板 C）。
        /// 三档同时喂给 <see cref="AssignNpcEquipment"/>，保证"技能取向"与"装备风味"一致——
        /// ⚠️ 但"一致"**不是自动成立的**：它依赖 <see cref="RoleTroopClassPreference"/> 每档末位
        /// 都带上技能同族类别，否则缺类文化（诺德无骑兵/弓骑）会把弓手档配成斧头兵（㉞ 实机订正）。
        ///
        /// **性格各异**（2026-09-21 补）：三人由 <see cref="ApplyFounderTraits"/> 各抽一套
        /// "三正两负"组合，并通过 `usedTraitCombos` 台账保证互不撞套（三人性格完全相同已属缺陷）。
        ///
        /// **外貌**（2026-09-21 补）：模板里的脸 key 与 hair/beard/tattoo 标签**只算占位初值**，
        /// 造人后由 <see cref="ApplyCultureAppearance"/> 按**本次母家文化**重设——
        /// 否则七个文化的人会长得一模一样（所有模板共用同一个 key）。
        /// </summary>
        private static List<Hero> InjectCustomNpcs(Clan newClan, CultureObject culture, Settlement settlement)
        {
            var list = new List<Hero>();
            // 一次立族内三名 NPC 的"已用兵种"台账：让三档尽量穿上不同兵种的装备（见 PickTopTroopForRole）
            var usedTroopIds = new HashSet<string>();
            // 一次立族内三名 NPC 的"已用性格组合"台账：三人的三正两负组合必须互不相同（见 ApplyFounderTraits）
            var usedTraitCombos = new HashSet<string>();

            for (int i = 0; i < CustomNpcCount; i++)
            {
                var role = (NpcRole)(i % 3);                    // 0 战将 / 1 游侠 / 2 总管

                // **2026-09-25 定案：先定"装备"，再由装备类别定"战斗面"**（技能取向与装备取向同源）。
                //   ⚠️ 沿革（勿按废案改码）：旧版按 `i` 死绑模板 ⇒ "游侠档"复刻到近战兵时技能与装备脱钩
                //   （用户实机截图取证：阿塞莱"统帅档"复刻 `aserai_vanguard_faris`（骑兵 / 骑枪）而模板仍是
                //   弓手模板 ⇒ "挂着满弓术却抱骑枪"）。随后改成"11 套模板按兵种类别挑"——功能对，但
                //   **组合数一撑开就要 12 套 XML、每套 18 项数值各写一份**。
                //   ⇒ 现行：**装备类别 → 战斗面（4 套表之一）**、**档位 → 内政面（3 套表之一）**，
                //   两表**正交**；技能在造人后由 <see cref="ApplyComposedSkills"/> 一次性写入（§4.8 E）。
                var troop = PickTopTroopForRole(culture, role, usedTroopIds);
                var combat = CombatProfileOf(troop?.GetFormationClass() ?? FormationClass.Infantry);
                string templateId = PickShellId(combat);

                try
                {
                    var template = MBObjectManager.Instance?.GetObject<CharacterObject>(templateId);
                    if (template == null)
                    {
                        // 模板没加载会走到这里——**要留痕**：那通常意味着 SubModule.xml 的
                        // `<Xmls>` 注册又写歪了（扁平 `<XmlName>` 会被静默忽略，见 §4.8 D）
                        RoundtableDiagnostics.LogError(
                            $"[立族·成立] 定制 NPC 壳 `{templateId ?? "(null)"}` 取不到"
                            + $"（SubModule.xml 未注册 / XML 未部署？）｜战斗面 {combat}"
                            + "｜⚠️ 4 个壳是 2026-09-25 新增的，**只换 dll 不换 XML** 就会全部取不到｜本族定制 NPC 中止注入");
                        break;
                    }

                    var hero = HeroCreator.CreateSpecialHero(
                        template, settlement, newClan, null, CustomNpcAge);
                    if (hero == null) continue;

                    // ⚠️⚠️ **2026-09-25 顺序订正（用户指正 · 反编译实证）**：
                    //    `ChangeState(Active)` **不是**"本地改个标志位"——反编译 `Hero.ChangeState`：
                    //      · `_clan?.OnHeroChangedState(this, heroState)`（**家族侧**）
                    //      · `Campaign.Current.CampaignObjectManager.HeroStateChanged(this, heroState)`（**对象管理器侧**）
                    //      · `case Active: CampaignEventDispatcher.Instance.OnHeroActivated(this, heroState)`（**全局事件广播**）
                    //    ⇒ 它等于**向整个世界宣告"此人已就位"**。旧版把它放在**造人后的第一步**，于是原生各方
                    //    收到的是"**文化＝模板占位(empire)、名字＝模板名、装备＝模板自带、性格＝0**"的半成品；
                    //    而此后我们再改文化 / 外观 / 名字 / 装备时**再没有任何事件通知**（原生缓存 / 百科 / 家族 VM
                    //    不会刷新）⇒ 这正是"名字与文化对不上、面板数据看着怪、家族页异常"这类症状**反复出现**的机制来源。
                    //    ⇒ 现在**把激活挪到最后**（本段末尾），使**一次广播就是一个成品**。
                    //    ⚠️ 唯一硬约束仍是"**玩家打开家族页之前必须已激活**"（家族页过滤 `!IsNotSpawned`，见 ㉝）——
                    //    本方法是同一个调用里跑完，天然满足 ✓。
                    //    ⚠️ 残留（原生不可控）：`CreateSpecialHero` 内部就会 `hero.Clan = clan` 并派发家族级通知，
                    //    那一次广播时他仍是半成品——那一段在原生内部，MOD 无法延后。

                    hero.Culture = culture ?? hero.Culture;   // 幂等保险
                    // **技能合成**（2026-09-25 重构）：战斗面 × 内政面 **正交**，海战三技能仅诺德额外加。
                    // ⚠️ 必须排在 Culture 覆盖**之后**（海战技能按 Culture 发放）、激活**之前**（激活即"面世"，
                    //    见上方顺序订正注释）；返回值是读数串，供日志一眼核对三个 Σ。
                    string skillReadout = ApplyComposedSkills(hero, culture, role, combat);
                    ApplyCultureAppearance(hero, culture);    // 外貌绑文化：模板里的脸 key 只算占位，这里按母家文化重设
                    ApplyFounderTraits(hero, usedTraitCombos); // 三正两负随机；否则性格全 0、且三人会同质
                    RenameHeroByCulture(hero, culture);       // ⚠️ 必须紧跟 Culture 覆盖：取名只认 hero.Culture
                    // 复刻本文化顶级兵种装备（三档尽量不撞款）——**传入上面已选定的兵种**，
                    // 避免重挑一次（也让"战斗面按该兵类别选"与"实装装备"**必然同源**）。
                    AssignNpcEquipment(hero, culture, role, usedTroopIds, troop);

                    // ★ **全部设定完成，最后才"面世"**（顺序订正见上）：先成品、再广播。
                    if (hero.IsNotSpawned) hero.ChangeState(Hero.CharacterStates.Active);
                    SettleNpcInSettlement(hero, settlement);  // 有地址、能被对话/宴请等按聚落取到
                    MarkKnownToPlayer(hero);                  // ⚠️ 必须排在取名之后（会发生成一条带名字的快讯）；漏了则家族详情页**只有名字没有头像**（见方法注释）

                    list.Add(hero);

                    // 验收读数：**档位 / 模板 / 驻地 / 实装槽位 / 已知悉**五项一起打，下次只看这一行就能判定
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 定制 NPC[{i + 1}] {hero.Name}｜档位 {role}｜壳 `{templateId}`"
                        + $"｜{skillReadout}｜等级 {hero.Level}"
                        + $"｜驻地 {hero.StayingInSettlement?.Name?.ToString() ?? "无（未能安置）"}"
                        + $"｜战装 {CountNonEmptySlots(hero.BattleEquipment)}/{(int)EquipmentIndex.NumEquipmentSetSlots} 槽"
                        + $"｜平装 {CountNonEmptySlots(hero.CivilianEquipment)}/{(int)EquipmentIndex.NumEquipmentSetSlots} 槽"
                        + $"｜性格 {DescribeTraits(hero)}"
                        + $"｜状态 {hero.HeroState}｜玩家已知悉 {hero.IsKnownToPlayer}");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 注入第 {i + 1} 名定制 NPC 失败：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                }
            }
            return list;
        }

        /// <summary>
        /// **新家族成员的五特质**（§4.8 F：模板刻意不写 `<Traits>`，性格全由这里给足）。
        ///
        /// 口径（2026-09-21 实机反馈后改写）：
        ///   · **恰好 3 个正面（+1）、2 个负面（-1）**——不是"五维全清廉"；
        ///   · **哪个特质归正面、哪个归负面，每次随机**（从五特质里随机抽 3 个作正面，其余 2 个为负面）；
        ///   · **一次立族内三人尽量不撞同一套**（组合共 C(5,3)=10 种，用台账去重；抽穷了才允许重复）。
        ///
        /// ⚠️ 旧写法是**硬编码五个固定值**（Valor/Honor/Generosity=1，Calculating/Mercy=0），
        /// 三名 NPC 必然**一模一样**——用户实机一眼看出"三个人的性格完全相同"（㉞）。
        /// ⚠️ 去重台账由调用方持（<paramref name="usedCombos"/>），生命周期 = 一次立族，
        /// 与装备侧的 `usedTroopIds` 同思路。
        /// </summary>
        /// <param name="hero">目标英雄。</param>
        /// <param name="usedCombos">一次立族内的"已用性格组合"台账；传 null 即关闭去重。</param>
        private static void ApplyFounderTraits(Hero hero, HashSet<string> usedCombos)
        {
            if (hero == null) return;
            try
            {
                var positives = PickPositiveTraitSet(usedCombos);
                foreach (var trait in FounderTraitPool)
                {
                    if (trait == null) continue;
                    hero.SetTraitLevel(trait,
                        positives.Contains(trait) ? FounderTraitMagnitude : -FounderTraitMagnitude);
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[立族·成立] 补特质失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 五特质固定池（顺序即 <see cref="TraitComboSignature"/> 的次序来源，**勿随意调整**——
        /// 签名依赖它保持稳定）。
        /// </summary>
        private static readonly TraitObject[] FounderTraitPool =
        {
            DefaultTraits.Valor,        // 勇武
            DefaultTraits.Honor,        // 荣誉
            DefaultTraits.Mercy,        // 仁慈
            DefaultTraits.Generosity,   // 慷慨
            DefaultTraits.Calculating,  // 算计
        };

        /// <summary>正面特质个数（负面个数 = 池大小 − 本值 ⇒ 当前为 **3 正 2 负**）。</summary>
        private const int FounderPositiveTraitCount = 3;

        /// <summary>正面/负面的幅度（±本值；改这里即改"性格多鲜明"）。</summary>
        private const int FounderTraitMagnitude = 1;

        /// <summary>
        /// 随机抽一套"3 正面"的组合，并尽量避开 <paramref name="usedCombos"/> 里已占用的组合。
        /// 抽穷（10 种组合全被占）时允许重复，但**仍登记**，让后续档位继续绕开。
        /// </summary>
        private static HashSet<TraitObject> PickPositiveTraitSet(HashSet<string> usedCombos)
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var picked = DrawTraitSubset();
                if (usedCombos == null || usedCombos.Add(TraitComboSignature(picked)))
                    return picked;                                  // 未登记过 ⇒ 本次占用成功
            }
            // 组合已用尽（三人不可能触发，除非 CustomNpcCount 被调大）⇒ 允许重复，仅登记
            var fallback = DrawTraitSubset();
            usedCombos?.Add(TraitComboSignature(fallback));
            return fallback;
        }

        /// <summary>从 <see cref="FounderTraitPool"/> 里**不放回**随机抽 `FounderPositiveTraitCount` 个。</summary>
        private static HashSet<TraitObject> DrawTraitSubset()
        {
            var pool = new List<TraitObject>(FounderTraitPool);
            var picked = new HashSet<TraitObject>();
            for (int i = 0; i < FounderPositiveTraitCount && pool.Count > 0; i++)
            {
                int index = MBRandom.RandomInt(pool.Count);
                picked.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return picked;
        }

        /// <summary>组合签名——按池内固定次序拼 `StringId`，**同一组合必得同一串**（与抽取顺序无关）。</summary>
        private static string TraitComboSignature(HashSet<TraitObject> positives)
        {
            var ids = new List<string>();
            foreach (var trait in FounderTraitPool)
            {
                if (trait != null && positives.Contains(trait))
                    ids.Add(trait.StringId);
            }
            return string.Join("+", ids);
        }

        /// <summary>
        /// 把英雄当前五特质拼成 `勇武+1 荣誉-1 …` 的日志串。
        /// **验收判据：同一次立族内三人的这一串必须互不相同。**
        /// </summary>
        private static string DescribeTraits(Hero hero)
        {
            if (hero == null) return "无";
            var parts = new List<string>();
            foreach (var trait in FounderTraitPool)
            {
                if (trait == null) continue;
                parts.Add($"{TraitShortName(trait)}{hero.GetTraitLevel(trait):+0;-0;0}");
            }
            return string.Join(" ", parts);
        }

        /// <summary>特质中文短名（**只用于日志**，不参与任何判定）。</summary>
        private static string TraitShortName(TraitObject trait)
        {
            if (trait == DefaultTraits.Valor) return "勇武";
            if (trait == DefaultTraits.Honor) return "荣誉";
            if (trait == DefaultTraits.Mercy) return "仁慈";
            if (trait == DefaultTraits.Generosity) return "慷慨";
            if (trait == DefaultTraits.Calculating) return "算计";
            return trait?.StringId ?? "?";
        }

        /// <summary>
        /// 五特质里**负值的个数**。自愈（<see cref="HealInjectedNpcKnowledge"/>）用它判定
        /// "这名定制 NPC 是否还是 ㉞ 之前的硬编码性格"：旧硬编码**一个负值都没有**，
        /// 而新口径必然恰好 `池大小 − 正面数`（＝2）个负值。
        /// </summary>
        private static int CountNegativeTraits(Hero hero)
        {
            if (hero == null) return 0;
            int count = 0;
            foreach (var trait in FounderTraitPool)
            {
                if (trait != null && hero.GetTraitLevel(trait) < 0) count++;
            }
            return count;
        }

        // 【已删除 · 2026-09-25 重构】**旧的两处"选模板"逻辑**，留痕备查（**勿按旧逻辑改码**）：
        //   · `PickTemplatesForCulture`：按文化挑「主模板 A ＋ 2 套后备」（→ 11 套 XML）；
        //   · `PickTemplateForRole`：再按"本档实际复刻的兵种类别"换模板（弓→B / 骑兵→D / 步兵→A / 总管→C）。
        //   两者都被 **`CombatTable` / `CivilTable` 的正交合成**取代（4 战斗面 × 3 内政面，
        //   造人后用 `Hero.SetSkillValue` 一次写入；XML 只留 4 个壳）。
        //   为什么废弃：组合数一撑开就要 12 套 XML、每套 18 项数值各写一份，**改一次口径要动 N 处**；
        //   而"技能可运行时赋值"是 public API（反编译实证）⇒ 与装备复刻同构，没有理由再进 XML。
        //   决策沿革与理由见上方 §4.8 E 的 <see cref="CombatProfile"/> 注释；数值表见 `CombatTable` / `CivilTable`。

        /// <summary>取模板 id：对象不存在（XML 未注册 / 未部署 / 加载顺序被吞）时返回 null，由调用方决定回落。</summary>
        private static string ResolveTemplateId(string candidateId)
        {
            if (string.IsNullOrEmpty(candidateId)) return null;
            return MBObjectManager.Instance?.GetObject<CharacterObject>(candidateId) != null ? candidateId : null;
        }

        /// <summary>
        /// **把新造的定制 NPC 安置进家族据点**（§4.8：让他们"有地址"）。
        ///
        /// ⚠️ 不安置的后果：`Hero.StayingInSettlement` 为 null 时，这些人既**不属于任何队伍**
        /// （`PartyBelongedTo == null`），也**不在任何聚落里** ⇒ 在地图上没有落脚点。家族页、
        /// 对话、宴请、`GetHeroesInSettlement` 这类"按所在聚落取人"的原生路径全都找不到他们，
        /// 相当于凭空蒸发（用户 2026-09-21 实测：家族成员名单有名字，但点不出人、叫不到）。
        ///
        /// `Hero.StayingInSettlement` 是 **public setter**，赋值即原生状态——与"留在城里的原版
        /// 家族成员"完全同构，不需要动 `PartyBelongedTo`，也不会影响 <see cref="Rollback"/> 的清理。
        /// </summary>
        private static void SettleNpcInSettlement(Hero hero, Settlement settlement)
        {
            if (hero == null || settlement == null) return;
            try
            {
                hero.StayingInSettlement = settlement;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 安置 {hero.Name} 到 {settlement.Name} 失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **按新文化给定制 NPC 重新取名**（2026-09-21 新增，修"名字与文化不对应"）。
        ///
        /// **根因**（反编译 `TaleWorlds.CampaignSystem.HeroCreator` 实证）：
        /// `CreateSpecialHero` 在**它自己内部**就把名字定死了——装配顺序是
        ///   `hero.Culture = initializationArgs.Culture ?? HeroCreationModel.GetCulture(hero, bornSettlement, clan)`
        ///   → **紧接着** `NameGenerator.GenerateHeroNameAndHeroFullName(hero, …)`，
        /// 而 `GenerateHeroFirstName(hero)` 取的是 **`hero.Culture` 对应的名字表**
        /// （`GetNameListForCulture(hero.Culture, hero.IsFemale)`）。
        /// ⇒ 名字用的是**模板自带的 culture**。主模板 A（`clanfound_lord_&lt;文化&gt;`）绑了正确文化，
        /// 但**后备模板 B/C 不绑文化**（写死 `Culture.empire`）⇒ 游侠/总管两名拿到的就是**帝国名**，
        /// 而我们随后才 `hero.Culture = 母家文化` 覆盖 ⇒ **名字是帝国的、文化是诺德的**，
        /// 观感就是"人和名字对不上"。
        ///
        /// **修法**：文化覆盖之后**再取一次名**。`NameGenerator.Current` 是 **public static**
        /// （`public static NameGenerator Current => Campaign.Current.NameGenerator;`），
        /// 且 `GenerateHeroNameAndHeroFullName` 是 **public** ⇒ **本方法不需要反射**
        /// （与本文件"族名"路径不同：那里取的是 `Campaign.NameGenerator`，那个属性才是 internal）。
        ///
        /// ⚠️ **必须在 `hero.Culture` 赋值之后**：取名唯一的文化来源就是该属性。
        /// ⚠️ **必须在据点/家族就绪之后**：`GenerateHeroFirstName` → `SelectNameIndex` → `CalculateNameScore`
        ///    会读 `hero.Clan.AliveLords` 与 `hero.HomeSettlement` 做重名加权，两处为空时可能 NRE
        ///    （与 ㉗ 那处空名崩溃同源，见 `HarmonyPatches/TextObjectNullGuardPatch.cs`）。
        /// ⚠️ 失败**不阻断**：名字错配只是观感问题，比"少一个人"轻得多 ⇒ catch 里记全堆栈后放行。
        /// </summary>
        private static void RenameHeroByCulture(Hero hero, CultureObject culture)
        {
            if (hero == null || Campaign.Current == null) return;
            try
            {
                var before = hero.Name?.ToString() ?? "（空）";

                TextObject firstName = null, fullName = null;
                NameGenerator.Current?.GenerateHeroNameAndHeroFullName(hero, out firstName, out fullName, true);

                if (firstName == null || fullName == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.StringId} 按文化（{culture?.StringId ?? "null"}）重取名未取到，沿用「{before}」");
                    return;
                }

                hero.SetName(fullName, firstName);
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.StringId} 取名｜文化 {culture?.StringId ?? "null"}"
                    + $"｜模板原名「{before}」→ 现名「{hero.Name}」");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 按文化重取名失败（沿用原名）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 给新造的定制 NPC 配战斗/平民装备（§4.8）——**首选：从本文化顶级兵种身上复刻**（2026-09-21 改）。
        ///
        /// **为什么换掉 ㉘ 的"伙伴装备集"方案**：那套取自
        /// `npc_companion_equipment_template_&lt;文化&gt;`，顾名思义是给**随从/伙伴**用的，
        /// 内容是**轻装 ＋ 单件武器**。实机（诺德档）结果是三名 NPC 战装 **6 / 9 / 3 槽**参差、
        /// 「战将只挂一把小剑」「总管近乎裸奔」的观感，用户判定"装备不对"，
        /// 并明确要求：**直接从当前文化的顶级兵种身上复刻一套**。
        ///
        /// **新口径**：按 <see cref="NpcRole"/> 从本文化兵种里挑**对应兵种类别中等级最高的兵**
        /// （见 <see cref="RoleTroopClassPreference"/>），把它的**战斗装备（槽位最满的一套）**
        /// 与**平民装备**整份克隆给 NPC。好处有三个：
        ///   ① 装备天然是"该文化正规军"的成套装备（甲/盔/靴/手套/披风 ＋ 主副手/弓/盾/马），
        ///      不会再出现"一档只挂一把剑"；
        ///   ② 与**档位语义**直接对齐（战将=步/骑、统帅=骑/弓骑、总管=弓骑/弓手）；
        ///   ③ 兵种装备引用的物品**必然存在于该文化的运行环境**（文化本身就是那个模块提供的），
        ///      不会再碰上"引用了没装的 DLC 物品"这类悬空引用。
        ///
        /// **赋值通道**仍只有一条：`Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment`
        /// —— `Hero.BattleEquipment` / `CivilianEquipment` 都是**只读**属性，不能整体赋值；
        /// 该方法**按传入套装的 `Equipment.IsCivilian` 自动分流**（反编译实证：
        /// `IsStealth ? StealthEquipment : (!IsCivilian ? BattleEquipment : CivilianEquipment)`，
        /// 随后逐槽 `Clone()` 写入），是原生唯一入口。写入**晚于** `Hero` 构造期的模板装配，
        /// 因此这里是"最终生效值"，验收看日志里的槽位数即可。
        /// ⚠️ **正因为"按类型分流"**：战斗套与平民套**必须分属不同 `EquipmentType`**本才安全
        /// —— 两次调用若都落到 `BattleEquipment`，第二次会把第一次的成果**整个覆盖**
        /// （历史上"战将只挂一把剑 / 总管近乎裸奔"的成因之一）⇒ 赋值处按下述类型守卫放行。
        ///
        /// **三层回落**（绝不让人裸奔）：兵种复刻 → <see cref="AssignNpcEquipmentFromCompanionRoster"/>
        /// → 模板自带装备。
        /// </summary>
        /// <param name="presetTroop">
        /// **调用方已经选定的兵种**（2026-09-25 订正新增）——传进来即复用，不再重挑。
        /// 由 <see cref="InjectCustomNpcs"/> 在造人**之前**先挑（因为**技能模板要按它的类别选**，
        /// 见 <see cref="PickTemplateForRole"/>），从而保证"技能模板"与"实装装备"**同源**。
        /// </param>
        private static void AssignNpcEquipment(Hero hero, CultureObject culture, NpcRole role,
                                              HashSet<string> usedTroopIds,
                                              CharacterObject presetTroop = null)
        {
            if (hero == null) return;
            try
            {
                var troop = presetTroop ?? PickTopTroopForRole(culture, role, usedTroopIds);
                if (troop == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 在本文化（{culture?.StringId ?? "null"}）找不到可用兵种，改走伙伴装备集回落");
                }
                else
                {
                    usedTroopIds?.Add(troop.StringId);   // 占位：后续档位尽量不与已用的撞款
                    var battle = PickBattleEquipmentFromTroop(troop);
                    var civilian = PickCivilianEquipmentFromTroop(troop);

                    // 类型守卫：战斗套必须非平民、平民套必须为平民 —— 否则第二次赋值会再写战斗槽、覆盖前一套
                    // （写入通道按 `Equipment.IsCivilian` 分流，见本方法头说明）
                    if (battle != null && !battle.IsCivilian)
                        Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, battle);
                    if (civilian != null && civilian.IsCivilian)
                        Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, civilian);

                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 配装｜档位 {role}｜**复刻本文化顶级兵** `{troop.StringId}`"
                        + $"（兵种类别 {troop.GetFormationClass()}，等级 {troop.Level}，文化 {troop.Culture?.StringId ?? "null"}）"
                        + $"｜战斗套 {DescribeEquipment(battle)}"
                        + $"｜平民套 {DescribeEquipment(civilian)}");

                    if (battle != null && !battle.IsCivilian) return;   // 战斗装备到手 = 复刻成功，不再走回落
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 兵种 `{troop.StringId}` 无可用的非空战斗装备，改走伙伴装备集回落");
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 兵种复刻配装失败（改走伙伴装备集回落）：{ex.GetType().Name}: {ex.Message}");
            }

            AssignNpcEquipmentFromCompanionRoster(hero, culture, role);
        }

        /// <summary>
        /// 取**本文化**中符合该档位兵种类别、且**等级最高**的可用兵种；取不到返回 null。
        ///
        /// 回落链（三级）：① 按 <see cref="RoleTroopClassPreference"/> 的次序逐类试
        /// （**先跨类找未用**，全被用过才在类内重复）；② 都没命中 → 取"本文化等级最高的可用兵"
        /// （**会打告警**，见下）；③ 同名兵种已被别的档位用过 → 换下一个。
        ///
        /// ⚠️ **①之后的兜底是必需的**：诺德这类文化天生没有骑兵/弓骑
        /// （见 <see cref="RoleTroopClassPreference"/> 说明），少了它会直接留空。
        /// ⚠️ **"避免三档撞款"也是必需的**：诺德"战将"与"统帅"的候选类别会落到同几类，
        /// 不加这一步两人的装备会**一模一样**（同为一个 `nord_huscarl`），肉眼一看就像"没修好"。
        /// ⚠️（㉞）**去重必须在"跨类别"层面做**：诺德只有 1 个 `Ranged` 兵种，
        /// 若只在类内退让，"统帅"与"总管"就都得穿 `nord_skathi`。见方法体内两遍查找的注释。
        /// `usedTroopIds` 由调用方按"一次立族"的生命周期持有；传 null 即关闭去重。
        /// </summary>
        private static CharacterObject PickTopTroopForRole(CultureObject culture, NpcRole role,
                                                          HashSet<string> usedTroopIds)
        {
            var troops = CollectCultureSoldiers(culture);
            if (troops.Count == 0) return null;

            // 2026-09-25：先按**文化白名单**剔除（诺德无骑兵 / 弓骑，见 <see cref="CultureCombatWhitelist"/>）——
            // "选兵"与"战斗面壳"必须**同源**，否则会出现"诺德骑兵兵种 ＋ 步兵技能表"这种半截错配。
            // ⚠️ 过滤后为空则**保持原样**（宁可不符取向，也不留空——"保底成年 ≥ 3"是硬指标）。
            var allowedTroops = troops.Where(t => IsCombatClassAllowed(culture, t.GetFormationClass())).ToList();
            if (allowedTroops.Count > 0) troops = allowedTroops;

            if (RoleTroopClassPreference.TryGetValue(role, out var wanted) && wanted != null)
            {
                // 第一遍：**跨候选类别**找"没被别的档位用过"的 —— 宁换类别，不撞款。
                // ⚠️（㉞ 修正）：原实现在**单类内部**就地退让（同类全用过就重复同一兵），
                //   可诺德只有 1 个 `Ranged` 兵种（`nord_skathi`）⇒ "统帅"与"总管"必穿同一套。
                //   改成跨类优先后：诺德三人 = 步兵 / 弓手 / 另一名步兵，各不相同。
                foreach (var fc in wanted)
                {
                    var pick = troops
                        .Where(t => t.GetFormationClass() == fc)
                        .OrderByDescending(t => t.Level)
                        .FirstOrDefault(t => IsFree(t, usedTroopIds));
                    if (pick != null) return pick;
                }

                // 第二遍：候选类别**确实全被用过** ⇒ 才允许重复（宁重复，不留空）
                foreach (var fc in wanted)
                {
                    var pick = troops
                        .Where(t => t.GetFormationClass() == fc)
                        .OrderByDescending(t => t.Level)
                        .FirstOrDefault();
                    if (pick != null) return pick;
                }
            }

            // 兜底：本文化等级最高的可用兵（诺德这类"缺类"文化全靠这一步）
            // ⚠️ 走到这里 = 该档的候选类别在本文化**一个都没取到** ⇒ 装备风味与技能取向**可能不符**
            //    （㉞ 那次就是 Ranger 弓 210 落到步兵身上）。这一条是"关联破裂"的唯一残余出口，
            //    **必须留痕**，否则下次还得靠肉眼在游戏里发现。
            var fallback = troops.OrderByDescending(t => t.Level).ToList();
            var pick2 = fallback.FirstOrDefault(t => IsFree(t, usedTroopIds)) ?? fallback.FirstOrDefault();
            if (pick2 != null)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 档位 {role} 在文化 `{culture?.StringId ?? "null"}` 取不到候选兵种类别"
                    + $"（候选 {DescribeRoleClasses(role)}），已退化为本文化最高级可用兵 `{pick2.StringId}`"
                    + $"（兵种类别 {pick2.GetFormationClass()}，等级 {pick2.Level}）"
                    + "——⚠️ 该档技能取向可能与装备不符，请对照《设计-立族NPC加点表》核对");
            }
            return pick2;
        }

        /// <summary>把该档的候选兵种类别拼成日志串（供兜底告警说明"本来该按什么找"）。</summary>
        private static string DescribeRoleClasses(NpcRole role)
        {
            if (!RoleTroopClassPreference.TryGetValue(role, out var wanted)
                || wanted == null || wanted.Length == 0)
                return "未定义";
            return string.Join("/", wanted.Select(fc => fc.ToString()));
        }

        /// <summary>该兵种是否还没被前面的档位挑走（`usedTroopIds` 为 null 时一律算"空闲"＝关闭去重）。</summary>
        private static bool IsFree(CharacterObject troop, HashSet<string> usedTroopIds)
        {
            return usedTroopIds == null || troop == null || !usedTroopIds.Contains(troop.StringId);
        }

        /// <summary>
        /// 枚举**本文化的可用兵种**：`Occupation.Soldier` ＋ 非英雄 ＋ 非模板载体 ＋ **确有非空战斗装备**。
        ///
        /// ⚠️ 四条判据每一条都在挡一类真实的"假兵种"（都按诺德数据核过）：
        ///   · `IsHero` —— 领主/同伴同样是 `CharacterObject`，但他们没有兵种的 `&lt;EquipmentRoster&gt;`；
        ///   · `Occupation != Soldier` —— 排掉同文化的村民/工匠/贵族（XML 里 `occupation="Villager"` 等）；
        ///   · `IsTemplate` —— 排掉 `is_template="true"` 的**脸型/技能载体**（如诺德的 `fighter_nord`：
        ///     它只为 `face_key_template` 服务、装备是村民装，混进来会把"战将"配成农民）；
        ///   · 无战斗装备 —— 排掉没写 `&lt;EquipmentRoster&gt;` 的空壳，免得复刻出裸奔。
        /// ⚠️ **文化按引用比对**：`CharacterObject.Culture` 与传入 `culture` 都指向 `MBObjectManager`
        /// 里同一份文化定义实例，引用相等是可靠判据。
        /// ⚠️ 用 `Level`（而非 `Tier`）排序：`Level` 直接来自 XML 的 `level`（如 `nord_huscarl`=31），
        /// 不依赖 `CharacterStatsModel` 的换算，读起来也更直白。
        /// </summary>
        private static List<CharacterObject> CollectCultureSoldiers(CultureObject culture)
        {
            var list = new List<CharacterObject>();
            if (culture == null) return list;

            try
            {
                var all = MBObjectManager.Instance?.GetObjectTypeList<CharacterObject>();
                if (all == null) return list;

                foreach (var c in all)
                {
                    if (c == null || c.IsHero) continue;
                    if (c.Culture != culture) continue;
                    if (c.Occupation != Occupation.Soldier) continue;
                    if (c.IsTemplate) continue;
                    if (!HasUsableBattleEquipment(c)) continue;
                    list.Add(c);
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 枚举文化 {culture.StringId} 的兵种失败：{ex.GetType().Name}: {ex.Message}");
            }
            return list;
        }

        /// <summary>该兵种是否有非空战斗装备（`&lt;EquipmentRoster&gt;` 里至少有一套）。</summary>
        private static bool HasUsableBattleEquipment(CharacterObject troop)
        {
            try
            {
                return troop?.BattleEquipments != null
                       && troop.BattleEquipments.Any(e => e != null && !e.IsEmpty());
            }
            catch { return false; }
        }

        /// <summary>
        /// 取该兵种**战斗装备里槽位最满的一套**——用户要的是"复刻一套**完整**的"，
        /// 所以不直接随机取（随机可能抽到缺甲/缺头盔的变体）：先最大化非空槽数，并列时再随机（保留多套变体的风味）。
        /// </summary>
        private static Equipment PickBattleEquipmentFromTroop(CharacterObject troop)
        {
            var sets = troop?.BattleEquipments?.Where(e => e != null && !e.IsEmpty()).ToList();
            if (sets == null || sets.Count == 0) return null;

            int best = sets.Max(CountNonEmptySlots);
            var top = sets.Where(e => CountNonEmptySlots(e) == best).ToList();
            return top[MBRandom.RandomInt(top.Count)];
        }

        /// <summary>
        /// 取该兵种的**平民装备**；兵种没写平民套时退其默认套 `Equipment`，仍为空则返回 null（保持模板自带，不算异常）。
        ///
        /// ⚠️ **只允许返回 `IsCivilian == true` 的套装**——这是本路径最容易踩、也最致命的坑：
        /// `Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment` 是**按 `equipment.IsCivilian` 分流写入**的
        /// （反编译实证：`IsStealth ? StealthEquipment : (!IsCivilian ? BattleEquipment : CivilianEquipment)`）。
        /// 而兵种的默认套 `troop.Equipment` 是**战斗套**（`IsCivilian == false`）⇒ 若在此把它当"平民套"退回，
        /// 第二次赋值会**再写一遍战斗槽、把刚配好的那套战斗装备整个覆盖掉**，
        /// 表现就是用户看到的"战将只挂一把剑 / 总管近乎裸奔"。
        /// 故默认套回落**只在其确为平民套时**才采纳，否则宁可返回 null（留用模板自带的平民装）。
        /// </summary>
        private static Equipment PickCivilianEquipmentFromTroop(CharacterObject troop)
        {
            var sets = troop?.CivilianEquipments?.Where(e => e != null && !e.IsEmpty()).ToList();
            if (sets != null && sets.Count > 0) return sets[MBRandom.RandomInt(sets.Count)];

            var fallback = troop?.Equipment;
            return (fallback != null && !fallback.IsEmpty() && fallback.IsCivilian) ? fallback : null;
        }

        /// <summary>
        /// **回落路径②**：按文化取"伙伴装备集"（㉘ 的原方案，保留作保底）。
        ///
        /// ⚠️ **为什么不能只靠模板里的 `&lt;Equipments&gt;`**：模板中
        /// `&lt;EquipmentSet id="…" /&gt;` 是**按 id 硬引用** `MBEquipmentRoster`，解析走
        /// `MBObjectManager.GetObject` ⇒ 被引用的装备集**必须先于本 XML 注册**；否则取到 null 并让
        /// `MBObjectManager.LoadXML` 的裸 `catch { }` 把整段文档**静默吞掉**（详见
        /// ModuleData/clanfound_npc_templates.xml 头部说明）。这条路径改成**运行时按 id 直取**，
        /// 与加载顺序解耦。
        /// </summary>
        private static void AssignNpcEquipmentFromCompanionRoster(Hero hero, CultureObject culture, NpcRole role)
        {
            if (hero == null) return;
            try
            {
                var roster = FindEquipmentRoster(culture);
                if (roster == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.Name} 取不到装备集（culture={culture?.StringId ?? "null"}），保留模板自带装备");
                    return;
                }

                var battleSets = roster.GetBattleEquipments().Where(e => e != null && !e.IsEmpty()).ToList();
                var civilianSets = roster.GetCivilianEquipments().Where(e => e != null && !e.IsEmpty()).ToList();

                // 游侠档的**兜底补池**：伙伴装备集未必收有"带弓弩"的套装（它面向随从，多为近战），
                // 一旦没有，`PickBattleEquipmentFor` 会退回随机近战套 ⇒ "弓手统领拿刀"的观感。
                // 因此这里从**全量装备集**里再捞一遍：**同文化 ＋ 战斗 ＋ 带远程武器**，有就并进候选池。
                if (role == NpcRole.Ranger && !battleSets.Any(HasRangedWeapon))
                {
                    var crossCulture = MBEquipmentRosterExtensions.All
                        .Where(r => r != null && (culture == null || r.EquipmentCulture == null || r.EquipmentCulture == culture))
                        .SelectMany(r => r.GetBattleEquipments())
                        .Where(e => e != null && !e.IsEmpty() && HasRangedWeapon(e))
                        .ToList();
                    if (crossCulture.Count > 0) battleSets.AddRange(crossCulture);
                    else
                        // **P2-24（2026-10-01 交叉审核）**：补池**空**也必须留痕 —— 这正是"弓手统领拿刀"的
                        // 完整因果（游侠档 ⇒ 池里没有弓套 ⇒ 同文化补池也为空 ⇒ 静默退回近战套）。
                        RoundtableDiagnostics.LogError(
                            $"[立族·成立] {hero.Name}（游侠档）：本文化装备集 `{roster.StringId}` **没有任何带远程的套**，"
                            + "同文化的全量补池也是空的 ⇒ 只能退回近战套。"
                            + "修法：给该文化的装备集补 1~2 套带弓/弩的（诺德已于 2026-10-01 补，见 ModuleData/clanfound_equipment_sets.xml）。");
                }

                var battlePick = PickBattleEquipmentFor(battleSets, role);

                // **P2-24（2026-10-01 交叉审核）**：**游侠档退化必须留痕** —— 选中的战斗套若仍不含远程武器，
                // 说明候选池里真的没有弓套 ⇒ "编队/技能是弓手取向、装备却近战"的取向脱钩，不许静默发生。
                if (role == NpcRole.Ranger && battlePick != null && !HasRangedWeapon(battlePick))
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] ⚠️ {hero.Name}（游侠档）最终选中的战斗套{DescribeEquipment(battlePick)}"
                        + "**不含远程武器**（候选池里没有弓套）⇒ 取向脱钩，见上一条。");
                var civilianPick = civilianSets.Count > 0
                    ? civilianSets[MBRandom.RandomInt(civilianSets.Count)]
                    : null;

                if (battlePick != null && !battlePick.IsCivilian)
                    Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, battlePick);
                if (civilianPick != null && civilianPick.IsCivilian)
                    Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, civilianPick);

                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 配装｜档位 {role}｜装备集 `{roster.StringId}`"
                    + $"（文化 {roster.EquipmentCulture?.StringId ?? "未标"}，战斗 {battleSets.Count} 套 / 平民 {civilianSets.Count} 套）"
                    + $"｜选中战斗套 {DescribeEquipment(battlePick)}"
                    + $"｜选中平民套 {DescribeEquipment(civilianPick)}");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 配装备失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 按文化取装备集：诺德用**自带**的 `clanfound_nord_equipment`（不引 DLC 独有对象），
        /// 六国用原版 `npc_companion_equipment_template_&lt;cultureId&gt;`（SandBoxCore 提供，
        /// 每国含战斗 10 套 ＋ 平民 2 套）。都取不到再退 `npc_companion_equipment_template_empire`
        /// —— 保底别让人裸奔。
        /// </summary>
        private static MBEquipmentRoster FindEquipmentRoster(CultureObject culture)
        {
            var ids = new List<string>();
            var cid = culture?.StringId;
            if (!string.IsNullOrEmpty(cid))
            {
                ids.Add(cid == "nord" ? NordEquipmentRosterId : "npc_companion_equipment_template_" + cid);
            }
            ids.Add("npc_companion_equipment_template_empire");

            foreach (var id in ids)
            {
                var roster = MBObjectManager.Instance?.GetObject<MBEquipmentRoster>(id);
                if (roster != null && roster.AllEquipments.Any(e => e != null && !e.IsEmpty())) return roster;
            }
            return null;
        }

        /// <summary>
        /// 按档位挑战斗套装（口径与《设计-立族NPC加点表》的技能取向严格对齐 —— 技能往哪偏，
        /// 身上就该穿成什么样，否则"弓手统领披重甲、内政总管拿长枪"会立刻露馅）：
        ///   · **战将**：挑"护甲槽位最齐"的那套 —— 顶在前排的人要先活得下来；
        ///   · **游侠**：挑"带远程武器（弓/弩/投掷/火器）"的那套；
        ///   · **总管**：挑"非空槽位最少"的轻装 —— 文官不披重甲（重甲另有独立重甲槽位不宜）。
        /// 偏好无命中就退回整套随机；候选为空返回 null（由调用方保留模板自带装备）。
        /// </summary>
        private static Equipment PickBattleEquipmentFor(List<Equipment> battleSets, NpcRole role)
        {
            if (battleSets == null || battleSets.Count == 0) return null;

            List<Equipment> preferred;
            switch (role)
            {
                case NpcRole.Ranger:
                    preferred = battleSets.Where(HasRangedWeapon).ToList();
                    break;

                case NpcRole.Steward:
                    int minSlots = battleSets.Min(CountNonEmptySlots);
                    preferred = battleSets.Where(e => CountNonEmptySlots(e) == minSlots).ToList();
                    break;

                default:   // Vanguard
                    int maxArmor = battleSets.Max(CountArmorSlots);
                    preferred = battleSets.Where(e => CountArmorSlots(e) == maxArmor).ToList();
                    break;
            }

            if (preferred.Count == 0) preferred = battleSets;
            return preferred[MBRandom.RandomInt(preferred.Count)];
        }

        /// <summary>是否带远程武器（弓/弩/投掷/投石/火器）—— 供"游侠档"选装。</summary>
        private static bool HasRangedWeapon(Equipment equipment)
        {
            if (equipment == null) return false;
            for (int i = (int)EquipmentIndex.Weapon0; i <= (int)EquipmentIndex.Weapon3; i++)
            {
                var item = equipment[i].Item;
                if (item == null) continue;
                switch (item.ItemType)
                {
                    case ItemObject.ItemTypeEnum.Bow:
                    case ItemObject.ItemTypeEnum.Crossbow:
                    case ItemObject.ItemTypeEnum.Thrown:
                    case ItemObject.ItemTypeEnum.Sling:
                    case ItemObject.ItemTypeEnum.Pistol:
                    case ItemObject.ItemTypeEnum.Musket:
                        return true;
                }
            }
            return false;
        }

        /// <summary>护甲槽位数（头/身/腿/手/披风）—— "战将档"按此挑最齐全的一套。</summary>
        private static int CountArmorSlots(Equipment equipment)
        {
            if (equipment == null) return 0;
            var armorSlots = new[]
            {
                EquipmentIndex.Head, EquipmentIndex.Body, EquipmentIndex.Leg,
                EquipmentIndex.Gloves, EquipmentIndex.Cape,
            };
            int count = 0;
            foreach (var slot in armorSlots)
            {
                if (equipment[(int)slot].Item != null) count++;
            }
            return count;
        }

        /// <summary>统计非空装备槽位数（只数 0..`NumEquipmentSetSlots`-1；`None=-1` 与 `ExtraWeaponSlot` 不碰）。</summary>
        private static int CountNonEmptySlots(Equipment equipment)
        {
            if (equipment == null) return 0;
            int count = 0;
            for (int i = 0; i < (int)EquipmentIndex.NumEquipmentSetSlots; i++)
            {
                if (equipment[i].Item != null) count++;
            }
            return count;
        }

        /// <summary>装备集短描述（给日志用）：槽位数 ＋ 首个武器名，便于回看"到底配了什么"。</summary>
        private static string DescribeEquipment(Equipment equipment)
        {
            if (equipment == null) return "无";
            var weapon = equipment[(int)EquipmentIndex.Weapon0].Item;
            return $"{CountNonEmptySlots(equipment)} 槽{(weapon != null ? $"（主手 {weapon.Name}）" : string.Empty)}";
        }

        /// <summary>
        /// **随机族名**（§4.4.2 ②）——走原生 `NameGenerator.GenerateClanName`（按该文化族名表加权随机，
        /// 并尽量不与现存家族重名）。
        ///
        /// ⚠️ 取用**必须反射**：`Campaign.NameGenerator` 是 `internal NameGenerator { get; private set; }`
        /// （`Campaign.cs:464`），MOD 在外部程序集够不着。这是本路径**唯一**一处反射。
        /// ⚠️ 参数 `settlement` **不能为 null**：瓦兰迪亚族名模板含 `{ORIGIN_SETTLEMENT}`，传 null 直接 NRE。
        /// </summary>
        private static TextObject GenerateClanName(CultureObject culture, Settlement origin)
        {
            try
            {
                if (culture == null || origin == null || NameGeneratorProp == null) return null;

                var generator = NameGeneratorProp.GetValue(Campaign.Current) as NameGenerator;
                return generator?.GenerateClanName(culture, origin);
            }
            catch (Exception ex)
            {
                // 记**全堆栈**：取名内部要遍历 `Clan.All`，失败往往源于**别的家族**的状态，
                // 只有堆栈能指出到底是"我们自己"还是"别人"把它带崩的（2026-09-21 那次就是自己）。
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 取名异常（不阻断成立，沿用占位名）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// **整段回滚**（§4.4.2 末段的硬要求）。
        ///
        /// 顺序要害：**先把人送回原家族，再销毁空壳** —— 反过来的话，成员会随家族一起被处理掉。
        /// 注入的定制 NPC **不送回任何家族**：他们是为这个新家族造的，家族作废即随之作废
        /// （游戏没有安全的"删英雄"API，交由 `DestroyClanAction` 收编）。
        ///
        /// **本回滚的核心目的**：绝不让 `Leader == null` 的野家族留在 `Kingdom.Clans` 里——
        /// 那会污染一切政治集合（表决支持度 / 派系 / 封地角逐都遍历 `Kingdom.Clans`）。
        ///
        /// **双轨下要退两样东西**（**双轨制 · 2026-09-21 订正**）：
        ///   · **钱**（<paramref name="supportPaid"/> &gt; 0 时）——钱轨下主家转出的立族钱原路退回；
        ///   · **地**（<paramref name="settlement"/>）——地轨下封地是**从主家拆出来的**，
        ///     不还地等于主家白丢一块（比白扣钱更重）。
        /// ⚠️ 旧版只退钱：因为旧版**主家从不出地**（封地恒由君主划）——双轨打通后这个前提不成立了。
        /// </summary>
        /// <param name="settlement">本次划给新家族的封地（未走到 ⑭ 易主则为 null 或仍属原主）。</param>
        /// <param name="fiefOwnerBefore">该封地在**易主前**的原主（`Found` 在 ⑭ 之前取的快照）。</param>
        private static void Rollback(
            Clan newClan, List<Hero> migrated, Clan source, int supportPaid = 0,
            Settlement settlement = null, Clan fiefOwnerBefore = null)
        {
            if (newClan == null) return;

            try
            {
                // 先退钱（若 ⑯ 已付）：新家族作废，主家出的立族钱也得**原路退回**——
                // 回滚不退款 = 白扣一笔，等于"无代价"（宁可多写这一小段，也不留这笔糊涂账）。
                if (supportPaid > 0 && source?.Leader != null && newClan.Leader != null)
                {
                    int take = Math.Min(supportPaid, Math.Max(0, newClan.Leader.Gold));
                    if (take > 0)
                    {
                        newClan.Leader.ChangeHeroGold(-take);
                        source.Leader.ChangeHeroGold(take);
                        RoundtableDiagnostics.LogError(
                            $"[立族·回滚] 已退还资金支援 {take}/{supportPaid}：新家族 {newClan.Name} → 主家 {source.Name}"
                            + $"（主家 第纳尔 → {source.Leader.Gold}）");
                    }
                }

                // 再还地（**双轨制 · 2026-09-21 新增**）：**只还"真的划过去了"的那一次**——
                // 若异常发生在 ⑭ 之前，`settlement.OwnerClan` 仍是原主，此时什么都不该动
                // （乱还地会把"本来就没动过的世界"改成另一个样子，比不还更糟）。
                OwnedFiefBackIfTransferred(newClan, settlement, fiefOwnerBefore, source);

                foreach (var h in migrated)
                {
                    try
                    {
                        if (h != null && source != null && h.Clan == newClan) h.Clan = source;
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[立族·回滚] 送回 {h?.Name} 失败：{ex.GetType().Name}: {ex.Message}");
                    }
                }

                if (newClan.Leader == null)
                {
                    DestroyClanAction.Apply(newClan);
                    // **P1-11（2026-10-01 交叉审核）**：`DestroyClanAction` **不会**把非叛军家族移出对象管理器
                    // （反编译实证：其 `ApplyInternal` 尾部只对 `IsRebelClan` 调 `RemoveClan`）⇒ 空壳仍留在
                    // `Clan.All` 里**永久占用 id**（也正是 P0-3 撞号的来源）。故此处显式移出。
                    RemoveFromObjectManager(newClan);

                    RoundtableDiagnostics.LogError(
                        $"[立族·回滚] 已销毁空壳家族 {newClan.Name}（Leader == null），未污染 Kingdom.Clans");
                }
                else
                {
                    // 领袖已设 ⇒ 家族已是"能自己站着"的实体，不销毁，只留痕（避免误毁玩家已认的东西）
                    RoundtableDiagnostics.LogError(
                        $"[立族·回滚] {newClan.Name} 已设领袖（{newClan.Leader.Name}），保留不销毁；"
                        + "请查上一条失败原因决定是否手工善后");
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·回滚] 回滚本身异常（需人工检查）：{ex.GetType().Name}: {ex.Message}");
            }
            }

            /// <summary>
            /// **把家族移出 `CampaignObjectManager`**（**P1-11 · 2026-10-01 交叉审核补**）。
            ///
            /// 为什么要反射：`CampaignObjectManager.RemoveClan` 是 **internal**，公开 API 只有
            /// `DestroyClanAction.Apply`，而它**只对叛军家族**真正 `RemoveClan`（反编译实证：
            /// `ApplyInternal` 尾部 `if (destroyedClan.IsRebelClan) ... RemoveClan(...)`）——
            /// 我们回滚掉的空壳因此**永远留在 `Clan.All` 里占 id**（也正是 P0-3 撞号的来源）。
            ///
            /// ⚠️ 反射失败**不致命**（最多留壳，与改动前一致）：整段吞异常并留痕。
            /// ⚠️ 本类第 **1** 处反射（P1-11）；另一处见 `FoundedClanObserverPatch`。
            /// </summary>
            private static void RemoveFromObjectManager(Clan clan)
            {
            if (clan == null) return;
            try
            {
               var mgr = Campaign.Current?.CampaignObjectManager;
               if (mgr == null) return;

               var mi = mgr.GetType().GetMethod("RemoveClan",
                   System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                   | System.Reflection.BindingFlags.NonPublic);
               if (mi == null)
               {
                   RoundtableDiagnostics.LogError(
                       "[立族·回滚] 未找到 CampaignObjectManager.RemoveClan（游戏版本变化？）⇒ 空壳仍会占 id");
                   return;
               }

               mi.Invoke(mgr, new object[] { clan });
               RoundtableDiagnostics.LogError(
                   $"[立族·回滚] 已把空壳家族移出对象管理器（不再占用 id）：{clan.StringId}");
            }
            catch (Exception ex)
            {
               RoundtableDiagnostics.LogError(
                   $"[立族·回滚] 移出对象管理器失败（已吞，最多留下占 id 的空壳）：{ex.GetType().Name}: {ex.Message}");
            }
            }


        /// <summary>
        /// **回滚时归还封地**（**双轨制 · 2026-09-21 新增**）——地轨下封地是**从主家拆出来的**，
        /// 回滚若不还地，主家就白丢一块（比白扣一笔钱更重）。
        ///
        /// 三条要害：
        ///   · **只在真的易主过时才还**（`settlement.OwnerClan == newClan`）：异常若发生在 ⑭ 之前，
        ///     封地还挂在原主名下，此处的任何动作都是**无中生有**；
        ///   · **还给人**：原主 <paramref name="fiefOwnerBefore"/>（地轨 = 主家 / 钱轨 = 君主）；
        ///     原主快照缺失时退回 <paramref name="fallbackOwner"/>（主家）；
        ///   · **还有主的原主**：`ChangeOwnerOfSettlementAction` 要的是**新主的领袖 Hero**，
        ///     故取 `OwnerClan.Leader`；连领袖都取不到 ⇒ 只留痕不硬改（红线 8：不越权改世界）。
        /// </summary>
        private static void OwnedFiefBackIfTransferred(
            Clan newClan, Settlement settlement, Clan fiefOwnerBefore, Clan fallbackOwner)
        {
            if (newClan == null || settlement == null) return;
            if (settlement.OwnerClan != newClan) return;   // 压根没易主过 ⇒ 不动

            var backTo = fiefOwnerBefore ?? fallbackOwner;
            if (backTo?.Leader == null)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·回滚] ⚠ 未能归还封地 {settlement.Name}：原主 {backTo?.Name?.ToString() ?? "（无）"} 取不到领袖——"
                    + "请人工善后（封地仍挂在新家族名下）");
                return;
            }

            try
            {
                ChangeOwnerOfSettlementAction.ApplyByDefault(backTo.Leader, settlement);
                RoundtableDiagnostics.LogError(
                    $"[立族·回滚] 已归还封地 {settlement.Name}：新家族 {newClan.Name} → 原主 {backTo.Name}"
                    + $"（族长 {backTo.Leader.Name}）｜归还后 OwnerClan={settlement.OwnerClan?.Name}");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·回滚] 归还封地 {settlement.Name} 失败（需人工检查）："
                    + $"{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **支付主家的资金支援**（2026-09-21 口径）——从主家族长**转给**新家族族长。
        ///
        /// ⚠️ `Clan.Gold` 是**只读**的（与 <see cref="ResolutionCost.ApplyCost"/> 同规）：扣费只能落到
        /// **族长的个人金库**（`Hero.ChangeHeroGold`）。
        /// ⚠️ **前后都写日志、用余额前后对比证明真的过了账**（红线 4）——"代价有没有实际消耗"这类问题
        /// 只看"付了多少"查不出来，必须看得见"**谁的余额从多少变成多少**"。
        /// ⚠️ 扣费 clamp 到 ≥ 0（绝不把余额打成负数）；正常路径下 ⓪ 已确认付得起 ⇒ 实付恒为
        /// <see cref="SourceSupportGold"/>，"仅付部分"只作异常兜底留痕。
        /// </summary>
        private static int PaySourceSupport(Clan source, Clan newClan)
        {
            if (source?.Leader == null || newClan?.Leader == null)
            {
                RoundtableDiagnostics.LogError("[立族·资金支援] 未能支付：主家或新家族的族长为空");
                return 0;
            }

            int payerBefore = source.Leader.Gold;
            int payeeBefore = newClan.Leader.Gold;
            int pay = Math.Min(SourceSupportGold, Math.Max(0, payerBefore));
            if (pay > 0)
            {
                source.Leader.ChangeHeroGold(-pay);
                newClan.Leader.ChangeHeroGold(pay);
            }

            RoundtableDiagnostics.LogError(
                $"[立族·资金支援] 主家 {source.Name}（族长 {source.Leader.Name}）→ 新家族 {newClan.Name}"
                + $"（族长 {newClan.Leader.Name}）：应付 {SourceSupportGold} / 实付 {pay}"
                + $"｜主家 第纳尔 {payerBefore} → {source.Leader.Gold}"
                + $"｜新家族 第纳尔 {payeeBefore} → {newClan.Leader.Gold}"
                + (pay < SourceSupportGold ? " ⚠ 主家余额不足，仅付部分" : ""));
            return pay;
        }

        /// <summary>成年成员数（验收读数用：口径一要求成立那一刻 **≥ 3**）。</summary>
        private static int CountAdults(Clan clan)
        {
            if (clan?.Heroes == null) return 0;
            int n = 0;
            foreach (var h in clan.Heroes)
                if (h != null && h.IsAlive && !h.IsChild) n++;
            return n;
        }

        /// <summary>
        /// **自愈：给"我们建的、却因历史 bug 没拿到名字"的家族补名**（2026-09-21 新增）。
        ///
        /// **为什么必须有**：修复前的版本会在 `CreateClan` 之后、取名之前**短暂处于空名状态**，
        /// 而取名本身又会因这个空名 NRE ⇒ **那个家族就永久停在 `Name == null`**。
        /// 于是百科家族页 `clan.Name.ToString()` **每次打开都崩**（玩家观感就是"一开家族相关页面就卡死"）。
        /// 这类**已经产生的坏档不会因为新版本上线而自愈**——必须主动扫一遍补名。
        ///
        /// ⚠️ **只认我们自己记录过的家族**（<see cref="ClanFoundationRegistry"/>），**不碰别人的**：
        /// 空名家族固然异常，但那可能是别处的中间态，越权补名等于替别人做决定。
        ///
        /// 由 `RoundtableBehavior` 在**读档后首帧**调用一次。
        /// </summary>
        public static void HealBlankClanNames()
        {
            foreach (var record in ClanFoundationRegistry.All)
            {
                if (record == null || string.IsNullOrEmpty(record.NewClanId)) continue;
                try
                {
                    Clan clan = null;
                    foreach (var c in Clan.All)
                        if (c != null && c.StringId == record.NewClanId) { clan = c; break; }

                    if (clan == null || clan.Name != null) continue;   // 不在本档 / 已有名字 ⇒ 不用管

                    var culture = clan.Culture ?? Clan.PlayerClan?.Culture;
                    var origin = clan.HomeSettlement
                                 ?? Settlement.All.FirstOrDefault(s => s != null && s.IsTown);

                    var name = GenerateClanName(culture, origin);
                    if (name == null)
                    {
                        // 取名仍失败：**至少给个非空占位**，别让百科页面继续崩（哪怕名字不好看）
                        name = new TextObject(clan.StringId);
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] {clan.StringId} 取名仍失败，暂以 StringId 为名（百科不再崩）");
                    }

                    clan.ChangeClanName(name, name);
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 已为历史空名家族 {clan.StringId} 补名「{clan.Name}」");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 补名 {record.NewClanId} 失败：{ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// **自愈：给"我们造的、却因历史 bug 没拿到名字"的英雄补名**（2026-09-21 新增）。
        ///
        /// **为什么必须有**：`HeroCreator.CreateSpecialHero` 的装配顺序是
        /// **先 `hero.Clan = clan`（→ 立刻进 `clan.AliveLords`）、后取名**（见 ⑨ 处订正说明）。
        /// 取名时 `NameGenerator.CalculateNameScore` 会拿候选名跟同族成员比对 `Name`／`FirstName`，
        /// 而此刻这个新英雄自己两个都还是 `null` ⇒ `TextObject.HasSameValue(null)` 在
        /// `Value == to.Value` 上 NRE；**崩在取名里 ⇒ `SetName` 永不执行 ⇒ 永久停在空名上**。
        ///
        /// 空名英雄有两个后果，**两个都已实机发生**：
        ///   1. **百科英雄页一开就崩**——`HeroVM.RefreshValues` 直接写 `NameText = Hero.Name.ToString()`，
        ///      不看 null（玩家观感："一开和新家族相关的页面就卡死"）；
        ///   2. **它留在 `AliveLords` 里变成地雷**——下一次给同族英雄取名时又把它当参照系 ⇒ 后续英雄一个也造不出来。
        ///
        /// **与补丁的分工**：根治是 `HarmonyPatches.TextObjectNullGuardPatch.cs`（空名不再打断取名链路）；
        /// 本函数只负责**已经产生的坏档**——它们不会因为新版本上线而自愈，必须主动扫一遍补名。
        ///
        /// ⚠️ **只认我们自己造的英雄**（不碰别人的）：空名固然异常，但那是别人路径上的中间态，
        /// 越权补名等于替别人做决定。判据见 <see cref="IsOurInjectedNpc"/>。
        ///
        /// 由 `RoundtableBehavior` 在**读档后首帧**调用一次（与 <see cref="HealBlankClanNames"/> 同处）。
        /// </summary>
        public static void HealBlankHeroNames()
        {
            int healed = 0;
            foreach (var hero in Hero.AllAliveHeroes)
            {
                try
                {
                    if (hero == null) continue;
                    // `HeroVM.RefreshValues` 只用 `Name`；`CalculateNameScore` 两个都用 ⇒ 任一为空都要补
                    if (hero.Name != null && hero.FirstName != null) continue;
                    if (!IsOurInjectedNpc(hero)) continue;

                    var generator = NameGeneratorProp?.GetValue(Campaign.Current) as NameGenerator;
                    TextObject firstName = null, fullName = null;
                    // `GenerateHeroNameAndHeroFullName` 内部要读 `hero.HomeSettlement`（取随机种子），
                    // 为 null 会另起一条 NRE ⇒ 先挡住，走占位名
                    if (generator != null && hero.HomeSettlement != null)
                        generator.GenerateHeroNameAndHeroFullName(hero, out firstName, out fullName, true);

                    if (fullName == null || firstName == null)
                    {
                        // 取名仍失败：**至少给个非空占位**，别让百科页面继续崩（哪怕名字不好看）
                        fullName = new TextObject(hero.StringId);
                        firstName = fullName;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 空名英雄 {hero.StringId} 取名仍失败，暂以 StringId 为名（百科不再崩）");
                    }

                    hero.SetName(fullName, firstName);
                    healed++;
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 已为空名英雄 {hero.StringId}（{hero.Clan?.Name}）补名「{hero.Name}」");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 空名英雄 {hero?.StringId} 补名失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (healed > 0)
                RoundtableDiagnostics.LogError($"[立族·自愈] 本轮共为空名英雄补名 {healed} 名（百科英雄页不再崩）");
        }

        /// <summary>
        /// **让玩家"知悉"我们造的定制 NPC**（2026-09-21 新增，见 ㉜②）。
        ///
        /// **不做的后果（已实机发生）**：新家族的**家族详情页里三名 NPC 只有名字、没有头像**。
        ///
        /// **根因链路**（全部反编译实证，缺一环都解释不通）：
        ///   1. 家族页每名成员的头像走 `CampaignUIHelper.GetCharacterCode(hero.CharacterObject, useCivilian)`
        ///      —— 它**第一件事**就是问 `IsHeroInformationHidden(hero)`，为真则**直接返回
        ///      `CharacterCode.CreateEmpty()`** ⇒ **空白头像**（该分支的提示语原样是
        ///      "You haven't met this hero yet."）；
        ///   2. `IsHeroInformationHidden` = `!InformationRestrictionModel.DoesPlayerKnowDetailsOf(hero)`，
        ///      原版实现（`DefaultInformationRestrictionModel`）的判据是
        ///      `hero.Clan != Clan.PlayerClan && !hero.IsDead
        ///        && (hero.MapFaction == null || !hero.MapFaction.IsKingdomFaction || hero.MapFaction.Leader != hero)
        ///        && !hero.IsKnownToPlayer`；
        ///   3. `HeroCreator.CreateSpecialHero` **不会**把新英雄标成"已知悉"
        ///      （`_isKnownToPlayer` 默认 `false`，且它只负责建人、不负责"玩家认识他"）
        ///      ⇒ 我们造的三人（**他族 ＋ 活着 ＋ 不是国王 ＋ 未知悉**）刚好命中全部四项。
        ///
        /// **为什么"百科里又正常"**：百科列表的闸门是 `IsValidEncyclopediaItem`
        /// （只看 `IsTemplate` / `IsReady` / 是否被隐藏），**根本不看信息限制** ⇒ 词条在、点得开。
        /// ⇒ 用户看到的"百科有、家族页没头像"这对矛盾，**全由这一个字段解释**。
        ///
        /// **为何是 `IsKnownToPlayer` 而不是 `SetHasMet()`**：
        ///   · 头像只读前者（上面的判据里**没有** `HasMet`）；
        ///   · `HasMet` 的 setter 是 **private**，只留 `SetHasMet()` 一条路，而它会连带写
        ///     `LastMeetingTimeWithPlayer` —— 那是"真的照过面"的语义，我们并没有。
        /// ⇒ **只动必需的那一个字段**（动得越少，越不会牵动别处 UI）。
        ///
        /// ⚠️ **副作用（已知、接受）**：setter 会触发 `OnPlayerLearnsAboutHero` ⇒
        /// `HeroKnownInformationCampaignBehavior` 推一条「You've learned about …」快讯（每名英雄一次）。
        /// 这**正是想要的语义**（玩家刚亲手立了这一家），故不屏蔽。
        /// ⚠️ **顺序要求**：必须排在 <see cref="RenameHeroByCulture"/> **之后**——快讯要读 `hero.Name`。
        /// </summary>
        private static void MarkKnownToPlayer(Hero hero)
        {
            if (hero == null || hero.IsKnownToPlayer) return;
            hero.IsKnownToPlayer = true;
        }

        /// <summary>
        /// 该英雄是否**由本 MOD 生成**（**最严判据**：模板 id 带本 MOD 前缀）。
        ///
        /// 凡"**改数据**"的地方只能用这一条，**不得**用 <see cref="IsOurInjectedNpc"/>——后者含
        /// "所属家族在立族账本里"这条宽判据，会把**原版真人**一起卷进来（实证与理由见
        /// <see cref="HealInjectedNpcKnowledge"/> 的判据说明）。
        /// </summary>
        private static bool IsOurGeneratedNpc(Hero hero)
        {
            var templateId = hero?.Template?.StringId;
            return !string.IsNullOrEmpty(templateId)
                && templateId.StartsWith(CustomNpcTemplatePrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// **自愈：把"我们造的、却还没进入世界 / 仍处于信息受限"的 NPC 补正**（2026-09-21 新增，见 ㉜② / ㉝）。
        ///
        /// 修三件事（同一趟循环做完，都是**幂等**的）：
        ///   ⓵ **激活**：老档里的定制 NPC 停在 `CharacterStates.NotSpawned`
        ///      （`CreateSpecialHero` 的默认态）⇒ 家族页成员列表过滤 `!IsNotSpawned`
        ///      （`KingdomClanItemVM.Refresh`）⇒ 王国页该家族永远只显示族长 1 人。
        ///   ⓶ **已知悉**：`IsKnownToPlayer == false` ⇒ 家族详情页**只有名字没有头像**。
        ///   ⓷ **性格差异**（㉞ 新增）：㉞ 之前的 `ApplyFounderTraits` 是**硬编码五个固定值**，
        ///      同一次立族的三名 NPC 性格**完全相同**。新口径是"三正两负随机"，其可判特征为
        ///      **五维里恰好 2 个负值** ⇒ 凡不满足者视为旧数据，整条重刷（对新人永不触发 ⇒ 幂等）。
        ///
        /// 与 <see cref="HealBlankHeroNames"/> 同一个道理：新增的标记只对**以后新造的**生效，
        /// **已经立在档里的老家族不会自愈** —— 而这两种症状恰恰是老档里**已经存在**的状态。
        /// 由 `RoundtableBehavior` 在**读档后首帧**调用（与另两个自愈同处）。
        ///
        /// ⚠️⚠️ **判据在 2026-09-26 收紧为"只认我们**生成**的"**（`hero.Template` 带本 MOD 前缀）。
        ///
        /// 旧实现用 <see cref="IsOurInjectedNpc"/>——它的**第二条判据**是"所属家族出现在立族账本里"
        /// ⇒ 把**我们建的族里的原版真人**也一并纳入，于是：
        ///   · ⓷ 那一步会**改写真人的五维特质**（触发条件只是"负特质数 != 2"）——实证：09-26 15:04 的日志里，
        ///     `拉西律斯` 的**真人族长 阿林匹娅**、以及从源家族迁来的**真人 约戎** 都被"性格重刷"过，
        ///     且**每次读档都可能再刷一次**（读回旧档 ⇒ 特质回到旧值 ⇒ 又判定"需重刷"）；
        ///   · ⓶ 还会替真人标 `IsKnownToPlayer`——按本方法自己的口径，那等于**篡改玩家的探索进度**。
        /// ⇒ 现改为**只对我们生成的那几名生效**（真人一个都不碰）。
        /// `IsOurInjectedNpc` **保留原样**，供 `HealBlankHeroNames` 这类"宁松勿紧"的**认领**场景用
        /// （那里认不出来才是硬故障）；凡**改数据**的地方一律用 <see cref="IsOurGeneratedNpc"/>。
        /// </summary>
        public static void HealInjectedNpcKnowledge()
        {
            int healed = 0;
            int activated = 0;
            int retraited = 0;
            // 性格组合去重**按家族分组**：保证"同一个家族内的三人"必定不同套（跨家族允许撞）
            var traitCombosByClan = new Dictionary<string, HashSet<string>>();
            foreach (var hero in Hero.AllAliveHeroes)
            {
                try
                {
                    if (hero == null) continue;
                    if (!IsOurGeneratedNpc(hero)) continue;   // 2026-09-26：改数据只认"我们生成的"，真人一律不碰

                    // ⓵ 先补状态（⓶ 的快讯/头像都希望他已经是"活人"）
                    if (hero.IsNotSpawned)
                    {
                        hero.ChangeState(Hero.CharacterStates.Active);
                        activated++;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 定制 NPC「{hero.Name}」（{hero.Clan?.Name}）原为 NotSpawned，已激活"
                            + "（王国页家族成员数不再只算族长一人）");
                    }

                    // ⓶ 再补"玩家已知悉"
                    if (!hero.IsKnownToPlayer)
                    {
                        hero.IsKnownToPlayer = true;
                        healed++;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 已把定制 NPC「{hero.Name}」（{hero.Clan?.Name}）标为玩家已知悉"
                            + "（家族详情页头像不再空白）");
                    }

                    // ⓷ 再补性格差异（㉞）：旧口径是硬编码 ⇒ 三人同质。
                    //
                    // **P3 §6.5（2026-10-01 交叉审核）· 幂等改造**：原判据是"负值个数 ≠ 2"，
                    // 而**特质值会被玩法改动**（事件 / 剧情 / 其它 MOD 给 ±1）⇒ 任何单点变化都让判据成立，
                    // 于是**每次读档都重刷整套"三正两负"**——覆盖玩家的世界演化，且每次都写日志
                    // （看起来"一直在自愈"）。
                    // 现口径：**见过一次就登记**（造人时即已登记，见记录装配处 `TraitHealedNpcIds`）
                    // ⇒ 只有"**从未登记**"且"**形态还是旧硬编码**（一个负值都没有）"时才补刷一次，
                    // 之后无论玩法怎么改都**不再碰它**。
                    ClanFoundationRecord rec = null;
                    string recClanId = hero.Clan?.StringId;
                    if (!string.IsNullOrEmpty(recClanId))
                        foreach (var r in ClanFoundationRegistry.All)
                            if (r != null && r.NewClanId == recClanId) { rec = r; break; }

                    bool traitHandled = rec != null && hero.StringId != null
                        && rec.TraitHealedNpcIds.Contains(hero.StringId);
                    bool looksLikeOldHardcoded = CountNegativeTraits(hero) == 0;   // 旧硬编码指纹：一个负值都没有
                    if (!traitHandled && looksLikeOldHardcoded)
                    {
                        string clanKey = hero.Clan?.StringId ?? "-";
                        if (!traitCombosByClan.TryGetValue(clanKey, out var usedCombos))
                        {
                            usedCombos = new HashSet<string>();
                            traitCombosByClan[clanKey] = usedCombos;
                        }
                        ApplyFounderTraits(hero, usedCombos);
                        retraited++;
                        RoundtableDiagnostics.LogError(
                            $"[立族·自愈] 已把定制 NPC「{hero.Name}」（{hero.Clan?.Name}）性格重刷为三正两负"
                            + $"：{DescribeTraits(hero)}（旧硬编码指纹命中，仅此一次）");
                    }
                    // 登记（**无论本轮有没有补刷**）⇒ 此后只看登记，**不再用数值反推**
                    if (!traitHandled && rec != null && hero.StringId != null)
                        rec.TraitHealedNpcIds.Add(hero.StringId);
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自愈] 定制 NPC {hero?.StringId} 自愈失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (healed > 0 || activated > 0 || retraited > 0)
                RoundtableDiagnostics.LogError(
                    $"[立族·自愈] 本轮共激活 {activated} 名、让玩家知悉 {healed} 名、"
                    + $"性格重刷 {retraited} 名定制 NPC（家族页成员数 / 头像恢复 / 三人性格不再同质）");
        }

        /// <summary>
        /// 该英雄是否**由本 MOD 的定制 NPC 模板造出**——<see cref="HealBlankHeroNames"/> 的越权防线。
        ///
        /// 判据两条，**满足其一**即认领（宁松勿紧：空名英雄本身已是硬故障，漏掉一个就继续崩百科）：
        ///   · **模板前缀**：`hero.Template.StringId` 以 `clanfound_lord` 开头。
        ///     `CharacterObject.CreateFrom` 会把源模板留在 `_originCharacter` 上，而
        ///     `Hero.Template` 读的正是它 ⇒ **即便名字为空也拿得到**，是这里最可靠的判据。
        ///   · **建族记录**：所属家族出现在 <see cref="ClanFoundationRegistry"/> 里。
        ///     `hero.Clan` 在取名之前就已设好，故毒英雄一定落在我们新建的那个家族上。
        /// </summary>
        private static bool IsOurInjectedNpc(Hero hero)
        {
            try
            {
                var templateId = hero.Template?.StringId;
                if (!string.IsNullOrEmpty(templateId)
                    && templateId.StartsWith(CustomNpcTemplatePrefix, StringComparison.Ordinal))
                    return true;

                var clanId = hero.Clan?.StringId;
                if (string.IsNullOrEmpty(clanId)) return false;
                foreach (var record in ClanFoundationRegistry.All)
                    if (record != null && record.NewClanId == clanId) return true;
            }
            // **静默 catch 的说明（2026-09-29 全量审核补）**：这是**认领/识别类**的只读查询
            //（"这个家族 id 是不是我们建的"），用途是**宁松勿紧**——遍历期间若有家族被原版
            // 销毁/替换，取到 null 或异常时**返回 false（＝不认领）**才是安全侧；抛出会把异常
            // 带进调用方（读档首帧的修复链），代价远大于"少认一个"。
            catch { }
            return false;
        }
    }
}
