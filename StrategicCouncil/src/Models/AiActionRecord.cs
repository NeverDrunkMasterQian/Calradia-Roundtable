using System;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **AI 动作频控流水**（**2026-10-03 新增**，存档号段 **9**；用户点名"这个需要持久化"）。
    ///
    /// 一条 ＝ "某国的某个 AI 动作最后一次发生在哪天"（同一 (国, 动作) **只留一行**，执行时覆盖）。
    /// 覆盖的动作（键见 `Core.AiActionLedger`）：
    /// · `dowry` —— **AI 皇室嫁女**（约 2 年一次；先老后小／28 岁软线／30 岁硬线／40 岁以上不参与）；
    /// · `matchmake` —— **AI 做媒**（90 天 ≤1 次；**AI 向玩家家族求配**与它同源共用，故二者合计仍是一国 90 天 ≤1 次）。
    ///
    /// 为什么必须进存档：以前的实现是**会话级静态字典** ⇒ 读档即重置，于是"2 年一次"可以靠反复读档刷穿。
    /// 本表补上后，**读档不再重置频控**（老档读出为空 ＝ 没有记录 ⇒ 首个动作即刻可办，随后正常计时）。
    /// </summary>
    [Serializable]
    public class AiActionRecord
    {
        /// <summary>王国 Id（频控是**按国**计的）。</summary>
        public string KingdomId { get; set; }

        /// <summary>动作键：`dowry` / `matchmake`（见 `Core.AiActionLedger` 的常量）。</summary>
        public string Action { get; set; }

        /// <summary>最后一次执行日（`RoundtableEngine.CurrentDay`）。</summary>
        public int Day { get; set; }
    }
}
