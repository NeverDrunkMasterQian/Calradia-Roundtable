namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **背盟污点**（**2026-10-02 第 5 批**；案二《私盟与派系玩法补全》§六"盟约的分量"）。
    ///
    /// 一句话：**盟期中主动撕毁要留痕，到期自然消散不留痕** —— 污点是"新增层"而不是"加重层"
    /// （撕毁时的关系代价维持既有 −10 不动）。
    ///
    /// 三处同源（案二 §六 硬要求）：**AI 候选闸门**（`TryFormPacts`）／**界面禁批**（`PlayerPactBlockReason`）／
    /// **执行前置拦截** —— 都调本文件的同一批纯函数，杜绝"界面拦住了、执行口没拦"这类双实现漂移。
    ///
    /// 为什么单列成纯函数：污点效果全是"计数 → 门槛/倍率"的映射（＋一条画像判据），
    /// 能在游戏外穷举；游戏侧只负责"把 `PactBetrayals` 表读成计数"。
    /// </summary>
    public static class PactTaint
    {
        /// <summary>污点窗口（天）：滚动 **720** 天（≈两个游戏年）——与 <see cref="FavorLedger.FavorWindowDays"/> **同窗**。</summary>
        public const int WindowDays = 720;

        /// <summary>污点者**被**请求缔盟时：**关系门槛 +15**（案二 §六 拍板口径）。</summary>
        public const int ThresholdBonus = 15;

        /// <summary>污点者**被**请求缔盟时：**费用 ×1.5**（同上）。</summary>
        public const float CostMultiplier = 1.5f;

        /// <summary>盟友**负账累计**（笔数）达到它 ⇒ 盟约自动破裂并记污点（案二 §四 表：负账 ≥2）。</summary>
        public const int DebtBreakThreshold = 2;

        /// <summary>
        /// AI **对称破盟**的门槛（案二 §六 明写"必须做，否则本机制就是玩家歧视条款"）：
        /// 与盟友**关系 &lt; 0** 且**持续 ≥ 本值**（天）⇒ AI 可主动撕约。
        ///
        /// ⚠️ **2026-10-06 全量审核 P2-8：近似改真实现** —— 原实现是"**盟龄 ≥30 天 ∧ 当前关系 &lt; 0**"的近似
        /// （语义略宽：不要求连续为负）。现由 `ClanPactRecord.NegativeSinceDay`（新增 6 号字段）逐日计数，
        /// 判据取**连续天数**；三参重载保留给旧调用点与单测（行为与旧口径一致）。老档读出 0 ⇒ **当日起算**，
        /// 即老档第一次读入时不会立刻触发关系型破盟（不会"读档即撕盟友"）。
        /// </summary>
        public const int AiBreakMinPactAgeDays = 30;

        /// <summary>是否带污点（窗口内的背盟记录条数 &gt; 0）。</summary>
        public static bool HasTaint(int betrayalCount) => betrayalCount > 0;

        /// <summary>污点者的缔盟关系门槛加价（无污点 ⇒ 0，**关态逐字同旧**）。</summary>
        public static int ThresholdBonusFor(int betrayalCount) => betrayalCount > 0 ? ThresholdBonus : 0;

        /// <summary>污点者的缔盟费用倍率（无污点 ⇒ 1.0）。</summary>
        public static float CostMultiplierFor(int betrayalCount) => betrayalCount > 0 ? CostMultiplier : 1f;

        /// <summary>
        /// **荣誉主导画像**（荣誉是五权重里的**最高档**）——这类家主**直接拒签**与污点者的盟约。
        /// 平局（并列最高）不算主导：判据要求**严格大于**其余四项，避免把中庸画像误判成名节之士。
        /// </summary>
        public static bool IsHonorDominant(float valor, float calculating, float honor, float mercy, float generosity)
            => honor > valor && honor > calculating && honor > mercy && honor > generosity;

        /// <summary>
        /// AI 是否应当主动撕约（对称破盟）：
        /// ① **负账触发**：`debtCount ≥ 2` ⇒ 立即破裂（案二 §四 表，**不看盟龄**）；
        /// ② **关系恶化**：`relation &lt; 0` 且**持续** ≥ 30 天 ⇒ 可撕（案二 §六；**2026-10-06 起为真实现**）。
        ///
        /// **持续天数**由 `ClanPactRecord.NegativeSinceDay` 每日维护（唯一维护点：`TryBreakPacts`）。
        /// 三参重载**保留**（单测与旧调用点）：等价于"负了多久 ＝ 盟龄"——用于"已知为负且盟龄够"的场景，
        /// 与旧口径**逐字一致**（审核前的实现就是拿盟龄当持续天数）。
        /// </summary>
        public static bool ShouldAiBreak(int pactAgeDays, float relation, int debtCount)
            => ShouldAiBreak(pactAgeDays, relation, debtCount, relation < 0f ? pactAgeDays : 0);

        /// <param name="negativeDays">关系**连续**为负的天数（0 ＝ 当前不为负）。</param>
        public static bool ShouldAiBreak(int pactAgeDays, float relation, int debtCount, int negativeDays)
        {
            if (debtCount >= DebtBreakThreshold) return true;
            return relation < 0f && negativeDays >= AiBreakMinPactAgeDays;
        }

        /// <summary>破裂的**原因串**（写日志/播报；两档与 <see cref="ShouldAiBreak"/> 一一对应）。</summary>
        public static string BreakReason(int pactAgeDays, float relation, int debtCount)
            => BreakReason(pactAgeDays, relation, debtCount, relation < 0f ? pactAgeDays : 0);

        /// <param name="negativeDays">关系**连续**为负的天数（0 ＝ 当前不为负）。</param>
        public static string BreakReason(int pactAgeDays, float relation, int debtCount, int negativeDays)
        {
            if (debtCount >= DebtBreakThreshold) return $"人情负账 {debtCount} 笔（≥{DebtBreakThreshold}）";
            if (relation < 0f && negativeDays >= AiBreakMinPactAgeDays)
                return $"关系 {relation:F0} < 0 且**持续** {negativeDays} 天（≥{AiBreakMinPactAgeDays}）";
            return null;
        }
    }
}
