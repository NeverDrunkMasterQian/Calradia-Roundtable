using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>部队在战场上的“分属”角色（仅用于 v2 指挥层，不落盘）。</summary>
    public enum V2FrontRole
    {
        Reserve = 0,   // 后备＝守土
        Forward = 1,   // 前锋
        Main = 2       // 主力
    }

    /// <summary>家族相对敌国的静态地理层（30 天重算；不落盘枚举，DTO 里存 int）。</summary>
    public enum V2ClanLayer
    {
        Rear = 0,      // 腹地
        Near = 1,      // 附近（近似：距敌 1 个定居点量级）
        Frontier = 2   // 边境
    }

    /// <summary>
    /// **进攻战令**（规格书 §十三 原号 34；因 31 已被 `FiefClaims` 占用，整体顺延到 **35**）。
    /// 只存"发过什么令、目标是谁、何时到期"，不存 MobileParty 对象引用。
    /// </summary>
    public class OffensiveOrderState
    {
        [SaveableProperty(1)] public string ClanId { get; set; }
        [SaveableProperty(2)] public int Role { get; set; }                 // (int)V2FrontRole
        [SaveableProperty(3)] public string EnemyKingdomId { get; set; }
        [SaveableProperty(4)] public string TargetSettlementId { get; set; }
        [SaveableProperty(5)] public int IssuedDay { get; set; }
        [SaveableProperty(6)] public int ExpireDay { get; set; }
    }

    /// <summary>
    /// **家族方向/层归属快照**（规格书 §十三 原号 35 ⇒ **36**）：30 天重算一次，防每日漂移。
    /// `Layer` 存 <see cref="V2ClanLayer"/>；`Role` 存 <see cref="V2FrontRole"/>。
    /// </summary>
    public class ClanFrontAssignment
    {
        [SaveableProperty(1)] public string ClanId { get; set; }
        [SaveableProperty(2)] public string EnemyKingdomId { get; set; }
        [SaveableProperty(3)] public int Layer { get; set; }
        [SaveableProperty(4)] public int Role { get; set; }
        [SaveableProperty(5)] public string NearestFiefId { get; set; }
        [SaveableProperty(6)] public int AssignedDay { get; set; }
    }

    /// <summary>
    /// **周兵力快照**（规格书 §十三 原号 37 ⇒ **38**）：每 7 天从每日 tick 取一次；
    /// 量纲一律 `NumberOfHealthyMembers`，不用 `PowerScore`。
    /// </summary>
    public class WeeklyForceSnapshot
    {
        [SaveableProperty(1)] public string EnemyKingdomId { get; set; }
        [SaveableProperty(2)] public int OwnTroops { get; set; }
        [SaveableProperty(3)] public int EnemyTroops { get; set; }
        [SaveableProperty(4)] public int AvailableTroops { get; set; }
        [SaveableProperty(5)] public int FrontlineTroops { get; set; }
        [SaveableProperty(6)] public int DefenseLockedTroops { get; set; }
        [SaveableProperty(7)] public int SampleDay { get; set; }
    }

    /// <summary>
    /// **战线分配**（规格书 §十三 原号 38 ⇒ **39**）：敌国级主/次线与份额；一期以“敌国 = 一条战线”
    /// 的近似落地（接触面多方向留待后续批次，规格书 §6.1 也允许近似）。
    /// </summary>
    public class FrontAllocationState
    {
        [SaveableProperty(1)] public string EnemyKingdomId { get; set; }
        [SaveableProperty(2)] public bool IsMain { get; set; }
        [SaveableProperty(3)] public float Share { get; set; }
        [SaveableProperty(4)] public string TargetSettlementId { get; set; }
        [SaveableProperty(5)] public int AssignedDay { get; set; }
    }

    // ══ v2.0 二批（2026-12-01）══════════════════════════════════════════════
    // 存档：34 DefenseRelayCount / 41 KingdomBiasLedger；威胁台账与战令是运行期，读档重建。

    /// <summary>围城/守土战令（运行期，不落盘；读档后由威胁台账重建）。</summary>
    public enum DefenseOrderStatus
    {
        Accepted = 0,
        Executing = 1,
        Completed = 2,
        Failed = 3
    }

    /// <summary>
    /// **守土战令**（运行期）：一条“王国 → 家族”的守土任务单；结构与 §七 战令一致的精简版。
    /// </summary>
    public class DefenseOrder
    {
        public string SettlementId { get; set; }
        public string RequestingClanId { get; set; }
        public string ProviderClanId { get; set; }
        public string EnemyKingdomId { get; set; }
        public int IssuedDay { get; set; }
        public int ExpireDay { get; set; }
        public int Status { get; set; }
        public int RelayCount { get; set; }
        public int Layer { get; set; }
        public int Role { get; set; }
        public float Share { get; set; }
        public float Progress { get; set; }
    }

    /// <summary>
    /// **威胁台账条目**（运行期）：据点 / 围城或压境 / 起始日 / 通告状态。
    /// 不落盘；读档后由每日扫描重建（避免无意义的存档膨胀）。
    /// </summary>
    public class ThreatLedgerEntry
    {
        public string SettlementId { get; set; }
        public string EnemyKingdomId { get; set; }
        public bool IsUnderSiege { get; set; }
        public int StartDay { get; set; }
        public int LastSeenDay { get; set; }
        public bool Notified { get; set; }
    }

    /// <summary>
    /// **换家接力计数**（规格书原号 33，因 31 被占用顺延为 **34**）：
    /// 同据点防守失败/换家次数，上限 3；成功守下或围城解除后清零/移除。
    /// </summary>
    public class DefenseRelayRecord
    {
        [SaveableProperty(1)] public string SettlementId { get; set; }
        [SaveableProperty(2)] public int Count { get; set; }
        [SaveableProperty(3)] public int LastDay { get; set; }
    }

    /// <summary>
    /// **王国×王国历史账**（规格书原号 40，因 31 被占用顺延为 **41**）。
    /// 敌意 0–100；失地/被围/多面受敌/久战/背约是增量源；和约后按日衰减。
    /// `FirstWarDeclarerId` 在每日 diff 下无法可靠判定先手，**留空**（不写猜测）。
    /// </summary>
    public class KingdomBiasRecord
    {
        [SaveableProperty(1)] public string EnemyKingdomId { get; set; }
        [SaveableProperty(2)] public int WarCount { get; set; }
        [SaveableProperty(3)] public int LostFiefCount { get; set; }
        [SaveableProperty(4)] public int SiegeCount { get; set; }
        [SaveableProperty(5)] public int FirstWarDay { get; set; }
        [SaveableProperty(6)] public int LastPeaceDay { get; set; }
        [SaveableProperty(7)] public bool BrokeTreaty { get; set; }
        [SaveableProperty(8)] public float Hatred { get; set; }
        [SaveableProperty(9)] public int LastUpdateDay { get; set; }
        [SaveableProperty(10)] public string FirstWarDeclarerId { get; set; }
        [SaveableProperty(11)] public int LastLongWarDay { get; set; }
        [SaveableProperty(12)] public int LastPressureDay { get; set; }
    }

    /// <summary>
    /// **三批 · 军团长选拔与缓冲期排期**（实际号 **40**；P-LEAD/P-ARMY 已过）。
    /// 只记“选谁、哪个敌国、哪个目标、何时组建”；Army 对象本身不入档，读档后按状态重建。
    /// </summary>
    public class ArmyLeaderSelectionRecord
    {
        [SaveableProperty(1)] public string EnemyKingdomId { get; set; }
        [SaveableProperty(2)] public string LeaderClanId { get; set; }
        [SaveableProperty(3)] public string LeaderHeroId { get; set; }
        [SaveableProperty(4)] public string TargetSettlementId { get; set; }
        [SaveableProperty(5)] public int ScheduledDay { get; set; }
        [SaveableProperty(6)] public int DueDay { get; set; }
        [SaveableProperty(7)] public int Status { get; set; }          // 0=排期，1=已建，2=失败
        [SaveableProperty(8)] public int CreatedDay { get; set; }
        [SaveableProperty(9)] public string MemberClanIdsCsv { get; set; }
    }
}
