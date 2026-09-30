using System;
using System.Collections.Generic;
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

            // ① 已有待表决
            if (!string.IsNullOrEmpty(state.PendingPeaceEnemyId))
            {
                var pending = DraftGenerator.FindKingdom(state.PendingPeaceEnemyId);
                if (pending == null || !kingdom.IsAtWarWith(pending))
                {
                    state.PendingPeaceEnemyId = null;      // 已停战 / 国已亡 ⇒ 问题作废（账本由 Prune 清）
                    state.PlayerPeaceLobby = null;
                    return;
                }
                if (IsPlayerRulerOf(kingdom)) return;      // 玩家君主：等他在这届会议界面上定夺

                // **2026-09-30 玩家表态窗口**（变更案 C 条）：玩家是本国**封臣**（有提案权）时，
                // 举手后先给 `PeaceLobbyDays` 天让他在「停战复核」会上游说（主和/主战，并可提案扩大战事）；
                // 窗口过后仍无表态、或游说未被采纳 ⇒ 照旧交 `ResolvePeaceByAI` 收口（**决议权在君主**）。
                if (IsLobbyWindowOpen(kingdom, state)) return;

                ResolvePeaceByAI(kingdom, state, pending);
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

        /// <summary>该王国是否由**玩家**当家（决定"要不要停战"由界面问、还是 AI 票决）。</summary>
        public static bool IsPlayerRulerOf(Kingdom kingdom)
            => kingdom != null && Clan.PlayerClan != null
               && Clan.PlayerClan.Kingdom == kingdom && Clan.PlayerClan == kingdom.RulingClan;

        /// <summary>
        /// **"会议结果"**（AI 王国）：按**派系立场**票决 —— **主战派**（军事轴 +1）按**影响力加权** vs 其余。
        /// 平票或不明确 ⇒ **倾向停战**（目标已达成 ⇒ 见好就收，与"功绩/守成"的主流立场一致）。
        /// （玩家君主那一支**不走这里** —— 由界面直接问玩家，见 `RoundtableUI`。）
        /// </summary>
        private static void ResolvePeaceByAI(Kingdom kingdom, KingdomState state, Kingdom enemy)
        {
            // **玩家（封臣）游说票**（**2026-09-30** · 变更案 C 条）：玩家家族**改走游说表态**——
            // 不这么做的话，同一家族会先按派系立场计一票、再按游说计一票（**一族两票**）。
            var playerClan = Clan.PlayerClan;
            string lobby = state.PlayerPeaceLobby;                  // "peace" / "war" / "none" / 空
            bool lobbyCourt = IsPlayerLobbyCourt(kingdom);
            bool lobbyCounts = lobbyCourt && (lobby == LobbyPeace || lobby == LobbyWar);

            float proWar = 0f, proPeace = 0f;
            foreach (var c in kingdom.Clans)
            {
                if (c?.Leader == null || c == kingdom.RulingClan) continue;    // 君主那一票单独算
                if (lobbyCounts && c == playerClan) continue;                  // 玩家家族改走游说票
                float w = Math.Max(1f, c.Influence);
                var f = RoundtableEngine.FactionOf(state, c);
                if (f != null && f.StanceMil > 0) proWar += w; else proPeace += w;
            }

            // 君主：他自己的派系立场（无派系 ⇒ 目标已达成，按"见好就收"计）
            float rulerW = Math.Max(1f, kingdom.RulingClan?.Influence ?? 1f);
            var rulerFaction = kingdom.RulingClan != null ? RoundtableEngine.FactionOf(state, kingdom.RulingClan) : null;
            if (rulerFaction != null && rulerFaction.StanceMil > 0) proWar += rulerW; else proPeace += rulerW;

            // 玩家游说票：权重 ＝ 家族影响力 × `PeaceLobbyWeight`（**主动表态比默认立场更重**）
            if (lobbyCounts)
            {
                float pinf = Math.Max(1f, playerClan?.Influence ?? 1f);
                float lw = pinf * PeaceLobbyWeight;
                if (lobby == LobbyPeace) proPeace += lw; else proWar += lw;
                RoundtableDiagnostics.LogError(
                    $"[停战复核] {kingdom.Name} 计票：玩家（{playerClan?.Name?.ToString() ?? "?"}）"
                    + $"游说**{(lobby == LobbyPeace ? "主和" : "主战")}**，权重 {lw:F0}"
                    + $"（影响力 {pinf:F0} ×{PeaceLobbyWeight:F1}）");
            }
            else if (lobbyCourt && lobby == LobbyNone)
            {
                RoundtableDiagnostics.LogError(
                    $"[停战复核] {kingdom.Name} 计票：玩家已表示**不表态** ⇒ 不计游说票"
                    + "（其家族票亦不计入立场票，避免\"弃权也算票\"的口径漂移）");
            }

            bool makePeace = proPeace >= proWar;
            RoundtableDiagnostics.LogError(
                $"[战争目标] {kingdom.Name} 停战复核**会议结果**：主战派 {proWar:F0} vs 停战派 {proPeace:F0}"
                + $"（按影响力加权）⇒ **{(makePeace ? "通过：引用原版停战裁定" : "否决：维持现方针")}**");

            // **游说未被采纳 ⇒ 单独播报**（否则玩家会以为自己的表态根本没生效）
            if (lobbyCounts && Clan.PlayerClan?.Kingdom == kingdom)
            {
                if (lobby == LobbyWar && makePeace)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_lobby_war_lost", enemy.Name));
                else if (lobby == LobbyPeace && !makePeace)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_lobby_peace_lost", enemy.Name));
            }

            DecidePeace(kingdom, state, makePeace);
        }

        /// <summary>
        /// **落定"要不要停战"**（玩家界面与 AI 票决共用这一处收口）。
        ///   · 通过 ⇒ <see cref="ApplyPeace"/>（**引用原版停战裁定**）；
        ///   · 否决 ⇒ 记 `PeaceDeclinedDay` 并留痕（目标**继续保留**，玩家可随时开御前会议改目标）。
        /// </summary>
        public static void DecidePeace(Kingdom kingdom, KingdomState state, bool makePeace)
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
            DecidePeace(kingdom, state, makePeace);
        }
    }
}
