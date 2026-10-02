using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **AI 主动退出的"请求—确认"流**（案二《私盟与派系玩法补全》§七 · **2026-10-03 补齐**）。
    ///
    /// 场景：角逐桌上，对方（荣誉型、与你关系够好）**愿意把这处封地让给你** ——
    /// 但天下没有白拿的地：这一让会**记你一笔人情**（受益人欠让位者一次）。
    /// 花的是玩家的信用 ⇒ **红线 8：不代玩家决定** —— 弹屏问一句：接受（记债、他退出）／谢绝（继续角逐）。
    ///
    /// 弹屏走 `M2ChoiceScreen.Request`（内部排队，由每日帧处理）⇒ 在桌下结算流程中调用是安全的；
    /// 玩家点头后由 `FiefAuctionEngine.ApplyYieldAccepted` 落账（二次调用安全）。
    /// </summary>
    public static class FiefYieldAsk
    {
        public static void Ask(KingdomState state, FiefAuctionState auction, FiefContestant seller,
            Clan sellerClan, Clan buyerClan)
        {
            if (state == null || auction == null || seller == null || sellerClan == null) return;
            if (seller.Withdrawn) return;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("yes",
                    Localizer.Pick("接受让位（欠他一次）", "Accept (you will owe him one)"),
                    Localizer.Pick($"他退出「{auction.SettlementName}」角逐，机会归你｜**记人情 +1**（受益人欠让位者）",
                                   $"He stands down from {auction.SettlementName}; a favour is recorded against you"),
                    true, null,
                    Localizer.Pick("人情账 720 天窗口内可被讨还——欠多了，将来会有人拿它换你的地。",
                                   "Favours are tracked for 720 days and can be called in later.")),
                new M2ChoiceItem("no",
                    Localizer.Pick("谢绝（继续角逐）", "Decline (keep contesting)"),
                    Localizer.Pick("不留人情债，也不领这份让位", "No debt, no gift"),
                    true, null,
                    Localizer.Pick("他会继续按规则跟你争这块地。", "He keeps contesting by the normal rules.")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("有人要让位", "Someone offers to stand down"),
                HeadLine = Localizer.Pick($"{sellerClan.Name} 愿退出「{auction.SettlementName}」、把机会让给你",
                                          $"{sellerClan.Name} offers to withdraw from {auction.SettlementName} in your favour"),
                FootNote = Localizer.Pick("这是**求让**、不是白送：接受 ＝ 记你一笔人情（将来要还）。",
                                          "Not a free gift: accepting records a favour against you."),
                Items = items,
                PrimaryLabel = Localizer.Pick("决定", "Decide"),
                LogTag = "[分封·桌下]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == "yes")
                    {
                        FiefAuctionEngine.ApplyYieldAccepted(state, auction, seller, sellerClan);
                    }
                    else
                    {
                        RoundtableDiagnostics.LogError(
                            $"[分封·桌下] 你谢绝了 {sellerClan.Name} 的让位「{auction.SettlementName}」⇒ 继续角逐（不记人情）");
                    }
                },
                OnCancel = () => { },
            });
        }
    }
}
