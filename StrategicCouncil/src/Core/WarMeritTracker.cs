using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 战功账本（2026-09-16 新增）：**真实战功**，来源是原生 `MapEvent` 结算。
    ///
    /// **为什么必须要有它**：此前 <c>FiefAuctionEngine.RankContributors</c> 用「家族影响力」近似战功
    /// （原注释自认"真实战功需挂原生战斗事件统计（P2 后续可换）"）。后果是**"参战"这个行为在系统里
    /// 根本不存在**——榜单只看 <c>Clan.Influence</c>，影响力最高的君主永远是"战功第一"
    /// （实测日志：`战功第一：珀特洛斯`/`戴·梅罗克`/`科穆诺斯` 全是各国君主）。
    /// 玩家反馈"全程带军团攻城，君主就是不给城"即源于此：他把仗打完了，系统却从未看见。
    ///
    /// **本类做三件事**：
    ///   1. 如实记下「谁在哪场据点战出了多少力」（取原生 `ContributionToBattle`），
    ///      供分封排序消费——论功行赏从此有据；
    ///   2. 参战即降不忠（<see cref="SiegeParticipationRelief"/>）——出力有了政治回报。
    ///      此前不忠只有两个下降通道：每日自然恢复 −0.01、被褫夺封地 −3（惩罚），
    ///      **没有任何一条是为"立功"准备的**，这正是玩家"越打越不忠"的死结；
    ///   3. 记「参战信用」（<see cref="HasActiveLoyaltyCredit"/>）——出过力的人在一段时间内
    ///      免缴每日的**国家层面**不忠加压（动员/交战两项）。只有第 2 条仍不够：
    ///      那两项战争期合计 +0.08/天，一次 −1 只抵得上十几天，连年征战照样被推到越线。
    ///
    /// **刻意不进存档**：与 `FiefAuctionState` 同一取舍（变更案 §7.1）。读档后未结算的战功丢失，
    /// 分封排序回落到影响力口径（见 `RankContributors` 的兜底分支）。相比"读档卡死"，
    /// 宁可丢一次战功——这与本仓库既有的持久化纪律一致。
    /// </summary>
    internal static class WarMeritTracker
    {
        /// <summary>据点战参战的不忠回落（每场）。连打数城可把越线的不忠拉回线下。</summary>
        private const float SiegeParticipationRelief = 1f;

        /// <summary>参战记功的下限门槛：贡献或投入兵力为 0 的"挂名部队"不计。</summary>
        private const int MinParticipatingTroops = 1;

        /// <summary>
        /// 「参战信用」的有效天数（2026-09-16）：这期间该家族免缴每日的**国家层面加压**
        /// （动员 + 交战两项，见 <c>StateManager.UpdateClanLoyalty</c>）。
        ///
        /// 为什么非要有它：那两项在战争期合计 +0.08/天，且**与"谁出了力"毫无关系**——
        /// 个人项只有"与君主关系 / 小家族 / 低阶"。连年征战者与在家躺着的人在分数上完全一样，
        /// 于是"打生打死"反而纯亏：你打你的，分数照涨，到头来照样被抄家。
        /// 让出过力的人在这段时间里免缴，才谈得上"出力有回报"。
        /// </summary>
        private const int LoyaltyCreditDays = 60;

        /// <summary>settlementId → (clanId → 战功权重)。同城再战即覆盖，只留最近一场。</summary>
        private static readonly Dictionary<string, Dictionary<string, int>> SiegeMerits
            = new Dictionary<string, Dictionary<string, int>>();

        /// <summary>clanId → 最近一次参战的地图日（<see cref="HasActiveLoyaltyCredit"/> 的判据）。</summary>
        private static readonly Dictionary<string, int> LastFoughtDay = new Dictionary<string, int>();

        /// <summary>清空账本（开局/读档时调用，避免上一战局的战功残留）。</summary>
        public static void Reset()
        {
            SiegeMerits.Clear();
            LastFoughtDay.Clear();
        }

        /// <summary>
        /// 该家族是否持有**参战信用**：近期上过据点战场，则在 <see cref="LoyaltyCreditDays"/>
        /// 天内免缴国家层面的每日不忠加压（"与君主关系差"这类个人因素照算，不在豁免之列）。
        /// </summary>
        public static bool HasActiveLoyaltyCredit(Clan clan)
        {
            if (clan == null) return false;
            if (!LastFoughtDay.TryGetValue(clan.StringId, out int day)) return false;
            return RoundtableEngine.CurrentDay - day <= LoyaltyCreditDays;
        }

        /// <summary>
        /// 战斗结束挂点（订阅 <c>CampaignEvents.MapEventEnded</c>）。
        /// 全程 try/catch 兜底：观测类逻辑异常绝不允许从事件链里抛出而波及原生结算。
        /// </summary>
        public static void OnMapEventEnded(MapEvent mapEvent)
        {
            // **2026-10-18 用户口径（战损比也计入疲劳）**：先把双方伤亡计入累计。
            // 与战功榜**互不影响**（那套只记据点战，伤亡大头在野战）。
            try { AccumulateCasualties(mapEvent); }
            catch { }

            try
            {
                HandleMapEventEnded(mapEvent);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[战功] 结算异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 取一座城最近一场据点战的战功榜（`clanId` 按战功降序）。
        /// 只保留仍属该王国的家族——攻城后到分封间隔数日，期间可能有家族易主，
        /// 不存在的成员不该出现在候选里。
        /// </summary>
        public static List<string> RankByMerit(Kingdom kingdom, Settlement settlement)
        {
            var result = new List<string>();
            if (kingdom == null || settlement == null) return result;
            if (!SiegeMerits.TryGetValue(settlement.StringId, out var merits) || merits.Count == 0) return result;

            // **2026-10-18 用户实测（「奥曼法德堡」被免费分给雇佣兵「黄金野猪兵团」）**：
            // **雇佣兵不进战功榜**（与 `RankMeritClans` 同一口径）——他们是这次"战功第一 ⇒ 免费分封"
            // 链条的**源头**：只要在攻城里出过兵就会被记功，进而拿下第一名，被顺位授地。
            var valid = new HashSet<string>(
                kingdom.Clans.Where(c => c?.Leader != null
                    && !RoundtableEngine.IsMercenaryClan(c)).Select(c => c.StringId));

            return merits
                .Where(kv => kv.Value > 0 && valid.Contains(kv.Key))
                .OrderByDescending(kv => kv.Value)
                .Select(kv => kv.Key)
                .Take(5)
                .ToList();
        }

        /// <summary>
        /// **攻城待偿份额**（**2026-11-01 用户口径**）：把该据点上一场据点战的战功，
        /// 归一化成**总计 `<paramref name="pool"/>`** 的待偿权重，供 `FiefClaimLedger` 落账。
        ///
        /// 口径与 <see cref="RankByMerit"/> **同源**（只算仍属该王国、有族长、非雇佣兵），
        /// 另加两条本机制专属的过滤：
        ///   · **排除统治家族**——君主自己不记"参战待偿"（其不忠无意义，且卖地的就是君主）；
        ///   · **最多 8 家**——避免大战里几十家各分一点，账目与日志都失去可读性。
        ///
        /// ⚠️ 查无战功（外交移交/叛变/读档丢失）⇒ 返回空表 ⇒ **不挂待偿**（非战斗易主没有"参战家族"）。
        /// ⚠️ 权重是**比例**（合计 = pool），不是战功原值；分红/关系罚都按比例算。
        /// </summary>
        public static List<FiefClaimShare> GetSiegeClaimShares(Kingdom kingdom, Settlement settlement, float pool)
        {
            var result = new List<FiefClaimShare>();
            if (kingdom == null || settlement?.StringId == null || pool <= 0f) return result;
            if (!SiegeMerits.TryGetValue(settlement.StringId, out var merits) || merits.Count == 0) return result;

            var valid = new HashSet<string>(
                kingdom.Clans
                    .Where(c => c?.Leader != null
                                && c != kingdom.RulingClan
                                && !RoundtableEngine.IsMercenaryClan(c))
                    .Select(c => c.StringId));

            var top = merits
                .Where(kv => kv.Value > 0 && valid.Contains(kv.Key))
                .OrderByDescending(kv => kv.Value)
                .Take(FiefClaimLedger.MaxClaimantsPerFief)
                .ToList();
            if (top.Count == 0) return result;

            var weights = FiefClaimMath.Normalize(top.Select(kv => (float)kv.Value).ToList(), pool);
            for (int i = 0; i < top.Count; i++)
            {
                if (weights[i] <= 0f) continue;
                result.Add(new FiefClaimShare { ClanId = top[i].Key, Weight = weights[i] });
            }
            return result;
        }

        /// <summary>
        /// **按王国汇总**的家族级战功榜（2026-09-20 新增，变更案 §4.3）——供「立族」取候选家族。
        ///
        /// 与 <see cref="RankByMerit"/> 的差别只有一处：后者要一个**据点上下文**（"这座城是谁打下来的"），
        /// 本方法**不带据点**，把王国内各据点的战功按 `clanId` 累加成一个家族级榜单。
        ///
        /// ⚠️ **口径须写清**：账本每座城**只留最近一场**（同城再战即覆盖，见 <see cref="HandleMapEventEnded"/>），
        /// 故此处累加出来的是"**各城最近一场之和**"，**不是生涯总战功**。日志与文档都要这么读。
        ///
        /// 兜底与 <see cref="FiefAuctionEngine.RankContributors"/> **逐字同口径**：
        /// 有战功 → 按战功降序；**一例战功都查不到** → 回落 `Clan.Influence` 降序
        /// （外交移交 / 叛变 / 读档丢失这些非战斗来源本就没有战功可查）。
        ///
        /// **只增不改**：纯取数口，不触碰既有 API、不写入任何状态、不进存档（口径同 §4.3）。
        /// </summary>
        public static List<string> RankMeritClans(Kingdom kingdom)
        {
            var result = new List<string>();
            if (kingdom == null) return result;

            // 过滤口径照抄既有实现（RankByMerit）：家族得还有领袖才算数。
            // **2026-10-18 用户实测（「奥曼法德堡」被免费分给雇佣兵「黄金野猪兵团」）**：
            // **雇佣兵不进战功榜** —— 他们随战事受雇、本就无封地资格（见 `WantsMoreLand` 等五处），
            // 但只要在攻城里出过兵，`[战功]` 就会记上，进而拿下"战功第一"，
            // 被 `FirstLoyalCandidate` 顺位免费分封 ⇒ 这是"雇佣兵拿到城"的**第四条路**（源头）。
            var valid = new HashSet<string>(
                kingdom.Clans.Where(c => c?.Leader != null
                    && !RoundtableEngine.IsMercenaryClan(c)).Select(c => c.StringId));

            // 跨据点按 clanId 累加：二级键本身就是 clanId，故汇总无歧义
            var totals = new Dictionary<string, int>();
            foreach (var perSettlement in SiegeMerits.Values)
            {
                foreach (var kv in perSettlement)
                {
                    if (kv.Value <= 0 || !valid.Contains(kv.Key)) continue;
                    totals[kv.Key] = totals.TryGetValue(kv.Key, out var prev) ? prev + kv.Value : kv.Value;
                }
            }

            if (totals.Count > 0)
            {
                return totals
                    .OrderByDescending(kv => kv.Value)
                    .Select(kv => kv.Key)
                    .Take(5)
                    .ToList();
            }

            // 兜底：一例战功都没有（非战斗易主 / 读档丢失）→ 沿用影响力口径，与 RankContributors 一致
            return RankByInfluence(kingdom);
        }

        /// <summary>
        /// **查无战功时的影响力回落**（取前 5 家，只算有族长的家族）。
        ///
        /// **P2-3（2026-10-01 交叉审核）**：本口径原先在**两处各写一份**（本类 ＋ `FiefAuctionEngine`
        /// 的"非战斗易主"分支）——今天取值相同、无行为差异，但**改一处即静默漂移**（§六 单一数据源明令禁止）。
        /// 现收进本方法，两处共用；要改口径只改这里。
        /// </summary>
        public static List<string> RankByInfluence(Kingdom kingdom, int top = 5)
        {
            if (kingdom?.Clans == null) return new List<string>();
            return kingdom.Clans
                .Where(c => c?.Leader != null)
                .OrderByDescending(c => c.Influence)
                .Take(top)
                .Select(c => c.StringId)
                .ToList();
        }

        /// <summary>
        /// **伤亡累计**（**2026-10-18 用户口径**："我方和对方战损比 1:3 不该加权，3:1 则疲劳积累极快"）。
        ///
        /// 只统计**玩家王国参与**的战役（疲劳只对玩家王国算；AI 王国的疲劳不驱动议和以外的决策，先不做）。
        /// 取 `MapEventSide.CasualtyStrength`（该方伤亡总战力）—— **据点战与野战都记**，
        /// 因为伤亡大头在野战，只记据点战会让比例严重失真。
        /// </summary>
        private static void AccumulateCasualties(MapEvent e)
        {
            if (e == null) return;
            var atk = e.AttackerSide;
            var def = e.DefenderSide;
            if (atk == null || def == null) return;

            // **2026-10-18 用户口径（"扩大吧，统一到所有国家"）**：
            // **每一方参战的每个王国各记一次**（攻方记自己的伤亡、守方也记自己的），
            // 每国的 `KingdomState` 只存"自己的 / 对面的"，因此天然按国分开。
            // ⇒ 效果：不只有玩家会厌战，**被打惨的 AI 也会**（议和评分读的正是它自己的疲劳）。
            //
            // ⚠️ 联军情形（一侧多国）：各盟国都记**该侧全量**伤亡 —— 比例仍然正确
            //   （双方都按侧计），精确分摊需要按兵力占比，属可接受的粗略口径。
            AccumulateOneSide(atk, def, "攻");
            AccumulateOneSide(def, atk, "守");
        }

        private static void AccumulateOneSide(MapEventSide mineSide, MapEventSide foeSide, string tag)
        {
            float myLoss = mineSide?.CasualtyStrength ?? 0f;
            float foeLoss = foeSide?.CasualtyStrength ?? 0f;
            if (myLoss <= 0f && foeLoss <= 0f) return;

            foreach (var k in KingdomsOfSide(mineSide))
            {
                if (k == null) continue;
                var st = RoundtableEngine.GetOrCreateState(k);   // AI 王国可能还没开会 ⇒ 建一份（只记数，不弹 UI）
                if (st == null) continue;

                st.SelfCasualtyStrength += Math.Max(0f, myLoss);
                st.FoeCasualtyStrength += Math.Max(0f, foeLoss);

                float ratio = st.FoeCasualtyStrength > 1f
                    ? st.SelfCasualtyStrength / st.FoeCasualtyStrength : 0f;

                // 只记玩家王国与"打得惨"的（比例 > 1）⇒ 避免每场战役把日志刷满。
                bool playerSide = k == Clan.PlayerClan?.Kingdom;
                if (playerSide || ratio > 1f)
                {
                    RoundtableDiagnostics.Log(
                        $"[战损累计·{tag}] {k.Name} 本役 我 {myLoss:F0} : 敌 {foeLoss:F0}"
                        + $"｜累计 我 {st.SelfCasualtyStrength:F0} : 敌 {st.FoeCasualtyStrength:F0}"
                        + $"（比例 {ratio:F2} ⇒ 疲劳倍率 ×{WarFatigueMath.Multiplier(st):F2}）");
                }
            }
        }

        /// <summary>某侧参战的**王国**（去重；雇佣兵/无国势力返回空）。</summary>
        private static List<Kingdom> KingdomsOfSide(MapEventSide side)
        {
            var list = new List<Kingdom>();
            if (side?.Parties == null) return list;
            foreach (var p in side.Parties)
            {
                var k = p?.Party?.MapFaction as Kingdom;
                if (k != null && !list.Contains(k)) list.Add(k);
            }
            return list;
        }

        private static void HandleMapEventEnded(MapEvent e)
        {
            var settlement = e?.MapEventSettlement;
            if (settlement == null) return;   // 只记据点战（攻城/突围/守城）；野战不计功

            var clans = new Dictionary<string, Clan>();
            var attackerMerits = new Dictionary<string, int>();

            CollectSide(e?.AttackerSide, clans, attackerMerits);   // 攻方：既记功也降不忠
            CollectSide(e?.DefenderSide, clans, null);             // 守方：只降不忠

            if (clans.Count == 0) return;

            // 战功榜**只收攻方**：城池易主只可能由攻方拿下，分封排序要的正是这份名单。
            if (attackerMerits.Count > 0)
                SiegeMerits[settlement.StringId] = attackerMerits;

            // 不忠回落则对**攻守双方**都生效——守土同样是忠。
            // 只认攻方是先前版本的漏项：玩家派兵守住自己的城，同样出了力，却拿不到任何回报，
            // 与"我打生打死系统看不见"是同一个病。
            string name = settlement.Name?.ToString() ?? settlement.StringId;
            int today = RoundtableEngine.CurrentDay;
            foreach (var clan in clans.Values)
            {
                if (clan == clan.Kingdom?.RulingClan) continue;   // 君主不记（其不忠无意义）
                LastFoughtDay[clan.StringId] = today;             // 记下参战信用，供每日不忠结算豁免加压
                var state = RoundtableEngine.GetState(clan.Kingdom);
                StateManager.ReduceDisloyalty(
                    state, clan, SiegeParticipationRelief, "violation_merit_siege", name);
            }
        }

        /// <summary>
        /// 收拢一方的参战家族。<paramref name="merits"/> 非空时同时登记战功权重
        /// （实打实的贡献为主、投入兵力为次，保证纯围城这种贡献为 0 的情形也有次序）。
        /// </summary>
        private static void CollectSide(MapEventSide side, Dictionary<string, Clan> clans,
            Dictionary<string, int> merits)
        {
            if (side?.Parties == null) return;

            foreach (var eventParty in side.Parties)
            {
                var clan = ResolveClan(eventParty?.Party);
                if (clan?.Kingdom == null) continue;

                int contribution = eventParty.ContributionToBattle;
                int troops = eventParty.ParticipatingTroopCount;

                // 把部队拉到城下的就算参战（贡献可能因自动结算而为 0），
                // 但"一个人头都没出"的挂名部队不算。
                if (contribution <= 0 && troops < MinParticipatingTroops) continue;

                clans[clan.StringId] = clan;

                if (merits == null) continue;
                int weight = Math.Max(contribution, 0) * 1000 + Math.Max(troops, 0);
                merits[clan.StringId] = merits.TryGetValue(clan.StringId, out var prev)
                    ? prev + weight
                    : weight;
            }
        }

        /// <summary>
        /// 从原生 party 解析所属家族。两条路都试：正规军走 <c>MobileParty.ActualClan</c>，
        /// 据点/其他类型的 party（无 MobileParty）回落到 <c>Owner</c> 英雄的家族。
        /// </summary>
        private static Clan ResolveClan(PartyBase party)
        {
            if (party == null) return null;
            var mobile = party.MobileParty;
            if (mobile?.ActualClan != null) return mobile.ActualClan;
            return party.Owner?.Clan;
        }
    }
}
