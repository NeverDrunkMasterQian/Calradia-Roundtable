namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 全局常量：MOD 名称与日志文件名。
    ///
    /// 单一数据源（代码规范 §六）。
    /// **2026-09-11 审核修正**：本类此前自称单一数据源却**全仓零引用**——MOD 名仍散落 5 处、
    /// 日志名另起 3 份（引擎/诊断/子模块各写一遍）。"假的单一数据源"比没有更危险：
    /// 后人会以为改这一处就够。现已真正接线（`ModName` 用于 MCM 组名与补丁说明、
    /// `LogFileName` 用于诊断与子模块），并**删掉与 `Localizer` 重复的 Slogan/英文名**
    /// ——界面展示文案的文字源统一归 `Localizer`，本类只管"程序用的标识串"。
    ///
    /// **2026-09-13 批次 2c**：`ModName` 是上述规则的**唯一例外**——它是玩家可见的显示名
    /// （Harmony 补丁说明行），按规则其文字源必须归 `Localizer`，故这里只做**转发**
    /// （`mod_name` 键），不再持有中文常量。**不要改回 const**：属性形式才能随语言开关实时取串。
    ///
    /// **2026-09-13 批次 2d**：MCM **面板标题**已不再走这里——它改由
    /// `RoundtableSettings.DisplayName` 直接解析游戏本地化键 `crt_panel_title`，
    /// 以便与面板**表内条目同为游戏语言**（详见 `RoundtableSettings` 类注释）。
    /// 因此"补丁说明行跟模组内「界面语言」开关、面板标题跟游戏语言"是**刻意为之**：
    /// 前者属于 MOD 自绘内容，后者属于游戏原生界面（方案 B）。
    /// </summary>
    public static class RoundtableConstants
    {
        /// <summary>
        /// MOD 显示名（Harmony 补丁的数值来源说明，如军费/补员明细括号里的署名）。
        /// 文案源在 `Localizer` 的 `mod_name` 键，本属性只做转发，故会随"界面语言"开关实时变化。
        /// </summary>
        public static string ModName => Localizer.Get("mod_name");

        /// <summary>
        /// 调试日志文件名。刻意保留旧名 council_debug.log：
        /// 更名只改 MOD 显示名与程序集，不改玩家已知的日志路径，避免老玩家按旧路径找不到日志。
        /// </summary>
        public const string LogFileName = "council_debug.log";
        public const string ObserveLogFileName = "council_observe.log";
    }
}
