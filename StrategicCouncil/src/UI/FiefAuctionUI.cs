using System;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 分封圆桌的玩家界面（变更案 §6.2）：竞标开始通知 → 出价 → 贷款 → 结果。
    ///
    /// 两个关键实现约束：
    /// 1. **出价必须用 `TextInquiryData`**——`InquiryData` 只有按钮、不支持文本输入，
    ///    拿它做出价框是做不出来的（变更案 §6.1 的"替代支付输入框"同理）。
    /// 2. **弹窗要"下一帧"再弹**——在另一个问询的回调里立刻弹新窗，
    ///    新窗会被紧接着的"关闭旧框"动作一并关掉（项目既有教训，见 RoundtableUI）。
    ///    故本类自带一个极简的 pending 队列，由 `RoundtableSubModule.OnApplicationTick` 驱动。
    ///
    /// 玩家缺席处理：**不代玩家出价**，只弹一次；玩家不理或放弃即失去该城。
    /// </summary>
    public static class FiefAuctionUI
    {
        private static Action _pending;

        /// <summary>在下一帧执行弹窗（由 OnApplicationTick 驱动）。</summary>
        private static void ShowNextFrame(Action action) => _pending = action;

        /// <summary>由 `RoundtableSubModule.OnApplicationTick` 每帧调用。</summary>
        public static void ProcessPending()
        {
            if (_pending == null) return;
            var action = _pending;
            _pending = null;
            try { action?.Invoke(); }
            catch (Exception ex) { RoundtableDiagnostics.LogError($"[分封UI] 异常：{ex.Message}"); }
        }

        /// <summary>竞标开始且玩家可参与时通知一次（每场竞标只弹一次）。</summary>
        public static void TryNotifyPlayer(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            var playerClan = Clan.PlayerClan;
            if (playerClan == null || auction == null || auction.Finalized) return;
            if (kingdom == null || playerClan.Kingdom != kingdom) return;

            auction.PlayerNotified = true;

            // 与 AI 同一条规则：大贵族（≥ MaxFiefsForBid 城）不参拍（变更案 §2.3）
            int fiefs = playerClan.Fiefs?.Count() ?? 0;
            if (fiefs >= FiefAuctionEngine.MaxFiefsForBid)
            {
                ShowNextFrame(() => InformationManager.ShowInquiry(new InquiryData(
                    "分封圆桌",
                    $"「{auction.SettlementName}」开始竞标（评估价 {auction.BasePrice}）。\n"
                    + "你已拥有 5 座以上封地，依惯例不参与本次竞标。",
                    true, false, "知道了", null, () => { }, null, ""), true, false));
                return;
            }

            ShowNextFrame(() => ShowBidding(kingdom, state, auction, playerClan));
        }

        /// <summary>出价界面：显示评估价、当前最高价与自身财富，接受玩家输入的金额。</summary>
        public static void ShowBidding(Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan playerClan)
        {
            int wealth = playerClan.Gold;
            var sb = new StringBuilder();
            sb.AppendLine($"「{auction.SettlementName}」分封竞标，评估价 {auction.BasePrice} 第纳尔。");
            sb.AppendLine($"当前最高：{auction.CurrentBid}（{ClanName(auction.CurrentBidderClanId)}）");
            sb.AppendLine($"你的财富：{wealth} 第纳尔");
            sb.AppendLine();
            sb.AppendLine($"请输入出价（必须高于 {auction.CurrentBid}）。钱不够可先申请军功贷款。");
            sb.AppendLine("留空或点「放弃」即退出本次竞标——不会替你自动出价。");

            InformationManager.ShowTextInquiry(new TextInquiryData(
                "分封圆桌 · 出价",
                sb.ToString(),
                true,
                true,
                "出价",
                "放弃",
                input =>
                {
                    int amount;
                    if (!int.TryParse(input?.Trim(), out amount) || amount <= auction.CurrentBid) return;

                    if (FiefAuctionEngine.CanAfford(playerClan, amount))
                    {
                        FiefAuctionEngine.PlaceBid(auction, playerClan, amount);
                        InformationManager.DisplayMessage(new InformationMessage(
                            $"你对「{auction.SettlementName}」出价 {amount} 第纳尔。"));
                        return;
                    }

                    // 钱不够：问是否申请军功贷款补差额
                    ShowNextFrame(() => ShowLoanApplication(kingdom, state, auction, playerClan, amount));
                },
                () => { },
                false));
        }

        /// <summary>军功贷款申请：补上出价与自有财富的差额。</summary>
        public static void ShowLoanApplication(
            Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan playerClan, int targetBid)
        {
            int gap = targetBid - playerClan.Gold;
            if (gap <= 0) { FiefAuctionEngine.PlaceBid(auction, playerClan, targetBid); return; }

            InformationManager.ShowInquiry(new InquiryData(
                "分封圆桌 · 军功贷款",
                $"你的财富不足以支付 {targetBid} 第纳尔，差额 {gap}。\n"
                + $"是否申请军功贷款？年利率 {FiefAuctionEngine.LoanInterestRate:P0}，"
                + $"期限 {FiefAuctionEngine.LoanTermDays} 天，逾期未还会加重封臣不满。",
                true, true, "申请贷款", "算了",
                () =>
                {
                    if (FiefAuctionEngine.ApplyFiefLoan(state, playerClan, auction, gap))
                        FiefAuctionEngine.PlaceBid(auction, playerClan, targetBid);
                },
                () => { },
                ""), true, false);
        }

        private static string ClanName(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return "尚无出价";
            var c = Clan.All.FirstOrDefault(x => x.StringId == clanId);
            return c != null ? c.Name.ToString() : clanId;
        }
    }
}
