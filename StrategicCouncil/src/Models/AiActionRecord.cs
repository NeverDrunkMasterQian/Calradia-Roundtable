using System;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **AI 动作频控流水**（**2026-10-03 新增**，存档号段 **9**；用户点名"这个需要持久化"）。
    ///
    /// 一条 ＝ "某国的某个 AI 动作最后一次发生在哪天"（同一 (国, 动作) **只留一行**，执行时覆盖）。
    /// 覆盖的动作（键见 `Core.AiActionLedger`）：
    /// · `dowry` —— **AI 皇室嫁女**（约 2 年一次；先老后小／28 岁软线／30 岁硬线／40 岁以上不参与）；
    /// · `matchmake` —— **AI 向玩家家族求配**（90 天 ≤1 次；仍须玩家确认）。
    /// · `matchmake_vassal` —— **封臣自动做媒**（30 天 ≤1 次；与 `matchmake` **分开计频**，2026-11-01）。
    /// · `matchmake_clan_&lt;clanId&gt;` —— 单一家族的婚配冷却（180 天；防一家一个月嫁光）。
    ///
    /// 为什么必须进存档：以前的实现是**会话级静态字典** ⇒ 读档即重置，于是"2 年一次"可以靠反复读档刷穿。
    /// 本表补上后，**读档不再重置频控**（老档读出为空 ＝ 没有记录 ⇒ 首个动作即刻可办，随后正常计时）。
    /// </summary>
    [Serializable]
    public class AiActionRecord
    {
        /// <summary>
        /// ⚠️ **2026-10-06 全量审核 P0-2**：本类三个成员**原先一个都没标 `[SaveableProperty]`** ⇒
        /// 读档只回条数、`KingdomId/Action/Day` 全空 ⇒ `LastDay` 恒 -1（看起来像"从未办过"），
        /// **类注释里那句"读档不再重置频控"实际未成立**（本类存在的唯一理由落空）。现按 1~3 补齐。
        /// </summary>
        [SaveableProperty(1)] public string KingdomId { get; set; }

        /// <summary>动作键：`dowry` / `matchmake`（见 `Core.AiActionLedger` 的常量）。</summary>
        [SaveableProperty(2)] public string Action { get; set; }

        /// <summary>最后一次执行日（`RoundtableEngine.CurrentDay`）。</summary>
        [SaveableProperty(3)] public int Day { get; set; }
    }
}
