using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;      // ChangeRelationAction：撕毁盟约时降族长关系
using TaleWorlds.CampaignSystem.CharacterDevelopment;
// 别名单引用：GameState 命名空间下也有 KingdomState，整段 using 会与 Models.KingdomState 撞名
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Party;        // MobileParty / AiBehavior：君主训示要落到部队上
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
        /// 贵族性格权重（**三维 · 国情线专用**）：由族长特质推出本我/自我/超我系数，归一化后和为 1。
        /// Valor(勇武)→本我，Calculating(算计)→自我，Honor/Mercy/Generosity(荣誉/仁慈/慷慨)→超我。
        ///
        /// **用途已收窄（变更案 v1.5.0）**：本画像现在只服务**国情线**——各家族对国政的基线满意度
        /// <see cref="CalculateClanSupport"/>（国情指数 × 家族画像）。
        /// **领主决策线**（提案／支持度契合／荣誉／参拍／协防）已改用五维
        /// <see cref="GetClanTraitProfile"/>，不再经由本方法——因为"超我"把三项取平均，
        /// 三者分布不同的家族会被判成同一种人（详见 <see cref="GetClanTraitProfile"/>）。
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
        /// 五特质性格画像（变更案 v1.5.0）——**领主决策线**的画像生产者。
        ///
        /// 与 <see cref="GetClanTraitWeights"/> 的分工（即"双线走"）：
        ///   · <see cref="GetClanTraitWeights"/>：3 维（本我/自我/超我），**国情线**用
        ///     ——各家族对国政的基线满意度 <see cref="CalculateClanSupport"/>。含 √3 量纲补偿，**原样保留**；
        ///   · 本方法：5 维（五特质），**领主决策线**用——提案、支持度契合、荣誉/参拍/协防判定。
        ///
        /// **本画像不做量纲补偿，也不需要**：旧画像之所以要 √3 补偿，是因为"超我"由三项取平均、
        /// 离差被稀释到 1/√3；五特质各自独立、不平均，稀释的前提根本不成立。
        /// 若把 √3 一并搬过来，等于对不存在的问题做过度矫正，反而把性格推向极端。
        ///
        /// 归一化复用同一个 <see cref="NormalizeTraitLevel"/>，不另写一份映射（红线：单一数据源）。
        /// </summary>
        public static TraitProfile GetClanTraitProfile(Clan clan)
        {
            if (clan?.Leader == null) return TraitProfile.Normalize(1f, 1f, 1f, 1f, 1f); // 无族长视为无偏好

            RawTraitLevels(clan, out int valor, out int calculating, out int honor,
                out int mercy, out int generosity);

            return TraitProfile.Normalize(
                NormalizeTraitLevel(valor),
                NormalizeTraitLevel(calculating),
                NormalizeTraitLevel(honor),
                NormalizeTraitLevel(mercy),
                NormalizeTraitLevel(generosity));
        }

        /// <summary>
        /// **单个英雄**的五特质画像（2026-09-21 新增 · 家族会议「成员表态」用）。
        ///
        /// 与 <see cref="GetClanTraitProfile"/> **同口径**——同一份 <see cref="NormalizeTraitLevel"/>、
        /// 同一套参数序（勇武 / 算计 / 荣誉 / 仁慈 / 慷慨），只是取数对象由"族长的画像"换成"指定英雄"。
        /// **只增不改**：既有 `GetClanTraitProfile` 一行未动（红线：单一数据源，不另写第二份映射）。
        /// </summary>
        public static TraitProfile GetHeroTraitProfile(Hero hero)
        {
            if (hero == null) return TraitProfile.Normalize(1f, 1f, 1f, 1f, 1f); // 无英雄视为无偏好

            return TraitProfile.Normalize(
                NormalizeTraitLevel(hero.GetTraitLevel(DefaultTraits.Valor)),
                NormalizeTraitLevel(hero.GetTraitLevel(DefaultTraits.Calculating)),
                NormalizeTraitLevel(hero.GetTraitLevel(DefaultTraits.Honor)),
                NormalizeTraitLevel(hero.GetTraitLevel(DefaultTraits.Mercy)),
                NormalizeTraitLevel(hero.GetTraitLevel(DefaultTraits.Generosity)));
        }

        /// <summary>
        /// 族长的五特质**原始档位**（Valor / Calculating / Honor / Mercy / Generosity，各在 [-2,2]）。
        ///
        /// **这是五特质画像的唯一取数口**：<see cref="GetClanTraitProfile"/> 与
        /// <see cref="GetClanRawTraitText"/> 都只经此处读特质，避免"读哪五项"分散成两份而各自漂移
        /// （红线：单一数据源）。无族长时五项皆为 0（中性档）——与 <see cref="GetClanTraitProfile"/>
        /// 的"无偏好"返回值自洽（五项相等 ⇒ 归一化后等权）。
        ///
        /// **为什么还要单独暴露原始值**（变更案 v1.5.0 §4.2 / §7.2）：归一化画像要**除以五维总和**，
        /// 于是"等比缩放"的两组原始档位会碰撞成同一画像——(2,2,0,0,0) 与 (0,0,-1,-1,-1)
        /// 归一化后都是 (0.29,0.29,0.14,0.14,0.14)。故"**画像唯一数**"这类**去重**统计
        /// 必须按原始档位向量做，**不得用归一化值**，否则会把"相对偏好相同"误报成"性格不同"。
        /// </summary>
        private static void RawTraitLevels(Clan clan, out int valor, out int calculating,
            out int honor, out int mercy, out int generosity)
        {
            var leader = clan?.Leader;
            if (leader == null)
            {
                valor = calculating = honor = mercy = generosity = 0;
                return;
            }

            valor = leader.GetTraitLevel(DefaultTraits.Valor);
            calculating = leader.GetTraitLevel(DefaultTraits.Calculating);
            honor = leader.GetTraitLevel(DefaultTraits.Honor);
            mercy = leader.GetTraitLevel(DefaultTraits.Mercy);
            generosity = leader.GetTraitLevel(DefaultTraits.Generosity);
        }

        /// <summary>
        /// 原始档位向量的紧凑文本（**诊断/验收专用**），形如 `2/0/-1/1/0`，
        /// 顺序为 勇武/算计/荣誉/仁慈/慷慨。用于 §7.2「画像唯一数」的按原始向量去重读数
        /// （为何不能用归一化值，见 <see cref="RawTraitLevels"/>）。
        /// </summary>
        public static string GetClanRawTraitText(Clan clan)
        {
            RawTraitLevels(clan, out int valor, out int calculating, out int honor,
                out int mercy, out int generosity);
            return $"{valor}/{calculating}/{honor}/{mercy}/{generosity}";
        }

        /// <summary>
        /// 君主的分封偏好：城池攻下后，他更愿意怎么处置（用于分封圆桌）。
        /// 返回值：1 = 论功行赏（免费分封）；0 = 挂出去拍卖；-1 = 先自己留下。
        ///
        /// **为什么不用统一的性格权重**：<see cref="GetClanTraitWeights"/> 里"超我"是
        /// Honor/Mercy/Generosity 三项的**平均值**，而"自我"只有 Calculating 一项——
        /// 量纲不对等，导致超我系统性偏低、`Ego > Super` 成为常态。
        ///
        /// ⚠ 2026-09-16（变更案 v1.5.0）备注：上面这条理由只成立于**三维 · 国情线**的画像；
        /// **领主决策线**已改用五维 <see cref="GetClanTraitProfile"/>（三项各自独立、不再取平均），
        /// 故"超我系统性偏低"在领主线**已不再成立**。
        /// 本方法**本轮刻意不改**：它未受降维之害（本就绕开统一画像），
        /// 改动其行为会波及分封门槛与君主关系，超出本变更授权。
        /// 是否回归统一画像见 `docs/变更案-v1.5.0.md` §八「不做」。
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
            int skippedByCap = 0;   // 本日因"任一方盟约已满"而跳过的组数（循环后一次性留痕，避免 n² 行刷屏）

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

                    // **私盟排他**（**2026-09-26 用户裁决**）：任一方**已达 MaxPactsPerClan 家**就跳过这一对。
                    // 旧实现没有这条 ⇒ 关系够好的家族会一路结下去，出现"**一家同时和好几家有私盟**"的怪相
                    // （用户原话："也太怪了"）。判据与玩家路径、AI 私人行为**共用同一方法**（单一数据源）。
                    if (!CanClanFormNewPact(state, a) || !CanClanFormNewPact(state, b))
                    {
                        skippedByCap++;
                        continue;
                    }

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
                    {
                        RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_player",
                            a == Clan.PlayerClan ? b.Name : a.Name));
                    }
                    else if (kingdom == Clan.PlayerClan?.Kingdom)
                    {
                        // 2026-09-13（用户反馈"NPC 拉了私盟也看不出来"）：朝中结盟不该只有日志知道。
                        // 盟约到期后可再结，故同一对家族约每 90 天再提示一次——这个频率是可接受的，
                        // 换来的是玩家对本国人脉变化的持续感知（否则只能靠翻详细日志）。
                        RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_realm", a.Name, b.Name));
                    }
                }
            }

            // **私盟排他**（2026-09-26）：本日因"任一方满员"而未结的**组数**——一次性留痕（红线 4：读数可验）。
            if (skippedByCap > 0)
                RoundtableDiagnostics.Log(
                    $"[私盟] {kingdom.Name}：{skippedByCap} 组家族因**盟约已达上限（{MaxPactsPerClan} 家）**"
                    + "本日未结盟（私盟排他，2026-09-26）");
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

                // 其一：加入一个已有派系（派内须有人与自己关系够好、派系未满，且自己与该派领袖未反目）
                // ⚠ 必须补上"与领袖的关系"这一条：上面的退出规则看的是"与领袖"的关系，
                // 若加入只挑"与任一成员"的关系，就会出现"与领袖反目(<FactionBreakRelation)却与其他成员
                // 交好(>=FactionRelation)"的家族——当天退出、当天又被同一个派系吸回去，日日空转刷屏
                // （2026-09-13 修复；日志里同族对同一领袖反复"退出→加入"数百次即此）。
                var faction = state.Factions.FirstOrDefault(f =>
                {
                    if (f.MemberClanIds.Count >= MaxFactionSize) return false;
                    var fLeader = Clan.All.FirstOrDefault(c => c.StringId == f.LeaderClanId);
                    if (fLeader == null || clan.GetRelationWithClan(fLeader) < FactionBreakRelation) return false;
                    return f.MemberClanIds.Any(id =>
                    {
                        var member = Clan.All.FirstOrDefault(c => c.StringId == id);
                        return member != null && clan.GetRelationWithClan(member) >= FactionRelation;
                    });
                });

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
                    if (kingdom == Clan.PlayerClan?.Kingdom)
                        RoundtableDiagnostics.Notify(Localizer.Get(becameLeader
                            ? "notify_faction_join_new_leader"
                            : "notify_faction_join", clan.Name, leaderBefore));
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
                if (kingdom == Clan.PlayerClan?.Kingdom)
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_realm_new",
                        leader.Name, other.Name));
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
            return c != null ? c.Name.ToString() : Localizer.Get("clan_name_unknown");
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

        /// <summary>本国**仍在有效期内**的私盟（界面展示用；过期条目一律不列，免得玩家看着一堆已失效的旧盟）。</summary>
        public static List<ClanPactRecord> ActivePacts(KingdomState state)
        {
            if (state?.Pacts == null) return new List<ClanPactRecord>();
            int today = CurrentDay;
            return state.Pacts
                .Where(p => p != null && p.DurationDays > 0 && today - p.StartDay < p.DurationDays)
                .ToList();
        }

        /// <summary>某条盟约的剩余天数（已过期返回 0）。</summary>
        public static int PactRemainingDays(ClanPactRecord pact)
        {
            if (pact == null || pact.DurationDays <= 0) return 0;
            int left = pact.DurationDays - (CurrentDay - pact.StartDay);
            return left > 0 ? left : 0;
        }

        // ══════════════════════════════════════════════════════════════════
        //  **私盟排他**（**2026-09-26 用户裁决**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **一家能同时持有的私盟份数上限**。
        ///
        /// 用户原话：「私盟排他化，要不然**一个家族同时和很多个家族有私盟也太怪了**，要排他，
        /// 或者**最多脚踩两只船**」。用户给的是一个**区间**（严格排他 ↔ 最多两只船）
        /// ⇒ 取**上界 2**（两种读法都在用户接受的范围内）。改 `1` 即严格排他 —— **判据只在本处**，
        /// 三处创建点全部经由 <see cref="CanClanFormNewPact"/>，不存在"改了一处漏一处"。
        ///
        /// ⚠️ **只拦"新结"、不清算旧账**：老档里已经超额的家族（旧版本可无限结）**不会被强行撕约**，
        ///    它们只是**不能再结新的**，等旧盟到期自然回落到 ≤ 上限。
        ///    理由：读档即改数据是最容易被当成"存档坏了"的一类改动（同本项目既有的"自愈不动真人"口径）。
        /// </summary>
        public const int MaxPactsPerClan = 2;

        /// <summary>
        /// 该家族**当前仍在有效期内**的盟约份数（过期条目不计数——判据与 <see cref="HasPact"/> /
        /// <see cref="ActivePacts"/> **同源**，都用 `today - StartDay &lt; DurationDays`）。
        /// </summary>
        public static int PactCountOf(KingdomState state, Clan clan)
        {
            if (state == null || clan == null || string.IsNullOrEmpty(clan.StringId)) return 0;
            return ActivePacts(state)
                .Count(p => p.ClanAId == clan.StringId || p.ClanBId == clan.StringId);
        }

        /// <summary>
        /// 该家族**还能不能再结一份**盟约（已达 <see cref="MaxPactsPerClan"/> ⇒ false）。
        ///
        /// **三处创建点共用本判据**（单一数据源，缺一处就会从那里漏出去）：
        ///   ① AI 自动结盟 `TryFormPacts`；② 玩家亲缔 `PlayerForgePact`（经 `PlayerPactBlockReason`）；
        ///   ③ AI 私人行为 `StateManager.TriggerPrivateAction` 的 PrivatePact 分支。
        /// ⚠️ 判据是"**此刻有效**"而非"历史累计"：撕毁（`BreakPact`）或到期后立刻就有余量。
        /// </summary>
        public static bool CanClanFormNewPact(KingdomState state, Clan clan)
            => clan != null && PactCountOf(state, clan) < MaxPactsPerClan;

        /// <summary>派系成员家族名（含领袖），供界面展示。</summary>
        public static string FactionMembersLine(ClanFaction f)
        {
            if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) return Localizer.Get("politics_members_none");
            var names = f.MemberClanIds
                .Select(id => Clan.All.FirstOrDefault(c => c.StringId == id))
                .Where(c => c != null)
                .Select(c => c.Name.ToString());
            return string.Join(Localizer.Get("politics_member_sep"), names);
        }

        /// <summary>家族名（按 StringId 反查）；查无此族返回「无」。供界面与日志展示。</summary>
        public static string ClanNameById(string clanId) => ClanNameOf(clanId);

        #endregion

        #region 玩家亲自经营人脉（2026-09-13）

        // 需求背景（用户点名）："NPC 拉了私盟也看不出来，玩家也不参与这个模块的活动"。
        // 事实核查后确认两点都是真的：
        //   · 私盟/派系**只**在详细日志里留痕，玩家在界面上无从得知谁与谁结了盟——
        //     而它们实实在在影响投票背书与角逐让位，等于玩家的政治判断被蒙在鼓里；
        //   · 唯一的玩家侧路径是 TryFormPacts 的**自动**结盟（关系 ≥30 自己就结上了），
        //     玩家不但没得选，甚至事后才知道。
        // 本区补上"看得见 + 做得了"两件事：上面那些只读查询供界面列全貌，
        // 下面这些是玩家**亲自出手**的三个动作（结盟 / 解盟 / 结派）。

        /// <summary>玩家主动缔结私盟需付的影响力。</summary>
        public const int PlayerPactInfluenceCost = 100;

        /// <summary>玩家主动缔结私盟需付的第纳尔。</summary>
        public const int PlayerPactGoldCost = 20000;

        /// <summary>
        /// 玩家主动缔结私盟的关系下限。
        /// **刻意低于自动路径的 <see cref="ProactivePactRelation"/>(30)**：自动路径只认"关系够好"，
        /// 玩家则可以用钱与影响力补上人情的差额——这正是"玩家能动性"的落点。
        /// 但再低也不能低于 0：仇家不会因为几万第纳尔就与你结盟，那是收买不是结盟。
        /// </summary>
        public const int PlayerPactMinRelation = 0;

        /// <summary>撕毁盟约的关系代价（对方族长对你的观感下降）。</summary>
        private const int BreakPactRelationPenalty = 10;

        /// <summary>
        /// 玩家结派所需的关系门槛——**与自动路径同一把尺子**（<see cref="FactionRelation"/>）。
        /// 此处只作对外暴露，不给任何折扣：结盟可以花钱补人情（见 PlayerPactMinRelation），
        /// 结派不行——那是政治认同，买来的派系一遇风浪就散，不如不给玩家这条捷径。
        /// </summary>
        public static int PlayerFactionRelation => FactionRelation;

        /// <summary>
        /// 玩家**能否做"缔结私盟"这件事**——与具体对象无关的那部分前置条件。
        ///
        /// 为何单独抽出来：界面**一级的动作行**与**二级的每一行**必须说同一句话。
        /// 旧版一级动作行一律点亮，玩家钻进去却看到一整屏灰（君主点"组建派系"必是如此），
        /// 与类注释所标榜的"不静默"背道而驰。故此处既是二级
        /// <see cref="PlayerPactBlockReason"/> 的前半段，也是界面一级的置灰依据——
        /// "同源"由此落在代码结构上，而不只是句口号。
        /// </summary>
        public static string PlayerPactActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 与自动路径同规（见 TryFormPacts）：仗没打完，政治重心不在此
            if (StrategicCulture.IsKingdomAtWar(kingdom)) return Localizer.Get("politics_block_at_war");
            return null;
        }

        /// <summary>
        /// 玩家**能否做"组建派系"这件事**——与具体对象无关的那部分前置条件（同
        /// <see cref="PlayerPactActionBlockReason"/>：一级与二级同源）。
        /// </summary>
        public static string PlayerFactionActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 与自动路径同规：**君主不结派**（君主本就是派系的天然对立面，下场结派等于国中之国）
            if (playerClan == kingdom.RulingClan) return Localizer.Get("politics_block_ruler_no_faction");
            if (HasFaction(state, playerClan)) return Localizer.Get("politics_block_already_in_faction");
            return null;
        }

        /// <summary>
        /// 玩家能否与 <paramref name="other"/> 缔结私盟；能则返回 null，不能则返回原因。
        /// **判据与执行同源**：<see cref="PlayerForgePact"/> 用的是同一个方法，
        /// 于是界面上显示的"为何不可"与真正拒绝的理由**不可能出现两套说法**。
        /// </summary>
        public static string PlayerPactBlockReason(Kingdom kingdom, KingdomState state, Clan other)
        {
            // 先过"这件事本身能不能做"的闸（与一级动作行共用），再看与具体对象的条件
            string gate = PlayerPactActionBlockReason(kingdom, state);
            if (gate != null) return gate;

            var playerClan = Clan.PlayerClan;
            if (other == null || other == playerClan) return Localizer.Get("politics_block_pact_self");
            if (other.Leader == null) return Localizer.Get("politics_block_pact_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (HasPact(state, playerClan, other)) return Localizer.Get("politics_block_pact_exists", other.Name);

            // **私盟排他**（**2026-09-26 用户裁决**）：**两侧都要还有余量**才能谈 ——
            //   ① 自己已满 ⇒ 先撕一份再来；② **对方已满** ⇒ 同样不能结（只拦玩家自己等于白拦：
            //   AI 之间照样能把某一家堆成"多盟在身"）。两条判据与 AI 两处创建点**同源**（`CanClanFormNewPact`）。
            // ⚠️ 放在"是否已有盟约"（上一行）**之后**：同一对家族重复结盟的提示更具体，优先报那条。
            if (!CanClanFormNewPact(state, playerClan))
                return Localizer.Get("politics_block_pact_full", MaxPactsPerClan, PactCountOf(state, playerClan));
            if (!CanClanFormNewPact(state, other))
                return Localizer.Get("politics_block_pact_target_full", other.Name, MaxPactsPerClan);

            int rel = playerClan.GetRelationWithClan(other);
            if (rel < PlayerPactMinRelation)
                return Localizer.Get("politics_block_pact_relation", other.Name, rel, PlayerPactMinRelation);

            if (playerClan.Influence < PlayerPactInfluenceCost)
                return Localizer.Get("politics_block_pact_influence", PlayerPactInfluenceCost, (int)playerClan.Influence);
            if (playerClan.Gold < PlayerPactGoldCost)
                return Localizer.Get("politics_block_pact_gold", PlayerPactGoldCost, playerClan.Gold);
            return null;
        }

        /// <summary>
        /// 玩家**亲自**与某家族缔结私盟：付影响力 + 第纳尔，盟约即刻生效（期限同主动路径 90 天）。
        /// 盟约的作用与 AI 之间的一致——议会上互相背书、角逐中倾向让位（见 DraftGenerator / FiefAuctionEngine）。
        /// </summary>
        public static bool PlayerForgePact(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = kingdom != null ? GetOrCreateState(kingdom) : null;

            string block = PlayerPactBlockReason(kingdom, state, other);
            if (block != null)
            {
                // 界面已置灰，这里是**第二道闸**（防界面放了行、状态却已变），失败必留痕并告知玩家
                RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_block", block));
                RoundtableDiagnostics.LogError($"[私盟] 玩家缔盟被拒：{block}");
                return false;
            }

            playerClan.Influence -= PlayerPactInfluenceCost;
            playerClan.Leader.ChangeHeroGold(-PlayerPactGoldCost);

            state.Pacts ??= new List<ClanPactRecord>();
            state.Pacts.Add(new ClanPactRecord
            {
                ClanAId = playerClan.StringId,
                ClanBId = other.StringId,
                StartDay = CurrentDay,
                DurationDays = ProactivePactDurationDays,
            });

            // 玩家亲自出手是**低频、且事后最需要核对**的事件，故用 LogError（不受「详细日志」
            // 开关控制）——否则开关一关，"玩家到底做过什么"就零留痕（2026-09-13 曾因此误判）。
            RoundtableDiagnostics.LogError(
                $"[私盟] 玩家亲自与 {other.Name} 缔结盟约（关系 {playerClan.GetRelationWithClan(other)}，"
                + $"代价：影响力 {PlayerPactInfluenceCost}、{PlayerPactGoldCost} 第纳尔）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_self", other.Name));
            return true;
        }

        /// <summary>
        /// 玩家主动撕毁与某家族的盟约。**不是免费的**：对方族长对你的观感下降 10 点——
        /// 否则玩家可以随时结盟解盟当调参面板用，而"盟约"二字也就没了分量。
        /// </summary>
        public static bool PlayerBreakPact(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = GetState(kingdom);
            if (playerClan?.Leader == null || other == null || state?.Pacts == null) return false;
            if (!HasPact(state, playerClan, other)) return false;

            state.Pacts.RemoveAll(p => p != null
                && ((p.ClanAId == playerClan.StringId && p.ClanBId == other.StringId)
                 || (p.ClanAId == other.StringId && p.ClanBId == playerClan.StringId)));

            var ha = playerClan.Leader;
            var hb = other.Leader;
            if (ha != null && hb != null && ha != hb)
            {
                // 走原生关系变更流程，复用其边界处理（与协防驳回同一套做法）
                try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(ha, hb, -BreakPactRelationPenalty); }
                catch { /* 关系调整失败不影响解盟本身 */ }
            }

            RoundtableDiagnostics.LogError(
                $"[私盟] 玩家撕毁与 {other.Name} 的盟约（关系 −{BreakPactRelationPenalty}）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_broken_self", other.Name));
            return true;
        }

        /// <summary>
        /// 玩家能否与 <paramref name="other"/> 结派（与它结为新派，或加入它所在的派）；
        /// 能则返回 null，不能则返回原因。判据与自动路径同一套阈值（<see cref="FactionRelation"/> 等），
        /// 不做付费折扣——结派是政治认同，买不来。
        /// </summary>
        public static string PlayerFactionBlockReason(Kingdom kingdom, KingdomState state, Clan other)
        {
            // 先过"这件事本身能不能做"的闸（与一级动作行共用），再看与具体对象的条件
            string gate = PlayerFactionActionBlockReason(kingdom, state);
            if (gate != null) return gate;

            var playerClan = Clan.PlayerClan;
            if (other == null || other == playerClan) return Localizer.Get("politics_block_faction_self");
            if (other.Leader == null) return Localizer.Get("politics_block_faction_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (other == kingdom.RulingClan) return Localizer.Get("politics_block_faction_ruling", other.Name);

            int rel = playerClan.GetRelationWithClan(other);
            if (rel < FactionRelation)
                return Localizer.Get("politics_block_faction_relation", other.Name, rel, FactionRelation);

            // 对方已在派中 → 走"加入"的判据：派未满、与派领袖未反目
            var hisFaction = state.Factions?.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));
            if (hisFaction != null)
            {
                if (hisFaction.MemberClanIds.Count >= MaxFactionSize)
                    return Localizer.Get("politics_block_faction_full", ClanNameOf(hisFaction.LeaderClanId), MaxFactionSize);

                var fLeader = Clan.All.FirstOrDefault(c => c.StringId == hisFaction.LeaderClanId);
                if (fLeader != null && playerClan.GetRelationWithClan(fLeader) < FactionBreakRelation)
                    return Localizer.Get("politics_block_faction_rival", fLeader.Name, FactionBreakRelation);

                // 自动路径要求"派内至少有一人与自己关系够好"——此处不必重复要求，
                // 因为玩家**指名**要加入的就是 other 所在的派，而上面已核过与 other 的关系。
                return null;
            }

            return null;   // 双方皆无派 → 结为新派
        }

        /// <summary>
        /// 玩家亲自出手结派：对方无派则结为新派，对方在派中则加入该派。
        /// 领袖仍按**影响力最高者**定（与自动路径同规，见 <see cref="RefreshFactionLeader"/>）——
        /// 于是玩家可能一进去就凭影响力当了首领，也可能只是入伙。
        /// </summary>
        public static bool PlayerForgeFaction(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = kingdom != null ? GetOrCreateState(kingdom) : null;

            string block = PlayerFactionBlockReason(kingdom, state, other);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_block", block));
                RoundtableDiagnostics.LogError($"[派系] 玩家结派被拒：{block}");
                return false;
            }

            state.Factions ??= new List<ClanFaction>();

            var target = state.Factions.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));

            if (target != null)
            {
                string leaderBefore = ClanNameOf(target.LeaderClanId);
                target.MemberClanIds.Add(playerClan.StringId);
                RefreshFactionLeader(target);
                bool becameLeader = target.LeaderClanId == playerClan.StringId;
                RoundtableDiagnostics.LogError(becameLeader
                    ? $"[派系] 玩家加入以 {leaderBefore} 为首的派系，并凭影响力成为新首领"
                    : $"[派系] 玩家加入以 {leaderBefore} 为首的派系");
                RoundtableDiagnostics.Notify(Localizer.Get(becameLeader
                    ? "notify_faction_player_join_leader"
                    : "notify_faction_player_join", leaderBefore));
                return true;
            }

            var leader = playerClan.Influence >= other.Influence ? playerClan : other;
            var junior = leader == playerClan ? other : playerClan;
            state.Factions.Add(new ClanFaction
            {
                LeaderClanId = leader.StringId,
                MemberClanIds = new List<string> { leader.StringId, junior.StringId },
                StartDay = CurrentDay,
            });
            RoundtableDiagnostics.LogError($"[派系] 玩家与 {other.Name} 结为新派系，以 {leader.Name} 为首");
            RoundtableDiagnostics.Notify(Localizer.Get(leader == playerClan
                ? "notify_faction_player_form_self_leader"
                : "notify_faction_player_form_other_leader", other.Name));
            return true;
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

        #region 君主训示（2026-09-13 立）

        // 缘起：玩家是君主，三条政治动作却全不可用——缔结私盟要和平（他常年作战）、
        // 组建派系**永久不可**（君主不结党）、解除盟约要有盟可解（他从没结成过）。
        // 于是点开界面只能看，什么也做不了。
        //
        // 定案（用户 2026-09-13）：开战就安心打仗，结党营私留到和平时期；
        // 君主**能看、能给派系老大递句话**就够了——"你们这一派多拉些军团打一打"、
        // "你们这个派系该多守守本土"。故本段只做「训示」，不开战时的口子。

        /// <summary>训示的有效期（游戏日）。到期自然失效，君主需重申——免得一次点击定终身。</summary>
        public const int DirectiveDurationDays = 90;

        /// <summary>
        /// 首领愿意领命所需的关系门槛。
        /// 训示是「建议」而非「命令」：交情不够，对方**婉拒**——于是"君主能否号令朝堂"
        /// 落回平日的人情经营，而不是一个按下必成的按钮。
        /// </summary>
        public const int DirectiveObeyRelation = 10;

        /// <summary>倾向调剂的持续小时数。超时后游戏自身的判断自动接管，故每日需重新下发。</summary>
        private const float DirectiveInitiativeHours = 30f;

        /// <summary>主动出击的倾向：高进攻、低规避。</summary>
        private const float AggressiveAttackInitiative = 2f;
        private const float AggressiveAvoidInitiative = 0.5f;

        /// <summary>固守本土的倾向：低进攻、高规避。</summary>
        private const float DefensiveAttackInitiative = 0.5f;
        private const float DefensiveAvoidInitiative = 2f;

        /// <summary>训示的名称。界面与日志共用这一份，避免两处各写一套说法。</summary>
        public static string DirectiveName(FactionDirective directive)
        {
            switch (directive)
            {
                case FactionDirective.Aggressive: return Localizer.Get("directive_aggressive");
                case FactionDirective.Defensive: return Localizer.Get("directive_defensive");
                default: return Localizer.Get("directive_none");
            }
        }

        /// <summary>该派系**当前仍然有效**的训示（没下过、或已过期，都返回 None）。</summary>
        public static FactionDirective ActiveDirective(ClanFaction faction)
        {
            if (faction == null || faction.Directive <= 0) return FactionDirective.None;
            if (CurrentDay - faction.DirectiveDay >= DirectiveDurationDays) return FactionDirective.None;
            return (FactionDirective)faction.Directive;
        }

        /// <summary>训示剩余天数；无训示返回 0。</summary>
        public static int DirectiveRemainingDays(ClanFaction faction)
        {
            if (ActiveDirective(faction) == FactionDirective.None) return 0;
            int left = DirectiveDurationDays - (CurrentDay - faction.DirectiveDay);
            return left > 0 ? left : 0;
        }

        /// <summary>
        /// 玩家（君主）能否训示派系；能则返回 null，否则返回原因。
        /// 与其余玩家动作同规：**一级动作行的置灰依据，就是执行时的判据**。
        /// </summary>
        public static string PlayerDirectiveActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            if (playerClan != kingdom.RulingClan)
                return Localizer.Get("politics_block_directive_not_ruler");
            if ((state.Factions?.Count ?? 0) == 0)
                return Localizer.Get("politics_block_directive_no_faction");
            return null;
        }

        /// <summary>君主向某派系下达训示；返回是否被接受（首领婉拒时为 false）。</summary>
        public static bool PlayerIssueDirective(Kingdom kingdom, KingdomState state,
            ClanFaction faction, FactionDirective directive)
        {
            string block = PlayerDirectiveActionBlockReason(kingdom, state);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_block", block));
                RoundtableDiagnostics.LogError($"[训示] 玩家训示未成：{block}");
                return false;
            }
            if (faction == null || directive == FactionDirective.None) return false;

            var playerClan = Clan.PlayerClan;
            var leaderClan = Clan.All.FirstOrDefault(c => c?.StringId == faction.LeaderClanId);
            if (leaderClan?.Leader == null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_no_leader"));
                RoundtableDiagnostics.LogError($"[训示] 玩家训示失败：首领 {faction.LeaderClanId} 已无族长");
                return false;
            }

            string leaderName = ClanNameById(faction.LeaderClanId);
            string directiveName = DirectiveName(directive);
            int relation = playerClan.GetRelationWithClan(leaderClan);

            if (relation < DirectiveObeyRelation)
            {
                // 不听。这是「建议」的固有代价，也正是这个动作的性子所在。
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_declined",
                    leaderName, directiveName, relation));
                RoundtableDiagnostics.LogError(
                    $"[训示] 玩家训示 {leaderName} 一派「{directiveName}」被婉拒："
                    + $"关系 {relation} < {DirectiveObeyRelation}");
                return false;
            }

            faction.Directive = (int)directive;
            faction.DirectiveDay = CurrentDay;

            // 真刀真枪的调度只在此刻做一次；日常维护只用柔和的倾向调剂（见 UpdateDirectives）
            int moved = ApplyDirective(kingdom, faction, directive, true);

            RoundtableDiagnostics.LogError(
                $"[训示] 玩家令 {leaderName} 一派「{directiveName}」（关系 {relation}）："
                + $"当场调度 {moved} 支部队，有效 {DirectiveDurationDays} 日");
            RoundtableDiagnostics.Notify(Localizer.Get(moved > 0
                ? "notify_directive_obey_moved"
                : "notify_directive_obey", leaderName, directiveName, moved));
            return true;
        }

        /// <summary>君主收回对某派系的训示，任其自行其是。</summary>
        public static bool PlayerRevokeDirective(Kingdom kingdom, KingdomState state, ClanFaction faction)
        {
            string block = PlayerDirectiveActionBlockReason(kingdom, state);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_block", block));
                return false;
            }
            if (faction == null) return false;

            string leaderName = ClanNameById(faction.LeaderClanId);
            string was = DirectiveName(ActiveDirective(faction));
            faction.Directive = 0;
            faction.DirectiveDay = 0;

            RoundtableDiagnostics.LogError($"[训示] 玩家收回对 {leaderName} 一派的训示（原为「{was}」）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_revoked", leaderName, was));
            return true;
        }

        /// <summary>
        /// 每日维护训示（挂在 <see cref="StateManager.DailyUpdate"/>，紧随 UpdateFactions 之后）。
        ///
        /// **为什么不每天重下军令**：行军令会打断部队手上正在做的事，日日重下就是日日打断——
        /// 本国刚修过"退出→加入"的日日空转（见 CHANGELOG 2026-09-12），同类教训不犯第二次。
        /// 故这里只做一件事：用 <c>MobilePartyAi.SetInitiative</c> 这味**自带复位**的柔和调剂
        /// 给派内部队加一点攻守倾向（超时后游戏自身的判断自动接管）；
        /// 真刀真枪的调度只在下达的那一刻做一次。
        /// </summary>
        public static void UpdateDirectives(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.Factions == null) return;

            for (int i = 0; i < state.Factions.Count; i++)
            {
                var faction = state.Factions[i];
                if (faction == null) continue;

                var active = ActiveDirective(faction);
                if (active == FactionDirective.None)
                {
                    if (faction.Directive > 0)
                    {
                        // 刚过期：清掉标记并留痕——玩家该知道训示不再生效了
                        RoundtableDiagnostics.LogError(
                            $"[训示] 对 {ClanNameById(faction.LeaderClanId)} 一派的训示已满 "
                            + $"{DirectiveDurationDays} 日，自然失效");
                        faction.Directive = 0;
                        faction.DirectiveDay = 0;
                    }
                    continue;
                }

                try
                {
                    ApplyDirective(kingdom, faction, active, false);
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log(
                        $"[训示] 维护 {ClanNameById(faction.LeaderClanId)} 一派训示时出错：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 把训示落到派内各家族族长的部队上，返回被触及的部队数。
        ///
        /// <paramref name="issueOrders"/> 为 true 时才下**行军令**，且只在下达那一刻；
        /// 日常维护传 false，只调倾向、不碰行军。
        ///
        /// 三处不碰：玩家自己的队伍（不替玩家做主）、已在军团中的队伍（军团自有其调度，
        /// 插手只会把军团拆散）、以及没有族长带队的家族。
        /// </summary>
        private static int ApplyDirective(Kingdom kingdom, ClanFaction faction,
            FactionDirective directive, bool issueOrders)
        {
            if (faction?.MemberClanIds == null || directive == FactionDirective.None) return 0;

            bool aggressive = directive == FactionDirective.Aggressive;
            float attack = aggressive ? AggressiveAttackInitiative : DefensiveAttackInitiative;
            float avoid = aggressive ? AggressiveAvoidInitiative : DefensiveAvoidInitiative;

            int touched = 0;
            foreach (var memberId in faction.MemberClanIds)
            {
                var clan = Clan.All.FirstOrDefault(c => c?.StringId == memberId);
                var party = clan?.Leader?.PartyBelongedTo;
                if (party == null || party.IsMainParty || party.Army != null) continue;

                try
                {
                    party.Ai.SetInitiative(attack, avoid, DirectiveInitiativeHours);

                    // 只在对方**手上没活**的时候才下军令——免得把正在围城/守城的队伍拽走
                    bool idle = party.DefaultBehavior == AiBehavior.None
                                || party.DefaultBehavior == AiBehavior.Hold;
                    if (issueOrders && idle) IssueDirectiveOrder(kingdom, party, aggressive);

                    touched++;
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log($"[训示] {ClanNameById(memberId)} 的部队未能受领：{ex.Message}");
                }
            }
            return touched;
        }

        /// <summary>下发行军令：出击则扑向最近的敌国城池，固守则收回自家最近的封地。</summary>
        private static void IssueDirectiveOrder(Kingdom kingdom, MobileParty party, bool aggressive)
        {
            if (aggressive)
            {
                var target = NearestEnemySettlement(kingdom, party);
                if (target != null)
                    party.SetMoveBesiegeSettlement(target, MobileParty.NavigationType.Default);
            }
            else
            {
                var home = NearestOwnedSettlement(party);
                if (home != null)
                    party.SetMoveDefendSettlement(home, false, MobileParty.NavigationType.Default);
            }
        }

        /// <summary>本国交战方中离该队最近的城镇/城堡；无战事或无目标时返回 null。</summary>
        private static Settlement NearestEnemySettlement(Kingdom kingdom, MobileParty party)
        {
            Settlement best = null;
            float bestDistance = float.MaxValue;

            foreach (var settlement in Settlement.All)
            {
                if (settlement == null || (!settlement.IsTown && !settlement.IsCastle)) continue;

                var owner = settlement.OwnerClan?.Kingdom;
                if (owner == null || owner == kingdom || !kingdom.IsAtWarWith(owner)) continue;

                float distance = party.Position.Distance(settlement.Position);
                if (distance < bestDistance) { bestDistance = distance; best = settlement; }
            }
            return best;
        }

        /// <summary>该队所属家族离它最近的自家封地；没有封地时返回 null。</summary>
        private static Settlement NearestOwnedSettlement(MobileParty party)
        {
            var clan = party.ActualClan;
            if (clan?.Settlements == null) return null;

            Settlement best = null;
            float bestDistance = float.MaxValue;

            foreach (var settlement in clan.Settlements)
            {
                if (settlement == null) continue;

                float distance = party.Position.Distance(settlement.Position);
                if (distance < bestDistance) { bestDistance = distance; best = settlement; }
            }
            return best;
        }

        #endregion
    }
}
