using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 玩家君主的分封圆桌（2026-09-08 重构）：城池攻下后先收归王室，
    /// 第 3 天由玩家拍板——免费分给某个封臣（论功行赏）、挂出去拍卖、还是自己留下。
    ///
    /// 与 FiefAuctionUI 同样采用"挂起到下一帧再弹"：每日 tick 的回调里直接弹新框，
    /// 会被紧接着的"关闭旧框"动作一并关掉（项目既有教训，见 RoundtableUI）。
    /// 玩家不选（点"稍后决定"）则次日再问一次，绝不代玩家决策。
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：展示层换成自绘 <see cref="M2ChoiceScreen"/>。
    /// 自绘路径下"留下 / 拍卖 / 分给某家族"三种选择用**字符串标识**承载
    /// （`keep` / `auction` / `clan:<StringId>`），引擎调用与候选排序一字未改；
    /// 原生路径保留作兜底（MCM「新版自绘界面」关闭即回退）。
    /// </summary>
    public static class FiefGrantUI
    {
        /// <summary>自绘路径的标识：留在王室 / 挂拍卖 / 分给某家族（后者带前缀）。</summary>
        private const string IdKeep = "keep";
        private const string IdAuction = "auction";
        private const string ClanPrefix = "clan:";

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
            if (M2Ui.Enabled)
            {
                var items = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem(IdKeep, Localizer.Get("fief_grant_keep"),
                        Localizer.Get("fief_grant_keep_hint"), true, null,
                        Localizer.Get("fief_grant_keep_detail")),
                    new M2ChoiceItem(IdAuction, Localizer.Get("fief_grant_auction"),
                        string.Format(Localizer.Get("fief_grant_auction_hint"),
                            FiefAuctionEngine.AuctionDurationDays), true, null,
                        string.Format(Localizer.Get("fief_grant_auction_detail"),
                            FiefAuctionEngine.AuctionDurationDays, auction.BasePrice)),
                };

                foreach (var clan in CandidateClans(kingdom, auction))
                {
                    bool isTop = clan.StringId == auction.TopContributorClanId;
                    int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
                    string topMark = isTop ? Localizer.Get("fief_grant_top_mark") : "";
                    items.Add(new M2ChoiceItem(ClanPrefix + clan.StringId,
                        Localizer.Get("fief_grant_to", clan.Name.ToString()),
                        topMark + string.Format(Localizer.Get("fief_grant_clan_hint"), clan.Influence),
                        true, null,
                        topMark + string.Format(Localizer.Get("fief_grant_clan_detail"),
                            clan.Influence, fiefs)));
                }

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("fief_grant_title"),
                    HeadLine = Localizer.Get("fief_grant_desc", auction.SettlementName, auction.BasePrice),
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("fief_grant_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("fief_grant_confirm"),
                    CancelLabel = Localizer.Get("fief_grant_later"),
                    LogTag = "[分封]",
                    OnConfirm = ids => OnChosen(kingdom, state, auction, ids[0]),
                    OnCancel = () => { /* 稍后决定：不改状态，明日再问 */ },
                });
                return;
            }

            var options = new List<InquiryElement>();

            options.Add(new InquiryElement(FiefGrantMode.KeepByRuler,
                Localizer.Get("fief_grant_keep"), null, true,
                Localizer.Get("fief_grant_keep_detail")));

            options.Add(new InquiryElement(FiefGrantMode.Auction,
                Localizer.Get("fief_grant_auction"), null, true,
                string.Format(Localizer.Get("fief_grant_auction_detail"),
                    FiefAuctionEngine.AuctionDurationDays, auction.BasePrice)));

            foreach (var clan in CandidateClans(kingdom, auction))
            {
                bool isTop = clan.StringId == auction.TopContributorClanId;
                int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
                string hint = (isTop ? Localizer.Get("fief_grant_top_mark") : "")
                              + string.Format(Localizer.Get("fief_grant_clan_short"),
                                  clan.Influence, fiefs);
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
                (List<InquiryElement> sel) =>
                {
                    if (sel == null || sel.Count == 0) return;
                    var id = sel[0].Identifier;
                    OnChosen(kingdom, state, auction,
                        id is Clan clan ? ClanPrefix + clan.StringId : id as string);
                },
                (List<InquiryElement> sel) => { /* 稍后决定：不改状态，明日再问 */ },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>落定选择：三种标识 —— `keep` / `auction` / `clan:&lt;StringId&gt;`。</summary>
        private static void OnChosen(Kingdom kingdom, KingdomState state, FiefAuctionState auction, string id)
        {
            if (string.IsNullOrEmpty(id)) return;

            if (id == IdKeep)
            {
                FiefAuctionEngine.ApplyGrantMode(kingdom, state, auction, FiefGrantMode.KeepByRuler, null);
                return;
            }

            if (id == IdAuction)
            {
                FiefAuctionEngine.ApplyGrantMode(kingdom, state, auction, FiefGrantMode.Auction, null);
                return;
            }

            if (id.StartsWith(ClanPrefix, StringComparison.Ordinal))
            {
                var clan = Clan.All.FirstOrDefault(c => c.StringId == id.Substring(ClanPrefix.Length));
                if (clan == null)
                {
                    RoundtableDiagnostics.LogError($"[分封] 受封家族不存在：{id}");
                    return;
                }
                FiefAuctionEngine.ApplyGrantMode(kingdom, state, auction, FiefGrantMode.FreeGrant, clan);
                return;
            }

            RoundtableDiagnostics.LogError($"[分封] 无法识别的分封选项：{id}");
        }

        /// <summary>受封候选：战功排名靠前者优先，再按影响力补齐，最多 8 个（避免列表过长）。</summary>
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
