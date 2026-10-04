using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 国家战略文化：为每个王国配置独特的战略行为规则（变更案 §5）。
    ///
    /// **重要边界（用户 2026-09-08 决策「只加权不强制」）**：
    /// 本 MOD 从不代行外交决策——不下达宣战/议和指令（代码规范 §五）。因此本类只做两件事：
    ///   1. **约束可选决议档位**：`CanDeclareWar` / `CanRaidVillages` / `PreferredTargetType`；
    ///   2. **加权**原生 AI 的宣战与议和评分：`WarAppetiteMultiplier` / `PeaceScoreModifier` / 战争超时加权。
    ///
    /// **MaxWarDurationDays 到期不会强制撤退、也不会强制议和**——只让议和倾向随时间上升，
    /// 最终仍由原生外交（或玩家）决定是否停战。这是为了避免重蹈 v1.1.0 之前
    /// 「玩家刚议和又被重新宣战、休战形同无效」的覆辙。
    /// </summary>
    public class StrategicCulture
    {
        public string KingdomId { get; set; } = "";
        public string DisplayName { get; set; } = "";

        /// <summary>false＝该国不制定进攻性战略（只能建设/防御）。**只约束决议档位**，不阻止原生外交宣战。</summary>
        public bool CanDeclareWar { get; set; } = true;

        /// <summary>是否以村镇为矛头（骚扰／烧村）。false 则排除骚扰档。</summary>
        public bool CanRaidVillages { get; set; } = true;

        /// <summary>偏好矛头类型：Town / Castle / Village / All。用于目标挑选排序，非硬性限制。</summary>
        public string PreferredTargetType { get; set; } = "All";

        /// <summary>
        /// 目标是否限于邻国。
        /// **已实际生效**（`DraftGenerator.GetTargetCandidates` 用它过滤邻国）——
        /// 2026-09-11 审核修正：原注释写"无邻国判定、仅作数据预留"，早已与实现不符。
        /// 过滤后若为空则放弃该约束（安全兜底，避免无目标可点）。
        /// </summary>
        public bool MustTargetAdjacent { get; set; } = false;

        /// <summary>开战意愿倍数（加权原生宣战评分）。1＝不修正。</summary>
        public float WarAppetiteMultiplier { get; set; } = 1f;

        /// <summary>军团规模倍数（加权规模层）。1＝不修正。</summary>
        public float ArmySizeMultiplier { get; set; } = 1f;

        /// <summary>议和评分修正（正＝更愿和，负＝更难和）。**加权**，不强制。</summary>
        public int PeaceScoreModifier { get; set; } = 0;

        /// <summary>至少攻下多少城才考虑议和；未达成时对议和做负修正（加权）。</summary>
        public int MinFiefsToPeace { get; set; } = 0;

        /// <summary>最大战争持续天数（0＝无限制）。**不强制结束**，仅用于超时后逐步提高议和倾向。</summary>
        public int MaxWarDurationDays { get; set; } = 0;

        /// <summary>战斗力峰值持续天数：超过峰值后议和倾向加速上升（仅加权）。</summary>
        public int PeakFightingDays { get; set; } = 0;

        /// <summary>不忠值累积速率倍数。</summary>
        public float DisloyaltyAccumulationRate { get; set; } = 1f;

        /// <summary>是否先手强权（优先宣战）：提高开战意愿加权。</summary>
        public bool IsFirstStrike { get; set; } = false;

        /// <summary>该国是否处于交战中（与任一王国）。</summary>
        public static bool IsKingdomAtWar(Kingdom kingdom)
            => kingdom != null && Kingdom.All.Any(k => k != kingdom && kingdom.IsAtWarWith(k));
    }

    /// <summary>
    /// 各国战略文化配置（变更案 §5.2 数据表）。
    /// 单一数据源：数据在此，档位过滤在 <see cref="DraftGenerator.GetAvailableResolutions"/>，
    /// 议和加权在 <see cref="StrategicCultureFactory.PeaceWeight"/>，二者共用同一份。
    /// </summary>
    public static class StrategicCultureFactory
    {
        private static readonly Dictionary<string, StrategicCulture> Table = new Dictionary<string, StrategicCulture>
        {
            // 库赛特：草原秋掠——打得快、抢完就走，见好就收
            ["khuzait"] = new StrategicCulture
            {
                KingdomId = "khuzait", DisplayName = "库赛特",
                CanDeclareWar = true, CanRaidVillages = true, PreferredTargetType = "Village",
                WarAppetiteMultiplier = 1.0f, ArmySizeMultiplier = 1.0f, PeaceScoreModifier = -100,
                MaxWarDurationDays = 90, PeakFightingDays = 60, IsFirstStrike = true,
            },
            // 巴旦尼亚：森林守土——不主动挑事，但本土防御极强
            ["battania"] = new StrategicCulture
            {
                KingdomId = "battania", DisplayName = "巴旦尼亚",
                CanDeclareWar = false, CanRaidVillages = false, PreferredTargetType = "Castle",
                MustTargetAdjacent = true,
                WarAppetiteMultiplier = 0.5f, ArmySizeMultiplier = 1.3f, PeaceScoreModifier = 200,
                MaxWarDurationDays = 0, PeakFightingDays = 0, DisloyaltyAccumulationRate = 0.8f,
            },
            // 南帝国：正统复兴——盯着重镇，绝不轻言罢手
            // ⚠️ **键＝原版 Kingdom.StringId，且以日志为准（2026-10-05 二次订正）**：
            //   三个帝国的真实 id 是 **`empire_s`（南） / `empire`（北） / `empire_w`（西）**
            //   —— **不是** `empire_s/north/west`，也不是 `southern_empire` 那一族（**两次都写错过**）。
            //   写错 ⇒ `Get(kingdom)` 取不到 ⇒ **静默**落回中立值，日志只显示"文化 100.0"，
            //   玩家完全看不出"各国行为规则"对帝国三家没生效。判据：日志里 `[战略文化·分配] …id=empire_s…`。
            ["empire_s"] = new StrategicCulture
            {
                KingdomId = "empire_s", DisplayName = "南帝国",
                CanDeclareWar = true, CanRaidVillages = false, PreferredTargetType = "Town",
                WarAppetiteMultiplier = 1.0f, ArmySizeMultiplier = 1.0f, PeaceScoreModifier = -200,
                MaxWarDurationDays = 0, PeakFightingDays = 0,
            },
            // 北帝国：稳健推进——有节制，打到一定程度愿意谈
            ["empire"] = new StrategicCulture
            {
                KingdomId = "empire", DisplayName = "北帝国",
                CanDeclareWar = true, CanRaidVillages = false, PreferredTargetType = "Castle",
                WarAppetiteMultiplier = 1.0f, ArmySizeMultiplier = 1.0f, PeaceScoreModifier = 100,
                MaxWarDurationDays = 120, PeakFightingDays = 60,
            },
            // 西帝国：大军团压境——规模取胜，极难议和
            ["empire_w"] = new StrategicCulture
            {
                KingdomId = "empire_w", DisplayName = "西帝国",
                CanDeclareWar = true, CanRaidVillages = false, PreferredTargetType = "Town",
                WarAppetiteMultiplier = 1.2f, ArmySizeMultiplier = 1.5f, PeaceScoreModifier = -500,
                MaxWarDurationDays = 0, PeakFightingDays = 0,
            },
            // 瓦兰迪亚：骑士劫掠——打邻国、烧村子
            ["vlandia"] = new StrategicCulture
            {
                KingdomId = "vlandia", DisplayName = "瓦兰迪亚",
                CanDeclareWar = true, CanRaidVillages = true, PreferredTargetType = "Castle",
                MustTargetAdjacent = true,
                WarAppetiteMultiplier = 1.0f, ArmySizeMultiplier = 1.0f, PeaceScoreModifier = -50,
                MaxWarDurationDays = 0, PeakFightingDays = 0,
            },
            // 斯特吉亚：雪原消耗——规模大、极能熬，也极难谈和
            ["sturgia"] = new StrategicCulture
            {
                KingdomId = "sturgia", DisplayName = "斯特吉亚",
                CanDeclareWar = true, CanRaidVillages = true, PreferredTargetType = "Town",
                WarAppetiteMultiplier = 1.1f, ArmySizeMultiplier = 1.5f, PeaceScoreModifier = -300,
                MaxWarDurationDays = 180, PeakFightingDays = 90,
            },
            // 阿塞莱：商队之道——抢完就谈，最容易罢手
            ["aserai"] = new StrategicCulture
            {
                KingdomId = "aserai", DisplayName = "阿塞莱",
                CanDeclareWar = true, CanRaidVillages = false, PreferredTargetType = "Village",
                WarAppetiteMultiplier = 1.0f, ArmySizeMultiplier = 1.0f, PeaceScoreModifier = 300,
                MaxWarDurationDays = 0, PeakFightingDays = 0,
            },
            // 诺德：城邦自治——海军立国，守土为主，不轻易远征
            // ⚠️ **2026-10-05 补上**：原表**根本没收录诺德**（日志实证 `[战略文化·分配] ⚠️ 诺德（id=nord）不在文化表内`）
            //   ⇒ 诺德一直**没有自己的行为规则**（政体表有它，所以政体生效、文化不生效，两表不一致才漏出来）。
            //   取**中性偏守**的保守档：不自创极端数值，宁可少给（日后按实测再调）。
            ["nord"] = new StrategicCulture
            {
                KingdomId = "nord", DisplayName = "诺德",
                CanDeclareWar = true, CanRaidVillages = false, PreferredTargetType = "Castle",
                MustTargetAdjacent = true,
                WarAppetiteMultiplier = 1.0f, ArmySizeMultiplier = 1.0f, PeaceScoreModifier = 0,
                MaxWarDurationDays = 0, PeakFightingDays = 0, DisloyaltyAccumulationRate = 1.0f,
            },
        };

        /// <summary>取某王国的战略文化；未配置的国家返回中立默认（不改变任何行为）。</summary>
        public static StrategicCulture Get(Kingdom kingdom)
        {
            var id = kingdom?.StringId;
            if (!string.IsNullOrEmpty(id) && Table.TryGetValue(id, out var c)) return c;

            // 兜底：按**统治家族 id 前缀**再试一次（`clan_empire_s_1` ⇒ `empire_s`）—— 与政体侧同一手法；
            // 三个帝国的键已被写错过两次，有这道兜底就不会再"静默变中立"。
            var prefix = ClanKeyOf(kingdom?.RulingClan?.StringId);
            if (!string.IsNullOrEmpty(prefix) && prefix != id && Table.TryGetValue(prefix, out var byClan))
            {
                WarnCultureLookupMiss(kingdom, id, prefix);
                return byClan;
            }

            WarnCultureLookupMiss(kingdom, id);   // **不静默**（见方法注释）
            return Neutral;
        }

        /// <summary>家族 id → 王国键：<c>clan_empire_s_1</c> ⇒ <c>empire_s</c>；不匹配前缀返回 null。</summary>
        private static string ClanKeyOf(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return null;
            const string p = "clan_";
            if (!clanId.StartsWith(p, StringComparison.Ordinal)) return null;
            var rest = clanId.Substring(p.Length);
            int cut = rest.LastIndexOf('_');
            return cut > 0 ? rest.Substring(0, cut) : rest;
        }

        /// <summary>文化表取不到时的留痕去重集（<c>Get</c> 是热路径）。</summary>
        private static readonly System.Collections.Generic.HashSet<string> CultureLookupWarned =
            new System.Collections.Generic.HashSet<string>();

        /// <summary>
        /// **不静默**（2026-10-04）：文化表键写错时**必须留痕**。
        /// 本项目已经踩过一次：三个帝国的键写成 `southern_empire` 那一写法 ⇒ **八国行为规则与政体双双失效**，
        /// 而日志只显示"文化 100.0"、界面只显示"政体 无（未启用）"，玩家只会以为开关没开。
        /// </summary>
        private static void WarnCultureLookupMiss(Kingdom kingdom, string id, string prefixHit = null)
        {
            if (kingdom == null) return;
            if (prefixHit != null)
            {
                if (CultureLookupWarned.Add(kingdom.StringId))
                    RoundtableDiagnostics.LogError(
                        $"[战略文化·分配] {kingdom.Name}（id={id}）不在文化表内 ⇒ 改按**统治家族前缀** {prefixHit} 命中"
                        + "（请把正确键回填 `StrategicCultureFactory.Table`）");
                return;
            }
            if (CultureLookupWarned.Add(kingdom.StringId))
                RoundtableDiagnostics.LogError(
                    $"[战略文化·分配] ⚠️ {kingdom.Name}（id={id}）**不在文化表内** ⇒ 按中立值处理"
                    + "（该国将没有自己的行为规则：宣战偏好／矛头类型／军团规模／议和倾向全部走默认）。"
                    + "请回填 `StrategicCultureFactory.Table` 的正确键（键必须是原版 Kingdom.StringId）。");
        }

        /// <summary>中立默认：一切为"不修正"，保证未配置的国家行为与加入本系统前完全一致。</summary>
        public static StrategicCulture Neutral => new StrategicCulture();

        /// <summary>
        /// 议和加权值（**只加权，不强制**）：国家基础修正 ＋ 战争超时累积。
        /// 超时部分：超过 PeakFightingDays 后，每多打一天就多一点"该收手了"的倾向，
        /// 但**不会**强制停战——只是让原生外交更倾向于接受议和。
        /// </summary>
        public static float PeaceWeight(Kingdom kingdom, int warDurationDays)
        {
            var culture = Get(kingdom);
            float weight = culture.PeaceScoreModifier;

            // 政体（2026-09-11 执行层）：寡头惜战（+150）、共和保守（+100）——议和倾向整体上移。
            weight += RoundtableEngine.GetGovernment(kingdom).PeaceScoreDelta;

            if (culture.MaxWarDurationDays > 0 && warDurationDays > culture.PeakFightingDays)
            {
                int overtime = warDurationDays - culture.PeakFightingDays;
                weight += overtime * 2f;     // 每天 +2：温和上升，不搞悬崖式强制
            }
            return weight;
        }

        /// <summary>开战意愿加权倍数（先手强权额外加成）。</summary>
        public static float WarAppetiteWeight(Kingdom kingdom)
        {
            var culture = Get(kingdom);
            // 政体（2026-09-11 执行层）：专制更好战（+0.15）、共和最保守（−0.25）。
            // 下限钳到 0，避免"文化本就厌战 + 共和 −0.25"把倍数压成负数（那会翻转加权方向）。
            float appetite = culture.WarAppetiteMultiplier
                             + RoundtableEngine.GetGovernment(kingdom).WarAppetiteDelta;
            if (appetite < 0f) appetite = 0f;
            return appetite * (culture.IsFirstStrike ? 1.15f : 1f);
        }

        /// <summary>偏好矛头类型的目标评分加成（1.25＝该类型据点更受青睐）。</summary>
        public const float PreferredTypeBoost = 1.25f;

        /// <summary>该据点是否属于该国偏好的矛头类型。</summary>
        public static bool IsPreferredType(Kingdom kingdom, Settlement settlement)
        {
            if (settlement == null) return false;
            switch (Get(kingdom).PreferredTargetType)
            {
                case "Town": return settlement.IsTown;
                case "Castle": return settlement.IsCastle;
                case "Village": return settlement.IsVillage;
                default: return false;   // "All" 或未配置 → 无偏好
            }
        }

        /// <summary>目标评分加成：偏好类型 ×1.25，其余不修正。</summary>
        public static float PreferredTargetBoost(Kingdom kingdom, Settlement settlement)
            => IsPreferredType(kingdom, settlement) ? PreferredTypeBoost : 1f;

        /// <summary>
        /// 邻接判定的距离阈值。Bannerlord 没有现成的"王国接壤"API，
        /// 故以两国疆域（据点）之间的最近距离近似。
        /// 仅用于 MustTargetAdjacent 过滤，且调用方保证"过滤后为空则放弃该约束"，
        /// 因此阈值即便偏保守也不会导致无目标可点。
        /// </summary>
        public const float AdjacencyDistance = 120f;

        /// <summary>两国是否接壤（据点最近距离 ≤ 阈值）。</summary>
        public static bool IsAdjacent(Kingdom a, Kingdom b)
        {
            if (a == null || b == null || a == b) return false;
            if (a.Fiefs == null || b.Fiefs == null) return false;

            float best = float.MaxValue;
            foreach (var fa in a.Fiefs)
            {
                var sa = fa?.Settlement;
                if (sa == null) continue;
                foreach (var fb in b.Fiefs)
                {
                    var sb = fb?.Settlement;
                    if (sb == null) continue;
                    float d = sa.GetPosition2D.Distance(sb.GetPosition2D);
                    if (d < best) best = d;
                }
            }
            return best <= AdjacencyDistance;
        }

        /// <summary>
        /// MinFiefsToPeace 未达标时的议和惩罚（负分＝更难谈成）。
        /// 已攻下城数用"我方境内异文化据点数"近似——Bannerlord 据点文化不随占领改变，
        /// 故该近似反映累计征服规模（非本场战争的精确值，属可接受的粗略口径）。
        /// 当前 8 国配置的 MinFiefsToPeace 均为 0，故此函数默认返回 0（不改变行为）。
        /// </summary>
        public static float MinFiefsPeacePenalty(Kingdom kingdom, Kingdom enemy)
        {
            if (kingdom?.Fiefs == null) return 0f;
            var culture = Get(kingdom);
            if (culture.MinFiefsToPeace <= 0) return 0f;

            int captured = 0;
            foreach (var fief in kingdom.Fiefs)
            {
                var s = fief?.Settlement;
                if (s?.Culture == null || kingdom.Culture == null) continue;
                if (s.Culture != kingdom.Culture) captured++;
            }
            return captured >= culture.MinFiefsToPeace ? 0f : -200f;
        }
    }
}
