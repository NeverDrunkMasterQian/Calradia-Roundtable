using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
// 别名单引用：GameState 命名空间下也有 KingdomState，整段 using 会与 Models.KingdomState 撞名
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>贵族政治——性格权重、仇敌、派系、私盟。</summary>
    public static partial class RoundtableEngine
    {

        #region 贵族个人评分（性格权重）

        /// <summary>
        /// 贵族性格权重：由族长特质推出本我/自我/超我系数，归一化后和为 1。
        /// Valor(勇武)→本我，Calculating(算计)→自我，Honor/Mercy/Generosity(荣誉/仁慈/慷慨)→超我。
        /// 对外暴露，是因为草案评分需要拿它跟"草案理想画像"做点积（见 DraftGenerator）。
        /// </summary>
        /// <summary>
        /// 超我由三项特质合成、取平均后离差被稀释的补偿系数 = √3（详见下方说明）。
        /// </summary>
        private const float SuperEgoSpreadCompensation = 1.732f;

        public static IndexWeights GetClanTraitWeights(Clan clan)
        {
            var leader = clan.Leader;
            if (leader == null) return IndexWeights.Normalize(1f, 1f, 1f); // 无族长视为无偏好

            float rawId = NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Valor));
            float rawEgo = NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Calculating));

            // 超我由 Honor/Mercy/Generosity 三项合成，而本我(Valor)、自我(Calculating)各只有一项。
            // **直接取平均会让量纲不可比**：n 项平均的标准差只有单项的 1/√n，
            // 于是超我被系统性拉回中心 0.5、很难取到极端值，而自我不受稀释。
            // 后果在实测里非常具体：
            //   · 分封中"慷慨型君主 → 免费分封"的分支**一次都没触发过**；
            //   · AuctionAI 的"荣誉 vs 狡诈"判定几乎全落狡诈一侧；
            //   · 草案评分随之系统性偏向自我/本我主导的档位（建设/防御/骚扰），
            //     超我主导的远征、大远征被压低——正是"AI 年年选骚扰"的深层成因之一。
            // 这里按 √3 放大离差（补偿 1/√n 的稀释），把三个维度拉回可比量纲，再 clamp 回 [0,1]。
            float superAvg = (NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Honor))
                           + NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Mercy))
                           + NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Generosity))) / 3f;
            float rawSuper = Clamp0To1(0.5f + (superAvg - 0.5f) * SuperEgoSpreadCompensation);

            return IndexWeights.Normalize(rawId, rawEgo, rawSuper);
        }

        /// <summary>
        /// 君主的分封偏好：城池攻下后，他更愿意怎么处置（用于分封圆桌）。
        /// 返回值：1 = 论功行赏（免费分封）；0 = 挂出去拍卖；-1 = 先自己留下。
        ///
        /// **为什么不用统一的性格权重**：<see cref="GetClanTraitWeights"/> 里"超我"是
        /// Honor/Mercy/Generosity 三项的**平均值**，而"自我"只有 Calculating 一项——
        /// 量纲不对等，导致超我系统性偏低、`Ego > Super` 成为常态。
        /// 实测后果：判定"超我 ≥ 自我 → 免费分封"的分支**一次都没触发过**，
        /// 所有"免费分给"其实都是封臣申领获批，君主从未主动论功行赏。
        /// 这里直接读"慷慨/算计"两个特质，语义与量纲都干净。
        /// </summary>
        public static int RulerGrantPreference(Clan ruler)
        {
            var leader = ruler?.Leader;
            if (leader == null) return 1;

            int generosity = leader.GetTraitLevel(DefaultTraits.Generosity);
            int calculating = leader.GetTraitLevel(DefaultTraits.Calculating);

            if (generosity >= 1) return 1;                          // 慷慨：论功行赏
            if (generosity <= -1 && calculating >= 1) return -1;    // 又抠又会算：先独吞
            return 0;                                               // 其余：挂出去拍卖
        }

        /// <summary>视作"仇敌"的关系上限。</summary>
        private const int RivalRelation = -20;

        /// <summary>视作"世仇"的关系上限。</summary>
        private const int BloodFeudRelation = -50;

        /// <summary>
        /// 两族是否有仇（关系 ≤ -20）。
        ///
        /// 蓝图 §4.2 原拟用 `Clan.Hatreds` / `Clan.Rivalries` 计算私人冲动，
        /// 但 1.5.2 的 `Clan` **没有这两个成员**（那是 Warband 的概念），
        /// 故改用族长关系值推导——语义一致，且不依赖不存在的 API。
        /// 全仓曾对这两个字段零引用，等于蓝图这一层设计完全没落地。
        /// </summary>
        public static bool AreRivals(Clan a, Clan b)
        {
            if (a == null || b == null || a == b) return false;
            return a.GetRelationWithClan(b) <= RivalRelation;
        }

        /// <summary>结派（或入派）所需的关系。</summary>
        private const int FactionRelation = 40;

        /// <summary>派系瓦解阈值：成员与领袖关系低于此值即退出派系（反目成仇，便不再同派）。</summary>
        private const int FactionBreakRelation = 15;

        /// <summary>派系人数上限：再大就成国中之国了。</summary>
        private const int MaxFactionSize = 4;

        /// <summary>该家族是否已属于某个派系。</summary>
        public static bool HasFaction(KingdomState state, Clan clan)
        {
            if (state?.Factions == null || clan == null) return false;
            return state.Factions.Any(f => f?.MemberClanIds != null && f.MemberClanIds.Contains(clan.StringId));
        }

        /// <summary>两族是否同属一个派系（同派会在投票中集体背书）。</summary>
        public static bool SameFaction(KingdomState state, Clan a, Clan b)
        {
            if (state?.Factions == null || a == null || b == null || a == b) return false;
            return state.Factions.Any(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(a.StringId)
                && f.MemberClanIds.Contains(b.StringId));
        }

        /// <summary>和平期主动结盟的关系门槛。</summary>
        private const int ProactivePactRelation = 30;

        /// <summary>主动缔结的盟约有效期（天）。比随机冲动的 60 天略长——这是深思熟虑的选择。</summary>
        private const int ProactivePactDurationDays = 90;

        /// <summary>
        /// 和平期**主动缔结私盟**（2026-09-11 政体更新，用户点名"私盟功能没落地，和联邦一起做"）。
        ///
        /// 此前私盟**只**由 `StateManager.TriggerPrivateAction` 在"冲动值越线"时随机产生：
        /// 玩家既感知不到、也攒不起来（且不持久化，读档即清零）——这正是"没落地"的实情。
        /// 现在补上主动路径：**关系够好的两家在和平期会自行结盟**；
        /// **联邦政体下门槛更低**（城邦联邦靠人脉集结票数，盟友/同派加成也最高，见 GovernmentProfile）。
        ///
        /// 交战期不结新盟——国家在打仗，政治重心不在此。
        /// 玩家家族被卷入时会收到一行通知，让玩家**感知到**人脉在生长。
        /// </summary>
        public static void TryFormPacts(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            if (StrategicCulture.IsKingdomAtWar(kingdom)) return;
            state.Pacts ??= new List<ClanPactRecord>();

            var gov = GetGovernment(kingdom);
            int threshold = gov.Type == GovernmentType.Federation
                ? ProactivePactRelation - 15
                : ProactivePactRelation;

            var clans = kingdom.Clans.Where(c => c?.Leader != null).ToList();
            for (int i = 0; i < clans.Count; i++)
            {
                for (int j = i + 1; j < clans.Count; j++)
                {
                    var a = clans[i];
                    var b = clans[j];
                    if (a == b || HasPact(state, a, b)) continue;

                    int rel = a.GetRelationWithClan(b);
                    if (rel < threshold) continue;

                    state.Pacts.Add(new ClanPactRecord
                    {
                        ClanAId = a.StringId,
                        ClanBId = b.StringId,
                        StartDay = CurrentDay,
                        DurationDays = ProactivePactDurationDays,
                    });
                    RoundtableDiagnostics.Log($"[私盟] {a.Name} 与 {b.Name} 缔结盟约（关系 {rel}）");

                    if (a == Clan.PlayerClan || b == Clan.PlayerClan)
                        RoundtableDiagnostics.Notify(
                            $"[私盟] {(a == Clan.PlayerClan ? b.Name : a.Name)} 与你的家族缔结盟约——议会上会互相背书。");
                }
            }
        }

        /// <summary>
        /// 每日检视派系：关系紧密的家族抱团成派；成员散尽的派系自动消散。
        ///
        /// 派系让政治从"一个个家族"升级为"一个个集团"——
        /// 投票与分封角逐都因此带上集团博弈的味道（见 DraftGenerator / FiefAuctionEngine）。
        /// </summary>
        public static void UpdateFactions(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            state.Factions ??= new List<ClanFaction>();

            // 成员不足 2 人的派系名存实亡：先清掉，避免空壳派系永久占位
            state.Factions.RemoveAll(f => f == null || f.MemberClanIds == null || f.MemberClanIds.Count < 2);

            // 派系瓦解：领袖失势或成员与领袖关系恶化 → 成员退出；退出后不足 2 人 → 解散。
            // 让"结派"有始有终，而不是一旦结成便永久占位（政治集团本就聚散无常）。
            foreach (var faction in state.Factions.ToList())
            {
                var leader = Clan.All.FirstOrDefault(c => c.StringId == faction.LeaderClanId);
                if (leader == null)
                {
                    // 领袖已亡/覆灭：刷新领袖，无人可领则解散
                    RefreshFactionLeader(faction);
                    leader = Clan.All.FirstOrDefault(c => c.StringId == faction.LeaderClanId);
                    if (leader == null)
                    {
                        state.Factions.Remove(faction);
                        RoundtableDiagnostics.Log("[派系] 一派因领袖覆灭而解散");
                        continue;
                    }
                }

                // 与领袖反目的成员退出
                foreach (var id in faction.MemberClanIds.ToList())
                {
                    if (id == faction.LeaderClanId) continue;
                    var m = Clan.All.FirstOrDefault(c => c.StringId == id);
                    if (m == null)
                    {
                        faction.MemberClanIds.Remove(id);
                        continue;
                    }
                    if (m.GetRelationWithClan(leader) < FactionBreakRelation)
                    {
                        faction.MemberClanIds.Remove(id);
                        RoundtableDiagnostics.Log(
                            $"[派系] {m.Name} 退出以 {leader.Name} 为首的派系（关系恶化）");
                    }
                }

                if (faction.MemberClanIds.Count < 2)
                {
                    state.Factions.Remove(faction);
                    RoundtableDiagnostics.Log(
                        $"[派系] 以 {ClanNameOf(faction.LeaderClanId)} 为首的派系因内部分裂而解散");
                }
            }

            foreach (var clan in kingdom.Clans)
            {
                if (clan?.Leader == null || clan == kingdom.RulingClan) continue;   // 君主不结派
                if (HasFaction(state, clan)) continue;

                // 其一：加入一个已有派系（派内须有人与自己关系够好，且派系未满）
                var faction = state.Factions.FirstOrDefault(f =>
                    f.MemberClanIds.Count < MaxFactionSize
                    && f.MemberClanIds.Any(id =>
                    {
                        var member = Clan.All.FirstOrDefault(c => c.StringId == id);
                        return member != null && clan.GetRelationWithClan(member) >= FactionRelation;
                    }));

                if (faction != null)
                {
                    // 先记下旧首领：RefreshFactionLeader 会把影响力最高者选为首领，
                    // 若加入者本人当选，旧写法就会打出「X 加入以 X 为首的派系」这种自指怪话。
                    string leaderBefore = ClanNameOf(faction.LeaderClanId);
                    faction.MemberClanIds.Add(clan.StringId);
                    RefreshFactionLeader(faction);
                    bool becameLeader = faction.LeaderClanId == clan.StringId;
                    RoundtableDiagnostics.Log(becameLeader
                        ? $"[派系] {clan.Name} 加入以 {leaderBefore} 为首的派系，并凭影响力成为新首领"
                        : $"[派系] {clan.Name} 加入以 {leaderBefore} 为首的派系");
                    continue;
                }

                // 其二：与另一个同样无派的家族结为新派
                var partner = kingdom.Clans.FirstOrDefault(c =>
                    c?.Leader != null && c != clan && c != kingdom.RulingClan
                    && !HasFaction(state, c)
                    && clan.GetRelationWithClan(c) >= FactionRelation);

                if (partner == null) continue;

                var leader = clan.Influence >= partner.Influence ? clan : partner;
                var other = leader == clan ? partner : clan;
                state.Factions.Add(new ClanFaction
                {
                    LeaderClanId = leader.StringId,
                    MemberClanIds = new List<string> { leader.StringId, other.StringId },
                    StartDay = CurrentDay,
                });
                RoundtableDiagnostics.Log($"[派系] {leader.Name} 与 {other.Name} 结为新派系");
            }
        }

        /// <summary>派系领袖取派内影响力最高者——实力即话语权。</summary>
        private static void RefreshFactionLeader(ClanFaction faction)
        {
            if (faction?.MemberClanIds == null) return;
            string bestId = faction.LeaderClanId;
            float best = -1f;
            foreach (var id in faction.MemberClanIds)
            {
                var c = Clan.All.FirstOrDefault(x => x.StringId == id);
                if (c == null || c.Influence <= best) continue;
                best = c.Influence;
                bestId = c.StringId;
            }
            faction.LeaderClanId = bestId;
        }

        private static string ClanNameOf(string clanId)
        {
            var c = Clan.All.FirstOrDefault(x => x.StringId == clanId);
            return c != null ? c.Name.ToString() : "无";
        }

        /// <summary>两族之间是否有**仍在有效期内**的私盟。</summary>
        public static bool HasPact(KingdomState state, Clan a, Clan b)
        {
            if (state?.Pacts == null || a == null || b == null || a == b) return false;
            int today = CurrentDay;
            return state.Pacts.Any(p => p != null
                && today - p.StartDay < p.DurationDays
                && ((p.ClanAId == a.StringId && p.ClanBId == b.StringId)
                 || (p.ClanAId == b.StringId && p.ClanBId == a.StringId)));
        }

        /// <summary>
        /// 贵族对国政的基线满意度（蓝图 §4.1 第二步公式）：
        /// 支持度 = 本我指数×本我权重 + 自我指数×自我权重 + 超我指数×超我权重。
        /// 它衡量"愿不愿意跟国家干"；对具体草案还要再乘一层性格契合度（见 DraftGenerator）。
        /// </summary>
        public static float CalculateClanSupport(KingdomState state, Clan clan)
        {
            if (clan.Leader == null) return 0f;

            var w = GetClanTraitWeights(clan);
            return Clamp0To100(state.IdIndex * w.Id + state.EgoIndex * w.Ego + state.SuperEgoIndex * w.Super);
        }

        /// <summary>
        /// 特质等级 [-2,2] 归一化到 [0,1]。
        /// 直接接收等级值而非 TraitObject：该类型的命名空间在 1.5.2 中未能确认，
        /// 传值可以完全绕开对它的引用，语义不变。
        /// </summary>
        private static float NormalizeTraitLevel(int traitLevel)
            => Clamp0To1((traitLevel + 2) / 4f);

        #endregion
    }
}
