using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 二批 · 威胁台账 + 守土战令 + 换家接力**（2026-12-01）。
    ///
    /// 台账与战令是**运行期**状态（读档由每日扫描重建），只有换家计数
    /// `DefenseRelayCount` 落盘（实际号 34）。总闸/防守闸/`DefenseLedgerEnabled` 任一层关 ⇒ 全部不动。
    ///
    /// 一期仍走**散兵层**：`SetMoveDefendSettlement`，不建真军团（P-ARMY 未过）。
    /// </summary>
    public static class V2DefenseLedger
    {
        public const int MaxRelay = 3;
        private const float ThreatRadius = 35f;

        /// <summary>每国每日：重建/刷新威胁台账；只在防守台账开时执行。</summary>
        public static void Refresh(Kingdom kingdom, KingdomState state)
        {
            if (!V2CommandSettings.DefenseLedger || kingdom == null || state == null) return;

            state.ThreatLedger ??= new List<ThreatLedgerEntry>();
            var old = state.ThreatLedger
                .Where(e => e != null && !string.IsNullOrEmpty(e.SettlementId))
                .GroupBy(e => e.SettlementId)
                .ToDictionary(g => g.Key, g => g.First());

            var current = new List<ThreatLedgerEntry>();
            foreach (var s in Settlement.All)
            {
                if (s == null || (!s.IsTown && !s.IsCastle)) continue;
                if (s.MapFaction != kingdom) continue;
                if (s.OwnerClan == null || s.OwnerClan.Kingdom != kingdom) continue;

                bool underSiege = s.IsUnderSiege;
                bool threatened = underSiege || DefenseRequestEngine.IsSettlementThreatened(s, kingdom);
                if (!threatened) continue;

                var enemy = FindEnemy(kingdom, state, s);
                old.TryGetValue(s.StringId, out var prev);
                current.Add(new ThreatLedgerEntry
                {
                    SettlementId = s.StringId,
                    EnemyKingdomId = enemy?.StringId ?? prev?.EnemyKingdomId,
                    IsUnderSiege = underSiege,
                    StartDay = prev?.StartDay > 0 ? prev.StartDay : RoundtableEngine.CurrentDay,
                    LastSeenDay = RoundtableEngine.CurrentDay,
                    Notified = prev?.Notified ?? state.DefenseRequests?.Any(r => !r.Resolved && r.SettlementId == s.StringId) == true,
                });
            }

            state.ThreatLedger = current;
            if (current.Count > 0)
            {
                RoundtableDiagnostics.LogError(
                    $"[V2·台账] {kingdom.Name}：{current.Count} 处告急（围城 {current.Count(e => e.IsUnderSiege)}）"
                    + $"｜{string.Join("、", current.Select(e => $"{FindSettlement(e.SettlementId)?.Name}{(e.IsUnderSiege ? "·围" : "·压")}"))}");
            }
        }

        /// <summary>该据点是否还允许换家（失败次数 &lt; 3）。</summary>
        public static bool CanRelay(KingdomState state, string settlementId)
        {
            if (!V2CommandSettings.DefenseLedger) return true;
            var rec = state?.DefenseRelayCount?.FirstOrDefault(r => r != null && r.SettlementId == settlementId);
            return rec == null || V2CommandMath.CanRelay(rec.Count);
        }

        /// <summary>协防批准且真的派了兵 ⇒ 给守土家族下一条散兵守土令。</summary>
        public static void OnRequestApproved(
            Kingdom kingdom, KingdomState state, Settlement settlement,
            Clan requester, Clan provider, int sent)
        {
            if (!V2CommandSettings.DefenseLedger || kingdom == null || state == null || settlement == null) return;
            if (provider == null || provider == Clan.PlayerClan || sent <= 0) return;
            if (!CanRelay(state, settlement.StringId))
            {
                RoundtableDiagnostics.LogError(
                    $"[V2·战令] {kingdom.Name}：「{settlement.Name}」已换家 {MaxRelay} 次 ⇒ 不再下守土令");
                return;
            }

            state.DefenseOrders ??= new List<DefenseOrder>();
            state.DefenseOrders.RemoveAll(o => o != null && o.SettlementId == settlement.StringId);

            var order = new DefenseOrder
            {
                SettlementId = settlement.StringId,
                RequestingClanId = requester?.StringId,
                ProviderClanId = provider.StringId,
                EnemyKingdomId = state.ThreatLedger?.FirstOrDefault(t => t.SettlementId == settlement.StringId)?.EnemyKingdomId,
                IssuedDay = RoundtableEngine.CurrentDay,
                ExpireDay = RoundtableEngine.CurrentDay + DefenseRequestEngine.DefenseCooldownDays,
                Status = (int)DefenseOrderStatus.Accepted,
                RelayCount = RelayCountOf(state, settlement.StringId),
                Layer = (int)V2ClanLayer.Rear,
                Role = (int)V2FrontRole.Reserve,
                Share = 1f,
                Progress = 0f,
            };
            state.DefenseOrders.Add(order);

            var party = provider.Leader?.PartyBelongedTo;
            bool idle = party != null && !party.IsMainParty && party.Army == null
                        && (party.DefaultBehavior == AiBehavior.None || party.DefaultBehavior == AiBehavior.Hold);
            if (idle)
            {
                try
                {
                    party.SetMoveDefendSettlement(settlement, false, MobileParty.NavigationType.Default);
                    order.Status = (int)DefenseOrderStatus.Executing;
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[V2·战令] {provider.Name} 守土令下发失败（{settlement.Name}）：{ex.GetType().Name}: {ex.Message}");
                }
            }

            RoundtableDiagnostics.LogError(
                $"[V2·战令] {kingdom.Name}：「{settlement.Name}」交 {provider.Name} 守土"
                + $"（{requester?.Name?.ToString() ?? "?"} 请援；实到民兵 {sent}；{(idle ? "已下军令" : "部队正忙，仅记账")}）");
        }

        /// <summary>每日：完成/失败判定 + 接力计数；只处理本国的运行期战令。</summary>
        public static void Tick(Kingdom kingdom, KingdomState state)
        {
            if (!V2CommandSettings.DefenseLedger || kingdom == null || state == null) return;
            state.DefenseOrders ??= new List<DefenseOrder>();
            if (state.DefenseOrders.Count == 0) return;

            int today = RoundtableEngine.CurrentDay;
            foreach (var order in state.DefenseOrders.ToList())
            {
                if (order == null) { state.DefenseOrders.Remove(order); continue; }
                var settlement = FindSettlement(order.SettlementId);
                var provider = FindClan(order.ProviderClanId);
                var requester = FindClan(order.RequestingClanId);
                if (settlement == null || provider == null)
                {
                    state.DefenseOrders.Remove(order);
                    continue;
                }

                bool stillOwn = settlement.MapFaction == kingdom && settlement.OwnerClan?.Kingdom == kingdom;
                bool danger = stillOwn && (settlement.IsUnderSiege
                                           || DefenseRequestEngine.IsSettlementThreatened(settlement, kingdom));

                if (!danger && stillOwn)
                {
                    // 成功：守土家族收回不忠（立功）、两家关系改善；接力计数清零。
                    order.Status = (int)DefenseOrderStatus.Completed;
                    order.Progress = 1f;
                    StateManager.ReduceDisloyalty(state, provider, 1f, "violation_merit_defense", settlement.Name?.ToString());
                    FavorLedger.RecordRoyalFavor(state.RoyalFavors, provider.StringId, 1, today);
                    AdjustRelation(provider, requester, 2);
                    ResetRelay(state, settlement.StringId);
                    RoundtableDiagnostics.LogError(
                        $"[V2·战令] {kingdom.Name}：「{settlement.Name}」守土**完成**（{provider.Name}）"
                        + "｜不忠 −1 / 两家关系 +2｜接力计数清零");
                    state.DefenseOrders.Remove(order);
                    continue;
                }

                if (!stillOwn || today >= order.ExpireDay)
                {
                    // 失败：丢城或到期；记不忠、关系下降、换家一次（上限 3）。
                    order.Status = (int)DefenseOrderStatus.Failed;
                    StateManager.AddDisloyalty(state, provider.StringId, 1f,
                        "violation_defense_order_failed", ViolationEntry.Text(settlement.Name?.ToString() ?? ""));
                    AdjustRelation(provider, requester, -2);
                    int count = BumpRelay(state, settlement.StringId, today);
                    RoundtableDiagnostics.LogError(
                        $"[V2·战令] {kingdom.Name}：「{settlement.Name}」守土**失败**（{provider.Name}）"
                        + $"｜不忠 +1 / 关系 −2｜换家 {count}/{MaxRelay}"
                        + (count >= MaxRelay ? " ⇒ 止损，不再换家" : " ⇒ 允许下一家接力"));
                    state.DefenseOrders.Remove(order);
                }
            }
        }

        // ══ 内部工具 ═══════════════════════════════════════════════════════════

        private static int RelayCountOf(KingdomState state, string settlementId)
            => state?.DefenseRelayCount?.FirstOrDefault(r => r != null && r.SettlementId == settlementId)?.Count ?? 0;

        private static int BumpRelay(KingdomState state, string settlementId, int today)
        {
            state.DefenseRelayCount ??= new List<DefenseRelayRecord>();
            var rec = state.DefenseRelayCount.FirstOrDefault(r => r != null && r.SettlementId == settlementId);
            if (rec == null)
            {
                rec = new DefenseRelayRecord { SettlementId = settlementId, Count = 0 };
                state.DefenseRelayCount.Add(rec);
            }
            rec.Count++;
            rec.LastDay = today;
            return rec.Count;
        }

        private static void ResetRelay(KingdomState state, string settlementId)
            => state?.DefenseRelayCount?.RemoveAll(r => r != null && r.SettlementId == settlementId);

        private static void AdjustRelation(Clan a, Clan b, int delta)
        {
            if (a?.Leader == null || b?.Leader == null || a == b) return;
            try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a.Leader, b.Leader, delta); }
            catch { /* 关系失败不影响战令结算 */ }
        }

        private static Kingdom FindEnemy(Kingdom kingdom, KingdomState state, Settlement settlement)
        {
            var from = settlement.GetPosition2D;
            Kingdom best = null;
            float bestDist = float.MaxValue;
            foreach (var p in MobileParty.All)
            {
                if (p == null || !p.IsLordParty || p.LeaderHero == null || p.Army == null) continue;
                if (!(p.MapFaction is Kingdom k) || k == kingdom || !kingdom.IsAtWarWith(k)) continue;
                float d = from.Distance(p.GetPosition2D);
                if (d <= ThreatRadius && d < bestDist) { bestDist = d; best = k; }
            }
            if (best != null) return best;

            var target = state?.CurrentResolution?.TargetKingdom;
            if (target != null && kingdom.IsAtWarWith(target)) return target;
            return Kingdom.All.FirstOrDefault(k => k != null && k != kingdom && kingdom.IsAtWarWith(k));
        }

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s != null && s.StringId == id);

        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c != null && c.StringId == id);
    }
}
