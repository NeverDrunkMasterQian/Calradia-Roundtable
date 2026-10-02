using System;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **派系正式表态的计票**（**2026-10-02 第 2 批**；案二 §八"君主也要看大贵族脸色"）。
    ///
    /// 先例是政体改革的 `ReformBlockReason`（反对派权重 &gt; 支持派 ⇒ 推不动）；本机制＝**该先例向立族动议的推广**，
    /// 不是新造 —— 权重口径也**完全一致**（派系成员家族影响力之和，已抽成 `RoundtableEngine.FactionInfluenceSum`）。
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

        // ── "照推的代价"（2026-10-02 用户拍板：强硬 2~3 ／ 中等 1~2 ／ 软弱 0~1）──────────────
        // 三档各取区间**中点**；区间由门禁 [M] 守（Min/Max ＝ 拍板的区间端点），改档位＝改这三行常量。
        // 语义：派系挡不住强硬君主的意志，但**反对派系的成员家族**会为此记不忠。

        /// <summary>强硬型君主（勇武＋算计 明显压过 荣誉＋仁慈）照推的代价：档位 2~3，取 2.5。</summary>
        public const float PushThroughDisloyaltyHard = 2.5f;

        /// <summary>中等画像照推的代价：档位 1~2，取 1.5。</summary>
        public const float PushThroughDisloyaltyModerate = 1.5f;

        /// <summary>软弱型君主（荣誉＋仁慈 明显压过 勇武＋算计）照推的代价：档位 0~1，取 0.5。</summary>
        public const float PushThroughDisloyaltySoft = 0.5f;

        /// <summary>分档的"不分胜负"带宽：两组权重之差不超过它 ⇒ 归**中等**（保守，不轻易给极端档）。</summary>
        public const float RulerTierBand = 0.1f;

        // ── **派系军事权重**（案二 §九 · 2026-10-03 补齐）────────────────────────────
        /// <summary>主战的派系（军事轴 &gt; 0）推动力 ×1.2。</summary>
        public const float MilStanceBoost = 1.2f;

        /// <summary>主和的派系（军事轴 &lt; 0）×0.8（拖后腿）。</summary>
        public const float MilStancePenalty = 0.8f;

        /// <summary>军事轴立场 ⇒ 倍率（中庸 0 ⇒ 1.0）。纯函数，可单测。</summary>
        public static float MilStanceFactor(int stanceMil)
            => stanceMil > 0 ? MilStanceBoost : (stanceMil < 0 ? MilStancePenalty : 1f);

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

        /// <summary>
        /// **"照推的代价"的档位**（2026-10-02 用户拍板）：强硬 2~3 ／ 中等 1~2 ／ 软弱 0~1。
        /// 判据只用四权重之差（带宽 <see cref="RulerTierBand"/> 内归中等）；与 <see cref="IsCautiousRuler"/> 同源，
        /// 但**多一档**（软弱）—— 因为"照推"只发生在强硬君主身上，而代价要按他有多硬给。
        /// </summary>
        public static float PushThroughDisloyalty(float valor, float calculating, float honor, float mercy)
        {
            float hard = valor + calculating;
            float soft = honor + mercy;

            if (hard - soft > RulerTierBand) return PushThroughDisloyaltyHard;
            if (soft - hard > RulerTierBand) return PushThroughDisloyaltySoft;
            return PushThroughDisloyaltyModerate;
        }
    }
}
