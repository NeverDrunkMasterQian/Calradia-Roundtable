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
    /// </summary>
    public static class RoundtableConstants
    {
        /// <summary>MOD 显示名。用于 MCM 设置组名与 Harmony 补丁的数值来源说明（界面文案仍走 Localizer）。</summary>
        public const string ModName = "卡拉迪亚圆桌会议";

        /// <summary>
        /// 调试日志文件名。刻意保留旧名 council_debug.log：
        /// 更名只改 MOD 显示名与程序集，不改玩家已知的日志路径，避免老玩家按旧路径找不到日志。
        /// </summary>
        public const string LogFileName = "council_debug.log";
        public const string ObserveLogFileName = "council_observe.log";
    }
}
