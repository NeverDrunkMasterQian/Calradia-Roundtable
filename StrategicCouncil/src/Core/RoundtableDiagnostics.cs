using System;
using System.IO;
using System.Reflection;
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

        private static void WriteTo(string path, string message)
        {
            try
            {
                lock (Sync)
                {
                    File.AppendAllText(path,
                        $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
                }
            }
            catch
            {
                // 诊断绝不能影响游戏本身：写入失败一律静默忽略
            }
        }

        public static void Log(string message)
        {
            // 受 MCM「详细日志」开关控制：关闭则不写文件日志（发布版建议关闭）
            if (RoundtableSettings.Instance?.VerboseLogging == false) return;
            WriteTo(LogPath, message);
        }

        /// <summary>观测日志：每日各王国决议/交战/动员快照，用于对比 MOD 是否生效。</summary>
        public static void LogObserve(string message) => WriteTo(ObservePath, message);

        /// <summary>错误日志：始终写入 debug 日志（不受「详细日志」开关控制），用于捕获并诊断异常。</summary>
        public static void LogError(string message) => WriteTo(LogPath, message);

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

        /// <summary>
        /// 决策模块开关状态通报（**每次运行只写一次**）。
        /// 存在理由（2026-09-15 实测教训）：新轨此前**零埋点**——日志里搜不到任何痕迹，
        /// 于是"开关到底开没开、新轨有没有在跑"无法从日志取证，实机对照整轮作废。
        /// 这条一次性的开场行是"能不能验收"的前提，**不得为省一行日志而删**。
        /// </summary>
        private static bool _decisionSwitchLogged;

        public static void LogDecisionModuleSwitchOnce()
        {
            if (_decisionSwitchLogged) return;
            _decisionSwitchLogged = true;

            bool on = RoundtableSettings.Instance?.DecisionModuleEnabled == true;
            Log(on
                ? "[决策模块] 开关=启用｜协防批准与荣誉判定走新轨：门槛随君主性格浮动（逐条依据见 [决策·协防] / [决策·荣誉]）"
                : "[决策模块] 开关=停用｜协防批准与荣誉判定走旧轨：全部 AI 君主共用同一门槛，不随性格变化");
        }

        /// <summary>
        /// 五特质画像开关状态通报（**每次运行只写一次**，变更案 v1.5.0）。
        ///
        /// 与 <see cref="LogDecisionModuleSwitchOnce"/> 同源：一个开关若在日志里不留痕，
        /// "开了没开、新轨有没有在跑"就无法取证，实机对照整轮作废（2026-09-15 教训）。
        /// 本行是五维画像验收（变更案 §七）的前提，**不得为省一行日志而删**。
        ///
        /// 注意：本行在**两种状态下都会写**，因此"关开关须与改前逐行一致"的对照，
        /// 应以**排除本行**为准（变更案 §7.1）。
        /// </summary>
        private static bool _traitProfileSwitchLogged;

        public static void LogTraitProfileSwitchOnce()
        {
            if (_traitProfileSwitchLogged) return;
            _traitProfileSwitchLogged = true;

            bool on = RoundtableSettings.Instance?.TraitProfileEnabled == true;
            Log(on
                ? "[性格画像] 五维开关=启用｜领主决策线走五维轨：提案/支持度/荣誉/参拍/协防按「勇武·算计·荣誉·仁慈·慷慨」五项直算，不再三合一取平均（逐条依据见 [族性] / [决策·荣誉] / [决策·参拍] / [决策·协防]）"
                : "[性格画像] 五维开关=停用｜领主决策线走三维旧轨：仁慈/荣誉/慷慨被平均为「超我」，三者分布不同的家族仍会判成同一档");
        }
    }
}
