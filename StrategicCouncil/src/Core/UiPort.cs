using CalradiaRoundtable.Models;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// UI 请求端口（2026-09-11 分层整理）：**核心逻辑只说"要弹什么"，不关心谁弹、怎么弹**。
    ///
    /// 存在的理由：此前 Core 直接 `using CalradiaRoundtable.UI` 调具体弹窗类
    /// （`RoundtableUI` / `PrivyCouncilUI` / `FiefGrantUI` / `FiefContestUI` / `FiefAuctionUI` /
    /// `DefenseRequestUI`），形成**核心层依赖表现层**——这是本 MOD 唯一明确的分层违规，
    /// 也是"核心逻辑无法脱离游戏 UI 单独验证"的根因。
    ///
    /// 现在依赖方向被倒过来：**Core 只认识自己拥有的接口**，UI 层实现它，
    /// 由组装根（`RoundtableSubModule`，它本来就同时知道两侧）在启动时注入。
    ///
    /// ⚠️ 铁律：**本接口只允许出现"请求展示"语义的方法**。
    /// 若某天想在核心逻辑里"读取 UI 状态"，说明逻辑找错了家——
    /// 应改为由 UI 把结果写回 `KingdomState`，核心再读状态。
    /// </summary>
    public interface IUiPort
    {
        /// <summary>出示圆桌会议主界面。</summary>
        void ShowCouncil(Kingdom kingdom, KingdomState state);

        /// <summary>登记一次御前会议，下一帧出示议事单。</summary>
        void RequestPrivyAgenda(Kingdom kingdom);

        /// <summary>
        /// 登记一次**家族会议**（家事），下一帧出示议事单（2026-09-21 · 《两级会议体系》§3.4）。
        /// 与 <see cref="RequestPrivyAgenda"/> 分开：**国事与家事是两级会议**，调用方须显式区分。
        /// </summary>
        void RequestClanMeeting(Kingdom kingdom);

        /// <summary>请求弹出分封决策界面（玩家君主：免费分封 / 拍卖 / 君主留下）。</summary>
        void RequestFiefGrant(Kingdom kingdom, KingdomState state, FiefAuctionState auction);

        /// <summary>请求弹出封臣角逐界面（玩家参与申领）。</summary>
        void RequestFiefContest(Kingdom kingdom, KingdomState state, FiefAuctionState auction);

        /// <summary>
        /// 请求玩家就**桌下交易**表态（变更案 v1.4.0 §五「新端口」）：
        /// 玩家在角逐场上时，收谁的钱、买谁退出，由玩家自己在界面里勾选确认。
        ///
        /// 与 <see cref="RequestFiefContest"/> 分开，是因为两者语义不同：后者是"展开角逐"，
        /// 本节是"桌上价格已定、只剩桌下交换"——共用一个端口会让"角逐是否已展开"无从判断，
        /// 而 V2 桌下**只做交易、不落槌**，必须能单独识别。
        /// </summary>
        void RequestFiefBackroom(Kingdom kingdom, KingdomState state, FiefAuctionState auction);

        /// <summary>通知玩家"某城开始竞标"（每场只通知一次，绝不代玩家出价）。</summary>
        void NotifyFiefAuction(Kingdom kingdom, KingdomState state, FiefAuctionState auction);

        /// <summary>把一条待玩家裁决的协防请求入队。</summary>
        void EnqueueDefenseRequest(Kingdom kingdom, KingdomState state, DefenseRequest req);
    }

    /// <summary>
    /// <see cref="IUiPort"/> 的持有者与调用入口（静态转发，调用处无需判空）。
    ///
    /// **为什么用静态属性而不是构造函数注入**：本 MOD 的引擎是**静态类**
    /// （由游戏生命周期与 Harmony 钩子决定），逐一改造为构造注入的代价远超收益。
    /// "配一个静态端口"是静态架构下最省的倒依赖做法，且**只有一处注册点**（组装根），
    /// 仍满足核心诉求：依赖方向正确、实现可整体替换。
    ///
    /// **未注册时静默忽略**：单测环境或 UI 尚未就绪时，弹窗不该拖垮引擎——
    /// 这与既有各处"UI 异常一律不得中断推演"的处理一致。
    /// </summary>
    public static class UiPort
    {
        private static IUiPort _port;

        /// <summary>由组装根（`RoundtableSubModule`）在启动时注入。</summary>
        public static void Register(IUiPort port) => _port = port;

        public static void ShowCouncil(Kingdom kingdom, KingdomState state)
            => _port?.ShowCouncil(kingdom, state);

        public static void RequestPrivyAgenda(Kingdom kingdom)
            => _port?.RequestPrivyAgenda(kingdom);

        public static void RequestClanMeeting(Kingdom kingdom)
            => _port?.RequestClanMeeting(kingdom);

        public static void RequestFiefGrant(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _port?.RequestFiefGrant(kingdom, state, auction);

        public static void RequestFiefContest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _port?.RequestFiefContest(kingdom, state, auction);

        public static void RequestFiefBackroom(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _port?.RequestFiefBackroom(kingdom, state, auction);

        public static void NotifyFiefAuction(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
            => _port?.NotifyFiefAuction(kingdom, state, auction);

        public static void EnqueueDefenseRequest(Kingdom kingdom, KingdomState state, DefenseRequest req)
            => _port?.EnqueueDefenseRequest(kingdom, state, req);
    }
}
