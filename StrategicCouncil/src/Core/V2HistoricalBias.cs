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
    /// **v2.0 二批 · 王国×王国历史账**（2026-12-01）。
    ///
    /// 敌意来源：失地（重）/ 被围城（中）/ 多面受敌（中）/ 久战（轻）/ 背约（重）。
    /// 用途：① 大远征唯一钥匙（`GreatExpeditionGate`）；② 兵力比档 ±1 旧仇修正；③ 议和态度。
    ///
    /// 边界：不驱动宣战/议和；`FirstWarDeclarerId` 在每日 diff 下**不猜先手**，留空待原生事件；
    /// 历史账本身只落 `KingdomBiasLedger`（实际号 41），不新增其它字段。
    /// </summary>
    public static class V2HistoricalBias
    {
        private static readonly Dictionary<string, string> OwnerSnapshot =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> SiegeSnapshot = new HashSet<string>(StringComparer.Ordinal);
        private static bool _ownersReady;

        /// <summary>新局/读档首帧清运行期快照，避免上一战局把“易主”误记成今日失地。</summary>
        public static void Reset()
        {
            OwnerSnapshot.Clear();
            SiegeSnapshot.Clear();
            _ownersReady = false;
        }

        /// <summary>每游戏日一次（由 `RoundtableBehavior.OnDailyTick` 在战况 diff 之后调用）。</summary>
        public static void ObserveDaily(
            Dictionary<string, List<Kingdom>> opened,
            Dictionary<string, List<Kingdom>> ended)
        {
            if (!V2CommandSettings.HistoricalBias) return;
            int today = RoundtableEngine.CurrentDay;

            // 先处理停战：记和平日；再处理新开战：30 天内复战 ⇒ 背约。
            if (ended != null)
            {
                foreach (var pair in ended)
                {
                    var k = FindKingdom(pair.Key);
                    if (k == null) continue;
                    foreach (var enemy in pair.Value ?? new List<Kingdom>())
                    {
                        if (enemy == null) continue;
                        var r = GetOrCreate(k, enemy, today);
                        r.LastPeaceDay = today;
                        r.LastUpdateDay = today;
                    }
                }
            }

            if (opened != null)
            {
                foreach (var pair in opened)
                {
                    var k = FindKingdom(pair.Key);
                    if (k == null) continue;
                    foreach (var enemy in pair.Value ?? new List<Kingdom>())
                    {
                        if (enemy == null || enemy == k) continue;
                        var r = GetOrCreate(k, enemy, today);
                        bool betrayed = r.LastPeaceDay > 0 && today - r.LastPeaceDay <= 30;
                        r.WarCount++;
                        if (r.FirstWarDay <= 0) r.FirstWarDay = today;
                        if (betrayed)
                        {
                            r.BrokeTreaty = true;
                            AddHatred(r, 25f, today, "背约复战");
                        }
                        RoundtableDiagnostics.LogError(
                            $"[V2·历史] {k.Name} × {enemy.Name}：开战 #{r.WarCount}"
                            + (betrayed ? "（30 天内复战 ⇒ 背约 +25）" : "")
                            + $"｜敌意 {r.Hatred:F0}");
                    }
                }
            }

            EnsureCurrentWars(today);
            RecordFiefChanges(today);
            RecordSieges(today);
            UpdatePressureAndDecay(today);
        }

        public static float Hatred(Kingdom kingdom, Kingdom enemy)
        {
            if (kingdom == null || enemy == null) return 0f;
            var state = RoundtableEngine.GetState(kingdom);
            var r = state?.KingdomBiasLedger?.FirstOrDefault(x => x != null && x.EnemyKingdomId == enemy.StringId);
            return r?.Hatred ?? 0f;
        }

        /// <summary>当前交战中敌意最高者（无则第一个交战国）；供大远征门槛/战略修正取目标。</summary>
        public static Kingdom PrimaryEnemy(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null) return null;
            var enemies = Kingdom.All
                .Where(k => k != null && k != kingdom && kingdom.IsAtWarWith(k))
                .ToList();
            if (enemies.Count == 0) return null;

            return enemies
                .OrderByDescending(e => Hatred(kingdom, e))
                .FirstOrDefault();
        }

        public static KingdomBiasRecord Find(KingdomState state, string enemyId)
            => string.IsNullOrEmpty(enemyId)
                ? null
                : state?.KingdomBiasLedger?.FirstOrDefault(r => r != null && r.EnemyKingdomId == enemyId);

        private static void EnsureCurrentWars(int today)
        {
            foreach (var kingdom in Kingdom.All)
            {
                if (kingdom == null) continue;
                foreach (var enemy in Kingdom.All)
                {
                    if (enemy == null || enemy == kingdom || !kingdom.IsAtWarWith(enemy)) continue;
                    var r = GetOrCreate(kingdom, enemy, today);
                    if (r.WarCount <= 0) r.WarCount = 1;
                    if (r.FirstWarDay <= 0) r.FirstWarDay = today;
                }
            }
        }

        private static void RecordFiefChanges(int today)
        {
            var current = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var s in Settlement.All)
            {
                if (s == null || s.MapFaction == null) continue;
                current[s.StringId] = s.MapFaction.StringId;
                if (!_ownersReady) continue;

                if (!OwnerSnapshot.TryGetValue(s.StringId, out var oldId) || oldId == current[s.StringId]) continue;
                var oldK = FindKingdom(oldId);
                var newK = s.MapFaction as Kingdom;
                if (oldK == null || newK == null || oldK == newK) continue;

                var r = GetOrCreate(oldK, newK, today);
                r.LostFiefCount++;
                AddHatred(r, 18f, today, $"失地「{s.Name}」");
                RoundtableDiagnostics.LogError(
                    $"[V2·历史] {oldK.Name} 失「{s.Name}」于 {newK.Name} ⇒ 敌意 +18（现 {r.Hatred:F0}）");
            }

            OwnerSnapshot.Clear();
            foreach (var kv in current) OwnerSnapshot[kv.Key] = kv.Value;
            _ownersReady = true;
        }

        private static void RecordSieges(int today)
        {
            var now = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in Settlement.All)
            {
                if (s == null || !s.IsUnderSiege) continue;
                now.Add(s.StringId);
                if (SiegeSnapshot.Contains(s.StringId)) continue;

                var owner = s.MapFaction as Kingdom;
                if (owner == null) continue;
                var enemy = FindBesieger(owner, s);
                if (enemy == null) continue;

                var r = GetOrCreate(owner, enemy, today);
                r.SiegeCount++;
                AddHatred(r, 6f, today, $"被围「{s.Name}」");
                RoundtableDiagnostics.LogError(
                    $"[V2·历史] {owner.Name}「{s.Name}」被 {enemy.Name} 围城 ⇒ 敌意 +6（现 {r.Hatred:F0}）");
            }
            SiegeSnapshot.Clear();
            foreach (var id in now) SiegeSnapshot.Add(id);
        }

        private static void UpdatePressureAndDecay(int today)
        {
            foreach (var kingdom in Kingdom.All)
            {
                if (kingdom == null) continue;
                var state = RoundtableEngine.GetState(kingdom);
                if (state?.KingdomBiasLedger == null) continue;

                var enemies = Kingdom.All
                    .Where(k => k != null && k != kingdom && kingdom.IsAtWarWith(k))
                    .ToList();

                foreach (var r in state.KingdomBiasLedger.ToList())
                {
                    if (r == null || string.IsNullOrEmpty(r.EnemyKingdomId)) continue;
                    var enemy = FindKingdom(r.EnemyKingdomId);
                    if (enemy != null && kingdom.IsAtWarWith(enemy))
                    {
                        // 多面受敌：每 7 天 +0.5（不每日叠加，防短期暴涨）。
                        if (enemies.Count >= 2 && today - r.LastPressureDay >= 7)
                        {
                            AddHatred(r, 0.5f, today, "多面受敌");
                            r.LastPressureDay = today;
                        }
                        // 久战：满 84 天后每 7 天 +1。
                        if (r.FirstWarDay > 0 && today - r.FirstWarDay >= 84
                            && today - r.LastLongWarDay >= 7)
                        {
                            AddHatred(r, 1f, today, "久战不下");
                            r.LastLongWarDay = today;
                        }
                    }
                    else if (r.LastPeaceDay > 0)
                    {
                        int days = Math.Max(0, today - Math.Max(r.LastUpdateDay, r.LastPeaceDay));
                        if (days > 0 && r.Hatred > 0f)
                        {
                            r.Hatred = V2CommandMath.ClampHatred(r.Hatred - 0.5f * days);
                            r.LastUpdateDay = today;
                        }
                    }
                }
            }
        }

        private static KingdomBiasRecord GetOrCreate(Kingdom kingdom, Kingdom enemy, int today)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            state.KingdomBiasLedger ??= new List<KingdomBiasRecord>();
            var r = state.KingdomBiasLedger.FirstOrDefault(x => x != null && x.EnemyKingdomId == enemy.StringId);
            if (r == null)
            {
                r = new KingdomBiasRecord
                {
                    EnemyKingdomId = enemy.StringId,
                    FirstWarDay = today,
                    LastUpdateDay = today,
                    FirstWarDeclarerId = null,   // 每日 diff 无法可靠判定先手；不写猜测
                };
                state.KingdomBiasLedger.Add(r);
            }
            return r;
        }

        private static void AddHatred(KingdomBiasRecord r, float delta, int today, string why)
        {
            if (r == null || delta == 0f) return;
            r.Hatred = V2CommandMath.ClampHatred(r.Hatred + delta);
            r.LastUpdateDay = today;
            if (delta >= 6f)
                RoundtableDiagnostics.LogError($"[V2·历史] {r.EnemyKingdomId}：{why} ⇒ 敌意 {r.Hatred:F0}");
        }

        private static Kingdom FindBesieger(Kingdom owner, Settlement settlement)
        {
            var from = settlement.GetPosition2D;
            Kingdom best = null;
            float bestDist = float.MaxValue;
            foreach (var p in MobileParty.All)
            {
                if (p == null || !p.IsLordParty || p.LeaderHero == null || p.Army == null) continue;
                if (!(p.MapFaction is Kingdom k) || k == owner || !owner.IsAtWarWith(k)) continue;
                float d = from.Distance(p.GetPosition2D);
                if (d < bestDist) { bestDist = d; best = k; }
            }
            return best ?? PrimaryEnemy(owner, RoundtableEngine.GetState(owner));
        }

        private static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k != null && k.StringId == id);
    }
}
