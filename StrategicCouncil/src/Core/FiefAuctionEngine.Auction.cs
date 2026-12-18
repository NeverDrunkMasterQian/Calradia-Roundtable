using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.Core.Settings;   // 决策模块开关（变更案 v1.3.0）

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **分封角逐 · 拍卖与角逐段**（**2026-10-02 纯搬移** · 评价报告 §五 第 3 件"顶千行类"）。
    ///
    /// 搬移原则（照 `ClanFoundationEngine.SelfHeal.cs` / `Localizer.En.cs` 先例）：
    /// **逻辑与注释一字不改、公共 API 与调用点零改动**，只是换一个文件承载（本类现为 `partial`）。
    /// 归组依据：变更案 v1.4.0 §4.4 的**桌下交易（P2）**及其后的落槌与裁定收尾 —— 它们只服务
    /// **拍卖进行中**的一小段状态机（双向收买 / 私盟让位 / 提价），与"分封流程"主段可分离。
    /// **2026-10-02 再拆**：本文件现只承载**拍卖主段**（阈值 / 阶段 / 逐日 tick / 密封竞标与揭标 / 加速与无偿授予 / 展开与裁定角逐 / 定夺 ＋ 查找助手）；
    /// 原先同在这一个文件里的**桌下交易**、**申领与谋地**、**贷款与收尾**，已分别移入 `FiefAuctionEngine.Backroom.cs` /
    /// `.Request.cs` / `.Closing.cs`（纯搬移：逻辑与注释一字未改、公共 API 与调用点零改动）。
    /// </summary>
    public static partial class FiefAuctionEngine
    {
        /// <summary>密封出价占家族资金的比例（MCM，默认一成）。</summary>
        public static float BidWealthRatio => (RoundtableSettings.Instance?.FiefBidWealthPercent ?? 10) / 100f;

        /// <summary>
        /// 参拍资格线（**绝对值 · 第纳尔**，MCM，默认 0＝不设线）。
        ///
        /// 为什么是绝对金额、而不是"资金的百分比"：出价本身就＝资金 × 一成，
        /// 若门槛也锚在资金上，判定会退化成常量比较（一成 ≥ X%），与家族贫富无关——
        /// 要么全体通过要么全体不通过，起不到"咬住穷家"的作用。
        ///
        /// 为什么不再锚 `BasePrice`（P1 曾用「评估价 × 50%」）：评估价只有 3,000 量级，
        /// 而家族资金在数十万量级，门槛 1,500 对谁都不构成门槛
        /// ⇒「贷款下沉」与「荣誉型弃权」两条路径**永不触发**（2026-09-16 量纲核算，见变更案 §9.2-a）。
        /// </summary>
        public static int BidMinGold => RoundtableSettings.Instance?.FiefBidMinGold ?? 0;

        /// <summary>
        /// 当前所处阶段（**纯函数 · 派生值**，变更案 v1.4.0）。
        ///
        /// 不把 Phase 存进 <see cref="FiefAuctionState"/> 的理由：该状态刻意不进存档，
        /// 而"阶段"完全能从"距锚点日的天数 + GrantMode"推出——存下来只会多一个
        /// 可能与天数不同步、进而卡死的字段。
        ///
        /// 锚点取 <c>max(AuctionStartDay, GrantDecidedDay)</c>：AI 君主在 AuctionStartDay 当天即拍板，
        /// 两者相等；玩家君主可能晚几天拍板，此时以拍板日起算，避免开局就被判定成 Reveal。
        ///
        /// 只有 **拍卖** 分支会走完整六段；免费分封 / 君主留下在 Propose 定完即分流，
        /// 本函数对它们一律返回 Propose（由各自既有分支处理）。
        /// </summary>
        public static FiefAuctionPhase PhaseOf(FiefAuctionState auction, int today)
        {
            if (auction == null || today < auction.AuctionStartDay) return FiefAuctionPhase.Scheduled;
            if (!auction.GrantDecided) return FiefAuctionPhase.Propose;
            if (auction.GrantMode != FiefGrantMode.Auction) return FiefAuctionPhase.Propose;

            int anchor = Math.Max(auction.AuctionStartDay, auction.GrantDecidedDay);
            int d = today - anchor;

            // 天数表（变更案 v1.4.0 §4.1，偏移均相对锚点 `d`）：
            //   d 0~1 密封｜2 公开｜3 桌下｜4 呈递｜≥5 落槌
            // 注意 §4.1 把桌下写作"2~3"：2 日已被 Reveal 占用，故桌下实际只落在 3 日。
            if (d >= V2AuctionDurationDays) return FiefAuctionPhase.Decide;
            if (d == V2PresentDay) return FiefAuctionPhase.Present;
            if (d == V2BackroomEndDay) return FiefAuctionPhase.Backroom;
            if (d == V2RevealDay) return FiefAuctionPhase.Reveal;
            return FiefAuctionPhase.Bidding;
        }

        /// <summary>
        /// V2 角逐的每日推进（变更案 v1.4.0）：按 <see cref="PhaseOf"/> 分派。
        ///
        /// **P0 阶段说明**：本方法目前把各阶段**原样委派给旧实现**
        /// （Bidding→RunBidding/NotifyFiefAuction、Decide→FinalizeAuction、非拍卖分支→既有逻辑），
        /// 故开关打开后的行为与旧版**等价**；P1~P4 会逐段替换为
        /// 密封出价 / 桌下交易 / 君主决断 / 城堡充数的正式实现。
        /// 开关关闭时本方法根本不会被调用（见 <c>RoundtableBehavior.TickFiefAuctionsForKingdom</c>）。
        /// </summary>
        public static void TickAuctionV2(Kingdom kingdom, KingdomState state, FiefAuctionState auction, int today)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            switch (PhaseOf(auction, today))
            {
                case FiefAuctionPhase.Scheduled:
                    return;

                case FiefAuctionPhase.Propose:
                    if (!auction.GrantDecided)
                    {
                        // 玩家君主：交给玩家拍板；AI 君主：按既有偏好直接裁定
                        if (RoundtableEngine.IsPlayerRuler(kingdom))
                            UiPort.RequestFiefGrant(kingdom, state, auction);
                        else
                            DecideGrantMode(kingdom, state, auction);
                        return;
                    }

                    // 已拍板：免费分封在 ApplyGrantMode 里即已落定，走到这里只剩"君主留下"的申领期
                    if (auction.GrantMode == FiefGrantMode.KeepByRuler
                        && !auction.RequestHandled && IsRequestOpen(auction))
                    {
                        // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8 第 4 处）：改走单一判据。
                        //    关态 IsPlayerProposer 与旧写法逐字等价 ⇒ 关态行为一行不变。
                        bool playerIsVassal = !RoundtableEngine.IsPlayerRuler(kingdom)
                                              && RoundtableEngine.IsPlayerProposer(kingdom);
                        if (playerIsVassal && !auction.PlayerRequestAsked)
                            UiPort.RequestFiefContest(kingdom, state, auction);
                        else
                        {
                            // **2026-12-18 修（用户实证：AI 领主从不向 AI 国王申领）**：
                            // `ProcessVassalRequests` 原先**零调用点**（死路径）——V2 角逐把 KeepByRuler
                            // 分支改成了直接 `ResolveContest`，把"封臣申领（按性格/关系/影响力由君主定夺）"
                            // 整条线丢了。先让封臣申领；无人申领/未落定再走角逐收口。
                            ProcessVassalRequests(kingdom, state, auction);
                            if (!auction.Finalized && !auction.RequestHandled)
                                ResolveContest(kingdom, state, auction);
                        }
                    }

                    // **P1-6（2026-10-01 交叉审核）**：`FreeGrant` **可能没落定**——
                    // `GrantFree` 易主失败时只 `return`（`Finalized` 仍为 false）。原先这里假设"已落定"直接 return
                    // ⇒ 该城**永久留在王室**（每日被 `ReassertCrownOwnership` 钉住、`ScheduleFiefDistribution` 的
                    // `ContainsKey` 守卫又让它**再也进不了分封圆桌**），玩家催办也**静默无效**。
                    // ⇒ 复位"拍板"标记：下一日回到 `!GrantDecided` 分支重走同一条出口（AI 重裁 / 玩家重选处置）。
                    if (auction.GrantMode == FiefGrantMode.FreeGrant && !auction.Finalized)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[分封] 免费分封**未落定**（「{auction.SettlementName}」）⇒ 复位拍板标记，次日重试"
                            + "｜成因通常是易主动作抛异常（见 GrantFree 的日志）");
                        auction.GrantDecided = false;
                        auction.GrantDecidedDay = 0;
                    }
                    return;


                case FiefAuctionPhase.Bidding:
                    // P1：密封一轮——各家按「资金 × 10%」各写各的，一次收齐
                    if (!auction.BiddingDone)
                    {
                        AuctionAI.RunSealedBidding(kingdom, state, auction);
                        auction.BiddingDone = true;
                        if (!auction.PlayerNotified)
                            UiPort.NotifyFiefAuction(kingdom, state, auction);
                    }
                    return;

                case FiefAuctionPhase.Reveal:
                    // P1：把各家报价摊开写日志（只写一遍）
                    if (!auction.RevealLogged)
                    {
                        RevealBids(auction);
                        auction.RevealLogged = true;
                    }
                    return;

                case FiefAuctionPhase.Backroom:
                    // P2：桌下交易——双向收买 + 私盟让位 + 提价（§4.4）
                    if (!auction.BackroomDone)
                    {
                        // 玩家在场上 ⇒ 先把桌下这盘摆给玩家（§五 的玩家确认端口）；
                        // 玩家确认或放弃后回调 ResolveBackroomV2，再把 AI 之间的交易跑完。
                        if (PlayerInAuctionV2(auction) && !auction.PlayerRequestAsked)
                            UiPort.RequestFiefBackroom(kingdom, state, auction);
                        else
                            ResolveBackroomV2(kingdom, state, auction);
                    }
                    return;

                case FiefAuctionPhase.Present:
                    // 兜底：角逐会议若因故没弹出来（异常被吞），也不能把桌下这段漏掉——
                    // 否则被买走的领跑者照样会把城拿走，整段交易白做。
                    if (!auction.BackroomDone) ResolveBackroomV2(kingdom, state, auction);
                    // P3 填充：呈递方案（把剩余角逐者与得分摆给君主）
                    return;

                default:
                    // Decide：P0 沿用旧落槌（P3/P4 改为君主决断 + 付款入库 + 充数判定）
                    FinalizeAuction(kingdom, state, auction);
                    return;
            }
        }

        // ── 变更案 v1.4.0 · 密封出价 ────────────────────────────────────────────

        /// <summary>
        /// 密封出价：把某一家的报价写下来。
        ///
        /// 与旧 <c>PlaceBid</c> 的关键差别——**不做"必须高于当前最高价"的校验**：
        /// 各家在密封轮里各写各的，报价可以低于别人（甚至可以很低），
        /// 高低只在 Reveal 之后才见分晓。这正是"密封一轮"的全部含义，
        /// 也是旧版"后出者永远压过先出者"单线加价的解药。
        /// </summary>
        public static bool PlaceSealedBid(FiefAuctionState auction, Clan clan, int amount, bool fromLoan)
        {
            if (auction == null || clan == null || auction.Finalized || amount <= 0) return false;

            var contestant = EnsureContestant(auction, clan);
            contestant.BidAmount = amount;
            contestant.BidFromLoan = fromLoan;

            // **2026-10-06 字段闭合批**：`auction.BidHistory`（只写不读的旧出价流水）与 `FiefBidEntry` 一并删除 ——
            //   密封出价口径落地后，真源就是 `Contestants[].BidAmount`（本方法上一行），水面上的"历史明细"无人读。

            // CurrentBid 在 V2 里只作"当前最高有效出价"的展示与落槌依据；
            // **AI 不再读它**——故它不会像旧版那样把博弈牵回单线加价。
            if (amount > auction.CurrentBid)
            {
                auction.CurrentBid = amount;
                auction.CurrentBidderClanId = clan.StringId;
            }
            return true;
        }

        /// <summary>
        /// 取（或补建）某家族在本场角逐中的席位。
        /// V2 的**拍卖**路径此前并不使用 Contestants（只有"君主留下"的申领路径用），
        /// 故这里按需补建；旧数据里若已有同名席位则复用。
        /// </summary>
        private static FiefContestant EnsureContestant(FiefAuctionState auction, Clan clan)
        {
            auction.Contestants = auction.Contestants ?? new List<FiefContestant>();
            var found = auction.Contestants.FirstOrDefault(c => c.ClanId == clan.StringId);
            if (found == null)
            {
                found = new FiefContestant
                {
                    ClanId = clan.StringId,
                    Weight = clan.Influence,
                    // V2 走密封竞价路径、不经过 `StartContest`，故让位心理价位必须在这里补上——
                    // 少了这一句，桌下交易会因为"心理价位 ＝ 0"被 `TryBribeV2` 直接判死。
                    BuyoutPrice = BuyoutPriceOf(clan, auction),
                };
                auction.Contestants.Add(found);
            }
            // 复用到的旧席位可能建自 `StartContest`（那时还没有出价），心理价位照样要补齐，
            // 否则中途切换开关的存档会带着 0 价席位进桌下。
            if (found.BuyoutPrice <= 0) found.BuyoutPrice = BuyoutPriceOf(clan, auction);
            return found;
        }

        /// <summary>
        /// 公开出价（Reveal）：一次性把各家密封报价摊开写进日志，
        /// 附「诚意倍数 ＝ 出价 / 评估价」——这是君主最终打分的主项，得让人看得见。
        /// 只写一遍（由 <c>auction.RevealLogged</c> 守卫），避免每日重刷。
        /// </summary>
        public static void RevealBids(FiefAuctionState auction)
        {
            if (auction == null) return;

            var ordered = (auction.Contestants ?? new List<FiefContestant>())
                .Where(c => !c.Withdrawn && c.BidAmount > 0)
                .OrderByDescending(c => c.BidAmount)
                .ToList();

            if (ordered.Count == 0)
            {
                RoundtableDiagnostics.Log($"[分封·开价] 「{auction.SettlementName}」评估价 {auction.BasePrice}：无人出价（本场将退回战功第一）");
                return;
            }

            var parts = ordered.Select(c =>
            {
                var clan = FindClan(c.ClanId);
                string name = clan?.Name?.ToString() ?? c.ClanId;
                float ratio = auction.BasePrice > 0 ? (float)c.BidAmount / auction.BasePrice : 0f;
                return $"{name} {c.BidAmount}（诚意 {ratio:0.00}{(c.BidFromLoan ? "·贷款" : "")}）";
            });

            RoundtableDiagnostics.Log($"[分封·开价] 「{auction.SettlementName}」评估价 {auction.BasePrice}｜" + string.Join("｜", parts));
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

            // **P1-6（2026-10-01 交叉审核）**：催办也要能救"**没落定的免费分封**"——
            // 否则玩家点了催办**静默无效**（原先只有 Auction / KeepByRuler 两个分支，FreeGrant 无分支）。
            if (auction.GrantMode == FiefGrantMode.FreeGrant && !auction.Finalized)
            {
                RoundtableDiagnostics.LogError(
                    $"[分封] 催办「{auction.SettlementName}」：免费分封未落定 ⇒ 复位拍板标记，次日在 Propose 分支重试");
                auction.GrantDecided = false;
                auction.GrantDecidedDay = 0;
                return;
            }

        }

        /// <summary>免费分封：不收钱，直接易主给目标家族（论功行赏，或批准封臣申领）。</summary>
        /// <paramref name="reason"/> 仅用于给玩家的提示文案，说明这座城是"为什么"到手的。
        public static void GrantFree(Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan target,
            string reason = null)
        {
            if (auction == null || auction.Finalized) return;
            // **2026-12-11 封地曲线**：硬上限兜底（免费分封/立族授地最终都走这里）。
            if (target != null && !FiefLimitPolicy.CanBeGranted(target))
            {
                RoundtableDiagnostics.LogError(
                    $"[封地·上限] {target.Name} 封地 {FiefLimitPolicy.FiefCount(target)} ≥ 硬上限 {FiefLimitPolicy.HardCap(target)}"
                    + $" ⇒ 拒绝免费分封「{auction.SettlementName}」");
                return;
            }
            reason ??= Localizer.Get("grant_reason_merit");

            // **2026-10-18 · 调用栈探针已移除**（定版清理，G8 发版清单 §2.9）：
            // 它曾一次性定位到"君主留下的城被自动送走"的第三条路
            // （`GrantFree ← GrantToBest ← ResolveContest ← TickAuctionV2`），任务完成即删，
            // 以免发布版把 `LogError`（不受"详细日志"开关控制）写进玩家日志。
            // 结论已固化为三道闸：`DecideGrantMode` / `ProcessVassalRequests` / `GrantToBest`。

            var settlement = FindSettlement(auction.SettlementId);
            if (target?.Leader == null || settlement == null) return;

            try { ChangeOwnerOfSettlementAction.ApplyByDefault(target.Leader, settlement); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[分封] 易主失败（{settlement.Name} → {target.Name}）：{ex.GetType().Name}: {ex.Message}");
                return;
            }

            auction.CurrentBid = 0;
            auction.CurrentBidderClanId = target.StringId;
            auction.Finalized = true;

            // **2026-11-01 战功待偿**：免费分封 ⇒ 未获地者扣关系、待偿清零，不记不忠。
            FiefClaimLedger.SettleOnFreeGrant(kingdom, state, settlement, target, reason);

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
            // 不忠越线者**不进申领候选**（2026-09-16 裁定）：他们会因同样的门槛被褫夺，
            // 让其申领只会"获批→次日抄走→再申领"空转。仍可由君主主动恩赐（见 GrantSettlementTo）。
            var wants = kingdom.Clans
                .Where(c => c?.Leader != null && c != ruler && WantsMoreLand(c))
                .ToList();
            var candidates = wants.Where(c => !StateManager.IsDisloyalToClaim(state, c)).ToList();

            // **政体大修 · 批二（寡头 · 步②）**：寡头下**地只在望族三席之间走** ⇒ 非三席不进候选
            // （与"玩家申领"同一个闸，见 `FiefAuctionEngine.Request`）。其余政体一字不动。
            if (ClanRankEngine.IsOligarchy(kingdom))
            {
                var oligSeats = ClanRankEngine.TopClans(kingdom);
                candidates = candidates.Where(c => oligSeats.Contains(c)).ToList();
            }

            if (candidates.Count == 0)
            {
                if (wants.Count > 0)
                {
                    string extra = ClanRankEngine.IsOligarchy(kingdom) ? "／不在望族三席" : string.Empty;
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{auction.SettlementName}」无人可申领："
                        + $"{wants.Count} 家有意向者均不合格（不忠越线{extra}）");
                }
                return;
            }

            // 申领排序：战功第一优先（论功行赏），其次才是影响力
            var applicant = candidates
                .OrderBy(c => c.StringId == auction.TopContributorClanId ? 0 : 1)
                .ThenByDescending(c => c.Influence)
                .FirstOrDefault();
            if (applicant == null) return;

            auction.RequestHandled = true;

            // **2026-10-18 用户实测（"我留下自用的城，怎么莫名其妙变成封臣的封地，我没收到任何通知"）**：
            // **玩家君主必须自己拍板** —— 与 `DecideGrantMode` 的总闸同一口径。
            // 原先这里对玩家君主也走"关系/影响力自动批准"（与 AI 君主同一条路）⇒
            // 玩家刚选完"留下"，10 天后封臣一申领，城就被静默送走（日志实证：
            //   19:26 留下「彭·坎诺克」→ 19:46 免费分给 芬·加劳宁）。
            // 现改为：**只提醒、不自动批**；城留在君主名下，是否恩赐由玩家用「恩典 → 封地」自行决定。
            // ⚠️ 不置 `RequestHandled`（否则该申领从此作废、玩家再无机会处理），只用
            //    `PlayerRequestAsked` 防重复提醒。
            if (RoundtableEngine.IsPlayerRuler(kingdom))
            {
                if (!auction.PlayerRequestAsked)
                {
                    auction.PlayerRequestAsked = true;
                    RoundtableDiagnostics.Notify(Localizer.Pick(
                        $"{applicant.Name} 申领「{auction.SettlementName}」——城仍在你手里，"
                        + "是否恩赐由你决定（恩典 → 封地）。",
                        $"{applicant.Name} claims {auction.SettlementName} - it stays with you; "
                        + "grant it via Grace -> Fief if you wish."));
                    RoundtableDiagnostics.Log(
                        $"[分封] {applicant.Name} 申领「{auction.SettlementName}」⇒ **玩家是君主，不自动批准**"
                        + "（城保留在君主名下；走恩典可主动赐予）");
                }
                return;
            }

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

        /// <summary>
        /// 展开角逐：把所有想要这座城的封臣都列为竞争者——**利益是要争取的**，
        /// 玩家想要，其他封臣同样想要，只留一个申领者是不真实的。
        /// 竞争力 = 影响力 + 战功第一加成，据此排出领跑者。
        /// </summary>
        public static void StartContest(Kingdom kingdom, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || auction == null || auction.ContestStarted) return;

            // V2：密封轮已用 `EnsureContestant` 建好**带出价**的名单，此处若继续往下走会
            // `Contestants.Clear()` 重建、把已投的密封报价全部丢掉（角逐会议那条路也会调到这里）。
            // 判据取"是否已有出价"而非开关——这样中途切换开关的存档也安全。
            if (auction.Contestants != null && auction.Contestants.Any(c => c.BidAmount > 0)) return;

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

            // **2026-09-28（用户口径）**：影响力排序本身没问题（**大家族优先拿地、小家族后置**），
            // **唯一需要真正优先的是"无地家族"** ⇒ 0 封地者**一律先占名单**，余额再按权重补齐。
            // （动机：新立族走**钱轨**时"只有钱、没有地"，影响力≈0 ⇒ 旧口径下连参选名单都进不去；
            //   本日另一处同口径的修复见 `FiefCouncilUI.GrantCandidates`（受封名单"无地者排最前"）。）
            var landlessIds = new HashSet<string>(kingdom.Clans
                .Where(c => c?.Leader != null && c != kingdom.RulingClan
                    && !RoundtableEngine.IsMercenaryClan(c)   // **2026-10-18**：雇佣兵不进"无地优先"
                    && (c.Fiefs?.Count ?? 0) == 0)
                .Select(c => c.StringId));

            auction.Contestants = auction.Contestants
                .OrderByDescending(c => landlessIds.Contains(c.ClanId))
                .ThenByDescending(c => c.Weight)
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
                // **角逐人情账（2026-10-02 第 7 批 · 案二 §七 记账事件①②）**：让位是改变封地归属的重人情。
                // ① 让位者本就欠受益人 ⇒ 这一让**抵一笔账**（清账）；② 否则 ⇒ 记 +1（受益人欠让位者）。
                // 口径：**付费收买不记人情**（钱账两清，另见 `fief_withdraw_buyout` 那支）；开关关闭 ⇒ 不记账。
                RoundtableEngine.NoteYield(state, leaderClan, c);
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
                // **角逐人情账（2026-10-02 第 7 批 · 案二 §七 记账事件①②）**：让位是改变封地归属的重人情。
                // ① 让位者本就欠受益人 ⇒ 这一让**抵一笔账**（清账）；② 否则 ⇒ 记 +1（受益人欠让位者）。
                // 口径：**付费收买不记人情**（钱账两清，另见 `fief_withdraw_buyout` 那支）；开关关闭 ⇒ 不记账。
                RoundtableEngine.NoteYield(state, leaderClan, c);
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

        // ── 变更案 v1.4.0 §4.4：桌下交易（P2 · 双向收买 + 私盟让位 + 提价）─────────

        /// <summary>
        /// 玩家（家族）是不是本场角逐的**在场角逐者**：有席位、未退出、且真的出过价。
        /// 桌上没出价＝没上桌，谈不上桌下让位——故与 <see cref="ResolveBackroomV2"/> 的在场口径一致。
        /// </summary>
        public static bool PlayerInAuctionV2(FiefAuctionState auction)
        {
            var playerClan = Clan.PlayerClan;
            if (auction?.Contestants == null || playerClan == null) return false;
            return auction.Contestants.Any(c => c.ClanId == playerClan.StringId
                                                && !c.Withdrawn && c.BidAmount > 0);
        }

        /// <summary>
        /// 君主在剩下的竞争者里定夺：以竞争力（战功 + 影响力）为主，与自己的关系作加成。
        /// 无人竞争时退回战功第一（论功行赏），保证城不悬空。
        /// </summary>
        private static void GrantToBest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            // **2026-10-18 用户实测（"定居点又有变化，我还是没有通知"）· 调用栈实证**：
            //   `GrantFree ← GrantToBest ← ResolveContest ← TickAuctionV2`
            // ⇒ 真凶**不是**封臣申领（那是 `ProcessVassalRequests`，上一轮已拦），
            //   而是"**君主留下满 10 天后进入角逐期，无人出价 ⇒ 自动判给战功第一**"。
            // 与 `DecideGrantMode` / `ProcessVassalRequests` 同一口径：**玩家君主必须自己拍板**。
            // 现改为：只提醒、不授地 ⇒ 城留在君主名下，是否恩赐由玩家走「恩典 → 封地」。
            // ⚠️ 不置 `Finalized`（该场角逐保留，玩家仍可在界面上处理）；用 `PlayerRequestAsked` 防重复提醒。
            if (RoundtableEngine.IsPlayerRuler(kingdom))
            {
                if (!auction.PlayerRequestAsked)
                {
                    auction.PlayerRequestAsked = true;
                    RoundtableDiagnostics.Notify(Localizer.Pick(
                        $"「{auction.SettlementName}」角逐结束，但你是君主 —— 城仍在你手里，"
                        + "是否恩赐由你决定（恩典 → 封地）。",
                        $"{auction.SettlementName}: the contest ended; the fief stays with you "
                        + "(grant it via Grace -> Fief)."));
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{auction.SettlementName}」角逐结束 ⇒ **玩家是君主，不自动授地**"
                        + "（城保留在君主名下；走恩典可主动赐予）");
                }
                return;
            }

            var ruler = kingdom.RulingClan;
            // 不忠越线者不进候选（2026-09-16 裁定）：他们拿到的城次日就会被同一门槛褫夺，纯属白忙
            var remaining = auction.Contestants
                .Where(c => !c.Withdrawn)
                .Select(c => new { Contestant = c, Clan = FindClan(c.ClanId) })
                .Where(x => x.Clan?.Leader != null && !StateManager.IsDisloyalToClaim(state, x.Clan))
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

            // 兜底也走"忠诚候选"：否则不忠者照样能顺着这条后门把城拿走
            if (winner == null) winner = FirstLoyalCandidate(kingdom, state, auction);
            if (winner == null)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 「{auction.SettlementName}」无可受封者（角逐者均不忠越线），由王室暂持");
                return;
            }

            GrantFree(kingdom, state, auction, winner, Localizer.Get("grant_reason_contest_win"));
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
