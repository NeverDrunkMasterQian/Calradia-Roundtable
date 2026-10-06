namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **本届圆桌会议的快照**（**2026-10-06 批 1b-4：把"会期四表示"收成一个**）。
    ///
    /// 由来（为什么会有这一类）：会期原先在 <see cref="KingdomState"/> 上摊成**四个字段** ——
    /// ① `CouncilDay`（**判定用**："今天是否已开过" ＋ 各类冷却的计时起点，**进存档**）
    /// ② `CouncilYear`／③ `CouncilTerm`／④ `CouncilTermLabel`（**纯显示**：年份／第几届／会期名）。
    /// 后三个**永远一起写、一起读**（唯一赋值点＝`RoundtableEngine.TriggerCouncil`），拆成三个字段只会让
    /// "加一个显示项就改多处、还可能只改两处"。现收成这一个快照。
    ///
    /// ⚠️ **本类不落盘**（运行期状态；存档契约里那一个是 `CouncilDay`）。读档后快照为空 ⇒ 界面/日志显示
    /// "第 0 届／无会期名"，与重构前"三个字段各自取默认值"**逐字一致**（零回归）。
    ///
    /// 沿革（**勿恢复旧写法，也勿改下面这条口径**）：`CouncilTerm` 的旧注释写"**不参与任何判定**"，
    /// 但实际它是"**同日去重**"的**伴随判据**（`RoundtableEngine.Council.cs`：`CouncilDay == 今天` 且本届已存在
    /// ⇒ 本次自动原因不再重复召开）。⇒ 读档后快照为空 ⇒ **同一天**若再触发自动原因，会重开一次会议
    /// （不是静默吞掉，方向上是"宁可多开一届"）—— 该行为**与重构前一致**，本次不动它，只把口径写明。
    /// </summary>
    public class CouncilSession
    {
        /// <summary>召开第几届（进程内自增序号；仅供日志/界面显示）。</summary>
        public int Seq { get; set; }

        /// <summary>召开时的年份（存快照而非现算：跨年后现算会失真，显示"第 N 届"却配了今年的年份）。</summary>
        public int Year { get; set; }

        /// <summary>会期显示名（"战时会议"／"常设会议"／"停战复核"等，**已本地化**的串）。</summary>
        public string Label { get; set; }
    }
}
