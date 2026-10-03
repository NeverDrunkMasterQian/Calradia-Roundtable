using System;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// **M2Text 纯文本页**（2026-10-03 立）：全 MOD 的"**只读一屏字**"统一走这里。
    ///
    /// 存在理由（用户点名）："纯文本界面是最简单的界面，干嘛非得用原生界面？"
    ///   · 选择器（`M2ChoiceScreen`）是**一行一项**的交互件：带选中态、分页、点一项就往下走；
    ///     拿它承载正文 ⇒ 满屏"选项"，已实测被否；
    ///   · 原生 `InformationManager.ShowInquiry` 不是本项目口径（既有全套界面均为自绘）；
    ///   · 故本页＝**照抄 `M2Choice` 外壳**（面板/牌匾/按钮同一套 token），把 7 行列表换成**一个大正文区**，
    ///     全局只留一个"关闭"按钮 —— 正文满铺、无选项、无分页、无选中态。
    ///
    /// 三段式生命周期（与 `M2ChoiceScreen` 逐条同源，勿另立写法）：
    ///   ① <see cref="Request"/>：只登记（同帧登记 → **下一帧**才挂层，`RoundtableSubModule.OnApplicationTick` 里
    ///      `BeginFrame()` **最开头**调用）；
    ///   ② <see cref="ProcessPending"/>：落地挂层（整段 try/catch，异常必留痕，绝不中断推演）；
    ///   ③ <see cref="ProcessPendingHandoff"/>：每帧驱动 —— 轮询 ESC ＋ 宿主脱落兜底。
    ///
    /// ⚠ 本页是**独立单例**（不与选择页共用状态）：文本页开着时不会拦掉选择页的 `Request`
    /// （两者各自的 `Host` 与挂起位互不相干；同时开两层在用途上也不会发生 —— 正文页都是从选择页点进来的，
    /// 点进来的那一刻选择页已按 `return false` 正常收尾）。
    /// </summary>
    public static class M2TextScreen
    {
        /// <summary>prefab 名：必须与 `GUI/Prefabs/M2Text.xml` 同名（`M2LayerHost.Open` 的硬约束）。</summary>
        private const string MovieName = "M2Text";

        private static readonly M2LayerHost Host = new M2LayerHost("[文本页]", "M2TextLayer");

        private static M2TextViewModel _vm;

        private static bool _pendingOpen;
        private static string _pendingTitle;
        private static string _pendingHead;
        private static string _pendingSub;
        private static string _pendingSubRight;
        private static string _pendingBody;

        /// <summary>帧号：`RoundtableSubModule.OnApplicationTick` **最开头**推进（见 <see cref="BeginFrame"/>）。</summary>
        private static int _frame;

        /// <summary>本次登记**允许落地**的帧号（＝登记时 `_frame` ＋ 1）：同帧挂层会与触发它的那一步互踩。</summary>
        private static int _pendingFrame;

        /// <summary>窗口是否已挂上（供外部判断，如防止叠加弹窗）。</summary>
        public static bool IsOpen => Host.IsOpen;

        /// <summary>被受理的请求计数（调用方可用"调用前后比对本计数"判断这次请求有没有交出去）。</summary>
        public static int AcceptedCount { get; private set; }

        /// <summary>由 `OnApplicationTick` **每帧最开头**调用（必须早于本 tick 内任何 <see cref="Request"/>）。</summary>
        public static void BeginFrame() => _frame++;

        /// <summary>
        /// 登记一页文本（下一帧落地）。屏已开或已有挂起请求时**拒收并留痕**。
        /// </summary>
        /// <param name="title">牌匾标题（非空）。</param>
        /// <param name="body">正文（多行：`\n` 换行；非空）。</param>
        /// <param name="headLine">会议头第一行（可选：一句话交代这页是什么）。</param>
        /// <param name="subLine">会议头信息行左（可选）。</param>
        /// <param name="subRight">会议头信息行右（可选）。</param>
        public static void Request(string title, string body, string headLine = null, string subLine = null,
            string subRight = null)
        {
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(body))
            {
                RoundtableDiagnostics.LogError("[文本页] Request 被拒：标题或正文为空");
                return;
            }
            if (Host.IsOpen || _pendingOpen)
            {
                RoundtableDiagnostics.LogError("[文本页] Request 被拒：文本页已打开（重复请求）");
                return;
            }

            _pendingTitle = title;
            _pendingBody = body;
            _pendingHead = headLine;
            _pendingSub = subLine;
            _pendingSubRight = subRight;
            _pendingOpen = true;
            _pendingFrame = _frame + 1;
            AcceptedCount++;
            RoundtableDiagnostics.Log($"[文本页] 已登记「{title}」（{body.Length} 字），落地帧 {_pendingFrame}（当前 {_frame}）");
        }

        /// <summary>每帧驱动：落地登记（异常一律留痕，不向上冒泡）。</summary>
        public static void ProcessPending()
        {
            if (!_pendingOpen) return;
            if (_frame < _pendingFrame) return;   // 同帧登记：等下一帧

            _pendingOpen = false;

            try
            {
                var vm = new M2TextViewModel();
                vm.Set(_pendingTitle, _pendingHead ?? "", _pendingSub ?? "", _pendingSubRight ?? "",
                    _pendingBody, Localizer.Get("m2text_foot"), Localizer.Get("m2text_close"));
                vm.CloseRequested += OnCloseRequested;
                _vm = vm;

                if (Host.Open(MovieName, vm))
                {
                    RoundtableDiagnostics.Log($"[文本页] 已挂层：{MovieName}（{_pendingTitle}）");
                }
                else
                {
                    RoundtableDiagnostics.LogError($"[文本页] 挂层失败：{MovieName}（宿主屏不可挂或本页已开）");
                    CloseInternal();
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[文本页] 装配/挂层异常：{ex.GetType().Name}: {ex.Message}");
                CloseInternal();
            }
            finally
            {
                _pendingTitle = null;
                _pendingBody = null;
                _pendingHead = null;
                _pendingSub = null;
                _pendingSubRight = null;
            }
        }

        /// <summary>每帧驱动：ESC 轮询 ＋ 宿主脱落兜底（挂层模式没有 ScreenBase.OnFrameTick）。</summary>
        public static void ProcessPendingHandoff()
        {
            if (!Host.IsOpen) return;

            if (Host.PollEscape())
            {
                RoundtableDiagnostics.Log("[文本页] ESC 关闭");
                CloseInternal();
                return;
            }
            if (Host.ConfirmDetached())
            {
                RoundtableDiagnostics.LogError("[文本页] 宿主屏已脱落（连续两帧）⇒ 按关闭收口");
                CloseInternal();
            }
        }

        /// <summary>外部主动关闭（幂等）。</summary>
        public static void Close() => CloseInternal();

        /// <summary>换局/读档时清理静态残留（由 `RoundtableSessionReset` 调用）。</summary>
        public static void ResetSessionStatics()
        {
            try { CloseInternal(); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[会话] 文本页清理失败（已跳过）：{ex.GetType().Name}: {ex.Message}");
            }
            _frame = 0;
            _pendingFrame = 0;
        }

        private static void OnCloseRequested()
        {
            RoundtableDiagnostics.Log("[文本页] 关闭按钮");
            CloseInternal();
        }

        private static void CloseInternal()
        {
            if (_vm != null)
            {
                try { _vm.CloseRequested -= OnCloseRequested; } catch { }
                _vm = null;
            }
            try { Host.Close(); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[文本页] 摘层异常：{ex.GetType().Name}: {ex.Message}");
            }
            _pendingOpen = false;
            _pendingTitle = null;
            _pendingBody = null;
        }
    }
}
