using System;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **恩典流水**（案一《王恩与皇室赐婚》§四.3 频控所需；**2026-10-03 新增**，存档号段 **8**）。
    ///
    /// 每执行一次恩典（赦／赏／夺，含各载体）追加一条 ⇒ **冷却（180 天/对象/选项）、周限（赏金每周 ≤1）、
    /// AI 恩典频控**全部从这张表**推导**，不另存计数器（单一数据源；窗口外记录惰性清理）。
    ///
    /// 为什么不复用君恩账：君恩账记的是"**恩的分量**"（可正负、有窗口、要结算），
    /// 本表记的是"**动作发生过**"（只追加、只做频控判定）—— 两者语义不同，混用会让君恩账变脏。
    /// </summary>
    [Serializable]
    public class GraceRecord
    {
        /// <summary>
        /// ⚠️ **2026-10-06 全量审核 P0-2**：本类四个成员**原先一个都没标 `[SaveableProperty]`** ⇒
        /// 存档里只留下条数、字段全丢（`[自检]` 读回"恩典流水 N 条"但 ClanId/Kind/Day 全是空值），
        /// 于是类注释宣称的"冷却全部从这张表推导"在读档后**静默失效**。现按 1~4 补齐（老档读出为空 ⇒ 与旧行为一致）。
        /// </summary>
        [SaveableProperty(1)] public string ClanId { get; set; }

        /// <summary>选项键（见 <see cref="Core.GraceKinds"/>）：pardon / reward_gold / reward_fief / reward_item / seize_fine / seize_fief / seize_gear。</summary>
        [SaveableProperty(2)] public string Kind { get; set; }

        /// <summary>执行日（`RoundtableEngine.CurrentDay`）。</summary>
        [SaveableProperty(3)] public int Day { get; set; }

        /// <summary>金额或折算值（资金=第纳尔、物品=基价、封地/装备=0）。</summary>
        [SaveableProperty(4)] public int Amount { get; set; }
    }
}
