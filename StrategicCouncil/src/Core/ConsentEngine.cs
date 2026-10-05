using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **否决权 · 统一裁决层**（**2026-10-04 立** · 见 `docs/design/变更案-2026-10-04-否决权.md`）。
    ///
    /// 存在理由（用户原话）："现在所有机制，都是玩家发起后 AI 只能被动接受，没有说不的权利……
    /// 这在这个 mod 的设计上是不符的。"
    /// ⇒ 凡"**A 单方面改变 B 的处境**"的动作，都必须先问一次 B：B 有权说不。
    /// **处分性动作**（踢出派系、收回封地、否决动议）**不走本层** —— 那是权柄，不是谈判（见变更案 §一.2）。
    ///
    /// 设计口径（**刻意与 `MatchWillingness` 同源**）：
    ///   · **加法式、可查规律**：每一项都写进留痕（`关系+8 实力-3 性格+11 同派+12 代价-12 ⇒ 16`），
    ///     玩家与我们的排查都**不用猜**（对照 `MatchWillingness` 的注释："不做概率判定 —— 免得玩家查不出规律"）。
    ///   · **性格用现成设施**：`RoundtableEngine.GetClanTraitProfile` 取画像，与**事由画像**做点积
    ///     （`TraitProfile.Dot`），再按"与中性线 1/5 的离差"缩放成整数分 —— 不新造性格体系。
    ///   · **硬闸与评分分开**：规则不允许（关系反目、对方无主、已满员等）**不进评分**，另行留痕，
    ///     免得"愿不愿意"与"能不能"混成一个数字。
    ///
    /// 玩家侧：本层只做 **AI 侧裁决**；受影响方是玩家时，由界面层弹自绘确认页（批次四），
    /// 裁决结果同样写 `[否决·…]` 留痕（口径一致：玩家点"婉拒"＝同一条婉拒路径）。
    /// </summary>
    public static class ConsentEngine
    {
        /// <summary>事由（决定"代价惩罚"与"性格画像"取哪一套）。</summary>
        public enum RequestKind
        {
            /// <summary>吸收某家族入派（派系·扩大）。</summary>
            Absorb = 0,
            /// <summary>征调某家族的部队出战（派系命令）。</summary>
            Mobilize = 1,
            /// <summary>缔结私盟。</summary>
            Pact = 2,
            /// <summary>赐婚（嫁女／撮合，家族层）。</summary>
            Marriage = 3,
            /// <summary>随某家族另立门户（立族随迁，成员本人层）。</summary>
            FoundClanFollow = 4,
            /// <summary>请求驰援（协防）。</summary>
            HelpDefense = 5,
            /// <summary>结派/入伙（与谁结派）。</summary>
            ForgeFaction = 6,
            /// <summary>**皇室吸纳**（专制独有：把封臣家的未婚男女吸进皇室；**婉拒代价极重** —— 见 §八）。</summary>
            RoyalIntake = 7,
        }

        // ── 权重（改数值前先读本类的"可查规律"口径：改一处，留痕里的分项会跟着变）──

        /// <summary>基础分：中性情形下的起点（**门槛为 0**：score ≥ 0 即答应）。</summary>
        public const int ConsentBase = 12;

        /// <summary>f(关系)：关系 ÷ 此值（关系 +50 ⇒ +10）。</summary>
        public const int ConsentRelationDivisor = 5;

        /// <summary>f 的绝对值上限（防"关系爆表 ⇒ 必成"）。</summary>
        public const int ConsentRelationCap = 20;

        /// <summary>g(实力)：对方比你**强** 1 档（`Clan.Tier`）就扣此值 —— **强者更敢说不**。</summary>
        public const int ConsentPowerStepTier = 3;

        /// <summary>g 的绝对值上限。</summary>
        public const int ConsentPowerCap = 12;

        /// <summary>h(性格)：画像点积与中性线之差 × 此系数（≈ ±12 的常见幅度）。</summary>
        public const float ConsentTraitScale = 120f;

        /// <summary>h 的绝对值上限。</summary>
        public const int ConsentTraitCap = 24;

        /// <summary>同派系加成（一条心的人好说话）。</summary>
        public const int ConsentSameFactionBonus = 10;

        /// <summary>有生效私盟加成。</summary>
        public const int ConsentSamePactBonus = 7;

        /// <summary>**关系硬闸**：低于此值直接婉拒（不进评分）——"反目者不谈"。</summary>
        public const int ConsentRelationHardFloor = -30;

        /// <summary>各事由的"代价惩罚"（答应要付出什么：出兵/出地/嫁人/承人情）。</summary>
        public static int CostOf(RequestKind kind)
        {
            switch (kind)
            {
                case RequestKind.HelpDefense: return 14;   // 出兵最贵（还要真空虚自己的城）
                case RequestKind.Mobilize: return 12;      // 征调同上（部队离防）
                case RequestKind.Marriage: return 8;       // 嫁人/娶亲（家族资源）
                case RequestKind.Absorb: return 6;         // 入派（立场被绑）
                case RequestKind.ForgeFaction: return 6;   // 结派（同上）
                case RequestKind.FoundClanFollow: return 6;// 背井离乡
                case RequestKind.Pact: return 4;           // 私下承诺（最轻）
                default: return 6;
            }
        }

        /// <summary>
        /// 事由画像（"做这件事需要什么品质"）——顺序同 <see cref="TraitProfile.Normalize"/>：(勇武, 算计, 荣誉, 仁慈, 慷慨)。
        /// 取值理由写在本类注释与变更案 §三：**按事由取子集**，不做一个"万能画像"。
        /// </summary>
        public static TraitProfile StanceOf(RequestKind kind)
        {
            switch (kind)
            {
                case RequestKind.HelpDefense:     // 勇武＋荣誉（与 `DefenseRequestEngine.DefenseStanceTrait` 同源口径）
                    return TraitProfile.Normalize(0.32f, 0.18f, 0.25f, 0.15f, 0.10f);
                case RequestKind.Mobilize:        // 想打、且算得清值不值
                    return TraitProfile.Normalize(0.40f, 0.30f, 0.15f, 0.05f, 0.10f);
                case RequestKind.Absorb:
                case RequestKind.ForgeFaction:    // 看利害与派系主张是否合意
                    return TraitProfile.Normalize(0.15f, 0.45f, 0.25f, 0.05f, 0.10f);
                case RequestKind.Pact:            // 算计＋慷慨（给出承诺）
                    return TraitProfile.Normalize(0.10f, 0.40f, 0.15f, 0.05f, 0.30f);
                case RequestKind.Marriage:        // 荣誉＋慷慨＋仁慈（体面与人）
                    return TraitProfile.Normalize(0.10f, 0.15f, 0.40f, 0.20f, 0.15f);
                case RequestKind.FoundClanFollow: // 胆气＋情义
                    return TraitProfile.Normalize(0.35f, 0.15f, 0.20f, 0.10f, 0.20f);
                default:
                    return TraitProfile.Normalize(0.2f, 0.2f, 0.2f, 0.2f, 0.2f);
            }
        }

        /// <summary>
        /// **私盟三轨各自的事由画像**（**2026-10-05 用户口径**：\"先看处境定'该结哪一轨'，再按性格筛'愿不愿意结'\"）——
        /// 与 <see cref="StanceOf"/> 的泛指 `RequestKind.Pact`（私下承诺：算计＋慷慨）并列，三条各有各的"做这件事需要什么品质"，**取数口径全部沿用既有那一份**（不另造尺度）：
        ///   · **军事**（互保）：**勇武＋荣誉** —— 与 `HelpDefense` 同源（敢战、重信义）；
        ///   · **经济**（角逐让位）：**算计＋慷慨** —— 与泛指 `Pact` 同源（算得清、给得出）；
        ///   · **政治**（议会背书）：**荣誉＋仁慈＋慷慨** —— 与 `Marriage` 同源（体面与人情）。
        /// </summary>
        public static TraitProfile StanceOfPactKind(int kind)
            => kind == PactKinds.Military
                ? TraitProfile.Normalize(0.32f, 0.18f, 0.25f, 0.15f, 0.10f)
                : kind == PactKinds.Economic
                    ? TraitProfile.Normalize(0.10f, 0.40f, 0.15f, 0.05f, 0.30f)
                    : TraitProfile.Normalize(0.10f, 0.15f, 0.40f, 0.20f, 0.15f);

        /// <summary>
        /// **该家族愿不愿意谈这一轨的私盟**（画像点积 ≥ <see cref="TraitProfile.Neutral"/> ⇒ 愿意）
        /// —— 口径与 <see cref="Ask"/> 里的 `fit` **同源**（同一 `Dot` 机制、同一中性值），只是这里问的是"三轨之中的哪一轨"。
        /// </summary>
        public static bool PactKindWilling(TraitProfile p, int kind)
            => p.Dot(StanceOfPactKind(kind)) - TraitProfile.Neutral >= 0f;

        /// <summary>
        /// **问一次"你答应吗"**（AI 侧裁决）。返回 true ＝ 答应。
        /// <paramref name="terms"/> 是**逐项账**（写进留痕，可查规律）；<paramref name="score"/> 是合计分。
        /// <paramref name="stanceOverride"/>（**2026-10-05**）：**事由画像替换** —— 私盟分三轨后，
        /// "愿不愿意"要看**哪一轨**（`StanceOfPactKind`）；不传＝按 <see cref="StanceOf"/> 的泛指画像。
        /// </summary>
        public static bool Ask(RequestKind kind, KingdomState state, Clan from, Clan to,
            out int score, out string terms, TraitProfile? stanceOverride = null)
        {
            score = 0;
            terms = "";

            // ── 硬闸（规则不允许 ⇒ 不进评分，另行留痕）──
            if (to == null || from == null)
            {
                terms = "对方家族不存在";
                return false;
            }
            if (to.Leader == null)
            {
                terms = "对方无家主（无从表态）";
                return false;
            }
            int relation = from.GetRelationWithClan(to);
            if (relation < ConsentRelationHardFloor)
            {
                terms = $"关系 {relation} < 硬闸 {ConsentRelationHardFloor}（反目者不谈）";
                return false;
            }

            // ── 评分（加法式，逐项入账）──
            int f = Clamp(relation / ConsentRelationDivisor, -ConsentRelationCap, ConsentRelationCap);
            int g = Clamp((from.Tier - to.Tier) * ConsentPowerStepTier, -ConsentPowerCap, ConsentPowerCap);
            float fit = 0f;
            try
            {
                fit = RoundtableEngine.GetClanTraitProfile(to).Dot(stanceOverride ?? StanceOf(kind)) - TraitProfile.Neutral;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[否决·裁决] 性格画像取值失败（按中性处理）：{ex.GetType().Name}");
            }
            int h = Clamp((int)Math.Round(fit * ConsentTraitScale), -ConsentTraitCap, ConsentTraitCap);

            int sameFaction = 0;
            try
            {
                if (state != null && RoundtableEngine.SameFaction(state, from, to)) sameFaction = ConsentSameFactionBonus;
            }
            catch { }
            int samePact = 0;
            try
            {
                if (HasActivePact(state, from, to)) samePact = ConsentSamePactBonus;
            }
            catch { }
            int cost = CostOf(kind);

            score = ConsentBase + f + g + h + sameFaction + samePact - cost;
            terms = $"基础{ConsentBase:+0;-0;0} 关系{f:+0;-0;0} 实力{g:+0;-0;0} 性格{h:+0;-0;0}"
                    + $" 同派{sameFaction:+0;-0;0} 私盟{samePact:+0;-0;0} 代价{-cost:+0;-0;0} ⇒ {score}";
            return score >= 0;
        }

        /// <summary>一次调用同时出"是否答应 + 留痕账"（调用方只需处理后果）。</summary>
        public static bool Ask(RequestKind kind, KingdomState state, Clan from, Clan to, out string terms,
            TraitProfile? stanceOverride = null)
            => Ask(kind, state, from, to, out _, out terms, stanceOverride);

        /// <summary>事由的中文名（留痕用）。</summary>
        public static string KindName(RequestKind kind)
        {
            switch (kind)
            {
                case RequestKind.Absorb: return "吸收";
                case RequestKind.Mobilize: return "征调";
                case RequestKind.Pact: return "私盟";
                case RequestKind.Marriage: return "赐婚";
                case RequestKind.FoundClanFollow: return "随迁";
                case RequestKind.HelpDefense: return "协防";
                case RequestKind.ForgeFaction: return "结派";
                case RequestKind.RoyalIntake: return "吸纳";
                default: return "事由";
            }
        }

        /// <summary>
        /// **婉拒的统一留痕**（`[否决·{事由}] …`）。后果由调用方按变更案 §四 表扣（关系/不忠），
        /// 这里只负责"把话说清、把账摆明"。
        /// </summary>
        public static void LogRefusal(RequestKind kind, Clan from, Clan to, string terms)
        {
            RoundtableDiagnostics.LogError(
                $"[否决·{KindName(kind)}] {to?.Name} 对 {from?.Name} 的{KindName(kind)}请求**婉拒**｜账：{terms}");
        }

        /// <summary>
        /// **婉拒的后果表**（变更案 §四）：各事由婉拒时"**婉拒方 × 施加方**族长之间"的关系扣减（正值）。
        /// 单一数据源：既有 AI 侧（玩家施加 ⇒ AI 婉拒）与新增玩家侧（AI 施加 ⇒ 玩家婉拒）**读同一张表**；
        /// 赐婚沿用 `MatchWillingness` 自有的 −2（批次二已复核：数值不动）。
        /// </summary>
        public static int RefusalRelationOf(RequestKind kind)
        {
            switch (kind)
            {
                case RequestKind.Absorb: return RoundtableEngine.AbsorbRefusedRelationPenalty;
                case RequestKind.Mobilize: return RoundtableEngine.MobilizeRefusedRelationPenalty;
                case RequestKind.ForgeFaction: return RoundtableEngine.ForgeRefusedRelationPenalty;
                case RequestKind.Pact: return RoundtableEngine.PactRefusedRelationPenalty;
                case RequestKind.Marriage: return MatchWillingness.RefusalRelationPenalty;
                case RequestKind.HelpDefense: return ReliefRelationLayer.AllyRefusalRelationPenalty;
                // 驳回皇室吸纳 ＝ 宣告不忠（用户 2026-10-04 裁决：**至少 −30**；另有不忠 +2，见 `MatchmakingEngine.IntakeRefusalDisloyaltyGain`）
                case RequestKind.RoyalIntake: return MatchmakingEngine.IntakeRefusalRelationPenalty;
                default: return 0;
            }
        }

        /// <summary>
        /// 婉拒落账：两个族长之间**关系 −penalty**（变更失败只留痕、不抛）。
        /// 与各调用点既有的内联写法**同口径**（那里保留原样；此处供玩家侧与后续新入口共用）。
        /// </summary>
        public static void ApplyRefusalRelation(Clan from, Clan to, int penalty)
        {
            if (penalty <= 0 || from?.Leader == null || to?.Leader == null) return;
            try
            {
                TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                    from.Leader, to.Leader, -penalty);
            }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError($"[否决·关系] {from.Name}×{to.Name} 关系变更失败：{ex.GetType().Name}");
            }
        }

        private static bool HasActivePact(KingdomState state, Clan a, Clan b)
        {
            if (state == null || a == null || b == null) return false;
            var pacts = RoundtableEngine.ActivePacts(state);
            if (pacts == null) return false;
            foreach (var p in pacts)
            {
                if (p == null) continue;
                if ((p.ClanAId == a.StringId && p.ClanBId == b.StringId)
                    || (p.ClanBId == a.StringId && p.ClanAId == b.StringId)) return true;
            }
            return false;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
