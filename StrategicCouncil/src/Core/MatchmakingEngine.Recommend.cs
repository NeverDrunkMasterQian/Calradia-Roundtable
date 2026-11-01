using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **婚配推荐**（**2026-11-01 用户口径**）：从“家族对”下钻到“具体男女”，按
    /// `MatchPriority`（门第 ＞ 民族 ＞ 关系 ＞ 年龄差 ＞ 催婚）排序，供**自动媒官**与**媒人台批量撮合**共用。
    ///
    /// 与手动四步向导的关系：
    ///   · 本推荐只收**能自动办**的配对（女方 &lt;40、年龄差 ≤15、双方意愿 ≥0、无军团/战斗/订婚等硬阻断）；
    ///   · 40 岁以上、&gt;15 岁年龄差仍可由玩家走手动向导指定（界面标警告），不在本表里。
    /// </summary>
    public static partial class MatchmakingEngine
    {
        /// <summary>
        /// 列出当前**可办**的具体配对（已排序，最多 <paramref name="max"/> 对；同一家族最多出一人）。
        /// 只含封臣家族：排除统治家族、玩家家族、雇佣兵、无族长家族。
        /// </summary>
        public static List<MarriagePair> BuildRecommendedPairs(Kingdom kingdom, int max = 8)
        {
            var result = new List<MarriagePair>();
            if (!Enabled || kingdom?.RulingClan?.Leader == null || max <= 0) return result;

            var clans = kingdom.Clans
                .Where(c => c?.Leader != null
                            && c != kingdom.RulingClan
                            && c != Clan.PlayerClan
                            && !RoundtableEngine.IsMercenaryClan(c))
                .ToList();

            var candidates = new List<MarriagePair>();
            for (int i = 0; i < clans.Count; i++)
            {
                for (int j = i + 1; j < clans.Count; j++)
                {
                    var a = clans[i];
                    var b = clans[j];
                    if (a == null || b == null) continue;

                    int relation = a.GetRelationWithClan(b);
                    if (relation < BrokerMinRelation) continue;       // 仇家不硬凑
                    if (!CanBroker(kingdom, a, b, out _)) continue;   // 两家至少有一对能成立 + 开关

                    var best = PickBestPair(kingdom, a, b, relation);
                    if (best != null) candidates.Add(best);
                }
            }

            candidates.Sort((x, y) =>
            {
                int c = y.TotalScore.CompareTo(x.TotalScore);
                if (c != 0) return c;
                c = Math.Min(y.WillA, y.WillB).CompareTo(Math.Min(x.WillA, x.WillB));
                if (c != 0) return c;
                return x.Relation.CompareTo(y.Relation);              // 同分：关系越低越优先
            });

            var usedClans = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in candidates)
            {
                if (pair?.A == null || pair.B == null || pair.HA == null || pair.HB == null) continue;
                if (usedClans.Contains(pair.A.StringId) || usedClans.Contains(pair.B.StringId)) continue;
                result.Add(pair);
                usedClans.Add(pair.A.StringId);
                usedClans.Add(pair.B.StringId);
                if (result.Count >= max) break;
            }
            return result;
        }

        /// <summary>
        /// 在两家里挑**总分最高**的一对具体男女；返回 null 表示两家凑不出“自动可办”的配对
        /// （年龄/军团/意愿/族长规则任一不过）。
        /// </summary>
        private static MarriagePair PickBestPair(Kingdom kingdom, Clan a, Clan b, int relation)
        {
            if (a?.Heroes == null || b?.Heroes == null || kingdom?.RulingClan?.Leader == null) return null;

            int rulerRelA = kingdom.RulingClan.Leader.GetRelation(a.Leader);
            int rulerRelB = kingdom.RulingClan.Leader.GetRelation(b.Leader);

            MarriagePair best = null;
            foreach (var ha in a.Heroes)
            {
                if (!IsMarriageable(ha)) continue;
                foreach (var hb in b.Heroes)
                {
                    if (!IsMarriageable(hb)) continue;
                    if (!MatchPriority.IsAutoEligible(ha, hb)) continue;

                    int willA = MatchWillingness.Score(relation, ha.Age, hb.Age, a.Tier, b.Tier, rulerRelA);
                    int willB = MatchWillingness.Score(relation, ha.Age, hb.Age, a.Tier, b.Tier, rulerRelB);
                    if (!MatchWillingness.IsWilling(willA) || !MatchWillingness.IsWilling(willB)) continue;

                    var pair = new MarriagePair
                    {
                        A = a,
                        B = b,
                        HA = ha,
                        HB = hb,
                        WillA = willA,
                        WillB = willB,
                        Relation = relation,
                        DoorScore = MatchPriority.DoorScore(a, b),
                        CultureScore = MatchPriority.CultureScore(a, b),
                        RelationScore = MatchPriority.RelationScore(relation),
                        AgeScore = MatchPriority.AgeGapScore(ha.Age, hb.Age),
                        UrgeScore = MatchPriority.UrgeScore(ha.Age) + MatchPriority.UrgeScore(hb.Age),
                        TotalScore = MatchPriority.TotalScore(a, b, ha, hb),
                    };

                    if (best == null || pair.TotalScore > best.TotalScore) best = pair;
                }
            }
            return best;
        }
    }
}
