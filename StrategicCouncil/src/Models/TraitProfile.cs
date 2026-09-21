namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 五特质性格画像（变更案 v1.5.0）——**领主决策线的核心**。
    ///
    /// 与 <see cref="IndexWeights"/> 的分工（"双线走"由此落在**类型系统**上，而非靠注释约定）：
    ///   · <see cref="IndexWeights"/>  3 维（本我/自我/超我）—— **国情线**专用，原样保留、一字不改；
    ///   · TraitProfile                5 维（五特质）       —— **领主决策线**专用，即本类型。
    ///
    /// **为什么要另起类型**：旧画像把 Honor/Mercy/Generosity 三项**取平均**成一个"超我"，
    /// 于是三项只要**平均值相同**（无论怎么分布）投影结果**完全相同**——
    /// 这是**不可逆的信息丢失**，不同性格的家族在决策上**精确碰撞**（不是精度损失）。
    /// 五特质各自独立、不平均、不降维，区分度由此恢复。
    ///
    /// **与 IndexWeights 同构之处**（便于逐项对照）：归一化后分量之和为 1、点积落在 [0,1]、
    /// 以等权为中性线放大离差、越界夹回后再归一化。差别只有两点：中性值 1/5、维度 5。
    /// </summary>
    public struct TraitProfile
    {
        /// <summary>
        /// 中性基准 = 1/5：五项等权时，两个归一化画像点积的期望值。
        /// 本常量是 5 维中性线的**唯一来源**（<see cref="Core.DecisionModule.TraitNeutralBase"/> 引用此处），
        /// 各处不得再写 `1f / 5f`。
        /// </summary>
        public const float Neutral = 1f / 5f;

        public float Valor { get; }
        public float Calculating { get; }
        public float Honor { get; }
        public float Mercy { get; }
        public float Generosity { get; }

        public TraitProfile(float valor, float calculating, float honor, float mercy, float generosity)
        {
            Valor = valor;
            Calculating = calculating;
            Honor = honor;
            Mercy = mercy;
            Generosity = generosity;
        }

        /// <summary>归一化到和为 1；总和为 0（无数据）时退化为等权，避免除零与极端决策。</summary>
        public static TraitProfile Normalize(
            float valor, float calculating, float honor, float mercy, float generosity)
        {
            float sum = valor + calculating + honor + mercy + generosity;
            if (sum <= 0f) return new TraitProfile(Neutral, Neutral, Neutral, Neutral, Neutral);
            return new TraitProfile(valor / sum, calculating / sum, honor / sum, mercy / sum, generosity / sum);
        }

        /// <summary>
        /// 以等权 (1/5) 为中性**放大离差**——与 <see cref="IndexWeights.Spread"/> 同口径、同系数。
        ///
        /// 存在理由与旧画像完全相同：特质归一化后大多落在 0.4~0.6 的窄带，五项便都挤在
        /// (1/5,1/5,1/5,1/5,1/5) 附近，与**任何**草案画像的点积都 ≈ 1/5（全部打平），
        /// "契合度"这一项实际不参与区分。放大后差异才真正进入 argmax。
        /// </summary>
        public TraitProfile Spread(float factor)
        {
            if (factor <= 1f) return this;

            float v = Neutral + (Valor - Neutral) * factor;
            float c = Neutral + (Calculating - Neutral) * factor;
            float h = Neutral + (Honor - Neutral) * factor;
            float m = Neutral + (Mercy - Neutral) * factor;
            float g = Neutral + (Generosity - Neutral) * factor;

            // 放大后可能越界，夹回 [0,1] 再归一化，仍保持五项之和为 1
            if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
            if (c < 0f) c = 0f; else if (c > 1f) c = 1f;
            if (h < 0f) h = 0f; else if (h > 1f) h = 1f;
            if (m < 0f) m = 0f; else if (m > 1f) m = 1f;
            if (g < 0f) g = 0f; else if (g > 1f) g = 1f;

            return Normalize(v, c, h, m, g);
        }

        /// <summary>
        /// 点积：两组归一化画像的契合度。双方分量之和均为 1 且非负，故结果落在 [0,1]，
        /// 中性值为 <see cref="Neutral"/>。
        /// </summary>
        public float Dot(TraitProfile other)
            => Valor * other.Valor
             + Calculating * other.Calculating
             + Honor * other.Honor
             + Mercy * other.Mercy
             + Generosity * other.Generosity;

        public override string ToString()
            => $"(勇武 {Valor:F2} 算计 {Calculating:F2} 荣誉 {Honor:F2} 仁慈 {Mercy:F2} 慷慨 {Generosity:F2})";
    }
}
