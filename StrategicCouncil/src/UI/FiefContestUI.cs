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

        private static void Show(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            // 2026-09-11 审核修正：**进入本方法即置位**。
            // 此前只在玩家操作完的回调里置位，而每日 tick 以 `!PlayerRequestAsked` 判"还没问过"→
            // 玩家一日未决就会被**每日重复入队、重复弹角逐窗**。
            if (auction != null) auction.PlayerRequestAsked = true;

            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) { FiefAuctionEngine.ResolveContest(kingdom, state, auction); return; }

            FiefAuctionEngine.StartContest(kingdom, auction);

            // 玩家压根不在这座城的竞争者里（例如封地已多）——不必开会，直接让他们争
            bool playerIn = auction.Contestants.Any(c => c.ClanId == playerClan.StringId && !c.Withdrawn);
            if (!playerIn)
            {
                FiefAuctionEngine.ResolveContest(kingdom, state, auction);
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
            var leader = auction.Contestants.FirstOrDefault(c => !c.Withdrawn);
            var leaderClan = leader != null ? FindClan(leader.ClanId) : null;
            BuyoutOption acceptOption = null;
            if (leaderClan != null && leaderClan != playerClan)
            {
                int price = FiefAuctionEngine.BuyoutPriceOf(playerClan, auction);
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
                FiefAuctionEngine.ResolveContest(kingdom, state, auction);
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
                    OnConfirm = ids => OnConfirm(kingdom, state, auction, ids),
                    OnCancel = () =>
                    {
                        auction.PlayerRequestAsked = true;
                        FiefAuctionEngine.ResolveContest(kingdom, state, auction);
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
                    OnConfirm(kingdom, state, auction, ToEncodedIds(sel)),
                (List<InquiryElement> sel) =>
                {
                    auction.PlayerRequestAsked = true;
                    FiefAuctionEngine.ResolveContest(kingdom, state, auction);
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
            List<string> ids)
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

                        // 领跑者在确认时重新解析（原生是弹窗时捕获；一帧延迟内等价，且更稳）
                        var leader = auction.Contestants.FirstOrDefault(c => !c.Withdrawn);
                        var leaderClan = leader != null ? FindClan(leader.ClanId) : null;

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

            FiefAuctionEngine.ResolveContest(kingdom, state, auction);
        }

        private static Clan FindClan(string clanId)
            => string.IsNullOrEmpty(clanId) ? null : Clan.All.FirstOrDefault(c => c.StringId == clanId);
    }
}
