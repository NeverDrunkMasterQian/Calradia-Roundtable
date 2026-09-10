using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;      // InquiryElement
using TaleWorlds.Library;   // MBInformationManager
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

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
    /// </summary>
    public static class FiefContestUI
    {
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

            var sb = new StringBuilder();
            sb.AppendLine($"「{auction.SettlementName}」评估价 {auction.BasePrice}。参与角逐的家族：");

            foreach (var c in auction.Contestants)
            {
                var clan = FindClan(c.ClanId);
                if (clan == null) continue;
                string status = c.Withdrawn ? $"已退出（{c.WithdrawReason}）"
                              : c.BuyoutPrice > 0 ? $"可被收买（{c.BuyoutPrice} 第纳尔）"
                              : "坚持不让（荣誉型，不吃收买）";
                sb.AppendLine($"  · {clan.Name}{(clan == playerClan ? "（你）" : "")}：{status}");
            }

            var options = new List<InquiryElement>();

            // 你能发起的收买：对手重实利，给钱就让位
            foreach (var c in auction.Contestants)
            {
                if (c.Withdrawn || c.BuyoutPrice <= 0) continue;
                var clan = FindClan(c.ClanId);
                if (clan == null || clan == playerClan) continue;
                if (!FiefAuctionEngine.CanAfford(playerClan, c.BuyoutPrice)) continue;

                options.Add(new InquiryElement(
                    new BuyoutOption { ClanId = c.ClanId, Price = c.BuyoutPrice },
                    Localizer.Get("fief_contest_buy", clan.Name.ToString(), c.BuyoutPrice), null, true,
                    "对方重实利，给钱就让位。可多选。"));
            }

            // 领跑者想收买你：拿钱让位，还是硬争？
            var leader = auction.Contestants.FirstOrDefault(c => !c.Withdrawn);
            var leaderClan = leader != null ? FindClan(leader.ClanId) : null;
            if (leaderClan != null && leaderClan != playerClan)
            {
                int price = FiefAuctionEngine.BuyoutPriceOf(playerClan, auction);
                if (price > 0 && FiefAuctionEngine.CanAfford(leaderClan, price))
                {
                    options.Add(new InquiryElement(
                        new BuyoutOption { ClanId = playerClan.StringId, Price = price, IsAccepting = true },
                        Localizer.Get("fief_contest_accept", leaderClan.Name.ToString(), price), null, true,
                        "拿钱让位——但你就与这座城无缘了。"));
                    sb.AppendLine();
                    sb.AppendLine($"{leaderClan.Name} 愿出 {price} 第纳尔请你退出角逐。");
                }
            }

            if (options.Count == 0)
            {
                // 无交易可做：直接交由君主定夺
                FiefAuctionEngine.ResolveContest(kingdom, state, auction);
                return;
            }

            sb.AppendLine();
            sb.AppendLine("你可以收买对手、接受收买，或什么都不做——最终都由君主定夺。");

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_contest_title"),
                sb.ToString(),
                options,
                true,   // 允许"不介入"
                0,      // 可以一项都不选（不做交易）
                options.Count,
                Localizer.Get("fief_contest_confirm"),
                Localizer.Get("fief_contest_skip"),
                (List<InquiryElement> sel) => OnConfirm(kingdom, state, auction, sel, leaderClan),
                (List<InquiryElement> sel) =>
                {
                    auction.PlayerRequestAsked = true;
                    FiefAuctionEngine.ResolveContest(kingdom, state, auction);
                },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        private static void OnConfirm(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            List<InquiryElement> selected, Clan leaderClan)
        {
            var playerClan = Clan.PlayerClan;
            auction.PlayerRequestAsked = true;

            if (selected != null)
            {
                foreach (var e in selected)
                {
                    if (!(e.Identifier is BuyoutOption opt)) continue;

                    if (opt.IsAccepting)
                    {
                        // 玩家收钱退出
                        if (leaderClan?.Leader != null && playerClan?.Leader != null
                            && FiefAuctionEngine.CanAfford(leaderClan, opt.Price))
                        {
                            leaderClan.Leader.ChangeHeroGold(-opt.Price);
                            playerClan.Leader.ChangeHeroGold(opt.Price);

                            var mine = auction.Contestants.FirstOrDefault(c => c.ClanId == playerClan.StringId);
                            if (mine != null)
                            {
                                mine.Withdrawn = true;
                                mine.WithdrawReason = $"接受了 {leaderClan.Name} 的 {opt.Price} 第纳尔，主动退出";
                            }
                            RoundtableDiagnostics.Log(
                                $"[分封] 你接受了 {leaderClan.Name} 的 {opt.Price} 第纳尔，退出「{auction.SettlementName}」角逐");
                        }
                        break;
                    }

                    // 玩家收买对手
                    var target = FindClan(opt.ClanId);
                    if (target?.Leader == null || playerClan?.Leader == null) continue;
                    if (!FiefAuctionEngine.CanAfford(playerClan, opt.Price)) continue;

                    playerClan.Leader.ChangeHeroGold(-opt.Price);
                    target.Leader.ChangeHeroGold(opt.Price);

                    var tc = auction.Contestants.FirstOrDefault(c => c.ClanId == opt.ClanId);
                    if (tc != null)
                    {
                        tc.Withdrawn = true;
                        tc.WithdrawReason = $"被你的家族以 {opt.Price} 第纳尔收买";
                    }
                    RoundtableDiagnostics.Log(
                        $"[分封] 你以 {opt.Price} 第纳尔收买 {target.Name}，"
                        + $"后者退出「{auction.SettlementName}」角逐");
                }
            }

            FiefAuctionEngine.ResolveContest(kingdom, state, auction);
        }

        private static Clan FindClan(string clanId)
            => string.IsNullOrEmpty(clanId) ? null : Clan.All.FirstOrDefault(c => c.StringId == clanId);
    }
}
