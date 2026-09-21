using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// <see cref="IUiPort"/> 的**表现层实现**：把核心层的"请求展示"转派给具体弹窗类。
    ///
    /// 这里是整个 MOD **唯一**需要知道"哪个请求归哪个窗口"的地方；
    /// 核心层因此不必认识 `RoundtableUI` / `PrivyCouncilUI` / … 任何具体类。
    /// 新增 UI 窗口时只改本文件与 `IUiPort`，核心逻辑不受波及。
    /// </summary>
    public class UiPortHost : IUiPort
    {
        public void ShowCouncil(Kingdom kingdom, KingdomState state)
            => RoundtableUI.ShowCouncil(kingdom, state);

        public void RequestPrivyAgenda(Kingdom kingdom)
            => PrivyCouncilUI.Request(kingdom);

        public void RequestClanMeeting(Kingdom kingdom)
            => ClanMeetingUI.Request(kingdom);

        public void RequestFiefGrant(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => FiefGrantUI.TryShow(kingdom, state, auction);

        public void RequestFiefContest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => FiefContestUI.TryShow(kingdom, state, auction);

        public void RequestFiefBackroom(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => FiefContestUI.TryShowBackroom(kingdom, state, auction);

        public void NotifyFiefAuction(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => FiefAuctionUI.TryNotifyPlayer(kingdom, state, auction);

        public void EnqueueDefenseRequest(Kingdom kingdom, KingdomState state, DefenseRequest req)
            => DefenseRequestUI.Enqueue(kingdom, state, req);
    }
}
