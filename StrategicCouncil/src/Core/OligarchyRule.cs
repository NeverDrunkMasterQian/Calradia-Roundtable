using System.Collections.Generic;
using System.Linq;
using CalradiaRoundtable.Models;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **寡头 · 三族共治**（**2026-10-04 政体大修 · 批二 · 步②**；设计见
    /// `docs/design/变更案-2026-10-04-政体大修.md` §九）。
    ///
    /// **用户设计**（原话）："所有的国家相关讨论都由实力排名第一二三名的家族来决定，如果皇室的家族实力不足，
    /// 那么自然会退化为**盖章机器**……通过褫夺·君恩产生的皇恩，可以在有限的情况下影响望族的决定：
    /// 一个望族**亏欠**了君恩，那么在提案的时候就只能**跟随皇室的决定**并且不能做出拒绝；
    /// 而当望族**持有大量君恩**的时候，**皇室也不能违背望族的意愿强行推行国策**。"
    ///
    /// 落成三条规则（望族榜本身在 `ClanRankEngine`）：
    ///   ① **只算三席**（本类的 `Verdict` 只遍历三席 —— 其他家族的支持**不参与**判定）；
    ///   ② **投入影响力分胜负**（用户裁决："直接用每个家族对提案的投入影响力来分胜负"）——
    ///      支持方投入之和 **＞** 反对方投入之和 ⇒ 通过；**三席无人附议 ⇒ 搁置**（＝"非望族君主须望族附议"）；
    ///   ③ **君恩两段锁**：
    ///      · **A 段（君恩 ≥ `FavorBindThreshold`＝3）** ⇒ 该望族**票跟随皇室**、不能拒绝
    ///        （在 `DraftGenerator.BuildClanSupport` 里把它的支持度**换成皇室的档位**）；
    ///      · **B 段（君恩 ≥ `FavorDominanceThreshold`＝8）** ⇒ **功高震主**：它**反对**时**直接阻塞**本类判定
    ///        （"皇室也不能违背望族的意愿强行推行"），并且**不再受 A 段约束**（欠太多 ⇒ 反而是资本）。
    ///
    /// ⚠️ **只在寡头生效**（`ClanRankEngine.IsOligarchy` ← 档案 `ThreeClanRule`）；
    /// 其余政体与未启用政体时，本类**任何方法都不会改变既有结果**（`Verdict` 恒 true）。
    /// </summary>
    public static class OligarchyRule
    {
        /// <summary>本规则是否在该国生效（寡头）。</summary>
        public static bool Applies(Kingdom kingdom) => ClanRankEngine.IsOligarchy(kingdom);

        /// <summary>是否在望族三席上（殿堂之上）。</summary>
        public static bool IsSeated(Kingdom kingdom, Clan clan)
            => clan != null && ClanRankEngine.TopClans(kingdom).Contains(clan);

        /// <summary>**A 段**：君恩 ≥ 3 ⇒ 该望族**票跟随皇室、不能拒绝**（"亏欠"）。</summary>
        public static bool BoundToRuler(KingdomState state, Clan clan)
            => clan != null && GraceEngine.RoyalFavorOf(state, clan) >= ClanRankEngine.FavorBindThreshold;

        /// <summary>**B 段**：君恩 ≥ 8 ⇒ **功高震主**（它反对 ⇒ 皇室不能强推；且不再受 A 段约束）。</summary>
        public static bool Dominant(KingdomState state, Clan clan)
            => clan != null && GraceEngine.RoyalFavorOf(state, clan) >= ClanRankEngine.FavorDominanceThreshold;

        /// <summary>皇室当下主张的档位（A 段"跟随"的目标；取既有 `GetClanProposal`，不再造第二把尺）。</summary>
        public static MobilizationLevel RulerProposal(Kingdom kingdom)
            => kingdom?.RulingClan == null ? MobilizationLevel.Build : DraftGenerator.GetClanProposal(kingdom, kingdom.RulingClan);

        /// <summary>
        /// **A 段锁的取值**（**唯一落点**：`DraftGenerator.BuildClanSupport` 与**界面预览**共用
        /// ⇒ 预览里显示的支持度与落定时实际用的是同一个数）。
        /// 返回 true ⇒ <paramref name="value"/> 应**替换**为该家的支持度：
        /// 跟随皇室的档位（该档＝`ProposerSupport`）／其余档一律 **0**（不反对、不另提）。
        /// </summary>
        public static bool TryBoundSupport(Kingdom kingdom, KingdomState state, Clan clan,
            MobilizationLevel level, out float value)
        {
            value = 0f;
            if (!Applies(kingdom) || clan == null) return false;
            if (!IsSeated(kingdom, clan) || !BoundToRuler(state, clan) || Dominant(state, clan)) return false;
            value = level == RulerProposal(kingdom)
                ? RoundtableEngine.GetGovernment(kingdom).ProposerSupport
                : 0f;
            return true;
        }

        /// <summary>
        /// **三席判定**（唯一落点：AI 裁定、君主提案、界面预览三处共用 ⇒ 预览与结果永远一致）。
        /// <paramref name="why"/> 为可查的一句话（写进日志；通过时也写）。
        /// 非寡头 ⇒ 恒 true（**其余政体的结果一个比特都不变**）。
        /// </summary>
        public static bool Verdict(Kingdom kingdom, KingdomState state, StrategicResolution res, out string why)
        {
            why = null;
            if (!Applies(kingdom) || state == null || res == null) return true;

            var top = ClanRankEngine.TopClans(kingdom);
            if (top.Count == 0) return true;   // 国中无人（异常边界）⇒ 不拦

            float unit = RoundtableEngine.GetGovernment(kingdom).ProposerSupport;   // "押满一票"的量（＝提案者自持／游说拉满，见 BuildClanSupport）
            float support = 0f, oppose = 0f;
            var supporters = new List<string>();
            var opposers = new List<string>();

            foreach (var c in top)
            {
                float s = res.ClanSupport != null && res.ClanSupport.TryGetValue(c.StringId, out float v) ? v : 0f;
                int favor = GraceEngine.RoyalFavorOf(state, c);

                // **"支持"的判据**：支持度**押满**（≥ `ProposerSupport`）—— 与代码自身的语义一致：
                // 提案者自持拉满、被游说者"等同押上影响力附议"、A 段跟随的望族也只在这一档押满。
                // （⚠️ 不能按 `> 0` 判：任何一家对任何档都可能有**非零的自然支持度**，那会把"中立"误算成"支持"。）
                bool backs = s >= unit - 0.01f;

                if (backs)
                {
                    support += s;
                    supporters.Add(c.Name.ToString());
                }
                else
                {
                    oppose += unit;   // 反对方的"投入"＝它自家的自持量（同一量纲）
                    opposers.Add($"{c.Name}(君恩 {favor})");

                    // ③-B 段：**厚重望族反对 ⇒ 直接阻塞**（无论投入多少）
                    if (Dominant(state, c))
                    {
                        why = $"{c.Name} 反对（君恩 {favor} ≥ {ClanRankEngine.FavorDominanceThreshold}，功高震主）⇒ 皇室不能强行推行";
                        return false;
                    }
                }
            }

            if (support > oppose)
            {
                why = $"投入 {support:F0} ＞ {oppose:F0}（附议：{string.Join("／", supporters)}）";
                return true;
            }

            why = supporters.Count == 0
                ? $"三席无人附议（投入 0 ≤ {oppose:F0}）"
                : $"投入 {support:F0} ≤ {oppose:F0}（支持：{string.Join("／", supporters)}｜反对：{string.Join("／", opposers)}）";
            return false;
        }
    }
}
