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
        /// 中性基准 = 1/5：五维画像（<see cref="TraitProfile"/>）点积的期望值。
        ///
        /// 与 3 维的 <see cref="NeutralBase"/> **并列存在，不替换**——"双线走"下两条线各有自己的中性线：
        /// 国情线 3 维（1/3）、领主决策线 5 维（1/5）。混用会让判定系统性偏向一侧。
        /// 取值引用画像常量，保证**定义处唯一**；各处不得再写 `1f / 5f`。
        /// </summary>
        public const float TraitNeutralBase = TraitProfile.Neutral;

        /// <summary>
        /// 五维契合度 → 三维口径的**换算比** = (1/3) ÷ (1/5) = 5/3。
        ///
        /// 用途：把五维画像的契合度接回**沿用旧标定**的那些量纲（各家族支持度、政体通过阈值 8/12/20、
        /// 驰援意愿倍数等）。3 维点积中性为 1/3、5 维为 1/5，若不换算，整条支持度会整体缩水到 0.6 倍，
        /// 于是"通过阈值"被静默抬高、决议集体落选——那属于**未预期的副作用**，不是本变更要的差异化。
        ///
        /// 该换算只统一**尺度**：所有契合度同乘一个常数，argmax 与相对高低**完全不变**，区分度不受损。
        /// </summary>
        public const float TraitToSharedScale = NeutralBase / TraitNeutralBase;

        /// <summary>契合度打分（五维）：领主五特质画像与选项画像的归一化点积，中性值为 <see cref="TraitNeutralBase"/>。</summary>
        public static float Score(TraitProfile maker, TraitProfile option) => maker.Dot(option);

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

        /// <summary>
        /// 离散选择（argmax）的**五维重载**：领主五特质画像版本，语义与 3 维版完全一致，只是换了画像类型。
        ///
        /// 为何用重载而不改原签名：原 3 维版承载着 v1.3.0 轨的**逐行等价性**（那 7 个调用点必须一字不动），
        /// 改签名就失去了可对照的基准（变更案 §五"纯搬移可验证，改签名不是"）。
        /// </summary>
        public static T PickBest<T>(
            TraitProfile maker,
            IEnumerable<T> candidates,
            Func<T, TraitProfile> profileOf,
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
