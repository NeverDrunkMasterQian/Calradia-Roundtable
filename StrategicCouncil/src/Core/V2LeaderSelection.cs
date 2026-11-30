using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 三批 · 带兵/军团长选型**（P-LEAD 已过：原生
    /// `HeroSpawnCampaignBehavior.GetBestAvailableCommander(Clan)` 为 private Hero 入口）。
    ///
    /// 只改“选谁带兵”，不动“带多少兵/兵从哪来”。玩家家族永远豁免。
    /// </summary>
    public static class V2LeaderSelection
    {
        /// <summary>家族部队：医术/战术/管理优先，统御/工程次要。</summary>
        public static Hero SelectForClan(Clan clan)
            => Select(clan, forArmy: false, requireIdle: true);

        /// <summary>军团长：战术/统御/工程优先，医术/管理次要；必须有队伍。</summary>
        public static Hero SelectForArmy(Kingdom kingdom, KingdomState state, Kingdom enemy, out Clan clan)
        {
            clan = null;
            if (kingdom == null || enemy == null) return null;

            var assignments = state?.ClanFrontAssignments?
                .Where(a => a != null && a.EnemyKingdomId == enemy.StringId
                            && (V2FrontRole)a.Role == V2FrontRole.Main)
                .Select(a => FindClan(a.ClanId))
                .Where(c => c != null && c != Clan.PlayerClan && !RoundtableEngine.IsMercenaryClan(c))
                .Distinct()
                .ToList();

            if (assignments == null || assignments.Count == 0)
            {
                assignments = kingdom.Clans
                    .Where(c => c != null && c != Clan.PlayerClan && !RoundtableEngine.IsMercenaryClan(c))
                    .ToList();
            }

            Hero best = null;
            float bestScore = float.MinValue;
            foreach (var c in assignments)
            {
                var h = Select(c, forArmy: true, requireIdle: false);
                if (h == null) continue;
                float score = Score(h, forArmy: true);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = h;
                    clan = c;
                }
            }
            return best;
        }

        public static float Score(Hero hero, bool forArmy)
        {
            if (hero == null) return float.MinValue;
            int tactics = hero.GetSkillValue(DefaultSkills.Tactics);
            int leadership = hero.GetSkillValue(DefaultSkills.Leadership);
            int engineering = hero.GetSkillValue(DefaultSkills.Engineering);
            int medicine = hero.GetSkillValue(DefaultSkills.Medicine);
            int steward = hero.GetSkillValue(DefaultSkills.Steward);

            if (forArmy)
                return tactics * 1.0f + leadership * 1.0f + engineering * 1.0f
                     + medicine * 0.5f + steward * 0.5f;
            return medicine * 1.0f + tactics * 1.0f + steward * 1.0f
                 + leadership * 0.5f + engineering * 0.5f;
        }

        private static Hero Select(Clan clan, bool forArmy, bool requireIdle)
        {
            if (clan == null || clan == Clan.PlayerClan) return null;

            Hero best = null;
            float bestScore = float.MinValue;
            foreach (var h in clan.AliveLords)
            {
                if (h == null || !h.IsAlive || !h.IsActive || h.IsPrisoner) continue;
                if (h.GovernorOf != null) continue;
                if (requireIdle && h.PartyBelongedTo != null) continue;
                if (forArmy && h.PartyBelongedTo == null) continue;   // 军团长必须有队伍
                if (!forArmy && !h.CanLeadParty()) continue;

                float score = Score(h, forArmy);
                if (best == null || score > bestScore + 0.001f)
                {
                    best = h; bestScore = score; continue;
                }

                // 平局（≤10%）比单手/双手/长杆，取最高者。
                if (Math.Abs(score - bestScore) <= Math.Max(1f, bestScore * 0.10f))
                {
                    int a = Math.Max(h.GetSkillValue(DefaultSkills.OneHanded),
                              Math.Max(h.GetSkillValue(DefaultSkills.TwoHanded),
                                       h.GetSkillValue(DefaultSkills.Polearm)));
                    int b = Math.Max(best.GetSkillValue(DefaultSkills.OneHanded),
                              Math.Max(best.GetSkillValue(DefaultSkills.TwoHanded),
                                       best.GetSkillValue(DefaultSkills.Polearm)));
                    if (a > b) { best = h; bestScore = score; }
                }
            }
            return best;
        }

        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c != null && c.StringId == id);
    }
}
