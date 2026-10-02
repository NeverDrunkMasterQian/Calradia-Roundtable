namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **君恩的两个消费点**（案一《王恩与皇室赐婚》§五）—— **纯函数**，可单测。
    ///
    /// 账本本身在 `FavorLedger`（720 天窗口）；本层只回答"**这份君恩怎么影响别人的行为**"：
    /// ① **投票支持度** ×(1 ＋ 君恩×2%)（负君恩 ⇒ 反向，结怨者反对君主动议更狠）；
    /// ② **派系表态豁免**：君恩 ≥ 2 的派系成员**不随本派反对**君主受理的动议（"吃人嘴短"——
    ///    个人恩典压过阵营立场，与"私盟 > 派系"同构：**君恩 > 派系**）。
    /// </summary>
    public static class RoyalFavorLayer
    {
        /// <summary>每 1 点君恩对支持度的加权（2%）。</summary>
        public const float SupportPerFavor = 0.02f;

        /// <summary>派系表态豁免的门槛（君恩 ≥ 此值 ⇒ 该成员不随本派反对）。</summary>
        public const int FactionExemptFavor = 2;

        /// <summary>支持度系数：×(1 ＋ 君恩×2%)（不设上下限 —— 案一只给了线性式）。</summary>
        public static float SupportMultiplier(int favor) => 1f + SupportPerFavor * favor;

        /// <summary>该成员是否享有"不随本派反对"的豁免（君恩 ≥ 2）。</summary>
        public static bool IsExempt(int favor) => favor >= FactionExemptFavor;

        /// <summary>
        /// 表态修正：**反对（−1 方向的票）且享有豁免 ⇒ 记作弃权（0）**；其余原样。
        /// `stance` 用纯计票的口径（+1 支持 / −1 反对 / 0 弃权），`opposesRuler` 由调用方按 direction 判好。
        /// </summary>
        public static int StanceWithGrace(int stance, int favor, bool opposesRuler)
            => opposesRuler && stance != 0 && IsExempt(favor) ? 0 : stance;
    }
}
