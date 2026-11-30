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
}
