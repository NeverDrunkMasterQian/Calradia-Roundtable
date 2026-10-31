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
        //  P3b · 统一装配序列（《立族稿》§4.4.2 的 ⓪~⑭ ＋ **整段回滚**）
        // ══════════════════════════════════════════════════════════════════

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

            // ⚠️⚠️ **立族终身一次**（**2026-10-25 用户口径**："每个家族只允许一次立族"）——
            //   位置刻意放在**动任何东西之前**：这是三道口里的**最后一道（也是唯一权威的一道）**。
            //   提议侧（`ShouldClanFoundAsSource`）与受理复检（`ResolvePendingMotions`）都会先拦，
            //   但改版前已存在的待批动议、玩家手上的旧动议、以及"同一家族多条动议"的并发窗口
            //   都可能绕过前两道 ⇒ **只有这里能保证"绝无第二次"**。
            //   ⚠️ 返回 false ⇒ 调用方按既有处置（退回待批 / 连续失败 2 次作废），不新增机制。
            if (HasReachedFoundLimit(source))
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 中止：主家 {source.Name} **已经立过一次族**"
                    + $"（上限 {MaxFoundingsPerSourceClan} 次，每族终身一次）——动议 {motion.Id} 未执行");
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
                        $"[立族·成立] 中止：**钱轨**但主家 {source.Name} 付不起资金支援 {SourceSupportGoldFor(kingdom)}"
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
            //    本条**只管新家族的族性**：族名、家族旗、`Clan.Culture`、以及**我们凭空造的 4 名定制 NPC（2 男 2 女）**。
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
                // **政体大修 · 批二（共和）= 新族更强**：等级取**档案** `NewClanTier`
                //   （默认 2 ＝ 原生 `CompanionToLordClanStartingTier`；共和 3 —— 用户："共和政体的立族出来的
                //   新家族要比其他家族更强"）。其余政体取值不变 ⇒ 逐字同旧。
                int newTier = RoundtableEngine.GetGovernment(kingdom).NewClanTier;
                if (newTier <= 0)
                    newTier = Campaign.Current?.Models?.ClanTierModel?.CompanionToLordClanStartingTier ?? 2;
                SetClanTier(newClan, newTier);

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

                // ⑨ 注入 4 名定制 NPC（**2026-10-31 用户口径：固定 2 男 2 女**；不论随迁几人，
                //    注入数固定 4 ⇒ 成年保底恒 ≥ 4；名额表见 `ClanFoundationEngine.CustomNpcSlots`）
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
                // **政体大修 · 批二（共和）**：注入数量按档案（默认 3；共和 4 —— "体现对派系扩张的欲望"）。
                injected.AddRange(InjectCustomNpcs(newClan, culture, settlement,
                    RoundtableEngine.GetGovernment(kingdom).InjectNpcCount));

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
                    supportPaid = PaySourceSupport(source, newClan, SourceSupportGoldFor(kingdom));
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
                // **2026-10-06 字段闭合批**：`adults` 原先既进字段（`AdultCountAtFounding`，该字段零读取、已删）
                // 又被下面的"立族·成立"日志读。**字段删了、日志要留**（它是"成立那一刻成年 ≥3"的当场读数，
                // 红线 4：打印真正算出的值）⇒ 保留现算，但不再落字段。
                int adults = CountAdults(newClan);
                var record = new ClanFoundationRecord
                {
                    // **P0-3（2026-10-01 交叉审核）**：必须记**实际** StringId，不能记"请求 id"——
                    // `Clan.CreateClan` 首行即 `FindNextUniqueStringId<Clan>(...)`，**撞号会自动加数字后缀**。
                    // 记请求 id 的后果：真家族（`..._1`）**不入账** ⇒ 保命补丁 `IsOurs` 判"不是我们的"（真家族
                    // 失去 28 天兜底）、自救/自愈/观测/分封认领全部作用在**僵尸壳**上，而僵尸壳还永久占 id。
                    NewClanId = newClan.StringId,
                    SourceClanId = source.StringId ?? "",
                    GrantedSettlementId = settlement.StringId ?? "",
                    FoundedDay = day,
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
                    + $"（男 {injected.Count(h => h != null && !h.IsFemale)} / 女 {injected.Count(h => h != null && h.IsFemale)}）"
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
                        ? $"｜**钱轨**：主家资金支援 {supportPaid}/{SourceSupportGoldFor(kingdom)}（{source.Name} → {newClan.Name}）"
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
        private static int PaySourceSupport(Clan source, Clan newClan, int amount)
        {
            if (source?.Leader == null || newClan?.Leader == null)
            {
                RoundtableDiagnostics.LogError("[立族·资金支援] 未能支付：主家或新家族的族长为空");
                return 0;
            }

            int payerBefore = source.Leader.Gold;
            int payeeBefore = newClan.Leader.Gold;
            int pay = Math.Min(amount, Math.Max(0, payerBefore));
            if (pay > 0)
            {
                source.Leader.ChangeHeroGold(-pay);
                newClan.Leader.ChangeHeroGold(pay);
            }

            RoundtableDiagnostics.LogError(
                $"[立族·资金支援] 主家 {source.Name}（族长 {source.Leader.Name}）→ 新家族 {newClan.Name}"
                + $"（族长 {newClan.Leader.Name}）：应付 {amount} / 实付 {pay}"
                + $"｜主家 第纳尔 {payerBefore} → {source.Leader.Gold}"
                + $"｜新家族 第纳尔 {payeeBefore} → {newClan.Leader.Gold}"
                + (pay < amount ? " ⚠ 主家余额不足，仅付部分" : ""));
            return pay;
        }

        /// <summary>
        /// 成年成员数 —— **2026-10-06 字段闭合批**：不再进字段（`AdultCountAtFounding` 已删：零读取），
        /// **只供"立族·成立"日志**打印当场读数（口径一：成立那一刻成年 ≥3，可在日志里当场核）。
        /// </summary>
        private static int CountAdults(Clan clan)
        {
            if (clan?.Heroes == null) return 0;
            int n = 0;
            foreach (var h in clan.Heroes)
                if (h != null && h.IsAlive && !h.IsChild) n++;
            return n;
        }

    }
}
