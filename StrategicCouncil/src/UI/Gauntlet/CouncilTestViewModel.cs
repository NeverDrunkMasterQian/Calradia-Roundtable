using System;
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

        /// <summary>prefab 中 `Command.Click="ExecuteClose"` 的落点。</summary>
        public void ExecuteClose()
        {
            CloseRequested?.Invoke();
        }
    }
}
