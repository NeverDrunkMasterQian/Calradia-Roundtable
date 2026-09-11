using System;
using CalradiaRoundtable.Core;
using TaleWorlds.Library;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M1 测试界面的 ViewModel（2026-09-11）。
    ///
    /// Gauntlet 是 MVVM：prefab 里用 `@属性名` 读属性、`Command.Click="方法名"` 绑方法，
    /// 属性需标 <see cref="DataSourceProperty"/>，改值后调 <c>OnPropertyChangedWithValue</c> 通知刷新。
    ///
    /// 本类刻意只放三样东西：一个文本、一个文本、一个按钮回调——
    /// 就是为了让"链路是否打通"这件事一眼可判：文字出来＝绑定通，按钮能关＝命令通。
    /// </summary>
    public class CouncilTestViewModel : ViewModel
    {
        private string _title;
        private string _body;
        private string _closeLabel;
        private string _diag = "";

        /// <summary>请求关闭界面。由 Screen 订阅，ViewModel 本身不认识 ScreenManager（保持可测）。</summary>
        public event Action CloseRequested;

        public CouncilTestViewModel(string title, string body, string closeLabel)
        {
            _title = title;
            _body = body;
            _closeLabel = closeLabel;
        }

        [DataSourceProperty]
        public string Title
        {
            get => _title;
            set
            {
                if (value == _title) return;
                _title = value;
                OnPropertyChangedWithValue(value, nameof(Title));
            }
        }

        [DataSourceProperty]
        public string Body
        {
            get => _body;
            set
            {
                if (value == _body) return;
                _body = value;
                OnPropertyChangedWithValue(value, nameof(Body));
            }
        }

        [DataSourceProperty]
        public string CloseLabel
        {
            get => _closeLabel;
            set
            {
                if (value == _closeLabel) return;
                _closeLabel = value;
                OnPropertyChangedWithValue(value, nameof(CloseLabel));
            }
        }

        /// <summary>
        /// 输入诊断读数——**直接印在界面上**。
        ///
        /// 为什么不用日志：鼠标点不动时"点击根本没进 VM"，日志里注定是空的，
        /// 只能靠翻文件 + 猜；而**界面内容一定渲染得出来**（已实测），
        /// 把状态放到屏幕上，用户念一行就能定位，省掉整轮试错。
        /// </summary>
        [DataSourceProperty]
        public string Diag
        {
            get => _diag;
            set
            {
                if (value == _diag) return;
                _diag = value;
                OnPropertyChangedWithValue(value, nameof(Diag));
            }
        }

        /// <summary>
        /// 按钮悬停计数——**这是判定故障类别的关键探针**（2026-09-11 第二轮加）。
        ///
        /// 为什么需要它：第一轮把"输入归属"的开关全印在界面上了，读数全绿
        /// （top/focus/hit/frm/me/mouse=1，clk=7 证明左键确实按了 7 次），唯按钮不响应。
        /// 这说明**层与输入路由已经通了**，断点只可能在 prefab 的事件传递上。但"到底断在哪"
        /// 还需要一个控件级读数来区分：
        ///   · `hov` 恒为 0，而光标明明指在按钮上 → 事件**从没命中到按钮控件**（命中测试/控件树问题）；
        ///   · `hov` 有数但按钮不响应           → 命中没问题，是**按下事件被子控件吞掉**或命令没绑上。
        /// 两种情形的修法完全不同，所以必须分开。
        /// </summary>
        public int HoverCount { get; private set; }

        /// <summary>prefab 中 `Command.Click="ExecuteClose"` 的落点。</summary>
        public void ExecuteClose()
        {
            // 诊断埋点：判定"点击有没有真的到达 ViewModel"。
            // 若日志有本行而无 Screen 那行 → 事件订阅断了；两行都没有 → 点击被输入层挡在门外。
            RoundtableDiagnostics.Log("[M1] 按钮回调已触发（ViewModel.ExecuteClose）");
            CloseRequested?.Invoke();
        }

        /// <summary>prefab 中 `Command.HoverBegin="ExecuteHoverBegin"` 的落点（光标移入按钮时触发）。</summary>
        public void ExecuteHoverBegin()
        {
            HoverCount++;
            RoundtableDiagnostics.Log($"[M1] 按钮 HoverBegin #{HoverCount}（事件已命中按钮控件）");
        }
    }
}
