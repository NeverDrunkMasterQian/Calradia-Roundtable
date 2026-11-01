using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **战功待偿账**（**2026-11-01 用户口径**）：攻下一块城时，按攻城战功给参战家族挂一笔"待偿"，
    /// 直到这块城被分配（拍卖/免费分封）或君主保留满 5 年，才按对应方式结算。
    ///
    /// 语义：**参战家族对这块城有一份"血酬"**；它不是不忠，只是一笔尚未清偿的政治债。
    ///   · 拍卖成交 ⇒ 从成交价里抽战功分红，待偿清零（不记不忠）；
    ///   · 免费分封 ⇒ 未获地者与君主/受封者扣关系，待偿清零（不记不忠）；
    ///   · 君主保留满 5 年 ⇒ 按季转为真实不忠（每族每季 ≤2.0）。
    ///
    /// ⚠️ 只存**尚未结清**的条目：结算/作废后立即从列表移除。
    /// ⚠️ 字段号 1~6 为落盘编号，**只追加、绝不复用**。
    /// </summary>
    public class FiefClaimRecord
    {
        /// <summary>据点 StringId（同一据点重复攻下 ⇒ 旧账先作废）。</summary>
        [SaveableProperty(1)] public string SettlementId { get; set; }

        /// <summary>据点名快照（据点/家族消失后日志仍可读）。</summary>
        [SaveableProperty(2)] public string SettlementName { get; set; }

        /// <summary>参战家族 StringId。</summary>
        [SaveableProperty(3)] public string ClanId { get; set; }

        /// <summary>家族名快照（同上）。</summary>
        [SaveableProperty(4)] public string ClanName { get; set; }

        /// <summary>待偿权重（同一据点合计固定 3.0，见 `FiefClaimLedger.ClaimPoolPerFief`）。</summary>
        [SaveableProperty(5)] public float Weight { get; set; }

        /// <summary>攻下当天（5 年计时起点）。</summary>
        [SaveableProperty(6)] public int CapturedDay { get; set; }
    }

    /// <summary>
    /// **一条战功份额**（纯数据，不落盘）：`ClanId` 在该据点的待偿权重。
    /// 由 `WarMeritTracker.GetSiegeClaimShares` 产出，`FiefClaimLedger` 落成 <see cref="FiefClaimRecord"/>。
    /// </summary>
    public struct FiefClaimShare
    {
        public string ClanId;

        public float Weight;
    }
}
