using System;
using System.IO;
using System.Reflection;
using System.Text;
using TaleWorlds.Library;
using TaleWorlds.Core;          // MBInformationManager / BasicCharacterObject：强提示 toast
using TaleWorlds.Localization;  // TextObject
using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 诊断层：把 MOD 运行状态与三角指数明细写入日志，并在游戏内弹提示。
    /// 存在理由：Phase 2 的 UI 落地之前，这是唯一能确认 MOD 是否真的在运行、
    /// 以及三角指数数值是否合理的手段。
    /// TODO(Phase 5): 改由 MCM 开关控制，发布版默认关闭文件日志。
    /// </summary>
    public static class RoundtableDiagnostics
    {
        // 单一数据源：日志文件名取 RoundtableConstants，避免"改了这里那份、漏了那份"。
        private const string LogFileName = RoundtableConstants.LogFileName;
        private const string ObserveFileName = RoundtableConstants.ObserveLogFileName;

        // 日志写入是跨线程/跨帧的，加锁避免并发写冲突
        private static readonly object Sync = new object();

        private static string Dir
        {
            get
            {
                string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                return string.IsNullOrEmpty(dir) ? "." : dir;
            }
        }

        /// <summary>日志文件放在模块程序集同目录（部署后即 Modules\CalradiaRoundtable\bin\Win64_Shipping_Client\）。</summary>
        private static string LogPath => Path.Combine(Dir, LogFileName);
        private static string ObservePath => Path.Combine(Dir, ObserveFileName);

        // ══ **缓冲写**（**2026-10-06 全量审核 · 性能批 A1**）════════════════════════════
        // 原先**每行一次 `File.AppendAllText`** ＝ 每行开/关一次文件：实机 `council_debug.log`
        // 已 12.7 MB／72,618 行，读档期还会逐英雄/逐家族刷行 ⇒ 七万多次文件打开。
        // 现改**常开 StreamWriter ＋ 批量 flush**：
        //   · 攒够 `FlushEveryLines` 行、或距上次 flush 超过 `FlushEvery` ⇒ 落盘；
        //   · `LogError`／`Flush()` **立即落盘**（错误现场与收工点不能丢）；
        //   · 写入异常 ⇒ 丢句柄、下次自动重开，**绝不影响游戏**。
        private const int FlushEveryLines = 16;
        private static readonly TimeSpan FlushEvery = TimeSpan.FromSeconds(2);

        private static StreamWriter _debugWriter;
        private static StreamWriter _observeWriter;
        private static int _debugPending;
        private static int _observePending;
        private static DateTime _debugFlushedAt = DateTime.MinValue;
        private static DateTime _observeFlushedAt = DateTime.MinValue;

        private static void Append(ref StreamWriter writer, string path, string message, bool flushNow,
                                   ref int pending, ref DateTime flushedAt)
        {
            try
            {
                lock (Sync)
                {
                    if (writer == null)
                        writer = new StreamWriter(
                            new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite),
                            new UTF8Encoding(false)) { AutoFlush = false };

                    writer.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}");
                    pending++;

                    var now = DateTime.Now;
                    if (flushNow || pending >= FlushEveryLines || now - flushedAt >= FlushEvery)
                    {
                        writer.Flush();
                        pending = 0;
                        flushedAt = now;
                    }
                }
            }
            catch
            {
                // 诊断绝不能影响游戏本身：写入失败一律静默忽略；句柄丢掉，下次写时重开
                lock (Sync) { try { writer?.Dispose(); } catch { } writer = null; pending = 0; }
            }
        }

        /// <summary>把缓冲里剩下的行落盘（收工点／读档结束／退出前调用，也可随时手动调）。</summary>
        public static void Flush()
        {
            try
            {
                lock (Sync)
                {
                    _debugWriter?.Flush(); _debugPending = 0; _debugFlushedAt = DateTime.Now;
                    _observeWriter?.Flush(); _observePending = 0; _observeFlushedAt = DateTime.Now;
                }
            }
            catch { }
        }

        public static void Log(string message)
        {
            // 受 MCM「详细日志」开关控制：关闭则不写文件日志（发布版建议关闭）
            if (RoundtableSettings.Instance?.VerboseLogging == false) return;
            Append(ref _debugWriter, LogPath, message, false, ref _debugPending, ref _debugFlushedAt);
        }

        /// <summary>观测日志：每日各王国决议/交战/动员快照，用于对比 MOD 是否生效。</summary>
        public static void LogObserve(string message)
            => Append(ref _observeWriter, ObservePath, message, false, ref _observePending, ref _observeFlushedAt);

        /// <summary>错误日志：始终写入 debug 日志（不受「详细日志」开关控制），用于捕获并诊断异常；**立即落盘**。</summary>
        public static void LogError(string message)
            => Append(ref _debugWriter, LogPath, message, true, ref _debugPending, ref _debugFlushedAt);

        /// <summary>游戏内左下角提示（绿色信息消息）。</summary>
        public static void Notify(string message)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(message));
            }
            catch
            {
                // 同上，提示失败不影响游戏
            }
        }

        /// <summary>
        /// 游戏内「强提示」：用醒目金色在左下方消息栏显示（关系提升同款机制），用于播报 AI 王国圆桌会议结果。
        /// 弃用 MBInformationManager.AddQuickInformation——该 API 在 1.5.2 于 DailyTick 中调用会导致游戏卡死，
        /// 改为 InformationManager.DisplayMessage 彩色消息，观感醒目且安全稳定。
        /// <paramref name="character"/> 原用于横幅头像，现为兼容签名保留（暂不使用），可为空。
        /// </summary>
        public static void StrongNotify(string message, BasicCharacterObject character = null)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(message, new Color(1f, 0.85f, 0.35f, 1f)));
            }
            catch
            {
                Notify(message);
            }
        }

        public static void LogAndNotify(string message)
        {
            Log(message);
            Notify(message);
        }

        // ⚠️ **2026-09-28 转正（已删项）**：原「决策模块开关状态通报」`LogDecisionModuleSwitchOnce`
        //   与 `_decisionSwitchLogged` **已删**——v1.3.0「决策模块（实验）」开关本身已移除（常开），
        //   "开关到底开没开"这个问题不再存在，故这条一次性开场行也随之消失。
        //   ⚠️ 但**"逐条依据行"必须留着**（`[决策·协防]` / `[决策·荣誉]`）：开关没了≠不用取证，
        //      判定依据仍是事后唯一可核对的痕迹（2026-09-15 的教训只改了适用对象，没有失效）。

        /// <summary>
        /// 五特质画像开关状态通报（**每次运行只写一次**，变更案 v1.5.0）。
        ///
        /// 与（原）决策模块开关通报同源：一个开关若在日志里不留痕，
        /// "开了没开、新轨有没有在跑"就无法取证，实机对照整轮作废（2026-09-15 教训）。
        /// 本行是五维画像验收（变更案 §七）的前提，**不得为省一行日志而删**。
        ///
        /// 注意：本行在**两种状态下都会写**，因此"关开关须与改前逐行一致"的对照，
        /// 应以**排除本行**为准（变更案 §7.1）。
        /// </summary>
        // ⚠️ **2026-09-28 转正（已删项）**：`LogTraitProfileSwitchOnce` 与 `_traitProfileSwitchLogged`
        //   **已删**——v1.5.0「五特质画像（实验）」开关本身已移除（常开），"开关开没开"不再存在。
        //   ⚠️ 但 `[族性]`（画像唯一数 / 权重样本）与 `[决策·荣誉]` / `[决策·参拍]` / `[决策·协防]`
        //      这些**逐条依据行必须留着**：开关没了 ≠ 不用取证，它们仍是事后唯一可核对的痕迹。
    }
}
