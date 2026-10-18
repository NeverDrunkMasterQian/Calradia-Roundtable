using System;
using CalradiaRoundtable.Models;                 // KingdomState（战损累计字段）

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **战争疲劳 · 战损比倍率**（**2026-10-18 用户口径**）。
    ///
    /// 用户原话："**我方和对方战损比 1:3，于情于理战争疲劳都不应该有加权，只有时间积累；
    /// 如果是 3:1，那么战争疲劳的积累就应该极快**"。
    ///
    /// 比例定义：`SelfCasualtyStrength / FoeCasualtyStrength`（**我方损失 / 对方损失**）
    ///   · **≤ 1/3** ⇒ **1×**（不加权，只按时间累积）；
    ///   · **= 3**   ⇒ **`MultiplierCap`×**（默认 10，极快）；
    ///   · 中间线性插值。
    ///
    /// ⚠️ **只算比例，绝对值不参与** —— 小国打出 3:1 与大国的 3:1 同权
    ///    （用户口径："只算比例做加权"）。
    /// ⚠️ 数据来源 `WarMeritTracker.AccumulateCasualties`（据点战与野战都累计；
    ///    野战伤亡是大头，只记据点战会让比例严重失真）。
    /// ⚠️ 旧档没有累计值 ⇒ 返回 1×（行为与改前完全一致，属平滑）。
    /// </summary>
    internal static class WarFatigueMath
    {
        /// <summary>我方 3:1 吃亏时的倍率上限。10× 意味着"打生打死时疲劳十天顶一百天"。</summary>
        private const float MultiplierCap = 10f;

        /// <summary>不加权的分界：我方损失 ≤ 对方 1/3 时视为"打得划算"。</summary>
        private const float NoPenaltyRatio = 1f / 3f;

        /// <summary>倍率拉满的分界：我方损失 ≥ 对方 3 倍。</summary>
        private const float MaxRatio = 3f;

        public static float Multiplier(KingdomState state)
        {
            if (state == null) return 1f;

            float self = state.SelfCasualtyStrength;
            float foe = state.FoeCasualtyStrength;

            // 没数据 / 分母太小（防止早期一场小仗就爆表）⇒ 不加权。
            if (self <= 0f || foe <= 1f) return 1f;

            float ratio = self / foe;
            if (ratio <= NoPenaltyRatio) return 1f;                          // 我方 1 : 对方 3 ⇒ 不加权

            float t = (ratio - NoPenaltyRatio) / (MaxRatio - NoPenaltyRatio); // 1:3 ⇒ 0；3:1 ⇒ 1
            if (t > 1f) t = 1f;
            return 1f + t * (MultiplierCap - 1f);
        }
    }
}
