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
    /// **v2.0 一批 · 进攻层**（2026-11-30）：只发**散兵军令**，不创建/解散军团。
    ///   前锋：平时劫掠敌村；本线出现入侵（围城/军团压境）⇒ 转守边境据点。
    ///   主力：同方向的中大族同时 `SetMoveBesiegeSettlement` 到**同一目标**（模拟集中）。
    ///   后备：守土 `SetMoveDefendSettlement`。
    /// 玩家队伍与已在军团中的队伍一律跳过；同一家族 7 天内不重复下同一令。
    /// </summary>
    public static partial class V2CommandEngine
    {
        private static void TickOffensive(Kingdom kingdom, KingdomState state, int today)
        {
            state.OffensiveOrders ??= new List<OffensiveOrderState>();
            state.OffensiveOrders.RemoveAll(o => o == null
                || today - o.IssuedDay > V2CommandMath.OrderExpireDays);

            if (state.ClanFrontAssignments == null || state.ClanFrontAssignments.Count == 0)
                return;

            foreach (var a in state.ClanFrontAssignments.ToList())
            {
                if (a == null || string.IsNullOrEmpty(a.ClanId)) continue;

                var clan = FindClan(a.ClanId);
                var enemy = FindKingdom(a.EnemyKingdomId);
                var party = clan?.Leader?.PartyBelongedTo;
                if (clan == null || enemy == null || party == null) continue;
                // **2026-12-11 修**：与战术层同源——旧战线分配指向已停战国时不得再下进攻令。
                if (!kingdom.IsAtWarWith(enemy)) continue;
                if (clan == Clan.PlayerClan || party.IsMainParty || party.Army != null) continue;
                if (party.DefaultBehavior != AiBehavior.None && party.DefaultBehavior != AiBehavior.Hold) continue;

                var role = (V2FrontRole)a.Role;
                if (role == V2FrontRole.Main && !V2CommandSettings.OffensiveMainForce) continue;
                if (role == V2FrontRole.Forward && !V2CommandSettings.OffensiveFrontOrders) continue;

                var home = FindSettlement(a.NearestFiefId);
                Settlement target = null;
                bool raid = false, attack = false, defend = false;

                switch (role)
                {
                    case V2FrontRole.Main:
                        var alloc = state.FrontAllocations?.FirstOrDefault(
                            x => x != null && x.IsMain && x.EnemyKingdomId == a.EnemyKingdomId);
                        target = FindSettlement(alloc?.TargetSettlementId)
                                 ?? NearestEnemySettlement(kingdom, enemy);
                        if (target != null && target.MapFaction == enemy && (target.IsTown || target.IsCastle))
                            attack = true;
                        else if (home != null)
                            defend = true;
                        break;

                    case V2FrontRole.Forward:
                        bool danger = home != null
                                      && (home.IsUnderSiege
                                          || DefenseRequestEngine.IsSettlementThreatened(home, kingdom));
                        if (danger && home != null)
                        {
                            target = home;
                            defend = true;
                        }
                        else
                        {
                            target = NearestEnemyVillage(enemy, home, party);
                            if (target != null) raid = true;
                            else if (home != null) { target = home; defend = true; }
                        }
                        break;

                    default: // Reserve = 守土
                        if (home != null) { target = home; defend = true; }
                        break;
                }

                if (target == null) continue;

                var existing = state.OffensiveOrders.FirstOrDefault(o => o.ClanId == clan.StringId);
                if (existing != null
                    && existing.Role == (int)role
                    && existing.TargetSettlementId == target.StringId
                    && today - existing.IssuedDay < V2CommandMath.OrderRefreshDays)
                    continue;

                try
                {
                    if (defend)
                        party.SetMoveDefendSettlement(target, false, MobileParty.NavigationType.Default);
                    else if (raid)
                        party.SetMoveRaidSettlement(target, MobileParty.NavigationType.Default, false);
                    else if (attack)
                        party.SetMoveBesiegeSettlement(target, MobileParty.NavigationType.Default);
                    else
                        continue;

                    if (existing != null) state.OffensiveOrders.Remove(existing);
                    state.OffensiveOrders.Add(new OffensiveOrderState
                    {
                        ClanId = clan.StringId,
                        Role = (int)role,
                        EnemyKingdomId = enemy.StringId,
                        TargetSettlementId = target.StringId,
                        IssuedDay = today,
                        ExpireDay = today + V2CommandMath.OrderExpireDays,
                    });

                    RoundtableDiagnostics.LogError(
                        $"[V2·进攻] {kingdom.Name}：{clan.Name}（{role}）"
                        + $"→ {(defend ? "守" : raid ? "劫掠" : "围攻")}「{target.Name}」"
                        + $"｜对 {enemy.Name}｜{V2CommandMath.OrderRefreshDays} 天内不重复");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[V2·进攻] {clan.Name} 下军令失败（{target.Name}）：{ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        private static Settlement NearestEnemyVillage(Kingdom enemy, Settlement home, MobileParty party)
        {
            var from = home?.GetPosition2D ?? party.GetPosition2D;
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var s in Settlement.All)
            {
                if (s == null || !s.IsVillage || s.MapFaction != enemy) continue;
                float d = from.Distance(s.GetPosition2D);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            return best;
        }
    }
}
