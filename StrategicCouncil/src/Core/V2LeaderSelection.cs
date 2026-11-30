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

            var mainClans = state?.ClanFrontAssignments?
                .Where(a => a != null && a.EnemyKingdomId == enemy.StringId
                            && (V2FrontRole)a.Role == V2FrontRole.Main)
                .Select(a => FindClan(a.ClanId))
                .Where(c => c != null && c != Clan.PlayerClan && !RoundtableEngine.IsMercenaryClan(c))
                .Distinct()
                .ToList() ?? new List<Clan>();

            // §11.2：直接军事契约伙伴（1 跳）∩ 本战线主力层。
            // 锚点＝统治家族；用 ActivePacts + HasPactOfKind 同一数据源，不取连通分量。
            var ruler = kingdom.RulingClan;
            var activePacts = RoundtableEngine.ActivePacts(state);
            var pactMain = new List<Clan>();
            if (ruler != null && activePacts != null)
            {
                foreach (var c in mainClans)
                {
                    if (c == null || c == ruler || c == Clan.PlayerClan) continue;
                    bool direct = activePacts.Any(p => p != null
                        && p.Kind == PactKinds.Military
                        && ((p.ClanAId == ruler.StringId && p.ClanBId == c.StringId)
                            || (p.ClanBId == ruler.StringId && p.ClanAId == c.StringId)))
                        && RoundtableEngine.HasPactOfKind(state, ruler, c, PactKinds.Military);
                    if (direct) pactMain.Add(c);
                }
            }

            var candidates = pactMain.Count > 0 ? pactMain : mainClans;
            string source;
            if (candidates.Count == 0)
            {
                candidates = kingdom.Clans
                    .Where(c => c != null && c != Clan.PlayerClan && !RoundtableEngine.IsMercenaryClan(c))
                    .ToList();
                source = $"无主力分层 ⇒ 全王国 {candidates.Count} 家";
            }
            else if (pactMain.Count > 0)
            {
                source = $"契约∩主力 {pactMain.Count}/{mainClans.Count} 家（锚点 {ruler?.Name}）";
            }
            else
            {
                source = $"契约∩主力为空 ⇒ 退回主力层 {mainClans.Count} 家";
            }

            RoundtableDiagnostics.LogError(
                $"[V2·军团] {kingdom.Name} 团长候选池：{source}");

            Hero best = null;
            float bestScore = float.MinValue;
            foreach (var c in candidates)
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
