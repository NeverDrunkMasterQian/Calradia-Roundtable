using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **人情经济 · 三个账本**（**2026-10-02 第 0 批地基**；两案共用的同一套下层）。
    ///
    /// 三案/两案出处：
    ///   · 案二《变更案-2026-10-02-私盟与派系玩法补全》§三：封臣↔封臣的人情账 ＋ 背盟记录；
    ///   · 案一《变更案-2026-10-02-王恩与皇室赐婚》§三：君主→封臣的君恩账。
    /// 案一 §十四 的定位原话：**PactFavorRecord（封臣↔封臣）∥ RoyalFavorRecord（君主→封臣）—— 同一个"人情经济"的上下两层**。
    ///
    /// ⚠️ **本批只落"记账结构与查询"，不落任何机制**（机制在第 1~7 批）。故本文件里的三个类型**没有任何消费点**；
    ///   它们进存档的路径见 <see cref="KingdomSocialSnapshot"/> 的 5/6/7 号段（**新增字段只追加、不复用**）。
    ///
    /// 三条已拍板口径（用户 2026-10-02）：
    ///   1. **先全透明**：账目/污点/敌对关系第一版**全局可见**（播报即可），可见度分层"之后再分层"；
    ///   2. **跟人走、不跟约走**（案二 §三）：盟约解除**不清账**（散盟散约不散债）；
    ///   3. 窗口 **720 天**（与背盟污点同窗，见 <c>Core.FavorLedger.FavorWindowDays</c>）。
    /// </summary>
    public class PactFavorRecord
    {
        /// <summary>债主（让位 / 驰援 / 应邀退出的一方）的家族 ID。</summary>
        [SaveableProperty(1)] public string CreditorClanId { get; set; }

        /// <summary>债户（受惠一方）的家族 ID。</summary>
        [SaveableProperty(2)] public string DebtorClanId { get; set; }

        /// <summary>记账日（游戏内天数，追溯与窗口用）。</summary>
        [SaveableProperty(3)] public int Day { get; set; }

        /// <summary>本笔账的份数（第一版恒 1；留成数值是为了将来能记"重恩"而不改结构）。</summary>
        [SaveableProperty(4)] public int Amount { get; set; }
    }

    /// <summary>
    /// **背盟记录**（案二 §六）：盟期中**主动撕毁**、或负账累计触发破裂时记一笔。
    ///
    /// ⚠️ 到期自然消散 / 到期不续 ⇒ **不记**（污点是"违约"的标识，不是"曾经结过盟"的标识）。
    /// 效果（门槛 +15 / 费用 ×1.5 / 荣誉主导拒签）在**第 5 批**实现，本批只落结构与窗口查询。
    /// </summary>
    public class PactBetrayalRecord
    {
        /// <summary>背盟者的家族 ID。</summary>
        [SaveableProperty(1)] public string ClanId { get; set; }

        /// <summary>背盟发生的游戏内天数（窗口 = <c>FavorLedger.FavorWindowDays</c>）。</summary>
        [SaveableProperty(2)] public int Day { get; set; }
    }

    /// <summary>
    /// **君恩账**（案一 §三）：君主对封臣家族的恩/怨净流水（**正 = 受恩，负 = 结怨**）。
    ///
    /// 记账事件在案一 §四表右列（赦免 +1 / 赏赐资金·物品 +1 / 赏赐封地 +2 / 嫁女 +2 / 做媒 +1 /
    /// 罚金·装备夺 −1 / 封地夺 −2）；消费点（支持度加权、派系表态豁免）在**第 3 批**。
    /// </summary>
    public class RoyalFavorRecord
    {
        /// <summary>受恩（或被夺）的封臣家族 ID。</summary>
        [SaveableProperty(1)] public string SubjectClanId { get; set; }

        /// <summary>账目增减（正 = 受恩，负 = 结怨）。</summary>
        [SaveableProperty(2)] public int Amount { get; set; }

        /// <summary>记账日（游戏内天数）。</summary>
        [SaveableProperty(3)] public int Day { get; set; }
    }
}
