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
    /// **立族核心 · 提议与限速组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则（照 .SelfHeal.cs / FiefAuctionEngine.Auction.cs 先例）：逻辑与注释一字不改、公共 API 与调用点零改动（本类早已是 partial）。
    /// 归组依据：只服务动议的产出侧 —— §4.10 B 阈值常量、候选/随迁/门的判据、ProduceAiMotions 与 ProduceAiPropose、§4.11 降触发面（限速 ＋ 退盟保护期）。
    /// 本文件含两段原文（判据在前、产出在后），拼接处用一条分隔带标出。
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
        /// **立族主家成本**（读档案 `ClanFoundCostScale`；默认 1.0 ⇒ 常量原值；**共和 ×1.5**；2026-10-04 政体大修批二）。
        ///
        /// ⚠️ **唯一入口**：Core 的**判据／扣费／留痕**与界面的**文案／按钮置灰**全部读它 ——
        /// 否则会出现"界面说 50000、实际收 75000"的**文案/行为漂移**（本项目明令禁止）。
        /// `kingdom` 为 null（无法取档案的场合）⇒ 回落常量。
        /// </summary>
        public static int SourceSupportGoldFor(Kingdom kingdom)
        {
            if (kingdom == null) return SourceSupportGold;
            float scale = RoundtableEngine.GetGovernment(kingdom).ClanFoundCostScale;
            if (scale <= 0f) scale = 1f;
            return (int)System.Math.Round(SourceSupportGold * scale);
        }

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

        // **2026-10-06 字段闭合批（双源消除）**：此处原有 `private const int MotionExpiryDays = 10;`，
        // 与 `GovernmentProfile.MotionExpiryDays`（档案，默认 10／共和 14）构成**双源** ——
        // 现值只在**档案**一处：`GovernmentProfile.DefaultMotionExpiryDays`（默认）＋ 各档覆盖值。
        // 语义（2026-09-25 订正）：提出后超过时效仍**未被裁决** ⇒ **超时作废**（兜底；作废后族中可随时重提、不设冷却）。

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

            /// <summary>
            /// 本王国**已达"每族终身一次"上限**的家族数（**2026-10-25 新增**，只用于日志留痕）。
            ///
            /// 为什么要单独计：上限会把候选池悄悄抽干——不打印这个数，日志只显示"有候选=否"，
            /// 事后分不清是**没人够格**还是**大家都已经立过了**（这正是本项目反复踩过的"静默"坑）。
            /// </summary>
            public int LimitBlocked;

            /// <summary>没有合规候选家族时的否决原因（非空即"判据过了但没人可分"）。</summary>
            public bool NoCandidate;

            /// <summary>是否存在可立族候选（2026-12-11 封地曲线：人力富余或封地超限）。</summary>
            public bool ByFiefLimit;

            /// <summary>命中维的可读标注（日志与界面共用）。</summary>
            public string HitDimension =>
                ByFiefLimit ? "立族压力（人力/封地）"
                : ByScale && ByWar ? "规模+战局"
                : ByScale ? "规模" : ByWar ? "战局" : "无";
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
            v.LimitBlocked = CountClansAtFoundLimit(kingdom);

            // **2026-12-11 封地曲线**：候选池已按"封地超限"过滤（ShouldClanFoundAsSource）
            // ⇒ 有超限家族就提；王国级"规模/战局"仅作日志读数，不再是必要条件。
            v.ByFiefLimit = !v.NoCandidate;
            v.ShouldPropose = !v.NoCandidate;
            return v;
        }

        /// <summary>
        /// 本王国**已达"每族终身一次"上限**的家族数（**2026-10-25**，只作日志读数）。
        /// ⚠️ 与 <see cref="CollectCandidates"/> 同源判据（<see cref="HasReachedFoundLimit"/>），
        ///    但不过滤其他条件——它回答的是"上限本身挡掉了多少家"。
        /// </summary>
        private static int CountClansAtFoundLimit(Kingdom kingdom)
        {
            if (kingdom?.Clans == null) return 0;
            int n = 0;
            foreach (var c in kingdom.Clans)
                if (c != null && HasReachedFoundLimit(c)) n++;
            return n;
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

        // ══════════════════════════════════════════════════════════════════
        //  **立族次数上限**（**2026-10-25 用户口径**："每个家族只允许一次立族，控制一下数量，
        //  要不然到大后期全是新家族"）
        //
        //  口径：**AI 家族每族终身一次**；**玩家自己的家族不受此限**
        //  （**2026-10-25 用户追加**："让玩家家族可以不受立族次数限制"）。
        //    · 计数源 = <see cref="ClanFoundationRegistry.CountFoundingsBySource"/>（成立记录，随存档）；
        //    · 上限只用来**控制 AI 世界的家族增殖**；玩家分家是玩家自己的玩法选择，
        //      与既有"玩家除外"口径同源（完整家庭数、AI 限速两处也都只约束 AI）；
        //    · **"同源待批不重复提"（`HasPendingFoundMotion`）不在此例外**：那防的是同一家族
        //      同时挂着两条动议、落地时互相掏空（2026-10-02 事故），与"允许立几次"是两件事；
        //    · 上限是**硬闸**，Core 三层都要拦：提议（本文件）／受理复检（Motion.cs）／执行（Found）；
        //      玩家当君主时另有一层 **UI 批准口**（`ClanMotionUI.DecideApprove`，那里是唯一裁决点）。
        //      ⚠️ 只在提议侧拦是不够的：改版前已存在的待批动议、以及玩家连胜点出的多条动议，
        //         都会绕过提议侧的候选筛选 ⇒ 必须有一道**执行前**的权威判据。
        // ══════════════════════════════════════════════════════════════════

        /// <summary>**每个 AI 源家族终身可立族的次数**（2026-10-25 用户口径：一次）。**玩家家族不受此限**。</summary>
        public const int MaxFoundingsPerSourceClan = 1;

        /// <summary>某家族**作为源家族**已成功立族的次数（纯读；0 = 还没立过；玩家家族同样计数，仅不参与上限判定）。</summary>
        public static int CountFoundingsAsSource(Clan clan)
            => clan?.StringId == null ? 0 : ClanFoundationRegistry.CountFoundingsBySource(clan.StringId);

        /// <summary>
        /// 该家族**是否已达终身上限**（2026-10-25）——已达则**任何路径都不得再立族**。
        ///
        /// **2026-10-25 用户追加**：**玩家自己的家族不受此限**（`Clan.PlayerClan` 恒为 false）。
        /// 上限是控制 AI 世界家族增殖的闸，不替玩家做"还能不能分家"的决定。
        /// ⚠️ `HasPendingFoundMotion` 不随之豁免——那防的是同源双动议互相掏空，与"允许立几次"无关。
        /// </summary>
        public static bool HasReachedFoundLimit(Clan clan)
            => clan != null && clan != Clan.PlayerClan
               && CountFoundingsAsSource(clan) >= MaxFoundingsPerSourceClan;

        /// <summary>该家族**是否已有一条待批的立族动议**（避免同源重复提、重复占裁决名额）。</summary>
        public static bool HasPendingFoundMotion(Clan clan)
            => clan?.StringId != null && ClanMotionRegistry.HasPendingFrom(clan.StringId);

        /// <summary>
        /// **被拦原因**（一句话；`null` = 可立族）——日志与界面共用同一把尺。
        ///
        /// **玩家家族不会命中"已立过一次"这一条**（2026-10-25 用户追加），但仍会命中"待批不重复提"。
        /// ⚠️ 只回答"**这条规则**拦了什么"，不代替 <see cref="ShouldClanFoundAsSource"/> 的资格判据；
        /// 界面文案走本地化键（`clan_found_clan_limit` / `clan_found_motion_pending`），此处供日志与
        /// <see cref="DescribeCandidateGate"/> 使用。
        /// </summary>
        public static string FoundLimitBlockReason(Clan clan)
        {
            if (clan == null) return null;
            if (HasReachedFoundLimit(clan))
                return $"本家族已立过一次族（上限 {MaxFoundingsPerSourceClan} 次，每族终身一次）";
            if (HasPendingFoundMotion(clan))
                return "本家族已有一条立族动议在待批（同源不重复提）";
            return null;
        }

        /// <summary>
        /// **家族级准入**（《两级体系》§3.6）：AI 家族**是否够格分家**——纯逻辑，无 UI。
        ///
        /// 口径 = "能满足 §4.3.1 A 的取人条件" ＋ "封地 ≥ 2"（§4.9 C-1：**必须给原家族留一块**，
        /// 否则原家族立成**无地家族**，会引出新的政治问题）＋ **"拿得出代价"**
        /// ＋ **"还没立过族"**（2026-10-25，**仅 AI 家族**；玩家家族豁免，见 `HasReachedFoundLimit`）。
        ///
        /// **代价 = 双轨（2026-09-21 订正）**：**出地**（<see cref="SourceCanOfferFief"/>：自家封地 ≥
        /// <see cref="SourceOfferFiefMinFiefs"/>）**或** **出钱**（<see cref="SourceCanAffordSupport"/>：
        /// 族长金库 ≥ <see cref="SourceSupportGold"/>）。
        /// ⚠️ **两条轨都不通 ⇒ 不许立族**——否则会产出一条注定批不了的空转动议。
        /// </summary>
        public static bool ShouldClanFoundAsSource(Clan clan)
        {
            if (clan == null) return false;
            // **2026-10-25 用户口径**：每族终身一次；已有一条待批动议的也不再排第二条。
            if (HasReachedFoundLimit(clan)) return false;
            if (HasPendingFoundMotion(clan)) return false;
            // **2026-12-11 封地曲线（用户口径）**：立族需要"人力/封地"压力之一——
            //   · 人力富余（R ≥ 1）：人多地少 ⇒ 分人开枝散叶；
            //   · 封地超限（N > SoftCap）：地多人少 ⇒ 分地减轻负担。
            // 两者在公式上互斥（超限 ⇒ R < 1），故取 OR；不再按王国规模/战局单独触发。
            if (!FiefLimitPolicy.ExceedsNeed(clan) && !FiefLimitPolicy.HasManpowerSurplus(clan))
                return false;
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
        public static bool SourceCanAffordSupport(Clan source, Kingdom kingdom = null)
            => source?.Leader != null && source.Leader.Gold >= SourceSupportGoldFor(kingdom);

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
        /// **玩家提议路径的取人**（**2026-10-31 扩池：同伴 ＋ 本族族人**）：把玩家指定的人展开成随迁集合。
        ///
        /// **两条归一规则**（与 AI 路径 <see cref="PickCouple"/> 同源，避免"谁当族长"取决于集合枚举顺序）：
        ///   ① **按户归一**：选中的是**已婚女性**、且其配偶同族、成年、不是族长 ⇒ **以配偶为户主**
        ///      （2026-09-26 用户口径"以家庭内的男性角色为新家族族长，这样逻辑才通顺"）；
        ///   ② **按户去重**：同一户被选中两人（如夫妻都点了）只展开一次，`BuildMigrateSet` 已含配偶子女。
        ///
        /// ⚠️ 三类人会被跳过：**族长本人**（族长永不随迁，2026-09-26 硬闸）、**未成年**（不能当族长）、
        ///    **配偶是族长的人**（整户不可分，否则会把族长一起带走）。
        /// ⚠️ 返回集合**首位即新族长**（`Found` 的 `members[0]`）⇒ 选中妻子时，首位是丈夫。
        /// ⚠️ 这里只做"集合展开"，**不动归属**——清 `CompanionOf` / 改 `Clan` 是 `Found()` 迁移时的必做前置。
        /// </summary>
        public static List<Hero> BuildMigrateSetForChosen(IEnumerable<Hero> chosen, Clan source)
        {
            var set = new List<Hero>();
            if (chosen == null || source == null) return set;

            var heads = new List<Hero>();
            foreach (var h in chosen)
            {
                if (h == null) continue;

                // 配偶是族长 ⇒ 整户不可分（把人迁走等于把族长带出本家，源家族当场空首领）
                if (h.Spouse == source.Leader) continue;

                var head = h;
                if (h.IsFemale
                    && h.Spouse != null && h.Spouse.Clan == source
                    && h.Spouse != source.Leader && !h.Spouse.IsChild)
                {
                    head = h.Spouse;
                }

                if (head == null || head == source.Leader) continue;   // 族长永不随迁
                if (head.IsChild) continue;                            // 未成年不能当族长
                if (!heads.Contains(head)) heads.Add(head);
            }

            foreach (var head in heads)
                foreach (var x in BuildMigrateSet(head, source))
                    if (!set.Contains(x)) set.Add(x);

            return set;
        }

        /// <summary>
        /// 动议可行性的一句话描述（日志与界面共用）——
        /// 回答"这个家族现在能不能分家、卡在哪一条"。
        /// </summary>
        public static string DescribeCandidateGate(Clan clan)
        {
            if (clan == null) return "?";
            // **2026-10-25 用户口径**：每族终身一次排在资格判据之前——它不随封地 / 家庭数变化。
            var limit = FoundLimitBlockReason(clan);
            if (limit != null) return limit;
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
        /// 为什么需要：立族一旦成立就**永久改变世界结构**（多一个家族 ＋ 一份封地归属 ＋ 4 名定制 NPC），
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
        /// 立族**成立限速**的即时取值（**政体大修 · 批二 · 共和**）：读档案 `ClanFoundRateLimitDays`
        /// （默认 7 ＝ 现行；**共和 10**）。传 0/负 ⇒ 回落常量（未配置/老档 ⇒ **逐字同旧**）。
        /// </summary>
        private static int FoundRateLimitDaysFor(Kingdom kingdom)
        {
            int v = RoundtableEngine.GetGovernment(kingdom).ClanFoundRateLimitDays;
            return v > 0 ? v : FoundRateLimitDays;
        }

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
            return (int)CampaignTime.Now.ToDays - lastFoundDay >= FoundRateLimitDaysFor(kingdom);
        }


        // ────────────────── 以下为同一职责的后半段（原文两段拼接处）──────────────────

        /// <summary>AI 侧的**动议产出**（<see cref="ProduceAiMotions"/> 的第 ① 步）。</summary>
        private static void ProduceAiPropose(Kingdom kingdom)
        {
            var verdict = EvaluateAiPropose(kingdom);

            // 红线 4：打印**真正算出的**判据值，并标明命中的是规模还是战局维（§6.3 的验收要求）
            RoundtableDiagnostics.LogError(
                $"[立族·AI 提议] {kingdom.Name}｜Fiefs={verdict.Fiefs} / warCount={verdict.WarCount}"
                + $" / WarFatigue={verdict.WarFatigue:F1}｜命中维={verdict.HitDimension}"
                + $"｜有候选={(verdict.NoCandidate ? "否" : "是")}"
                + $"｜已达上限={verdict.LimitBlocked}（每族终身一次）"
                + $"｜结论={(verdict.ShouldPropose ? "提议" : "不提议")}");

            if (!verdict.ShouldPropose) return;

            // **降触发面 ①：立族限速**（B 项 · 2026-09-26）——同一王国 N 天内已成立过新家族 ⇒ 不提议。
            // 位置刻意放在"判据说该提议"**之后**：这样日志能区分"不该提"与"该提但被限速"两种情形
            // （若把闸放在判据日志之前，`结论=提议` 那一行会被一起吞掉，事后分不清是世界条件不足还是被闸住）。
            if (!RateLimitAllows(kingdom, out var lastClanId, out var lastFoundDay))
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·AI 提议] {kingdom.Name}｜**限速**：{FoundRateLimitDaysFor(kingdom)} 天内已成立过新家族"
                    + $"（最近一家 `{lastClanId}`，第 {lastFoundDay} 天；今天第 {(int)CampaignTime.Now.ToDays} 天）"
                    + "⇒ 本窗口不提议（⚠️ 限速只约束 AI；玩家自己的动议不受此闸影响）");
                return;
            }

            // **正向留痕（2026-10-02 补）**：限速**通过**时也写一行 —— 原先只有「被限」才写日志，
            // 事后**无法判断这道闸到底跑没跑**（2026-10-02「两条同源动议」事件里就没有任何线索，
            // 只能靠反推）。与本处相对的另一道闸是**落地复检**（见本文件 `受理` 段的注释）——
            // 限速只管「提议」，动议能否真正落地由落地复检把关。
            RoundtableDiagnostics.LogError(
                $"[立族·AI 提议] {kingdom.Name}｜**限速通过**："
                + (lastFoundDay == int.MinValue
                    ? "该王国尚无成立记录"
                    : $"距最近一次成立（`{lastClanId}` 第 {lastFoundDay} 天）已 {(int)CampaignTime.Now.ToDays - lastFoundDay} 天 ≥ {FoundRateLimitDaysFor(kingdom)}")
                + "（限速只约束提议；落地另有落地复检）");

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
                + $"｜**代价轨 {(string.IsNullOrEmpty(offered) ? $"钱（{SourceSupportGoldFor(kingdom)}）" : $"地（{offered}）")}**"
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

    }
}
