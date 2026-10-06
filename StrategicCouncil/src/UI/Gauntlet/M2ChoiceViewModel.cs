using System;
using TaleWorlds.Library;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// 通用选择界面的 ViewModel（2026-09-12 全套 UI 重建）。
    ///
    /// 与 prefab `GUI/Prefabs/M2Choice.xml` 一一对应：7 个选项槽 × 4 个绑定 + 10 个全局绑定。
    /// 每槽四个绑定：
    ///   · SlotNName    —— 行标题（已勾选时由 Screen 加「✓ 」前缀，见选定态口径）
    ///   · SlotNHint    —— 行右列提示（右对齐）
    ///   · SlotNFill    —— 行内胆颜色（**绑定到 Widget 的 Color**，原生 `PowerLevelComparer.xml`
    ///                     的 `Brush.Color="@AttackerColor"` 与 `BannerBuilderSigilLayerItem.xml`
    ///                     的 `Color="@Color1"` 都是同款写法，已实证可绑定）
    ///   · SlotNVisible —— 该槽本页是否有内容（分页时最后一页会少几项）
    ///
    /// 本类不认识 TaleWorlds.CampaignSystem：数据由 Screen 装配好后推进来
    /// （M1 既定分工：VM 只管绑定与回调，Screen 才读游戏状态）。
    /// </summary>
    public class M2ChoiceViewModel : ViewModel
    {
        /// <summary>某个槽被点（0..6）。Screen 据此处理选中/勾选/不可选说明。</summary>
        public event Action<int> ChoiceRequested;

        /// <summary>主按钮（确定 / 提出此提案 …）。</summary>
        public event Action PrimaryRequested;

        /// <summary>次按钮（取消 / 稍后决定 …）。</summary>
        public event Action CancelRequested;

        /// <summary>分页：上一页 / 下一页（仅在多于一页时可见）。</summary>
        public event Action PrevPageRequested;
        public event Action NextPageRequested;

        /// <summary>数字输入键盘：按下某个数字（0..9）。</summary>
        public event Action<int> DigitRequested;

        /// <summary>数字输入键盘：退格 / 清空。</summary>
        public event Action BackspaceRequested;
        public event Action ClearRequested;

        /// <summary>数字输入键盘：档位微调（正值加、负值减，幅度为 StepSmall 或 StepLarge）。</summary>
        public event Action<int> StepRequested;

        // ———— 全局绑定 ————

        [DataSourceProperty]
        public string Title
        {
            get => _title;
            set
            {
                if (value == _title) return;
                _title = value;
                OnPropertyChangedWithValue(value, nameof(Title));
                ApplyTitleSize();
            }
        }

        /// <summary>标题字号档位（**互斥**）：大 28 号 ／ 中 22 号 ／ 小 18 号。口径见 <see cref="ApplyTitleSize"/>。</summary>
        public bool TitleSizeL { get; private set; } = true;
        public bool TitleSizeM { get; private set; }
        public bool TitleSizeS { get; private set; }

        /// <summary>
        /// **标题三档字号自动切换**（**2026-10-07 用户裁决：走方案 A**）。
        ///
        /// 问题：牌匾**固定宽 720**、标题 Brush 固定 **28 号** ⇒ 三段式标题（如"御前会议 · 私盟 · 他族全貌"）
        /// 会**顶出文本框**（用户实机所见）。
        /// 口径：**≤14 字 ⇒ 28 号**（大）；**≤20 字 ⇒ 22 号**（中）；**更长 ⇒ 18 号**（小）。
        ///
        /// ⚠️ **为什么用"三个控件 + 可见性"而不是绑定 `Brush.FontSize`**：Gauntlet 的 Brush 是**共享对象**，
        /// 一旦写回就会污染其它用同一 Brush 的控件（项目里只敢用**字面色值**覆盖，如 `Brush.FontColor="#…"`）。
        /// 故字号在 xml 里写**字面值**，由本类决定**显示哪一个**（prefab 里三个 TextWidget 叠放、`IsVisible` 互斥）。
        /// ⚠️ 计数按**字符数**（中英同尺），" · " 与空格也计入 —— 与肉眼"看起来多长"一致。
        /// </summary>
        private void ApplyTitleSize()
        {
            int len = _title?.Length ?? 0;
            bool l = len <= 14, m = len > 14 && len <= 20, s = len > 20;
            if (l != TitleSizeL) { TitleSizeL = l; OnPropertyChangedWithValue(l, nameof(TitleSizeL)); }
            if (m != TitleSizeM) { TitleSizeM = m; OnPropertyChangedWithValue(m, nameof(TitleSizeM)); }
            if (s != TitleSizeS) { TitleSizeS = s; OnPropertyChangedWithValue(s, nameof(TitleSizeS)); }
        }

        [DataSourceProperty]
        public string HeadLine
        {
            get => _headLine;
            set { if (value == _headLine) return; _headLine = value; OnPropertyChangedWithValue(value, nameof(HeadLine)); }
        }

        [DataSourceProperty]
        public string SubLine
        {
            get => _subLine;
            set { if (value == _subLine) return; _subLine = value; OnPropertyChangedWithValue(value, nameof(SubLine)); }
        }

        /// <summary>会议头第三行右段：「共 N 项 · 已选 M 项」。</summary>
        [DataSourceProperty]
        public string SubRight
        {
            get => _subRight;
            set { if (value == _subRight) return; _subRight = value; OnPropertyChangedWithValue(value, nameof(SubRight)); }
        }

        /// <summary>详情带（未选中时显示 FootNote，选中后显示该项 Detail）。</summary>
        [DataSourceProperty]
        public string Detail
        {
            get => _detail;
            set { if (value == _detail) return; _detail = value; OnPropertyChangedWithValue(value, nameof(Detail)); }
        }

        [DataSourceProperty]
        public string PrimaryLabel
        {
            get => _primaryLabel;
            set { if (value == _primaryLabel) return; _primaryLabel = value; OnPropertyChangedWithValue(value, nameof(PrimaryLabel)); }
        }

        [DataSourceProperty]
        public string CancelLabel
        {
            get => _cancelLabel;
            set { if (value == _cancelLabel) return; _cancelLabel = value; OnPropertyChangedWithValue(value, nameof(CancelLabel)); }
        }

        [DataSourceProperty]
        public string PrevPageLabel
        {
            get => _prevPageLabel;
            set { if (value == _prevPageLabel) return; _prevPageLabel = value; OnPropertyChangedWithValue(value, nameof(PrevPageLabel)); }
        }

        [DataSourceProperty]
        public string NextPageLabel
        {
            get => _nextPageLabel;
            set { if (value == _nextPageLabel) return; _nextPageLabel = value; OnPropertyChangedWithValue(value, nameof(NextPageLabel)); }
        }

        /// <summary>数字键盘：退格键标签（原写死在 M2Choice.xml 的 Text="退格"，2026-09-13 改代码注入）。</summary>
        [DataSourceProperty]
        public string BackspaceLabel
        {
            get => _backspaceLabel;
            set { if (value == _backspaceLabel) return; _backspaceLabel = value; OnPropertyChangedWithValue(value, nameof(BackspaceLabel)); }
        }

        /// <summary>数字键盘：清空键标签（原写死在 M2Choice.xml 的 Text="清空"，2026-09-13 改代码注入）。</summary>
        [DataSourceProperty]
        public string ClearLabel
        {
            get => _clearLabel;
            set { if (value == _clearLabel) return; _clearLabel = value; OnPropertyChangedWithValue(value, nameof(ClearLabel)); }
        }

        /// <summary>分页牌匾整体可见性（只有一页时整块不出现）。</summary>
        [DataSourceProperty]
        public bool PagerVisible
        {
            get => _pagerVisible;
            set { if (value == _pagerVisible) return; _pagerVisible = value; OnPropertyChangedWithValue(value, nameof(PagerVisible)); }
        }

        /// <summary>次按钮可见性（纯"通知类"单按钮弹层置 false，见 M2ChoiceRequest.ShowCancel）。</summary>
        [DataSourceProperty]
        public bool CancelVisible
        {
            get => _cancelVisible;
            set { if (value == _cancelVisible) return; _cancelVisible = value; OnPropertyChangedWithValue(value, nameof(CancelVisible)); }
        }

        // ———— 数字输入模式（2026-09-12 第二套组件：自绘数字键盘）————
        // 开关是 NumberMode：置 true 时 prefab 里整块 M2NumberBlock 出现、七个选项行由 Screen 全部置不可见。

        /// <summary>是否处于数字输入模式（绑到 M2NumberBlock 的 IsVisible）。</summary>
        [DataSourceProperty]
        public bool NumberMode
        {
            get => _numberMode;
            set { if (value == _numberMode) return; _numberMode = value; OnPropertyChangedWithValue(value, nameof(NumberMode)); }
        }

        /// <summary>当前数值（已格式化，如 "1,200"）。</summary>
        [DataSourceProperty]
        public string InputText
        {
            get => _inputText;
            set { if (value == _inputText) return; _inputText = value; OnPropertyChangedWithValue(value, nameof(InputText)); }
        }

        /// <summary>数值单位（如「点」「第纳尔」）。</summary>
        [DataSourceProperty]
        public string InputUnit
        {
            get => _inputUnit;
            set { if (value == _inputUnit) return; _inputUnit = value; OnPropertyChangedWithValue(value, nameof(InputUnit)); }
        }

        /// <summary>取值范围提示（如「范围 0 ~ 300；0 表示全部付影响力」）。</summary>
        [DataSourceProperty]
        public string InputRange
        {
            get => _inputRange;
            set { if (value == _inputRange) return; _inputRange = value; OnPropertyChangedWithValue(value, nameof(InputRange)); }
        }

        private bool _numberMode;
        private string _inputText = "";
        private string _inputUnit = "";
        private string _inputRange = "";

        /// <summary>一次性写入数字输入模式的三段文案（开屏时调用，且必须在 LoadMovie 之前）。</summary>
        public void SetNumberMode(bool on, string text, string unit, string range)
        {
            NumberMode = on;
            InputText = text;
            InputUnit = unit;
            InputRange = range;
        }

        private string _title = "";
        private string _headLine = "";
        private string _subLine = "";
        private string _subRight = "";
        private string _detail = "";
        private string _primaryLabel = "";
        private string _cancelLabel = "";
        private string _prevPageLabel = CalradiaRoundtable.Core.Localizer.Get("m2_prev_page");
        private string _nextPageLabel = CalradiaRoundtable.Core.Localizer.Get("m2_next_page");
        // 键盘标签：与 _prevPageLabel/_nextPageLabel 同规格——构造期（LoadMovie 之前）就解析好，
        // prefab 里以 Text="@BackspaceLabel" / Text="@ClearLabel" 消费。
        private string _backspaceLabel = CalradiaRoundtable.Core.Localizer.Get("m2_keypad_backspace");
        private string _clearLabel = CalradiaRoundtable.Core.Localizer.Get("m2_keypad_clear");
        private bool _pagerVisible;
        private bool _cancelVisible = true;

        /// <summary>一次性写入全部"非槽位"绑定（开屏时调用，且必须在 LoadMovie 之前）。</summary>
        public void SetHeader(string title, string headLine, string subLine, string subRight,
                              string detail, string primaryLabel, string cancelLabel,
                              bool pagerVisible, bool cancelVisible = true)
        {
            Title = title;
            HeadLine = headLine;
            SubLine = subLine;
            SubRight = subRight;
            Detail = detail;
            PrimaryLabel = primaryLabel;
            CancelLabel = cancelLabel;
            PagerVisible = pagerVisible;
            CancelVisible = cancelVisible;
        }

        // ———— 选项槽绑定：Slot{n}Name / Hint / Fill / Visible，n = 0..6 ————
        // ⚠ 槽位数（7）与 prefab 里的行数、Screen 的 SlotsPerPage 三处必须一致；
        //   增删槽位要三处一起改（少一处会静默漏显示）。

        [DataSourceProperty] public string Slot0Name { get => _slot0Name; set { if (value == _slot0Name) return; _slot0Name = value; OnPropertyChangedWithValue(value, nameof(Slot0Name)); } }
        [DataSourceProperty] public string Slot0Hint { get => _slot0Hint; set { if (value == _slot0Hint) return; _slot0Hint = value; OnPropertyChangedWithValue(value, nameof(Slot0Hint)); } }
        [DataSourceProperty] public string Slot0Fill { get => _slot0Fill; set { if (value == _slot0Fill) return; _slot0Fill = value; OnPropertyChangedWithValue(value, nameof(Slot0Fill)); } }
        [DataSourceProperty] public bool Slot0Visible { get => _slot0Visible; set { if (value == _slot0Visible) return; _slot0Visible = value; OnPropertyChangedWithValue(value, nameof(Slot0Visible)); } }

        [DataSourceProperty] public string Slot1Name { get => _slot1Name; set { if (value == _slot1Name) return; _slot1Name = value; OnPropertyChangedWithValue(value, nameof(Slot1Name)); } }
        [DataSourceProperty] public string Slot1Hint { get => _slot1Hint; set { if (value == _slot1Hint) return; _slot1Hint = value; OnPropertyChangedWithValue(value, nameof(Slot1Hint)); } }
        [DataSourceProperty] public string Slot1Fill { get => _slot1Fill; set { if (value == _slot1Fill) return; _slot1Fill = value; OnPropertyChangedWithValue(value, nameof(Slot1Fill)); } }
        [DataSourceProperty] public bool Slot1Visible { get => _slot1Visible; set { if (value == _slot1Visible) return; _slot1Visible = value; OnPropertyChangedWithValue(value, nameof(Slot1Visible)); } }

        [DataSourceProperty] public string Slot2Name { get => _slot2Name; set { if (value == _slot2Name) return; _slot2Name = value; OnPropertyChangedWithValue(value, nameof(Slot2Name)); } }
        [DataSourceProperty] public string Slot2Hint { get => _slot2Hint; set { if (value == _slot2Hint) return; _slot2Hint = value; OnPropertyChangedWithValue(value, nameof(Slot2Hint)); } }
        [DataSourceProperty] public string Slot2Fill { get => _slot2Fill; set { if (value == _slot2Fill) return; _slot2Fill = value; OnPropertyChangedWithValue(value, nameof(Slot2Fill)); } }
        [DataSourceProperty] public bool Slot2Visible { get => _slot2Visible; set { if (value == _slot2Visible) return; _slot2Visible = value; OnPropertyChangedWithValue(value, nameof(Slot2Visible)); } }

        [DataSourceProperty] public string Slot3Name { get => _slot3Name; set { if (value == _slot3Name) return; _slot3Name = value; OnPropertyChangedWithValue(value, nameof(Slot3Name)); } }
        [DataSourceProperty] public string Slot3Hint { get => _slot3Hint; set { if (value == _slot3Hint) return; _slot3Hint = value; OnPropertyChangedWithValue(value, nameof(Slot3Hint)); } }
        [DataSourceProperty] public string Slot3Fill { get => _slot3Fill; set { if (value == _slot3Fill) return; _slot3Fill = value; OnPropertyChangedWithValue(value, nameof(Slot3Fill)); } }
        [DataSourceProperty] public bool Slot3Visible { get => _slot3Visible; set { if (value == _slot3Visible) return; _slot3Visible = value; OnPropertyChangedWithValue(value, nameof(Slot3Visible)); } }

        [DataSourceProperty] public string Slot4Name { get => _slot4Name; set { if (value == _slot4Name) return; _slot4Name = value; OnPropertyChangedWithValue(value, nameof(Slot4Name)); } }
        [DataSourceProperty] public string Slot4Hint { get => _slot4Hint; set { if (value == _slot4Hint) return; _slot4Hint = value; OnPropertyChangedWithValue(value, nameof(Slot4Hint)); } }
        [DataSourceProperty] public string Slot4Fill { get => _slot4Fill; set { if (value == _slot4Fill) return; _slot4Fill = value; OnPropertyChangedWithValue(value, nameof(Slot4Fill)); } }
        [DataSourceProperty] public bool Slot4Visible { get => _slot4Visible; set { if (value == _slot4Visible) return; _slot4Visible = value; OnPropertyChangedWithValue(value, nameof(Slot4Visible)); } }

        [DataSourceProperty] public string Slot5Name { get => _slot5Name; set { if (value == _slot5Name) return; _slot5Name = value; OnPropertyChangedWithValue(value, nameof(Slot5Name)); } }
        [DataSourceProperty] public string Slot5Hint { get => _slot5Hint; set { if (value == _slot5Hint) return; _slot5Hint = value; OnPropertyChangedWithValue(value, nameof(Slot5Hint)); } }
        [DataSourceProperty] public string Slot5Fill { get => _slot5Fill; set { if (value == _slot5Fill) return; _slot5Fill = value; OnPropertyChangedWithValue(value, nameof(Slot5Fill)); } }
        [DataSourceProperty] public bool Slot5Visible { get => _slot5Visible; set { if (value == _slot5Visible) return; _slot5Visible = value; OnPropertyChangedWithValue(value, nameof(Slot5Visible)); } }

        [DataSourceProperty] public string Slot6Name { get => _slot6Name; set { if (value == _slot6Name) return; _slot6Name = value; OnPropertyChangedWithValue(value, nameof(Slot6Name)); } }
        [DataSourceProperty] public string Slot6Hint { get => _slot6Hint; set { if (value == _slot6Hint) return; _slot6Hint = value; OnPropertyChangedWithValue(value, nameof(Slot6Hint)); } }
        [DataSourceProperty] public string Slot6Fill { get => _slot6Fill; set { if (value == _slot6Fill) return; _slot6Fill = value; OnPropertyChangedWithValue(value, nameof(Slot6Fill)); } }
        [DataSourceProperty] public bool Slot6Visible { get => _slot6Visible; set { if (value == _slot6Visible) return; _slot6Visible = value; OnPropertyChangedWithValue(value, nameof(Slot6Visible)); } }

        private string _slot0Name = "", _slot0Hint = " ", _slot0Fill = M2ChoicePalette.RowFill;
        private string _slot1Name = "", _slot1Hint = " ", _slot1Fill = M2ChoicePalette.RowFill;
        private string _slot2Name = "", _slot2Hint = " ", _slot2Fill = M2ChoicePalette.RowFill;
        private string _slot3Name = "", _slot3Hint = " ", _slot3Fill = M2ChoicePalette.RowFill;
        private string _slot4Name = "", _slot4Hint = " ", _slot4Fill = M2ChoicePalette.RowFill;
        private string _slot5Name = "", _slot5Hint = " ", _slot5Fill = M2ChoicePalette.RowFill;
        private string _slot6Name = "", _slot6Hint = " ", _slot6Fill = M2ChoicePalette.RowFill;
        private bool _slot0Visible, _slot1Visible, _slot2Visible, _slot3Visible,
                     _slot4Visible, _slot5Visible, _slot6Visible;

        /// <summary>
        /// 写入某个槽（必须在 LoadMovie 之前调用；分页翻页时在已开屏后调用亦可，
        /// 这四个属性都是常规 [DataSourceProperty]，改完即刷）。
        /// </summary>
        public void SetSlot(int index, string name, string hint, string fill, bool visible)
        {
            switch (index)
            {
                case 0: Slot0Name = name; Slot0Hint = hint; Slot0Fill = fill; Slot0Visible = visible; break;
                case 1: Slot1Name = name; Slot1Hint = hint; Slot1Fill = fill; Slot1Visible = visible; break;
                case 2: Slot2Name = name; Slot2Hint = hint; Slot2Fill = fill; Slot2Visible = visible; break;
                case 3: Slot3Name = name; Slot3Hint = hint; Slot3Fill = fill; Slot3Visible = visible; break;
                case 4: Slot4Name = name; Slot4Hint = hint; Slot4Fill = fill; Slot4Visible = visible; break;
                case 5: Slot5Name = name; Slot5Hint = hint; Slot5Fill = fill; Slot5Visible = visible; break;
                case 6: Slot6Name = name; Slot6Hint = hint; Slot6Fill = fill; Slot6Visible = visible; break;
            }
        }

        /// <summary>只改某槽的内胆颜色（选中态变化时用，避免整槽重刷）。</summary>
        public void SetSlotFill(int index, string fill)
        {
            switch (index)
            {
                case 0: Slot0Fill = fill; break;
                case 1: Slot1Fill = fill; break;
                case 2: Slot2Fill = fill; break;
                case 3: Slot3Fill = fill; break;
                case 4: Slot4Fill = fill; break;
                case 5: Slot5Fill = fill; break;
                case 6: Slot6Fill = fill; break;
            }
        }

        // ———— 命令落点（prefab 的 Command.Click）————
        // 七个独立方法而非 CommandParameter 传参：后者在本机程序集上未验证（M2-界面草稿.md §七）。

        public void ExecuteChoice0() => ChoiceRequested?.Invoke(0);
        public void ExecuteChoice1() => ChoiceRequested?.Invoke(1);
        public void ExecuteChoice2() => ChoiceRequested?.Invoke(2);
        public void ExecuteChoice3() => ChoiceRequested?.Invoke(3);
        public void ExecuteChoice4() => ChoiceRequested?.Invoke(4);
        public void ExecuteChoice5() => ChoiceRequested?.Invoke(5);
        public void ExecuteChoice6() => ChoiceRequested?.Invoke(6);

        public void ExecutePrimary() => PrimaryRequested?.Invoke();
        public void ExecuteCancel() => CancelRequested?.Invoke();
        public void ExecutePrevPage() => PrevPageRequested?.Invoke();
        public void ExecuteNextPage() => NextPageRequested?.Invoke();

        // —— 数字键盘命令落点（prefab 的 Command.Click）——
        // 十个数字键各自一个方法（理由同上：CommandParameter 未验证）；
        // 档位键传的是"步进单位"：绝对值 10 = 大档、1 = 小档，实际步长由 Screen 按 Spec 换算。
        public void ExecuteDigit0() => DigitRequested?.Invoke(0);
        public void ExecuteDigit1() => DigitRequested?.Invoke(1);
        public void ExecuteDigit2() => DigitRequested?.Invoke(2);
        public void ExecuteDigit3() => DigitRequested?.Invoke(3);
        public void ExecuteDigit4() => DigitRequested?.Invoke(4);
        public void ExecuteDigit5() => DigitRequested?.Invoke(5);
        public void ExecuteDigit6() => DigitRequested?.Invoke(6);
        public void ExecuteDigit7() => DigitRequested?.Invoke(7);
        public void ExecuteDigit8() => DigitRequested?.Invoke(8);
        public void ExecuteDigit9() => DigitRequested?.Invoke(9);

        public void ExecuteBackspace() => BackspaceRequested?.Invoke();
        public void ExecuteClear() => ClearRequested?.Invoke();

        public void ExecuteStepDownLarge() => StepRequested?.Invoke(-10);
        public void ExecuteStepDownSmall() => StepRequested?.Invoke(-1);
        public void ExecuteStepUpSmall() => StepRequested?.Invoke(1);
        public void ExecuteStepUpLarge() => StepRequested?.Invoke(10);
    }

    /// <summary>
    /// 通用选择界面的**颜色 token**（与 `M2CouncilSelect.xml` 头部注释 ⑩⑫ 同一份口径）。
    ///
    /// ⚠ 单一数据源：数值的权威定义在 prefab 头部注释里，这里只是给 VM 用的常量副本；
    /// 改色时**两处一起改**（C# 常量只服务于"选中态 / 不可选态"的运行时换色，
    /// 静态层仍以 prefab 里的字面值为准）。
    ///
    /// 奶油三档（同一色相，明度阶梯，不算新色）：
    ///   #FFF0DB（高光：行内胆 / 按钮内胆）＞ #DCC69F（选中 / 底带 / 按钮牌匾）
    /// 不可选态用同色的半透明档（让面板透出来 ⇒ 观感变灰），不引入新色相。
    /// </summary>
    public static class M2ChoicePalette
    {
        /// <summary>行内胆常态：奶油最高档。</summary>
        public const string RowFill = "#FFF0DBFF";

        /// <summary>行内胆选中态：奶油降两档（与会议头底带 / 按钮牌匾同色，同一套语言）。</summary>
        public const string RowFillSelected = "#DCC69FFF";

        /// <summary>行内胆不可选态：同色半透明（α0.4），透出面板底色而显"灰"。</summary>
        public const string RowFillDisabled = "#DCC69F66";

        /// <summary>选中标记前缀（点缀色归零后，选中态靠"标记 + 内胆降档"两重表达）。</summary>
        public const string SelectedMark = "✓ ";
    }
}
