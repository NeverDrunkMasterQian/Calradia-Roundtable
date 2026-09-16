using System;
using System.Collections.Generic;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 决策模块（变更案 v1.3.0）——全 MOD 决策的**单一出口**。
    ///
    /// 由来：同一套"权重 → 与选项画像点积 → 取最优"的运算，此前散落在家族提案 / 国情倾向 /
    /// 族性诊断等多处各写一遍；而协防批准、荣誉判定则压根不走这套运算，各用一根裸线
    /// （`rel >= -20` / `Super > Ego`）。后果就是用户试玩反馈的「**国家行为没有区别**」：
    /// 所有 AI 君主共用同一条协防线，仁君与暴君在协防上表现完全一致。
    ///
    /// 三条不可让渡的约束（本类存在的意义就在于此）：
    ///   1. **纯函数、无状态**——有记忆的量（如国家精神）由调用方持有并作为参数传入；
    ///   2. **不持久化**——不触碰存档、不新增 key，读档可完全重算；
    ///   3. **不持设置、不反向依赖 MCM**——阈值与系数由调用方传入。
    /// 因此本类可脱离游戏 UI、存档与时序单独演进与验证。
    ///
    /// **边界（明确不做）**：只管"权重 → 选项打分"。**连续数值**（出价额、援兵数、游说价）
    /// 不在此列——那不是"选择"，需要另加一层"意愿 → 数量"映射，语义不同，勿混入。
    /// </summary>
    public static class DecisionModule
    {
        /// <summary>
        /// 中性基准 = 1/3：两个归一化权重（各分量之和为 1）点积的期望值，
        /// 即"决策者对该选项既无偏好也不反感"的基准线。
        /// **全 MOD 唯一定义处**——各处不得再写 `1f / 3f`，否则中性线一旦调整便四处漂移。
        /// </summary>
        public const float NeutralBase = 1f / 3f;

        /// <summary>
        /// 契合度打分：决策者权重与选项画像的归一化点积，落在 [0,1]，中性值为 <see cref="NeutralBase"/>。
        /// 这是"离散选择"与"二元判定"共用的打分原语。
        /// </summary>
        public static float Score(IndexWeights maker, IndexWeights option) => maker.Dot(option);

        /// <summary>
        /// 离散选择（argmax）：返回与决策者最契合的候选。
        ///
        /// **候选过滤由调用方负责**——那是业务规则（战后只守不攻、国家战略文化约束），
        /// 不是几何运算；塞进本类会让它长成"万能函数"（见变更案 §7.4）。
        ///
        /// <paramref name="bestScore"/> 初值与旧实现一致取 −1f（打分恒 ≥ 0，故首个候选必被选中），
        /// 以保证收拢后行为逐字不变；无候选时返回 <paramref name="fallback"/>。
        /// </summary>
        public static T PickBest<T>(
            IndexWeights maker,
            IEnumerable<T> candidates,
            Func<T, IndexWeights> profileOf,
            T fallback,
            out float bestScore)
        {
            T best = fallback;
            bestScore = -1f;
            if (candidates == null || profileOf == null) return best;

            foreach (var candidate in candidates)
            {
                float fit = Score(maker, profileOf(candidate));
                if (fit > bestScore)
                {
                    bestScore = fit;
                    best = candidate;
                }
            }

            return best;
        }
    }
}
