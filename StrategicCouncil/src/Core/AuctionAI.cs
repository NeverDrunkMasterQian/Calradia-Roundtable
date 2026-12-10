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
        // ⚠️ **2026-09-29 转正（已删项）**：旧"公开出价"AI（`RunBidding` / `ConsiderBid` / `Bid`）
        //   与它们专用的两个关系常量（`FriendlyRelation` / `HostileRelation`）**整段删除** ——
        //   分封角逐经实机验证后**一律走密封制**（见下方 `RunSealedBidding`），
        //   原"各省各写各的报价、必须压过当前最高价"的旧制及其分派开关已不存在。
        //   ⚠️ 一并删掉的还有引擎侧的 `FiefAuctionEngine.PlaceBid`（旧制落库入口）。

        // ── 密封出价（各家独立报价，一轮定）─────────────────────────────────────

        /// <summary>密封一轮：每个家族各写各的报价，互不覆盖。</summary>
        public static void RunSealedBidding(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            foreach (var clan in kingdom.Clans)
            {
                if (auction.Finalized) break;
                if (clan?.Leader == null) continue;
                if (clan == kingdom.RulingClan) continue;   // 君主不下场跟自己的封臣抢城
                // **2026-10-18 用户实测**：雇佣兵**不出价** —— 他们随战事受雇，不该参与分封竞标。
                if (RoundtableEngine.IsMercenaryClan(clan)) continue;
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
            // 2026-12-11 封地曲线：达到硬上限才不参拍；软上限~硬顶之间仍可参拍（成本递增）。
            if (!FiefLimitPolicy.CanBid(clan)) return;

            // 玩家家族不代出价：只弹一次界面，报不报、报多少由玩家在界面上定
            if (clan == Clan.PlayerClan) return;

            // 2026-12-11 封地曲线：超软上限后"越囤越贵" ⇒ 有效出价按倍率折减（1.3^超出）。
            int own = (int)(clan.Gold * FiefAuctionEngine.BidWealthRatio / FiefLimitPolicy.CostMultiplier(clan));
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
