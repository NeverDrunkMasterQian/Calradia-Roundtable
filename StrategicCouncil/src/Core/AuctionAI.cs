using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 分封竞标的 AI 出价策略（变更案 §2.3 规则表）。
    ///
    /// 规则按**优先级短路**执行（命中即返回），与表格一一对应：
    ///   大贵族（≥5 城）不参拍 → 与战功第一的关系（好则让、差则抬价）→ 战功第一（钱够/不够）
    ///   → 性格（狡诈＝自我主导，出到 80% 即停；荣誉＝超我主导，等第一出价后再跟）。
    ///
    /// 全部包 try/catch：出价只是锦上添花，任一异常都不能影响每日 tick 继续跑。
    /// </summary>
    public static class AuctionAI
    {
        /// <summary>关系好于此值则主动让给战功第一。</summary>
        private const int FriendlyRelation = 20;

        /// <summary>关系差于此值则刻意抬价。</summary>
        private const int HostileRelation = -20;

        /// <summary>家族参与一轮竞标：每个家族依次考虑是否出价。</summary>
        public static void RunBidding(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            var topClan = Clan.All.FirstOrDefault(c => c.StringId == auction.TopContributorClanId);

            foreach (var clan in kingdom.Clans)
            {
                if (auction.Finalized) break;
                if (clan?.Leader == null) continue;
                // 不忠越线者不出价（2026-09-16 裁定）：与申领、论功行赏同一门槛，同一后果
                if (StateManager.IsDisloyalToClaim(state, clan)) continue;
                try { ConsiderBid(state, auction, clan, topClan); }
                catch { /* 单个家族出价失败不影响其余家族 */ }
            }
        }

        private static void ConsiderBid(KingdomState state, FiefAuctionState auction, Clan clan, Clan topClan)
        {
            int price = auction.BasePrice;
            int fiefs = clan.Fiefs?.Count() ?? 0;
            int wealth = clan.Gold;
            bool isTop = topClan != null && clan.StringId == topClan.StringId;

            // 大贵族（已有 ≥ MaxFiefsForBid 城）：不参拍
            if (fiefs >= FiefAuctionEngine.MaxFiefsForBid) return;

            // 与战功第一的关系：好则让给他，差则故意抬价
            if (!isTop && topClan?.Leader != null)
            {
                int rel = clan.Leader.GetRelation(topClan.Leader);
                if (rel > FriendlyRelation) return;
                if (rel < HostileRelation) { Bid(auction, clan, (int)(price * 1.2f)); return; }
            }

            if (isTop)
            {
                if (wealth > price * 2) { Bid(auction, clan, (int)(price * 1.5f)); return; }
                if (wealth < price)
                {
                    // 战功第一但钱不够：申请军功贷款补足到评估价，再出价
                    if (FiefAuctionEngine.ApplyFiefLoan(state, clan, auction, price - wealth))
                        Bid(auction, clan, price);
                    return;
                }
                Bid(auction, clan, (int)(price * 1.1f));
                return;
            }

            var traits = RoundtableEngine.GetClanTraitWeights(clan);

            // 狡诈（自我主导）：谨慎压价，出到评估价 80% 就停
            if (traits.Ego >= traits.Super)
            {
                Bid(auction, clan, (int)(price * 0.8f));
                return;
            }

            // 荣誉（超我主导）：尊重战功第一的优先权——第一出过价后才跟
            bool topHasBid = auction.BidHistory != null
                             && auction.BidHistory.Any(b => b.ClanId == auction.TopContributorClanId);
            if (!topHasBid) return;

            // 小贵族（城池数 < 3）且略有财力：在评估价基础上加价 10% 跟随。
            //
            // **出价必须锚定评估价，不能锚定自身财富**：此处曾写作 wealth * 0.8，
            // 结果"评估价 3000 的城被出到 375353"（125 倍），且同一家族对多座评估价不同的城
            // 出价完全一样——因为用的是同一个财富值，与这座城值多少钱毫无关系。
            // 变更案 §2.3 的出价口径一律是"评估价的 ×N"，故统一锚定 price；
            // 财富只作参与门槛（付不付得起由 Bid → CanAfford 把关）。
            if (fiefs < 3 && wealth > price * 0.5f)
                Bid(auction, clan, (int)(price * 1.1f));
        }

        private static void Bid(FiefAuctionState auction, Clan clan, int amount)
        {
            if (amount <= auction.CurrentBid) return;
            if (!FiefAuctionEngine.CanAfford(clan, amount)) return;
            FiefAuctionEngine.PlaceBid(auction, clan, amount);
        }

        // ── 变更案 v1.4.0 · 密封出价（各家独立报价，一轮定）─────────────────────
        // 与旧 RunBidding 的关系：**旧轨一行不删**，由 MCM 开关决定走哪一条
        //（分派点见 FiefAuctionEngine.TickAuctionV2 / RoundtableBehavior.TickFiefAuctionsForKingdom）。

        /// <summary>密封一轮：每个家族各写各的报价，互不覆盖。</summary>
        public static void RunSealedBidding(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            foreach (var clan in kingdom.Clans)
            {
                if (auction.Finalized) break;
                if (clan?.Leader == null) continue;
                if (clan == kingdom.RulingClan) continue;   // 君主不下场跟自己的封臣抢城
                // 不忠越线者不出价（2026-09-16 裁定）：与申领、论功行赏同一门槛，同一后果
                if (StateManager.IsDisloyalToClaim(state, clan)) continue;
                try { ConsiderSealedBid(state, auction, clan); }
                catch { /* 单家出价失败不影响其余家族 */ }
            }
        }

        /// <summary>
        /// 单家密封报价（口径 4：出价 ＝ 家族资金 × 一成，**无自由变量**）。
        ///
        /// 门槛只决定"有没有资格"，不决定出价高低：
        ///   · 自有出价 ≥ 门槛  → 直接报自有出价；
        ///   · 自有出价 &lt; 门槛 → 愿背债者（非荣誉型）申请军功贷款把差额补到门槛，出价＝门槛；
        ///                        不愿背债者（荣誉型）弃权。
        /// "愿不愿背债由性格决定"是本次给 <c>IsHonorable</c> 接的**第二个调用点**
        /// （回应变更案 v1.3.0 待办：荣誉判定此前只在收买价里被用到）。
        /// </summary>
        private static void ConsiderSealedBid(KingdomState state, FiefAuctionState auction, Clan clan)
        {
            int fiefs = clan.Fiefs?.Count() ?? 0;
            if (fiefs >= FiefAuctionEngine.MaxFiefsForBid) return;   // 大贵族不参拍

            // 玩家家族不代出价：只弹一次界面，报不报、报多少由玩家在界面上定
            if (clan == Clan.PlayerClan) return;

            int own = (int)(clan.Gold * FiefAuctionEngine.BidWealthRatio);
            int threshold = FiefAuctionEngine.BidMinGold;   // 绝对资格线；0＝不设线（判定恒成立）


            if (own >= threshold)
            {
                FiefAuctionEngine.PlaceSealedBid(auction, clan, own, false);
                return;
            }

            // 够不着门槛：重名节者不背债，认输弃权
            if (FiefAuctionEngine.IsHonorable(clan)) return;

            int gap = threshold - own;
            if (gap <= 0) { FiefAuctionEngine.PlaceSealedBid(auction, clan, own, false); return; }
            if (FiefAuctionEngine.ApplyFiefLoan(state, clan, auction, gap))
                FiefAuctionEngine.PlaceSealedBid(auction, clan, threshold, true);
        }
    }
}
