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
        private static int _councilSeq = 0;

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
        ///   · `_councilSeq` —— "第 N 届"的显示序号，本局应从 1 重新数（不参与任何判定）。
        /// </summary>
        public static void ResetSessionStatics()
        {
            _councilSeq = 0;
            _pendingManualCouncil = null;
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

            return IsTotalWarLevel(res.Level);
        }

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
        /// </summary>
        public static void MergeWarObjective(KingdomState state, Kingdom enemy, IEnumerable<Settlement> targets, int day)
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
            foreach (var s in targets)
            {
                if (s?.StringId == null) continue;
                if (obj.TargetSettlementIds.Contains(s.StringId)) continue;

                obj.TargetSettlementIds.Add(s.StringId);
                added++;
            }

            // **目标更新过** ⇒ 允许再复核一次停战（见 `KingdomState.PeaceDeclinedDay`）
            if (added > 0) obj.LastMergedDay = day;

            if (added > 0)
                RoundtableDiagnostics.LogError(
                    $"[战争目标] {enemy.Name} 的目标账本**并入 {added} 个**（共 {obj.TargetSettlementIds.Count} 个"
                    + $"｜首定于第 {obj.AgreedDay} 天｜第 {day} 天并入）"
                    + "｜口径：既定目标**只增不改**，与该敌**停战**时才一次性清空");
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
               MergeWarObjective(state, res.TargetKingdom, res.TargetSettlements, state.CouncilDay);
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
        public static bool IsPeacetimeCouncilDue(KingdomState state)
        {
            // 还没开过首届的交给开局补齐，不由这里兜底
            if (state == null || state.CouncilDay <= 0) return false;
            return CurrentDay - state.CouncilDay >= PeacetimeIntervalDays();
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

        /// <summary>
        /// 重算一个王国的**国情**（本我 / 自我 / 超我）并补一次国家精神初始化。
        ///
        /// 2026-09-11 从 <see cref="TriggerCouncil"/> 里抽出来，为的是把"开会"拆成两段：
        ///   · **算国情** —— 第一段，任何需要国情的时候都能单独做；
        ///   · **定决议** —— 第二段，只在真的要开会时做。
        /// 起因：读档时决议已由存档恢复的王国会**跳过整场会议**（见 ResolutionRestored），
        /// 连带把三角指数也算不成了——指数恒为 0，而 `UpdateNationalSpirit` 用它算精神
        /// （target = 50+(0−50)×2 → 夹为 0），于是"精神低落"的全部后果
        /// （叛国阈值下浮到 60%、封臣不忠累积放大、厌战加速）被**凭空触发**。
        ///
        /// 另外澄清一个设计判断：**国情不需要持久化**。三角指数是**世界状态的函数**
        /// （关系/金币/治安/交战数/忠诚/文化/治理，再被**已持久化的**国民度四项侵蚀），
        /// 读档时世界并未变化，故重算得到的与存档时**完全一致**；持久化反而会随天数陈旧。
        /// 真正缺的只是"读档时别忘了算它"。

        public static void RefreshNationalIndices(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;

            state.IdIndex = CalculateIdIndex(kingdom);                // 本我
            state.EgoIndex = CalculateEgoIndex(kingdom);              // 自我
            state.SuperEgoIndex = CalculateSuperEgoIndex(kingdom);    // 超我

            // 精神不持久化 ⇒ 读档后为 0；指数刚算好，立刻补初始化。
            // 否则：①诊断行显示"精神 0"（会被误读成精神崩溃）；
            // ②DivergenceMultiplier 在精神 0 时把逆势加价放大到 2 倍，提案代价凭空虚高。
            StateManager.EnsureNationalSpiritInitialized(state);
        }

        /// <summary>
        /// 圆桌会议触发入口：由 RoundtableBehavior 的 DailyTick 在战况变化或兜底条件满足时调用。
        ///
        /// <paramref name="reason"/> 决定本次会议的定位：
        ///   · WarOpened —— 新开战线（我国宣战他国，或被他国宣战），最主要的触发场景；
        ///   · TargetLost —— 决议所指目标已停战，决议落空，重定方针；
        ///   · Peacetime —— 长期无战事的时间兜底，只定决议方向，绝不自动宣战；
        ///   · Reload —— 读档/开局首帧的静默补齐，只重算战略状态，不弹窗、不播报。
        /// <paramref name="showUi"/> 为 false 时（读档后首帧）不立刻弹出玩家互动界面，
        /// 改为挂起 PlayerCouncilPending，等玩家回到大地图后补弹——静默只代表"稍后再弹"，绝不意味着作废。
        /// <paramref name="notify"/> 为 false 时（读档后首帧）不播报他国决议，
        /// 否则每次读档都会把同一场会议的各国决议重新播报一遍。
        /// </summary>
        public static void TriggerCouncil(
            Kingdom kingdom, RoundtableReason reason, bool showUi = true, bool notify = true)
        {
            var state = GetOrCreateState(kingdom);

            // ══════════════════════════════════════════════════════════════════
            //  **同日去重（P2-5 · 2026-10-01 交叉审核）**：同一天内，同一王国**至多开一届**会议。
            //
            //  来由：自动入口有**两条互相独立**的链——每日战况链（`RoundtableBehavior`：WarOpened /
            //  TargetLost / Peacetime / 到期复核）与战争目标链（`WarObjectiveEngine` → 停战复核）。
            //  两条在同一格里先后命中，就会**同一天连开两届**：后一届把前届刚定下的决议悄悄顶掉
            //  （日志里表现为同一天两条 `[圆桌会议]`，而前一条决议从未生效）。
            //
            //  三条**刻意例外**（都不去重，理由各自独立）：
            //   · `Reload` —— 读档/开局首帧的**静默补齐**，只重算状态、不弹窗不播报（去重会让它永远补不上）；
            //   · `Manual` —— 玩家**主动**召集的御前会议（点了没反应是"坏掉了"的体感；宁多开、勿拒开）；
            //   · `ObjectiveReached` —— **停战复核**：本 MOD 最要紧的一次集体决策（2026-09-30 用户实机
            //     报过"停战以后没开御前会议"）⇒ 宁可多开一届，**也绝不把它吞掉**。
            //  被跳过的自动原因**留痕**（不是静默丢弃），且它自己已写好的状态
            //  （`PendingPeaceEnemyId` / `PreferredTargetIds` 等）**保持不动** ⇒ 下次会议照样看得到。
            // ══════════════════════════════════════════════════════════════════
            if (reason != RoundtableReason.Reload
                && reason != RoundtableReason.Manual
                && reason != RoundtableReason.ObjectiveReached
                && state.CouncilTerm > 0
                && state.CouncilDay == CurrentDay)
            {
                RoundtableDiagnostics.Log(
                    $"[圆桌会议] {kingdom.Name} 第 {CurrentDay} 天已开过会议（第 {state.CouncilTerm} 届："
                    + $"{state.CouncilTermLabel}）⇒ 本次「{BuildTermLabel(reason)}」**不再重复召开**"
                    + "（P2-5 同日去重；被跳过者已写的状态保持不动，下次会议照常生效）");
                return;
            }

            state.CouncilTerm = ++_councilSeq;              // 召开序号：仅用于日志/界面显示，不参与任何判定
            state.RoundtableReason = reason;
            state.CouncilTermLabel = BuildTermLabel(reason);
            state.CouncilYear = CampaignTime.Now.GetYear;
            state.PlayerCouncilPending = false;
            state.CouncilDay = CurrentDay;      // 兜底会议与目标失效重开的共同计时起点

            // 战线偏好只在"为这条战线开的会"里有效，会后即弃：
            // 留着会让后续每一次会议都把矛头指向这条旧战线，哪怕它是为别的战争召开的。
            if (reason != RoundtableReason.WarOpened) state.PreferredTargetIds.Clear();

            // 第一步：收集数据
            // 第一步：收集数据
            RefreshNationalIndices(kingdom, state);

            // 决议由王国统治者决断：玩家是君主 → 弹 UI 由玩家决断；
            // 玩家是封臣 → 先由 AI 君主按统治家族提案裁定，再弹 UI 让玩家提案（只能提案、不能决定）；
            // 玩家不在该国 → 由 AI 君主静默裁定，玩家不干预。
            //
            // 第二步 + 第三步（生成草案、各家族表态、裁定最终决议，蓝图 §4.1）**下放到各分支内**，
            // 因为两条路径的裁定方式不同（无提案 vs 统治家族提案），放在这里统一算会重复裁定：
            // 原实现先按"无提案"算一遍并广播 RaiseResolutionPassed、写诊断行，
            // AI 分支随后按提案覆盖一遍——等于同一次会议裁定两次，且**广播出去的是被覆盖前的旧决议**，
            // 诊断行也显示错误结果（日志里常见「[圆桌会议] 决议 建设」紧跟「[提案] 决议 骚扰」）。
            bool isPlayerRuler = IsPlayerRuler(kingdom);
            // 提案资格收口（变更案 2026-09-20 §4.2）：改走单一入口 IsPlayerProposer。
            // 此处只要"封臣"那一支（君主分支下面单独处理），故与 !isPlayerRuler 相与。
            // 关态与旧写法逐字等价；开态多一条雇佣军排除。
            bool isPlayerVassal = !isPlayerRuler && IsPlayerProposer(kingdom);

            if (isPlayerRuler)
            {
                // 玩家是君主：先按无提案裁定一版，作为"玩家弃权/不提案时"的决议；
                // 玩家若在界面上提案，由 RoundtableUI.FinalizeResolution 覆盖它。
                state.CurrentResolution = DraftGenerator.GenerateResolution(kingdom, state);
                RoundtableEvents.RaiseResolutionPassed(kingdom, state.CurrentResolution);
                RoundtableDiagnostics.Log("[圆桌会议] " + BuildDiagnosticLine(kingdom, state));

                // 玩家是君主：弹出圆桌会议界面（事件卡片风格，蓝图 §4.1 第三步），由玩家提案/定决议。
                // showUi=false（读档后首帧自动重算）时不立刻弹窗，避免刚读档就被打断；
                // 而是挂起标记，等玩家回到大地图后由 ProcessPendingPlayerCouncil 补弹。
                ShowOrPendCouncil(kingdom, state, showUi);
            }
            else
            {
                // 其余王国（含玩家仅作封臣的王国，其统治者是 AI）：由王国领袖（统治家族）提出其"个人最优解"作为决议方向，
                // 决议静默生效并驱动 AI（蓝图 §4.1：贵族提案 → 议会裁定）。
                // 提案者的资格属于君主——领袖的意志主导圆桌会议走向，而非单纯影响力最大的家族。
                // 此前 AI 王国无提案者，通过分恒低于阈值而回退建设，导致 MOD 战略只影响玩家王国；
                // 现在由统治家族提案并以其影响力 rallied 支持度，进攻性决议得以落地。
                var proposer = kingdom.RulingClan
                    ?? (kingdom.Leader != null ? kingdom.Leader.Clan : null);
                var proposal = proposer != null
                    ? DraftGenerator.GetClanProposal(kingdom, proposer)
                    : MobilizationLevel.Build;

                state.CurrentResolution =
                    DraftGenerator.GenerateResolutionWithProposal(kingdom, state, proposer, proposal);
                RoundtableEvents.RaiseResolutionPassed(kingdom, state.CurrentResolution);
                RoundtableDiagnostics.Log("[圆桌会议] " + BuildDiagnosticLine(kingdom, state));

                if (proposer != null)
                {
                    // 提案是否被采纳为最终决议——收费与否就看它：
                    // 为被否决的提案扣费是"花了钱还没效果"（实测可见"提骚扰 → 决议建设"却照扣 30 影响力）。
                    bool adopted = state.CurrentResolution != null
                                   && state.CurrentResolution.Level == proposal;

                    // 变更案 §3：AI 提案同样要付出代价。此前只接了玩家侧，AI 分文未付——
                    // 于是"用钱替代影响力"这个财政出口对 AI 完全不生效，大国可以无限穷兵黩武。
                    // 两条前提：①提案被采纳；②读档首帧的静默补齐（Reload）只是重算、并非真的开会，不重复扣费。
                    // （建设/防御档代价本就为 0，走到这里自然不扣。）
                    if (adopted && reason != RoundtableReason.Reload)
                    {
                        ResolutionCost.CalculateAICost(state, proposer, proposal,
                            out int aiInfluence, out int aiGold);
                        ResolutionCost.ApplyCost(proposer, aiInfluence, aiGold);
                    }

                    RoundtableDiagnostics.Log(
                        $"[提案] {proposer.Name}（影响力 {proposer.Influence:F0}）提出「{DraftGenerator.NameOf(proposal)}」"
                        + (adopted ? "（已采纳）" : "（未获采纳，不收费）")
                        + $" → 决议 {DraftGenerator.Describe(state.CurrentResolution)}");
                }

                // 他国决议播报：去除学术化指数，改为直观的"这一仗打到什么程度 + 矛头指向"
                var fr = state.CurrentResolution;
                string strategyText;
                if (fr.Level >= MobilizationLevel.Harass && fr.TargetKingdom != null)
                {
                    strategyText = Localizer.Get("foreign_strategy_with_target",
                        DraftGenerator.NameOf(fr.Level), DraftGenerator.TargetKindOf(fr.Level),
                        fr.TargetKingdom.Name);
                    // **2026-09-30**：AI 也点名目标了（含多选）⇒ 留痕"点了哪几处"，便于验收
                    RoundtableDiagnostics.Log(
                        $"[AI目标] {kingdom.Name} {DraftGenerator.NameOf(fr.Level)}"
                        + $"｜目标国={fr.TargetKingdom?.Name?.ToString() ?? "-"}"
                        + "｜据点=" + ((fr.TargetSettlements != null && fr.TargetSettlements.Count > 0)
                            ? string.Join("、", fr.TargetSettlements.Select(s => s.Name?.ToString()))
                            : "（未点名，按类型自选）"));
                }
                else
                {
                    strategyText = Localizer.Get("foreign_strategy", DraftGenerator.NameOf(fr.Level));
                }
                // 他国决议播报改为「强提示」（toast，带君主头像，观感类似"关系提升"），
                // 而非左下角普通消息：圆桌会议是国之大政，值得玩家一眼看到。
                // notify=false（读档后首帧重算）时不播报：这一场的结果玩家此前已经看过一次了。
                if (notify)
                {
                    RoundtableDiagnostics.StrongNotify(
                        Localizer.Get("notify_foreign_council", kingdom.Name, state.CouncilTermLabel,
                            ReasonPhrase(reason, state), strategyText),
                        kingdom.Leader?.CharacterObject);
                }

                // 玩家是封臣：再弹 UI 让其提案（只能提案、不能决定，最终决定权在君主）。
                // showUi=false（读档后首帧重算）时同样挂起，回大地图后补弹。
                if (isPlayerVassal)
                    ShowOrPendCouncil(kingdom, state, showUi);
            }

            // 立族动议 · **AI 侧评审**（2026-09-21 · P3a · 《两级会议体系》§3.6 / 《立族稿》§4.10 D）：
            // **搭已有会议的顺风车**——放在这里（两个身份分支都走完之后）是因为：
            //   · 玩家是君主时，AI 家族的分家动议要产出并**留作待批**，玩家的御前会议随即能看到它
            //     （用户口径一"玩家是君主时能感知 AI 的想法"的验收点）；
            //   · 玩家不在该国 / 只是封臣时，同一份判据产出后由 AI 君主**自批**。
            // ⚠️ **红线 7「触发源唯一」**：立族**不新增开会理由**，故**只**在此处评估，
            //    绝不可挂到每日 tick 或任何独立触发器上。
            // ⚠️ `reason == Reload`（读档 / 开局首帧）只是重算、不是真开会，由方法内部跳过。
            try
            {
                ClanFoundationEngine.ProduceAiMotions(kingdom, reason == RoundtableReason.Reload);
            }
            catch (Exception ex)
            {
                // 立族评审绝不能拖垮会议本身——它只是"顺风车"，抛异常就当日无此议题
                RoundtableDiagnostics.LogError(
                    $"[立族·AI 提议] 评审异常（已忽略，不影响本次会议）：{ex.GetType().Name}: {ex.Message}");
            }

            // **决议落定（唯一入口）**（**P1-1 · 2026-10-01 交叉审核**）：
            // 计时起点 ＋ **战争目标入账** ＋ 议和封锁/动员代价留痕，全部收进 `CommitResolution`；
            // 玩家在界面上的定稿（`RoundtableUI.FinalizeResolution`）走**同一处**
            // —— 否则账本记的是"那份将被丢弃的 AI 预案"（详见该方法的 doc）。
            CommitResolution(kingdom, state, "会议裁定");


            // ⚠️ **动员代价留痕已随 P1-1 移入 `CommitResolution`**（原先此处另有一份，两份并存会重复刷日志）。
            }


        /// <summary>
        /// 召开原因的短句前缀，用于播报与日志——点明"这回是为何而开"。
        /// 战况驱动后，会议本身即是对局势的反应，不说清因由会让玩家摸不着头脑。
        /// </summary>
        public static string ReasonPhrase(RoundtableReason reason, KingdomState state)
        {
            switch (reason)
            {
                case RoundtableReason.WarOpened:
                    // 点名是跟谁打起来的：这一场会议正是为它而开
                    // 战线偏好存的是 StringId（P4：List<Kingdom> 缺容器定义会导致反序列化死循环）
                    var foe = DraftGenerator.FindKingdom(state.PreferredTargetIds.FirstOrDefault());
                    return foe != null
                        ? Localizer.Get("reason_war_opened_foe", foe.Name)
                        : Localizer.Get("reason_war_opened");

                case RoundtableReason.TargetLost:
                    // 上一场的目标已经议和，决议落空，重定方针
                    return Localizer.Get("reason_target_lost");

                case RoundtableReason.Peacetime:
                    return Localizer.Get("reason_peacetime");

                case RoundtableReason.GreatExpeditionExpired:
                    return Localizer.Get("reason_great_expedition_expired");

                case RoundtableReason.TargetExpired:
                    // **2026-09-28**：由"仅大远征"推广到各档 ⇒ 文案带上**档位名**（红线 4：说得清是哪一档到期）
                    return Localizer.Get("reason_policy_expired",
                        DraftGenerator.NameOf(state?.CurrentResolution?.Level ?? MobilizationLevel.Build));

                case RoundtableReason.ObjectiveReached:
                    // **2026-09-28 新增**：目标达成 ⇒ 停战复核（带上**对手国名**，红线 4）
                    return Localizer.Get("reason_objective_reached",
                        DraftGenerator.FindKingdom(state?.PendingPeaceEnemyId)?.Name?.ToString() ?? "");

                case RoundtableReason.Manual:
                    return Localizer.Get("reason_manual");

                default:
                    return "";
            }
        }

        /// <summary>
        /// 补弹被挂起的玩家圆桌会议。由 SubModule.OnApplicationTick 每帧调用（不受游戏暂停影响）。
        ///
        /// 起因：读档后首帧为避免打断玩家而静默重算，但若重算即视为"这场已经开完"，
        /// 玩家本该看到的圆桌会议界面就再也不会弹出——只要读过一次档，它就永久消失。
        /// 因此静默重算只做数据，界面挂起到玩家回到大地图后再补上。
        /// </summary>
        public static void ProcessPendingPlayerCouncil()
        {
            // 本方法每帧都被调用（含主菜单），此时 Campaign 尚未就绪，
            // 访问 Clan/Hero 等静态集合可能抛异常；一律吞掉，绝不影响游戏。
            try
            {
                if (Campaign.Current == null) return;

                var kingdom = Clan.PlayerClan?.Kingdom;
                if (kingdom == null) return;

                var state = GetState(kingdom);
                if (state == null || !state.PlayerCouncilPending) return;

                // 决议为空说明重算没产生结果，没有可弹的内容，直接丢弃挂起
                if (state.CurrentResolution == null)
                {
                    state.PlayerCouncilPending = false;
                    return;
                }

                if (!IsSafeToShowCouncil()) return;

                state.PlayerCouncilPending = false;
                _playerCouncilShownKey = CouncilKey(state);
                RoundtableDiagnostics.LogError(
                    $"[补弹圆桌会议] {kingdom.Name} {state.CouncilTermLabel}（{ReasonPhrase(state.RoundtableReason, state)}读档后补开）");
                UiPort.ShowCouncil(kingdom, state);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[补弹圆桌会议] 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>御前会议（玩家主动召集）的待处理请求：在 OnApplicationTick 中落地，避开对话与问询同帧冲突。</summary>
        private static Kingdom _pendingManualCouncil = null;

        /// <summary>
        /// 玩家通过对话主动召集御前会议：仅登记意图，实际开会延后到下一帧（对话已结束时）执行，
        /// 否则问询会被紧接着的对话关闭动作一并吞掉。
        /// </summary>
        public static void RequestManualCouncil(Kingdom kingdom)
        {
            if (kingdom == null) return;
            _pendingManualCouncil = kingdom;
        }

        /// <summary>
        /// 每帧由 SubModule 调用：落地待处理的御前会议请求。
        ///
        /// 2026-09-10 改：不再直接开圆桌会议，而是**先出示议事单**（<see cref="PrivyCouncilUI"/>）。
        /// 御前会议是玩家过问国是的统一入口，MOD 能影响的事项都该在这里可议；
        /// 至于本次议哪一件事，由玩家在议事单上挑——而不是在对话菜单里用不同对话项区分。
        /// </summary>
        public static void ProcessPendingManualCouncil()
        {
            var kingdom = _pendingManualCouncil;
            if (kingdom == null) return;
            _pendingManualCouncil = null;
            try
            {
                // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8 第 2 处）：改走单一判据——
                //    开态下雇佣军**开不了御前会议**。关态该判据与旧写法逐字等价 ⇒ 关态行为一行不变。
                if (IsPlayerProposer(kingdom))
                    UiPort.RequestPrivyAgenda(kingdom);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[御前会议] 召集异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 弹圆桌会议界面，或把界面挂起到"玩家回到大地图"之后再弹。
        ///
        /// 挂起条件限定为「本次游戏进程内这一场会议还没给玩家看过」（以召开天数+原因+目标为标识）：
        /// 该去重标记不持久化，读档后无从判断玩家此前是否看过，若无条件挂起，
        /// 玩家反复读档就会被反复弹窗；而旧实现又走向另一个极端——
        /// 静默重算直接当作已经开完，读一次档就把这场圆桌会议永久吞掉。
        /// 去重后两者兼顾：同一场会议一定会给玩家看到一次，且只此一次。
        /// </summary>
        private static void ShowOrPendCouncil(Kingdom kingdom, KingdomState state, bool showUi)
        {
            // showUi 为 true 也未必能当场弹：战况驱动的会议可能正撞上玩家在战斗、围城或身处场景中，
            // 此时弹出的问询会被随后的界面切换吞掉。故统一先判是否安全，不安全则挂起，回大地图再补上。
            if (showUi && IsSafeToShowCouncil())
            {
                UiPort.ShowCouncil(kingdom, state);
                _playerCouncilShownKey = CouncilKey(state);
                return;
            }

            if (_playerCouncilShownKey != CouncilKey(state))
                state.PlayerCouncilPending = true;
        }

        /// <summary>
        /// 是否适合弹出圆桌会议界面：必须已进战役且正处于大地图。
        /// 场景/战斗/菜单中弹出的问询会被后续界面切换吞掉，宁可再多等一帧。
        /// </summary>
        private static bool IsSafeToShowCouncil()
        {
            try
            {
                if (Campaign.Current == null) return false;
                if (Game.Current?.GameStateManager?.ActiveState == null) return false;
                return Game.Current.GameStateManager.ActiveState is MapState;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>把三角指数、全部子项与最终决议拼成一行，便于在日志里核对数值是否合理。</summary>
        public static string BuildDiagnosticLine(Kingdom kingdom, KingdomState state)
        {
            // 带上届次与召开原因：战况驱动后会议不再按会期排队，
            // 日志里不写清"第几届、为何而开"就无法区分同一天的数场会议
            return $"{kingdom.Name} | {state.CouncilYear}年 第{state.CouncilTerm}届 {state.CouncilTermLabel}"
                 + $" | 本我 {state.IdIndex:F1} 自我 {state.EgoIndex:F1} 超我 {state.SuperEgoIndex:F1}"
                 + $" | 家族 {kingdom.Clans.Count} 领地 {kingdom.Fiefs.Count} 敌国 {CountEnemyKingdoms(kingdom)}"
                 + $" | 经济 {CalculateEconomicMassScore(kingdom):F1} 治安 {CalculateSecurityScore(kingdom):F1}"
                 + $" 忠诚 {CalculateLoyaltyScore(kingdom):F1} 文化 {CalculateCultureUnityScore(kingdom):F1}"
                 + $" 治理 {CalculateGovernanceScore(kingdom):F1}"
                 // 国民度四项 + 国家精神：此前完全不可见，无法判断"决议代价为何变贵 / 精神是否低落"，
                 // 而它们正是三角指数的侵蚀来源与「逆势提案代价」的放大依据，必须能观察。
                 + $" | 精神 {state.NationalSpirit:F0} 疲劳 {state.WarFatigue:F0}"
                 + $" 敌意 {state.DiplomaticEnmity:F0} 透支 {state.FiscalOverdraft:F0}"
                 + $" 厌战 {state.PublicWeariness:F0}"
                 // 政体（2026-09-11）：诊断行必须能看出"这次会议是按什么制度开的"——
                 // 提案者权重、通过阈值、代价乘子全都随它变，不给出来就无法解释裁定结果。
                 + $" | 政体 {GetGovernment(kingdom).Name}"
                 // 大远征门槛（2026-09-24 独立化）：决策链上最关键的一道闸，日志里必须能一眼看出
                 // "这次为什么没上大远征"——否则"被门槛拒了"与"AI 自己没选"在事后无法区分。
                 + $" | 大远征 {GreatExpeditionGate.Describe(kingdom, state)}"
                 + $" | 决议 {DraftGenerator.Describe(state.CurrentResolution)}";
        }



        private static float Clamp0To1(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp0To100(float v) => v < 0f ? 0f : (v > 100f ? 100f : v);
    }
}
