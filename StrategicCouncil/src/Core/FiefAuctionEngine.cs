using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 分封圆桌引擎（变更案 §2）：攻下城池后第 3 天召开分封竞标，各家族以第纳尔竞标城池归属；
    /// 战功前三但财力不足者可申请军功贷款；分封结果会反作用于封臣不忠值。
    ///
    /// 设计取舍（与本项目一贯原则一致）：
    ///   · **触发用每日 diff，不挂原生事件**——`ChangeOwnerOfSettlementAction` 相关的事件签名随版本变动，
    ///     而每日 diff 已被 `RoundtableWarTracker` 长期验证，且天然把同一天的多次易主合并。
    ///   · **状态刻意不进存档**（变更案 §7.1 选择性持久化）：读档后未结算的竞标会丢失，属已知取舍。
    ///   · **玩家缺席不会自动出价**：只弹一次出价界面，不代玩家决策。
    /// </summary>
    public static class FiefAuctionEngine
    {
        /// <summary>攻下城池后第几天召开分封圆桌。</summary>
        public const int AuctionDelayDays = 3;

        /// <summary>竞标持续天数。</summary>
        public const int AuctionDurationDays = 3;

        /// <summary>评估价 = 年收入 × 该倍数。</summary>
        public const int BasePriceYears = 3;

        /// <summary>军功贷款年利率。</summary>
        public const float LoanInterestRate = 0.05f;

        /// <summary>军功贷款期限（天，2 年）。</summary>
        public const int LoanTermDays = 168;

        /// <summary>每季（21 天）应还本金。</summary>
        public const int SeasonDays = 21;

        /// <summary>游戏历法一年 = 84 天（每季 21 天）。用于把"年利率"折算成实际利息。</summary>
        public const int GameDaysPerYear = 84;

        /// <summary>
        /// 参与竞标的封地上限：已达此数的家族"依惯例不参与本次竞标"。
        /// 2026-09-11 审核修正：此前该阈值 5 在 4 处各硬编码一份（引擎 / AuctionAI / 两个 UI），
        /// 改一处就会口径漂移——收敛为单一常量。
        /// </summary>
        public const int MaxFiefsForBid = 5;

        // 易主快照：settlementId -> 所属 MapFaction 的 StringId
        private static readonly Dictionary<string, string> OwnerSnapshot = new Dictionary<string, string>();

        /// <summary>一次易主事件。</summary>
        public struct CaptureEvent
        {
            public Settlement Settlement;
            public Kingdom NewOwner;
        }

        /// <summary>清空快照（开局/读档时调用，避免上一战局残留）。</summary>
        public static void Reset() => OwnerSnapshot.Clear();

        /// <summary>
        /// 每日 diff：找出今天换了阵营的据点（战利品归属方为新主）。
        /// 与 `RoundtableWarTracker.TakeDiff` 同一套思路，每日调用一次即可。
        /// </summary>
        public static void TakeDiff(List<CaptureEvent> captures)
        {
            var current = new Dictionary<string, Settlement>();
            foreach (var s in Settlement.All)
            {
                if (s?.MapFaction == null) continue;
                current[s.StringId] = s;
            }

            foreach (var kv in current)
            {
                string newFactionId = kv.Value.MapFaction.StringId;
                if (OwnerSnapshot.TryGetValue(kv.Key, out var prevId) && prevId != newFactionId)
                {
                    var newOwner = kv.Value.MapFaction as Kingdom;
                    if (newOwner != null)
                        captures.Add(new CaptureEvent { Settlement = kv.Value, NewOwner = newOwner });
                }
            }

            OwnerSnapshot.Clear();
            foreach (var kv in current) OwnerSnapshot[kv.Key] = kv.Value.MapFaction.StringId;
        }

        /// <summary>关系不够时，申领者的影响力需达到君主的该比例才获批。</summary>
        private const float GrantInfluenceRatio = 1.2f;

        /// <summary>君主决定"自己留下"后，至少持有这么多天才接受封臣申领。</summary>
        private const int VassalRequestDelayDays = 10;

        /// <summary>
        /// 排期一场分封（易主当天调用）：**先把城池硬性收归王室**，第 AuctionDelayDays 天再开圆桌决定处置方式。
        ///
        /// "先归国王"是 2026-09-08 定下的规矩：攻下的城一律先入王室，再由国王（或玩家君主）
        /// 决定是论功行赏、挂出去拍卖、还是自己留着。这样分封才是一次**政治决策**，
        /// 而不是原生随机分配完、MOD 再事后追认一次（实测中玩家看到的是"原生先分、MOD 6 天后再改一次"）。
        /// </summary>
        public static void ScheduleFiefDistribution(Kingdom kingdom, KingdomState state, Settlement settlement)
        {
            if (kingdom == null || state == null || settlement == null) return;

            // 只分封**封地**：城镇与城堡。
            // 村庄在 Bannerlord 里不是独立封地——它依附于所属城镇/城堡，原生分配也从不
            // 单独把村子封给某个家族。此前未做类型过滤，于是任何易主的村子都进入竞标，
            // 结果分出"村子领主"这种原生并不存在的形态（实测：评估价 750 的村子被拍得）。
            if (!settlement.IsTown && !settlement.IsCastle) return;

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
            if (state.ActiveAuctions.ContainsKey(settlement.StringId)) return;

            // 第一步：硬性归王室（已是王室所有则跳过，避免无谓的易主事件）
            var ruler = kingdom.RulingClan;
            if (ruler?.Leader != null && settlement.OwnerClan != ruler)
            {
                try { ChangeOwnerOfSettlementAction.ApplyByDefault(ruler.Leader, settlement); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log($"[分封] 收归王室失败（{settlement.Name}）：{ex.Message}");
                }
            }

            int price = EstimatePrice(settlement);
            var contributors = RankContributors(kingdom);
            int today = RoundtableEngine.CurrentDay;

            state.ActiveAuctions[settlement.StringId] = new FiefAuctionState
            {
                SettlementId = settlement.StringId,
                SettlementName = settlement.Name.ToString(),
                BasePrice = price,
                CurrentBid = 0,
                CurrentBidderClanId = null,
                GrantMode = FiefGrantMode.Undecided,
                AuctionStartDay = today + AuctionDelayDays,
                AuctionEndDay = today + AuctionDelayDays + AuctionDurationDays,
                TopContributorClanId = contributors.FirstOrDefault(),
                TopContributors = contributors,
            };

            RoundtableDiagnostics.Log(
                $"[分封] {kingdom.Name} 攻下「{settlement.Name}」，先收归王室（{ClanName(ruler?.StringId)}），"
                + $"{AuctionDelayDays} 天后召开分封圆桌（评估价 {price}，战功第一：{ClanName(contributors.FirstOrDefault())}）");
        }

        /// <summary>
        /// 把尚未落槌的城池**每日钉回统治家族**（2026-09-10 补）。
        ///
        /// 存在理由：原版的「城池归属裁决」（封臣以影响力竞逐归属）是**异步的、晚于易主**的。
        /// 于是出现「MOD 刚把城收归王室、原版转头又把它判给某个封臣」——
        /// 玩家看到的便是"打下来的城还是落到了别的封臣手里"，本 MOD 的分封圆桌形同虚设。
        /// 既然立了"攻下的城一律先入王室、再由分封圆桌定夺"的规矩，
        /// 就要在落槌前把归属真正钉住：只要城的归属漂移出统治家族，每日把它拉回来。
        /// </summary>
        public static void ReassertCrownOwnership(Kingdom kingdom, KingdomState state)
        {
            if (kingdom?.RulingClan?.Leader == null || state?.ActiveAuctions == null) return;
            var ruler = kingdom.RulingClan;

            foreach (var auction in state.ActiveAuctions.Values)
            {
                if (auction == null || auction.Finalized) continue;

                var settlement = FindSettlement(auction.SettlementId);
                if (settlement == null || settlement.OwnerClan == ruler) continue;

                var driftedTo = settlement.OwnerClan;   // 须在易主前取，改完就变成统治家族了
                try
                {
                    ChangeOwnerOfSettlementAction.ApplyByDefault(ruler.Leader, settlement);
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{settlement.Name}」被原版裁决分给 {ClanName(driftedTo?.StringId)}，"
                        + $"已拉回王室（{ruler.Name}）听候分封圆桌处置");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log($"[分封] 拉回王室失败（{settlement.Name}）：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 分封圆桌：决定这座城的处置方式（2026-09-08 重构，玩家君主由 UI 拍板、不进这里）。
        ///   · 荣誉/慷慨型君主（超我 ≥ 自我）→ **免费分封**给战功第一，论功行赏；
        ///   · 贪婪型君主（自我 > 超我）→ **拍卖**，价高者得；
        ///   · 极度自我（自我 ≥ 超我 × 1.4）→ **自己留下**，等封臣来申领。
        /// </summary>
        public static void DecideGrantMode(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null) return;
            if (auction.GrantDecided || auction.Finalized) return;

            // 直接读"慷慨/算计"特质，不用统一的性格权重：
            // 权重的超我是 Honor/Mercy/Generosity 三项平均、自我只有 Calculating 一项，
            // 量纲不对等会让"免费分封"永不触发（实测一次都没走过）。
            int preference = RoundtableEngine.RulerGrantPreference(kingdom.RulingClan);
            FiefGrantMode mode = preference > 0 ? FiefGrantMode.FreeGrant
                               : preference < 0 ? FiefGrantMode.KeepByRuler
                               : FiefGrantMode.Auction;

            ApplyGrantMode(kingdom, state, auction, mode, null);
        }

        /// <summary>落实施政方式（AI 决策与玩家 UI 共用同一出口，避免两处各写一份）。</summary>
        public static void ApplyGrantMode(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            FiefGrantMode mode, Clan grantTo)
        {
            if (auction == null) return;
            auction.GrantMode = mode;
            auction.GrantDecided = true;
            auction.GrantDecidedDay = RoundtableEngine.CurrentDay;

            switch (mode)
            {
                case FiefGrantMode.FreeGrant:
                    // 论功行赏：优先战功第一；没有战功数据时退回"影响力最大者"的口径
                    GrantFree(kingdom, state, auction, grantTo ?? FindClan(auction.TopContributorClanId));
                    break;

                case FiefGrantMode.Auction:
                    // 从决策当天重新起算竞标期，避免"排期日 + 3 天"在决策前就已过期
                    auction.AuctionEndDay = RoundtableEngine.CurrentDay + AuctionDurationDays;
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{auction.SettlementName}」挂出拍卖（评估价 {auction.BasePrice}），"
                        + $"{AuctionDurationDays} 天后落槌");
                    break;

                case FiefGrantMode.KeepByRuler:
                    RoundtableDiagnostics.Log(
                        $"[分封] {kingdom?.Name} 的 {kingdom?.RulingClan?.Name} 留下「{auction.SettlementName}」，暂不分配");
                    break;
            }
        }

        /// <summary>
        /// 御前会议「挂出去拍卖」：立即开启一场竞标（2026-09-10）。
        /// 与 ScheduleFiefDistribution 的差别：后者要等 AuctionDelayDays 天才开分封圆桌定处置方式；
        /// 这里玩家已在御前会议上拍板要拍卖，故 GrantDecided 直接置位，不再二次询问。
        /// </summary>
        public static void StartAuctionNow(Kingdom kingdom, KingdomState state, Settlement settlement)
        {
            if (kingdom == null || state == null || settlement == null) return;
            if (!settlement.IsTown && !settlement.IsCastle) return;

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
            if (state.ActiveAuctions.ContainsKey(settlement.StringId)) return;

            int today = RoundtableEngine.CurrentDay;
            var contributors = RankContributors(kingdom);

            state.ActiveAuctions[settlement.StringId] = new FiefAuctionState
            {
                SettlementId = settlement.StringId,
                SettlementName = settlement.Name.ToString(),
                BasePrice = EstimatePrice(settlement),
                CurrentBid = 0,
                CurrentBidderClanId = null,
                GrantMode = FiefGrantMode.Auction,
                GrantDecided = true,               // 已拍板，跳过分封圆桌的处置询问
                GrantDecidedDay = today,
                AuctionStartDay = today,
                AuctionEndDay = today + AuctionDurationDays,
                TopContributorClanId = contributors.FirstOrDefault(),
                TopContributors = contributors,
            };

            RoundtableDiagnostics.Log(
                $"[分封] 御前会议裁定：「{settlement.Name}」挂出拍卖"
                + $"（评估价 {EstimatePrice(settlement)}），{AuctionDurationDays} 天后落槌");
        }

        /// <summary>
        /// 御前会议「分给某封臣」：直接易主（2026-09-10）。
        /// 刻意复用 GrantFree，保住"易主后果与日志只有一处"的原则——
        /// 另写一遍就会出现两处口径不一的老毛病。
        /// </summary>
        public static void GrantSettlementTo(Kingdom kingdom, KingdomState state, Settlement settlement,
            Clan target, string reason)
        {
            if (kingdom == null || state == null || settlement == null || target?.Leader == null) return;

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();

            // 该城若正挂在待处置表里就沿用那条记录（后果口径一致），否则临时造一条载体
            if (!state.ActiveAuctions.TryGetValue(settlement.StringId, out var auction))
            {
                auction = new FiefAuctionState
                {
                    SettlementId = settlement.StringId,
                    SettlementName = settlement.Name.ToString(),
                    BasePrice = EstimatePrice(settlement),
                    GrantMode = FiefGrantMode.FreeGrant,
                    GrantDecided = true,
                    GrantDecidedDay = RoundtableEngine.CurrentDay,
                    AuctionStartDay = RoundtableEngine.CurrentDay,
                    AuctionEndDay = RoundtableEngine.CurrentDay,
                    TopContributorClanId = target.StringId,
                };
            }

            GrantFree(kingdom, state, auction, target, reason);

            // 落定即撤下，免得每日 tick 再拿它问一遍。
            // **仅在真正落定时撤下**：GrantFree 在易主失败时会提前 return（不置 Finalized），
            // 此时若照样撤下，这座城的归属就被静默丢弃、无人再接续（2026-09-11 审核修正）。
            if (auction.Finalized) state.ActiveAuctions.Remove(settlement.StringId);
            else RoundtableDiagnostics.Log($"[分封] 「{settlement.Name}」本次未落定（易主失败），保留待下次重试");
        }

        /// <summary>
        /// 御前会议「封臣申领」：玩家主动索要一座王室持有的城（2026-09-10）。
        /// 审批口径与 AI 封臣**完全一致**（关系门槛 + 影响力），差别只在**申领要先付影响力代价**——
        /// 张口要城不能是免费的，否则封臣天天来敲门。
        /// </summary>
        public static bool TryPlayerClaim(Kingdom kingdom, KingdomState state, Settlement settlement,
            int influenceCost)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom?.RulingClan?.Leader == null || state == null
                || settlement == null || playerClan?.Leader == null) return false;

            if (influenceCost > 0)
            {
                try
                {
                    ChangeClanInfluenceAction.Apply(playerClan,
                        -Math.Min(influenceCost, Math.Max(0f, playerClan.Influence)));
                }
                catch { /* 扣费失败不阻断申领判定 */ }
            }

            var ruler = kingdom.RulingClan;
            int rel = playerClan.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed || playerClan.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家于御前会议申领「{settlement.Name}」获批（与君主关系 {rel}，门槛 {needed}）");
                GrantSettlementTo(kingdom, state, settlement, playerClan, Localizer.Get("grant_reason_approved_claim"));
                return true;
            }

            AddDisloyalty(state, playerClan.StringId, 1f, "fief_reason_claim_rejected");
            RoundtableDiagnostics.Log(
                $"[分封] 玩家于御前会议申领「{settlement.Name}」被驳回（与君主关系 {rel}，需 {needed}）");
            RoundtableDiagnostics.Notify(
                Localizer.Get("fief_notify_claim_rejected", ruler.Name, settlement.Name, rel, needed));
            return false;
        }

        /// <summary>
        /// 御前会议「催办分封」：把某座城的归属流程**立刻推进一步**（2026-09-10）。
        /// 按当前所处阶段各自推进，省去玩家干等：
        ///   · 尚未定夺处置方式 → 现在就开分封圆桌（跳过 AuctionDelayDays 的等待）；
        ///   · 竞标中 → 提前落槌（把 AuctionEndDay 拉到今天）；
        ///   · 王室持有 → 未满申领期的先放行，再立刻受理申领 / 角逐。
        /// </summary>
        public static void Expedite(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            if (!auction.GrantDecided)
            {
                // 跳过等待，现在就定夺处置方式。
                // 玩家君主的分封圆桌界面由 FiefExpediteUI 先行接管——引擎层不依赖 UI，
                // 能走到这里说明是 AI 君主，按既有偏好直接裁定即可。
                DecideGrantMode(kingdom, state, auction);
                return;
            }

            if (auction.GrantMode == FiefGrantMode.Auction)
            {
                auction.AuctionEndDay = RoundtableEngine.CurrentDay;   // 提前落槌
                FinalizeAuction(kingdom, state, auction);
                return;
            }

            if (auction.GrantMode == FiefGrantMode.KeepByRuler)
            {
                // 未满持有期：把决策日往前挪，使其立刻进入"可接受申领"状态
                if (!IsRequestOpen(auction))
                    auction.GrantDecidedDay = RoundtableEngine.CurrentDay - VassalRequestDelayDays;

                if (!auction.RequestHandled) ResolveContest(kingdom, state, auction);
            }
        }

        /// <summary>免费分封：不收钱，直接易主给目标家族（论功行赏，或批准封臣申领）。</summary>
        /// <paramref name="reason"/> 仅用于给玩家的提示文案，说明这座城是"为什么"到手的。
        public static void GrantFree(Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan target,
            string reason = null)
        {
            if (auction == null || auction.Finalized) return;
            reason ??= Localizer.Get("grant_reason_merit");

            var settlement = FindSettlement(auction.SettlementId);
            if (target?.Leader == null || settlement == null) return;

            try { ChangeOwnerOfSettlementAction.ApplyByDefault(target.Leader, settlement); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.Log($"[分封] 易主失败（{settlement.Name} → {target.Name}）：{ex.Message}");
                return;
            }

            auction.CurrentBid = 0;
            auction.CurrentBidderClanId = target.StringId;
            auction.Finalized = true;

            ApplyFiefAuctionConsequences(kingdom, state, auction, target);

            RoundtableDiagnostics.Log(
                $"[分封] 「{auction.SettlementName}」由 {kingdom?.RulingClan?.Name} 免费分给 {target.Name}"
                + $"（战功第一：{ClanName(auction.TopContributorClanId)}）");

            // 城"莫名其妙多出来"最让人困惑，必须让玩家知道它为什么到手：
            // 是君主论功行赏，还是批准了自家家族的申领——两者都不是凭空冒出来的。
            if (target == Clan.PlayerClan)
            {
                RoundtableDiagnostics.Notify(
                    Localizer.Get("fief_notify_granted_player", kingdom?.RulingClan?.Name, auction.SettlementName, reason));
            }
        }

        /// <summary>
        /// 封臣申领（君主选择"自己留下"之后）：封臣按性格（自我主导＝更在意实利）提出申领，
        /// 由君主定夺——关系够好就给，关系一般则看影响力是否够分量。
        /// 只处理一次（RequestHandled），避免每日重复驳回把不忠刷爆。
        /// </summary>
        public static void ProcessVassalRequests(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan?.Leader == null || state == null || auction == null) return;
            if (auction.Finalized || auction.GrantMode != FiefGrantMode.KeepByRuler) return;

            // 君主既已决定留下，就该真留住一段时间再谈申领——
            // 否则"留下"当天就被申领走，这个分支等于不存在（实测 2 分钟就被拿走了）。
            if (RoundtableEngine.CurrentDay - auction.GrantDecidedDay < VassalRequestDelayDays) return;

            var ruler = kingdom.RulingClan;
            var candidates = kingdom.Clans
                .Where(c => c?.Leader != null && c != ruler && WantsMoreLand(c))
                .ToList();
            if (candidates.Count == 0) return;

            // 申领排序：战功第一优先（论功行赏），其次才是影响力
            var applicant = candidates
                .OrderBy(c => c.StringId == auction.TopContributorClanId ? 0 : 1)
                .ThenByDescending(c => c.Influence)
                .FirstOrDefault();
            if (applicant == null) return;

            auction.RequestHandled = true;

            int rel = applicant.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed
                            || applicant.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] {applicant.Name} 申领「{auction.SettlementName}」获批"
                    + $"（与君主关系 {rel}，门槛 {needed}）");
                GrantFree(kingdom, state, auction, applicant, Localizer.Get("grant_reason_approved_claim"));
            }
            else
            {
                AddDisloyalty(state, applicant.StringId, 1f, "fief_reason_claim_rejected");
                RoundtableDiagnostics.Log(
                    $"[分封] {applicant.Name} 申领「{auction.SettlementName}」被驳回"
                    + $"（与君主关系 {rel}，门槛 {needed}）—— 君主暂不松手");
            }
        }

        /// <summary>荣誉型竞争者主动让位所需的关系（与领跑者）。</summary>
        private const int YieldRelation = 30;

        /// <summary>收买价相对城池评估价的比例（狡诈型愿为钱让位）。</summary>
        private const float BuyoutPriceRatio = 0.6f;

        /// <summary>角逐者人数上限：再多会议界面就翻不完了。</summary>
        private const int MaxContestants = 5;

        /// <summary>该家族是否"荣誉型"（超我主导）：不吃收买，但会给关系好的领跑者让位。</summary>
        public static bool IsHonorable(Clan clan)
        {
            if (clan == null) return false;
            var traits = RoundtableEngine.GetClanTraitWeights(clan);
            return traits.Super > traits.Ego;
        }

        /// <summary>
        /// 可被收买的心理价位；返回 0 表示"给多少都不让"。
        ///   · 荣誉型（超我主导）不吃收买；
        ///   · 与买方有仇时也不让——私人恩怨高于利益。
        /// </summary>
        public static int BuyoutPriceOf(Clan clan, FiefAuctionState auction, Clan buyer = null)
        {
            if (IsHonorable(clan)) return 0;
            if (buyer != null && RoundtableEngine.AreRivals(clan, buyer)) return 0;
            return (int)((auction?.BasePrice ?? 0) * BuyoutPriceRatio);
        }

        /// <summary>
        /// 展开角逐：把所有想要这座城的封臣都列为竞争者——**利益是要争取的**，
        /// 玩家想要，其他封臣同样想要，只留一个申领者是不真实的。
        /// 竞争力 = 影响力 + 战功第一加成，据此排出领跑者。
        /// </summary>
        public static void StartContest(Kingdom kingdom, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || auction == null || auction.ContestStarted) return;

            auction.ContestStarted = true;
            auction.Contestants ??= new List<FiefContestant>();
            auction.Contestants.Clear();

            foreach (var clan in kingdom.Clans)
            {
                if (clan?.Leader == null || clan == kingdom.RulingClan) continue;
                if (!WantsMoreLand(clan)) continue;

                auction.Contestants.Add(new FiefContestant
                {
                    ClanId = clan.StringId,
                    Weight = clan.Influence + (clan.StringId == auction.TopContributorClanId ? 500f : 0f),
                    BuyoutPrice = BuyoutPriceOf(clan, auction),
                });
            }

            auction.Contestants = auction.Contestants
                .OrderByDescending(c => c.Weight)
                .Take(MaxContestants)
                .ToList();
        }

        /// <summary>
        /// 角逐结算：**先做利益交换，再由君主定夺**。
        ///   · 狡诈型（自我主导）→ 给钱就退出；
        ///   · 荣誉型（超我主导）→ 不吃收买，但与领跑者关系够好会主动让位（人情）。
        /// 玩家的取舍在 `FiefContestUI` 里完成，这里只处理 AI 之间的交换。
        /// </summary>
        public static void ResolveContest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || state == null || auction == null) return;
            if (auction.Finalized) return;

            StartContest(kingdom, auction);

            var playerClan = Clan.PlayerClan;
            var contenders = auction.Contestants.Where(c => !c.Withdrawn).ToList();

            if (contenders.Count > 1)
            {
                var leaderClan = FindClan(contenders[0].ClanId);

                foreach (var c in contenders.Skip(1).ToList())
                {
                    if (c.ClanId == playerClan?.StringId) continue;   // 玩家由角逐会议决定
                    var clan = FindClan(c.ClanId);
                    if (clan?.Leader == null || leaderClan?.Leader == null) continue;

                    int rel = clan.Leader.GetRelation(leaderClan.Leader);

                    // 同派系：让自家人上位——集团利益优先于个人得失
                    if (RoundtableEngine.SameFaction(state, clan, leaderClan))
                    {
                        c.Withdrawn = true;
                        c.WithdrawReason = Localizer.Get("fief_withdraw_same_faction", leaderClan.Name);
                        RoundtableDiagnostics.Log(
                            $"[分封] {clan.Name} 与 {leaderClan.Name} 同属一派，"
                            + $"主动退出「{auction.SettlementName}」角逐");
                        continue;
                    }

                    // 关系够好：先讲人情（荣誉型尤其如此）
                    if (rel >= YieldRelation)
                    {
                        c.Withdrawn = true;
                        c.WithdrawReason = Localizer.Get("fief_withdraw_relation", leaderClan.Name, rel);
                        RoundtableDiagnostics.Log(
                            $"[分封] {clan.Name} 与 {leaderClan.Name} 关系甚好（{rel}），"
                            + $"主动退出「{auction.SettlementName}」角逐");
                        continue;
                    }

                    // 死对头：给多少钱都不让位（私人恩怨高于利益）
                    if (RoundtableEngine.AreRivals(clan, leaderClan)) continue;

                    // 狡诈、且领跑者付得起：收买
                    if (c.BuyoutPrice > 0 && CanAfford(leaderClan, c.BuyoutPrice))
                    {
                        leaderClan.Leader.ChangeHeroGold(-c.BuyoutPrice);
                        clan.Leader.ChangeHeroGold(c.BuyoutPrice);
                        c.Withdrawn = true;
                        c.WithdrawReason = Localizer.Get("fief_withdraw_buyout", leaderClan.Name, c.BuyoutPrice);
                        RoundtableDiagnostics.Log(
                            $"[分封] {leaderClan.Name} 以 {c.BuyoutPrice} 第纳尔收买 {clan.Name}，"
                            + $"后者退出「{auction.SettlementName}」角逐");
                    }
                }
            }

            GrantToBest(kingdom, state, auction);
        }

        /// <summary>
        /// 君主在剩下的竞争者里定夺：以竞争力（战功 + 影响力）为主，与自己的关系作加成。
        /// 无人竞争时退回战功第一（论功行赏），保证城不悬空。
        /// </summary>
        private static void GrantToBest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            var ruler = kingdom.RulingClan;
            var remaining = auction.Contestants
                .Where(c => !c.Withdrawn)
                .Select(c => new { Contestant = c, Clan = FindClan(c.ClanId) })
                .Where(x => x.Clan?.Leader != null)
                .ToList();

            Clan winner = null;
            if (remaining.Count > 0)
            {
                var best = remaining
                    .OrderByDescending(x => x.Contestant.Weight
                        + (ruler?.Leader != null ? x.Clan.Leader.GetRelation(ruler.Leader) * 2f : 0f))
                    .First();
                winner = best.Clan;
            }

            if (winner == null) winner = FindClan(auction.TopContributorClanId);
            if (winner == null) return;

            GrantFree(kingdom, state, auction, winner, Localizer.Get("grant_reason_contest_win"));
        }

        /// <summary>该城是否已进入"可接受封臣申领"的时点（君主留下满 VassalRequestDelayDays 天）。</summary>
        public static bool IsRequestOpen(FiefAuctionState auction)
            => auction != null && !auction.Finalized
               && auction.GrantMode == FiefGrantMode.KeepByRuler
               && RoundtableEngine.CurrentDay - auction.GrantDecidedDay >= VassalRequestDelayDays;

        /// <summary>玩家申领所需的关系门槛，供 UI 显示"还差多少"（与 AI 封臣同一口径）。</summary>
        public static int PlayerRequestRelationNeeded(Kingdom kingdom)
        {
            var ruler = kingdom?.RulingClan;
            if (ruler?.Leader == null) return 0;
            return RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
        }

        /// <summary>
        /// 玩家（作为封臣）主动申领一座被君主留下的城。
        /// 审批口径与 AI 封臣**完全一致**（关系门槛 + 影响力），差别只在结果要显式告知玩家——
        /// 城"莫名其妙到手/没到手"最让人困惑，理由必须讲清楚。
        /// </summary>
        public static void ProcessPlayerRequest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan?.Leader == null || state == null || auction == null) return;
            if (auction.Finalized || auction.GrantMode != FiefGrantMode.KeepByRuler) return;

            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) return;

            auction.RequestHandled = true;
            auction.PlayerRequestAsked = true;

            var ruler = kingdom.RulingClan;
            int rel = playerClan.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed
                            || playerClan.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」获批（与君主关系 {rel}，门槛 {needed}）");
                GrantFree(kingdom, state, auction, playerClan, Localizer.Get("grant_reason_approved_claim"));
            }
            else
            {
                AddDisloyalty(state, playerClan.StringId, 1f, "fief_reason_claim_rejected");
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」被驳回（与君主关系 {rel}，门槛 {needed}）");
                RoundtableDiagnostics.Notify(
                    Localizer.Get("fief_notify_claim_rejected", ruler.Name, auction.SettlementName, rel, needed));
            }
        }

        /// <summary>
        /// 申领获批所需的关系门槛，按君主的慷慨度分档：慷慨者好说话（20）、中性 40、吝啬者难说话（60）。
        /// 此前固定为 10，而 Bannerlord 里封臣与君主的关系普遍为正——
        /// 实测 33/37/100 全部通过、驳回一次都没发生，"以国王意见为准"形同虚设。
        /// </summary>
        private static int RequiredRelation(int preference)
            => preference > 0 ? 20 : (preference < 0 ? 60 : 40);

        /// <summary>该家族是否想要更多领地：自我主导（重实利）且封地尚不算多。</summary>
        private static bool WantsMoreLand(Clan clan)
        {
            int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
            if (fiefs >= MaxFiefsForBid) return false;    // 已有大片领地：不再贪求
            var traits = RoundtableEngine.GetClanTraitWeights(clan);
            return traits.Ego >= traits.Super;
        }

        /// <summary>
        /// 城池评估价 = 年收入 × 3。
        /// 年收入按据点类型粗估（城市 > 城堡 > 村镇）——未采用繁荣度等细粒度数值，
        /// 是因为它们挂在 Town 上且随版本变动；评估价只用于竞标锚点，精度不影响博弈。
        /// </summary>
        public static int EstimatePrice(Settlement settlement)
        {
            float yearlyIncome = settlement.IsTown ? 1000f : (settlement.IsCastle ? 600f : 250f);
            return (int)(yearlyIncome * BasePriceYears);
        }

        /// <summary>
        /// 战功排名。**当前用家族影响力近似**——真实战功需挂原生战斗事件统计（P2 后续可换）。
        /// 近似口径已写入注释，避免后人误以为这是精确战功。
        /// </summary>
        public static List<string> RankContributors(Kingdom kingdom)
            => kingdom.Clans
                .Where(c => c?.Leader != null)
                .OrderByDescending(c => c.Influence)
                .Take(5)
                .Select(c => c.StringId)
                .ToList();

        /// <summary>是否负担得起（Clan.Gold 只读，扣款走 Hero.ChangeHeroGold）。</summary>
        public static bool CanAfford(Clan clan, int amount)
            => clan != null && clan.Gold >= amount;

        /// <summary>出价：必须高于当前价，且家族负担得起（不足请先申请军功贷款）。</summary>
        public static bool PlaceBid(FiefAuctionState auction, Clan clan, int amount)
        {
            if (auction == null || clan == null || auction.Finalized) return false;
            if (amount <= auction.CurrentBid) return false;
            if (!CanAfford(clan, amount)) return false;

            auction.CurrentBid = amount;
            auction.CurrentBidderClanId = clan.StringId;
            auction.BidHistory ??= new List<FiefBidEntry>();
            auction.BidHistory.Add(new FiefBidEntry
            {
                ClanId = clan.StringId,
                BidAmount = amount,
            });
            return true;
        }

        /// <summary>
        /// 申请军功贷款：钱记在族长身上（Clan.Gold 只读），并登记还款计划。
        /// </summary>
        public static bool ApplyFiefLoan(KingdomState state, Clan clan, FiefAuctionState auction, int loanAmount)
        {
            if (state == null || clan?.Leader == null || auction == null || loanAmount <= 0) return false;

            state.ActiveLoans ??= new List<FiefLoanRecord>();
            state.ActiveLoans.Add(new FiefLoanRecord
            {
                ClanId = clan.StringId,
                SettlementId = auction.SettlementId,
                LoanAmount = loanAmount,
                RepaidAmount = 0,
                StartDay = RoundtableEngine.CurrentDay,
                TermDays = LoanTermDays,
                InterestRate = LoanInterestRate,
            });

            clan.Leader.ChangeHeroGold(loanAmount);
            RoundtableDiagnostics.Log($"[分封] {clan.Name} 申请军功贷款 {loanAmount}（年利率 {LoanInterestRate:P0}）");
            return true;
        }

        /// <summary>
        /// 结算竞标：**先易主、成功后才扣款与结算后果**（事务顺序，2026-09-11 审核修正）。
        ///
        /// 旧实现在开头就置 `Finalized = true` 并先扣中标款，之后才尝试易主且失败仅记日志——
        /// 结果是**中标者付了钱、背上不忠后果，城却没易主**（状态不一致，且无人再接续）。
        /// 现在：易主是会失败的外部动作，排在第一位；失败则不落定、不扣款、不记后果，
        /// 让该城留在待处置表里由后续 tick 重试（**绝不出现"付了钱没得到城"**）。
        /// </summary>
        public static void FinalizeAuction(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (auction == null || auction.Finalized) return;

            var winner = FindClan(auction.CurrentBidderClanId);
            // 无人出价：归战功第一（军功优先，避免城池悬空）
            if (winner == null) winner = FindClan(auction.TopContributorClanId);
            if (winner == null)
            {
                auction.Finalized = true;   // 无人可授：落定作废（否则每日重试无意义）
                RoundtableDiagnostics.Log($"[分封] 「{auction.SettlementName}」无人可授，处置作废");
                return;
            }

            var settlement = FindSettlement(auction.SettlementId);
            if (settlement == null || winner.Leader == null)
            {
                auction.Finalized = true;
                RoundtableDiagnostics.Log(
                    $"[分封] 「{auction.SettlementName}」无处可授（据点或得主已失效），处置作废");
                return;
            }

            // ① 易主（会失败的一步先做）
            try
            {
                ChangeOwnerOfSettlementAction.ApplyByDefault(winner.Leader, settlement);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 易主失败（{settlement.Name} → {winner.Name}）：{ex.Message}"
                    + "；不扣款、不记后果，留待后续重试");
                return;   // **不置 Finalized**：留在待处置表里重试，避免钱付了城没到手
            }

            // ② 易主已成事实，此时才扣款、落定、结算后果
            if (auction.CurrentBid > 0) winner.Leader.ChangeHeroGold(-auction.CurrentBid);
            auction.Finalized = true;
            ApplyFiefAuctionConsequences(kingdom, state, auction, winner);

            RoundtableDiagnostics.Log(
                $"[分封] 「{auction.SettlementName}」由 {winner.Name} 以 {auction.CurrentBid} 第纳尔拍得"
                + $"（评估价 {auction.BasePrice}，战功第一：{ClanName(auction.TopContributorClanId)}）");
        }

        /// <summary>
        /// 分封结果对不忠值的影响（变更案 §2.4）：
        ///   战功第一未获城 +3；战功第二/三未获城 +1；未参战却拍得城池 +2。
        /// </summary>
        public static void ApplyFiefAuctionConsequences(
            Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan winner)
        {
            if (state == null || auction == null) return;
            string winnerId = winner?.StringId;
            var top = auction.TopContributors ?? new List<string>();

            if (!string.IsNullOrEmpty(auction.TopContributorClanId) && auction.TopContributorClanId != winnerId)
                AddDisloyalty(state, auction.TopContributorClanId, 3f, "fief_reason_top_contributor");

            foreach (var id in top.Skip(1).Take(2))
                if (id != winnerId) AddDisloyalty(state, id, 1f, "fief_reason_top_three");

            if (!string.IsNullOrEmpty(winnerId) && !top.Contains(winnerId))
                AddDisloyalty(state, winnerId, 2f, "fief_reason_non_participant");
        }

        /// <summary>
        /// 记一笔不忠。
        /// **入参 `reasonKey` 是 Localizer 键**（2026-09-13 批次 2c 改造）：旧版传的是写死的中文，
        /// 存进 `ViolationEntry.Description` 后语言即被固化，玩家事后切换语言会新旧不一致；
        /// 现改为传键，渲染时才按当前语言取值。
        /// </summary>
        private static void AddDisloyalty(KingdomState state, string clanId, float amount, string reasonKey)
        {
            if (string.IsNullOrEmpty(clanId)) return;
            state.ObedienceRecords ??= new List<ClanObedienceRecord>();
            var rec = state.ObedienceRecords.FirstOrDefault(r => r.ClanId == clanId);
            if (rec == null)
            {
                rec = new ClanObedienceRecord { ClanId = clanId };
                state.ObedienceRecords.Add(rec);
            }
            rec.DisloyaltyScore = Math.Min(10f, rec.DisloyaltyScore + amount);
            rec.Violations.Add(ViolationEntry.Create(
                "violation_fief_grant", amount, ViolationEntry.Key(reasonKey)));
        }

        /// <summary>每季检查贷款还款：从族长扣钱，还不清则加重不忠。</summary>
        public static void TickLoanRepayments(Kingdom kingdom, KingdomState state)
        {
            if (state?.ActiveLoans == null || state.ActiveLoans.Count == 0) return;
            int today = RoundtableEngine.CurrentDay;

            foreach (var loan in state.ActiveLoans.ToList())
            {
                // 应还总额 = **本金 + 利息**（2026-09-11 审核修正）。
                // 旧实现只还本金：`InterestRate` 只被写入与持久化，**从不参与运算**，
                // 于是界面与日志明示的"年利率 5%"从未真正收取——广告了却不兑现。
                // 注意用**游戏历法**折算年数（每季 21 天、一年 84 天），
                // 否则按现实 365 天算会让 2 年期贷款的利息缩水到 1/4。
                int seasons = Math.Max(1, loan.TermDays / SeasonDays);
                int totalDue = loan.LoanAmount
                             + (int)Math.Ceiling(loan.LoanAmount * loan.InterestRate
                                                 * (loan.TermDays / (float)GameDaysPerYear));
                int outstanding = totalDue - loan.RepaidAmount;

                if (outstanding <= 0) { state.ActiveLoans.Remove(loan); continue; }
                if (today - loan.StartDay < SeasonDays) continue;

                var clan = FindClan(loan.ClanId);
                if (clan?.Leader == null) { state.ActiveLoans.Remove(loan); continue; }

                int due = Math.Min(outstanding, totalDue / seasons + 1);
                if (clan.Gold >= due)
                {
                    clan.Leader.ChangeHeroGold(-due);
                    loan.RepaidAmount += due;
                }
                else
                {
                    // 还不上：记不忠，留待下季再试（不强制清算，避免把家族直接逼反）
                    AddDisloyalty(state, loan.ClanId, 1f, "fief_reason_loan_overdue");
                }

                loan.StartDay = today;   // 下一季再检查

                if (totalDue - loan.RepaidAmount <= 0)
                {
                    state.ActiveLoans.Remove(loan);
                    RoundtableDiagnostics.Log(
                        $"[分封] {clan.Name} 已还清军功贷款（本金 {loan.LoanAmount} ＋ 利息 {totalDue - loan.LoanAmount}）");
                }
            }
        }

        private static Clan FindClan(string clanId)
            => string.IsNullOrEmpty(clanId) ? null : Clan.All.FirstOrDefault(c => c.StringId == clanId);

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s.StringId == id);

        private static string ClanName(string clanId)
        {
            var c = FindClan(clanId);
            return c != null ? c.Name.ToString() : Localizer.Get("clan_name_unknown");
        }
    }
}
