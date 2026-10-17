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
            ApplyFiefAuctionConsequences(kingdom, state, auction, winner);

            RoundtableDiagnostics.Log(
                $"[分封] 「{auction.SettlementName}」由 {winner.Name} 以 {auction.CurrentBid} 第纳尔拍得"
                + $"（评估价 {auction.BasePrice}，战功第一：{ClanName(auction.TopContributorClanId)}）");
        }

        /// <summary>
        /// 分封结果对不忠值的影响（变更案 §2.4，2026-09-16 修订）：
        ///   ① **立功降不忠**：战功第一额外 −2（参战时的 −1 已在 <see cref="WarMeritTracker"/> 给过，合计 −3）；
        ///   ② 战功第一未获城 +3；战功第二/三未获城 +1；未参战却拍得城池 +2。
        ///
        /// **2026-09-16 两处修正（玩家反馈"死亡循环"）**：
        ///   · **失格者不再叠加"未获城"**。不忠越线者已被排除在分封候选之外（见 `IsDisloyalToClaim` 的资格收口），
        ///     此时再记一笔"战功第一却未获城"，等于"因失格而落选、又因落选而加罪"——
        ///     与被褫夺封地的 −3 恰好抵消（−3 +3 = 净 0），分数被**永久锁死在门槛上**：
        ///     每轮抄家后立刻回弹，正是玩家实测的"一周被抄一次、永不脱身"。
        ///   · **君主不记**。他把城留下本就天经地义，此前会被自己的分封规则记一笔不忠。
        /// </summary>
        public static void ApplyFiefAuctionConsequences(
            Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan winner)
        {
            if (state == null || auction == null) return;
            string winnerId = winner?.StringId;
            string rulingId = kingdom?.RulingClan?.StringId;
            var top = auction.TopContributors ?? new List<string>();

            // ① 立功降不忠：战功第一再 −2。与"是否拿到城"无关——他确实出了力，就该被记这一笔。
            if (!string.IsNullOrEmpty(auction.TopContributorClanId))
            {
                var topClan = FindClan(auction.TopContributorClanId);
                if (topClan != null)
                    StateManager.ReduceDisloyalty(state, topClan, MeritTopRelief,
                        "violation_merit_top", auction.SettlementName);
            }

            // ② 未获城的不满——只对**仍有申领资格**的家族记，君主不记（见方法注释）
            if (CountsAsResentment(state, auction.TopContributorClanId, winnerId, rulingId))
                AddDisloyalty(state, auction.TopContributorClanId, 3f, "fief_reason_top_contributor");

            foreach (var id in top.Skip(1).Take(2))
                if (CountsAsResentment(state, id, winnerId, rulingId))
                    AddDisloyalty(state, id, 1f, "fief_reason_top_three");

            if (!string.IsNullOrEmpty(winnerId) && !top.Contains(winnerId) && winnerId != rulingId)
                AddDisloyalty(state, winnerId, 2f, "fief_reason_non_participant");
        }

        /// <summary>
        /// 该家族是否会因"没分到城"而记一笔不忠。
        ///
        /// 三个否：君主（留下天经地义）、得主（本就拿到了）、**已失格者**（不忠已越线，
        /// 这轮根本没资格进候选，再记一笔等于把分数锁死在门槛上永不回落——见调用处注释）。
        /// </summary>
        private static bool CountsAsResentment(KingdomState state, string clanId, string winnerId, string rulingId)
        {
            if (string.IsNullOrEmpty(clanId)) return false;
            if (clanId == winnerId || clanId == rulingId) return false;

            var clan = FindClan(clanId);
            if (clan == null) return false;
            return !StateManager.IsDisloyalToClaim(state, clan);
        }

        /// <summary>
        /// 记一笔不忠。
        /// **入参 `reasonKey` 是 Localizer 键**（2026-09-13 批次 2c 改造）：旧版传的是写死的中文，
        /// 存进 `ViolationEntry.Description` 后语言即被固化，玩家事后切换语言会新旧不一致；
        /// 现改为传键，渲染时才按当前语言取值。
        /// </summary>
        private static void AddDisloyalty(KingdomState state, string clanId, float amount, string reasonKey)
        {
            // **2026-09-30**：实现已上移 `StateManager.AddDisloyalty`（**唯一公开入口**），本处只做委派
            // ——停战复核的"否决众议代价"也要记离心，两处必须共用一份实现（红线 3）。
            // 语义逐字等价：kind＝`violation_fief_grant`；`reasonKey` 经 `ViolationEntry.Key` 作为参数。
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
