using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;   // ChangeClanInfluenceAction：扣影响力
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 决议代价模型（变更案 §3「用钱替代影响力」）。
    ///
    /// 取代旧的「起手 100 + 反对派影响力之和 × 对冲比例」动态模型，改为**按档位固定值**：
    ///   建设 / 防御 0、骚扰 30、袭击 50、远征 80、大远征 150；
    ///   其中远征可将 50%、大远征可将 100% 的影响力改用第纳尔支付
    ///   （兑换率 MCM 可调，默认 1000 第纳尔 = 1 影响力；骚扰与袭击不可替代）。
    ///
    /// 单一数据源（代码规范 §六）：档位→影响力、档位→可替代比例、兑换率、AI 是否用钱，
    /// 全部集中在此；界面（RoundtableUI）与 AI 共用同一份，杜绝"界面说可替代、实际不可替代"。
    ///
    /// 扣费注意：Clan.Gold 与 Town.Gold 均为只读，扣第纳尔必须走 Hero.ChangeHeroGold
    /// （见 StateManager 注释），本类只负责**算**，不负责扣。
    /// </summary>
    public static class ResolutionCost
    {
        public const int CostHarass = 30;
        public const int CostRaid = 50;
        public const int CostExpedition = 80;
        public const int CostGreatExpedition = 150;

        /// <summary>档位固定影响力消耗（建设/防御为 0：内政与守土不额外收政治资本）。</summary>
        public static int InfluenceCostOf(MobilizationLevel level)
            => level switch
            {
                MobilizationLevel.Harass => CostHarass,
                MobilizationLevel.Raid => CostRaid,
                MobilizationLevel.Expedition => CostExpedition,
                MobilizationLevel.GreatExpedition => CostGreatExpedition,
                _ => 0,
            };

        /// <summary>可用第纳尔替代的比例（0＝不可替代）。</summary>
        public static float SubstituteRatioOf(MobilizationLevel level)
            => level switch
            {
                MobilizationLevel.Expedition => 0.5f,
                MobilizationLevel.GreatExpedition => 1.0f,
                _ => 0f,
            };

        /// <summary>
        /// 该档位的**基础**影响力代价：未经替代，含 MCM「提案影响力强度」与体量系数。
        /// 单独暴露是因为替代支付要让玩家在这个基数上自选替代多少。
        /// </summary>
        /// <summary>
        /// 政体对提案代价的乘子（2026-09-11 政体更新）。
        ///
        /// 由 KingdomState 反查王国，避免给三个代价入口都加参数（调用点遍布 UI 与引擎）。
        /// 语义：**专制提案最便宜**（君主一句话，×0.85）、**寡头最贵**（要买通各方，×1.15）。
        /// </summary>
        private static float GovernmentCostScale(KingdomState state)
        {
            var kingdom = DraftGenerator.FindKingdom(state?.KingdomId);
            return kingdom == null ? 1f : RoundtableEngine.GetGovernment(kingdom).ProposalCostScale;
        }

        public static int BaseInfluenceCost(KingdomState state, Clan clan, MobilizationLevel level)
        {
            float scale = (RoundtableSettings.Instance?.InfluenceCostScale ?? 100) / 100f;
            return (int)Math.Round(InfluenceCostOf(level) * scale * ClanWeightScale(clan)
                                   * DivergenceMultiplier(state, level) * GovernmentCostScale(state));
        }

        /// <summary>
        /// 该档位最多可用第纳尔替代多少点影响力（变更案 §6.1 替代支付输入框的上限）。
        ///
        /// 2026-09-11 审核修正：**必须尊重 MCM「允许用钱替代影响力」开关**。
        /// 此前该开关只被 `CalculateFinalCost` / `CalculateAICost`（AI 与预览路径）读取，
        /// 而玩家的替代支付入口（`RoundtableUI` 以本方法 > 0 为判据）完全不看它——
        /// 后果是关掉开关后玩家仍能花第纳尔替代，**开关对玩家失效**（半接线）。
        /// 现从本方法统一拦截，玩家与 AI 口径一致（`ApplySubstitute` 亦经由本方法，自动跟随）。
        /// </summary>
        public static int MaxSubstituteInfluence(KingdomState state, Clan clan, MobilizationLevel level)
        {
            if (RoundtableSettings.Instance?.GoldSubstituteEnabled == false) return 0;
            return (int)(BaseInfluenceCost(state, clan, level) * SubstituteRatioOf(level));
        }

        /// <summary>按自选的替代点数重新计算最终代价（替代支付输入框确认后调用）。</summary>
        public static void ApplySubstitute(KingdomState state, Clan clan, MobilizationLevel level,
            int substituted, int lobbyGold, out int influence, out int gold)
        {
            int max = MaxSubstituteInfluence(state, clan, level);
            substituted = Math.Max(0, Math.Min(max, substituted));

            int perInfluence = RoundtableSettings.Instance?.GoldPerInfluence ?? 1000;
            influence = BaseInfluenceCost(state, clan, level) - substituted;
            gold = substituted * perInfluence + lobbyGold;
        }

        /// <summary>体量系数的封顶：再大的家族也不至于被一次提案直接封死。</summary>
        private const float WeightScaleMax = 6f;

        /// <summary>体量系数中"每点影响力"的权重（400 点影响力 ≈ +1 倍）。</summary>
        private const int WeightInfluenceDivisor = 400;

        /// <summary>体量系数中"每处封地"的权重。</summary>
        private const float WeightPerFief = 0.15f;

        /// <summary>
        /// 提案代价的**家族体量系数**（用户 2026-09-08 选定 B 方案：代价随家族体量放大）。
        ///
        /// 存在理由：按档位的固定值（骚扰 30）对影响力 1000+ 的 AI 大族只是零头，
        /// 而每日自然增长（实测约 +26/天）就能抵消——于是"政治/财政出口"对 AI 完全不成立，
        /// AI 家族影响力长期停在 1300 上下、提案照提不误，看起来就像"空挂"。
        ///
        /// 放大之后，大族推动一次决议要真出血：影响力下降，其在加权投票中的话语权
        /// （`DraftGenerator.RecalculatePassedScore` 以影响力为权重）同步下降，
        /// 形成"穷兵黩武 → 政治资本流失 → 更难推动决议"的负反馈。
        ///
        /// 系数 = 1 +（影响力/400 + 封地数 × 0.15）× MCM 强度，封顶 6 倍。
        /// MCM「家族体量影响」设 0 即退回固定值，方便回退与对比。
        /// </summary>
        public static float ClanWeightScale(Clan clan)
        {
            if (clan == null) return 1f;

            float strength = (RoundtableSettings.Instance?.ClanWeightCostScale ?? 100) / 100f;
            if (strength <= 0f) return 1f;

            int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
            float raw = (Math.Max(0f, clan.Influence) / WeightInfluenceDivisor) + fiefs * WeightPerFief;
            return Math.Min(WeightScaleMax, 1f + raw * strength);
        }

        /// <summary>国情契合度的中性基准：两个归一化向量点积的期望约为 1/3（见 DraftGenerator.NationalAlignment）。</summary>
        private const float NeutralFit = DecisionModule.NeutralBase;

        /// <summary>
        /// 逆势提案的代价强度：契合度每偏离中性 0.1，乘子就变动 0.1×此值。
        /// 取 4：明显逆势（契合 0.20）约 ×1.5；最逆势（0.15）约 ×1.7。
        /// </summary>
        private const float DivergenceStrength = 4f;

        /// <summary>代价乘子上下限：顺势最低半价，逆势最高三倍（再极端也留一线余地）。</summary>
        private const float MinCostMultiplier = 0.5f;
        private const float MaxCostMultiplier = 3f;

        /// <summary>
        /// 国家精神对偏离度信号的**放大**系数：精神归零时放大到 2 倍，精神满值(100)不放大。
        /// 疲惫的国度更承受不起折腾——逆势加价更狠，顺势折扣也更明显。
        /// </summary>
        private const float SpiritAmplify = 1f;

        /// <summary>
        /// 「与国情／国家精神的契合度」代价乘子（2026-09-10 用户定策）。
        ///
        /// 设计：决议不该只按档位收固定价——**逆着国情硬推就该更贵，顺势而为就该便宜**。
        ///   · 契合度低于中性（逆势）→ 乘子 > 1，加价；
        ///   · 契合度高于中性（顺势）→ 乘子 < 1，打折（最低半价）；
        ///   · **国家精神越低，这个信号放得越大**（疲惫的国度更折腾不起）。
        ///
        /// 这让此前"只靠侵蚀三角指数间接起作用、玩家毫无感知"的国民度有了**直接后果**：
        /// 厌战高、精神低落时，远征／大远征会贵到 AI 与玩家都很难提起。
        /// 与 B2（国情参与定档：不合国情支持度低）形成"支持度低 + 更贵"的双重阻力。
        ///
        /// MCM「逆势提案代价」设 0 即完全关闭本机制（乘子恒为 1），便于回退与对比。
        /// </summary>
        public static float DivergenceMultiplier(KingdomState state, MobilizationLevel level)
        {
            if (state == null) return 1f;

            float strength = (RoundtableSettings.Instance?.DivergenceCostScale ?? 100) / 100f;
            if (strength <= 0f) return 1f;   // 旋钮归零＝关闭

            float fit = DraftGenerator.NationalAlignment(state, level);
            float divergence = NeutralFit - fit;                     // 正＝逆势，负＝顺势

            // 国家精神低落 → 偏离度的信号整体放大（顺势的折扣同样随之更明显）
            float spiritRatio = state.NationalSpirit / 100f;
            if (spiritRatio < 0f) spiritRatio = 0f;
            else if (spiritRatio > 1f) spiritRatio = 1f;
            float amplify = 1f + (1f - spiritRatio) * SpiritAmplify;

            float m = 1f + divergence * DivergenceStrength * amplify * strength;
            if (m < MinCostMultiplier) return MinCostMultiplier;
            if (m > MaxCostMultiplier) return MaxCostMultiplier;
            return m;
        }

        /// <summary>
        /// 计算最终消耗。MCM「提案影响力强度」整体缩放，「影响力兑金比率」决定替代单价，
        /// 再乘 <see cref="ClanWeightScale"/> 的家族体量系数（B 方案）。
        /// </summary>
        public static void CalculateFinalCost(KingdomState state, Clan clan, MobilizationLevel level,
            out int influence, out int gold)
        {
            var s = RoundtableSettings.Instance;
            float scale = (s?.InfluenceCostScale ?? 100) / 100f;
            bool allowGold = s?.GoldSubstituteEnabled ?? true;
            int perInfluence = s?.GoldPerInfluence ?? 1000;

            int total = (int)Math.Round(InfluenceCostOf(level) * scale * ClanWeightScale(clan)
                                        * DivergenceMultiplier(state, level) * GovernmentCostScale(state));
            gold = 0;
            if (allowGold && total > 0)
            {
                int substituteInfluence = (int)(total * SubstituteRatioOf(level));
                gold = substituteInfluence * perInfluence;
                total -= substituteInfluence;
            }
            influence = total;
        }

        /// <summary>
        /// AI 是否用钱替代（变更案 §3.4）：富族优先用钱，穷族不用。
        /// 只读 Clan.Gold（Clan.Gold 只读，不可写）。
        /// </summary>
        public static bool ShouldAISubstituteWithGold(Clan clan, int influenceCost)
        {
            if (clan == null || influenceCost <= 0) return false;
            int wealth = clan.Gold;
            if (wealth > 200000) return true;                        // 富族：优先用钱
            if (wealth > 50000 && influenceCost > 50) return true;   // 中产：大额才用
            return false;                                            // 穷族：不用
        }

        /// <summary>
        /// AI 提案的代价（变更案 §3.4）：与玩家共用同一张档位价目表，
        /// 差别只在"是否用钱替代"由 AI 自身财力决定——富族掏钱、穷族掏影响力；
        /// 玩家则是无条件按档位比例替代（界面已明示，可预期）。
        ///
        /// 存在理由：此前 <see cref="ShouldAISubstituteWithGold"/> 全仓零调用（死代码），
        /// AI 提案分文未付，"大家族不再富可敌国"这个财政出口对 AI 完全不生效。
        /// 本方法是它的唯一调用点。
        /// </summary>
        public static void CalculateAICost(KingdomState state, Clan clan, MobilizationLevel level,
            out int influence, out int gold)
        {
            var s = RoundtableSettings.Instance;
            float scale = (s?.InfluenceCostScale ?? 100) / 100f;
            bool allowGold = s?.GoldSubstituteEnabled ?? true;
            int perInfluence = s?.GoldPerInfluence ?? 1000;

            // AI 与玩家共用同一份乘子：逆着国情硬推照样更贵，AI 才会因此收敛；
            // 政体系数同样共用，保证"寡头的提案就是比专制贵"对双方一致。
            int total = (int)Math.Round(InfluenceCostOf(level) * scale * ClanWeightScale(clan)
                                        * DivergenceMultiplier(state, level) * GovernmentCostScale(state));
            influence = total;
            gold = 0;

            if (allowGold && total > 0 && ShouldAISubstituteWithGold(clan, total))
            {
                int substituteInfluence = (int)(total * SubstituteRatioOf(level));
                int needed = substituteInfluence * perInfluence;

                // 付得起才用钱：ShouldAISubstituteWithGold 只看财富档位、不看这次要付多少，
                // 大远征 150000 对"中产"AI 也判 true，照付会把金币打成负数。
                // 付不起就退回全额付影响力——与穷族的处理一致，宁可耗政治资本也不让 AI 负债。
                if (needed <= (clan?.Gold ?? 0))
                {
                    gold = needed;
                    influence = total - substituteInfluence;
                }
            }
        }

        /// <summary>
        /// 是否付得起（影响力与第纳尔都须够）。
        ///
        /// 存在理由：代价必须是**约束**，而不是装饰。实测玩家仅 42636 第纳尔却"成功"提案了
        /// 需要 190000（大远征 150000 + 游说 40000）的决议——因为扣费只会被 clamp 到 0，
        /// 提案照样生效，于是"用钱替代影响力"完全不构成门槛。
        /// 故在确认环节就拦截：付不起的提案推行不了。
        /// </summary>
        public static bool CanAfford(Clan clan, int influence, int gold)
        {
            if (clan == null) return false;
            if (influence > 0 && clan.Influence < influence) return false;
            if (gold > 0 && (clan.Leader?.Gold ?? clan.Gold) < gold) return false;
            return true;
        }

        /// <summary>
        /// 实际扣除代价——**UI（玩家）与 Engine（AI）共用的唯一出口**，禁止在别处各写一份。
        /// 扣第纳尔必须走 <c>Hero.ChangeHeroGold</c>：<c>Clan.Gold</c> 只读，直接写会编译不过。
        ///
        /// 扣费前后都写日志（用 LogError 始终写入，不受「详细日志」开关控制）：
        /// "提案没有实际消耗"这类问题**只能靠余额前后对比**定位——
        /// 光看代价算式看不出引擎有没有真的扣（如影响力被 clamp 到 0、金币为负等）。
        /// </summary>
        public static void ApplyCost(Clan clan, int influence, int gold)
        {
            if (clan == null) return;

            float beforeInfluence = clan.Influence;
            int beforeGold = clan.Leader?.Gold ?? clan.Gold;

            // 一律**只扣付得起的那一半**，绝不要把余额打成负数。
            // 实测 Clan.Influence 被扣成 -95（引擎不会替我们 clamp），负值会污染原生逻辑；
            // 金币同理——凭空负债会让家族行为异常。扣不满算"无力支付"，而不是记账成负债。
            int actualInfluence = influence > 0
                ? (int)Math.Min(influence, Math.Max(0f, clan.Influence))
                : 0;
            if (actualInfluence > 0) ChangeClanInfluenceAction.Apply(clan, -actualInfluence);

            int actualGold = 0;
            if (gold > 0 && clan.Leader != null)
            {
                actualGold = Math.Min(gold, Math.Max(0, clan.Leader.Gold));
                if (actualGold > 0) clan.Leader.ChangeHeroGold(-actualGold);
            }

            float afterInfluence = clan.Influence;
            int afterGold = clan.Leader?.Gold ?? clan.Gold;
            bool shortPaid = actualInfluence < influence || actualGold < gold;

            RoundtableDiagnostics.LogError(
                $"[扣费] {clan.Name} 应扣 影响力 {influence} / 第纳尔 {gold}"
                + $" → 实扣 影响力 {beforeInfluence - afterInfluence:F0} / 第纳尔 {beforeGold - afterGold}"
                + $"（余 影响力 {afterInfluence:F0} / 第纳尔 {afterGold}）"
                + (shortPaid ? " ⚠ 余额不足，仅扣部分" : ""));
        }

        /// <summary>
        /// 游说拉票的单票第纳尔开销（变更案 §3，P3）：每拉一票消耗 <see cref="RoundtableSettings.LobbyInfluencePerVote"/> 点家族影响力，
        /// 该影响力 100% 可用第纳尔替代，单价＝「影响力兑金比率」，故默认 20 × 1000 ＝ 20000 第纳尔/票。
        /// 游说总是以第纳尔结算（即替代后的形式），与提案代价的"部分替代"区分开。
        /// </summary>
        public static int LobbyGoldCost(int clanCount)
        {
            if (clanCount <= 0) return 0;
            var s = RoundtableSettings.Instance;
            int perVote = s?.LobbyInfluencePerVote ?? 20;
            int perInfluence = s?.GoldPerInfluence ?? 1000;
            return perVote * clanCount * perInfluence;
        }

        /// <summary>
        /// **王室之票的游说费用倍率**（**2026-10-07 用户口径 · 第 2 步 b**）：
        /// 寡头下王室＝**首族**（"可以被游说的，**费用更高**"）⇒ 其票按本倍率计价，其余家族原价。
        /// ⚠️ 仅对**王室可被游说**的政体有意义（专制的王室根本不进游说名单）。
        /// </summary>
        public const float RoyalLobbyCostScale = 1.5f;

        /// <summary>
        /// **"强推"（硬过）的影响力倍率**（**2026-10-07 用户口径 · 第 3 步**）。
        ///
        /// 用户原话：*"允许硬过，但是要给足够高的条件要求，我的想法是**至少得翻倍影响力消耗**。"*
        /// 落成：付**本倍率 × 提案影响力** ⇒ **跳过裁定**，玩家档位**直接成为决议**
        /// （复用君主那条"提案即决议"的路，见 `RoundtableUI.FinalizeResolution` 的 `forcePass`）。
        /// ⚠️ **只对封臣有意义**（君主本就一言九鼎 ⇒ 不需要买）—— 界面给选项时**不要**给君主摆这一项。
        /// </summary>
        public const float ForcePassInfluenceScale = 2f;

        /// <summary>
        /// **游说费用（混合名单）**：<paramref name="clanCount"/> ＝总票数，<paramref name="royalCount"/> ＝其中
        /// **王室之票数**（通常 0 或 1）—— 王室按 <see cref="RoyalLobbyCostScale"/> 计价，其余原价。
        /// ⚠️ `LobbyGoldCost` 对票数**线性**（无批量折扣）⇒ 拆分计价与合并**逐字等价**；
        ///    且 <paramref name="royalCount"/> 为 0 时**直接走旧口径**（零回归）。
        /// </summary>
        public static int LobbyGoldCost(int clanCount, int royalCount)
        {
            if (clanCount <= 0) return 0;
            if (royalCount <= 0) return LobbyGoldCost(clanCount);
            if (royalCount > clanCount) royalCount = clanCount;
            return LobbyGoldCost(clanCount - royalCount)
                 + (int)Math.Round(LobbyGoldCost(royalCount) * RoyalLobbyCostScale);
        }

        /// <summary>代价的人类可读描述（界面与日志共用，避免两处各写一份）。</summary>
        public static string DescribeCost(int influence, int gold)
        {
            if (influence <= 0 && gold <= 0) return Localizer.Get("cost_none");
            if (influence > 0 && gold > 0) return Localizer.Get("cost_inf_gold", influence, gold);
            return gold > 0 ? Localizer.Get("cost_gold", gold) : Localizer.Get("cost_inf", influence);
        }
    }
}
