using System;
using TaleWorlds.Library;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M2 视觉可行性测试页的 ViewModel（2026-09-12）。
    ///
    /// 刻意做得最小：一个标题、一行说明、一个关闭回调。
    /// 本页的目的是**看渲染结果**，所有样片都是 prefab 里的静态控件，不读游戏状态，
    /// 所以不需要任何数据绑定——VM 只承担"必须有 dataSource"与"能关掉"两件事。
    ///
    /// 绑定机制沿用 M1/M2：属性标 <see cref="DataSourceProperty"/>，setter 内
    /// <c>OnPropertyChangedWithValue</c> 手动通知；命令是普通 public 方法，由
    /// prefab 的 <c>Command.Click</c> 绑定。
    /// </summary>
    public class M2MaterialTestViewModel : ViewModel
    {
        /// <summary>请求关闭界面。由 Screen 订阅，VM 本身不认识 ScreenManager（保持解耦）。</summary>
        public event Action CloseRequested;

        private string _title;
        private string _hint;

        public M2MaterialTestViewModel(string title, string hint)
        {
            _title = title;
            _hint = hint;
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
        public string Hint
        {
            get => _hint;
            set
            {
                if (value == _hint) return;
                _hint = value;
                OnPropertyChangedWithValue(value, nameof(Hint));
            }
        }

        /// <summary>prefab 中 <c>Command.Click="ExecuteClose"</c> 的落点。</summary>
        public void ExecuteClose()
        {
            CloseRequested?.Invoke();
        }
    }
}
