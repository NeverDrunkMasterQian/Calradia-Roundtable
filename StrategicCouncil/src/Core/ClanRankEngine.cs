using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **寡头 · 望族榜**（**2026-10-04 政体大修 · 批二 · 步①**；设计见
    /// `docs/design/变更案-2026-10-04-政体大修.md` §九）。
    ///
    /// **用户口径**（原话）："在骑砍2里，家族封地固然影响一个家族的实力名望，但是更重要的我认为其实是**家族人数**，
    /// 人数越多越充足的家族，总体来说战斗力更强，那么自然的在王国内的名望会更高。"
    /// ⇒ 望族分 ＝ **存活成员总数 ×3 ＋ 可调用人数 ×2 ＋ 可用部队数（家族等级）×1 ＋ 当前影响力 ÷500**。
    ///
    /// **三项主力之外单列影响力项**的理由（用户点名）：原生有"家族成员补充"机制（各家族都会触发）
    /// ⇒ 人数会**周期性跳变**，只按人数排榜会**权重失稳**；影响力是慢变量，用来稳住次序。
    ///
    /// **可调用人数** ＝ 成员总数 − 封地数（下限 0）：守封地要留人，剩下的才是机动人力。
    /// **封地** ＝ 城镇＋城堡（村庄不算 —— 与分封口径一致）。
    ///
    /// ⚠️ **本类只回答"谁是望族"**（榜 ＋ 可见性 ＋ 易席留痕），**不改任何议事行为**
    /// —— 三族共治本体（提案权／表决／附议搁置／君恩两段锁）是**步②**。
    /// </summary>
    public static class ClanRankEngine
    {
        // ── 权重（用户公式；常量单列，改一处全表变）──────────────────────────

        /// <summary>存活成员总数的权重（第一优先 —— 用户："首先是人数总数"）。</summary>
        public const int MemberWeight = 3;

        /// <summary>可调用人数的权重（第二优先）。</summary>
        public const int CallableWeight = 2;

        /// <summary>可用部队数（＝家族等级 `Clan.Tier`）的权重（第三优先）。</summary>
        public const int TierWeight = 1;

        /// <summary>影响力归一：每 500 影响力折 1 分（**抗"成员补充"失稳的稳定项**）。</summary>
        public const float InfluencePerPoint = 500f;

        /// <summary>望族席位数（用户口径：实力排名前三）。</summary>
        public const int Seats = 3;

        // ── 君恩两段锁的门槛（**步②** 的规则；放这里是为了与"望族"同一数据源）──

        /// <summary>A 段：君恩 ≥ 此值 ⇒ 该望族**票跟随皇室、不能拒绝**（用户："亏欠了君恩…只能跟随皇室的决定"）。</summary>
        public const int FavorBindThreshold = 3;

        /// <summary>B 段：君恩 ≥ 此值 ⇒ **功高震主**（用户："持有大量君恩…皇室也不能违背望族的意愿强行推行国策"）。</summary>
        public const int FavorDominanceThreshold = 8;

        /// <summary>本机制是否在该国生效（读档案：只寡头为 true ⇒ 不按枚举名写死）。</summary>
        public static bool IsOligarchy(Kingdom kingdom)
            => kingdom != null && RoundtableEngine.GetGovernment(kingdom).ThreeClanRule;

        // ── 数值（纯函数；可单测）────────────────────────────────────────────

        /// <summary>存活成员总数。</summary>
        public static int MemberCountOf(Clan clan)
            => clan?.Heroes == null ? 0 : clan.Heroes.Count(h => h != null && h.IsAlive);

        /// <summary>封地数（**城镇＋城堡**；村庄不算）。</summary>
        public static int FiefCountOf(Clan clan)
            => clan?.Settlements == null ? 0 : clan.Settlements.Count(s => s != null && (s.IsTown || s.IsCastle));

        /// <summary>可调用人数 ＝ 成员总数 − 封地数（下限 0）。</summary>
        public static int CallableCountOf(Clan clan)
            => Math.Max(0, MemberCountOf(clan) - FiefCountOf(clan));

        /// <summary>望族分（**纯算式**：`PowerScore(Clan)` 委托到这里 ⇒ **可单测**，把用户公式钉死）。</summary>
        public static float PowerScore(int members, int callable, int tier, float influence)
            => members * MemberWeight
             + Math.Max(0, callable) * CallableWeight
             + tier * TierWeight
             + influence / InfluencePerPoint;

        /// <summary>望族分（用户公式；权重是上面的常量）。</summary>
        public static float PowerScore(Clan clan)
            => clan == null ? 0f
               : PowerScore(MemberCountOf(clan), CallableCountOf(clan), clan.Tier, clan.Influence);

        /// <summary>望族三席（降序；不足三家 ⇒ 有几家算几家；同分按 StringId 定序 **防每日抖动**）。</summary>
        public static List<Clan> TopClans(Kingdom kingdom, int seats = Seats)
            => kingdom?.Clans == null
                ? new List<Clan>()
                : kingdom.Clans.Where(c => c != null)
                               .OrderByDescending(PowerScore)
                               .ThenBy(c => c.StringId, StringComparer.Ordinal)
                               .Take(Math.Max(1, seats))
                               .ToList();

        /// <summary>该国第 N 席（1 起；不在国中 ⇒ 0）。</summary>
        public static int RankOf(Kingdom kingdom, Clan clan)
        {
            if (kingdom?.Clans == null || clan == null) return 0;
            var ordered = kingdom.Clans.Where(c => c != null)
                                       .OrderByDescending(PowerScore)
                                       .ThenBy(c => c.StringId, StringComparer.Ordinal)
                                       .ToList();
            int idx = ordered.FindIndex(c => c == clan);
            return idx < 0 ? 0 : idx + 1;
        }

        /// <summary>与"第三席"的分差（已在席 ⇒ 0）—— 用来告诉玩家"差多少进三席"。</summary>
        public static float ScoreGapToSeat(Kingdom kingdom, Clan clan)
        {
            var top = TopClans(kingdom);
            if (clan == null || top.Count == 0) return 0f;
            if (top.Contains(clan)) return 0f;
            return Math.Max(0f, PowerScore(top[top.Count - 1]) - PowerScore(clan));
        }

        /// <summary>榜文（会议头/日志）：`A(34.2)／B(28.9)／C(25.0)｜你家第 4`。</summary>
        public static string DescribeTop(Kingdom kingdom, int seats = Seats)
        {
            var top = TopClans(kingdom, seats);
            if (top.Count == 0) return Localizer.Pick("无", "none");
            string list = string.Join("／", top.Select(c => $"{c.Name}({PowerScore(c):F1})"));
            var me = Clan.PlayerClan;
            string mine = me != null && me.Kingdom == kingdom
                ? Localizer.Pick($"｜你家第 {RankOf(kingdom, me)}", $" | yours #{RankOf(kingdom, me)}")
                : string.Empty;
            return list + mine;
        }

        /// <summary>
        /// 政治生态页的一行（**非寡头 或 玩家不在国中 ⇒ 空串** ⇒ 关态文案逐字同旧）。
        /// 与案一/案二开关**无关**（这是政体层信息），故由调用方接在 `LedgerSummary` **之外**。
        /// </summary>
        public static string OligarchySummaryForPlayer()
        {
            var me = Clan.PlayerClan;
            var kingdom = me?.Kingdom;
            if (me == null || kingdom == null || !IsOligarchy(kingdom)) return string.Empty;

            var top = TopClans(kingdom);
            if (top.Count == 0) return string.Empty;

            int rank = RankOf(kingdom, me);
            bool seated = rank >= 1 && rank <= top.Count;
            string seats = string.Join("／", top.Select((c, i) => $"{i + 1}.{c.Name}({PowerScore(c):F1})"));
            string delta = seated
                ? Localizer.Pick("（在席）", " (seated)")
                : Localizer.Pick($"（差 {ScoreGapToSeat(kingdom, me):F1} 分进三席）", $" ({ScoreGapToSeat(kingdom, me):F1} behind the 3rd)");
            return Localizer.Pick($"\n\n【望族三席】{seats}｜你家第 {rank}（{PowerScore(me):F1}）{delta}",
                                  $"\n\n[Oligarchy seats] {seats} | yours #{rank} ({PowerScore(me):F1}){delta}");
        }

        // ── 易席留痕（每日；**内存态基线** ⇒ 不新增存档字段）────────────────────

        /// <summary>上一次的席次序列（换局/读档后为空 ⇒ 首日静默，不误报）。键＝王国 StringId。</summary>
        private static readonly Dictionary<string, string> LastTop = new Dictionary<string, string>();

        /// <summary>
        /// 每日调用：望族席有更替 ⇒ **点名留痕**（"分量感"的一部分：让玩家看到
        /// "家族实力 ＝ 政治地位"在动）。非寡头 ⇒ 什么都不做。
        /// </summary>
        public static void NoteReshuffle(Kingdom kingdom)
        {
            if (!IsOligarchy(kingdom) || kingdom?.Clans == null) return;
            var top = TopClans(kingdom);
            if (top.Count == 0) return;

            string now = string.Join("|", top.Select(c => c.StringId));
            if (LastTop.TryGetValue(kingdom.StringId, out string before) && before != now)
            {
                var beforeIds = before.Split('|');
                var beforeClans = beforeIds
                    .Select(id => Clan.All.FirstOrDefault(c => c != null && c.StringId == id))
                    .Where(c => c != null).ToList();
                var inClans = top.Where(c => !beforeIds.Contains(c.StringId)).ToList();
                var outClans = beforeClans.Where(c => !top.Contains(c)).ToList();
                if (inClans.Count > 0 || outClans.Count > 0)
                {
                    RoundtableDiagnostics.Log(
                        $"[寡头] 望族易席：进 {string.Join("／", inClans.Select(c => $"{c.Name}({PowerScore(c):F1})"))}"
                        + $"｜出 {string.Join("／", outClans.Select(c => $"{c.Name}({PowerScore(c):F1})"))}"
                        + $"｜新三席 {string.Join("／", top.Select(c => $"{c.Name}({PowerScore(c):F1})"))}");
                    if (kingdom == Clan.PlayerClan?.Kingdom)
                    {
                        RoundtableDiagnostics.Notify(Localizer.Pick(
                            $"[寡头] 望族易席：{string.Join("／", top.Select(c => c.Name))}",
                            $"[Oligarchy] Seats now: {string.Join(" / ", top.Select(c => c.Name))}"));
                    }
                }
            }
            LastTop[kingdom.StringId] = now;
        }

        /// <summary>换局/读档复位（由 `RoundtableSessionReset` 调用；防旧局基线带进本局）。</summary>
        public static void ResetSessionStatics() => LastTop.Clear();
    }
}
