using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
// 别名单引用：GameState 命名空间下也有 KingdomState，整段 using 会与 Models.KingdomState 撞名
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 圆桌会议引擎：每年1月召集领主、生成决议。
    /// 三角指数公式依据蓝图 §4.1 第一步；贵族个人评分依据蓝图 §4.1 第二步。
    /// 所有指数归一化到 [0,100]，便于跨王国比较与 UI 仪表盘展示。
    /// </summary>
    public static partial class RoundtableEngine
    {
        // ---- 归一化基准（Phase 5 接入 MCM 后可覆盖）----
        /// <summary>
        /// 经济质量满分基准（家族金币总和）。2026-09-11 由 500 万提到 **1200 万**。
        ///
        /// 前情：2026-09-10 从 50 万提到 500 万，本意是止住"所有王国经济恒 100"。
        /// 但实测（1094 年存档）仍有 **4 个王国（瓦兰迪亚/诺德/西帝国/阿塞莱）经济卡在 100.0**，
        /// 等于给它们白送 0.40×100 = **40 分常数**——这正是"自我指数系统性虚高、国情永远
        /// 指向建设、AI 从不提远征"的根因之一（见 项目报告「自我虚高」）。
        /// 提到 1200 万后，富国也落到 40~70 区间，经济项才重新具备区分度。
        /// </summary>
        private const float EconomicMassReference = 12000000f;
        private const float RelationMin = -100f;         // 个人关系下限
        private const float RelationMax = 100f;          // 个人关系上限

        /// <summary>
        /// 扩张压力满分所需交战国数。2026-09-10 由 4 改为 **3**：
        /// 原值下 1 个敌国只给 25 分（100/4）、2 个给 50，战况对自我指数的影响偏弱；
        /// 改后 1 个敌国给 33 分、2 个给 67 分，开战与否更能体现在国情的"自我"上。
        /// </summary>
        private const float WarsForFullPressure = 3f;

        // 自我指数子项权重：国库 / 领地安全 / 扩张需求
        //
        // 2026-09-11 接手修正：SecurityWeight 0.30→**0.20**、ExpansionWeight 0.30→**0.40**。
        // 依据实测（1094 年存档）：**治安对各国近乎常数**（普遍 72~100，稳送约 25 分），
        // 信息量极低却占 0.30 权重；而"扩张压力"（0~100，随敌国数从 0 跨到 100）
        // 才是真正能区分王国的维度。把权重从"常数项"移给"变量项"，
        // 是修正"自我恒为三项最高"（→ 国情永远指向建设 → AI 从不提远征）的必要一步。
        private const float TreasuryWeight = 0.40f;
        private const float SecurityWeight = 0.20f;
        private const float ExpansionWeight = 0.40f;

        /// <summary>
        /// 超我指数子项权重：民众忠诚 / 文化统一度 / 治理均衡度。
        /// 2026-09-10 调整：忠诚 0.45→**0.40**、文化 0.30→**0.35**。
        /// 依据：实测忠诚普遍 47~75、文化普遍 87~100——文化既高且稳，加重它可把超我整体抬起，
        /// 让超我主导的**远征 / 大远征**真正有机会胜出（此前 69 场会议里这两档一次都没出现过）。
        /// 另一半抬升来自 EconomicMassReference 的修正——自我不再白拿 40 分后，超我自然相对走高。
        /// </summary>
        private const float LoyaltyWeight = 0.40f;
        private const float CultureWeight = 0.35f;
        private const float GovernanceWeight = 0.25f;

        /// <summary>王国状态的内存注册表；通过 RoundtableBehavior.SyncData 随战局存档/读档。</summary>
        internal static Dictionary<string, KingdomState> States { get; private set; } =
            new Dictionary<string, KingdomState>();

        /// <summary>
        /// 本次游戏进程内，玩家圆桌会议界面已经弹过的那一场会议的标识（空串表示还没弹过）。
        ///
        /// 存在理由：该去重标记不参与持久化，读档后无从得知"这场会议的界面玩家是否已经看过"，
        /// 于是每次读档都得重新静默补齐一次决议；若补齐就无条件挂起待弹，
        /// 玩家反复读档会被反复弹窗。
        /// 用它做进程内去重：标识相同的会议在同一次游戏运行里只弹一次界面，
        /// 既不会因读档重复打扰，也不会像旧实现那样把本该看到的圆桌会议彻底吞掉。
        ///
        /// 标识取「召开天数 + 召开原因 + 决议目标」三元组而非会期编号：
        /// 战况驱动后已无会期概念，同一天还可能因多条战线先后召开数次，
        /// 唯有三者组合才能准确区分"是不是同一场会"。
        /// </summary>
        private static string _playerCouncilShownKey = "";

        /// <summary>
        /// 本次游戏进程内的召开序号（自增）。战况驱动后已无会期编号，
        /// 此值仅用于日志与界面的"第 N 届"显示，不参与任何判定。
        /// </summary>
        // ⚠️ **2026-10-07 移除**：原 `private static int _councilSeq`（"第 N 届"的静态显示序号）——
        // 换局/读档时被清零 ⇒ **届数又从 1 数起**（用户实测："总共开了几届会的计数也是不对的"）。
        // 现改走 `KingdomState.CouncilSeqTotal`（随存档持久化于 `RoundtableSaveState[26]`）⇒ 跨读档连续。

        /// <summary>本场会议的去重标识：召开天数 + 原因 + 决议目标。</summary>
        private static string CouncilKey(KingdomState state)
            => state == null
                ? ""
                : $"{state.CouncilDay}|{(int)state.RoundtableReason}"
                  + $"|{state.CurrentResolution?.TargetKingdom?.StringId ?? "-"}";

        /// <summary>清空内存状态缓存（新开战局/读档时由 SubModule 调用），避免跨战局残留旧王国状态。
        /// 战况快照一并清空：否则读档后首帧会拿上一战局的快照做 diff，
        /// 把两个战局之间的战况差异误报成"新开战线／战事结束"。
        /// 被清掉的是纯粹的短期运行期状态（战线偏好、进行中的竞标等），它们按变更案 §7.1 本就不持久化。
        /// 时序说明（P4）：behavior 先注册、SyncData 后执行，故本次清理发生在读档恢复之前，
        /// 不会把存档里恢复出来的国民度/决议一并抹掉。</summary>
        internal static void ClearStates()
        {
            States = new Dictionary<string, KingdomState>();
            RoundtableWarTracker.Reset();
        }

        /// <summary>
        /// 重置"本场会议界面已弹过"的进程内去重，并清空战况快照（仅在新开战役时调用）。
        /// 读档时不重置——正是靠它避免反复读档被反复弹窗。
        /// 但新战役必须重置：不同战役可能起始于同一年份、同一战线，
        /// 若不重置，玩家在同一进程内开第二局时开局那一场会被去重误伤而不再弹出。
        /// </summary>
        internal static void ResetPlayerCouncilShown()
        {
            _playerCouncilShownKey = "";
            RoundtableWarTracker.Reset();
        }

        /// <summary>
        /// **清理跨战局的静态残留**（P3 §6.4 · 2026-10-01 交叉审核；由 <see cref="RoundtableSessionReset"/> 调用）。
        ///
        /// ⚠️ **刻意不含 `_playerCouncilShownKey`**：它由 <see cref="ResetPlayerCouncilShown"/> 在**仅新开战役**时清，
        /// 读档**不清**（正是为了"反复读档不被反复弹窗"，见其注释）。本方法只清**跨局即失效**的两项：
        ///   · `_pendingManualCouncil` —— **握着上一局的 `Kingdom` 引用**（跨局对象已失效）；
        ///   · **会议届数不再重置** —— 已改走 `KingdomState.CouncilSeqTotal`（**随存档连续**，2026-10-07 用户反馈修正）。
        /// </summary>
        public static void ResetSessionStatics()
        {
            // （原 `_councilSeq = 0` 已删：届数改随存档，见 `KingdomState.CouncilSeqTotal`）
            _pendingManualCouncil = null;
            // **2026-10-06 性能批 B1**：私盟计数缓存是按 `KingdomState.KingdomId` 存的**跨局内存态**
            // ⇒ 换局/读档必须清，否则旧局的份数会被套到新局同一王国上。
            InvalidatePactCaches();
            // **2026-10-06 字段闭合批 · 清理点补齐**：`PendingPactKind`（UI 选中、待签的私盟类别）
            // 原先**不在任何重置里** ⇒ 跨局残留：新局里玩家若从"缔结私盟"中途退出，会带着上一局的类别直接进"选对象"页。
            PendingPactKind = 0;
        }

        public static KingdomState GetOrCreateState(Kingdom kingdom)
        {
            if (!States.TryGetValue(kingdom.StringId, out var state))
            {
                state = new KingdomState { KingdomId = kingdom.StringId };
                States[kingdom.StringId] = state;
            }
            return state;
        }

        public static KingdomState GetState(Kingdom kingdom)
            => States.TryGetValue(kingdom.StringId, out var state) ? state : null;

        /// <summary>
        /// 玩家是否该王国的统治者（君主）：统治家族即玩家家族，或玩家角色就是王国领袖。
        /// 圆桌会议决议应由王国统治者决断——玩家是君主则弹 UI 由玩家决断；
        /// 若统治者是 AI（玩家只是封臣或他国成员），则由 AI 统治者按统治家族提案决断，玩家不干预。
        /// </summary>
        public static bool IsPlayerRuler(Kingdom kingdom)
        {
            if (kingdom == null) return false;
            var pc = Clan.PlayerClan;
            if (pc == null) return false;
            return kingdom.RulingClan == pc || kingdom.Leader == Hero.MainHero;
        }

        /// <summary>
        /// 玩家**是否有资格以本国成员身份参与国事**（变更案 2026-09-20 §4.2 收口；
        /// **2026-09-21 语义升格**为「**全部国事入口的单一判据**」，见《变更案-2026-09-21-两级会议体系》§3.8）。
        ///
        /// 规则：提案者 ∈ { 君主, 封臣 }，**且非雇佣军**。
        ///
        /// ⚠️ **调用方须知（2026-09-21）**：本方法现在是**国事入口的守门人**——凡"要不要让玩家进某个
        /// **国事**入口"，**一律调它**，**严禁**再自写
        /// `playerIsVassal = !IsPlayerRuler(k) &amp;&amp; pc != null &amp;&amp; pc.Kingdom == k`——
        /// 那正是"雇佣军被误判为封臣"的根源（全库曾有 **7** 处，见 §3.8 清点表）。
        /// **家事（家族会议）不归它管**：雇佣军照常可开家族会议（基线的边界是"国事"，不是"一切"）。
        ///
        /// 为什么要收口：此前这套身份判定是**散落**在各处的
        /// （`!IsPlayerRuler(kingdom) &amp;&amp; Clan.PlayerClan != null &amp;&amp; Clan.PlayerClan.Kingdom == kingdom`），
        /// 它**没有排除雇佣军**——而雇佣军家族同样满足"族属该王国"，于是雇佣军玩家被当成了
        /// 可以提案的封臣。收口成单一入口后，口径只有一处，不会再各写各的。
        ///
        /// **2026-09-28 转正**：本判定已是**唯一口径**——雇佣军**没有**提案资格。
        /// （原写法"挂总开关、关态逐字同旧口径"随立族轨转正一并删除；旧的散落判定不再存在。）
        /// </summary>
        public static bool IsPlayerProposer(Kingdom kingdom)
        {
            if (kingdom == null) return false;
            var pc = Clan.PlayerClan;
            if (pc == null) return false;

            bool eligible = IsPlayerRuler(kingdom) || pc.Kingdom == kingdom;

            // 2026-09-28 转正：唯一口径——雇佣军无提案资格（旧口径的"关态分支"已删）
            return eligible && !pc.IsUnderMercenaryService;
        }

        /// <summary>
        /// **是否雇佣兵家族**（**2026-10-09 用户口径**）。
        ///
        /// 用户原话：*"修正一下所有的逻辑，除了国策都不应该对雇佣兵家族有关，包括各种机制，
        /// 要不我当个雇佣兵还被国王褫夺，那我这雇佣兵不是白当了？"*
        ///
        /// **规则（用户拍板，逐条落地）**：
        ///   · **国策（战略决议）保留** —— 雇佣兵要打仗，这条是它的本职；
        ///   · **国事／君权类一律排除**：褫夺／恩典／赐婚／分封／各家之议席位／逼宫；
        ///   · **家事保留但三条限制**：**立族不可**（*"那是正式贵族才有的权利"*）／
        ///     **私盟不可签经济**（军事与政治可）／**派系可被吸纳，但不可当领袖**。
        ///
        /// ⚠️ 判据用**原生** `Clan.IsUnderMercenaryService`（**单一数据源**，与 `IsPlayerProposer` 同一字段）。
        /// ⚠️ 用法：**凡是"取本国合格家族"的列表，都要它** —— 这是 §3.8 雇佣军基线的**扩展**：
        /// 基线只管"国事入口"，本次把**君权与内政**也一并排掉。
        /// </summary>
        public static bool IsMercenaryClan(Clan clan) => clan?.IsUnderMercenaryService == true;


        /// <summary>
        /// 议和否决分：写入 GetScoreOfDeclaringPeace 的返回值，使议和在任何情形下都不会被提出。
        /// 之所以用绝对值覆盖而非"扣分"，见 IsPeaceBlocked 的说明——扣分是相对的，拦不住原生高分。
        /// </summary>
        public const float PeaceVetoScore = -100000f;

        /// <summary>
        /// 该王国在当前决议下是否与某国「禁止议和」——即 MOD 对原生议和的接管点。
        ///
        /// 封锁期即本决议的有效期：决议是就某一条战线裁定的，战争结束（目标停战）后
        /// 会触发 TargetLost 重开会议、重定方针，封锁随之解除，无需任何额外状态。
        /// 决议退回建设/防御等非死战档时同样自动解除——正对应"这一仗不打到灭国不罢手"。
        ///
        /// 只锁"决议矛头所指"的那一国：大远征打 A 国时，与 B 国的停战仍可正常进行。
        /// 若不分对象全锁，王国会被钉死在所有战线上，多线战争永远无法收尾。
        /// </summary>
        public static bool IsPeaceBlocked(Kingdom kingdom, IFaction target)
        {
            if (kingdom == null || target == null) return false;

            var res = GetState(kingdom)?.CurrentResolution;
            if (res?.TargetKingdom == null) return false;
            if (res.TargetKingdom.StringId != target.StringId) return false;
            if (!IsTotalWarLevel(res.Level)) return false;

            // **2026-10-18 用户实测（"我和瓦兰迪亚的宣战没办法求和…打出 3:1 战损，早就该可以求和了"）**：
            // **大远征不是"无条件不谈和"** —— 原先只锁不开口，后果是：
            //   · 敌方开大远征打你 ⇒ 你的求和提议在**对方模型**里恒为 `PeaceVetoScore`（-100000）⇒ 永远拒绝；
            //   · 算分里**没有任何战况项** ⇒ 打到 3:1、拿下几座城，表现完全一样，像"存档坏了"。
            // 现加**时间豁免**：封锁只维持 `PeaceBlockGraceDays`（默认 84 天 ＝ Calendar 一年），之后自动解除。
            // （大远征自身的 3 年上限仍由 `ResolutionTermDays` 把住；本条只负责"**留一个议和出口**"。）
            // ⚠️ **战损类豁免（按丢城数／战功比）刻意未做**：它需要"开战前的城池快照"，
            //    属存档字段级改动，已登记在 `项目报告.md` 卡点；先给最稳的一条时间出口。
            if (res.StartDay > 0 && CurrentDay - res.StartDay >= PeaceBlockGraceDays)
            {
                RoundtableDiagnostics.Log(
                    $"[议和] {kingdom.Name} 的大远征已持续 {CurrentDay - res.StartDay} 天"
                    + $" ≥ {PeaceBlockGraceDays} ⇒ **解除对 {target.Name} 的议和封锁**（时间豁免；不给出口战争永无收尾）");
                return false;
            }

            return true;
        }

        /// <summary>
        /// **大远征议和封锁的时限**（天）：超时自动解除。84 ＝ 骑砍2 Calendar 一年
        /// （一年四季、每季 21 天，见本类 `DaysPerYear`）。
        ///
        /// 为什么是 84：大远征自身上限 3 年（`GreatExpeditionMaxDurationYears`），
        /// 若封锁一直持续到 3 年，等于"任何一方都无权收手"——那不是死战，是死锁。
        /// </summary>
        public const int PeaceBlockGraceDays = 84;

        /// <summary>
        /// 死战档位：决议有效期内绝不单方面议和。目前仅「大远征」。
        /// 单独成法，便于日后按 MCM 配置扩展为可指定的档位集合。
        /// </summary>
        public static bool IsTotalWarLevel(MobilizationLevel level)
            => level == MobilizationLevel.GreatExpedition;

        /// <summary>骑砍2 日历：一年四季、每季 21 天。</summary>
        private const int DaysPerYear = 84;

        /// <summary>
        /// **大远征最长持续年数**：超过则强制重开圆桌会议重新定夺（安全阀门，防止永不停战）。
        /// ⚠️ 2026-09-28 起它只是 <see cref="ResolutionTermDays"/> 表中**那一行**的取值，**不再是唯一上限**。
        /// </summary>
        public const int GreatExpeditionMaxDurationYears = 3;

        /// <summary>
        /// **各档位的"时间上限"（天）**——**只有大远征有**（**2026-09-28 用户口径订正**）。
        ///
        /// ⚠️⚠️ **订正说明**：本表一度给骚扰/袭击/远征也设了时间期限（42/84/168），**已按用户口径撤回**——
        /// 用户原话：「**每个决策的类型也不一样，所以不能单纯看时间**，大远征看时间是因为
        /// **大远征不能提休战**；其他挡位都有明确的目标……」
        /// ⇒ **时间不是它们的出口，目标达成才是**（骚扰＝预定村镇全被掠夺、袭击＝预定城堡全拿下、
        ///    远征＝预定城市全拿下 ⇒ 触发一次"要不要停战"的御前会议）。
        ///    至于"目标永远打不成"的兜底：用户口径是「**时间打长了自然会有原版的休战兜底**，
        ///    再不行可以开御前会议改目标」⇒ **不设兜底时限**。
        ///
        /// | 档位 | 时间上限 | 出口 |
        /// |---|---|---|
        /// | 建设 / 防御 | 0（无期限） | 只由战况/和平期兜底重议 |
        /// | 骚扰 / 袭击 / 远征 | **0（无时间上限）** | **目标达成 ⇒ 停战会议**（见 `WarObjective` 账本） |
        /// | **大远征** | **252 天（3 年）** | 到期强制重议（**因为它不能议和，没有别的出口**） |
        /// </summary>
        private static int ResolutionTermDays(MobilizationLevel level)
        {
            switch (level)
            {
                case MobilizationLevel.GreatExpedition:
                    return DaysPerYear * GreatExpeditionMaxDurationYears;                 // 252 天（既有三年，唯一有时间上限的档）
                default: return 0;                                                        // 其余档位：无时间上限
            }
        }

        /// <summary>该档位**是否有期限**（供界面 / 日志 / 计时判断）。</summary>
        public static bool HasTerm(MobilizationLevel level) => ResolutionTermDays(level) > 0;

        /// <summary>该档位的期限（天）；0 ＝ 无期限。</summary>
        public static int TermDays(MobilizationLevel level) => ResolutionTermDays(level);

        // ══════════════════════════════════════════════════════════════════
        //  **战争目标账本**（**2026-09-28 · 用户口径**）
        //
        //  用户原话：「**单一多选，但是要保留每次开会的既定目标，直到停战以后一次性清空——
        //  不论达成还是没达成**，以防多次宣战/被宣战造成的目标覆盖」。
        //  ⇒ 目标**不挂在决议上**（决议每次开会都会被重算覆盖 ✗），而是按**敌国**记账：
        //     会议结论里的目标**并入**（只增不改）；与该敌**停战**时整条**一次性清掉**。
        // ══════════════════════════════════════════════════════════════════

        /// <summary>取该王国针对某敌国的既定目标（没有则 null）。</summary>
        public static WarObjective GetWarObjective(KingdomState state, Kingdom enemy)
        {
            if (state == null || enemy?.StringId == null) return null;
            state.WarObjectives ??= new List<WarObjective>();
            return state.WarObjectives.FirstOrDefault(o => o != null && o.EnemyKingdomId == enemy.StringId);
        }

        /// <summary>
        /// 把本次会议定下的目标**并入**该敌国的既定账本（**只增不改**）。
        /// ⚠️ 这就是"**保留每次开会的既定目标**"的落点：新会议只会**加**，不会覆盖旧目标。
        ///
        /// **2026-10-06 用户口径 · 骚扰档展开**：`targets` 里装的是**选择层**的据点
        /// （玩家/引擎点的是什么）；**骚扰档点的是"城堡/城市"**（见 `DraftGenerator.IsSettlementMatchingKind`），
        /// 而部队实际要打的是它们**下辖的村庄** ⇒ 本方法在此做**展开**（执行层）。
        /// 这样"玩家选的是城/堡、部队掠的是村庄"两件事分开，而"骚扰的搞定＝**预定村镇全被掠夺**"
        /// 这条判定（`WarObjectiveEngine`）**一个字都不用改**。
        /// </summary>
        /// <param name="level">本次决议的动员档位（**必须传**：骚扰档靠它决定是否展开为属村）。</param>
        public static void MergeWarObjective(KingdomState state, Kingdom enemy, IEnumerable<Settlement> targets, int day, MobilizationLevel level)
        {
            if (state == null || enemy?.StringId == null || targets == null) return;

            state.WarObjectives ??= new List<WarObjective>();
            var obj = GetWarObjective(state, enemy);
            if (obj == null)
            {
                obj = new WarObjective { EnemyKingdomId = enemy.StringId, AgreedDay = day };
                state.WarObjectives.Add(obj);
            }

            int added = 0;
            int expandedToVillages = 0;
            foreach (var s in targets)
            {
                if (s?.StringId == null) continue;

                // ── **骚扰档：城/堡 ⇒ 展开为其下辖村庄**（用户 2026-10-06）────────────────────
                if (level == MobilizationLevel.Harass)
                {
                    int vAdded = 0;
                    foreach (var v in BoundVillageSettlements(s))
                    {
                        if (v?.StringId == null || obj.TargetSettlementIds.Contains(v.StringId)) continue;
                        obj.TargetSettlementIds.Add(v.StringId);
                        vAdded++; added++;
                    }
                    expandedToVillages += vAdded;
                    // 兜底：该城/堡**没有属村**（或取属村失败）⇒ 记账仍落在**它自己**身上 ——
                    // 否则"玩家点了目标、账本却没记"会让这场战争的目标**凭空消失**（比多记一个据点糟得多）。
                    if (vAdded == 0 && !obj.TargetSettlementIds.Contains(s.StringId))
                    {
                        obj.TargetSettlementIds.Add(s.StringId);
                        added++;
                    }
                    continue;
                }

                if (obj.TargetSettlementIds.Contains(s.StringId)) continue;

                obj.TargetSettlementIds.Add(s.StringId);
                added++;
            }

            // **目标更新过** ⇒ 允许再复核一次停战（见 `KingdomState.PeaceDeclinedDay`）
            if (added > 0) obj.LastMergedDay = day;

            if (added > 0)
                RoundtableDiagnostics.LogError(
                    $"[战争目标] {enemy.Name} 的目标账本**并入 {added} 个**（共 {obj.TargetSettlementIds.Count} 个"
                    + (expandedToVillages > 0 ? $"｜其中**由城/堡展开的属村 {expandedToVillages} 个**（骚扰档）" : "")
                    + $"｜首定于第 {obj.AgreedDay} 天｜第 {day} 天并入）"
                    + "｜口径：既定目标**只增不改**，与该敌**停战**时才一次性清空");
        }

        /// <summary>
        /// 取据点**下辖村庄的据点对象**（供骚扰档展开用）。
        /// 原版 `Settlement.BoundVillages` 在据点被毁/易主时可能抛 ⇒ **失败按空处理**，
        /// 由调用方兜底（口径与 `DefenseRequestEngine` 取属村处一致：**宁少勿崩**）。
        /// </summary>
        private static List<Settlement> BoundVillageSettlements(Settlement s)
        {
            var list = new List<Settlement>();
            try
            {
                foreach (var v in s.BoundVillages)
                {
                    var vs = v?.Settlement;
                    if (vs != null) list.Add(vs);
                }
            }
            catch { /* 取属村失败 ⇒ 空表（调用方兜底：记账落回据点自身） */ }
            return list;
        }

        /// <summary>与该敌**停战** ⇒ **一次性清空**它的目标账本（不论达成与否）。</summary>
        public static void ClearWarObjective(KingdomState state, Kingdom enemy)
        {
            if (state?.WarObjectives == null || enemy?.StringId == null) return;
            var obj = GetWarObjective(state, enemy);
            if (obj == null) return;

            state.WarObjectives.Remove(obj);
            RoundtableDiagnostics.LogError(
                $"[战争目标] 与 {enemy.Name} **已停战** ⇒ 清空其目标账本"
                + $"（原有 {obj.TargetSettlementIds.Count} 个目标，**不论达成与否一律清掉**）"
                + "｜口径：目标只在该敌**停战**时清空（用户 2026-09-28）");
            }

            /// <summary>
            /// **决议落定（唯一入口）**（**P1-1 · 2026-10-01 交叉审核**）。
            ///
            /// **为什么必须有它**：`MergeWarObjective` 原先**只有一个调用点**（本类 `TriggerCouncil`），
            /// 而**玩家点名的目标**是在 `RoundtableUI.FinalizeResolution` 里才写进决议的 ⇒
            /// "战争目标账本"里记的其实是**那份将被丢弃的 AI 预案**：玩家把点名的城全打下来可能**不开会**，
            /// 反而 AI 预案里的目标被"达成"时开会 —— 与用户口径「保留**每次开会的**既定目标」不符。
            ///
            /// ⇒ 把"落定"四件事收成一处：**计时起点 ＋ 目标入账 ＋ 议和封锁留痕 ＋ 动员代价留痕**，
            /// 由 `TriggerCouncil`（会议默认决议）与 `RoundtableUI.FinalizeResolution`（玩家定稿）**共用**。
            /// ⚠️ 幂等口径：并入是"只增不改"、后两条只是日志 —— 重复调用不会写错账（最多多一行日志）。
            /// </summary>
            public static void CommitResolution(Kingdom kingdom, KingdomState state, string source)
            {
            var res = state?.CurrentResolution;
            if (kingdom == null || res == null) return;

            // ① 计时起点：凡**有期限**的档位（骚扰/袭击/远征/大远征）刷为当前召开日；无期限档（建设/防御）置 0
            res.StartDay = HasTerm(res.Level) ? state.CouncilDay : 0;

            // ② 战争目标入账：**进攻档 ＋ 有矛头国**才入账（建设/防御是内政档，不产生对外目标）
            if (res.TargetKingdom != null
               && res.Level >= MobilizationLevel.Harass
               && res.TargetSettlements != null
               && res.TargetSettlements.Count > 0)
            {
               // **2026-10-06**：把档位一并传下去 —— 骚扰档要在账本层**展开为下辖村庄**（见该方法）。
               MergeWarObjective(state, res.TargetKingdom, res.TargetSettlements, state.CouncilDay, res.Level);
            }

            // ③ 死战档（大远征）的议和封锁留痕（封锁期即本决议有效期：战争结束即自动解除）
            if (IsTotalWarLevel(res.Level) && res.TargetKingdom != null)
            {
               RoundtableDiagnostics.Log(
                   $"[议和封锁] {kingdom.Name} 处于「{DraftGenerator.NameOf(res.Level)}」，"
                   + $"对 {res.TargetKingdom.Name} 的议和已封锁，直至决议变更或战争结束。");
            }

            // ④ 动员代价留痕（与 StateManager 的扣费同口径：**未与决议目标交战则不收**）
            if (DraftGenerator.IsOffensive(res.Level))
            {
               var costTarget = res.TargetKingdom;
               bool fightingTarget = costTarget != null && costTarget != kingdom && kingdom.IsAtWarWith(costTarget);
               RoundtableDiagnostics.Log(fightingTarget
                   ? $"[动员代价] {kingdom.Name}「{DraftGenerator.NameOf(res.Level)}」"
                     + $" → {StateManager.DescribeMobilizationCost(res.Level)}"
                   : $"[动员代价] {kingdom.Name}「{DraftGenerator.NameOf(res.Level)}」"
                     + $" → 备战中（矛头 {costTarget?.Name?.ToString() ?? "未指定"} 尚未交战），不产生每日动员代价");
            }

            RoundtableDiagnostics.Log($"[决议落定] {kingdom.Name}「{DraftGenerator.NameOf(res.Level)}」"
               + $"｜来源={source}｜计时起点 {res.StartDay}｜目标 {res.TargetSettlements?.Count ?? 0} 处");
            }


        /// <summary>
        /// **每日收口**：对已经**不再交战**的敌国，清掉其目标账本（＝"停战以后一次性清空"的落地）。
        /// ⚠️ 读档后也跑 ⇒ 老档里"仗早打完了却还挂着目标"的残账会被自然清掉。
        /// </summary>
        public static void PruneWarObjectives(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.WarObjectives == null || state.WarObjectives.Count == 0) return;

            foreach (var obj in state.WarObjectives.ToList())
            {
                if (obj == null) { state.WarObjectives.Remove(obj); continue; }
                var enemy = DraftGenerator.FindKingdom(obj.EnemyKingdomId);
                if (enemy == null) continue;                      // 国已亡：账本留着（下次开会自然重定）
                if (kingdom.IsAtWarWith(enemy)) continue;         // 仍在交战 ⇒ 保留

                // **2026-09-30 抢先留痕**（变更案《停战复核参与感》B 条）：
                // 达成判定要求"全部搞定 **且仍在交战**"⇒ 原版停战一旦先落地，这届复核**永远不会开**。
                // 清账本前先把这一情形说清楚，否则日志看起来像"MOD 漏开了会"（2026-09-30 实测的误判来源）。
                if (WarObjectiveEngine.IsObjectiveReached(kingdom, obj))
                    RoundtableDiagnostics.LogError(
                        $"[停战复核] 未触发：与 {enemy.Name} 的原版停战**抢先**"
                        + $"（既定目标 {obj.TargetSettlementIds.Count} 个**已全部达成**）"
                        + "⇒ 该届复核不再召开（账本随停战清空）"
                        + "｜口径：达成判定要求\"全部搞定 **且仍在交战**\"");

                ClearWarObjective(state, enemy);
            }
        }

        /// <summary>MCM 未就绪时的默认和平期议会间隔：每 1 年一次。</summary>
        private const int DefaultPeaceCouncilIntervalYears = 1;

        /// <summary>当前游戏内天数（整数天）。</summary>
        public static int CurrentDay => (int)CampaignTime.Now.ToDays;

        /// <summary>
        /// 和平期兜底会议的间隔天数：距上次召开超过这么久仍无战事，也要开一次常设会议。
        ///
        /// 存在理由：圆桌会议改由战况驱动后，若长期不打仗，玩家将再也看不到圆桌会议，
        /// 也无法调整战略——MOD 会在和平期彻底静默。故保留一条时间兜底。
        /// 此类会议只定决议方向（建设/防御/战备），绝不自动宣战。
        /// </summary>
        private static int PeacetimeIntervalDays()
        {
            int years = RoundtableSettings.Instance?.PeaceCouncilIntervalYears
                        ?? DefaultPeaceCouncilIntervalYears;
            if (years < 1) years = 1;
            return DaysPerYear * years;
        }

        /// <summary>
        /// 目标失效后的重开冷却天数：决议所指的目标已停战时，隔这么久才重开会议重定方针。
        ///
        /// 冷却不可省：停战后决议的 TargetKingdom 仍指向那个已非敌国的对象，
        /// "目标失效"这个条件会天天成立，没有冷却就会每天重开一次圆桌会议。
        /// 取三天——既让玩家及时看到停战后的方针调整，又不至于被会议打断节奏。
        /// </summary>
        public const int TargetLostCooldownDays = 3;

        /// <summary>
        /// 距上次召开是否已久到该开一次和平期常设会议。
        /// 判定基准是 CouncilDay（上次召开的天数）而非会期编号——战况驱动后已无"会期"概念，
        /// 时间是唯一的兜底尺度。
        /// </summary>
        /// <summary>
        /// **和平期兜底会议是否到期**（长期无战事 ⇒ 定期议事，否则 MOD 在和平期彻底静默）。
        ///
        /// ⚠️ **2026-10-08 用户实测修复**：本判据原先**只看天数**，签名里连 `Kingdom` 都没有 ⇒
        /// **交战国在"档位未到期"时也会被它捞进 `Peacetime` 分支** ⇒ 播报出现
        /// "**承平已久**，决议「远征」…直指 某国"这种自相矛盾（用户原话：
        /// *"如果是战时，那么不应该承平已久；如果是和平状态，那就不应该有远征"*）。
        /// ⇒ 现在补**前置：本国不在任何战争中** —— "承平"的字面前提就是**没有交战敌国**。
        /// ⚠️ 交战国的**定期复核**走 `TargetExpired`（"这一仗打到什么程度"的复核，见 `RoundtableBehavior`），
        /// **不受本判据影响** ⇒ 本修改不会让战时王国停止复核 ✓
        /// </summary>
        public static bool IsPeacetimeCouncilDue(Kingdom kingdom, KingdomState state)
        {
            // 还没开过首届的交给开局补齐，不由这里兜底
            if (state == null || state.CouncilDay <= 0) return false;

            // **"承平"的字面前提：当前没有任何交战敌国**（2026-10-08 修复）
            if (IsAtWarWithAnyone(kingdom)) return false;

            return CurrentDay - state.CouncilDay >= PeacetimeIntervalDays();
        }

        /// <summary>
        /// 本国是否**正与任何国家交战**（供"承平"判据使用，2026-10-08）。
        ///
        /// ⚠️ 只用**原生** `Kingdom.IsAtWarWith`（**单一数据源**）—— 不掺 MOD 自己的目标账本
        /// （账本记的是"议定的目标"，可能与外交状态不同步，例如"和平期备战决议"的假想敌）。
        /// 取不到/异常 ⇒ 视为**无战事**（保守：宁可让兜底会议照常开，也不因异常把定期议事掐死）。
        /// </summary>
        private static bool IsAtWarWithAnyone(Kingdom kingdom)
        {
            if (kingdom == null) return false;
            try
            {
                var all = Kingdom.All;
                if (all == null) return false;
                foreach (var k in all)
                {
                    if (k == null || k == kingdom) continue;
                    if (kingdom.IsAtWarWith(k)) return true;
                }
            }
            catch { /* 取外交状态失败 ⇒ 视为无战事（不掐死定期议事） */ }
            return false;
        }

        /// <summary>
        /// 决议所指的目标是否已失效（该国已非交战国，决议落空）。
        /// 失效即需重开会议重定方针：否则王国会一直挂着"大远征某国"的决议，
        /// 在战争早已结束后继续承担高档位的国耗。
        /// </summary>
        public static bool IsResolutionTargetLost(Kingdom kingdom, KingdomState state)
        {
            var res = state?.CurrentResolution;
            var target = res?.TargetKingdom;
            if (target == null || kingdom == null) return false;

            // **和平期备战决议不适用"战线失效"**：它采用时矛头本就未与我交战（TargetWasEnemy=false），
            // 压根不是为某条战线而定的，自然谈不上"失效"。
            // 若不加这一条，`!IsAtWarWith(target)` 会在和平期恒为真，于是每过 TargetLostCooldownDays(3 天)
            // 就重开一次「战后重整会议」——正是 2026-09-10 修掉的「假想敌自触发死循环」。
            //
            // 注意：这里**不要**退化成"全境无战事就一律 false"——那会把**战后正当的重定方针**
            // （战时决议，战线结束后应重开一次会议改回建设）也一并掐掉。以本标记作判据，两者兼顾。
            if (!res.TargetWasEnemy) return false;

            return !kingdom.IsAtWarWith(target);
        }

        /// <summary>
        /// **当前决议是否已到期、需强制重开圆桌会议重新定夺**（**2026-09-28 由"仅大远征三年"推广为"按档位期限"**）。
        ///
        /// **由来（用户口径）**：「要不要给每个政策一个结束？就是**除了防御和建设以外**，剩下的目标都给一个结束期限」——
        /// 原先只有大远征有三年上限，其余档位（骚扰/袭击/远征）一旦落定就**永不复核**：
        /// 战线还在打（不触发 `TargetLost`）、又没有新战线（不触发 `WarOpened`）时，
        /// 王国会一直挂着那个档位的国耗，直到天荒地老。
        ///
        /// 安全阀门语义（**与既有大远征口径逐字一致，只是推广到各档**）：
        ///   · 到期即**强制重开会议**，让玩家/AI 重新定夺"这一仗打到什么程度"——**不是**强制停战；
        ///   · 计时基准为决议的 `StartDay`（每次重议刷新为当前召开日）；
        ///   · `StartDay` 随决议持久化（`RoundtableSaveState.ResolutionStartDay`）⇒ **跨读档连续**，
        ///     否则反复读档即可无限续期，上限形同虚设；
        ///   · `StartDay <= 0` 视为**未计时**（尚未初始化 / 无期限档）⇒ 不算到期；
        ///   · 期限表见 <see cref="ResolutionTermDays"/>（建设 / 防御 = 0 = 无期限）。
        /// </summary>
        public static bool IsResolutionExpired(KingdomState state)
        {
            var res = state?.CurrentResolution;
            if (res == null || res.StartDay <= 0) return false;

            int term = ResolutionTermDays(res.Level);
            if (term <= 0) return false;                       // 建设 / 防御：无期限

            return CurrentDay - res.StartDay >= term;
        }

        /// <summary>本届会议的显示名（"战时会议"/"常设会议"/"战后重整"），由召开原因推出。</summary>
        private static string BuildTermLabel(RoundtableReason reason)
        {
            switch (reason)
            {
                case RoundtableReason.WarOpened: return Localizer.Get("term_war");
                case RoundtableReason.TargetLost: return Localizer.Get("term_postwar");
                case RoundtableReason.Peacetime: return Localizer.Get("term_peacetime");
                case RoundtableReason.GreatExpeditionExpired: return Localizer.Get("term_ge_expired");
                case RoundtableReason.TargetExpired: return Localizer.Get("term_policy_review");
                case RoundtableReason.ObjectiveReached: return Localizer.Get("term_peace_review");
                case RoundtableReason.Manual: return Localizer.Get("term_manual");
                default: return Localizer.Get("term_annual");
            }
        }
    // 指数刷新与会期处理（原 L527 起）已移入 RoundtableEngine.Council.cs（2026-10-02 拆分）。
    }
}
