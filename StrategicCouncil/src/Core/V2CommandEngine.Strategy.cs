using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.HarmonyPatches;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 一批 · 战略层“兵力比定档”**（2026-11-30）：
    /// AI 提案档位 = 周快照兵力比（≥2 远征／≥1.3 袭击／≥0.75 骚扰／否则防御）＋ 性格 ±1。
    ///
    /// 明确边界（一批不做的）：历史账、大远征（只由历史账触发）、玩家君主/玩家家族。
    /// 开关关时本方法**不被调用**；调用点见 `DraftGenerator.GetClanProposal` 的尾部。
    /// </summary>
    public static class V2StrategicLayer
    {
        /// <summary>把 AI 家族的性格最优档替换为 v2 兵力比档；数据不足时原样返回。</summary>
        public static MobilizationLevel AdjustProposal(
            Kingdom kingdom, Clan clan, MobilizationLevel current)
        {
            if (!V2CommandSettings.Strategic) return current;
            if (kingdom == null || clan == null || clan == Clan.PlayerClan) return current;
            if (RoundtableEngine.IsPlayerRuler(kingdom)) return current;   // 玩家君主走原分支

            var state = RoundtableEngine.GetOrCreateState(kingdom);
            if (state?.WeeklyForceSnapshots == null || state.WeeklyForceSnapshots.Count == 0)
                return current;

            var res = state.CurrentResolution;
            Kingdom target = res?.TargetKingdom;
            if (target == null || !kingdom.IsAtWarWith(target))
            {
                var latest = state.WeeklyForceSnapshots
                    .Where(s => s != null && !string.IsNullOrEmpty(s.EnemyKingdomId))
                    .OrderByDescending(s => s.EnemyTroops)
                    .FirstOrDefault();
                target = FindKingdom(latest?.EnemyKingdomId);
            }
            if (target == null || !kingdom.IsAtWarWith(target)) return current;

            var snap = state.WeeklyForceSnapshots
                .Where(s => s != null && s.EnemyKingdomId == target.StringId)
                .OrderByDescending(s => s.SampleDay)
                .FirstOrDefault();
            if (snap == null) return current;

            float ratio = V2CommandMath.Ratio(snap.OwnTroops, snap.EnemyTroops);
            var baseLevel = V2CommandMath.LevelForRatio(ratio);

            // 业务过滤仍在调用方：本国战略文化不可选的档不得由 v2 越过（否则会被裁定静默丢弃）。
            var available = DraftGenerator.GetAvailableResolutions(kingdom);
            if (available == null) return current;

            // **二批：历史账**。敌意达阈值且门槛放行 ⇒ 大远征（唯一钥匙）；
            // 未达阈值但已结旧仇 ⇒ 跷跷板内 +1 档。
            float hatred = V2CommandSettings.HistoricalBias ? V2HistoricalBias.Hatred(kingdom, target) : 0f;
            int threshold = V2CommandSettings.GreatExpeditionHatredThreshold;
            if (V2CommandSettings.HistoricalBias
                && hatred >= threshold
                && available.Contains(MobilizationLevel.GreatExpedition)
                && GreatExpeditionGate.Allowed(kingdom, state))
            {
                RoundtableDiagnostics.LogError(
                    $"[V2·战略] {kingdom.Name}／{clan.Name}：对 {target.Name} 敌意 {hatred:F0} ≥ {threshold}"
                    + $" ⇒ 大远征（历史账唯一钥匙；覆盖原档 {DraftGenerator.NameOf(current)}）");
                return MobilizationLevel.GreatExpedition;
            }

            var p = RoundtableEngine.GetClanTraitProfile(clan);
            bool cautious = FactionVote.IsCautiousRuler(p.Valor, p.Calculating, p.Honor, p.Mercy);
            float push = FactionVote.PushThroughDisloyalty(p.Valor, p.Calculating, p.Honor, p.Mercy);
            int mod = 0;
            if (cautious) mod--;
            if (push >= FactionVote.PushThroughDisloyaltyHard) mod++;
            if (V2CommandSettings.HistoricalBias && hatred >= 50f && hatred < threshold) mod++;
            if (mod < -1) mod = -1;
            if (mod > 1) mod = 1;

            var level = V2CommandMath.ShiftLevel(baseLevel, mod);
            if (!available.Contains(level))
            {
                RoundtableDiagnostics.LogError(
                    $"[V2·战略] {kingdom.Name}／{clan.Name}：v2 档 {DraftGenerator.NameOf(level)} 不在本国可选档内 ⇒ 保留原档 {DraftGenerator.NameOf(current)}");
                return current;
            }

            // 2026-12-07：同一家族同一档位的一天一次（实测同一秒连刷 15+ 条）；档位变化则重新打印一条。
            PatchHelpers.LogOncePerDay(
                "v2_strategy:" + kingdom.StringId + "|" + clan.StringId + "|" + (int)level,
                $"[V2·战略] {kingdom.Name}／{clan.Name}：对 {target.Name} 兵力比 {ratio:F2}"
                + $"，基础档 {DraftGenerator.NameOf(baseLevel)}，性格修正 {mod:+#;-#;0}"
                + (V2CommandSettings.HistoricalBias ? $"，旧仇 {hatred:F0}" : "")
                + $" ⇒ {DraftGenerator.NameOf(level)}（覆盖原性格档 {DraftGenerator.NameOf(current)}）");
            return level;
        }

        private static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k != null && k.StringId == id);
    }
}
