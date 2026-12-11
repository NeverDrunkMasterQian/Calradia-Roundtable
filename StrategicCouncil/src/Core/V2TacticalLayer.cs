using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.HarmonyPatches;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 三批 · 战术层**（P-TICK 签名已过：`CampaignEvents.HourlyTickEvent` 为无参 `IMbEvent`）。
    ///
    /// 每小时只在**交战战区**运行（以第一/二批的 `ClanFrontAssignments` 为范围，不全地图轮询）：
    ///   · 敌弱我强（≥1.3）⇒ 聚集吃掉：围攻最近敌据点
    ///   · 均势（0.75~1.3）⇒ 牵制骚扰：劫掠最近敌村
    ///   · 敌强我弱（≤0.75）⇒ 诱敌深入：守腹地据点（边境放空）
    /// P-SIEGE 已证 `Settlement.IsUnderSiege` 可用；本层不建军团，只下散兵令。
    /// </summary>
    public static class V2TacticalLayer
    {
        private const float Radius = 35f;
        private const float StrongRatio = 1.3f;
        private const float WeakRatio = 0.75f;

        // ★ **下令/打印去重**（2026-12-07，用户实测：同一队伍同一目标连刷 57 条）。
        //   键 = party.StringId，值 = "模式|目标Id"；当"模式+目标未变"且队伍确实仍指向该目标时跳过，
        //   不再重复 `SetMove*` 与重复打印。目标变了、或队伍已被别处改道（TargetSettlement 不符）
        //   ⇒ 照常重下 ⇒ 最坏退化为改前的每次重下，不影响执行。
        private static readonly Dictionary<string, string> LastOrder =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static bool SkipIfSame(MobileParty party, string mode, Settlement target)
        {
            string key = mode + "|" + target.StringId;
            if (LastOrder.TryGetValue(party.StringId, out var prev)
                && prev == key
                && party.TargetSettlement == target)
                return true;
            LastOrder[party.StringId] = key;
            return false;
        }

        public static void Tick()
        {
            if (!V2CommandSettings.Tactical) return;
            var acted = new HashSet<string>(StringComparer.Ordinal);

            foreach (var kingdom in Kingdom.All)
            {
                if (kingdom == null) continue;
                var state = RoundtableEngine.GetState(kingdom);
                if (state?.ClanFrontAssignments == null) continue;

                foreach (var a in state.ClanFrontAssignments)
                {
                    if (a == null || a.EnemyKingdomId == null) continue;
                    var enemy = FindKingdom(a.EnemyKingdomId);
                    var clan = FindClan(a.ClanId);
                    if (enemy == null || clan == null || clan == Clan.PlayerClan) continue;
                    // ★ **2026-12-11 修（用户实证：德鲁伊莫尔堡卡 3 队）**：战线分配是 30 天才重算的旧值，
                    //   议和后 `EnemyKingdomId` 仍指向已停战国 ⇒ 继续 `SetMoveBesiegeSettlement` 打一个
                    //   不再交战的目标，原版围城无效、部队原地卡住。消费端必须先校验当前是否仍交战。
                    if (!kingdom.IsAtWarWith(enemy)) continue;

                    var party = clan.Leader?.PartyBelongedTo;
                    if (party == null || party.IsMainParty || party.Army != null || !acted.Add(party.StringId))
                        continue;

                    float ratio = LocalRatio(party, kingdom);
                    if (ratio <= 0f) continue;

                    try
                    {
                        if (ratio >= StrongRatio)
                        {
                            var target = NearestEnemySettlement(kingdom, enemy);
                            if (target == null || SkipIfSame(party, "聚集吃掉", target)) continue;
                            party.SetMoveBesiegeSettlement(target, MobileParty.NavigationType.Default);
                            Log(kingdom, clan, "聚集吃掉", ratio, target);
                        }
                        else if (ratio <= WeakRatio)
                        {
                            var target = DeepOwnSettlement(kingdom, enemy);
                            if (target == null || SkipIfSame(party, "诱敌深入", target)) continue;
                            party.SetMoveDefendSettlement(target, false, MobileParty.NavigationType.Default);
                            Log(kingdom, clan, "诱敌深入", ratio, target);
                        }
                        else
                        {
                            var target = NearestEnemyVillage(enemy, party);
                            if (target == null || SkipIfSame(party, "牵制骚扰", target)) continue;
                            party.SetMoveRaidSettlement(target, MobileParty.NavigationType.Default, false);
                            Log(kingdom, clan, "牵制骚扰", ratio, target);
                        }
                    }
                    catch { /* 单队失败不影响其余 */ }
                }
            }
        }

        /// <summary>供接战 patch 用：局部兵力比（我方/敌方，35 半径内）。</summary>
        public static float LocalRatio(MobileParty party, Kingdom kingdom = null)
        {
            if (party == null) return 0f;
            kingdom ??= party.MapFaction as Kingdom;
            if (kingdom == null) return 0f;

            float own = 0f, enemy = 0f;
            foreach (var p in MobileParty.All)
            {
                if (p == null || p == party || p.Party == null) continue;
                float d = party.GetPosition2D.Distance(p.GetPosition2D);
                if (d > Radius) continue;

                if (p.MapFaction == kingdom) own += p.Party.NumberOfHealthyMembers;
                else if (p.MapFaction is Kingdom k && kingdom.IsAtWarWith(k))
                    enemy += p.Party.NumberOfHealthyMembers;
            }
            own += party.Party.NumberOfHealthyMembers;
            if (enemy <= 0f) return 999f;   // 无邻近敌军：视为绝对优势，但 Tick 会再选目标
            return own / enemy;
        }

        public static bool ShouldEngage(MobileParty party)
        {
            float r = LocalRatio(party);
            return r >= StrongRatio;
        }

        public static bool ShouldAvoid(MobileParty party)
        {
            float r = LocalRatio(party);
            return r > 0f && r <= WeakRatio;
        }

        private static Settlement DeepOwnSettlement(Kingdom kingdom, Kingdom enemy)
        {
            Settlement best = null;
            float bestDist = -1f;
            foreach (var t in kingdom.Fiefs ?? new List<Town>())
            {
                var s = t?.Settlement;
                if (s == null || (!s.IsTown && !s.IsCastle)) continue;
                var near = NearestEnemySettlement(enemy, s);
                float d = near == null ? 0f : s.GetPosition2D.Distance(near.GetPosition2D);
                if (d > bestDist) { bestDist = d; best = s; }
            }
            return best;
        }

        private static Settlement NearestEnemySettlement(Kingdom kingdom, Kingdom enemy)
        {
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var own in kingdom.Fiefs ?? new List<Town>())
            {
                var os = own?.Settlement;
                if (os == null) continue;
                foreach (var foe in enemy.Fiefs ?? new List<Town>())
                {
                    var fs = foe?.Settlement;
                    if (fs == null || (!fs.IsTown && !fs.IsCastle)) continue;
                    float d = os.GetPosition2D.Distance(fs.GetPosition2D);
                    if (d < bestDist) { bestDist = d; best = fs; }
                }
            }
            return best;
        }

        private static Settlement NearestEnemySettlement(Kingdom enemy, Settlement from)
        {
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var foe in enemy.Fiefs ?? new List<Town>())
            {
                var fs = foe?.Settlement;
                if (fs == null || (!fs.IsTown && !fs.IsCastle)) continue;
                float d = from.GetPosition2D.Distance(fs.GetPosition2D);
                if (d < bestDist) { bestDist = d; best = fs; }
            }
            return best;
        }

        private static Settlement NearestEnemyVillage(Kingdom enemy, MobileParty party)
        {
            var from = party.GetPosition2D;
            Settlement best = null;
            float bestDist = float.MaxValue;
            foreach (var s in Settlement.All)
            {
                if (s == null || !s.IsVillage || s.MapFaction != enemy) continue;
                float d = from.Distance(s.GetPosition2D);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            return best;
        }

        private static void Log(Kingdom kingdom, Clan clan, string mode, float ratio, Settlement target)
            => PatchHelpers.LogOncePerDay(
                "v2_tac:" + clan.StringId + "|" + mode + "|" + target.StringId,
                $"[V2·战术] {kingdom.Name}：{clan.Name} 局部比 {ratio:F2} ⇒ {mode}「{target.Name}」");

        private static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k != null && k.StringId == id);

        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c != null && c.StringId == id);
    }
}
