using System.Collections.Generic;
using System.Linq;
using CalradiaRoundtable.Models;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **共和 · 派系表决**（**2026-10-04 政体大修 · 批二**；设计见
    /// `docs/design/变更案-2026-10-04-政体大修.md` §十一）。
    ///
    /// **用户口径**（原话）："共和政治最出名的问题……是**拉帮结派的派系斗争**，所以……共和政体的机制应该着眼于
    /// **派系壮大及互相倾轧**……常规的表决也**集合收敛为派系表决**"；"皇室会几乎退化为**盖章机器**，
    /// 但是如果皇室自己是**派系领袖**的话，话语权依然很强"；"褫夺·皇恩仅做**加权影响**"（不做硬锁）。
    ///
    /// 落成：
    ///   · **圆桌决议与立族动议一律按派系票裁**：**支持派系影响力之和 ＞ 反对派系影响力之和 ⇒ 过**；
    ///     派系的立场方向**复用既有那把尺**（`TryDraftStanceBonus`：一致 ⇒ 支持／相悖 ⇒ 反对／中性 ⇒ 弃权 ——
    ///     与 `ReformBlockReason`、立族派系门槛同源，**零新规则**）；
    ///   · **被游说拉满的派系 ⇒ 记支持**（游说的语义就是"押上影响力附议"）；
    ///   · **散户（无派系家族）保留独立票**：其票**押满才计入**（≥ `ProposerSupport`），投入按其家族影响力 ——
    ///     否则"只有一两个派系"的国家会退化成寡头变体；
    ///   · **无人附议 ⇒ 搁置**（与寡头同一口径）；
    ///   · **退路**：开关关着／国中一个派系都没有 ⇒ **退回基线**（阈值判定）并留痕说明（不静默）。
    ///
    /// ⚠️ **只在共和生效**（档案 `FactionVoteDecides`）；其余政体：`TryVerdict` 直接返回 false ⇒ 走既有阈值。
    /// ⚠️ **皇室无特权**：不额外加权、不额外否决；它是派系领袖时，其派系票**自然**归它（派系立场由成员影响力加权漂移）。
    /// </summary>
    public static class RepublicRule
    {
        /// <summary>本规则是否在该国生效（共和）。</summary>
        public static bool Applies(Kingdom kingdom)
            => kingdom != null && RoundtableEngine.GetGovernment(kingdom).FactionVoteDecides;

        /// <summary>派系数据是否可用（案二开关 ＋ 国中确有派系）；不可用 ⇒ 本机制退回基线。</summary>
        public static bool DataReady(Kingdom kingdom, KingdomState state,
            out List<ClanFaction> factions, out string why)
        {
            factions = null;
            why = null;
            if (state?.Factions == null || state.Factions.Count == 0)
            {
                why = "国中无派系";
                return false;
            }
            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true)
            {
                why = "派系表态开关关着";
                return false;
            }
            factions = state.Factions.Where(f => f != null && f.MemberClanIds != null && f.MemberClanIds.Count > 0).ToList();
            if (factions.Count == 0)
            {
                why = "国中无有效派系";
                return false;
            }
            return true;
        }

        /// <summary>
        /// **派系票判定**（共和的唯一判据）。返回 **false ＝ 本机制不适用**（调用方应继续走基线阈值）；
        /// 返回 true 时 <paramref name="pass"/> 为裁决、<paramref name="why"/> 为可查的一句话。
        /// </summary>
        public static bool TryVerdict(Kingdom kingdom, KingdomState state, StrategicResolution res,
            out bool pass, out string why)
        {
            pass = false;
            why = null;
            if (!Applies(kingdom) || state == null || res == null) return false;
            if (!DataReady(kingdom, state, out var factions, out string notReady))
            {
                why = $"（{notReady} ⇒ 本档按**基线**裁决）";
                return false;
            }

            float unit = RoundtableEngine.GetGovernment(kingdom).ProposerSupport;
            float with = 0f, against = 0f, abstain = 0f;
            var withNames = new List<string>();
            var againstNames = new List<string>();

            foreach (var f in factions)
            {
                float w = RoundtableEngine.FactionInfluenceSum(f);
                if (w <= 0f) continue;

                // ① 被游说/被押满 ⇒ 记支持（游说＝押上影响力附议）
                bool lobbied = f.MemberClanIds.Any(id =>
                    !string.IsNullOrEmpty(id) && res.ClanSupport != null
                    && res.ClanSupport.TryGetValue(id, out float v) && v >= unit - 0.01f);
                if (lobbied) { with += w; withNames.Add($"{FactionName(f)}(游说附议)"); continue; }

                // ② 否则按**该派立场**对本案方向（复用既有那把尺：一致 ⇒ 支持／相悖 ⇒ 反对／中性 ⇒ 弃权）
                int side = FactionSideOn(kingdom, state, f, res.Level);
                if (side > 0) { with += w; withNames.Add($"{FactionName(f)}(立场一致)"); }
                else if (side < 0) { against += w; againstNames.Add($"{FactionName(f)}(立场相悖)"); }
                else abstain += w;
            }

            // ③ 散户：押满才计入（投入按其家族影响力）。
            // ⚠️ **共和 · 无派系皇室的裁决位**（**2026-10-07 用户口径 · 第 3 步**）：
            //    "如果皇室没有派系 ⇒ **不投票、只裁决**；这个裁决是**平票的时候投票拍板**。"
            //    ⇒ 皇室**不进散户票**（对它关掉"押满计入"这条路），它的作用见下方「平票 ⇒ 拍板」。
            //    ⚠️ 皇室**有**派系时**不适用** —— 它的票已在 ①② 的派系那条路上（正是用户口径"只皇室没有派系的时候"）。
            var monarch = kingdom.RulingClan;
            bool royalUnallied = monarch != null && !RoundtableEngine.HasFaction(state, monarch);
            var unaligned = kingdom.Clans?.Where(c => c != null && !RoundtableEngine.HasFaction(state, c)).ToList()
                            ?? new List<Clan>();
            foreach (var c in unaligned)
            {
                if (royalUnallied && c == monarch) continue;   // **裁决位**：不投普通票
                if (res.ClanSupport == null) continue;
                if (!res.ClanSupport.TryGetValue(c.StringId, out float v) || v < unit - 0.01f) continue;

                float w = c.Influence > 0f ? c.Influence : 1f;

                // **站队**（**2026-10-07 用户口径 · 第 3 步 3.2**：*"其他的无派系家族**正常提出自己的意见，
                // 或者加入自己中意的派系提案**"*）：押满的散户先看**有没有派可站** ——
                // 找**支持本案**的派里**影响力之和最大**的那一支（"中意"落在**离赢最近的那一支**上，符合政治直觉）；
                // 站上 ⇒ 其影响力按 `AlignBonusScale` **合流加成**计入（抱团比单干划算）；站不上 ⇒ 走原独立票口径。
                // ⚠️ **只算一次**：并入与独立**二者取一**（不会重复计入）。
                string alignedTo = null;
                float bestFactionPower = 0f;
                foreach (var f in factions)
                {
                    if (FactionSideOn(kingdom, state, f, res.Level) <= 0) continue;   // 只有**支持本案**的派可站
                    float p = RoundtableEngine.FactionInfluenceSum(f);
                    if (p > bestFactionPower) { bestFactionPower = p; alignedTo = FactionName(f); }
                }

                if (alignedTo != null)
                {
                    with += w * AlignBonusScale;
                    withNames.Add($"{c.Name}(并入 {alignedTo}·×{AlignBonusScale:0.##})");
                }
                else
                {
                    with += w;
                    withNames.Add($"{c.Name}(散户附议)");
                }
            }

            if (withNames.Count == 0)
            {
                why = $"共和 · 派系表决：**无人附议**（反对派影响力 {against:F0}）⇒ 搁置";
                pass = false;
                return true;
            }

            // **平票 ⇒ 无派系皇室拍板**（**2026-10-07 用户口径**）：平票不搁置、也不按"≤"判死，
            // 而由**皇室那一票**定夺 —— 它押满／被游说（态度够）⇒ 判过；否则判不过（僵局落在它身上，留痕写清）。
            if (System.Math.Abs(with - against) < 0.01f && royalUnallied)
            {
                bool royalBacks = res.ClanSupport != null
                    && res.ClanSupport.TryGetValue(monarch.StringId, out float rv) && rv >= unit - 0.01f;
                pass = royalBacks;
                why = $"共和 · 派系表决：**平票**（{with:F0} ＝ {against:F0}）⇒ **无派系皇室裁决**："
                      + (royalBacks ? "**支持本档 ⇒ 通过**" : "**未支持本档 ⇒ 不通过**")
                      + $"｜支持：{string.Join("／", withNames)}"
                      + (againstNames.Count > 0 ? $"｜反对：{string.Join("／", againstNames)}" : "");
                return true;
            }

            pass = with > against;
            why = $"共和 · 派系表决：支持 {with:F0} {(pass ? "＞" : "≤")} 反对 {against:F0}"
                  + $"（弃权 {abstain:F0}）｜支持：{string.Join("／", withNames)}"
                  + (againstNames.Count > 0 ? $"｜反对：{string.Join("／", againstNames)}" : "");
            return true;
        }

        /// <summary>
        /// 派系的可读名 —— **复用既有公共口径** `FactionMembersLine`（界面/日志用同一叫法，免得两处各写一种）。
        /// </summary>
        private static string FactionName(ClanFaction f)
            => RoundtableEngine.FactionMembersLine(f) ?? "派系";

        /// <summary>游说时允许的最大**派系间距离**（三轴曼哈顿距离，0~3；共和口径：只谈得动"近派"）。</summary>
        public const int LobbyMaxFactionDistance = 1;

        /// <summary>
        /// **散户"站队"的合流加成**（**2026-10-07 用户口径 · 第 3 步 3.2**）。
        ///
        /// **为什么需要它**（先讲清数学）：派系票裁按"**影响力之和**"计 ⇒ 散户**并入某派**与
        /// 散户**自己单干**在算式上**完全等价**（都只是往支持侧加同一笔影响力）—— 若不加成，
        /// 用户口径里的"**加入自己中意的派系提案**"就是一句**没有手感**的话。
        /// ⇒ 给"抱团"一点红利：**并入派系的散户影响力按本倍率计入**。
        ///
        /// ⚠️ **数值待用户拍板**（当前先按 **1.25** 起 —— 一处即改；0 风险，因为它只影响"站队者"的权重）。
        /// </summary>
        public const float AlignBonusScale = 1.25f;

        /// <summary>
        /// **共和 · 游说某派能否成功**（用户口径："需要游说的时候就要看**派系之间的相互关系**及
        /// **目标一致性**决定是否能成功游说"）。返回 false 时 <paramref name="why"/> 写明原因（界面置灰并摊开）。
        ///
        /// ⚠️ 与"游说花钱必成"的旧口径不同：**共和下谈不拢的派系根本不可选**（免得"付了钱没效果"这种最坏体验）。
        /// </summary>
        public static bool CanLobbyFaction(Kingdom kingdom, KingdomState state, ClanFaction target,
            MobilizationLevel level, out string why)
        {
            why = null;
            if (target?.MemberClanIds == null || target.MemberClanIds.Count == 0)
            {
                why = Localizer.Pick("无此派", "No such faction");
                return false;
            }

            // ① **目标一致性**：该派（以领袖家族为代表）对本案档位的立场 —— 相悖（`TryDraftStanceBonus` ×0.6）⇒ 谈不拢。
            var leaderClan = Clan.All?.FirstOrDefault(c => c != null && c.StringId == target.LeaderClanId);
            if (leaderClan != null
                && RoundtableEngine.TryDraftStanceBonus(state, leaderClan, level, out float mul) && mul < 1.0f)
            {
                why = Localizer.Pick("立场相悖（谈不拢）", "Opposed stance");
                return false;
            }

            // ② **派系间的相互关系**：提议者所在派 ↔ 目标派（`FactionRelations.Distance`，三轴距离 0~3）。
            //    提议者是散户（无派系）⇒ 无"派系间关系"可言 ⇒ 只要有目标一致性就能谈。
            var me = Clan.PlayerClan;
            var myFaction = me == null ? null
                : state?.Factions?.FirstOrDefault(f => f?.MemberClanIds != null && f.MemberClanIds.Contains(me.StringId));
            if (myFaction == null || myFaction == target) return true;

            int dist = FactionRelations.Distance(myFaction, target);
            if (dist > LobbyMaxFactionDistance)
            {
                why = Localizer.Pick($"两派关系太远（距离 {dist} > {LobbyMaxFactionDistance}）",
                                     $"Factions too far apart ({dist} > {LobbyMaxFactionDistance})");
                return false;
            }
            return true;
        }

        /// <summary>
        /// 某派对某**档位**的立场：**复用 `TryDraftStanceBonus`**（一致 ×1.5／中性 ×1.3／相悖 ×0.6 ⇒ 同一把尺）；
        /// 取该派**领袖家族**为该派的代表（与"派级表态"口径一致）。返回 +1 / 0 / −1。
        /// </summary>
        private static int FactionSideOn(Kingdom kingdom, KingdomState state, ClanFaction f, MobilizationLevel level)
        {
            var leaderClan = Clan.All?.FirstOrDefault(c => c != null && c.StringId == f.LeaderClanId);
            if (leaderClan == null) return 0;
            if (!RoundtableEngine.TryDraftStanceBonus(state, leaderClan, level, out float mul)) return 0;
            if (mul > 1.0f) return 1;
            if (mul < 1.0f) return -1;
            return 0;
        }
    }
}
