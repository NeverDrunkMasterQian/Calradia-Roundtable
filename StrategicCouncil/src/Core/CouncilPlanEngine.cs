using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;   // Town（`Clan.Fiefs` 的元素类型）
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>**一条会前预案**（一家一份：这家若掌舵，会往哪个方向打）。</summary>
    public sealed class CouncilPlan
    {
        /// <summary>提案家族的 StringId。</summary>
        public string ClanId;

        /// <summary>提案家族名（显示用，取即时名）。</summary>
        public string ClanName;

        /// <summary>该家**自家主张的档位**（来自 `DraftGenerator.GetClanProposal`；只作参考显示）。</summary>
        public MobilizationLevel PreferredLevel;

        /// <summary>**方向**：该家主张的用兵对象（进攻档才有；防御/建设与和平期为 null）。</summary>
        public Kingdom Target;

        /// <summary>一句话理由（已本地化；解释"为什么打它"）。</summary>
        public string Reason;
    }

    /// <summary>
    /// **会前预案引擎**（**2026-10-06 用户口径 · 批 4a**）。
    ///
    /// **它解决什么**：玩家是君主时，决议流程是"**先定档位 → 再定方向**"，而"定完档位立刻要选方向"
    /// 中间**没有时间间隔** —— 各家总不能等君主一点档位就瞬间想好方向。故**开会即预算**：
    /// 每家**会前**就备好自己的预案（本引擎预生成并缓存），君主定档位后**直接列出来**供其裁决。
    ///
    /// **为什么要"各家给不同意见"**（用户口径）：原状是**所有家族共用同一个** `FindWeakestEnemy`
    /// ⇒ 三家的"方向"逐字相同，裁决毫无意义。现按两条轴造差异：
    ///   · **地理**：以该家**封地重心**为准，取**最近的敌国**（"我的领地在北边，我主张打北边"）；
    ///   · **胆略**（用**档位主张**反推，不另造一把尺）：主张的档位比当前更进攻 ⇒ **敢打强者**
    ///     （在最近的两个敌国里取封地多的那个）；更保守 ⇒ **挑软的捏**。
    ///
    /// **谁有席位**（= 谁提案，按**政体**分流；用户口径："根据政体不同也可以是不同派系"）：
    ///   · 专制：**君主 ＋ 头号重臣**（各 1 条）；
    ///   · 寡头：**影响力 Top 2 家族**（大族政治的实质）；
    ///   · 共和：**Top 3**（元老院，人多话杂）；
    ///   · 联邦：**各派系各 1 条**（取派内影响力最高者）—— 联邦本就多派，按派分意见。
    ///
    /// ⚠️ **缓存口径**：按 `王国 + 档位` 缓存（同一场会议反复翻看不再重算）；**每次开会覆盖**
    /// （见 `Reset`，由 `TriggerCouncil` 调用）⇒ 天然新鲜，无需手动失效。
    /// ⚠️ **和平期无方向**（`Target == null`）：与 `FindWeakestEnemy` 的第三遍同理 ——
    /// 不开战就不指定对外目标（否则会被 `IsResolutionTargetLost` 误判成"战线失效"而反复重开会）。
    /// </summary>
    public static class CouncilPlanEngine
    {
        /// <summary>缓存：王国 StringId → （档位 → 该档位下的各家预案）。</summary>
        private static readonly Dictionary<string, Dictionary<int, List<CouncilPlan>>> Cache
            = new Dictionary<string, Dictionary<int, List<CouncilPlan>>>();

        /// <summary>每次开会（`TriggerCouncil`）调用：**清掉旧预案**，下次查询即重算（会前预算的落点）。</summary>
        public static void Reset(Kingdom kingdom)
        {
            if (kingdom?.StringId == null) return;
            Cache.Remove(kingdom.StringId);
        }

        /// <summary>换局/读档时全清（跨战局不带旧对象引用 —— 与 `RoundtableSubModule` 的静态清理同规）。</summary>
        public static void ResetAll() => Cache.Clear();

        /// <summary>
        /// **取某档位下的各家预案**（首次调用即"预算"，之后命中缓存）。
        /// 界面在"档位已定、待选方向"那一刻调它。
        /// </summary>
        public static List<CouncilPlan> PlansFor(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            if (kingdom?.StringId == null) return new List<CouncilPlan>();

            if (!Cache.TryGetValue(kingdom.StringId, out var perLevel))
            {
                perLevel = new Dictionary<int, List<CouncilPlan>>();
                Cache[kingdom.StringId] = perLevel;
            }
            int key = (int)level;
            if (!perLevel.TryGetValue(key, out var plans))
            {
                plans = Build(kingdom, state, level);
                perLevel[key] = plans;
            }
            return plans;
        }

        /// <summary>真正算一遍：谁有席位 × 各自的方向。</summary>
        private static List<CouncilPlan> Build(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            var plans = new List<CouncilPlan>();
            bool offensive = DraftGenerator.IsOffensive(level);

            foreach (var clan in Seats(kingdom, state))
            {
                if (clan == null) continue;
                var preferred = DraftGenerator.GetClanProposal(kingdom, clan);
                bool bold = (int)preferred > (int)level;   // 主张比当前更进攻 ⇒ 敢打硬的
                var target = offensive ? PickDirection(kingdom, clan, bold) : null;

                plans.Add(new CouncilPlan
                {
                    ClanId = clan.StringId,
                    ClanName = clan.Name?.ToString() ?? "",
                    PreferredLevel = preferred,
                    Target = target,
                    Reason = ReasonOf(clan, target, level),
                });
            }
            return plans;
        }

        /// <summary>
        /// **谁有席位**（按政体分流）。取不到政体时按专制（最保守的退化）。
        /// ⚠️ 顺序即显示顺序；**首条通常是君主/统治者家族**（若它在名单里）。
        /// </summary>
        private static List<Clan> Seats(Kingdom kingdom, KingdomState state)
        {
            var gov = RoundtableEngine.GetGovernment(kingdom)?.Type ?? GovernmentType.Autocracy;
            var byInfluence = kingdom.Clans?
                .Where(c => c?.Leader != null)
                .OrderByDescending(c => c.Influence)
                .ToList() ?? new List<Clan>();

            switch (gov)
            {
                case GovernmentType.Federation:
                {
                    // 联邦：**各派系各 1 条**（取派内影响力最高者）；无派系时落回 Top 2。
                    var seats = new List<Clan>();
                    foreach (var f in state?.Factions ?? new List<ClanFaction>())
                    {
                        var pick = byInfluence.FirstOrDefault(c =>
                            f.MemberClanIds != null && f.MemberClanIds.Contains(c.StringId));
                        if (pick != null && !seats.Contains(pick)) seats.Add(pick);
                    }
                    if (seats.Count == 0) seats = byInfluence.Take(2).ToList();
                    return seats;
                }
                case GovernmentType.Oligarchy:
                    // 寡头：大族政治的实质 ⇒ 影响力 Top 2。
                    return byInfluence.Take(2).ToList();
                case GovernmentType.Senate:
                    // 共和：元老院人多话杂 ⇒ Top 3。
                    return byInfluence.Take(3).ToList();
                default:
                {
                    // 专制：**君主 ＋ 头号重臣**（君主一言九鼎，重臣敲边鼓）。
                    var seats = new List<Clan>();
                    if (kingdom.RulingClan != null) seats.Add(kingdom.RulingClan);
                    foreach (var c in byInfluence)
                    {
                        if (seats.Count >= 2) break;
                        if (c != kingdom.RulingClan) seats.Add(c);
                    }
                    return seats;
                }
            }
        }

        /// <summary>
        /// **方向**：以该家**封地重心**为准取最近的敌国；`bold` ⇒ 在最近的两个里取**更强**（封地多）的那个，
        /// 否则取**更弱**的。无封地 / 无交战敌国 ⇒ null（和平期不指定对外目标，口径见类注释）。
        /// </summary>
        private static Kingdom PickDirection(Kingdom kingdom, Clan clan, bool bold)
        {
            var enemies = Kingdom.All?
                .Where(k => k != null && k != kingdom && kingdom.IsAtWarWith(k))
                .ToList() ?? new List<Kingdom>();
            if (enemies.Count == 0) return null;

            // 该家封地重心（`Clan.Fiefs` 的元素是 **Town**，含城市与城堡 —— 见 `ClanFoundationEngine` 的订正注释）。
            var homes = new List<CampaignVec2>();
            try
            {
                var fiefs = clan.Fiefs;   // `MBReadOnlyList<Town>`（元素是 **Town**，含城市与城堡）—— 不能与 `?? Enumerable.Empty` 混用
                if (fiefs != null)
                {
                    foreach (var t in fiefs)
                    {
                        var s = t?.Settlement;
                        if (s != null) homes.Add(s.Position);
                    }
                }
            }
            catch { /* 取封地失败 ⇒ 退化为"无封地"，下面走最弱者兜底 */ }

            // 每国到该家的最近距离（无封地时统一给 0 ⇒ 退化为按强弱排序）
            var ranked = enemies
                .Select(e => new { Kingdom = e, Dist = homes.Count == 0 ? 0f : DistanceTo(e, homes) })
                .OrderBy(x => x.Dist)
                .ToList();

            if (ranked.Count == 1) return ranked[0].Kingdom;

            // **最近的两个**里按胆略挑：bold ⇒ 封地多者（硬骨头），否则封地少者（挑软的捏）。
            var a = ranked[0].Kingdom;
            var b = ranked[1].Kingdom;
            int fa = FiefCount(a), fb = FiefCount(b);
            bool aIsStronger = fa >= fb;
            return bold
                ? (aIsStronger ? a : b)
                : (aIsStronger ? b : a);
        }

        /// <summary>该家到某王国的**最近据点距离**（取不到位置 ⇒ 返回极大值，排到最后）。</summary>
        private static float DistanceTo(Kingdom enemy, List<CampaignVec2> homes)
        {
            float best = float.MaxValue;
            try
            {
                var fiefs = enemy?.Fiefs;
                if (fiefs == null) return best;
                foreach (var t in fiefs)
                {
                    var s = t?.Settlement;
                    if (s == null) continue;
                    foreach (var h in homes)
                    {
                        float d = s.Position.Distance(h);
                        if (d < best) best = d;
                    }
                }
            }
            catch { /* 取敌方据点失败 ⇒ 落极大值（不阻碍其余国排序） */ }
            return best;
        }

        private static int FiefCount(Kingdom k)
        {
            try { return k?.Fiefs?.Count() ?? 0; }
            catch { return 0; }
        }

        /// <summary>
        /// 一句话理由 ＝ **具体进攻方向**（**2026-10-07 用户口径**：只报国名"都不说明白怎么选"）——
        /// 列出目标国里**符合本档矛头**、且**离该家封地最近**的前 3 处据点（带类型：城市／城堡）。
        ///
        /// ⚠️ 刻意**不再提"该家主张的档位"**：档位是**已经定下来**的，裁决屏上再出现"主张建设"只会打架
        /// （用户 2026-10-07 实测反馈："袭击已定，这里怎么还能有建设的"）。
        /// 无方向（和平期）⇒ 明说；取不到据点 ⇒ 回落"只有国名"的短理由（**不留空**）。
        /// </summary>
        private static string ReasonOf(Clan clan, Kingdom target, MobilizationLevel level)
        {
            if (target == null)
                return Localizer.Pick("和平期不设对外方向（与既有口径一致）",
                                      "No direction set in peacetime (existing rule)");

            var homes = HomesOf(clan);
            var points = new List<Settlement>();
            try
            {
                var all = Settlement.All;
                if (all != null)
                {
                    foreach (var s in all)
                    {
                        if (s == null || s.MapFaction != target) continue;
                        if (!DraftGenerator.IsSettlementMatchingKind(s, level)) continue;
                        points.Add(s);
                    }
                }
            }
            catch { /* 取据点失败 ⇒ 走下面"只有国名"的短理由 */ }

            if (points.Count == 0)
                return Localizer.Pick($"方向：{target.Name}", $"Direction: {target.Name}");

            var picked = points
                .OrderBy(s => NearestHomeDistance(s, homes))
                .Take(3)
                .Select(s => $"{s.Name}（{DraftGenerator.KindLabelOf(s)}）")
                .ToList();

            return Localizer.Pick(
                $"建议先取：{string.Join("、", picked)}",
                $"Suggested first: {string.Join(", ", picked)}");
        }

        /// <summary>该家封地重心（`Clan.Fiefs` 的元素是 **Town**）；取不到 ⇒ 空表（距离退化为 0）。</summary>
        private static List<CampaignVec2> HomesOf(Clan clan)
        {
            var homes = new List<CampaignVec2>();
            try
            {
                var fiefs = clan?.Fiefs;
                if (fiefs != null)
                {
                    foreach (var t in fiefs)
                    {
                        var s = t?.Settlement;
                        if (s != null) homes.Add(s.Position);
                    }
                }
            }
            catch { /* 取封地失败 ⇒ 空表 */ }
            return homes;
        }

        /// <summary>据点离该家封地的**最近距离**；无封地 ⇒ 0（保持原序，不偏袒任何一处）。</summary>
        private static float NearestHomeDistance(Settlement s, List<CampaignVec2> homes)
        {
            if (homes == null || homes.Count == 0) return 0f;
            float best = float.MaxValue;
            try
            {
                foreach (var h in homes)
                {
                    float d = s.Position.Distance(h);
                    if (d < best) best = d;
                }
            }
            catch { return 0f; }
            return best;
        }
    }
}
