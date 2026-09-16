using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;      // InquiryElement
using TaleWorlds.Library;   // MBInformationManager
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 分封角逐会议（2026-09-09 新增）：**利益是要争取的**——一座城玩家想要，
    /// 其他封臣同样想要。于是这里一屏摊开所有竞争者、他们各自的态度，
    /// 以及你能发起的利益交换（收买对手退出）或接受的收买（拿钱让位）。
    ///
    /// 交换的筹码按性格分野（与 FiefAuctionEngine 同一口径）：
    ///   · 狡诈型（自我主导）→ 给钱就退；
    ///   · 荣誉型（超我主导）→ 不吃收买，但会给关系好的领跑者让位。
    ///
    /// 同样"挂起到下一帧再弹"，且一座城**只开一次会**。
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：展示层换成自绘 <see cref="M2ChoiceScreen"/>（**多选**）。
    /// 自绘路径把"一次收买提议"编码成字符串标识：
    ///   · `buy:&lt;ClanId&gt;:&lt;价格&gt;`   —— 收买某对手退出；
    ///   · `accept:&lt;价格&gt;`          —— 接受领跑者的收买、自己拿钱退出。
    /// 处理顺序与原生一致（按列表顺序、遇到 `accept` 即 break）；
    /// 领跑者在**确认时**重新解析（原生是弹窗时捕获——两者在一帧延迟内等价，且前者更稳）。
    /// 原生路径保留作兜底。
    /// </summary>
    public static class FiefContestUI
    {
        private const string IdAcceptPrefix = "accept:";
        private const string IdBuyPrefix = "buy:";

        /// <summary>一次收买提议：钱从谁到谁、退出的是谁。</summary>
        private sealed class BuyoutOption
        {
            public string ClanId;
            public int Price;
            /// <summary>true = 玩家接受别人的收买（自己退出）；false = 玩家收买别人。</summary>
            public bool IsAccepting;
        }

        private static Action _pending;

        /// <summary>由 `RoundtableSubModule.OnApplicationTick` 每帧驱动。</summary>
        public static void ProcessPending()
        {
            var pending = _pending;
            if (pending == null) return;
            _pending = null;
            try { pending(); }
            catch { /* 弹窗失败最多是没开成会，不能拖垮游戏 */ }
        }

        public static void TryShow(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _pending = () => Show(kingdom, state, auction);

        /// <summary>
        /// 桌下交易（变更案 v1.4.0 §五 的玩家确认端口）：玩家已在角逐场上时，
        /// 把"桌上价格已定、只剩桌下交换"这一盘摆给玩家勾选确认。
        ///
        /// 与 <see cref="TryShow"/> 共用同一套界面与同一套编码协议（`buy:` / `accept:`），
        /// 差别只在**价格来源**：展开角逐时按你的心理价位开价，桌下交易时给引擎
        /// 压价→提价折算后的最终价（<see cref="FiefAuctionEngine.PlayerYieldOfferV2"/>）。
        /// </summary>
        public static void TryShowBackroom(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _pending = () => Show(kingdom, state, auction, backroom: true);

        /// <summary>
        /// 桌下交易的买方 ＝ 出价最高的在场角逐者（排除玩家自己）。
        /// 与引擎 <see cref="FiefAuctionEngine.PlayerYieldOfferV2"/> 同口径——桌上出的价高，
        /// 才有资格在桌下买人；否则界面显示 A 开价、引擎却按 B 结账。
        /// </summary>
        private static Clan BackroomBuyer(FiefAuctionState auction)
        {
            var playerClan = Clan.PlayerClan;
            var c = (auction?.Contestants ?? new List<FiefContestant>())
                .Where(x => !x.Withdrawn && x.ClanId != playerClan?.StringId)
                .OrderByDescending(x => x.BidAmount)
                .FirstOrDefault();
            return c != null ? FindClan(c.ClanId) : null;
        }

        /// <summary>
        /// 角逐收口的**单一入口**：按总开关分派到新轨 / 旧轨。
        ///
        /// 以前这里四处直接调 `ResolveContest`（旧轨：先跑 AI 单向收买、再 `GrantToBest` **当场落槌**）。
        /// V2 只做"交易"、**不落槌**——落槌归 Decide 段（`FinalizeAuction`），
        /// 否则桌下交易会绕过分封日程，在 Backroom 当天就把城发掉。
        /// </summary>
        private static void Resolve(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (FiefAuctionEngine.V2Enabled)
                FiefAuctionEngine.ResolveBackroomV2(kingdom, state, auction);
            else
                FiefAuctionEngine.ResolveContest(kingdom, state, auction);
        }

        private static void Show(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            bool backroom = false)
        {
            // 2026-09-11 审核修正：**进入本方法即置位**。
            // 此前只在玩家操作完的回调里置位，而每日 tick 以 `!PlayerRequestAsked` 判"还没问过"→
            // 玩家一日未决就会被**每日重复入队、重复弹角逐窗**。
            if (auction != null) auction.PlayerRequestAsked = true;

            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) { Resolve(kingdom, state, auction); return; }

            // V2 下竞争者名单已在密封轮由 `EnsureContestant` 建好（**且带着出价**），
            // 此处若让它清空重建就会把出价全丢掉；该守卫已下沉到 `StartContest` 内部，
            // 故这里不必分支，直接调即可。
            FiefAuctionEngine.StartContest(kingdom, auction);

            // 玩家压根不在这座城的竞争者里（例如封地已多）——不必开会，直接让他们争
            bool playerIn = auction.Contestants.Any(c => c.ClanId == playerClan.StringId && !c.Withdrawn);
            if (!playerIn)
            {
                Resolve(kingdom, state, auction);
                return;
            }

            // 竞争者清单（原生是一段多行正文；自绘改由详情带承载，故单独拼好）
            var overview = new StringBuilder();
            overview.Append(Localizer.Get("fief_contest_overview_head"));
            bool first = true;
            foreach (var c in auction.Contestants)
            {
                var clan = FindClan(c.ClanId);
                if (clan == null) continue;
                string status = c.Withdrawn
                    ? string.Format(Localizer.Get("fief_contest_status_withdrawn"), c.WithdrawReason)
                    : c.BuyoutPrice > 0
                        ? string.Format(Localizer.Get("fief_contest_status_buyable"), c.BuyoutPrice)
                        : Localizer.Get("fief_contest_status_firm");
                if (!first) overview.Append(" · ");
                overview.Append(clan == playerClan
                    ? string.Format(Localizer.Get("fief_contest_row_you"), status)
                    : string.Format(Localizer.Get("fief_contest_row_clan"), clan.Name, status));
                first = false;
            }
            overview.Append(Localizer.Get("fief_contest_overview_tail"));

            // 你能发起的收买：对手重实利，给钱就让位
            var buyouts = new List<BuyoutOption>();
            foreach (var c in auction.Contestants)
            {
                if (c.Withdrawn || c.BuyoutPrice <= 0) continue;
                var clan = FindClan(c.ClanId);
                if (clan == null || clan == playerClan) continue;
                if (!FiefAuctionEngine.CanAfford(playerClan, c.BuyoutPrice)) continue;

                buyouts.Add(new BuyoutOption { ClanId = c.ClanId, Price = c.BuyoutPrice });
            }

            // 领跑者想收买你：拿钱让位，还是硬争？
            // 桌下阶段（V2）买方改按**出价**最高者（而不是名单顺序），价格改成引擎提价后的最终价——
            // 玩家看到的数字必须就是点头后真能拿到的钱。
            var leader = backroom ? null : auction.Contestants.FirstOrDefault(c => !c.Withdrawn);
            var leaderClan = backroom ? BackroomBuyer(auction) : (leader != null ? FindClan(leader.ClanId) : null);
            BuyoutOption acceptOption = null;
            if (leaderClan != null && leaderClan != playerClan)
            {
                int price = backroom
                    ? FiefAuctionEngine.PlayerYieldOfferV2(auction)
                    : FiefAuctionEngine.BuyoutPriceOf(playerClan, auction);
                if (price > 0 && FiefAuctionEngine.CanAfford(leaderClan, price))
                {
                    acceptOption = new BuyoutOption
                    {
                        ClanId = playerClan.StringId,
                        Price = price,
                        IsAccepting = true,
                    };
                    overview.Append(string.Format(Localizer.Get("fief_contest_leader_offer"),
                        leaderClan.Name, price));
                }
            }

            if (buyouts.Count == 0 && acceptOption == null)
            {
                // 无交易可做：直接交由君主定夺
                Resolve(kingdom, state, auction);
                return;
            }

            if (M2Ui.Enabled)
            {
                var items = new List<M2ChoiceItem>();
                foreach (var opt in buyouts)
                {
                    var clan = FindClan(opt.ClanId);
                    if (clan == null) continue;
                    items.Add(new M2ChoiceItem(
                        $"{IdBuyPrefix}{opt.ClanId}:{opt.Price}",
                        Localizer.Get("fief_contest_buy", clan.Name.ToString(), opt.Price),
                        string.Format(Localizer.Get("fief_contest_price_hint"), opt.Price), true, null,
                        string.Format(Localizer.Get("fief_contest_buy_detail"),
                            opt.Price, clan.Name, auction.SettlementName)));
                }

                if (acceptOption != null)
                {
                    items.Add(new M2ChoiceItem(
                        $"{IdAcceptPrefix}{acceptOption.Price}",
                        Localizer.Get("fief_contest_accept", leaderClan.Name.ToString(), acceptOption.Price),
                        string.Format(Localizer.Get("fief_contest_accept_hint"), acceptOption.Price),
                        true, null,
                        string.Format(Localizer.Get("fief_contest_accept_detail"),
                            leaderClan.Name, acceptOption.Price)));
                }

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("fief_contest_title"),
                    HeadLine = string.Format(Localizer.Get("fief_contest_headline"),
                        auction.SettlementName, auction.BasePrice),
                    SubLine = Localizer.Get("fief_contest_subline"),
                    FootNote = overview.ToString(),
                    Items = items,
                    MultiSelect = true,
                    PrimaryLabel = Localizer.Get("fief_contest_confirm"),
                    CancelLabel = Localizer.Get("fief_contest_skip"),
                    LogTag = "[分封]",
                    OnConfirm = ids => OnConfirm(kingdom, state, auction, ids, backroom),
                    OnCancel = () =>
                    {
                        auction.PlayerRequestAsked = true;
                        Resolve(kingdom, state, auction);
                    },
                });
                return;
            }

            var options = new List<InquiryElement>();
            foreach (var opt in buyouts)
            {
                var clan = FindClan(opt.ClanId);
                if (clan == null) continue;
                options.Add(new InquiryElement(opt,
                    Localizer.Get("fief_contest_buy", clan.Name.ToString(), opt.Price), null, true,
                    Localizer.Get("fief_contest_buy_native_detail")));
            }
            if (acceptOption != null)
            {
                options.Add(new InquiryElement(acceptOption,
                    Localizer.Get("fief_contest_accept", leaderClan.Name.ToString(), acceptOption.Price), null, true,
                    Localizer.Get("fief_contest_accept_native_detail")));
            }

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_contest_title"),
                overview.ToString(),
                options,
                true,   // 允许"不介入"
                0,      // 可以一项都不选（不做交易）
                options.Count,
                Localizer.Get("fief_contest_confirm"),
                Localizer.Get("fief_contest_skip"),
                (List<InquiryElement> sel) =>
                    OnConfirm(kingdom, state, auction, ToEncodedIds(sel), backroom),
                (List<InquiryElement> sel) =>
                {
                    auction.PlayerRequestAsked = true;
                    Resolve(kingdom, state, auction);
                },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>原生勾选结果 → 编码标识（与自绘路径统一入参口径）。</summary>
        private static List<string> ToEncodedIds(List<InquiryElement> selected)
        {
            var ids = new List<string>();
            if (selected == null) return ids;
            foreach (var e in selected)
            {
                if (!(e.Identifier is BuyoutOption opt)) continue;
                ids.Add(opt.IsAccepting
                    ? $"{IdAcceptPrefix}{opt.Price}"
                    : $"{IdBuyPrefix}{opt.ClanId}:{opt.Price}");
            }
            return ids;
        }

        /// <summary>落定勾选的交易（字符串标识编码，处理顺序与原生一致：遇到 accept 即 break）。</summary>
        private static void OnConfirm(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            List<string> ids, bool backroom = false)
        {
            var playerClan = Clan.PlayerClan;
            auction.PlayerRequestAsked = true;

            if (ids != null)
            {
                foreach (var id in ids)
                {
                    if (string.IsNullOrEmpty(id)) continue;

                    if (id.StartsWith(IdAcceptPrefix, StringComparison.Ordinal))
                    {
                        if (!int.TryParse(id.Substring(IdAcceptPrefix.Length), out int price)) continue;

                        // 买方在确认时重新解析（原生是弹窗时捕获；一帧延迟内等价，且更稳）。
                        // 口径必须与弹窗时一致：桌下按出价最高者，展开角逐时按名单首位。
                        var leaderClan = backroom
                            ? BackroomBuyer(auction)
                            : FindClan(auction.Contestants.FirstOrDefault(c => !c.Withdrawn)?.ClanId);

                        // 玩家收钱退出
                        if (leaderClan?.Leader != null && playerClan?.Leader != null
                            && FiefAuctionEngine.CanAfford(leaderClan, price))
                        {
                            leaderClan.Leader.ChangeHeroGold(-price);
                            playerClan.Leader.ChangeHeroGold(price);

                            var mine = auction.Contestants.FirstOrDefault(c => c.ClanId == playerClan.StringId);
                            if (mine != null)
                            {
                                mine.Withdrawn = true;
                                mine.WithdrawReason = string.Format(
                                    Localizer.Get("fief_contest_withdraw_took_bribe"), leaderClan.Name, price);
                            }
                            RoundtableDiagnostics.Log(
                                $"[分封] 你接受了 {leaderClan.Name} 的 {price} 第纳尔，退出「{auction.SettlementName}」角逐");
                        }
                        break;
                    }

                    if (!id.StartsWith(IdBuyPrefix, StringComparison.Ordinal)) continue;

                    // buy:<ClanId>:<Price> —— 价格取最后一段，ClanId 取中间（StringId 不含冒号）
                    string body = id.Substring(IdBuyPrefix.Length);
                    int sep = body.LastIndexOf(':');
                    if (sep <= 0) continue;
                    string clanId = body.Substring(0, sep);
                    if (!int.TryParse(body.Substring(sep + 1), out int buyPrice)) continue;

                    // 玩家收买对手
                    var target = FindClan(clanId);
                    if (target?.Leader == null || playerClan?.Leader == null) continue;
                    if (!FiefAuctionEngine.CanAfford(playerClan, buyPrice)) continue;

                    playerClan.Leader.ChangeHeroGold(-buyPrice);
                    target.Leader.ChangeHeroGold(buyPrice);

                    var tc = auction.Contestants.FirstOrDefault(c => c.ClanId == clanId);
                    if (tc != null)
                    {
                        tc.Withdrawn = true;
                        tc.WithdrawReason = string.Format(
                            Localizer.Get("fief_contest_withdraw_bought"), buyPrice);
                    }
                    RoundtableDiagnostics.Log(
                        $"[分封] 你以 {buyPrice} 第纳尔收买 {target.Name}，"
                        + $"后者退出「{auction.SettlementName}」角逐");
                }
            }

            Resolve(kingdom, state, auction);
        }

        private static Clan FindClan(string clanId)
            => string.IsNullOrEmpty(clanId) ? null : Clan.All.FirstOrDefault(c => c.StringId == clanId);
    }
}
