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
        // 2026-09-13：三个格式件会随 MCM「界面语言」切换，故由 const 改为转发 Localizer 的静态属性。
        // 引用处语法不变（RoundtableUIConstants.SupportPrefix）；阈值等真正与语言无关的常量仍是 const。
        public static string SupportPrefix => CalradiaRoundtable.Core.Localizer.Get("support_prefix");
        public static string OpposePrefix => CalradiaRoundtable.Core.Localizer.Get("oppose_prefix");
        public static string LobbiedMark => CalradiaRoundtable.Core.Localizer.Get("lobbied_mark");

        /// <summary>
        /// 判定某家族对某草案"支持 / 反对"的支持度分界线（0-100）。
        /// 单一数据源：可游说筛选（ShowLobby）、支持度拆解（DescribeLobbySupport）
        /// 与 M2 自绘决议选择界面（M2CouncilSelectScreen）共用同一阈值——
        /// 否则会出现"界面说他已支持、游说列表里却还能买到他"的口径漂移
        /// （M2-设计简报.md §四.3）。
        /// </summary>
        public const float SupportThreshold = 50f;

        /// <summary>支持度高于此值（但未达支持线）视为"中立"，否则视为"反对"。</summary>
        public const float NeutralStanceThreshold = 20f;

        /// <summary>界面上展示的关键领主提案数量。</summary>
        public const int SummaryProposalCount = 3;
    }
}
