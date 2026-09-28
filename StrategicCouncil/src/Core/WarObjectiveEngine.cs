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
                    return;
                }
                if (IsPlayerRulerOf(kingdom)) return;      // 玩家君主：等他在这届会议界面上定夺
                ResolvePeaceByAI(kingdom, state, pending);
                return;
            }

            // ② 举手：找已全部搞定的目标
            foreach (var obj in state.WarObjectives.ToList())
            {
                if (obj == null) continue;

                var enemy = DraftGenerator.FindKingdom(obj.EnemyKingdomId);
                if (enemy == null || !kingdom.IsAtWarWith(enemy)) continue;    // 停战/国亡 ⇒ 交给 Prune

                // 否决过且目标没更新 ⇒ 不再重复问（把选择权留给玩家主动开御前会议）
                if (state.PeaceDeclinedDay > 0 && obj.LastMergedDay <= state.PeaceDeclinedDay) continue;

                if (!IsObjectiveReached(kingdom, obj)) continue;

                state.PendingPeaceEnemyId = enemy.StringId;
                RoundtableDiagnostics.LogError(
                    $"[战争目标] {kingdom.Name} 对 {enemy.Name} 的既定目标**全部搞定**"
                    + $"（{obj.TargetSettlementIds.Count} 个：城/堡已归我国、村镇已被掠夺）"
                    + "⇒ 召开**停战复核**会议——**要不要停战由会议定夺**（不是自动停战）");
                RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.ObjectiveReached, true, true);
                return;
            }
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
            float proWar = 0f, proPeace = 0f;
            foreach (var c in kingdom.Clans)
            {
                if (c?.Leader == null || c == kingdom.RulingClan) continue;    // 君主那一票单独算
                float w = Math.Max(1f, c.Influence);
                var f = RoundtableEngine.FactionOf(state, c);
                if (f != null && f.StanceMil > 0) proWar += w; else proPeace += w;
            }

            // 君主：他自己的派系立场（无派系 ⇒ 目标已达成，按"见好就收"计）
            float rulerW = Math.Max(1f, kingdom.RulingClan?.Influence ?? 1f);
            var rulerFaction = kingdom.RulingClan != null ? RoundtableEngine.FactionOf(state, kingdom.RulingClan) : null;
            if (rulerFaction != null && rulerFaction.StanceMil > 0) proWar += rulerW; else proPeace += rulerW;

            bool makePeace = proPeace >= proWar;
            RoundtableDiagnostics.LogError(
                $"[战争目标] {kingdom.Name} 停战复核**会议结果**：主战派 {proWar:F0} vs 停战派 {proPeace:F0}"
                + $"（按影响力加权）⇒ **{(makePeace ? "通过：引用原版停战裁定" : "否决：维持现方针")}**");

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
