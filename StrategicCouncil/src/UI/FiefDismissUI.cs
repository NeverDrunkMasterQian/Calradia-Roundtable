using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;
using TaleWorlds.CampaignSystem.Settlements;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **劝退屏**（**2026-10-03 第 7 批 UI 侧** · 案二 §七 记账事件②"应邀退出"）。
    ///
    /// 定位：角逐桌上"**请对手让路**"这条动作 —— 与 AI 的桌下让位（`ResolveBackroomV2` 里的私盟让位／收买）
    /// **同源同规则**，只是这次由**玩家**主动发起。
    ///
    /// 跳转（用户"三跳以内"愿景）：角逐屏（1）→ **本屏**（2）→ 确认（3）✅
    ///
    /// 同意判据（**全部复用既有常量与字段，不自创数字**）：
    /// · **同派** 或 **关系 ≥ `FiefAuctionEngine` 既有 `YieldRelation`(30)** ⇒ 免费答应（人情账 +1）；
    /// · 否则若玩家影响力 **≥ 该家既有 `BuyoutPrice`** ⇒ 花这笔影响力买他退出（**付费不记人情**，钱账两清）；
    /// · 都不满足 ⇒ 婉拒（留痕，不改状态）。
    ///
    /// 记账：走 `RoundtableEngine.NoteYield` —— 让位者**本就欠** ⇒ 抵一笔（清账）；否则 ⇒ 记 +1。
    /// 复用纪律（指北扩散期）：**不新造 prefab、不引入新色/新按钮**，只装配一次 `M2ChoiceRequest`；
    /// 文案走 `Localizer.Pick(zh, en)`（**零新增键**，与既有数据型文案同一做法）。
    /// </summary>
    public static class FiefDismissUI
    {
        /// <summary>与 `FiefAuctionEngine` 的让位关系门槛**同一数字**（那里是 `private const int YieldRelation = 30`）。</summary>
        private const int FreeYieldRelation = 30;

        /// <summary>穷地门槛（案二 §七"城池估值 vs 自身出价"的估值项）：低于它 ⇒ 讲人情就能让。</summary>
        private const int CheapFiefValue = 4000;

        /// <summary>让位价的估值放大上限（倍）：好地不白拿。</summary>
        private const float MaxYieldPriceRatio = 2f;

        /// <summary>城池估值 ＝ 该定居点繁荣度（取不到 ⇒ 0，按穷地处理）。</summary>
        private static int EstimateFiefValue(FiefAuctionState auction)
        {
            try
            {
                var s = Settlement.All?.FirstOrDefault(x => x != null && x.Name?.ToString() == auction?.SettlementName);
                return (int)(s?.Town?.Prosperity ?? 0f);
            }
            catch { return 0; }
        }

        /// <summary>自己的出价 × 估值放大（估值越高越贵，封顶 `MaxYieldPriceRatio` 倍）。</summary>
        private static int YieldPrice(int ownBid, int fiefValue)
        {
            float ratio = 1f + Math.Min(1f, fiefValue / 10000f);
            return (int)Math.Round(Math.Max(0, ownBid) * Math.Min(MaxYieldPriceRatio, ratio));
        }

        /// <summary>
        /// **让位判定的单一口径**（案二 §七 · 2026-10-03 补齐）：**账值 ＋ 关系 ＋ 城池估值 vs 自身出价**。
        /// · 账值：他本就欠你（`FavorLedger.FavorBetween`）⇒ 这一让是**还账**，免费；
        /// · 私盟／同派：盟约与集团内部讲交情，免费；
        /// · 关系 ＋ 估值：**穷地**（≤ `CheapFiefValue`）讲人情就能让，**好地**得谈钱；
        /// · 出价：`YieldPrice` 按估值放大 ⇒ **地越好越不该白拿**。
        /// 三处调用点（展示 / 列表 / 执行）共用它 ⇒ **界面说的和落地的永远是同一句话**。
        /// </summary>
        private static bool WouldYield(KingdomState state, Clan me, Clan clan, FiefAuctionState auction,
            int ownBid, out int price, out string why)
        {
            int rel = me.GetRelationWithClan(clan);
            int owed = FavorLedger.FavorBetween(state.PactFavors, me.StringId, clan.StringId, RoundtableEngine.CurrentDay);
            int fiefValue = EstimateFiefValue(auction);
            bool free = RoundtableEngine.SameFaction(state, me, clan)
                        || RoundtableEngine.HasPactOfKind(state, me, clan, PactKinds.Economic)
                        || owed > 0
                        || (rel >= FreeYieldRelation && fiefValue <= CheapFiefValue);
            price = YieldPrice(ownBid, fiefValue);
            why = owed > 0 ? $"他欠你人情 {owed}"
                : RoundtableEngine.HasPactOfKind(state, me, clan, PactKinds.Economic) ? "有私盟"
                : RoundtableEngine.SameFaction(state, me, clan) ? "同派"
                : free ? $"关系 {rel} ＋ 穷地（估值 {fiefValue}）"
                : $"估值 {fiefValue}（好地须谈钱）";
            return free;
        }

        public static void Show(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            var me = Clan.PlayerClan;
            if (kingdom == null || state == null || auction?.Contestants == null || me == null) return;

            var items = new List<M2ChoiceItem>();
            foreach (var c in auction.Contestants.Where(x => x != null && !x.Withdrawn))
            {
                var clan = FindClan(kingdom, c.ClanId);
                if (clan == null || clan == me || clan.Leader == null) continue;

                int rel = me.GetRelationWithClan(clan);
                // 判据见 `WouldYield`（账值／私盟／同派／关系＋估值／出价）—— 三处共用一份口径
                bool free = WouldYield(state, me, clan, auction, (int)c.BuyoutPrice, out int price, out string why);

                items.Add(new M2ChoiceItem(
                    "dismiss:" + c.ClanId,
                    Localizer.Pick(clan.Name + " · 劝他退出", clan.Name + " · Ask to stand down"),
                    free
                         ? Localizer.Pick($"{why} ⇒ 会答应（免费，记人情 +1）", $"{why} - will accept (favour +1)")
                         : Localizer.Pick($"需影响力 {price} 买他退出（{why}；付费不记人情）", $"Costs {price} influence ({why}; no favour)"),
                    true, null,
                    Localizer.Pick("他让出参选资格 ⇒ 你少一个对手；若他本就欠你人情，这一让**抵一笔账**。",
                                   "He steps aside: one rival less. If he already owed you a favour, this settles it.")));
            }

            if (items.Count == 0)
            {
                RoundtableDiagnostics.LogError("[劝退] 本场角逐没有可劝的对手（要么已全退，要么只有你自己）");
                return;
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("劝退", "Ask to stand down"),
                HeadLine = Localizer.Pick("角逐桌上，请一位对手让路 —— 让位者得一次人情账（或抵掉他欠你的那笔）。",
                                          "Ask a rival to step aside. He earns a favour - or repays one he owes you."),
                FootNote = Localizer.Pick("选中一行查看他的条件；ESC 或次按钮＝不劝退。",
                                          "Pick a row to see his terms. ESC / cancel = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("就这样办", "Do it"),
                LogTag = "[劝退]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    Apply(kingdom, state, auction, ids[0]);
                },
                OnCancel = () => { },
            });
        }

        /// <summary>落一行动作：`dismiss:<clanId>`。免费档 ⇒ 直接让位；付费档 ⇒ 扣影响力；付不起 ⇒ 婉拒留痕。</summary>
        private static void Apply(Kingdom kingdom, KingdomState state, FiefAuctionState auction, string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("dismiss:")) return;

            string clanId = id.Substring("dismiss:".Length);
            var clan = FindClan(kingdom, clanId);
            var me = Clan.PlayerClan;
            var c = auction.Contestants.FirstOrDefault(x => x != null && x.ClanId == clanId && !x.Withdrawn);
            if (clan == null || me == null || c == null) return;

                int rel = me.GetRelationWithClan(clan);
                // 判据见 `WouldYield`（账值／私盟／同派／关系＋估值／出价）—— 三处共用一份口径
                bool free = WouldYield(state, me, clan, auction, (int)c.BuyoutPrice, out int price, out string why);

            if (!free)
            {
                if (me.Influence < price)
                {
                    RoundtableDiagnostics.LogError(
                        $"[劝退] 影响力不足：劝 {clan.Name} 需 {price}，现有 {(int)me.Influence} ⇒ 婉拒（未扣费、未改状态）");
                    return;
                }
                me.Influence -= price;
            }

            c.Withdrawn = true;
            c.WithdrawReason = free
                ? Localizer.Pick("应你所请（同派/旧交）", "Stood down on your word (faction / old ties)")
                : Localizer.Pick("收了你的影响力退让", "Stood down for influence");

            // 人情账：让位者本就欠 ⇒ 抵一笔；否则 ⇒ 他记 +1（复用第 7 批引擎侧的 NoteYield）
            RoundtableEngine.NoteYield(state, me, c);

            RoundtableDiagnostics.LogError(
                $"[劝退] {me.Name} 劝退 {clan.Name}（关系 {rel}／{why}，{(free ? "免费档：同派/关系够" : $"付费档：影响力 -{price}")}）"
                + $"⇒ 该家退出本次角逐；人情账见 [人情账] 行");
        }

        /// <summary>角逐屏入口项（每个可劝对手一行；前缀 dismiss:）—— 内嵌进角逐列表 ⇒ 三跳完成。</summary>
        public static List<M2ChoiceItem> BuildItems(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            var items = new List<M2ChoiceItem>();
            var me = Clan.PlayerClan;
            if (kingdom == null || state == null || auction?.Contestants == null || me == null) return items;
            foreach (var c in auction.Contestants.Where(x => x != null && !x.Withdrawn))
            {
                var clan = FindClan(kingdom, c.ClanId);
                if (clan == null || clan == me || clan.Leader == null) continue;
                int rel = me.GetRelationWithClan(clan);
                // 判据见 `WouldYield`（账值／私盟／同派／关系＋估值／出价）—— 三处共用一份口径
                bool free = WouldYield(state, me, clan, auction, (int)c.BuyoutPrice, out int price, out string why);
                items.Add(new M2ChoiceItem("dismiss:" + c.ClanId,
                    Localizer.Pick("劝退 " + clan.Name, "Ask " + clan.Name + " to stand down"),
                     free
                         ? Localizer.Pick($"{why} ⇒ 会答应（免费，记人情 +1）", $"{why} - will accept (favour +1)")
                         : Localizer.Pick($"需影响力 {price} 买他退出（{why}；付费不记人情）", $"Costs {price} influence ({why}; no favour)"),
                    true, null,
                    Localizer.Pick("勾选并按确认 ⇒ 他让出参选资格；若他本就欠你人情则抵一笔。", "Tick and confirm: he stands down; settles a favour if he owed one.")));
            }
            return items;
        }

        /// <summary>落一行动作（供角逐屏 OnConfirm 分流）；返回是否已处理。</summary>
        public static bool ApplyOne(Kingdom kingdom, KingdomState state, FiefAuctionState auction, string clanId)
        {
            var me = Clan.PlayerClan;
            var clan = FindClan(kingdom, clanId);
            var c = auction?.Contestants?.FirstOrDefault(x => x != null && x.ClanId == clanId && !x.Withdrawn);
            if (me == null || clan == null || c == null) return false;
                int rel = me.GetRelationWithClan(clan);
                // 判据见 `WouldYield`（账值／私盟／同派／关系＋估值／出价）—— 三处共用一份口径
                bool free = WouldYield(state, me, clan, auction, (int)c.BuyoutPrice, out int price, out string why);
            if (!free)
            {
                if (me.Influence < price) { RoundtableDiagnostics.LogError($"[劝退] 影响力不足：劝 {clan.Name} 需 {price}，现有 {(int)me.Influence} ⇒ 婉拒"); return false; }
                me.Influence -= price;
            }
            c.Withdrawn = true;
            c.WithdrawReason = free ? Localizer.Pick("应你所请（同派/旧交）", "Stood down on your word") : Localizer.Pick("收了你的影响力退让", "Stood down for influence");
            RoundtableEngine.NoteYield(state, me, c);
            RoundtableDiagnostics.LogError($"[劝退] {me.Name} 劝退 {clan.Name}（关系 {rel}／{why}，{(free ? "免费档" : $"付费 -{price}")}）⇒ 该家退出本次角逐");
            return true;
        }

        private static Clan FindClan(Kingdom kingdom, string clanId)
        {
            if (kingdom == null || string.IsNullOrEmpty(clanId)) return null;
            return kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == clanId);
        }
    }
}
