using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **待分封据点的持久化快照**（**2026-10-06 用户口径**："**新攻下的定居点读档后仍应记着'未分配'**"）。
    ///
    /// **它解决的病**：`ScheduleFiefDistribution`（攻下当天）会把城**硬性收归王室**，并在
    /// `KingdomState.ActiveAuctions` 里**排期**一场分封圆桌（第 `AuctionDelayDays` 天开）。
    /// 而 `ActiveAuctions` **刻意不进存档**（变更案 §7.1：它连着 `Dictionary&lt;string, FiefAuctionState&gt;`
    /// 这类容器，"丢一次进行中的竞标"远好过"读档卡死"）⇒ **读档后排期丢失 ⇒ 分封圆桌再也不会开**，
    /// 那座城于是**事实上永久归了王室**（玩家看到的就是"新攻下的城读档后自动变君主的"）。
    ///
    /// **为什么另开一个扁平快照、而不是把 `FiefAuctionState` 直接落盘**：
    /// 后者是**运行期对象**（挂着角逐者名单等运行期结构，且它的字段将来还会改）——一旦它成为存档类型，
    /// 每次改它都牵连存档契约。这里只挑**跨会话真正必要**的几项，全部是 `string`/`int`/`List&lt;string&gt;`
    /// ⇒ 容器只需 `List&lt;PendingFiefSnapshot&gt;` 一个（**零新容器类型**）✓
    ///
    /// ⚠️ **编号只追加、绝不复用**（见 `RoundtableSaveDefiner` 类注释）。
    /// ⚠️ 读档重建时**必须校验**"该据点仍存在、且仍归王室" ⇒ 否则会把**已分封**的城重新变成"待分配"
    /// （见 `RoundtableBehavior.ApplySnapshot` 的重建分支）。
    /// </summary>
    public class PendingFiefSnapshot
    {
        /// <summary>据点 StringId（读档时据此重新解析 `Settlement`；解析不到 ⇒ 整条丢弃）。</summary>
        [SaveableProperty(1)] public string SettlementId { get; set; }

        /// <summary>分封圆桌的**排期日**（＝攻下日 ＋ `AuctionDelayDays`）；读档后据此继续排期。</summary>
        [SaveableProperty(2)] public int StartDay { get; set; }

        /// <summary>评估价（年收入 × 3，攻下时算定）；只用于界面显示与起拍参考。</summary>
        [SaveableProperty(3)] public int BasePrice { get; set; }

        /// <summary>处置方式（`FiefGrantMode` 的 `int`；0 ＝ 未定）。已定方式的也要带上 —— 它可能还没结算。</summary>
        [SaveableProperty(4)] public int GrantMode { get; set; }

        /// <summary>战功第一的家族（享有优先权）；无战斗记录时为 null。</summary>
        [SaveableProperty(5)] public string TopContributorClanId { get; set; }

        /// <summary>战功前 5 名（家族 StringId 列表）—— 分封时的"论功行赏"依据，跨读档保留。</summary>
        [SaveableProperty(6)] public List<string> TopContributors { get; set; } = new List<string>();

        /// <summary>竞标结束日（＝开始 ＋ 竞标时长）；重建 auction 时要用它，故与 StartDay 一起带上。</summary>
        [SaveableProperty(7)] public int EndDay { get; set; }

        /// <summary>
        /// **处置方式是否已定**（对应运行期的 `FiefAuctionState.GrantDecided`）。
        /// ⚠️ 必须带上：否则读档重建后 `GrantDecided` 落回 false ⇒ **已拍板"拍卖/君留"的城会再被问一次**
        /// （玩家会看到"我明明定过"的重复弹窗）。
        /// </summary>
        [SaveableProperty(8)] public bool GrantDecided { get; set; }

        /// <summary>
        /// **竞标通知是否已弹过**（对应运行期的 `FiefAuctionState.PlayerNotified`；**2026-11-01**）。
        /// 不带上它 ⇒ 每次读档/进入游戏都会对每座待分封城重弹一次竞标通知（用户实测"刷频"）。
        /// 号段 **9** 只追加；旧档默认 false（最多首载补弹一次，随后落档）。
        /// </summary>
        [SaveableProperty(9)] public bool PlayerNotified { get; set; }
    }
}
