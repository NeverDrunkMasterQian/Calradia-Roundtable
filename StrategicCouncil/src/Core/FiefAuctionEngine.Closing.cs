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
    /// **分封角逐 · 贷款与收尾组**（2026-10-02 纯搬移 · §五「顶千行类」续拆）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：一场角逐的**后半段** —— 军功贷款（发放与逐日还款）、落槌与裁定收尾、收尾后的后果（怨恨计数与不忠累积）。
    /// 本文件含两段原文（贷款在前、收尾与还款在后），拼接处用分隔带标出。
    /// </summary>
    public static partial class FiefAuctionEngine
    {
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


        // ────────────── 以下为同一职责的后半段（原文两段拼接处）──────────────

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
            // **2026-10-18 用户实测（「奥曼法德堡」）**：旧存档里的 `TopContributorClanId`
            // 可能正是雇佣兵 ⇒ 这里必须过滤（第四道闸），否则读档后那座城照旧给他。
            if (winner == null)
            {
                var topClan = FindClan(auction.TopContributorClanId);
                if (topClan != null && !RoundtableEngine.IsMercenaryClan(topClan)) winner = topClan;
            }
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

            // **2026-11-01 战功待偿**：成交后按取得方式结算。
            // 有成交价 ⇒ 抽战功分红；0 元顺位授予 ⇒ 按免费分封扣关系。
            if (auction.CurrentBid > 0)
                FiefClaimLedger.SettleOnAuction(kingdom, state, settlement, winner, auction.CurrentBid);
            else
                FiefClaimLedger.SettleOnFreeGrant(kingdom, state, settlement, winner, "拍卖无人出价");

            ApplyFiefAuctionConsequences(kingdom, state, auction, winner);

            RoundtableDiagnostics.Log(
                $"[分封] 「{auction.SettlementName}」由 {winner.Name} 以 {auction.CurrentBid} 第纳尔拍得"
                + $"（评估价 {auction.BasePrice}，战功第一：{ClanName(auction.TopContributorClanId)}）");
        }

        /// <summary>
        /// 分封结果的**即时战功奖励**（**2026-11-01 重构**）：
        /// 只保留"战功第一再 −2"——这是打仗本身的回报，与"是否拿到城"无关
        /// （参战时的 −1 已在 <see cref="WarMeritTracker"/> 给过，合计 −3）。
        ///
        /// ⚠️ 旧的三条"未获城 +3 / 前三 +1 / 未参战拍得 +2"**已删除**，改由
        /// `FiefClaimLedger` 的待偿账按**取得方式**结算：
        ///   · 拍卖 ⇒ 成交价 20% 作战功分红，待偿清零，**不记不忠**；
        ///   · 免费分封 ⇒ 未获地者与君主/受封者扣关系，待偿清零，**不记不忠**；
        ///   · 君主保留满 5 年 ⇒ 按季转真实不忠（每族每季 ≤2.0）。
        ///
        /// 为什么删：旧的 +2 落在**买家**头上——买家付了钱、拿了地，反而涨不忠；
        /// 而卖地的王室不记，是单边受益。详见 `docs/design/变更案-2026-11-01-战功待偿与封地取得.md`。
        /// </summary>
        public static void ApplyFiefAuctionConsequences(
            Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan winner)
        {
            if (state == null || auction == null) return;

            // 立功降不忠：战功第一再 −2。与"是否拿到城"无关——他确实出了力，就该被记这一笔。
            if (!string.IsNullOrEmpty(auction.TopContributorClanId))
            {
                var topClan = FindClan(auction.TopContributorClanId);
                if (topClan != null)
                    StateManager.ReduceDisloyalty(state, topClan, MeritTopRelief,
                        "violation_merit_top", auction.SettlementName);
            }
        }

        /// <summary>
        /// 记一笔与分封相关的旧口径不忠（**2026-11-01 保留**）：供"申领被驳回 / 贷款逾期"等
        /// **仍属旧逻辑**的入口使用；"未获城/未参战拿城"三条已改走 `FiefClaimLedger`，不再调这里。
        /// </summary>
        private static void AddDisloyalty(KingdomState state, string clanId, float amount, string reasonKey)
        {
            StateManager.AddDisloyalty(state, clanId, amount, "violation_fief_grant",
                ViolationEntry.Key(reasonKey));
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

    }
}
