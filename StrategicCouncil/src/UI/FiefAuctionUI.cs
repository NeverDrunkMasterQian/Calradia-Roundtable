using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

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
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：**通知**（不参拍）与**军功贷款确认**已换成自绘
    /// <see cref="M2ChoiceScreen"/>；**出价输入框仍是原生 `TextInquiryData`**——
    /// 通用选择界面没有文本输入能力，而"输入框"这个新组件按扩散期纪律
    /// （"需要新组件先回样板页做成第二套"）留到输入类界面统一设计时再落地，此处不擅自发明。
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
                // 纯通知（无需选择）：自绘层里把次按钮隐藏，只留一个「知道了」
                if (M2Ui.Enabled)
                {
                    ShowNextFrame(() => M2ChoiceScreen.Request(new M2ChoiceRequest
                    {
                        Title = "分封圆桌",
                        HeadLine = $"「{auction.SettlementName}」开始竞标（评估价 {auction.BasePrice}）。",
                        SubLine = $"你现有封地 {fiefs} 处，已达 {FiefAuctionEngine.MaxFiefsForBid} 座门槛。",
                        FootNote = "这是一条通知：依惯例你不参与本次竞标，无需做任何操作。",
                        Items = new List<M2ChoiceItem>
                        {
                            new M2ChoiceItem("ok", "知道了", "不参拍", true, null,
                                $"你已拥有 {FiefAuctionEngine.MaxFiefsForBid} 座以上封地，依惯例不参与本次竞标"
                                + "（与 AI 同一条规则，避免大贵族无限吞并）。"),
                        },
                        MultiSelect = false,
                        PrimaryLabel = "知道了",
                        ShowCancel = false,
                        LogTag = "[分封]",
                        OnConfirm = ids => { },
                    }));
                    return;
                }

                ShowNextFrame(() => InformationManager.ShowInquiry(new InquiryData(
                    "分封圆桌",
                    $"「{auction.SettlementName}」开始竞标（评估价 {auction.BasePrice}）。\n"
                    + "你已拥有 5 座以上封地，依惯例不参与本次竞标。",
                    true, false, "知道了", null, () => { }, null, ""), true, false));
                return;
            }

            ShowNextFrame(() => ShowBidding(kingdom, state, auction, playerClan));
        }

        /// <summary>
        /// 出价界面：显示评估价、当前最高价与自身财富，接受玩家输入的金额。
        /// ⚠ 2026-09-12：本框**仍是原生 `TextInquiryData`**——自绘通用选择界面没有文本输入能力，
        /// 而"输入框"属新组件，按扩散期纪律须先回样板页做成"第二套"再铺开（见类注释）。
        /// </summary>
        public static void ShowBidding(Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan playerClan)
        {
            int wealth = playerClan.Gold;

            // —— 自绘路径（默认）：通用界面的**数字键盘模式**（第二套组件）——
            if (M2Ui.Enabled)
            {
                int minBid = auction.CurrentBid + 1;
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = "分封圆桌 · 出价",
                    HeadLine = $"「{auction.SettlementName}」竞标，评估价 {auction.BasePrice} 第纳尔。"
                             + $"当前最高 {auction.CurrentBid}（{ClanName(auction.CurrentBidderClanId)}）；你的财富 {wealth}。",
                    SubLine = $"出价必须高于 {auction.CurrentBid}；钱不够可在确认后申请军功贷款。",
                    FootNote = "用右侧键盘输入出价，按右下按钮提交；按「放弃」即退出本次竞标（不会替你自动出价）。",
                    MultiSelect = false,
                    PrimaryLabel = "出价",
                    CancelLabel = "放弃",
                    LogTag = "[分封]",
                    NumberInput = new M2NumberInputSpec
                    {
                        Min = minBid,
                        Max = 99999999,
                        Initial = minBid,
                        UnitLabel = "第纳尔",
                        StepSmall = 100,
                        StepLarge = 1000,
                        Preview = v =>
                        {
                            int gap = v - wealth;
                            return gap <= 0
                                ? $"出价 {v} 第纳尔 —— 在你的财富之内，可直接出价。"
                                : $"出价 {v} 第纳尔 —— 差额 {gap}，确认后会询问是否申请军功贷款"
                                  + $"（年利率 {FiefAuctionEngine.LoanInterestRate:P0}，"
                                  + $"期限 {FiefAuctionEngine.LoanTermDays} 天）。";
                        },
                        OnConfirm = v =>
                        {
                            if (FiefAuctionEngine.CanAfford(playerClan, v))
                            {
                                FiefAuctionEngine.PlaceBid(auction, playerClan, v);
                                InformationManager.DisplayMessage(new InformationMessage(
                                    $"你对「{auction.SettlementName}」出价 {v} 第纳尔。"));
                                return;
                            }
                            // 钱不够：问是否申请军功贷款补差额（与原生同一去向）
                            ShowNextFrame(() => ShowLoanApplication(kingdom, state, auction, playerClan, v));
                        },
                    },
                    // 放弃＝退出本次竞标，不做任何事（绝不代玩家出价）
                    OnCancel = () => { },
                });
                return;
            }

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

            if (M2Ui.Enabled)
            {
                int loanDays = FiefAuctionEngine.LoanTermDays;
                string rate = FiefAuctionEngine.LoanInterestRate.ToString("P0");
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = "分封圆桌 · 军功贷款",
                    HeadLine = $"你的财富不足以支付 {targetBid} 第纳尔，差额 {gap}。",
                    SubLine = $"年利率 {rate} · 期限 {loanDays} 天 · 逾期未还会加重封臣不满",
                    FootNote = "申请贷款即可立即按你的出价参与竞标；按「算了」则放弃这次出价。",
                    Items = new List<M2ChoiceItem>
                    {
                        new M2ChoiceItem("ok", "申请军功贷款", $"借 {gap} 第纳尔", true, null,
                            $"借 {gap} 第纳尔补足出价，年利率 {rate}、期限 {loanDays} 天；"
                            + "逾期未还会加重封臣不满。获批后立即按出价参与竞标。"),
                    },
                    MultiSelect = false,
                    PrimaryLabel = "申请贷款",
                    CancelLabel = "算了",
                    LogTag = "[分封]",
                    OnConfirm = ids =>
                    {
                        if (FiefAuctionEngine.ApplyFiefLoan(state, playerClan, auction, gap))
                            FiefAuctionEngine.PlaceBid(auction, playerClan, targetBid);
                    },
                    OnCancel = () => { },
                });
                return;
            }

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
