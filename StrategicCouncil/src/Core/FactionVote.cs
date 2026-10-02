using System;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **派系正式表态的计票**（**2026-10-02 第 2 批**；案二 §八"君主也要看大贵族脸色"）。
    ///
    /// 先例是政体改革的 `ReformBlockReason`（反对派权重 &gt; 支持派 ⇒ 推不动）；本机制＝**该先例向立族动议的推广**，
    /// 不是新造 —— 权重口径也**完全一致**（派系成员家族影响力之和）。
    ///
    /// 为什么单列成**纯函数**：计票规则要能被穷举验证（空派系 / 中庸弃权 / 平票 / 严格多数 /
    /// 权重为 0 的派系不参与 / 方向取反），而"派系"本身是游戏对象 ⇒ 拆成
    /// **纯计票（本文件）＋ 游戏侧翻译（`RoundtableEngine.TallyFactionVote`）** 两层。
    ///
    /// 层级分工（案二 §八.3，防重复计票）：**派级表态作用于受理门槛（本文件）**；
    /// 家族级支持度（三遍 ＋ 成员态度）照旧作用于票面 —— **山头管门槛，人心管票面**，两套落点不叠加。
    /// </summary>
    public static class FactionVote
    {
        /// <summary>立族动议的"方向"：立族＝朝中权力稀释 ⇒ **分权派（`StancePol &gt; 0`）支持**、集权派反对。</summary>
        public const int ProDisintegration = 1;

        /// <summary>计票结果。<see cref="Blocked"/> 的语义是"反对派严格多于支持派"（平票**不拦**）。</summary>
        public struct Result
        {
            public float With;
            public float Against;
            public int Total;          // 参与计票的派数（中庸派计入，弃权）
            public int AgainstCount;   // 投反对的派数（用于播报措辞）

            public bool Blocked => Total > 0 && Against > With;
            public bool IsTie => Total > 0 && Against == With && Against > 0f;
        }

        /// <summary>
        /// 计票：`stances[i] × direction &gt; 0` ⇒ 支持；`&lt; 0` ⇒ 反对；`= 0`（中庸）⇒ 弃权但计入总派数。
        /// 权重 ≤ 0 的派系**直接跳过**（不存在"没有影响力的派能挡国策"）。
        /// </summary>
        public static Result Tally(int[] stances, float[] weights, int direction)
        {
            var r = new Result();
            if (stances == null || weights == null) return r;

            int n = Math.Min(stances.Length, weights.Length);
            for (int i = 0; i < n; i++)
            {
                float w = weights[i];
                if (w <= 0f) continue;

                r.Total++;
                int side = stances[i] * direction;
                if (side > 0) r.With += w;
                else if (side < 0) { r.Against += w; r.AgainstCount++; }
            }
            return r;
        }

        /// <summary>
        /// **AI 君主的分流**（案二 §八）：谨慎型（荣誉 ＋ 仁慈 主导）倾向搁置、强硬型（勇武 ＋ 算计 主导）照推。
        /// 输入取 `TraitProfile` 的四个权重 —— 这里只做**比较**，不引入新画像口径。
        /// </summary>
        public static bool IsCautiousRuler(float valor, float calculating, float honor, float mercy)
            => honor + mercy >= valor + calculating;
    }
}
