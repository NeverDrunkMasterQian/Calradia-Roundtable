using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0「圣王在朝」一批的战役层 + 总调度**（2026-11-30）。
    ///
    /// 本批只做零风险散兵层：周快照、主战线分配、前锋/主力/后备分层与军令；
    /// **不建真军团、不动战功分摊、不碰战术层**（探针后二/三批）。
    ///
    /// 所有入口先过 <see cref="V2CommandSettings"/> 三级闸；总闸关 ⇒ 一行行为都不改。
    /// </summary>
    public static partial class V2CommandEngine
    {
        /// <summary>每日一次（由 `StateManager.DailyUpdate` 末尾调用）。</summary>
        public static void Tick(Kingdom kingdom, KingdomState state)
        {
            if (!V2CommandSettings.Master || kingdom == null || state == null) return;

            int today = RoundtableEngine.CurrentDay;

            // v2.0 二批：守土战令完成/失败判定 + 换家接力（在当日协防请求处理之后调用）。
            if (V2CommandSettings.DefenseLedger)
            {
                try { V2DefenseLedger.Tick(kingdom, state); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[V2·战令] {kingdom.Name} 结算异常：{ex.GetType().Name}: {ex.Message}");
                }
            }

            // v2.0 三批：主战线真军团（P-LEAD/P-ARMY 已过；默认关）。
            if (V2CommandSettings.ArmyLayer)
            {
                try { V2ArmyCommand.Tick(kingdom, state); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[V2·军团] {kingdom.Name} 异常：{ex.GetType().Name}: {ex.Message}");
                }
            }

            // 每层各自兜底：某一层异常不得拖垮其余层（也符合“每国/每子系统隔离”的既有纪律）。
            if (V2CommandSettings.WeeklySnapshot)
            {
                try { EnsureWeeklySnapshot(kingdom, state, today); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[V2·快照] {kingdom.Name} 异常：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (V2CommandSettings.FrontAllocation)
            {
                try { EnsureFrontAllocation(kingdom, state, today); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[V2·战线] {kingdom.Name} 异常：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (V2CommandSettings.OffensiveLayer)
            {
                try { TickOffensive(kingdom, state, today); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[V2·进攻] {kingdom.Name} 异常：{ex.GetType().Name}: {ex.Message}");
                }
            }

            RoundtableDiagnostics.Log(
                $"[V2·指挥] {kingdom.Name}：周快照={V2CommandSettings.WeeklySnapshot}／前线分配={V2CommandSettings.FrontAllocation}"
                + $"／进攻层={V2CommandSettings.OffensiveLayer}／战略定档={V2CommandSettings.Strategic}");
        }

        // ══ 周快照 ══════════════════════════════════════════════════════════════

        private static void EnsureWeeklySnapshot(Kingdom kingdom, KingdomState state, int today)
        {
            state.WeeklyForceSnapshots ??= new List<WeeklyForceSnapshot>();
            if (state.WeeklyForceSnapshots.Any(s => s != null && today - s.SampleDay < V2CommandMath.SnapshotIntervalDays))
                return;

            var enemies = Kingdom.All
                .Where(k => k != null && k != kingdom && kingdom.IsAtWarWith(k))
                .ToList();
            if (enemies.Count == 0)
            {
                state.WeeklyForceSnapshots.Clear();
                return;
            }

            TroopStats(kingdom, out int own, out int available, out int frontline, out int defenseLocked);
            var list = new List<WeeklyForceSnapshot>();
            foreach (var enemy in enemies)
            {
                int enemyTroops = SumLordTroops(enemy);
                list.Add(new WeeklyForceSnapshot
                {
                    EnemyKingdomId = enemy.StringId,
                    OwnTroops = own,
                    EnemyTroops = enemyTroops,
                    AvailableTroops = available,
                    FrontlineTroops = frontline,
                    DefenseLockedTroops = defenseLocked,
                    SampleDay = today,
                });
            }

            state.WeeklyForceSnapshots = list;
            RoundtableDiagnostics.LogError(
                $"[V2·快照] {kingdom.Name}：{enemies.Count} 条战线采样（我方 {own}／可用 {available}／前线 {frontline}／守土锁定 {defenseLocked}；"
                + $"敌方 {string.Join("、", list.Select(s => $"{FindKingdom(s.EnemyKingdomId)?.Name}={s.EnemyTroops}"))}）");
        }

        private static int SumLordTroops(Kingdom kingdom)
        {
            if (kingdom == null) return 0;
            int sum = 0;
            foreach (var p in MobileParty.All)
            {
                if (p == null || !p.IsLordParty || p.LeaderHero == null) continue;
                if (p.MapFaction != kingdom) continue;
                sum += p.Party.NumberOfHealthyMembers;
            }
            return sum;
        }

        private static void TroopStats(Kingdom kingdom, out int own, out int available, out int frontline, out int defenseLocked)
        {
            own = available = frontline = defenseLocked = 0;
            if (kingdom == null) return;

            foreach (var p in MobileParty.All)
            {
                if (p == null || !p.IsLordParty || p.LeaderHero == null) continue;
                if (p.MapFaction != kingdom) continue;

                int n = p.Party.NumberOfHealthyMembers;
                own += n;

                bool inArmy = p.Army != null;
                bool attacking = p.DefaultBehavior == AiBehavior.BesiegeSettlement
                                 || p.DefaultBehavior == AiBehavior.RaidSettlement;
                bool defending = p.DefaultBehavior == AiBehavior.DefendSettlement;

                if (inArmy || attacking) frontline += n;
                else if (defending) defenseLocked += n;
                else available += n;
            }
        }

        // ══ 主战线与分配 ════════════════════════════════════════════════════════

        private static void EnsureFrontAllocation(Kingdom kingdom, KingdomState state, int today)
        {
            state.FrontAllocations ??= new List<FrontAllocationState>();
            state.ClanFrontAssignments ??= new List<ClanFrontAssignment>();
            state.WeeklyForceSnapshots ??= new List<WeeklyForceSnapshot>();

            bool due = state.FrontAllocations.Count == 0
                       || state.FrontAllocations.Max(a => a?.AssignedDay ?? int.MinValue)
                          <= today - V2CommandMath.SnapshotIntervalDays;
            if (!due) return;

            var snapshots = state.WeeklyForceSnapshots
                .Where(s => s != null && !string.IsNullOrEmpty(s.EnemyKingdomId))
                .ToList();

            var enemies = snapshots
                .Select(s => FindKingdom(s.EnemyKingdomId))
                .Where(k => k != null && kingdom.IsAtWarWith(k))
                .Distinct()
                .ToList();
            if (enemies.Count == 0)
            {
                state.FrontAllocations.Clear();
                return;
            }

            var byEnemy = snapshots
                .GroupBy(s => s.EnemyKingdomId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.SampleDay).First());

            // 玩家君主：会议 TargetKingdom 是意图主体；AI：敌国真兵力最大者。
            Kingdom main = null;
            if (RoundtableEngine.IsPlayerRuler(kingdom))
            {
                var t = state.CurrentResolution?.TargetKingdom;
                if (t != null && kingdom.IsAtWarWith(t)) main = t;
            }
            if (main == null)
            {
                main = enemies
                    .OrderByDescending(k => byEnemy.TryGetValue(k.StringId, out var s) ? s.EnemyTroops : 0)
                    .FirstOrDefault();
            }
            if (main == null) return;

            var ordered = new List<Kingdom> { main };
            ordered.AddRange(enemies
                .Where(k => k != main)
                .OrderByDescending(k => byEnemy.TryGetValue(k.StringId, out var s) ? s.EnemyTroops : 0)
                .Take(V2CommandMath.MaxFronts - 1));
            ordered = ordered.Take(V2CommandMath.MaxFronts).ToList();

            float[] shares = V2CommandMath.SplitShares(ordered.Count);
            var list = new List<FrontAllocationState>();
            for (int i = 0; i < ordered.Count; i++)
            {
                var enemy = ordered[i];
                bool isMain = enemy == main;
                list.Add(new FrontAllocationState
                {
                    EnemyKingdomId = enemy.StringId,
                    IsMain = isMain,
                    Share = shares[i],
                    TargetSettlementId = PickTargetSettlement(kingdom, state, enemy, isMain)?.StringId,
                    AssignedDay = today,
                });
            }

            state.FrontAllocations = list;
            RoundtableDiagnostics.LogError(
                $"[V2·战线] {kingdom.Name}：主战线 {main.Name}（65%）"
                + $"｜共 {list.Count} 条（{string.Join("、", list.Select(a => $"{FindKingdom(a.EnemyKingdomId)?.Name}:{a.Share:P0}"))}）");

            RebuildClanAssignments(kingdom, state, today);
        }

        private static void RebuildClanAssignments(Kingdom kingdom, KingdomState state, int today)
        {
            if (state.ClanFrontAssignments.Count > 0
                && state.ClanFrontAssignments.All(a => a != null
                    && today - a.AssignedDay < V2CommandMath.AssignmentRefreshDays))
                return;

            state.ClanFrontAssignments.Clear();
            // **2026-12-11 修**：重算时只保留**当前仍交战**的战线——议和后 `FrontAllocations` 里的旧敌国
            // 不得再被分给家族（否则消费端即便有校验，也会在 30 天内持续拿到一个无效目标）。
            var allocations = state.FrontAllocations
                .Where(a => a != null && !string.IsNullOrEmpty(a.EnemyKingdomId)
                            && FindKingdom(a.EnemyKingdomId) is Kingdom e && kingdom.IsAtWarWith(e))
                .ToList();
            if (allocations.Count == 0) return;

            int assigned = 0;
            foreach (var clan in kingdom.Clans)
            {
                if (clan?.Leader == null || clan == kingdom.RulingClan) continue;
                if (RoundtableEngine.IsMercenaryClan(clan)) continue;
                if (clan.Fiefs == null || clan.Fiefs.Count == 0) continue;

                Kingdom bestEnemy = null;
                float bestDist = float.MaxValue;
                foreach (var a in allocations)
                {
                    var enemy = FindKingdom(a.EnemyKingdomId);
                    if (enemy == null) continue;
                    float d = DistanceToEnemy(clan, enemy);
                    if (d < bestDist) { bestDist = d; bestEnemy = enemy; }
                }
                if (bestEnemy == null) continue;

                var layer = V2CommandMath.LayerForDistance(bestDist);
                var role = V2CommandMath.RoleFor(layer, clan.Tier);
                var nearest = NearestOwnFief(clan, bestEnemy);

                state.ClanFrontAssignments.Add(new ClanFrontAssignment
                {
                    ClanId = clan.StringId,
                    EnemyKingdomId = bestEnemy.StringId,
                    Layer = (int)layer,
                    Role = (int)role,
                    NearestFiefId = nearest?.StringId,
                    AssignedDay = today,
                });
                assigned++;
            }

            RoundtableDiagnostics.LogError(
                $"[V2·分层] {kingdom.Name}：{assigned} 家定层（30 天重算）"
                + $"｜{string.Join("、", state.ClanFrontAssignments.Select(a => $"{FindClan(a.ClanId)?.Name}={(V2FrontRole)a.Role}"))}");
        }

        private static Settlement PickTargetSettlement(Kingdom kingdom, KingdomState state, Kingdom enemy, bool isMain)
        {
            var res = state.CurrentResolution;
            if (isMain && res?.TargetKingdom == enemy)
            {
                var named = res.TargetSettlement;
                if (named != null && named.MapFaction == enemy && (named.IsTown || named.IsCastle))
                    return named;
            }
            return NearestEnemySettlement(kingdom, enemy);
        }

        private static Settlement NearestEnemySettlement(Kingdom kingdom, Kingdom enemy)
        {
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var own in kingdom.Fiefs ?? new List<Town>())
            {
                var os = own?.Settlement;
                if (os == null) continue;
                foreach (var foe in enemy.Fiefs ?? new List<Town>())
                {
                    var fs = foe?.Settlement;
                    if (fs == null || (!fs.IsTown && !fs.IsCastle)) continue;
                    float d = os.GetPosition2D.Distance(fs.GetPosition2D);
                    if (d < bestDist) { bestDist = d; best = fs; }
                }
            }
            return best;
        }

        private static Settlement NearestOwnFief(Clan clan, Kingdom enemy)
        {
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var own in clan.Fiefs ?? new List<Town>())
            {
                var os = own?.Settlement;
                if (os == null) continue;
                foreach (var foe in enemy.Fiefs ?? new List<Town>())
                {
                    var fs = foe?.Settlement;
                    if (fs == null) continue;
                    float d = os.GetPosition2D.Distance(fs.GetPosition2D);
                    if (d < bestDist) { bestDist = d; best = os; }
                }
            }
            return best;
        }

        private static float DistanceToEnemy(Clan clan, Kingdom enemy)
        {
            float best = float.MaxValue;
            foreach (var own in clan.Fiefs ?? new List<Town>())
            {
                var os = own?.Settlement;
                if (os == null) continue;
                foreach (var foe in enemy.Fiefs ?? new List<Town>())
                {
                    var fs = foe?.Settlement;
                    if (fs == null) continue;
                    float d = os.GetPosition2D.Distance(fs.GetPosition2D);
                    if (d < best) best = d;
                }
            }
            return best;
        }

        // ══ 小工具 ══════════════════════════════════════════════════════════════

        private static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k != null && k.StringId == id);

        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c != null && c.StringId == id);

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s != null && s.StringId == id);
    }
}
