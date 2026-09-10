namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 三角权重三元组（本我 / 自我 / 超我），归一化后三项之和为 1。
    /// 它统一表示三种东西，使它们可以直接互相比较：
    ///   1. 国家当前指数归一化后的"国情权重"
    ///   2. 贵族性格权重（由特质推出）
    ///   3. 各战略草案的"理想画像"（什么样的国情适合这个战略）
    /// 三者同构后，"国家倾向哪个草案""贵族支持哪个草案"都归结为点积，逻辑统一。
    /// </summary>
    public struct IndexWeights
    {
        public float Id { get; }
        public float Ego { get; }
        public float Super { get; }

        public IndexWeights(float id, float ego, float super)
        {
            Id = id;
            Ego = ego;
            Super = super;
        }

        /// <summary>归一化到和为 1；总和为 0（无数据）时退化为等权，避免除零与极端决策。</summary>
        public static IndexWeights Normalize(float id, float ego, float super)
        {
            float sum = id + ego + super;
            if (sum <= 0f) return new IndexWeights(1f / 3f, 1f / 3f, 1f / 3f);
            return new IndexWeights(id / sum, ego / sum, super / sum);
        }

        /// <summary>
        /// 以等权 (1/3) 为中性**放大离差**：本我 / 自我 / 超我 的偏好差异被拉开 factor 倍。
        ///
        /// 存在理由（2026-09-10 实测）：特质等级归一化后大多落在 0.4~0.6 的窄带，
        /// 三元组便都挤在 (1/3,1/3,1/3) 附近——于是它与**任何**草案画像的点积都 ≈ 1/3（全部打平），
        /// "契合度"这一项实际不参与区分，打分退化成只看支持度，
        /// argmax 恒被最安全的建设夺走，超我主导的远征 / 大远征永远出不了头
        /// （表现：AI 从未提出过远征，大远征只有玩家提过一次）。
        /// 放大离差后（0.6 → 0.73，0.4 → 0.27），画像差异才真正进入 argmax。
        /// </summary>
        public IndexWeights Spread(float factor)
        {
            if (factor <= 1f) return this;

            float id = 1f / 3f + (Id - 1f / 3f) * factor;
            float ego = 1f / 3f + (Ego - 1f / 3f) * factor;
            float sup = 1f / 3f + (Super - 1f / 3f) * factor;

            // 放大后可能越界（如 0.9 → 1.2），夹回 [0,1] 再归一化，仍保持三项之和为 1
            if (id < 0f) id = 0f; else if (id > 1f) id = 1f;
            if (ego < 0f) ego = 0f; else if (ego > 1f) ego = 1f;
            if (sup < 0f) sup = 0f; else if (sup > 1f) sup = 1f;

            return Normalize(id, ego, sup);
        }

        /// <summary>
        /// 点积：衡量两组权重的契合度。由于双方都已归一化，结果落在 [0,1]。
        /// 用于"国情 vs 草案画像"的评分，以及"贵族性格 vs 草案画像"的偏好比对。
        /// </summary>
        public float Dot(IndexWeights other)
            => Id * other.Id + Ego * other.Ego + Super * other.Super;

        public override string ToString()
            => $"(本我 {Id:F2} 自我 {Ego:F2} 超我 {Super:F2})";
    }
}
