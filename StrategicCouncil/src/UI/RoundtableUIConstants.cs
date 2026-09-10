namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// UI 结构性文案常量：支持/反对前缀、游说标记等——只放**真正被多处界面复用**的格式件。
    ///
    /// 边界：具体双语文本（会随 MCM「界面语言」切换）由 <c>Core.Localizer</c> 提供；
    /// 此处只放与语言无关、但会被多个界面共用的格式件。
    ///
    /// 2026-09-11 审核修正：删除了 `TitleSeparator`/`CostPrefix`/`SubstitutePrefix`/`Arrow`/`Separator`
    /// 五个**全仓零引用**的常量——它们原标注"为 P1/P3 预留"，而 P1（用钱替代影响力）与 P3（游说）
    /// 均已完成、各自界面直接写了字面量，预留从未兑现。**预留式死常量只会让人误以为改它有效。**
    /// </summary>
    public static class RoundtableUIConstants
    {
        public const string SupportPrefix = "支持：";
        public const string OpposePrefix = "反对：";
        public const string LobbiedMark = "已游说✓";
    }
}
