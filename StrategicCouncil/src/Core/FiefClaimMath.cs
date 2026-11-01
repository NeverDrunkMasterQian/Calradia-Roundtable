using System;
using System.Collections.Generic;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **战功待偿的纯计算**（**2026-11-01**）：不碰任何游戏对象，便于单测。
    ///
    /// 三件事：按战功归一化权重、按权重拆分红池、按份额算关系罚。
    /// ⚠️ 本类**不读存档、不写状态**；所有落账在 `FiefClaimLedger` / `StateManager`。
    /// </summary>
    public static class FiefClaimMath
    {
        /// <summary>
        /// 把一组战功值归一化成总计 <paramref name="pool"/> 的权重；非正值记 0。
        /// 全为 0（或空表）⇒ 返回全 0（调用方据此判定"无战功、不挂账"）。
        /// </summary>
        public static float[] Normalize(IReadOnlyList<float> values, float pool)
        {
            if (values == null || values.Count == 0) return new float[0];

            float sum = 0f;
            for (int i = 0; i < values.Count; i++)
                if (values[i] > 0f) sum += values[i];

            var result = new float[values.Count];
            if (sum <= 0f || pool <= 0f) return result;

            for (int i = 0; i < values.Count; i++)
                result[i] = values[i] > 0f ? pool * values[i] / sum : 0f;
            return result;
        }

        /// <summary>
        /// 把 <paramref name="pool"/> 第纳尔按权重拆成整数份额，**保证总和恰好等于 pool**：
        /// 先各自向下取整，余数全部给权重最大的一家（避免"分红池没发完"或"发超"）。
        /// </summary>
        public static int[] SplitPool(int pool, IReadOnlyList<float> weights)
        {
            if (weights == null || weights.Count == 0) return new int[0];

            var result = new int[weights.Count];
            if (pool <= 0) return result;

            float total = 0f;
            int maxIndex = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] > 0f) total += weights[i];
                if (weights[i] > weights[maxIndex]) maxIndex = i;
            }
            if (total <= 0f) return result;

            int allocated = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0f) continue;
                int share = (int)Math.Floor(pool * weights[i] / total);
                result[i] = share;
                allocated += share;
            }

            int remainder = pool - allocated;
            if (remainder > 0) result[maxIndex] += remainder;
            return result;
        }

        /// <summary>
        /// 关系罚：`max × share` 四舍五入；<paramref name="atLeastOne"/> 为真时最低 1
        /// （用于"与君主"——参战未得地至少要被记一笔），为假时可为 0（用于"与受封者"）。
        /// </summary>
        public static int RelationPenalty(float max, float share, bool atLeastOne = true)
        {
            if (max <= 0f || share <= 0f) return 0;
            int value = (int)Math.Round(max * share);
            if (atLeastOne && value < 1) value = 1;
            return Math.Max(0, value);
        }
    }
}
