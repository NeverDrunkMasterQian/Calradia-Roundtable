using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 玩家君主的分封圆桌（2026-09-08 重构）：城池攻下后先收归王室，
    /// 第 3 天由玩家拍板——免费分给某个封臣（论功行赏）、挂出去拍卖、还是自己留下。
    ///
    /// 与 FiefAuctionUI 同样采用"挂起到下一帧再弹"：每日 tick 的回调里直接弹新框，
    /// 会被紧接着的"关闭旧框"动作一并关掉（项目既有教训，见 RoundtableUI）。
    /// 玩家不选（点"稍后决定"）则次日再问一次，绝不代玩家决策。
    /// </summary>
    public static class FiefGrantUI
    {
        private static Action _pending;

        /// <summary>由 `RoundtableSubModule.OnApplicationTick` 每帧驱动（不受游戏暂停影响）。</summary>
        public static void ProcessPending()
        {
            var pending = _pending;
            if (pending == null) return;
            _pending = null;
            try { pending(); }
            catch { /* 弹窗失败最多是没有分封界面，不能拖垮游戏 */ }
        }

        /// <summary>请求弹出分封决策界面（实际在下一帧弹出）。</summary>
        public static void TryShow(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _pending = () => ShowGrantMenu(kingdom, state, auction);

        private static void ShowGrantMenu(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            var options = new List<InquiryElement>();

            options.Add(new InquiryElement(FiefGrantMode.KeepByRuler,
                Localizer.Get("fief_grant_keep"), null, true,
                "城池留在统治家族名下；封臣日后可提出申领，由你定夺批不批。"));

            options.Add(new InquiryElement(FiefGrantMode.Auction,
                Localizer.Get("fief_grant_auction"), null, true,
                $"由封臣以第纳尔竞标，{FiefAuctionEngine.AuctionDurationDays} 天后价高者得"
                + $"（评估价 {auction.BasePrice}）。"));

            foreach (var clan in CandidateClans(kingdom, auction))
            {
                bool isTop = clan.StringId == auction.TopContributorClanId;
                int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
                string hint = (isTop ? "战功第一 · " : "")
                              + $"影响力 {clan.Influence:F0}、封地 {fiefs} 处";
                options.Add(new InquiryElement(clan,
                    Localizer.Get("fief_grant_to", clan.Name.ToString()), null, true, hint));
            }

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_grant_title"),
                Localizer.Get("fief_grant_desc", auction.SettlementName, auction.BasePrice),
                options,
                true,   // 允许"稍后决定"
                1,      // 至少选一项
                1,      // 单选
                Localizer.Get("fief_grant_confirm"),
                Localizer.Get("fief_grant_later"),
                (List<InquiryElement> sel) => OnChosen(kingdom, state, auction, sel),
                (List<InquiryElement> sel) => { /* 稍后决定：不改状态，明日再问 */ },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        private static void OnChosen(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0) return;

            // 选项标识有两类：处置方式枚举（留下 / 拍卖），或直接指定受封家族
            if (selected[0].Identifier is FiefGrantMode mode)
                FiefAuctionEngine.ApplyGrantMode(kingdom, state, auction, mode, null);
            else if (selected[0].Identifier is Clan clan)
                FiefAuctionEngine.ApplyGrantMode(kingdom, state, auction, FiefGrantMode.FreeGrant, clan);
        }

        /// <summary>受封候选：战功排名靠前者优先，再按影响力补齐，最多 8 个（避免问询框过长）。</summary>
        private static List<Clan> CandidateClans(Kingdom kingdom, FiefAuctionState auction)
        {
            var ruler = kingdom?.RulingClan;
            var top = auction.TopContributors ?? new List<string>();

            return kingdom.Clans
                .Where(c => c?.Leader != null && c != ruler)
                .OrderBy(c =>
                {
                    int idx = top.IndexOf(c.StringId);
                    return idx >= 0 ? idx : 99;   // 战功前五按名次在前，其余排后
                })
                .ThenByDescending(c => c.Influence)
                .Take(8)
                .ToList();
        }
    }
}
