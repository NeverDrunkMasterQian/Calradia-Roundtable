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
    /// **分封角逐 · 桌下交易组**（2026-10-02 纯搬移 · §五「顶千行类」续拆）
    ///
    /// 搬移原则（照 ClanFoundationEngine.* 先例）：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：变更案 v1.4.0 §4.4 的桌下交易（P2）—— 私盟让位 / 双向收买 / 提价，以及它们全部判据常量（让位关系、收买价比、竞争者上限、荣誉画像与收买价）。
    /// 本文件含三段原文（常量在前、判据与让位在中、交易主体在后），拼接处用分隔带标出。
    /// </summary>
    public static partial class FiefAuctionEngine
    {
        // ── 变更案 v1.4.0 §4.4：桌下交易（P2）──────────────────────────────────

        /// <summary>收买提价的最大轮数：买方首次出价被拒后，最多再提价这么多次。</summary>
        private const int MaxRaiseRounds = 2;

        /// <summary>每轮提价的倍数（§4.4 定的 1.5，逐轮相乘）。</summary>
        private const float RaiseStepRatio = 1.5f;

        /// <summary>
        /// 买方**压价开局**的比例：首次出价 ＝ 心理价位 × 该值，故必然被拒——
        /// 这正是"提价"这个自由变量的来源
        /// （§4.4 只写了"首次出价被拒时提价"，未写谁先拒、为何拒，此处取"买方开局压价"这一解）。
        /// </summary>
        private const float BribeOpenRatio = 0.5f;

        /// <summary>收买可动用的资金上限比例：可动用 ＝（资金 − 自己那笔出价）× 该值。</summary>
        private const float MaxBribeShareRatio = 0.8f;

        // ⚠️ **2026-09-29 转正（已删项）**：原「分封角逐重构」总开关 `V2Enabled`
        //   （＝`RoundtableSettings.FiefAuctionV2Enabled`）**已删** —— 分封角逐经实机验证通过 ⇒ **常开**：
        //   · MCM 的「分封角逐重构（实验）」项已移除（`RoundtableSettings` 属性 ＋ EN/CNs 两个 `crt_*` 键同步删）；
        //   · 原"每日公开出价 + 到期货款结算 + 当场落槌"的 **V1 旧状态机**（`AuctionAI.RunBidding`／
        //     `FiefAuctionEngine.PlaceBid`／`RoundtableBehavior` 里那一整段）**已整段删除**；
        //   · ⚠️ **保留**的件（V2 路径仍在用，别顺手删）：`DecideGrantMode` / `ApplyGrantMode` /
        //     `ResolveContest` / `GrantToBest` / `StartContest` / `Expedite` / `FinalizeAuction` / `GrantFree`。


        // ────────────── 以下为同一职责的后半段（原文两段拼接处）──────────────

        /// <summary>荣誉型竞争者主动让位所需的关系（与领跑者）。</summary>
        private const int YieldRelation = 30;

        /// <summary>收买价相对城池评估价的比例（狡诈型愿为钱让位）。</summary>
        private const float BuyoutPriceRatio = 0.6f;

        /// <summary>角逐者人数上限：再多会议界面就翻不完了。</summary>
        private const int MaxContestants = 5;

        /// <summary>
        /// "荣誉型"的立场画像（变更案 v1.3.0）：重名节、轻算计。
        /// 超我 0.60 / 本我 0.25 / 自我 0.15，参数顺序同 IndexWeights.Normalize：(本我, 自我, 超我)。
        /// </summary>
        private static readonly IndexWeights HonorStance = IndexWeights.Normalize(0.25f, 0.15f, 0.60f);

        /// <summary>
        /// "荣誉型"的立场画像 · **五特质版**（变更案 v1.5.0）：重名节、轻算计。
        ///
        /// 与 3 维 <see cref="HonorStance"/> 的关键区别是**把超我三支拉开了**：
        ///   荣誉 0.30 &gt; 仁慈 0.20 &gt; 慷慨 0.10。3 维版只能说一句笼统的"超我 0.60"，
        ///   于是"重名节"和"滥好人"被判成同一种人——本变更要修的正是这一点。
        /// 参数顺序同 <see cref="TraitProfile.Normalize"/>：(勇武, 算计, 荣誉, 仁慈, 慷慨)。
        /// </summary>
        private static readonly TraitProfile HonorStanceTrait =
            TraitProfile.Normalize(0.25f, 0.15f, 0.30f, 0.20f, 0.10f);

        /// <summary>该家族是否"荣誉型"：不吃收买，但会给关系好的领跑者让位。</summary>
        public static bool IsHonorable(Clan clan)
        {
            if (clan == null) return false;

            // ── 荣誉型判定（**2026-09-28 转正（统一）**）────────────────────────────
            // 原**两条**实验轨（v1.5.0 五特质画像 / v1.3.0 三维决策模块）与各自的旧路**一并删除**，
            // 只剩这一条：按**五特质**与「荣誉立场」的契合度判（高于中性线即荣誉型，中性线 1/5）。
            // ⚠️ 三维轨那条裸比较 `Super > Ego` 已不存在 ⇒ 日志里也**不再有"三维轨=…"的对照项**
            //    （对照项的存在前提是"有两条路"；路只剩一条后它只会误导）。
            var profile = RoundtableEngine.GetClanTraitProfile(clan);
            float affinity = DecisionModule.Score(
                profile.Spread(DraftGenerator.DecisionSpreadFactor), HonorStanceTrait);
            bool honorable = affinity > DecisionModule.TraitNeutralBase;

            RoundtableDiagnostics.Log(
                $"[决策·荣誉] {clan.Name}性格{profile} 契合={affinity:F4}"
                + $" → {(honorable ? "荣誉型" : "非荣誉型")}");

            return honorable;
        }

        /// <summary>
        /// 可被收买的心理价位；返回 0 表示"给多少都不让"。
        ///   · 荣誉型（超我主导）不吃收买；
        ///   · 与买方有仇时也不让——私人恩怨高于利益。
        /// </summary>
        public static int BuyoutPriceOf(Clan clan, FiefAuctionState auction, Clan buyer = null)
        {
            if (IsHonorable(clan)) return 0;
            if (buyer != null && RoundtableEngine.AreRivals(clan, buyer)) return 0;
            return (int)((auction?.BasePrice ?? 0) * BuyoutPriceRatio);
        }


        // ────────────── 以下为同一职责的后半段（原文两段拼接处）──────────────

        /// <summary>
        /// 桌下交易收口（变更案 v1.4.0 §4.4 · P2）：**双向收买 + 私盟让位 + 提价**。
        ///
        /// 与旧 <see cref="ResolveContest"/> 的差别（病灶 3 / 4 的药）：
        ///   · 排序口径由 `Weight`（影响力）换成 `BidAmount`（真金白银）——桌上出的价才是实力；
        ///   · 交易不再只由领跑者单向收买：**任一出价更高者都可向任一更低者出价**（外层＝让位者、
        ///     内层遍历所有比他高的人，故"第 3 名收买第 4 名"这类组合自然成立）；
        ///   · 新增「私盟让位」（`HasPact`）与「提价」自由变量（见 <see cref="TryBribeV2"/>）；
        ///   · **不落槌**——落槌归 Decide 段 <see cref="FinalizeAuction"/>，桌下只做交易。
        ///
        /// 幂等：进入即置 `BackroomDone`，故"每日 tick 直接跑完"与"先弹角逐会议、玩家回调"
        /// 两条路径都**恰好收口一次**。
        /// </summary>
        public static void ResolveBackroomV2(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || state == null || auction == null) return;
            if (auction.Finalized || auction.BackroomDone) return;

            auction.BackroomDone = true;

            var playerClan = Clan.PlayerClan;

            // 只在**有出价的在场上**之间交易：没出价的人根本没上桌。
            var active = (auction.Contestants ?? new List<FiefContestant>())
                .Where(c => !c.Withdrawn && c.BidAmount > 0)
                .OrderByDescending(c => c.BidAmount)
                .ToList();
            if (active.Count < 2) return;

            for (int i = 1; i < active.Count; i++)
            {
                var seller = active[i];
                if (seller.Withdrawn) continue;

                var sellerClan = FindClan(seller.ClanId);
                if (sellerClan?.Leader == null) continue;

                // 玩家由角逐会议自己取舍（§九-4：Reveal 后不给追加出价，玩家在会议里已表态）
                if (sellerClan.StringId == playerClan?.StringId) continue;

                for (int j = 0; j < i; j++)
                {
                    var buyer = active[j];
                    if (buyer.Withdrawn) continue;

                    var buyerClan = FindClan(buyer.ClanId);
                    if (buyerClan?.Leader == null) continue;

                    // 玩家做买方时**绝不代他出钱**（与"不代玩家出价"同一原则）：玩家买谁，
                    // 只认角逐会议里他自己勾的那几笔（那些已在 OnConfirm 里执行过）。
                    // 少了这道守卫，引擎会替玩家掏钱买下他没点过的人——花的是玩家的钱。
                    if (buyerClan.StringId == playerClan?.StringId) continue;

                    // 命中即短路：同一个让位者只可能被"一家"买走
                    if (TryYieldingV2(state, auction, buyer, buyerClan, seller, sellerClan)) break;
                }
            }
        }

        /// <summary>
        /// 让某一对（买方出价更高）成交。规则表见 §4.4，按序短路：
        ///   同派系 → 免费让位｜私盟 → 免费让位｜死对头 → 不让｜荣誉型且关系够好 → 人情让位｜其余 → 收买。
        /// </summary>
        private static bool TryYieldingV2(KingdomState state, FiefAuctionState auction,
            FiefContestant buyer, Clan buyerClan, FiefContestant seller, Clan sellerClan)
        {
            // ① 同派系：集团利益优先于个人得失
            if (RoundtableEngine.SameFaction(state, sellerClan, buyerClan))
                return WithdrawV2(auction, seller, sellerClan,
                    Localizer.Get("fief_withdraw_same_faction", buyerClan.Name), $"与 {buyerClan.Name} 同属一派");

            // ② 私盟：一纸盟约换一次让位（§4.4 新增，修病灶 4 的私盟部分）
            if (RoundtableEngine.HasPactOfKind(state, sellerClan, buyerClan, PactKinds.Economic))
            {
                // **2026-10-06 全量审核 P2-2**：私盟让位**也要记人情** —— 案二 §七"记账事件①"写的是
                // "**桌下私盟让位** ⇒ 让位者记账"，而旧实现只置 `Withdrawn`、**漏了这一笔**（人情账因此少记一类）。
                // 与同派系／关系型让位**走同一个入口**（`NoteYield`），不另造第二套口径。
                bool withdrew = WithdrawV2(auction, seller, sellerClan,
                    Localizer.Get("fief_withdraw_pact", buyerClan.Name), $"与 {buyerClan.Name} 有私盟");
                if (withdrew) RoundtableEngine.NoteYield(state, buyerClan, seller);
                return withdrew;
            }

            // ③ 死对头：给多少钱都不让——私人恩怨高于利益
            if (RoundtableEngine.AreRivals(sellerClan, buyerClan)) return false;

            // **案二 §十（2026-10-03 补齐）**：**敌对派系不让**（机制七落地后的第三类"不让"）——
            //   与"死对头"同性质但更公共：**阵营对着干** ⇒ 不搞桌下交易（留痕，否则玩家看不出这次为什么没让成）。
            if (FactionRelations.AreHostile(RoundtableEngine.FactionOf(state, sellerClan), RoundtableEngine.FactionOf(state, buyerClan)))
            {
                RoundtableDiagnostics.Log($"[分封·桌下] {sellerClan.Name} 与 {buyerClan.Name} 分属**敌对派系** ⇒ 不让（阵营对抗盖过个人利益）");
                return false;
            }

            // **案二 §七（2026-10-03 补齐）**：**AI 主动退出的"请求—确认"流**（红线 8：不代玩家决定）——
            //   走到这里 ⇒ 对方荣誉型、关系也够 ⇒ 他会**免费让位给你**，代价是你**欠他一笔人情**。
            //   花的是玩家的信用 ⇒ **先问再办**：点头才真让（`UI/FiefYieldAsk` ⇒ `ApplyYieldAccepted`）。
            if (buyerClan == Clan.PlayerClan && IsHonorable(sellerClan)
                && sellerClan.Leader.GetRelation(buyerClan.Leader) >= YieldRelation)
            {
                UI.FiefYieldAsk.Ask(state, auction, seller, sellerClan, buyerClan);
                return true;   // 本次按"已受理"处理：让位与否等玩家答复
            }

            // ④ 荣誉型且与买方关系够好：先讲人情
            int rel = sellerClan.Leader.GetRelation(buyerClan.Leader);
            if (IsHonorable(sellerClan) && rel >= YieldRelation)
                return WithdrawV2(auction, seller, sellerClan,
                    Localizer.Get("fief_withdraw_relation", buyerClan.Name, rel),
                    $"与 {buyerClan.Name} 关系甚好（{rel}）");

            // ⑤ 其余（狡诈型）：给钱就退
            return TryBribeV2(auction, buyer, buyerClan, seller, sellerClan);
        }

        /// <summary>记一次让位并写日志（两个免费让位分支共用）。</summary>
        private static bool WithdrawV2(FiefAuctionState auction, FiefContestant c, Clan clan,
            string reason, string logWord)
        {
            c.Withdrawn = true;
            c.WithdrawReason = reason;
            RoundtableDiagnostics.Log(
                $"[分封·桌下] {clan.Name} {logWord}，退出「{auction.SettlementName}」角逐");
            return true;
        }

        /// <summary>
        /// **玩家应允"对方让位"的落点**（案二 §七 · `UI/FiefYieldAsk` 专用入口）：
        /// 让位 ＋ 人情记账（`NoteYield`：受益人欠让位者一次）。**只有玩家点头后才会走到这里**，
        /// 所以本方法不做"人品/关系"复检（那是给玩家的判断题，不是给代码的）。二次调用安全（`Withdrawn` 已是 true ⇒ 直接返回）。
        /// </summary>
        public static bool ApplyYieldAccepted(KingdomState state, FiefAuctionState auction,
            FiefContestant seller, Clan sellerClan)
        {
            if (state == null || auction == null || seller == null || sellerClan == null) return false;
            if (seller.Withdrawn) return false;

            bool ok = WithdrawV2(auction, seller, sellerClan, "玩家应允（AI 主动请求退出）", "依请求退出");
            if (ok)
            {
                RoundtableEngine.NoteYield(state, Clan.PlayerClan, seller);
                RoundtableDiagnostics.LogError(
                    $"[分封·桌下] 你应允了 {sellerClan.Name} 的让位请求 ⇒ 该家退出「{auction.SettlementName}」；记人情 +1（**你欠他一次**）");
            }
            return ok;
        }

        /// <summary>
        /// 收买（§4.4，**提价自由变量所在**）：
        ///   开局**压价**（心理价位 × <see cref="BribeOpenRatio"/>，低于心理价位 ⇒ 必被拒），
        ///   其后每轮 × <see cref="RaiseStepRatio"/>，最多提价 <see cref="MaxRaiseRounds"/> 次；
        ///   全程受买方**自己的钱包**硬约束——可动用 ＝（资金 − 自己那笔出价）× <see cref="MaxBribeShareRatio"/>，
        ///   因为出价那笔钱是要交给君主的，不能挪去收买。
        ///
        /// 逐轮写日志（验收口径 5：`offer` 递增且每次 ≤ 可动用上限，可 grep 复核）。
        /// </summary>
        private static bool TryBribeV2(FiefAuctionState auction, FiefContestant buyer, Clan buyerClan,
            FiefContestant seller, Clan sellerClan)
        {
            int ask = seller.BuyoutPrice;   // 心理价位；0 ＝ 不可收买（荣誉型已在 ④ 分流，其余是死对头）
            if (ask <= 0) return false;

            // **经济轴立场兑现（④-1）**（**2026-09-27 派系立场体系** · 开关默认关）：
            //   **功绩派**（经济轴 −1）主张"**按战功分地**"⇒ **拒绝用钱买让位**——收买等于把分地规则卖了。
            //   这是"派系立场真的会挡你的路"的第一个落点（比抽象加成更容易被玩家感知）。
            if (RoundtableEngine.IsMeritStance(sellerClan))
            {
                RoundtableDiagnostics.Log(
                    $"[分封·桌下] {buyerClan.Name} 想收买 {sellerClan.Name}（心理价位 {ask}），"
                    + "但后者属**功绩派**（按战功分地）⇒ **拒绝收买**，谈崩");
                return false;
            }

            int budget = BribeBudgetV2(buyerClan, buyer);
            if (budget <= 0) return false;

            int offer = Math.Max(1, (int)(ask * BribeOpenRatio));
            for (int round = 0; round <= MaxRaiseRounds; round++)
            {
                if (round > 0) offer = Math.Max(1, (int)(offer * RaiseStepRatio));
                if (offer > budget) offer = budget;   // 钱包硬约束：出不起就到此为止

                if (offer >= ask)
                {
                    buyerClan.Leader.ChangeHeroGold(-offer);
                    sellerClan.Leader.ChangeHeroGold(offer);
                    seller.Withdrawn = true;
                    // **2026-10-06 字段闭合批**：原先这里还写 `seller.YieldOffer = offer`（字段已删）——
                    // 让位费金额已在下一行的 `WithdrawReason` 文案里，界面要现算走 `PlayerYieldOfferV2`。
                    seller.WithdrawReason = Localizer.Get("fief_withdraw_buyout", buyerClan.Name, offer);
                    RoundtableDiagnostics.Log(
                        $"[分封·桌下] {buyerClan.Name} 提价至 {offer} 第纳尔收买 {sellerClan.Name}"
                        + $"（提价 {round} 轮，可动用上限 {budget}），后者退出「{auction.SettlementName}」角逐");
                    return true;
                }

                RoundtableDiagnostics.Log(
                    $"[分封·桌下] {buyerClan.Name} 向 {sellerClan.Name} 出价 {offer}"
                    + $"（心理价位 {ask}，可动用上限 {budget}）被拒"
                    + (round < MaxRaiseRounds ? "——提价再试" : "——谈崩，不再提价"));

                if (offer >= budget) break;   // 已顶到钱包上限，再提也无钱可付
            }
            return false;
        }

        /// <summary>
        /// 买方可动用的收买资金 ＝（家族资金 − 自己那笔出价）× <see cref="MaxBribeShareRatio"/>。
        /// 抽成独立函数是为了让"玩家侧看到的价格"与"AI 实际能出的钱"**同一口径**，
        /// 否则界面报得出的数、引擎付不出，玩家会觉得被骗。
        /// </summary>
        public static int BribeBudgetV2(Clan clan, FiefContestant buyer)
            => clan == null ? 0 : (int)Math.Max(0, (clan.Gold - (buyer?.BidAmount ?? 0)) * MaxBribeShareRatio);

        /// <summary>
        /// 玩家作为让位者时，买方（出价最高的非玩家角逐者）**经提价后愿付的最终让位费**；
        /// 0 ＝ 谈不成（对方付不出 / 玩家不可被收买 / 玩家没上桌）。
        ///
        /// 为什么给"最终价"而不是"首轮压价"：玩家侧一次勾选即成交、没有逐轮讨价还价的交互
        /// （§九-4：Reveal 后不给玩家追加出价机会），故须把引擎侧的提价过程折算成一个确定数字——
        /// 玩家看到的才是"点头就能拿到的钱"。口径与 AI 侧的 <see cref="TryBribeV2"/> 共用常量，
        /// 不会出现"界面一套、引擎另一套"。
        /// </summary>
        public static int PlayerYieldOfferV2(FiefAuctionState auction)
        {
            var playerClan = Clan.PlayerClan;
            if (auction == null || playerClan?.Leader == null) return 0;

            var mine = auction.Contestants?.FirstOrDefault(c => c.ClanId == playerClan.StringId);
            if (mine == null || mine.Withdrawn || mine.BidAmount <= 0) return 0;

            // 买方 ＝ 出价最高的在场上：桌上出的价高，才有资格在桌下买人
            var buyer = (auction.Contestants ?? new List<FiefContestant>())
                .Where(c => !c.Withdrawn && c.BidAmount > mine.BidAmount)
                .OrderByDescending(c => c.BidAmount)
                .FirstOrDefault();
            var buyerClan = buyer != null ? FindClan(buyer.ClanId) : null;
            if (buyerClan?.Leader == null) return 0;

            // 死对头：给多少钱都不让（与 AI 侧同一口径）
            if (RoundtableEngine.AreRivals(playerClan, buyerClan)) return 0;

            int ask = BuyoutPriceOf(playerClan, auction, buyerClan);
            if (ask <= 0) return 0;

            int budget = BribeBudgetV2(buyerClan, buyer);
            if (budget <= 0) return 0;

            int offer = Math.Max(1, (int)(ask * BribeOpenRatio));
            for (int round = 0; round <= MaxRaiseRounds; round++)
            {
                if (round > 0) offer = Math.Max(1, (int)(offer * RaiseStepRatio));
                if (offer > budget) offer = budget;
                if (offer >= ask) return offer;
                if (offer >= budget) return 0;
            }
            return 0;
        }

    }
}
