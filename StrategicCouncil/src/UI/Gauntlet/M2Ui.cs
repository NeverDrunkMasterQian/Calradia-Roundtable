using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// 自绘界面（M2 系列）的总开关（2026-09-12 全套 UI 重建时新增）。
    ///
    /// 为什么要有它：本轮把原生弹窗逐个换成自绘界面，**原生实现全部保留**作兜底
    /// （M1 立项时的既定口径：`UiPort` 同一接口两份实现，全量迁移完成后再移除旧路径）。
    /// 有这道开关，实机出问题时可以在 MCM 里一键切回原生对照，**不必重新构建部署**。
    ///
    /// ⚠ 未注册 / MCM 未就绪时返回 true（自绘是默认路径）；调用处一律用本属性，不要各自读设置。
    /// </summary>
    public static class M2Ui
    {
        /// <summary>是否使用自绘界面（默认开）。</summary>
        public static bool Enabled => RoundtableSettings.Instance?.M2UiEnabled ?? true;
    }
}
