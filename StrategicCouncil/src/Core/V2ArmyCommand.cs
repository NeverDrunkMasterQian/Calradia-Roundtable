using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 三批 · 真军团**（P-ARMY-CREATE / P-ARMY-DISBAND 已过）。
    ///
    /// 主战线开战缓冲 3 天 → 解散本国非玩家原生军团（按模型成本返还影响力）→
    /// 以选中团长为 `leaderParty` 调 `Kingdom.CreateArmy` 重拉。
    /// 只处理主战线；玩家家族军团豁免；Army 对象不落盘，排期/结果落字段 40。
    /// </summary>
    public static class V2ArmyCommand
    {
        public const int FormDelayDays = 3;
        private const int StatusScheduled = 0;
        private const int StatusCreated = 1;
        private const int StatusFailed = 2;

        public static void Tick(Kingdom kingdom, KingdomState state)
        {
            if (!V2CommandSettings.ArmyLayer || kingdom == null || state == null) return;
            int today = RoundtableEngine.CurrentDay;

            state.ArmyLeaderSelection ??= new List<ArmyLeaderSelectionRecord>();
            var main = state.FrontAllocations?.FirstOrDefault(a => a != null && a.IsMain);
            Kingdom enemy = main == null ? null : FindKingdom(main.EnemyKingdomId);
            if (enemy == null) enemy = state.CurrentResolution?.TargetKingdom;
            if (enemy == null || !kingdom.IsAtWarWith(enemy)) return;

            var rec = state.ArmyLeaderSelection.FirstOrDefault(r => r != null && r.EnemyKingdomId == enemy.StringId);
            if (rec == null)
            {
                Schedule(kingdom, state, enemy, main?.TargetSettlementId, today);
                return;
            }
            if (rec.Status == StatusCreated || rec.Status == StatusFailed) return;
            if (today < rec.DueDay) return;

            Form(kingdom, state, enemy, rec, today);
        }

        private static void Schedule(Kingdom kingdom, KingdomState state, Kingdom enemy,
            string targetSettlementId, int today)
        {
            var hero = V2LeaderSelection.SelectForArmy(kingdom, state, enemy, out var clan);
            if (hero?.PartyBelongedTo == null || clan == null) return;

            var target = FindSettlement(targetSettlementId);
            if (target == null || target.MapFaction != enemy || (!target.IsTown && !target.IsCastle))
                target = NearestEnemySettlement(kingdom, enemy);
            if (target == null) return;

            var rec = new ArmyLeaderSelectionRecord
            {
                EnemyKingdomId = enemy.StringId,
                LeaderClanId = clan.StringId,
                LeaderHeroId = hero.StringId,
                TargetSettlementId = target.StringId,
                ScheduledDay = today,
                DueDay = today + FormDelayDays,
                Status = StatusScheduled,
            };
            state.ArmyLeaderSelection.Add(rec);

            RoundtableDiagnostics.LogError(
                $"[V2·军团] {kingdom.Name}：主战线 {enemy.Name} ⇒ 团长 {clan.Name}·{hero.Name}"
                + $"｜目标「{target.Name}」｜{FormDelayDays} 天缓冲后排期（第 {rec.DueDay} 天组建）");
        }

        private static void Form(Kingdom kingdom, KingdomState state, Kingdom enemy,
            ArmyLeaderSelectionRecord rec, int today)
        {
            var hero = FindHero(rec.LeaderHeroId);
            var leaderClan = FindClan(rec.LeaderClanId);
            var target = FindSettlement(rec.TargetSettlementId);
            if (target != null && target.MapFaction != enemy) target = null;
            if (hero?.PartyBelongedTo == null || leaderClan == null || target == null)
            {
                rec.Status = StatusFailed;
                RoundtableDiagnostics.LogError(
                    $"[V2·军团] {kingdom.Name}：排期失效（团长/目标/队伍不在）⇒ 本战线不重拉");
                return;
            }
            if (leaderClan == Clan.PlayerClan)
            {
                rec.Status = StatusFailed;
                return;
            }

            // ① 解散 + 返还：只处理本国非玩家军团。
            foreach (var army in kingdom.Armies.ToList())
            {
                if (army == null || army.LeaderParty?.LeaderHero?.Clan == null) continue;
                if (army.LeaderParty.LeaderHero.Clan == Clan.PlayerClan) continue;   // 玩家军团豁免

                RefundArmyInfluence(army);
                try
                {
                    DisbandArmyAction.ApplyByUnknownReason(army);
                    RoundtableDiagnostics.LogError(
                        $"[V2·军团] {kingdom.Name}：解散原生军团（{army.LeaderParty.LeaderHero.Name}）并返还影响力");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[V2·军团] 解散失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            // ② 重拉：选中团长的队伍作为 leaderParty。
            var parties = new List<MobileParty>();
            foreach (var a in state.ClanFrontAssignments ?? new List<ClanFrontAssignment>())
            {
                if (a == null || a.EnemyKingdomId != enemy.StringId) continue;
                if ((V2FrontRole)a.Role != V2FrontRole.Main) continue;
                var c = FindClan(a.ClanId);
                if (c == null || c == Clan.PlayerClan) continue;
                var p = c.Leader?.PartyBelongedTo;
                if (p != null && !p.IsMainParty && p.Army == null && !parties.Contains(p))
                    parties.Add(p);
            }
            if (!parties.Contains(hero.PartyBelongedTo))
                parties.Insert(0, hero.PartyBelongedTo);
            if (parties.Count == 0)
            {
                rec.Status = StatusFailed;
                RoundtableDiagnostics.LogError($"[V2·军团] {kingdom.Name}：没有可重拉的队伍 ⇒ 本战线不建军团");
                return;
            }

            try
            {
                var list = new MBList<MobileParty>(parties);
                kingdom.CreateArmy(hero, target, Army.ArmyTypes.Besieger, list);
                rec.Status = StatusCreated;
                rec.CreatedDay = today;
                rec.MemberClanIdsCsv = string.Join("|", parties
                    .Select(p => p.LeaderHero?.Clan?.StringId)
                    .Where(id => !string.IsNullOrEmpty(id))
                    .Distinct());
                RoundtableDiagnostics.LogError(
                    $"[V2·军团] {kingdom.Name}：以 {leaderClan.Name}·{hero.Name} 为团长重拉军团"
                    + $"（{parties.Count} 队／目标「{target.Name}」）");
            }
            catch (Exception ex)
            {
                rec.Status = StatusFailed;
                RoundtableDiagnostics.LogError(
                    $"[V2·军团] 创建失败（{target.Name}）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 用 `ArmyInfluenceLedger` 的**实付记录**返还；无记录时明确不返还（不拿模型估算冒充实付）。
        /// 原生实付方是军团长家族（`OnAddPartyInternal` 扣 leaderClan），账本按实际 payer 聚合。
        /// </summary>
        private static void RefundArmyInfluence(Army army)
        {
            try
            {
                var refunds = ArmyInfluenceLedger.TakeRefundForArmy(army);
                if (refunds == null || refunds.Count == 0)
                {
                    RoundtableDiagnostics.LogError(
                        $"[V2·军团·返还] 军团 {army?.LeaderParty?.Name?.ToString() ?? "?"} 无实付记录"
                        + "（早于记账补丁/非真实加入）⇒ 不返还，不用模型估算冒充");
                    return;
                }

                foreach (var kv in refunds)
                {
                    var clan = FindClan(kv.Key);
                    if (clan == null || kv.Value <= 0) continue;
                    float before = clan.Influence;
                    ChangeClanInfluenceAction.Apply(clan, kv.Value);
                    float after = clan.Influence;
                    RoundtableDiagnostics.LogError(
                        $"[V2·军团·返还] {clan.Name}: 实付 {kv.Value}"
                        + $"｜余额 {before:F1}→{after:F1}｜军团 {army.LeaderParty?.Name}");
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[V2·军团·返还] 异常：{ex.GetType().Name}: {ex.Message}");
            }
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

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s != null && s.StringId == id);

        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c != null && c.StringId == id);

        private static Hero FindHero(string id)
            => string.IsNullOrEmpty(id) ? null : Hero.AllAliveHeroes.FirstOrDefault(h => h != null && h.StringId == id);

        private static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k != null && k.StringId == id);
    }
}
