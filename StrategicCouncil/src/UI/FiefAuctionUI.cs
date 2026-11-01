using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Core.Settings;   // 分封角逐重构开关（变更案 v1.4.0）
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
            // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8 第 7 处）：开态下雇佣军收不到竞标通知。
            //    关态该判据与上一行等价 ⇒ 关态行为一行不变。
            if (!RoundtableEngine.IsPlayerProposer(kingdom)) return;

            auction.PlayerNotified = true;

            // 与 AI 同一条规则：大贵族（≥ MaxFiefsForBid 城）不参拍（变更案 §2.3）
            int fiefs = playerClan.Fiefs?.Count() ?? 0;
            if (fiefs >= FiefAuctionEngine.MaxFiefsForBid)
            {
                // 纯通知（无需选择）：自绘层里把次按钮隐藏，只留一个「知道了」
                ShowNextFrame(() => M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("fief_grant_title"),
                    HeadLine = Localizer.Get("fief_auction_notice_head",
                        auction.SettlementName, auction.BasePrice),
                    SubLine = Localizer.Get("fief_auction_notice_sub",
                        fiefs, FiefAuctionEngine.MaxFiefsForBid),
                    FootNote = Localizer.Get("fief_auction_notice_foot"),
                    Items = new List<M2ChoiceItem>
                    {
                        new M2ChoiceItem("ok", Localizer.Get("fief_auction_ok"),
                            Localizer.Get("fief_auction_not_bid"), true, null,
                            Localizer.Get("fief_auction_not_bid_detail", FiefAuctionEngine.MaxFiefsForBid)),
                    },
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("fief_auction_ok"),
                    ShowCancel = false,
                    LogTag = "[分封]",
                    OnConfirm = ids => { },
                }));
                return;
            }

            // **2026-09-29 修复（全量审核抓到的回归）**：这一行曾被"删原生兜底"的批量脚本连带删掉 ——
            // 它**不是**原生兜底，而是**正常路径**（玩家可参拍 ⇒ 下一帧打开出价界面）。
            // 少了它，玩家就再也进不了出价界面（`ShowBidding` 无人调用）⇒ 现补回。
            // 教训：那批脚本的模型是"`if (M2Ui.Enabled)` 之后到方法末＝原生兜底"，此处不成立
            //（M2 段只覆盖"大贵族不参拍"的通知分支，后面还有正常路径）——已写进审核脚本的复查项。
            ShowNextFrame(() => ShowBidding(kingdom, state, auction, playerClan));
        }

        /// <summary>
        /// 出价界面：显示评估价、当前最高价与自身财富，接受玩家输入的金额。
        /// ⚠ 2026-09-12：本框**仍是原生 `TextInquiryData`**——自绘通用选择界面没有文本输入能力，
        /// 而"输入框"属新组件，按扩散期纪律须先回样板页做成"第二套"再铺开（见类注释）。
        /// </summary>
        public static void ShowBidding(Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan playerClan)
        {
            // 不忠越线者没有竞标资格（2026-09-16 裁定）：与申领、论功行赏同一门槛——
            // 争到手也是次日被褫夺，白白掏一笔钱。这里直接不弹框，并说明原因。
            if (StateManager.IsDisloyalToClaim(state, playerClan))
            {
                float disloyalty = StateManager.GetDisloyalty(state, playerClan);
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家竞标「{auction.SettlementName}」被拒：不忠 {disloyalty:0.0}"
                    + $" ≥ {StateManager.DisloyaltyFiefThreshold:0.0}，已失竞标资格");
                InformationManager.DisplayMessage(new InformationMessage(
                    Localizer.Get("fief_notify_bid_blocked_disloyal", disloyalty.ToString("0.0"))));
                return;
            }

            int wealth = playerClan.Gold;

            // —— 通用界面的**数字键盘模式**（第二套组件）——
            // **2026-09-29 转正（统一）**：分封角逐**一律是密封一轮**（原"必须压过当前最高价"的旧制已删）
            // ⇒ 出价不必高于他人，默认值＝"一成家底"，玩家可自行上调或下调；报多少只在开价时才见分晓。
            // **2026-09-30（用户报 bug）**：原来 `minBid = 1` ⇒ 数字键盘**永远删不到 0**，
            // 编辑过程中被钳回下限，表现为"首位卡着一个 1、没法自由改价"。
            // ⇒ 下限放开到 **0**，并把 **0 解释为"放弃出价"**（与"取消"同义：不落库、不代玩家出价）。
            int minBid = 0;
            int initialBid = Math.Max(1, (int)(wealth * FiefAuctionEngine.BidWealthRatio));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("fief_auction_bid_title"),
                HeadLine = Localizer.Get("fief_auction_bid_head",
                    auction.SettlementName, auction.BasePrice, auction.CurrentBid,
                    ClanName(auction.CurrentBidderClanId), wealth)
                    + "\n" + FiefClaimLedger.PendingLine(state, auction.SettlementId)
                    + "\n" + FiefClaimLedger.DividendLine(),
                SubLine = Localizer.Get("fief_auction_bid_sub", auction.CurrentBid),
                FootNote = Localizer.Get("fief_auction_bid_foot"),
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("fief_auction_bid_confirm"),
                CancelLabel = Localizer.Get("fief_auction_bid_cancel"),
                LogTag = "[分封]",
                NumberInput = new M2NumberInputSpec
                {
                    Min = minBid,
                    Max = 99999999,
                    Initial = initialBid,
                    UnitLabel = Localizer.Get("unit_denars"),
                    StepSmall = 100,
                    StepLarge = 1000,
                    Preview = v =>
                    {
                        int gap = v - wealth;
                        return gap <= 0
                            ? Localizer.Get("fief_auction_preview_ok", v)
                            : Localizer.Get("fief_auction_preview_loan", v, gap,
                                FiefAuctionEngine.LoanInterestRate.ToString("P0"),
                                FiefAuctionEngine.LoanTermDays);
                    },
                    OnConfirm = v =>
                    {
                        // **2026-09-30**：0 ＝ **放弃出价**（与"取消"同义）——不落库、不代玩家出价；
                        // 这条同时让"下限 0"有意义（否则 0 会作为一次 0 元出价被记进角逐，白占一个名额）。
                        if (v <= 0)
                        {
                            RoundtableDiagnostics.Log(
                                $"[分封] 玩家对「{auction.SettlementName}」填 0 ⇒ 视为**放弃本次竞标**（不落库）");
                            return;
                        }
                        if (FiefAuctionEngine.CanAfford(playerClan, v))
                        {
                            PlacePlayerBid(auction, playerClan, v);
                            InformationManager.DisplayMessage(new InformationMessage(
                                Localizer.Get("fief_auction_bid_done", auction.SettlementName, v)));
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

        /// <summary>军功贷款申请：补上出价与自有财富的差额。</summary>
        public static void ShowLoanApplication(
            Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan playerClan, int targetBid)
        {
            int gap = targetBid - playerClan.Gold;
            if (gap <= 0) { PlacePlayerBid(auction, playerClan, targetBid); return; }

            int loanDays = FiefAuctionEngine.LoanTermDays;
            string rate = FiefAuctionEngine.LoanInterestRate.ToString("P0");
            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("fief_auction_loan_title"),
                HeadLine = Localizer.Get("fief_auction_loan_head", targetBid, gap),
                SubLine = Localizer.Get("fief_auction_loan_sub", rate, loanDays),
                FootNote = Localizer.Get("fief_auction_loan_foot"),
                Items = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem("ok", Localizer.Get("fief_auction_loan_apply"),
                        Localizer.Get("fief_auction_loan_hint", gap), true, null,
                        Localizer.Get("fief_auction_loan_detail", gap, rate, loanDays)),
                },
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("fief_auction_loan_confirm"),
                CancelLabel = Localizer.Get("fief_auction_loan_cancel"),
                LogTag = "[分封]",
                OnConfirm = ids =>
                {
                    if (FiefAuctionEngine.ApplyFiefLoan(state, playerClan, auction, gap))
                        PlacePlayerBid(auction, playerClan, targetBid);
                },
                OnCancel = () => { },
            });
            return;
        }

        /// <summary>
        /// 玩家出价落库（**2026-09-29 转正（统一）**）：一律走**密封制**
        /// （<c>PlaceSealedBid</c>，不校验高低）——原"必须压过当前最高价"的旧制 <c>PlaceBid</c> 已删。
        /// </summary>
        private static void PlacePlayerBid(FiefAuctionState auction, Clan clan, int amount)
        {
            FiefAuctionEngine.PlaceSealedBid(auction, clan, amount, false);
        }

        private static string ClanName(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return Localizer.Get("fief_auction_no_bid");
            var c = Clan.All.FirstOrDefault(x => x.StringId == clanId);
            return c != null ? c.Name.ToString() : clanId;
        }
    }
}