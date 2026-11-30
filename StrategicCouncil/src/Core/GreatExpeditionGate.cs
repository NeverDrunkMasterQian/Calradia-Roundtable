using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 大远征**准入门槛**（用户 2026-09-24 定策：「把大远征独立化，给出几个硬性标准，达标了再大远征」，
    /// 并要求「国情倾向里也做一样的处理」）。
    ///
    /// ── 为什么独立化 ─────────────────────────────────────────────────────────────
    /// 大远征**不是**跷跷板上"更靠军事端的一格"，而是**非常态的总动员**：每日每块封地
    /// −60 繁荣 / −0.60 忠诚 / −0.70 治安（`StanceBalance`），且要等三年安全阀才强制重议。
    ///
    /// 实测（2026-09-24 `council_debug.log`，187 游戏日）：AI 曾把 **46.8%** 的天数挂在大远征上
    /// （西帝国 168/186 天、斯特吉亚 167/186），把全图繁荣压到下限带
    /// ——**代价因此在到底后"退化"**（繁荣不能再掉，惩罚形同消失），而中间档「远征」**0 天出现**。
    /// 故：**先过门槛，再谈倾向**。门槛不过 ⇒ 大远征不进候选、不作国情倾向、不可提交。
    ///
    /// ── 判定：2 项必须 ＋ 3 项择一 ─────────────────────────────────────────────
    /// 必须：① 在战（有交战敌国） ② 国力尚在（忠诚 ≥35 且 繁荣水位 ≥1000）
    /// 择一：① 多面受敌（敌国 ≥2） ② 敌军已入境（我方据点进入敌军军团威胁半径）
    ///       ③ 久战不下（当前决议已持续 ≥84 天＝一游戏年）
    ///
    /// 全部读**既有数据**（`kingdom` 与 `KingdomState`），**不新增任何存档字段**；
    /// 「忠诚」与 `[圆桌会议]` 诊断行同源（`RoundtableEngine.CalculateLoyaltyScore`），
    /// 「敌国数」也可从该行直接对拍——门槛是否达标**在日志里可验证**。
    /// </summary>
    public static class GreatExpeditionGate
    {
        /// <summary>国力红线·忠诚：低于此值先活下去，不倾国（原生在忠诚 ≤25 时已给繁荣惩罚）。</summary>
        public const float MinLoyalty = 35f;

        /// <summary>
        /// 国力红线·繁荣水位（**原生刻度均值**）：低于此值说明城市已被打空，
        /// 此时倾国只会把最后一点底子也烧掉（原生在繁荣 &lt;1500 时才给住房加成，1000 已属深贫困带）。
        /// </summary>
        public const float MinProsperity = 1000f;

        /// <summary>多面受敌的门槛：交战敌国数达到此值，才是"不得不倾国"的正当理由。</summary>
        public const int MultiEnemyThreshold = 2;

        /// <summary>久战不下的门槛（游戏日）：一游戏年＝84 天。</summary>
        public const int LongWarDays = 84;

        /// <summary>门槛是否达标。<paramref name="reason"/> 给出一句话原因，未达标时用于日志/界面。</summary>
        public static bool Allowed(Kingdom kingdom, KingdomState state, out string reason)
        {
            reason = null;
            if (kingdom == null)
            {
                reason = "无王国";
                return false;
            }

            // ── 必须 ①：在战，且有交战敌国 ────────────────────────────────────
            int enemies = CountEnemies(kingdom);
            if (enemies <= 0)
            {
                reason = "无交战敌国";
                return false;
            }

            // ── 必须 ②：国力尚在 ────────────────────────────────────────────
            float loyalty;
            float prosperity;
            try
            {
                loyalty = RoundtableEngine.CalculateLoyaltyScore(kingdom);
                prosperity = RoundtableEngine.AverageProsperity(kingdom);
            }
            catch
            {
                reason = "国力读数异常";
                return false;
            }

            if (loyalty < MinLoyalty)
            {
                reason = $"忠诚 {loyalty:F0} < {MinLoyalty:F0}（再总动员要散架）";
                return false;
            }
            if (prosperity < MinProsperity)
            {
                reason = $"繁荣 {prosperity:F0} < {MinProsperity:F0}（城市已打空，先恢复）";
                return false;
            }

            // ── **v2.0 二批（历史账）**：唯一钥匙改为对该敌国的敌意阈值 ────────────
            // 开关关 ⇒ 逐字走下面的旧“三项择一”。三条困境不再是独立理由，只作为历史账的增量源。
            if (V2CommandSettings.HistoricalBias)
            {
                var target = state?.CurrentResolution?.TargetKingdom;
                if (target == null || !kingdom.IsAtWarWith(target))
                    target = V2HistoricalBias.PrimaryEnemy(kingdom, state);
                if (target == null)
                {
                    reason = "无历史账目标";
                    return false;
                }

                float hatred = V2HistoricalBias.Hatred(kingdom, target);
                int threshold = V2CommandSettings.GreatExpeditionHatredThreshold;
                if (hatred >= threshold)
                    return true;

                reason = $"对 {target.Name} 敌意 {hatred:F0} < {threshold}（历史账未到国仇家恨）";
                return false;
            }

            // ── 择一：三个"不得不倾国"的正当理由（旧轨，历史账关时）──────────────
            if (enemies >= MultiEnemyThreshold) return true;

            if (HasEnemyOnHomeSoil(kingdom))
            {
                reason = null;   // 敌军入境同样达标，reason 留空表示"通过"
                return true;
            }

            int today = RoundtableEngine.CurrentDay;
            var res = state?.CurrentResolution;
            if (res != null && res.StartDay > 0 && today - res.StartDay >= LongWarDays)
            {
                return true;
            }

            reason = $"单一敌国且敌军未入境、战事未满 {LongWarDays} 天（先用远征，别倾国）";
            return false;
        }

        /// <summary>门槛是否达标（不要原因）。</summary>
        public static bool Allowed(Kingdom kingdom, KingdomState state) => Allowed(kingdom, state, out _);

        /// <summary>交战敌国数（自行遍历 `Kingdom.All`，不依赖任何 private 助手）。</summary>
        private static int CountEnemies(Kingdom kingdom)
        {
            int count = 0;
            try
            {
                foreach (var other in Kingdom.All)
                {
                    if (other == null || other == kingdom) continue;
                    if (kingdom.IsAtWarWith(other)) count++;
                }
            }
            catch { /* 战局半态：按已数到的算 */ }
            return count;
        }

        /// <summary>
        /// 敌军是否已踏上我方国土：任一我方据点进入敌军**军团**的威胁半径内。
        /// 复用 <see cref="DefenseRequestEngine.IsSettlementThreatened"/>——与协防请求**同一口径**
        /// （ThreatRadius = 35，只认军团 Army），避免"协防说被压境、门槛说没被压境"。
        /// </summary>
        private static bool HasEnemyOnHomeSoil(Kingdom kingdom)
        {
            var fiefs = kingdom?.Fiefs;
            if (fiefs == null) return false;
            foreach (var fief in fiefs)
            {
                if (fief == null) continue;
                try
                {
                    Settlement settlement = fief.Settlement;
                    if (settlement == null) continue;
                    if (DefenseRequestEngine.IsSettlementThreatened(settlement, kingdom)) return true;
                }
                catch { /* 单据点异常不影响其余 */ }
            }
            return false;
        }

        /// <summary>一句话门槛摘要（写进 `[圆桌会议]` 诊断行，便于逐条对拍）。</summary>
        public static string Describe(Kingdom kingdom, KingdomState state)
        {
            if (Allowed(kingdom, state, out string reason)) return "达标";
            return "未达标（" + reason + "）";
        }
    }
}
