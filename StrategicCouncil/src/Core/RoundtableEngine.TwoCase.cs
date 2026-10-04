using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **两案（私盟与派系 / 王恩与赐婚）新增的引擎侧助手**（**2026-10-02 第 2 批**起）。
    ///
    /// 为什么另开一个 partial 文件：`RoundtableEngine` 早已是 `partial`（Council / ClanPolitics / Indices / Targeting / Government），
    /// 新机制的工具方法集中在这里**不动既有文件**，批与批之间互不干扰。
    /// </summary>
    public static partial class RoundtableEngine
    {
        /// <summary>
        /// **派系影响力**＝成员家族影响力之和（每家族下限 1）。
        ///
        /// 口径与政体改革的 `ReformBlockReason` **逐字相同** —— 那是"派系真的能挡住国策"的既有判据。
        /// **2026-10-02 用户拍板"收口"**：`ReformBlockReason` 已改为调用本方法，同一口径从此**只有一处实现**。
        /// </summary>
        public static float FactionInfluenceSum(ClanFaction f)
        {
            if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) return 0f;

            float w = 0f;
            foreach (var id in f.MemberClanIds)
            {
                var c = Clan.All.FirstOrDefault(x => x?.StringId == id);
                if (c != null) w += Math.Max(1f, c.Influence);
            }
            return w;
        }

        /// <summary>派系的显示名：取领袖家族名；解析不到时回落为 `派系#序号`（日志可读性优先）。</summary>
        public static string FactionLabel(ClanFaction f, int index)
        {
            var leader = f == null ? null : Clan.All.FirstOrDefault(x => x?.StringId == f.LeaderClanId);
            return leader?.Name?.ToString() ?? (f?.LeaderClanId ?? ("派系#" + index));
        }

        /// <summary>
        /// 把"派系层"翻译成纯计票函数的输入（`FactionVote.Tally`），并产出：
        /// · <paramref name="lines"/>：**逐派读数**（写日志用）`<派名> 支持/反对/弃权 影响力 X`；
        /// · <paramref name="opposingClanIds"/>：**投反对的派系之成员家族 id**（"照推的代价"按家族记账用）。
        /// </summary>
        public static FactionVote.Result TallyFactionVote(KingdomState state, int direction,
            out List<string> lines, out List<string> opposingClanIds)
        {
            lines = new List<string>();
            opposingClanIds = new List<string>();
            if (state?.Factions == null) return new FactionVote.Result();

            var stances = new List<int>();
            var weights = new List<float>();

            for (int i = 0; i < state.Factions.Count; i++)
            {
                var f = state.Factions[i];
                float w = FactionInfluenceSum(f);
                if (w <= 0f) continue;

                int side = f.StancePol * direction;

                // **案一 §五②（2026-10-03）**：君恩消费点② —— **君恩 ≥2 的成员家族不随本派反对**（"吃人嘴短"）。
                // 口径：只在"该派投反对"时削权重（把享豁免成员的影响力从反对票里扣掉）；扣到 0 ⇒ 该派按**弃权**参与计票
                // （计票本体不动，仍走 `FactionVote.Tally`）。开关关闭 ⇒ 不豁免 ⇒ 读数与计票**逐字同旧**。
                if (side < 0 && GraceEngine.Enabled && f.MemberClanIds != null)
                {
                    // **政体大修 · 批二（专制块）**：豁免门槛按 `GraceClosureScale` 缩放
                    // （专制 1.5 ⇒ 门槛 2→1、"吃人嘴短"更容易生效；其余三档 1.0 ⇒ 逐字同旧）。
                    float graceScale = RoundtableEngine.GetGovernment(
                        DraftGenerator.FindKingdom(state?.KingdomId)).GraceClosureScale;
                    int exemptBar = RoyalFavorLayer.ExemptThreshold(graceScale);
                    float exempt = 0f;
                    int exemptHouses = 0;
                    foreach (var id in f.MemberClanIds)
                    {
                        var mc = Clan.All.FirstOrDefault(x => x != null && x.StringId == id);
                        if (mc == null || !RoyalFavorLayer.IsExempt(GraceEngine.RoyalFavorOf(state, mc), graceScale)) continue;
                        exempt += Math.Max(1f, mc.Influence);   // 与 FactionInfluenceSum 同一口径
                        exemptHouses++;
                    }
                    if (exempt > 0f)
                    {
                        w = Math.Max(0f, w - exempt);
                        lines.Add($"[派系表态·君恩] {FactionLabel(f, i + 1)}：{exemptHouses} 家君恩 ≥{exemptBar} ⇒ 不随派反对（反对权重 -{exempt:F0}）");
                    }
                }

                stances.Add(f.StancePol);
                weights.Add(w);
                string stance = side > 0 ? "支持" : side < 0 ? (w > 0f ? "反对" : "弃权") : "弃权";
                lines.Add($"{FactionLabel(f, i + 1)} {stance} 影响力 {w:F0}");

                if (side < 0 && w > 0f && f.MemberClanIds != null) opposingClanIds.AddRange(f.MemberClanIds);
            }

            return FactionVote.Tally(stances.ToArray(), weights.ToArray(), direction);
        }

        /// <summary>
        /// **做媒促成派系敌对缓解**（案一 §六 ＋ 案二 §十；**2026-10-03 补齐**）：
        /// 两家分属**敌对派系**（三轴曼哈顿距离 ≥ `FactionRelations.HostileDistance`）时，
        /// 把**差距最大的那一轴**各挪一步（双方各 ±1，只会朝对方走 ⇒ 不会越过原有档位）⇒ 距离 −2，并留痕。
        /// **零新字段**（只用 `ClanFaction` 既有三轴）：缓解写在**立场值**上，`Distance` 立刻可见。
        /// 开关关闭 ⇒ 不动；非敌对 ⇒ 不动（不做锦上添花）。
        /// </summary>
        /// <summary>
        /// **派系军事权重**（案二 §九 · 2026-10-03 补齐）：主战的派系（军事轴 &gt; 0）×1.2、主和的 ×0.8，
        /// 按**派系影响力加权**合成一个系数（中庸派以 ×1.0 参与平均）⇒ 喂给 AI 选目标打分。
        /// 开关关闭 或 无有效派系 ⇒ 恒 1.0（关态＝既有行为）。
        /// </summary>
        public static float MilitaryStanceBoost(KingdomState state)
        {
            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true || state?.Factions == null) return 1f;
            float num = 0f, den = 0f;
            foreach (var f in state.Factions)
            {
                if (f == null) continue;
                float w = FactionInfluenceSum(f);
                if (w <= 0f) continue;
                num += w * FactionVote.MilStanceFactor(f.StanceMil);
                den += w;
            }
            return den <= 0f ? 1f : num / den;
        }

        public static void EaseHostileFactions(KingdomState state, Clan a, Clan b)
        {
            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true) return;
            if (state == null || a == null || b == null) return;

            var fa = FactionOf(state, a);
            var fb = FactionOf(state, b);
            if (fa == null || fb == null || fa == fb) return;

            int before = FactionRelations.Distance(fa, fb);
            if (before < FactionRelations.HostileDistance) return;

            int dp = fa.StancePol - fb.StancePol;
            int dm = fa.StanceMil - fb.StanceMil;
            int de = fa.StanceEco - fb.StanceEco;
            int ap = Math.Abs(dp), am = Math.Abs(dm), ae = Math.Abs(de);

            if (ap >= am && ap >= ae && dp != 0) { fa.StancePol -= Math.Sign(dp); fb.StancePol += Math.Sign(dp); }
            else if (am >= ae && dm != 0) { fa.StanceMil -= Math.Sign(dm); fb.StanceMil += Math.Sign(dm); }
            else if (de != 0) { fa.StanceEco -= Math.Sign(de); fb.StanceEco += Math.Sign(de); }

            RoundtableDiagnostics.LogError(
                $"[赐婚·和解] 做媒促成派系回摆：{FactionLabel(fa, 0)} × {FactionLabel(fb, 0)}"
                + $"｜距离 {before} → {FactionRelations.Distance(fa, fb)}（敌对门槛 >={FactionRelations.HostileDistance}）");
        }

        /// <summary>
        /// **角逐让位的人情记账**（**2026-10-02 第 7 批** · 案二 §七 记账事件①②）：
        /// 让位改变了封地归属，是**最重的人情之一**。
        ///
        /// 规则：① 让位者**本就欠**受益人 ⇒ 这一让**抵一笔账**（`FavorLedger.Settle` 清账，不再新增）；
        ///       ② 否则 ⇒ 记 +1（受益人欠让位者一次）。
        /// 口径：**付费收买不记人情**（钱账两清，记了就重复计价）；同派／关系型让位才走这里。
        /// 开关关闭 ⇒ 不记账（**关态逐字同旧**）。
        /// </summary>
        public static void NoteYield(KingdomState state, Clan beneficiary, FiefContestant yielder)
        {
            if (state == null || beneficiary == null || yielder == null) return;
            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true) return;
            if (string.IsNullOrEmpty(yielder.ClanId) || string.IsNullOrEmpty(beneficiary.StringId)) return;
            if (yielder.ClanId == beneficiary.StringId) return;

            int today = CurrentDay;
            string who = Clan.All.FirstOrDefault(x => x?.StringId == yielder.ClanId)?.Name?.ToString() ?? yielder.ClanId;
            var ledger = state.PactFavors ??= new List<PactFavorRecord>();

            if (FavorLedger.Settle(ledger, beneficiary.StringId, yielder.ClanId, today))
            {
                RoundtableDiagnostics.LogError(
                    $"[人情账] {who} 让位于 {beneficiary.Name} ⇒ **清账一笔**（还了欠 {beneficiary.Name} 的人情，角逐人情账）");
            }
            else if (FavorLedger.RecordFavor(ledger, yielder.ClanId, beneficiary.StringId, 1, today))
            {
                RoundtableDiagnostics.LogError(
                    $"[人情账] {who} 让位于 {beneficiary.Name} ⇒ 记 +1（{beneficiary.Name} 欠 {who} 一次，角逐人情账）");
            }
        }
    }
}
