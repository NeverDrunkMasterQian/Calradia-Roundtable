using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **恩典（赦 · 赏 · 夺）**（**2026-10-03 第 3 批** ·《王恩与皇室赐婚》§四 机制一）。
    ///
    /// 它解决的问题（草稿 §二）："**有威无恩**" —— 君主工具箱全是硬的（训示/褫夺/震慑），
    /// 唯一的"恩"是低频分封；君臣之间**没有恩典账**（私盟/派系对君主全锁）。
    ///
    /// 口径纪律：
    /// · 数值**全部取自草稿 §四**（无一处自创）；赏金关系收益用**线性**把草稿端点 [1000, 50000] 映到 [+1, +10]；
    /// · **不忠变动走 `StateManager` 的公开入口**（赦免＝`ReduceDisloyalty` 清零并留流水）；
    /// · 君恩账走 `FavorLedger.RecordRoyalFavor` / `RoyalFavorOf`（窗口 720 天，与第一案人情账**同构不同表**）；
    /// · **开关关闭 ⇒ 议事单不出现该项、动作直接返回 false**（关态逐字同旧）。
    /// </summary>
    public static class GraceEngine
    {
        // ── 数值（草稿 §四 原值）──────────────────────────────────────────────
        /// <summary>赦免影响力代价（草稿：150）。</summary>
        public const int PardonInfluenceCost = 150;

        /// <summary>赦免第纳尔代价：**每 1 点不忠 2000**（草稿原式）。</summary>
        public const int PardonGoldPerDisloyalty = 2000;

        /// <summary>赦免的关系收益（草稿：+10）。</summary>
        public const int PardonRelationGain = 10;

        /// <summary>赏金下限（草稿：自选 1000~50000；本屏先给固定档，档值落在此区间内）。</summary>
        public const int RewardGoldMin = 1000;

        /// <summary>赏金上限（同上）。</summary>
        public const int RewardGoldMax = 50000;

        /// <summary>赏金关系收益封顶（草稿：+10）。</summary>
        public const int RewardGoldRelationCap = 10;

        /// <summary>本屏给出的赏金档（都在草稿区间内；要更细的额度改成数字键盘即可）。</summary>
        public const int RewardGoldTier = 10000;

        /// <summary>赦免 / 赏金的君恩记账额度（草稿：各 +1）。</summary>
        public const float RoyalFavorPerGrace = 1f;

        /// <summary>`ReduceDisloyalty` 的流水键（本地化键名见 `Localizer`）。</summary>
        public const string PardonReasonKey = "violation_royal_pardon";

        /// <summary>开关是否允许恩典（关闭 ⇒ 入口不出现、动作不执行）。</summary>
        public static bool Enabled => Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true;

        /// <summary>某封臣当前不忠值（读 `state.ObedienceRecords`；无记录 ⇒ 0）。</summary>
        public static float DisloyaltyOf(KingdomState state, Clan clan)
        {
            if (state?.ObedienceRecords == null || clan == null) return 0f;
            var rec = state.ObedienceRecords.FirstOrDefault(r => r != null && r.ClanId == clan.StringId);
            return rec?.DisloyaltyScore ?? 0f;
        }

        /// <summary>赦免的金币代价（草稿原式：2000 × 不忠值）。</summary>
        public static int PardonGoldCost(float disloyalty) => (int)Math.Ceiling(Math.Max(0f, disloyalty) * PardonGoldPerDisloyalty);

        /// <summary>
        /// 赏金的关系收益：**线性**映射 [1000, 50000] → [+1, +10]（端点取自草稿，中段线性 —— 不自创曲线）。
        /// </summary>
        public static int RewardGoldRelation(int amount)
        {
            if (amount <= RewardGoldMin) return 1;
            if (amount >= RewardGoldMax) return RewardGoldRelationCap;
            int span = RewardGoldMax - RewardGoldMin;
            return 1 + (int)Math.Round((amount - RewardGoldMin) * (RewardGoldRelationCap - 1) / (double)span);
        }

        /// <summary>君恩（君主对某封臣的恩典账，窗口 720 天）。</summary>
        public static int RoyalFavorOf(KingdomState state, Clan clan)
            => state == null || clan == null ? 0 : FavorLedger.RoyalFavorOf(state.RoyalFavors, clan.StringId, RoundtableEngine.CurrentDay);

        // ── 可行性与执行 ────────────────────────────────────────────────────

        /// <summary>能否赦免：开关开 ＋ 不忠 &gt; 0 ＋ 君主付得起（影响力与第纳尔）。</summary>
        public static bool CanPardon(Kingdom kingdom, KingdomState state, Clan clan, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || clan == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (clan == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }

            float dis = DisloyaltyOf(state, clan);
            if (dis <= 0f) { reason = Localizer.Get("grace_reason_clean"); return false; }

            int gold = PardonGoldCost(dis);
            if (kingdom.RulingClan.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }
            if (kingdom.RulingClan.Influence < PardonInfluenceCost)
            { reason = Localizer.Get("grace_reason_influence", PardonInfluenceCost, (int)kingdom.RulingClan.Influence); return false; }
            if (kingdom.RulingClan.Leader.Gold < gold)
            { reason = Localizer.Get("grace_reason_gold", gold, kingdom.RulingClan.Leader.Gold); return false; }
            return true;
        }

        /// <summary>能否赏金：开关开 ＋ 君主付得起 ＋ 不是统治家族自己。</summary>
        public static bool CanRewardGold(Kingdom kingdom, Clan clan, int amount, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || clan == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (clan == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (kingdom.RulingClan.Leader == null || clan.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }
            if (kingdom.RulingClan.Leader.Gold < amount)
            { reason = Localizer.Get("grace_reason_gold", amount, kingdom.RulingClan.Leader.Gold); return false; }
            return true;
        }

        /// <summary>**赦免**：付影响力 ＋ 第纳尔 ⇒ 不忠清零（`ReduceDisloyalty` 留流水）＋ 关系 +10 ＋ 君恩 +1。</summary>
        public static bool Pardon(Kingdom kingdom, KingdomState state, Clan clan)
        {
            if (!CanPardon(kingdom, state, clan, out _)) return false;

            float dis = DisloyaltyOf(state, clan);
            int gold = PardonGoldCost(dis);
            var ruling = kingdom.RulingClan;

            ruling.Influence -= PardonInfluenceCost;
            ruling.Leader.ChangeHeroGold(-gold);

            // 唯一公开入口：一次减掉当前全部不忠 ⇒ 清零，并留下"谁赦了谁"的流水
            StateManager.ReduceDisloyalty(state, clan, dis, PardonReasonKey, null);

            ChangeRelationSafe(ruling.Leader, clan.Leader, PardonRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, clan.StringId, (int)RoyalFavorPerGrace, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[恩典] {ruling.Name} **赦免** {clan.Name}：不忠 {dis:F1} → 0"
                + $"｜代价 影响力 {PardonInfluenceCost}、{gold} 第纳尔｜关系 +{PardonRelationGain}｜君恩 +{RoyalFavorPerGrace:F0}");
            return true;
        }

        /// <summary>**赏金**：君主金库 → 族长；关系按金额线性上涨（封顶 +10）；君恩 +1。</summary>
        public static bool RewardGold(Kingdom kingdom, KingdomState state, Clan clan, int amount)
        {
            if (!CanRewardGold(kingdom, clan, amount, out _)) return false;

            var ruling = kingdom.RulingClan;
            int gain = RewardGoldRelation(amount);

            ruling.Leader.ChangeHeroGold(-amount);
            clan.Leader.ChangeHeroGold(amount);

            ChangeRelationSafe(ruling.Leader, clan.Leader, gain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, clan.StringId, (int)RoyalFavorPerGrace, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[恩典] {ruling.Name} **赏赐** {clan.Name} {amount} 第纳尔"
                + $"｜关系 +{gain}（封顶 +{RewardGoldRelationCap}）｜君恩 +{RoyalFavorPerGrace:F0}"
                + $"｜该家君恩累计 {RoyalFavorOf(state, clan)}");
            return true;
        }

        // ── 褫夺（罚）────────────────────────────────────────────────────────
        // **这一档在案里是定好的**（草稿 §三 表行 1：恩典三选项＝赦免/赏赐/褫夺；§四 给了「褫夺·封地」整行数值），
        // 2026-10-03 我误把"载体没实现"当成"档位没定"、把褫夺从菜单里删了 ⇒ 已恢复。
        //
        // 草稿 §四 只给了**封地**那一行（不忠 ≥5｜关系 −20｜不忠 +3 记恨｜君恩 −2）；**资金档沿用同一罚则**
        // （§三 的 Amount 注释只写"罚金/装备夺 −1"，未给前提与幅度）—— 此处是**借用口径**，已在 CHANGELOG 登记，
        // 等你补一行（或草稿更新）即可换成独立数值。

        /// <summary>褫夺的前置：目标家不忠 ≥ 此值（草稿「褫夺·封地」行）。</summary>
        public const float SeizeMinDisloyalty = 5f;

        /// <summary>褫夺的关系代价（草稿同行 −20）。</summary>
        public const int SeizeRelationPenalty = 20;

        /// <summary>褫夺的记恨：目标家不忠 +3（唯一入口 `AddDisloyalty`）。</summary>
        public const float SeizeDisloyaltyGain = 3f;

        /// <summary>褫夺的君恩额度：−2（草稿同行 −2）。</summary>
        public const int SeizeRoyalFavorMagnitude = 2;

        /// <summary>`AddDisloyalty` 的流水键（草稿指定 `violation_royal_forfeiture`）。</summary>
        public const string SeizeReasonKey = "violation_royal_forfeiture";

        /// <summary>罚金的额度档（与赏金同域，取 1000~50000 内的小/中/大 ⇒ 每屏恒三选项）。</summary>
        public static readonly int[] SeizeGoldTiers = { 1000, 10000, 50000 };

        /// <summary>能否褫夺资金：开关开 ＋ 非统治家族 ＋ **不忠 ≥ 5** ＋ 该家拿得出这笔钱。</summary>
        public static bool CanSeizeGold(Kingdom kingdom, KingdomState state, Clan clan, int amount, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || clan == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (clan == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (kingdom.RulingClan.Leader == null || clan.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }

            float dis = DisloyaltyOf(state, clan);
            if (dis < SeizeMinDisloyalty)
            {
                reason = Localizer.Pick($"不忠 {dis:F1} < {SeizeMinDisloyalty:F0}：罚要立得住，先看他是否已离心",
                                        $"Disloyalty {dis:F1} < {SeizeMinDisloyalty:F0}: not enough to justify a seizure");
                return false;
            }
            if (clan.Leader.Gold < amount)
            {
                reason = Localizer.Pick($"他家拿不出 {amount} 第纳尔（现有 {clan.Leader.Gold}）",
                                        $"That house cannot pay {amount} denars (has {clan.Leader.Gold})");
                return false;
            }
            return true;
        }

        /// <summary>**褫夺·资金**：君主收没这笔钱 ⇒ 关系 −20、目标不忠 +3（记恨）、君恩 −2。</summary>
        public static bool SeizeGold(Kingdom kingdom, KingdomState state, Clan clan, int amount)
        {
            if (!CanSeizeGold(kingdom, state, clan, amount, out _)) return false;

            var ruling = kingdom.RulingClan;
            clan.Leader.ChangeHeroGold(-amount);
            ruling.Leader.ChangeHeroGold(amount);

            ChangeRelationSafe(ruling.Leader, clan.Leader, -SeizeRelationPenalty);
            StateManager.AddDisloyalty(state, clan.StringId, SeizeDisloyaltyGain, SeizeReasonKey);

            bool booked = FavorLedger.RecordRoyalFavor(state.RoyalFavors, clan.StringId, -SeizeRoyalFavorMagnitude, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[恩典] {ruling.Name} **褫夺** {clan.Name} {amount} 第纳尔"
                + $"｜关系 -{SeizeRelationPenalty}｜不忠 +{SeizeDisloyaltyGain:F1}（记恨）｜君恩 -{SeizeRoyalFavorMagnitude}"
                + (booked ? "" : "（账本拒收负值 ⇒ 君恩变动未入账，已留痕）"));
            return true;
        }

        /// <summary>关系变更统一走原生流程并容错（与玩家撕约处同一做法：失败不影响恩典本身）。</summary>
        private static void ChangeRelationSafe(Hero a, Hero b, int delta)
        {
            if (a == null || b == null || a == b) return;
            try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a, b, delta); }
            catch { /* 关系调整失败不影响恩典结算 */ }
        }
    }
}
