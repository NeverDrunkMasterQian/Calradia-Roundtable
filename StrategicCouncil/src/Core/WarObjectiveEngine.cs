using System;
using System.Collections.Generic;
using System.Globalization;                             // InvariantCulture：存入存档的数值不得本地化
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;            // MakePeaceAction（引用原版停战裁定）
using TaleWorlds.CampaignSystem.MapEvents;          // MapEvent（掠夺记账）
using TaleWorlds.CampaignSystem.Settlements;        // Settlement / Village
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **战争目标：达成检测 ＋ 停战复核会议**（**2026-09-28** · 用户口径）。
    ///
    /// 用户原话：「每个决策的类型也不一样，所以**不能单纯看时间**……其他挡位都有明确的目标，
    /// **远征＝达成了既定目标（打下了预定的目标城市），触发一次停战**；这个停战要**先开御前会议讨论要不要停战**，
    /// 再看**会议结果决定要不要引用原版停战裁定**，其他两个也同理」；补充口径：
    /// 「① **全部搞定**才算既定任务完成；② 目标**保留到停战**才一次性清空；③ **骚扰＝预定村镇全被掠夺**；
    /// ④ **不要兜底时限**（时间长了有原版休战兜底，再不行开御前会议改目标）」。
    ///
    /// 分工（单一数据源）：
    ///   · **账本**（哪些目标是"既定的"）＝ `Models.WarObjective` ＋ `RoundtableEngine.MergeWarObjective`
    ///     （只在**每次开会**时并入、**只增不改**），与本类**判"搞定"**互不越界；
    ///   · **本类**只做两件事：**判达成**（`IsObjectiveReached`）与**收口停战**（`TickPeaceQuestions` / `DecidePeace`）；
    ///   · **界面**（问玩家"要不要停战"）在 `RoundtableUI`——本类**不引用任何 UI 类型**（守住 `IUiPort` 那层分工）。
    ///
    /// ⚠️ **大远征不在本类范围**：它打的是"国家"、没有可判定的据点目标，且**不能议和**——
    ///    故它的出口仍是**时间上限 252 天**（见 `RoundtableEngine.ResolutionTermDays`）。
    /// </summary>
    public static class WarObjectiveEngine
    {
        // ══════════════════════════════════════════════════════════════════
        //  一、掠夺记账（骚扰档的达成依据）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **掠夺记账挂点**（订阅 `CampaignEvents.MapEventEnded`，与 `WarMeritTracker.OnMapEventEnded` 同处登记）。
        ///
        /// 为什么必须挂事件而不是"每日查村镇状态"：原版**村镇不可占领**（只能掠夺），
        /// 而"被掠夺"是**状态**（`Village.VillageStates.Looted`）——它会随时间恢复 ⇒
        /// **每日轮询会漏记**（打完当天没轮到查、或恢复后查不出来都会漏）⇒ 必须**在事件里记一次就永久留在账本**。
        /// </summary>
        public static void OnMapEventEnded(MapEvent mapEvent)
        {
            try
            {
                if (mapEvent == null || !mapEvent.IsRaid) return;                  // 只管掠夺事件

                var village = mapEvent.MapEventSettlement;                          // 掠夺战的据点
                if (village == null || !village.IsVillage || village.Village == null) return;

                // 只有**真掠夺成功**才记（被守军打退的掠夺不该算"搞定了"）
                // ⚠️ `VillageState` 在 **`Settlement.Village` 组件**上，不在 `Settlement` 自身（编译期实证 CS1061）。
                if (village.Village.VillageState != Village.VillageStates.Looted) return;

                if (!(mapEvent.AttackerSide?.LeaderParty?.MapFaction is Kingdom raider)) return;   // 谁掠的
                if (!(village.MapFaction is Kingdom enemy)) return;                 // 这村子属于哪一国

                var state = RoundtableEngine.GetState(raider);
                var obj = RoundtableEngine.GetWarObjective(state, enemy);
                if (obj == null) return;                                            // 该国没对这家立过目标 ⇒ 不记
                if (obj.TargetSettlementIds == null || !obj.TargetSettlementIds.Contains(village.StringId)) return;

                obj.RaidedSettlementIds ??= new List<string>();
                if (obj.RaidedSettlementIds.Contains(village.StringId)) return;      // 幂等

                obj.RaidedSettlementIds.Add(village.StringId);
                RoundtableDiagnostics.LogError(
                    $"[战争目标] {raider.Name} 掠夺「{village.Name}」⇒ 记入对 {enemy.Name} 的目标账本"
                    + $"（已掠夺 {obj.RaidedSettlementIds.Count}/{obj.TargetSettlementIds.Count}）"
                    + "｜口径：村镇原版不可占领，骚扰档的\"搞定\"＝**预定村镇全被掠夺**");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[战争目标] 掠夺记账异常（已吞，不影响战斗）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  一·B、「据点易主」当刻判达成（**2026-09-30** · 变更案《停战复核参与感》A 条）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **据点易主挂点**（订阅 `CampaignEvents.OnSettlementOwnerChangedEvent`，与掠夺记账同处登记）。
        ///
        /// 为什么要它：达成判定原先只在**每日收口**跑，而"原版停战"随时可能抢先落地
        /// ——2026-09-30 实测：第 26317 天取最后一座目标城的**同一秒**「战事结束」，
        /// 账本先被 `PruneWarObjectives` 清掉 ⇒ 那届「停战复核」**从未开会**。
        /// 挂上易主事件后，**取城当刻**就判一次达成 ⇒ 把窗口从"次日"缩到"当刻"。
        ///
        /// ⚠️ 判据**不复制**：条件与结论全部由 `IsObjectiveReached` ＋ `TryRaisePeaceQuestion` 给出
        ///    （红线 3 单一数据源）——本方法只决定"**在什么时机**调它"。
        /// ⚠️ 事件在易主动作内触发，**任何异常都必须吞掉**（不得影响攻城结算、分封与读档）。
        /// ⚠️ 易主事件也包含"同一王国境内换主"（分封/赠送）⇒ 判据天然为假（`MapFaction` 未变），不误触发。
        /// </summary>
        public static void OnSettlementOwnerChanged(
            Settlement settlement, bool openToClaim,
            Hero newOwner, Hero oldOwner, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            try
            {
                if (settlement?.StringId == null) return;

                // **P1-4（2026-10-01 交叉审核）**：据点易主 ⇒ 敌国聚落缓存立即失效
                //（否则"伏击/烧村"会照着**过期名单**行动，甚至落到我们自己的城上）。
                StateManager.InvalidateEnemySettlementCache();

                foreach (var kingdom in Kingdom.All)
                {
                    if (kingdom == null) continue;

                    var state = RoundtableEngine.GetState(kingdom);
                    if (state?.WarObjectives == null || state.WarObjectives.Count == 0) continue;

                    // 只对"账本里点过该据点名"的王国动作（其余王国与本次易主无关）
                    bool touched = false;
                    foreach (var obj in state.WarObjectives)
                    {
                        if (obj?.TargetSettlementIds != null
                            && obj.TargetSettlementIds.Contains(settlement.StringId))
                        {
                            touched = true;
                            break;
                        }
                    }
                    if (!touched) continue;

                    TryRaisePeaceQuestion(kingdom, state, "据点易主");
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[战争目标] 据点易主判达成异常（已吞，不影响游戏）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  四、玩家参与（封臣游说）（**2026-09-30** · 变更案 C 条）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>玩家（封臣）在停战复核上的**表态窗口**：举手后给足这么多天，过后才交君主票决。</summary>
        public const int PeaceLobbyDays = 2;

        /// <summary>游说票的权重倍数（相对同影响力的"立场票"）——**主动表态比默认立场更重**。</summary>
        public const float PeaceLobbyWeight = 2.0f;

        /// <summary>游说表态字面量（**单一数据源**：界面与计票共用，不做显示文本比对）。</summary>
        public const string LobbyPeace = "peace";
        public const string LobbyWar = "war";
        /// <summary>已问过但玩家不表态（**只记一次，避免反复弹**）。</summary>
        public const string LobbyNone = "none";

        /// <summary>
        /// 玩家是否"**有资格在这届停战复核上表态**"：本国有提案权的**封臣**（雇佣军排除）且**非君主**。
        /// 君主那一支由界面**直接定夺**（不走游说，见 `RoundtableUI`）。
        /// </summary>
        public static bool IsPlayerLobbyCourt(Kingdom kingdom)
            => kingdom != null
               && !IsPlayerRulerOf(kingdom)
               && Clan.PlayerClan?.Kingdom == kingdom
               && RoundtableEngine.IsPlayerProposer(kingdom);

        /// <summary>举手后是否仍在**玩家表态窗口**内（窗口内不交 AI 票决）。</summary>
        private static bool IsLobbyWindowOpen(Kingdom kingdom, KingdomState state)
        {
            if (!IsPlayerLobbyCourt(kingdom)) return false;
            return RoundtableEngine.CurrentDay - state.PendingPeaceDay < PeaceLobbyDays;
        }

        /// <summary>
        /// 记下玩家（封臣）的游说表态（由界面在会议开场问一次后调用）。
        /// ⚠️ 只影响 `ResolvePeaceByAI` 的计票权重，**不构成决议**（红线 8：只加权、不代行）。
        /// </summary>
        public static void RecordPlayerPeaceLobby(Kingdom kingdom, KingdomState state, string lobby)
        {
            if (state == null) return;
            state.PlayerPeaceLobby = lobby;
            RoundtableDiagnostics.LogError(
                $"[停战复核] 玩家（{Clan.PlayerClan?.Name?.ToString() ?? "?"}）对本届复核表态："
                + $"**{(lobby == LobbyPeace ? "主和（游说停战）"
                     : lobby == LobbyWar ? "主战（游说继续／扩大）" : "不表态")}**"
                + $"｜权重＝家族影响力 ×{PeaceLobbyWeight:F1}｜决议权仍在君主"
                + $"（{kingdom?.Name?.ToString() ?? "?"}）");
        }

        // ══════════════════════════════════════════════════════════════════
        //  二、达成检测（"全部搞定"才算）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **既定目标是否"全部搞定"**（用户口径 ①：**全部**搞定才算完成）。
        ///   · 城镇 / 城堡 ⇒ 归属已变成**我国**（`MapFaction == kingdom`）；
        ///   · 村镇 ⇒ 已在账本 `RaidedSettlementIds` 里（被我国掠夺过）；
        ///   · 据点已经不存在（原版把它抹了）⇒ **不计障碍**（否则永远达不成）。
        /// ⚠️ 目标为空 ⇒ 返回 false（**AI 自裁的决议不点名据点**，本机制对它们不适用）。
        /// </summary>
        public static bool IsObjectiveReached(Kingdom kingdom, WarObjective obj)
        {
            if (kingdom == null || obj?.TargetSettlementIds == null || obj.TargetSettlementIds.Count == 0)
                return false;

            foreach (var id in obj.TargetSettlementIds)
            {
                var s = Settlement.All.FirstOrDefault(x => x?.StringId == id);
                if (s == null) continue;                                  // 据点没了 ⇒ 不计障碍

                if (s.IsTown || s.IsCastle)
                {
                    if (s.MapFaction != kingdom) return false;            // 还没拿下
                }
                else if (s.IsVillage)
                {
                    if (obj.RaidedSettlementIds == null || !obj.RaidedSettlementIds.Contains(id))
                        return false;                                     // 还没被掠夺
                }
            }
            return true;
        }

        // ══════════════════════════════════════════════════════════════════
        //  三、停战复核：举手 ⇒ 开会 ⇒ 表决
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **每日收口**（由 `RoundtableBehavior.OnDailyTick` 逐国调用）：
        ///   ① 已有待表决的停战问题 ⇒ **AI 王国**当场按票决收口（**玩家君主**那一支留给界面，见 `RoundtableUI`）；
        ///   ② 否则找"已全部搞定"的目标 ⇒ 开会（`RoundtableReason.ObjectiveReached`，会期名「停战复核」）。
        ///
        /// ⚠️ **不设兜底时限**（用户口径 ④）：目标达不成就一直保留——时间长了有原版休战兜底，
        ///    玩家也可以主动开御前会议改目标。故本方法**永不**因为"等太久"而动作。
        /// ⚠️ **否决过就不再天天问**：`PeaceDeclinedDay` 之后**只有目标被更新**（`LastMergedDay` 更晚）才再问一次。
        /// </summary>
        public static void TickPeaceQuestions(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.WarObjectives == null || state.WarObjectives.Count == 0) return;

            // ① 已有待表决 ⇒ 走**统一收口**（`TryResolvePeaceQuestion`；本处只是每日**兜底**——
            //    界面在玩家表态后会**当刻**调同一方法，故"战占多"不必等窗口、和占多当刻交君主）
            if (!string.IsNullOrEmpty(state.PendingPeaceEnemyId))
            {
                TryResolvePeaceQuestion(kingdom, state, out _);
                return;
            }

            // ② 举手：找已全部搞定的目标（**每日兜底**；"据点易主"另有**当刻**入口 `OnSettlementOwnerChanged`）
            TryRaisePeaceQuestion(kingdom, state, "每日收口");
        }

        /// <summary>
        /// **举手开会**：账本里若有某敌国目标"**全部搞定**"（且仍在交战、且没被否决过），
        /// 就立 `PendingPeaceEnemyId` 并召开「停战复核」（`RoundtableReason.ObjectiveReached`）。
        ///
        /// **两处触发源共用本实现**（红线 3 单一数据源）：
        ///   · 每日收口（`TickPeaceQuestions`）——兜底；
        ///   · **据点易主当刻**（`OnSettlementOwnerChanged`）——抢在原版停战之前（**2026-09-30 新增**）。
        ///
        /// 返回"本次是否举了手"（调用处据此留痕）。
        /// </summary>
        public static bool TryRaisePeaceQuestion(Kingdom kingdom, KingdomState state, string source)
        {
            if (kingdom == null || state?.WarObjectives == null || state.WarObjectives.Count == 0) return false;
            if (!string.IsNullOrEmpty(state.PendingPeaceEnemyId)) return false;   // 已有待表决 ⇒ 不重复举手

            foreach (var obj in state.WarObjectives.ToList())
            {
                if (obj == null) continue;

                var enemy = DraftGenerator.FindKingdom(obj.EnemyKingdomId);
                if (enemy == null || !kingdom.IsAtWarWith(enemy)) continue;    // 停战/国亡 ⇒ 交给 Prune

                // 否决过且目标没更新 ⇒ 不再重复问（把选择权留给玩家主动开御前会议）
                if (state.PeaceDeclinedDay > 0 && obj.LastMergedDay <= state.PeaceDeclinedDay) continue;

                if (!IsObjectiveReached(kingdom, obj)) continue;

                state.PendingPeaceEnemyId = enemy.StringId;
                state.PendingPeaceDay = RoundtableEngine.CurrentDay;   // 表态窗口计时起点（**2026-09-30**）
                state.PlayerPeaceLobby = null;                         // 新一届复核 ⇒ 游说重新表态
                RoundtableDiagnostics.LogError(
                    $"[战争目标] {kingdom.Name} 对 {enemy.Name} 的既定目标**全部搞定**"
                    + $"（{obj.TargetSettlementIds.Count} 个：城/堡已归我国、村镇已被掠夺）"
                    + "⇒ 召开**停战复核**会议——**要不要停战由会议定夺**（不是自动停战）"
                    + $"｜触发源={source}");
                RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.ObjectiveReached, true, true);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 该王国是否由**玩家**当家（决定"要不要停战"由界面问、还是 AI 票决）。
        ///
        /// ⚠️ **2026-10-06 字段闭合批（批 1b）· 判据收口**：本方法原有一份**自己的实现**
        /// （`PlayerClan.Kingdom == kingdom &amp;&amp; PlayerClan == RulingClan`），而 `RoundtableEngine.IsPlayerRuler`
        /// （`RulingClan == PlayerClan || Leader == MainHero`）是**同一语义的第二套实现** —— 在
        /// "**玩家本人就是王国领袖（`Leader == MainHero`）而统治家族另有其人**"的过渡态上，两者会给出**相反答案**
        /// （这份说"不是"，那份说"是"）⇒ 正是本次重构要清掉的"同名两义"。
        /// 现**统一委派**给更完整的那一份（两个条件都覆盖）；本名保留为**兼容别名**
        /// （历史调用点：本类 ×4、`UI/RoundtableUI` ×1），新代码请直接用 `RoundtableEngine.IsPlayerRuler`。
        /// </summary>
        public static bool IsPlayerRulerOf(Kingdom kingdom) => RoundtableEngine.IsPlayerRuler(kingdom);

        /// <summary>
        /// **"会议结果"**（AI 王国）：按**派系立场**票决 —— **主战派**（军事轴 +1）按**影响力加权** vs 其余。
        /// 平票或不明确 ⇒ **倾向停战**（目标已达成 ⇒ 见好就收，与"功绩/守成"的主流立场一致）。
        /// （玩家君主那一支**不走这里** —— 由界面直接问玩家，见 `RoundtableUI`。）
        /// </summary>
        // ══════════════════════════════════════════════════════════════════
        //  三·B、收口：计票 → 分流（战占多／和占多交君主）（**2026-09-30 第二轮**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>停战复核的收口结果（供界面决定"散会"还是"照常议事"）。</summary>
        public enum PeaceVerdict
        {
            /// <summary>还没到能裁的时候（没人有权表态／等玩家君主的界面）。</summary>
            Waiting,
            /// <summary>战占多（或君主否决众议）⇒ 维持现方针，**照常议事**。</summary>
            KeepFighting,
            /// <summary>和占多、且玩家是君主 ⇒ 留待问询屏定夺。</summary>
            AwaitRuler,
            /// <summary>和占多、AI 君主采纳 ⇒ **已停战**（仗停了，这届会议无须再开）。</summary>
            PeaceMade,
        }

        /// <summary>**否决众议的影响力代价**：占"主和派总影响力"的比例（再乘政体乘子 `PeaceVetoCostScale`）。</summary>
        public const float PeaceVetoInfluenceRatio = 0.25f;

        /// <summary>**否决众议的离心代价**：每位主和派家族的不忠增量（再乘政体乘子 `PeaceVetoDisloyaltyScale`）。</summary>
        public const float PeaceVetoDisloyaltyBase = 1.5f;

        /// <summary>君主"**压得住**"的门槛：君主家族影响力 ≥ 主和派总量 × 本值，才敢否决众议。</summary>
        public const float PeaceVetoInfluenceRatioThreshold = 1.5f;

        /// <summary>
        /// **停战复核的收口**（**2026-09-30 第二轮** · 用户裁决口径：
        /// 「计票出战/和结果；**和占多 ⇒ 君主下决定要不要和**；**战占多 ⇒ 正常进御前会议**」）：
        ///
        /// ① **先计票**（`TallyPeaceVote`：**非君主家族**的派系立场票 ＋ 玩家（封臣）游说票）；
        /// ② **战占多** ⇒ **不惊动君主**：维持现方针（记 `PeaceDeclinedDay`）＋ 播报，**不等表态窗口**；
        /// ③ **和占多** ⇒ **交君主**：玩家君主 ⇒ 留待界面问（`AwaitRuler`）；
        ///    AI 君主 ⇒ 由它裁定（**可否决众议**，且须付**按政体决定**的代价）。
        ///
        /// **两处共用**（红线 3）：界面在玩家表态后**当刻**调它；每日 tick 作**兜底**调它。
        /// </summary>
        /// <returns>是否**已消费**这个待议问题（false ＝ 还在等：无人有权表态／等玩家君主界面）。</returns>
        public static bool TryResolvePeaceQuestion(Kingdom kingdom, KingdomState state, out PeaceVerdict verdict)
        {
            verdict = PeaceVerdict.Waiting;
            if (kingdom == null || state == null || string.IsNullOrEmpty(state.PendingPeaceEnemyId)) return false;

            var enemy = DraftGenerator.FindKingdom(state.PendingPeaceEnemyId);
            if (enemy == null || !kingdom.IsAtWarWith(enemy))
            {
                state.PendingPeaceEnemyId = null;      // 已停战 / 国已亡 ⇒ 问题作废（账本由 Prune 清）
                state.PlayerPeaceLobby = null;
                return false;
            }

            // 玩家是君主 ⇒ 交界面（**众议只作参考**，见 `RoundtableUI` 的问询屏）
            if (IsPlayerRulerOf(kingdom)) { verdict = PeaceVerdict.AwaitRuler; return false; }

            // 玩家是封臣且仍在表态窗口内 ⇒ 等他（界面会在其表态后**当刻**回调本方法）
            if (IsLobbyWindowOpen(kingdom, state)) return false;

            TallyPeaceVote(kingdom, state, out float proWar, out float proPeace, out var peaceClans);

            // ② 战占多 ⇒ 维持现方针（**不惊动君主**、不等窗口）
            if (proWar > proPeace)
            {
                RoundtableDiagnostics.LogError(
                    $"[停战复核] {kingdom.Name} 众议**主战占多**（主战 {proWar:F0} vs 停和 {proPeace:F0}）"
                    + "⇒ **不交君主**：维持现方针、既定目标保留");
                if (Clan.PlayerClan?.Kingdom == kingdom)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_war_majority",
                        proWar.ToString("F0", CultureInfo.InvariantCulture),
                        proPeace.ToString("F0", CultureInfo.InvariantCulture)));
                // 玩家若**游说主和**而众议主战 ⇒ 单独告知"你的游说未被采纳"（否则玩家以为表态没生效）
                if (Clan.PlayerClan?.Kingdom == kingdom && state.PlayerPeaceLobby == LobbyPeace)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_lobby_peace_lost", enemy.Name));
                DecidePeace(kingdom, state, false, vetoedMajority: false);
                verdict = PeaceVerdict.KeepFighting;
                return true;
            }

            // ③ 和占多 ⇒ 交君主（AI 可按政体代价否决众议；玩家君主另走界面）
            bool made = ResolveRulerVerdictOnPeaceMajority(kingdom, state, enemy, proWar, proPeace, peaceClans);
            verdict = made ? PeaceVerdict.PeaceMade : PeaceVerdict.KeepFighting;
            return true;
        }

        /// <summary>
        /// **计票**（**只算不改**：不写状态、不播报，故界面可反复调用）：
        ///   · **非君主家族**：按其派系立场（`StanceMil &gt; 0` ⇒ 主战）**按影响力加权**；
        ///   · **玩家（封臣）游说票**：权重 ＝ 家族影响力 × `PeaceLobbyWeight`（其家族票**不再**按立场重复计）；
        ///   · **君主不投票** —— 他的权在"**认可 / 否决众议**"（见 `ResolveRulerVerdictOnPeaceMajority`）。
        /// ⚠️ **平票**由调用方按"**倾向停战**"处理（`proWar &gt; proPeace` 才判主战占多）。
        /// </summary>
        public static void TallyPeaceVote(Kingdom kingdom, KingdomState state,
            out float proWar, out float proPeace, out List<Clan> peaceClans)
        {
            proWar = 0f; proPeace = 0f;
            peaceClans = new List<Clan>();
            if (kingdom == null) return;

            var playerClan = Clan.PlayerClan;
            string lobby = state?.PlayerPeaceLobby;                 // "peace" / "war" / "none" / 空
            bool lobbyCounts = IsPlayerLobbyCourt(kingdom) && (lobby == LobbyPeace || lobby == LobbyWar);
            // **P2-1（2026-10-01 交叉审核）**：玩家**已表态"不参与"**（`none`）时，其家族票**也不计**。
            // 原先只在 `peace/war` 时 `continue`，`none` 时照旧**按派系立场计票** —— 与下方那条
            // "其家族票亦不计入立场票"的日志**相反**（日志与实现二选一；按报告建议**改实现**：
            // 既然问了玩家而他选择弃权，就不该再用默认立场替他投票，否则"不表态"实际仍投了一票）。
            bool playerAbstained = IsPlayerLobbyCourt(kingdom) && lobby == LobbyNone;

            foreach (var c in kingdom.Clans)
            {
                if (c?.Leader == null || c == kingdom.RulingClan) continue;   // **君主不投票**
                if (c == playerClan && (lobbyCounts || playerAbstained)) continue; // 玩家家族：走游说票 / 弃权则不计
                float w = Math.Max(1f, c.Influence);
                var f = RoundtableEngine.FactionOf(state, c);
                if (f != null && f.StanceMil > 0) proWar += w;
                else { proPeace += w; peaceClans.Add(c); }
            }

            if (lobbyCounts)
            {
                float pinf = Math.Max(1f, playerClan?.Influence ?? 1f);
                float lw = pinf * PeaceLobbyWeight;
                if (lobby == LobbyPeace) { proPeace += lw; if (playerClan != null) peaceClans.Add(playerClan); }
                else proWar += lw;
                RoundtableDiagnostics.LogError(
                    $"[停战复核] {kingdom.Name} 计票：玩家（{playerClan?.Name?.ToString() ?? "?"}）"
                    + $"游说**{(lobby == LobbyPeace ? "主和" : "主战")}**，权重 {lw:F0}"
                    + $"（影响力 {pinf:F0} ×{PeaceLobbyWeight:F1}）");
            }
            else if (IsPlayerLobbyCourt(kingdom) && lobby == LobbyNone)
            {
                RoundtableDiagnostics.LogError(
                    $"[停战复核] {kingdom.Name} 计票：玩家已表示**不表态** ⇒ 不计游说票"
                    + "（其家族票亦不计入立场票，避免\"弃权也算票\"的口径漂移）");
            }
        }

        /// <summary>
        /// **和占多 ⇒ 交君主**：AI 君主按"自己的立场 ＋ 影响力底气"决定**采纳**还是**否决**众议。
        ///
        /// **采纳**（默认）⇒ 引用原版停战裁定（＝既有行为）。
        /// **否决**（须**同时**满足）⇒ ① 君主本人／其派系**主战**（`StanceMil &gt; 0`；无派系 ⇒ 视为不主战）；
        ///                          ② 君主家族影响力 ≥ 主和派总量 × `PeaceVetoInfluenceRatioThreshold`。
        /// **否决代价**（**按政体决定** · 用户口径）：影响力 ＋ 主和派离心（见 `ApplyPeaceVetoCost`）。
        /// </summary>
        private static bool ResolveRulerVerdictOnPeaceMajority(Kingdom kingdom, KingdomState state, Kingdom enemy,
            float proWar, float proPeace, List<Clan> peaceClans)
        {
            var ruler = kingdom.RulingClan;
            // **P1-9（2026-10-01 交叉审核）**：门槛判定改由 `CanVetoPeaceMajority` **单一实现**给出
            // —— 玩家界面与 AI 共用同一处，否则"同一动作两套准入"（AI 有门槛、玩家只能先付代价试错）。
            bool canVeto = CanVetoPeaceMajority(kingdom, state, out string vetoWhy);

            if (!canVeto)
            {
                RoundtableDiagnostics.LogError(
                    $"[停战复核] {kingdom.Name} 众议**主和占多**（主战 {proWar:F0} vs 停和 {proPeace:F0}）"
                    + $"⇒ 君主采纳众议（否决门槛未达：{vetoWhy}）⇒ 引用原版停战裁定");
                // 游说未被采纳 ⇒ 单独播报（否则玩家以为表态没生效）
                if (Clan.PlayerClan?.Kingdom == kingdom && !string.IsNullOrEmpty(state.PlayerPeaceLobby)
                    && state.PlayerPeaceLobby == LobbyWar)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_lobby_war_lost", enemy.Name));
                DecidePeace(kingdom, state, true, vetoedMajority: false);
                return true;
            }

            var gov = RoundtableEngine.GetGovernment(kingdom);
            ApplyPeaceVetoCost(kingdom, state, ruler, peaceClans,
                proPeace * PeaceVetoInfluenceRatio * gov.PeaceVetoCostScale,
                PeaceVetoDisloyaltyBase * gov.PeaceVetoDisloyaltyScale,
                proWar, proPeace);
            DecidePeace(kingdom, state, false, vetoedMajority: true);
            return false;
        }

        /// <summary>
        /// **否决众议的代价**（**按政体决定** · 用户口径）：
        ///   ① **影响力**：君主家族 −（主和派总量 × `PeaceVetoInfluenceRatio` × 政体 `PeaceVetoCostScale`）；
        ///   ② **离心（不忠）**：每位主和派家族 +（`PeaceVetoDisloyaltyBase` × 政体 `PeaceVetoDisloyaltyScale`）。
        /// ⚠️ 两笔都**自带 try/catch 自兜**：代价没落成，也绝不能影响"继续作战"这个决议本身落地。
        /// </summary>
        private static void ApplyPeaceVetoCost(Kingdom kingdom, KingdomState state, Clan ruler,
            List<Clan> peaceClans, float infCost, float disloyalty, float proWar, float proPeace)
        {
            var gov = RoundtableEngine.GetGovernment(kingdom);

            if (ruler != null && infCost > 0f)
            {
                try
                {
                    ChangeClanInfluenceAction.Apply(ruler, -Math.Min(infCost, Math.Max(0f, ruler.Influence)));
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[停战复核] 否决众议的影响力代价未落（已吞）：{ex.GetType().Name}: {ex.Message}");
                }
            }

            int count = 0;
            foreach (var c in peaceClans ?? new List<Clan>())
            {
                if (c?.Leader == null || c == ruler) continue;
                try
                {
                    StateManager.AddDisloyalty(state, c.StringId, disloyalty, "peace_reason_vetoed_majority",
                        ViolationEntry.Text(proWar.ToString("F0", CultureInfo.InvariantCulture)),
                        ViolationEntry.Text(proPeace.ToString("F0", CultureInfo.InvariantCulture)));
                    count++;
                }
                catch { /* 记离心失败不影响决议落地 */ }
            }

            RoundtableDiagnostics.LogError(
                $"[停战复核] {kingdom.Name} 君主（{ruler?.Name?.ToString() ?? "?"}）**否决**主和的众议"
                + $"（主战 {proWar:F0} vs 停和 {proPeace:F0}）⇒ 继续作战"
                + $"｜代价（按「{gov.Name}」政体）：影响力 −{infCost:F0}、主和派 {count} 家各离心 +{disloyalty:F1}");
            if (Clan.PlayerClan?.Kingdom == kingdom && !IsPlayerRulerOf(kingdom))
                RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_vetoed_by_ruler",
                    kingdom.Name, proWar.ToString("F0", CultureInfo.InvariantCulture),
                    proPeace.ToString("F0", CultureInfo.InvariantCulture)));
        }

        /// <summary>界面用：众议一句话（纯函数；无待议问题时返回空串）。</summary>
        public static string DescribePeaceTally(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null || string.IsNullOrEmpty(state.PendingPeaceEnemyId)) return "";
            TallyPeaceVote(kingdom, state, out float proWar, out float proPeace, out _);
            return Localizer.Get("peace_q_tally",
                proWar.ToString("F0", CultureInfo.InvariantCulture),
                proPeace.ToString("F0", CultureInfo.InvariantCulture));
        }

        /// <summary>界面用：若此刻"否决众议"要付多少代价（纯函数；主战占多 ⇒ 不存在否决，返回空串）。</summary>
        public static string DescribePeaceVetoCost(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null || string.IsNullOrEmpty(state.PendingPeaceEnemyId)) return "";
            TallyPeaceVote(kingdom, state, out float proWar, out float proPeace, out _);
            if (proWar > proPeace) return "";                      // 主战占多 ⇒ 谈不上"否决众议"
            var gov = RoundtableEngine.GetGovernment(kingdom);
            return Localizer.Get("peace_veto_cost",
                (proPeace * PeaceVetoInfluenceRatio * gov.PeaceVetoCostScale)
                    .ToString("F0", CultureInfo.InvariantCulture),
                (PeaceVetoDisloyaltyBase * gov.PeaceVetoDisloyaltyScale)
                    .ToString("F1", CultureInfo.InvariantCulture),
                gov.Name);
        }

        /// <summary>
        /// **能否否决"主和的众议"**（**P1-9 · 2026-10-01 交叉审核**）：**AI 与玩家界面共用这一处**。
        ///
        /// 门槛（与 AI 侧同一公式，代码规范 §十一"玩家与 AI 同口径"）：
        ///   ① 君主本人／其派系**主战**（`StanceMil &gt; 0`，无派系视为不主战）；
        ///   ② 君主家族影响力 ≥ 主和派总量 × `PeaceVetoInfluenceRatioThreshold`。
        /// ⚠️ **主战占多**时**不存在"否决众议"**这回事 ⇒ 直接返回 true（界面据此不置灰）。
        /// 返回 false 时 `why` 为可直接显示的本地化原因。
        /// </summary>
        public static bool CanVetoPeaceMajority(Kingdom kingdom, KingdomState state, out string why)
        {
            why = "";
            if (kingdom == null || state == null) return false;

            TallyPeaceVote(kingdom, state, out float proWar, out float proPeace, out _);
            if (proWar > proPeace) return true;                    // 主战占多 ⇒ 谈不上"否决众议"

            var ruler = kingdom.RulingClan;
            bool rulerWantsWar = false;
            if (ruler != null)
            {
                var rf = RoundtableEngine.FactionOf(state, ruler);
                rulerWantsWar = rf != null && rf.StanceMil > 0;
            }
            float rulerInf = Math.Max(1f, ruler?.Influence ?? 1f);
            float needed = proPeace * PeaceVetoInfluenceRatioThreshold;
            bool ok = rulerWantsWar && rulerInf >= needed;
            if (!ok)
                why = Localizer.Get("peace_veto_gate",
                    rulerInf.ToString("F0", CultureInfo.InvariantCulture),
                    needed.ToString("F0", CultureInfo.InvariantCulture));
            return ok;
        }

        /// <summary>
        /// **落定"要不要停战"**（玩家界面与 AI 票决共用这一处收口）。
        ///   · 通过 ⇒ <see cref="ApplyPeace"/>（**引用原版停战裁定**）；
        ///   · 否决 ⇒ 记 `PeaceDeclinedDay` 并留痕（目标**继续保留**，玩家可随时开御前会议改目标）。
        /// </summary>
        public static void DecidePeace(Kingdom kingdom, KingdomState state, bool makePeace,
            bool vetoedMajority = false)
        {
            if (kingdom == null || state == null) return;

            var enemy = DraftGenerator.FindKingdom(state.PendingPeaceEnemyId);
            state.PendingPeaceEnemyId = null;                       // 无论结果，问题都收口
            state.PlayerPeaceLobby = null;                          // 本届游说表态一并清掉（下届重新问）

            if (enemy == null) return;

            // 玩家所在国 ⇒ 一并播报（否则玩家只会在日志里看到"要不要停战"的结果）
            bool playerKingdom = Clan.PlayerClan?.Kingdom == kingdom;

            if (makePeace)
            {
                ApplyPeace(kingdom, enemy);
                if (playerKingdom)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_made", kingdom.Name, enemy.Name));
                return;
            }

            state.PeaceDeclinedDay = RoundtableEngine.CurrentDay;
            RoundtableDiagnostics.LogError(
                $"[战争目标] {kingdom.Name} 的停战复核**否决**：继续对 {enemy.Name} 作战"
                + (vetoedMajority ? "（**君主否决了主和的众议**，代价见上一行）" : "")
                + "（既定目标**继续保留**；想改目标可主动开御前会议；目标更新后会再复核一次）");
            if (playerKingdom)
                RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_kept", enemy.Name));
        }

        /// <summary>
        /// **引用原版停战裁定**（用户口径）：走原版 `MakePeaceAction` 的"王国决定"入口。
        /// ⚠️ 赔款/期限传 **0**：本 MOD **不替原版造赔款关系**——"引用裁定"指的是**用原版那套停战生效路径**，
        ///    而不是自己拟一份和平条款（那会越权改世界，与红线 8 相悖）。
        /// ⚠️ 停战后账本由 `RoundtableEngine.PruneWarObjectives` **当日清空**（"停战即一次性清空"）。
        /// </summary>
        public static void ApplyPeace(Kingdom kingdom, Kingdom enemy)
        {
            if (kingdom == null || enemy == null) return;
            try
            {
                MakePeaceAction.ApplyByKingdomDecision(kingdom, enemy, 0, 0);
                RoundtableDiagnostics.LogError(
                    $"[战争目标] **停战复核通过** ⇒ 引用原版停战裁定：{kingdom.Name} × {enemy.Name} 停战"
                    + "（赔款/期限交原版口径，本 MOD 不另拟条款）｜既定目标将随停战被清空");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[战争目标] 引用原版停战失败（{kingdom.Name} × {enemy.Name}）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>取"待表决的停战对手"（供界面判断要不要弹问询）。</summary>
        public static bool TryGetPendingPeaceEnemy(KingdomState state, out Kingdom enemy)
        {
            enemy = null;
            if (state == null || string.IsNullOrEmpty(state.PendingPeaceEnemyId)) return false;
            enemy = DraftGenerator.FindKingdom(state.PendingPeaceEnemyId);
            return enemy != null;
        }

        /// <summary>玩家（君主）在界面上选了"停战 / 继续"。</summary>
        public static void DecidePeaceByPlayer(Kingdom kingdom, KingdomState state, bool makePeace)
        {
            RoundtableDiagnostics.LogError(
                $"[战争目标] 玩家（{kingdom?.Name} 君主）在停战复核上选择：**{(makePeace ? "停战" : "继续作战")}**");

            // **2026-09-30 第二轮**：玩家君主若**否决主和的众议**，与 AI 君主**同口径付代价**
            // （按政体；代价已在屏上**预告**，见 `DescribePeaceVetoCost`）。
            bool vetoedMajority = false;
            if (!makePeace)
            {
                TallyPeaceVote(kingdom, state, out float pw, out float pp, out var pcs);
                if (pp >= pw)
                {
                    vetoedMajority = true;
                    var gov = RoundtableEngine.GetGovernment(kingdom);
                    ApplyPeaceVetoCost(kingdom, state, kingdom?.RulingClan, pcs,
                        pp * PeaceVetoInfluenceRatio * gov.PeaceVetoCostScale,
                        PeaceVetoDisloyaltyBase * gov.PeaceVetoDisloyaltyScale, pw, pp);
                }
            }

            DecidePeace(kingdom, state, makePeace, vetoedMajority);
        }
    }
}
