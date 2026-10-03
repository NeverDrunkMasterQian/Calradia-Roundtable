using System;
using TaleWorlds.Library;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// **M2Text 纯文本页的数据源**（2026-10-03 立）。
    ///
    /// 存在理由（用户点名）："纯文本界面是最简单的界面" —— 只读页面不该用选择器承载正文
    /// （选择器是一行一项、带选中态与分页），也不该退回原生弹窗（本项目既有口径是**自绘**）。
    /// 故照抄 `M2Choice` 的面板/牌匾外壳，把正文区换成一个大的 `TextWidget`（见 `GUI/Prefabs/M2Text.xml`）。
    ///
    /// 绑定口径（与 `GUI/Prefabs/M2Text.xml` 一一对应，改任一处必须对改）：
    ///   `Title` / `HeadLine` / `SubLine` / `SubRight` / `Body` / `Detail`（页脚一行）/
    ///   `PrimaryLabel`（＝关闭）/
    ///   `CancelVisible`＝false ／ `CancelLabel`＝"" ／ `PagerVisible`＝false ／ `PrevPageLabel`＝"" ／ `NextPageLabel`＝""
    ///   （次按钮与分页牌匾**保留在 prefab 里但恒隐藏** —— 与选择页共用同一套外壳，少一处特化）
    ///
    /// ⚠ 所有绑定必须**在 `LoadMovie` 之前**写好（装配时读一次），与 `M2ChoiceScreen` 同口径。
    /// </summary>
    public class M2TextViewModel : ViewModel
    {
        /// <summary>主按钮（关闭）被点：屏幕侧据此摘层。</summary>
        public event Action CloseRequested;

        /// <summary>一次装配：把标题、页头三行、正文、页脚、按钮文案全部写完。</summary>
        public void Set(string title, string headLine, string subLine, string subRight, string body,
            string foot, string primaryLabel)
        {
            Title = title;
            HeadLine = headLine;
            SubLine = subLine;
            SubRight = subRight;
            Body = body;
            Detail = foot;
            PrimaryLabel = primaryLabel;

            // 只读页面：次按钮与分页牌匾恒不显示（prefab 侧用 IsVisible 绑定，这里给死值）
            CancelVisible = false;
            CancelLabel = "";
            PagerVisible = false;
            PrevPageLabel = "";
            NextPageLabel = "";
        }

        [DataSourceProperty]
        public string Title
        {
            get => _title;
            set { if (value == _title) return; _title = value; OnPropertyChangedWithValue(value, nameof(Title)); }
        }
        private string _title = "";

        [DataSourceProperty]
        public string HeadLine
        {
            get => _headLine;
            set { if (value == _headLine) return; _headLine = value; OnPropertyChangedWithValue(value, nameof(HeadLine)); }
        }
        private string _headLine = "";

        [DataSourceProperty]
        public string SubLine
        {
            get => _subLine;
            set { if (value == _subLine) return; _subLine = value; OnPropertyChangedWithValue(value, nameof(SubLine)); }
        }
        private string _subLine = "";

        [DataSourceProperty]
        public string SubRight
        {
            get => _subRight;
            set { if (value == _subRight) return; _subRight = value; OnPropertyChangedWithValue(value, nameof(SubRight)); }
        }
        private string _subRight = "";

        /// <summary>**正文**（多行：`\n` 换行；本页的正文区就是给它用的）。</summary>
        [DataSourceProperty]
        public string Body
        {
            get => _body;
            set { if (value == _body) return; _body = value; OnPropertyChangedWithValue(value, nameof(Body)); }
        }
        private string _body = "";

        /// <summary>页脚一行（详情带复用：写"按 关闭 / ESC 返回"这类键位说明）。</summary>
        [DataSourceProperty]
        public string Detail
        {
            get => _detail;
            set { if (value == _detail) return; _detail = value; OnPropertyChangedWithValue(value, nameof(Detail)); }
        }
        private string _detail = "";

        [DataSourceProperty]
        public string PrimaryLabel
        {
            get => _primaryLabel;
            set { if (value == _primaryLabel) return; _primaryLabel = value; OnPropertyChangedWithValue(value, nameof(PrimaryLabel)); }
        }
        private string _primaryLabel = "";

        [DataSourceProperty]
        public bool CancelVisible
        {
            get => _cancelVisible;
            set { if (value == _cancelVisible) return; _cancelVisible = value; OnPropertyChangedWithValue(value, nameof(CancelVisible)); }
        }
        private bool _cancelVisible;

        [DataSourceProperty]
        public string CancelLabel
        {
            get => _cancelLabel;
            set { if (value == _cancelLabel) return; _cancelLabel = value; OnPropertyChangedWithValue(value, nameof(CancelLabel)); }
        }
        private string _cancelLabel = "";

        [DataSourceProperty]
        public bool PagerVisible
        {
            get => _pagerVisible;
            set { if (value == _pagerVisible) return; _pagerVisible = value; OnPropertyChangedWithValue(value, nameof(PagerVisible)); }
        }
        private bool _pagerVisible;

        [DataSourceProperty]
        public string PrevPageLabel
        {
            get => _prevPageLabel;
            set { if (value == _prevPageLabel) return; _prevPageLabel = value; OnPropertyChangedWithValue(value, nameof(PrevPageLabel)); }
        }
        private string _prevPageLabel = "";

        [DataSourceProperty]
        public string NextPageLabel
        {
            get => _nextPageLabel;
            set { if (value == _nextPageLabel) return; _nextPageLabel = value; OnPropertyChangedWithValue(value, nameof(NextPageLabel)); }
        }
        private string _nextPageLabel = "";

        // ———— 命令落点（prefab 的 Command.Click）————

        /// <summary>主按钮（关闭）。</summary>
        public void ExecutePrimary() => CloseRequested?.Invoke();

        /// <summary>次按钮（本页恒隐藏，保留以对齐外壳）。</summary>
        public void ExecuteCancel() => CloseRequested?.Invoke();

        /// <summary>分页（本页恒隐藏：正文不翻页 —— 换页是选择器的语义，只读页用不上）。</summary>
        public void ExecutePrevPage() { }

        /// <inheritdoc cref="ExecutePrevPage"/>
        public void ExecuteNextPage() { }
    }
}
