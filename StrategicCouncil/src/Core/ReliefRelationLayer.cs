namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **协防意愿的"关系层"**（**2026-10-02 第 1 批**；案二《私盟与派系玩法补全》§四）。
    ///
    /// 现况：驰援意愿 = **性格核** × **军事轴立场调制**（两层相乘，见 `DefenseRequestEngine`）。
    /// 本层是**第三层**：**请求方是谁**终于算数了 —— 救命之恩这种最重的人情，过去反而不认人情。
    ///
    /// 为什么把"布尔 → 倍率"的映射单列成**纯函数**：
    ///   · 它是**口径的唯一实现处**（案二 §十五"单一数据源"），协防与将来的其它调用点共用；
    ///   · 纯函数 ⇒ **能在游戏外单测**（`tests/CalradiaRoundtable.Tests`），不依赖 `Clan` / `Campaign`；
    ///   · 调用方（`DefenseRequestEngine`）只负责把游戏对象翻译成三个布尔，映射逻辑不重复。
    ///
    /// **优先级裁定（案二地基）**：**私盟 &gt; 派系** —— 盟约是定向承诺，派系立场是集体倾向。
    /// 故：有盟约者即使**同属敌对派系**也走盟约待遇（×1.5），不会落到"直拒"档。
    ///
    /// ⚠️ 倍率数值由门禁 `audit-tables` 的 **[M]** 守（单点定义 ＋ 值域 ＋ 大小顺序）。
    /// </summary>
    public static class ReliefRelationLayer
    {
        /// <summary>盟友驰援意愿倍率（案二 §四：盟约 ×1.5 —— **必须**与同派档拉开量级，防两级同质化）。</summary>
        public const float PactReliefBonus = 1.5f;

        /// <summary>同派系驰援意愿倍率（案二 §四：×1.2）。</summary>
        public const float SameFactionReliefBonus = 1.2f;

        /// <summary>盟友"本可出兵却拒绝"时的关系罚则（与既有 `DenyRelationPenalty` 同值，此处显式登记）。</summary>
        public const int AllyRefusalRelationPenalty = 10;

        /// <summary>同派系拒绝的轻关系罚则（案二 §十八-9：轻罚，且**不接凝聚力**）。</summary>
        public const int SameFactionRefusalRelationPenalty = 5;

        /// <summary>
        /// 驰援意愿的关系层倍率：**盟约 ×1.5 ＞ 同派 ×1.2 ＞ 无关 1.0 ＞ 敌对派系 0（直拒）**。
        /// 关态下调用方根本不会走到这里（开关关闭 ⇒ 恒 1.0，逐字保持旧行为）。
        /// </summary>
        public static float FactorFor(bool hasPact, bool sameFaction, bool hostileFactions)
        {
            if (hasPact) return PactReliefBonus;               // 私盟 > 派系：盟约优先
            if (sameFaction) return SameFactionReliefBonus;
            if (hostileFactions) return 0f;                    // 敌对派系 ⇒ 直拒
            return 1f;
        }

        /// <summary>是否"敌对派系直拒"（有盟约或同派者不算 —— 优先级裁定同 <see cref="FactorFor"/>）。</summary>
        public static bool IsDirectRefusal(bool hasPact, bool sameFaction, bool hostileFactions)
            => !hasPact && !sameFaction && hostileFactions;

        /// <summary>
        /// 拒绝协防的**关系罚则**（案二 §四 道义账分层）：
        /// 盟友 10 ／ 同派 5 ／ 敌对派系 **0（道义账全免）** ／ 无关 **null ＝ 沿用既有 <c>DenyRelationPenalty</c>**。
        /// 返回 null 是刻意的：不复制既有常量的值，避免"两处都写 10"将来各改一半。
        /// </summary>
        public static int? RefusalRelationPenalty(bool hasPact, bool sameFaction, bool hostileFactions)
        {
            if (hasPact) return AllyRefusalRelationPenalty;
            if (sameFaction) return SameFactionRefusalRelationPenalty;
            if (hostileFactions) return 0;
            return null;
        }
    }
}
