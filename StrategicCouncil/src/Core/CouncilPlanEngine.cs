using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;   // Town / Settlement
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>**一条会前预案**（一家一份：这家建议往哪里打）。</summary>
    public sealed class CouncilPlan
    {
        /// <summary>提案家族的 StringId。</summary>
        public string ClanId;

        /// <summary>家族名（标题左半："家族名 · 族长名"）。</summary>
        public string ClanName;

        /// <summary>族长名（标题右半；取不到时标题只显示家族名）。</summary>
        public string LeaderName;

        /// <summary>该家**自家主张的档位**（来自 `DraftGenerator.GetClanProposal`；**仅供引擎参考，不上屏**——
        /// 档位已定，屏上再出现"主张建设"会与已定档位打架，用户 2026-10-07 口径）。</summary>
        public MobilizationLevel PreferredLevel;

        /// <summary>**建议的具体进攻点**（≤ `MaxPoints` 个，**可跨宣战国**；类型严格随档位）。</summary>
        public List<Settlement> Suggested = new List<Settlement>();

        /// <summary>主目标国（＝首个建议据点的所属国；日志用）。</summary>
        public Kingdom Target;

        /// <summary>右列文本："国 · 地1 · 地2 ｜ 国2 · 地3"（按国分组）。</summary>
        public string TargetLine = "";

        /// <summary>底部详情：**为什么**打这几处。</summary>
        public string Reason = "";
    }

    /// <summary>
    /// **会前预案引擎**（**2026-10-06 立 · 2026-10-07 按用户口径重写**）。
    ///
    /// **它解决什么**：玩家是君主时，决议流程是"**先定档位 → 再定方向**"，而定完档位**立刻要选方向**
    /// —— 各家总不能等君主一点档位就瞬间想好。故**开会即预算**：每家**会前**备好自己的方案，
    /// 君主定档位后**直接列出来**裁决。
    ///
    /// **每家给什么**（2026-10-07 用户口径）：
    ///   · 标题＝**家族名 · 族长名**；右列＝**具体进攻的目标国 · 目标领地（≤3 个，若有多个可多列）**；
    ///     详情＝**为什么打这几处**；
    ///   · **目标类型严格跟档位**（袭击→城堡、远征→城市、骚扰→城/堡；判据用
    ///     `DraftGenerator.IsSettlementMatchingKind`，**只有这一处尺子**）；
    ///   · **单国还是多国由战局决定**：有复数宣战国 ⇒ 一家的目标**可以跨多国**（主国不足 3 处时由次国补）；
    ///     只有一个宣战国 ⇒ 自然只出一国（用户口径："如果只有一个宣战国家，进攻方向自然也只能有一个国家"）。
    ///
    /// **谁有席位**（按政体分流；**2026-10-07 订正** —— "各个政体不同，这是玩家最容易感觉到差距的地方"）：
    ///   · **专制：四条** —— 影响力前四的「**派系及家族**」（派系优先、每派一条；不足由独立家族补齐；
    ///     **统治家族不进榜** ⇒ 君主是裁决者，不给自己提案）（用户口径："专制给四条建议，
    ///     玩家是君主的时候看到排名一二三四名的**派系及家族**的提案"）；
    ///   · 寡头：**影响力 Top 3**（⚠️ 原为 Top 2 —— 用户口径："**二选一容易出现同分 BUG**" ⇒ 三选一）；
    ///   · 共和：Top 3；
    ///   · 联邦：**各派系各 1 条**（取派内影响力最高者）。
    ///
    /// ⚠️ **2026-10-07（中型工程 · 用户口径"直接上"）**：本引擎**不再只服务玩家** ——
    /// **AI 世界也跑"各家提案 → 君主裁决"**（见 `AiVerdict`：AI 决议的**方向**取自被采纳的那一家之议）；
    /// 唯一例外是**专制 AI**（用户口径："专制如果是 AI 应该是君主视档位代价等自定，**复用老逻辑，不用动**"
    /// ⇒ `AiVerdict` 对它返回 null）。**档位**决策两边都不走本引擎（档位先定、方向后议）。
    ///
    /// ⚠️ **缓存口径**：按 `王国 + 档位` 缓存（同一场会议反复翻看不重算）；**每次开会覆盖**
    /// （`Reset` 由 `TriggerCouncil` 调用）⇒ 天然新鲜；换局/读档 `ResetAll`（见 `RoundtableSessionReset`）。
    /// ⚠️ **和平期无方向**（`Suggested` 空）：与 `FindWeakestEnemy` 第三遍同口径 —— 不开战就不指定对外目标。
    /// </summary>
    public static class CouncilPlanEngine
    {
        /// <summary>**上限三个目标**（用户 2026-10-07 口径：一家的建议最多列 3 个据点）。</summary>
        private const int MaxPoints = 3;

        /// <summary>**专制席位数**（用户 2026-10-07 口径：专制给**四条**建议 —— 前四的「派系及家族」）。</summary>
        private const int AutocracySeats = 4;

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
        /// 界面在"档位已定、待定方向"那一刻调它。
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

        /// <summary>真正算一遍：谁有席位 × 各自的建议进攻点。</summary>
        private static List<CouncilPlan> Build(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            var plans = new List<CouncilPlan>();
            bool offensive = DraftGenerator.IsOffensive(level);

            foreach (var clan in Seats(kingdom, state))
            {
                if (clan == null) continue;
                var preferred = DraftGenerator.GetClanProposal(kingdom, clan);
                bool bold = (int)preferred > (int)level;   // 主张比当前更进攻 ⇒ 敢打硬的
                var points = offensive ? PickPoints(kingdom, clan, level, bold) : new List<Settlement>();

                plans.Add(new CouncilPlan
                {
                    ClanId = clan.StringId,
                    ClanName = clan.Name?.ToString() ?? "",
                    LeaderName = clan.Leader?.Name?.ToString() ?? "",
                    PreferredLevel = preferred,
                    Suggested = points,
                    Target = points.Count > 0 ? points[0].MapFaction as Kingdom : null,
                    TargetLine = BuildTargetLine(points),
                    Reason = ReasonOf(points, level, bold),
                });
            }
            return plans;
        }

        /// <summary>
        /// **谁有席位**（按政体分流）。取不到政体时按专制（最保守的退化）。
        /// ⚠️ 寡头是 **Top 3**（**2026-10-07 用户口径**：二选一容易出现**同分 BUG**）。
        /// </summary>
        private static List<Clan> Seats(Kingdom kingdom, KingdomState state)
        {
            var gov = RoundtableEngine.GetGovernment(kingdom)?.Type ?? GovernmentType.Autocracy;
            // **2026-10-09 用户口径**：**雇佣兵家族不参与各家之议**（"除了国策都不应该对雇佣兵家族有关"）——
            // 它照旧打仗（国策保留），但不进议事席位。
            //
            // **2026-10-18 用户实测（"我自己是君主，意见条目里为什么会有我自己的提案"）**：
            // **君主是裁决者，不给自己提案** ⇒ 玩家是君主时把**玩家家族**从席位里去掉。
            // （专制分支早已跳过统治家族，寡头/共和/联邦三条分支此前**漏了**这条 ⇒ 玩家自己的家族混进提案列。）
            bool playerIsRuler = RoundtableEngine.IsPlayerRuler(kingdom);
            var byInfluence = kingdom.Clans?
                .Where(c => c?.Leader != null && !RoundtableEngine.IsMercenaryClan(c)
                    && !(playerIsRuler && c == Clan.PlayerClan))
                .OrderByDescending(c => c.Influence)
                .ToList() ?? new List<Clan>();

            switch (gov)
            {
                case GovernmentType.Federation:
                {
                    // 联邦：**各派系各 1 条**（取派内影响力最高者）；无派系时落回 Top 2。
                    // ⚠️ 2026-10-07：**按派系份量（派内影响力之和）降序** —— 顺序即"谁的分量重"，
                    //    这样 `plans[0]` 恒为**最强一家之议**（`AiVerdict` 依赖该口径；别改成原顺序）。
                    var seats = new List<Clan>();
                    var fedFactions = (state?.Factions ?? new List<ClanFaction>())
                        .OrderByDescending(f => FactionInfluence(f, byInfluence))
                        .ToList();
                    foreach (var f in fedFactions)
                    {
                        var pick = byInfluence.FirstOrDefault(c =>
                            f.MemberClanIds != null && f.MemberClanIds.Contains(c.StringId));
                        if (pick != null && !seats.Contains(pick)) seats.Add(pick);
                    }
                    if (seats.Count == 0) seats = byInfluence.Take(2).ToList();
                    return seats;
                }
                case GovernmentType.Oligarchy:
                    // 寡头：**Top 3**（原 Top 2 ⇒ 用户 2026-10-07：二选一易同分，改三选一）。
                    return byInfluence.Take(3).ToList();
                case GovernmentType.Senate:
                    // 共和：一人一票的元老院 ⇒ Top 3（用户 2026-10-07 确认"没问题"）。
                    return byInfluence.Take(3).ToList();
                default:
                {
                    // **专制（2026-10-07 用户口径）**：给**四条建议** —— "玩家是君主的时候看到排名
                    // 一二三四名的**派系及家族**的提案"。
                    // 口径：**派系优先**（每派一条，代表＝派内影响力最高者，**跳过统治家族** ——
                    // 君主是裁决者、不给自己提案），派系按**派内影响力之和**降序；
                    // 不足四条 ⇒ 由**未入榜的独立家族**按影响力补齐（同样跳过统治家族）。
                    // ⚠️ 旧实现是"君主 ＋ 头号重臣"两条 ⇒ 用户 2026-10-07 改为**四条**。
                    // ⚠️ **AI 侧不走这里**（AI 专制君主自定方向：`AiVerdict` 返回 null ⇒ 旧逻辑）。
                    var seats = new List<Clan>();
                    var autFactions = (state?.Factions ?? new List<ClanFaction>())
                        .OrderByDescending(f => FactionInfluence(f, byInfluence))
                        .ToList();
                    foreach (var f in autFactions)
                    {
                        if (seats.Count >= AutocracySeats) break;
                        var pick = byInfluence.FirstOrDefault(c =>
                            c != kingdom.RulingClan
                            && f.MemberClanIds != null && f.MemberClanIds.Contains(c.StringId));
                        if (pick != null && !seats.Contains(pick)) seats.Add(pick);
                    }
                    foreach (var c in byInfluence)
                    {
                        if (seats.Count >= AutocracySeats) break;
                        if (c != kingdom.RulingClan && !seats.Contains(c)) seats.Add(c);
                    }
                    return seats;
                }
            }
        }

        /// <summary>
        /// **AI 君主的裁决**（**2026-10-07 用户口径 · 中型工程**："直接上你说的中型工程"）：
        /// **AI 世界也跑"各家提案 → 君主裁决"** —— AI 决议的**方向**不再由 AI 自选，
        /// 而是取自**被采纳的那一家之议**（`plans[0]`）。
        ///
        /// 与玩家侧**共用同一份** `PlansFor`（**单一数据源**：同一场会议、同一批席位、同一批提案），
        /// 差别只在"谁拍板"，且**各政体的差别体现在席位构成上**（用户 2026-10-07：
        /// "各个政体不同，这是玩家最容易感觉到差距的地方"）：
        ///   · **专制** ⇒ **null**（**用户口径**："专制如果是 AI 应该是君主视档位代价等自定，
        ///     **复用老逻辑，不用动**" ⇒ AI 专制君主自定方向，不裁决各家）；
        ///   · **寡头** ⇒ 三席之首（份量最重那一席）之议 —— 三席共治下**权柄在首席**；
        ///     "三席投入多者胜"另由 `OligarchyRule` 在**通过门槛**上把住，此处只定**方向**；
        ///   · **共和** ⇒ **最大派系**之议（`FactionVoteDecides` 口径：派系表决）；无派系 ⇒
        ///     席位落回 Top3，首条即最强家族之议（与皇室裁决同向）；
        ///   · **联邦** ⇒ **最强派系**（派内影响力之和最大）之议；无派系 ⇒ 落回 Top2。
        ///
        /// ⚠️ **返回 null 是安全阀**：调用方（`RoundtableEngine.Council`）拿不到提案就不传目标国 ⇒
        /// `DraftGenerator.PickAiTargets` 逐字走原逻辑（族性/就近）⇒ **零回归**。
        /// ⚠️ 条件里的 `IsOffensive` 与 `PlansFor` 同源：非进攻档（建设/防御）本就没有方向可议。
        /// </summary>
        public static CouncilPlan AiVerdict(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            if (kingdom == null || state == null || !DraftGenerator.IsOffensive(level)) return null;

            var gov = RoundtableEngine.GetGovernment(kingdom)?.Type ?? GovernmentType.Autocracy;
            if (gov == GovernmentType.Autocracy) return null;   // 专制 ⇒ 君主自定（用户口径：复用老逻辑）

            var plans = PlansFor(kingdom, state, level);
            if (plans == null || plans.Count == 0) return null;

            // **席位已按份量降序**（寡头/共和＝影响力；联邦/专制＝派系之和）⇒ 首条即"最强一家之议"。
            return plans[0];
        }

        /// <summary>**派系份量** ＝ 派内成员**影响力之和**（取不到成员 ⇒ 0）。排序与"谁最强"共用一处口径。</summary>
        private static float FactionInfluence(ClanFaction f, List<Clan> byInfluence)
        {
            if (f == null || byInfluence == null) return 0f;
            float sum = 0f;
            try
            {
                foreach (var c in byInfluence)
                {
                    if (c?.StringId == null) continue;
                    if (f.MemberClanIds != null && f.MemberClanIds.Contains(c.StringId)) sum += c.Influence;
                }
            }
            catch { /* 取影响力失败 ⇒ 0（排序退化，不影响正确性） */ }
            return sum;
        }

        /// <summary>
        /// **建议的具体进攻点**（**2026-10-07 用户口径**）：在所有**宣战国**里取**符合本档矛头**的据点，
        /// 按"**国就近 → 组内就近**"排，最多 `MaxPoints` 个；**主国不足则由次国补** ⇒
        /// 有复数宣战国时"多国目标"自然出现，只有一个宣战国时自然只出一国。
        /// `bold`（胆略：用该家自家主张档位反推）⇒ 在**最近的两国**之间取**强国（封地多）优先**。
        /// 和平期（无宣战国）⇒ 空表（不指定对外目标，与既有口径一致）。
        /// </summary>
        private static List<Settlement> PickPoints(Kingdom kingdom, Clan clan, MobilizationLevel level, bool bold)
        {
            var result = new List<Settlement>();
            var enemies = Kingdom.All?
                .Where(k => k != null && k != kingdom && kingdom.IsAtWarWith(k))
                .ToList() ?? new List<Kingdom>();
            if (enemies.Count == 0) return result;

            var homes = HomesOf(clan);

            // 每国的候选据点（**类型严格随档位**：袭击=城堡、远征=城市、骚扰=城/堡）
            var perEnemy = new List<(Kingdom Enemy, List<Settlement> Points, float Dist)>();
            foreach (var e in enemies)
            {
                var pts = new List<Settlement>();
                try
                {
                    var all = Settlement.All;
                    if (all != null)
                    {
                        foreach (var s in all)
                        {
                            if (s == null || s.MapFaction != e) continue;
                            if (!DraftGenerator.IsSettlementMatchingKind(s, level)) continue;
                            pts.Add(s);
                        }
                    }
                }
                catch { /* 取据点失败 ⇒ 该国按"无候选"跳过 */ }

                if (pts.Count == 0) continue;   // 该国没有本档可打的据点 ⇒ 不进候选
                pts.Sort((a, b) => NearestHomeDistance(a, homes).CompareTo(NearestHomeDistance(b, homes)));
                perEnemy.Add((e, pts, NearestHomeDistance(pts[0], homes)));
            }
            if (perEnemy.Count == 0) return result;

            // 国排序：就近升序；`bold` ⇒ 在最近两国间**强国优先**（敢打硬骨头）
            perEnemy.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            if (bold && perEnemy.Count >= 2)
            {
                if (FiefCount(perEnemy[0].Enemy) < FiefCount(perEnemy[1].Enemy))
                {
                    var t = perEnemy[0];
                    perEnemy[0] = perEnemy[1];
                    perEnemy[1] = t;
                }
            }

            // 依次取（主国取满则由次国补），最多 MaxPoints 个
            foreach (var g in perEnemy)
            {
                foreach (var s in g.Points)
                {
                    if (result.Count >= MaxPoints) break;
                    result.Add(s);
                }
                if (result.Count >= MaxPoints) break;
            }
            return result;
        }

        /// <summary>
        /// 右列文本：按国分组 —— `国 · 地1 · 地2 ｜ 国2 · 地3`（多国时用 `｜` 分隔；单国时无分隔符）。
        /// </summary>
        private static string BuildTargetLine(List<Settlement> points)
        {
            if (points == null || points.Count == 0) return "";

            var groups = new List<string>();
            Kingdom current = null;
            var parts = new List<string>();
            foreach (var s in points)
            {
                var k = s.MapFaction as Kingdom;
                if (k != current)
                {
                    if (current != null) groups.Add(string.Join(" · ", parts));
                    parts.Clear();
                    parts.Add(k?.Name?.ToString() ?? "");
                    current = k;
                }
                parts.Add(s.Name?.ToString() ?? "");
            }
            groups.Add(string.Join(" · ", parts));
            return string.Join(" ｜ ", groups);
        }

        /// <summary>
        /// 底部详情：**为什么**打这几处（**2026-10-07 用户口径**）。
        /// 口径：以"与我封地相接／就近"为地理依据，按该家的胆略给两种措辞，并**明写本档矛头**
        /// （让"目标类型随档位"这件事在界面上自证）。
        /// </summary>
        private static string ReasonOf(List<Settlement> points, MobilizationLevel level, bool bold)
        {
            if (points == null || points.Count == 0)
                return Localizer.Pick("和平期不设对外方向（与既有口径一致）",
                                      "No direction set in peacetime (existing rule)");

            string kind = DraftGenerator.TargetKindOf(level);
            string why = bold
                ? Localizer.Pick("其势不弱，但与我封地相接 —— 愿为前锋，先拔这几处",
                                 "A strong foe, yet it borders us - we would lead the strike here")
                : Localizer.Pick("其势较弱，宜趁虚先取这几处以固我境",
                                 "The weaker foe - take these first to secure our march");

            return Localizer.Pick($"{why}。（矛头：{kind}）", $"{why}. (Spearhead: {kind})");
        }

        private static int FiefCount(Kingdom k)
        {
            try { return k?.Fiefs?.Count() ?? 0; }
            catch { return 0; }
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
