using System;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M2 原型 · 决议选择界面的 ViewModel（2026-09-11）。
    ///
    /// 结构：全局 6 个绑定 + 国力带 8 个绑定 + 六张卡片各 6 个绑定。
    ///
    /// ⚠ 绑定口径（2026-09-12 用户批注轮定稿）：
    ///   · 会议头 = 牌匾 Title（届次行：国名·届次·会期·触发原因）+ GovLine（政体·门槛）
    ///     + 国力带 + Summary。原「会议名 · 提案类型」行与其 SubTitle 绑定已按用户要求删除。
    ///     （历史：会议头原为「届次行 + 政体段」两个字符串——参考图里届次行居中、政体段左对齐，
    ///     同一个 TextWidget 做不到两种对齐，故当时拆成两个控件。）
    ///   · 国力带由「3 个 float（条长）+ 5 个字符串」组成，条长交原生 FillBarWidget 的
    ///     InitialAmountAsFloat 消费（float 类型的 [DataSourceProperty]，0~1）；
    ///   · 卡片正文由「3 个绑定」组成：Fit(国情条长 float) /
    ///     Labels(左列标签) / Values(右列数值)——两列各自一个多行字符串，
    ///     靠 prefab 里的 TextHorizontalAlignment=Left/Right 做成"标签左、数值右"。
    ///     2026-09-12 设计语言统一轮删掉第 4 个绑定 FitValue(国情数值)：条已表意，
    ///     数值与之重复；最优档标记只由卡片名「★ X」一处承担。
    ///     旧版把六行塞进一个多行字符串（Body），对齐只能靠空格，做不出右对齐。
    ///   · 卡片行数与顺序（5 行，两列同序）：影响力 / 第纳尔 / 支持 / 通过 / 日耗。
    ///     改行序或增删行必须同步改 Screen 的 BuildCardColumns → 换行数会破坏两列对齐。
    ///
    /// 本类不认识 TaleWorlds.CampaignSystem：数据由 Screen 装配好后推进来
    /// （M1 既定分工：VM 只管绑定与回调，Screen 才读游戏状态）。
    /// 绑定机制与 M1 相同：属性标 <see cref="DataSourceProperty"/>，setter 内
    /// <c>OnPropertyChangedWithValue</c> 手动通知（不用 RefreshValues）。
    /// </summary>
    public class M2CouncilSelectViewModel : ViewModel
    {
        /// <summary>卡片被点（0..5）。Screen 据此刷新选中态与详情带。</summary>
        public event Action<int> SelectRequested;

        /// <summary>主按钮（定为决议 / 提出此提案）。</summary>
        public event Action ConfirmRequested;

        /// <summary>退出按钮（交由圆桌决定 / 附议君主裁定）。</summary>
        public event Action AbstainRequested;

        private string _title;
        private string _govLine;
        private string _summary;
        private string _detail = "";
        private string _primaryLabel;
        private string _abstainLabel;
        private string _bandIdLabel = Localizer.Get("m2_band_id");
        private string _bandEgoLabel = Localizer.Get("m2_band_ego");
        private string _bandSuperEgoLabel = Localizer.Get("m2_band_superego");
        private string _cardRowHeader = Localizer.Get("m2_card_row_header");

        public M2CouncilSelectViewModel(
            string title, string govLine, string summary,
            string primaryLabel, string abstainLabel)
        {
            _title = title;
            _govLine = govLine;
            _summary = summary;
            _primaryLabel = primaryLabel;
            _abstainLabel = abstainLabel;
        }

        // —— 全局绑定 ——

        /// <summary>牌匾标题（= 界面上最醒目的真标题）：国名 · 届次 · 会期 · 触发原因。</summary>
        [DataSourceProperty]
        public string Title
        {
            get => _title;
            set { if (value == _title) return; _title = value; OnPropertyChangedWithValue(value, nameof(Title)); }
        }

        // 2026-09-12：原 SubTitle 绑定（「会议名 · 提案类型」）随会议头第一行整行删除而移除，
        // 故这里不再有 SubTitle 属性——prefab 里也没有 @SubTitle 控件了。

        /// <summary>会议头第一行：政体 · 通过门槛（左对齐，和平期另起一行）。
        /// 政体说明已移出本行（2026-09-12），改由提示行 Detail 首行承载，见 Screen.BuildGovLine。</summary>
        [DataSourceProperty]
        public string GovLine
        {
            get => _govLine;
            set { if (value == _govLine) return; _govLine = value; OnPropertyChangedWithValue(value, nameof(GovLine)); }
        }

        [DataSourceProperty]
        public string Summary
        {
            get => _summary;
            set { if (value == _summary) return; _summary = value; OnPropertyChangedWithValue(value, nameof(Summary)); }
        }

        /// <summary>详情带（⑤）：随选中档位刷新；未选中时显示操作提示。</summary>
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
        public string AbstainLabel
        {
            get => _abstainLabel;
            set { if (value == _abstainLabel) return; _abstainLabel = value; OnPropertyChangedWithValue(value, nameof(AbstainLabel)); }
        }

        // —— 静态标签（原写死在 M2CouncilSelect.xml 的 Text="" 里，2026-09-13 改由代码注入）——
        // 解析时机与 _title 等同：VM 构造期（LoadMovie 之前），prefab 以 Text="@BandIdLabel" 消费。

        /// <summary>国力带第一段标签（原 Text="本我"）。</summary>
        [DataSourceProperty]
        public string BandIdLabel
        {
            get => _bandIdLabel;
            set { if (value == _bandIdLabel) return; _bandIdLabel = value; OnPropertyChangedWithValue(value, nameof(BandIdLabel)); }
        }

        /// <summary>国力带第二段标签（原 Text="自我"）。</summary>
        [DataSourceProperty]
        public string BandEgoLabel
        {
            get => _bandEgoLabel;
            set { if (value == _bandEgoLabel) return; _bandEgoLabel = value; OnPropertyChangedWithValue(value, nameof(BandEgoLabel)); }
        }

        /// <summary>国力带第三段标签（原 Text="超我"）。</summary>
        [DataSourceProperty]
        public string BandSuperEgoLabel
        {
            get => _bandSuperEgoLabel;
            set { if (value == _bandSuperEgoLabel) return; _bandSuperEgoLabel = value; OnPropertyChangedWithValue(value, nameof(BandSuperEgoLabel)); }
        }

        /// <summary>卡片「国情」列头（原 6 处 Text="国情"）。</summary>
        [DataSourceProperty]
        public string CardRowHeader
        {
            get => _cardRowHeader;
            set { if (value == _cardRowHeader) return; _cardRowHeader = value; OnPropertyChangedWithValue(value, nameof(CardRowHeader)); }
        }

        // —— 国力带绑定：3 条(float，0~1) + 5 段文本 ——
        // 条长必须是 float：[DataSourceProperty] 属性会被原生 FillBarWidget 的
        // InitialAmountAsFloat 直接读走（Order/OrderTroopItem.xml 同款用法）。
        // ⚠ 调用方须在 LoadMovie 之前写入（FillBar 只在装配时读 Initial 值）。

        [DataSourceProperty]
        public float IdIndexValue
        {
            get => _idIndexValue;
            set { if (value == _idIndexValue) return; _idIndexValue = value; OnPropertyChangedWithValue(value, nameof(IdIndexValue)); }
        }

        [DataSourceProperty]
        public float EgoIndexValue
        {
            get => _egoIndexValue;
            set { if (value == _egoIndexValue) return; _egoIndexValue = value; OnPropertyChangedWithValue(value, nameof(EgoIndexValue)); }
        }

        [DataSourceProperty]
        public float SuperEgoIndexValue
        {
            get => _superEgoIndexValue;
            set { if (value == _superEgoIndexValue) return; _superEgoIndexValue = value; OnPropertyChangedWithValue(value, nameof(SuperEgoIndexValue)); }
        }

        [DataSourceProperty]
        public string IdIndexText
        {
            get => _idIndexText;
            set { if (value == _idIndexText) return; _idIndexText = value; OnPropertyChangedWithValue(value, nameof(IdIndexText)); }
        }

        [DataSourceProperty]
        public string EgoIndexText
        {
            get => _egoIndexText;
            set { if (value == _egoIndexText) return; _egoIndexText = value; OnPropertyChangedWithValue(value, nameof(EgoIndexText)); }
        }

        [DataSourceProperty]
        public string SuperEgoIndexText
        {
            get => _superEgoIndexText;
            set { if (value == _superEgoIndexText) return; _superEgoIndexText = value; OnPropertyChangedWithValue(value, nameof(SuperEgoIndexText)); }
        }

        /// <summary>「国家精神 66」整段（含标签，避免再拆一个控件）。</summary>
        [DataSourceProperty]
        public string SpiritText
        {
            get => _spiritText;
            set { if (value == _spiritText) return; _spiritText = value; OnPropertyChangedWithValue(value, nameof(SpiritText)); }
        }

        /// <summary>「财力：影响力 X / 第纳尔 Y」整段。</summary>
        [DataSourceProperty]
        public string FortuneText
        {
            get => _fortuneText;
            set { if (value == _fortuneText) return; _fortuneText = value; OnPropertyChangedWithValue(value, nameof(FortuneText)); }
        }

        private float _idIndexValue;
        private float _egoIndexValue;
        private float _superEgoIndexValue;
        private string _idIndexText = "";
        private string _egoIndexText = "";
        private string _superEgoIndexText = "";
        private string _spiritText = "";
        private string _fortuneText = "";

        /// <summary>一次性写入国力带（开屏时调用，且必须在 LoadMovie 之前）。</summary>
        public void SetTopIndices(
            float idValue, float egoValue, float superEgoValue,
            string idText, string egoText, string superEgoText,
            string spiritText, string fortuneText)
        {
            IdIndexValue = idValue;
            EgoIndexValue = egoValue;
            SuperEgoIndexValue = superEgoValue;
            IdIndexText = idText;
            EgoIndexText = egoText;
            SuperEgoIndexText = superEgoText;
            SpiritText = spiritText;
            FortuneText = fortuneText;
        }

        // —— 卡片绑定：Card{n}Name / Vector / Fit / Labels / Values / ButtonLabel，n = 0..5 ——
        // Fit 是 float（0~1），供 FillBarWidget 消费；Labels / Values 行数必须相等且同序。

        [DataSourceProperty] public string Card0Name { get => _card0Name; set { if (value == _card0Name) return; _card0Name = value; OnPropertyChangedWithValue(value, nameof(Card0Name)); } }
        [DataSourceProperty] public string Card0Vector { get => _card0Vector; set { if (value == _card0Vector) return; _card0Vector = value; OnPropertyChangedWithValue(value, nameof(Card0Vector)); } }
        [DataSourceProperty] public float Card0Fit { get => _card0Fit; set { if (value == _card0Fit) return; _card0Fit = value; OnPropertyChangedWithValue(value, nameof(Card0Fit)); } }
        [DataSourceProperty] public string Card0Labels { get => _card0Labels; set { if (value == _card0Labels) return; _card0Labels = value; OnPropertyChangedWithValue(value, nameof(Card0Labels)); } }
        [DataSourceProperty] public string Card0Values { get => _card0Values; set { if (value == _card0Values) return; _card0Values = value; OnPropertyChangedWithValue(value, nameof(Card0Values)); } }
        [DataSourceProperty] public string Card0ButtonLabel { get => _card0ButtonLabel; set { if (value == _card0ButtonLabel) return; _card0ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card0ButtonLabel)); } }

        [DataSourceProperty] public string Card1Name { get => _card1Name; set { if (value == _card1Name) return; _card1Name = value; OnPropertyChangedWithValue(value, nameof(Card1Name)); } }
        [DataSourceProperty] public string Card1Vector { get => _card1Vector; set { if (value == _card1Vector) return; _card1Vector = value; OnPropertyChangedWithValue(value, nameof(Card1Vector)); } }
        [DataSourceProperty] public float Card1Fit { get => _card1Fit; set { if (value == _card1Fit) return; _card1Fit = value; OnPropertyChangedWithValue(value, nameof(Card1Fit)); } }
        [DataSourceProperty] public string Card1Labels { get => _card1Labels; set { if (value == _card1Labels) return; _card1Labels = value; OnPropertyChangedWithValue(value, nameof(Card1Labels)); } }
        [DataSourceProperty] public string Card1Values { get => _card1Values; set { if (value == _card1Values) return; _card1Values = value; OnPropertyChangedWithValue(value, nameof(Card1Values)); } }
        [DataSourceProperty] public string Card1ButtonLabel { get => _card1ButtonLabel; set { if (value == _card1ButtonLabel) return; _card1ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card1ButtonLabel)); } }

        [DataSourceProperty] public string Card2Name { get => _card2Name; set { if (value == _card2Name) return; _card2Name = value; OnPropertyChangedWithValue(value, nameof(Card2Name)); } }
        [DataSourceProperty] public string Card2Vector { get => _card2Vector; set { if (value == _card2Vector) return; _card2Vector = value; OnPropertyChangedWithValue(value, nameof(Card2Vector)); } }
        [DataSourceProperty] public float Card2Fit { get => _card2Fit; set { if (value == _card2Fit) return; _card2Fit = value; OnPropertyChangedWithValue(value, nameof(Card2Fit)); } }
        [DataSourceProperty] public string Card2Labels { get => _card2Labels; set { if (value == _card2Labels) return; _card2Labels = value; OnPropertyChangedWithValue(value, nameof(Card2Labels)); } }
        [DataSourceProperty] public string Card2Values { get => _card2Values; set { if (value == _card2Values) return; _card2Values = value; OnPropertyChangedWithValue(value, nameof(Card2Values)); } }
        [DataSourceProperty] public string Card2ButtonLabel { get => _card2ButtonLabel; set { if (value == _card2ButtonLabel) return; _card2ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card2ButtonLabel)); } }

        [DataSourceProperty] public string Card3Name { get => _card3Name; set { if (value == _card3Name) return; _card3Name = value; OnPropertyChangedWithValue(value, nameof(Card3Name)); } }
        [DataSourceProperty] public string Card3Vector { get => _card3Vector; set { if (value == _card3Vector) return; _card3Vector = value; OnPropertyChangedWithValue(value, nameof(Card3Vector)); } }
        [DataSourceProperty] public float Card3Fit { get => _card3Fit; set { if (value == _card3Fit) return; _card3Fit = value; OnPropertyChangedWithValue(value, nameof(Card3Fit)); } }
        [DataSourceProperty] public string Card3Labels { get => _card3Labels; set { if (value == _card3Labels) return; _card3Labels = value; OnPropertyChangedWithValue(value, nameof(Card3Labels)); } }
        [DataSourceProperty] public string Card3Values { get => _card3Values; set { if (value == _card3Values) return; _card3Values = value; OnPropertyChangedWithValue(value, nameof(Card3Values)); } }
        [DataSourceProperty] public string Card3ButtonLabel { get => _card3ButtonLabel; set { if (value == _card3ButtonLabel) return; _card3ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card3ButtonLabel)); } }

        [DataSourceProperty] public string Card4Name { get => _card4Name; set { if (value == _card4Name) return; _card4Name = value; OnPropertyChangedWithValue(value, nameof(Card4Name)); } }
        [DataSourceProperty] public string Card4Vector { get => _card4Vector; set { if (value == _card4Vector) return; _card4Vector = value; OnPropertyChangedWithValue(value, nameof(Card4Vector)); } }
        [DataSourceProperty] public float Card4Fit { get => _card4Fit; set { if (value == _card4Fit) return; _card4Fit = value; OnPropertyChangedWithValue(value, nameof(Card4Fit)); } }
        [DataSourceProperty] public string Card4Labels { get => _card4Labels; set { if (value == _card4Labels) return; _card4Labels = value; OnPropertyChangedWithValue(value, nameof(Card4Labels)); } }
        [DataSourceProperty] public string Card4Values { get => _card4Values; set { if (value == _card4Values) return; _card4Values = value; OnPropertyChangedWithValue(value, nameof(Card4Values)); } }
        [DataSourceProperty] public string Card4ButtonLabel { get => _card4ButtonLabel; set { if (value == _card4ButtonLabel) return; _card4ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card4ButtonLabel)); } }

        [DataSourceProperty] public string Card5Name { get => _card5Name; set { if (value == _card5Name) return; _card5Name = value; OnPropertyChangedWithValue(value, nameof(Card5Name)); } }
        [DataSourceProperty] public string Card5Vector { get => _card5Vector; set { if (value == _card5Vector) return; _card5Vector = value; OnPropertyChangedWithValue(value, nameof(Card5Vector)); } }
        [DataSourceProperty] public float Card5Fit { get => _card5Fit; set { if (value == _card5Fit) return; _card5Fit = value; OnPropertyChangedWithValue(value, nameof(Card5Fit)); } }
        [DataSourceProperty] public string Card5Labels { get => _card5Labels; set { if (value == _card5Labels) return; _card5Labels = value; OnPropertyChangedWithValue(value, nameof(Card5Labels)); } }
        [DataSourceProperty] public string Card5Values { get => _card5Values; set { if (value == _card5Values) return; _card5Values = value; OnPropertyChangedWithValue(value, nameof(Card5Values)); } }
        [DataSourceProperty] public string Card5ButtonLabel { get => _card5ButtonLabel; set { if (value == _card5ButtonLabel) return; _card5ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card5ButtonLabel)); } }

        // —— 卡片置灰绑定：Card{n}Dimmed（bool，n = 0..5）——
        // 不可提交 / 付不起的卡片「整卡降透明度」但仍可点选查看原因（验收第 7、8 条的三态视觉）。
        // 只驱动 prefab 遮罩 Widget 的 IsVisible，不改按钮可用性（禁用了就点不进去看原因）。

        [DataSourceProperty] public bool Card0Dimmed { get => _card0Dimmed; set { if (value == _card0Dimmed) return; _card0Dimmed = value; OnPropertyChangedWithValue(value, nameof(Card0Dimmed)); } }
        [DataSourceProperty] public bool Card1Dimmed { get => _card1Dimmed; set { if (value == _card1Dimmed) return; _card1Dimmed = value; OnPropertyChangedWithValue(value, nameof(Card1Dimmed)); } }
        [DataSourceProperty] public bool Card2Dimmed { get => _card2Dimmed; set { if (value == _card2Dimmed) return; _card2Dimmed = value; OnPropertyChangedWithValue(value, nameof(Card2Dimmed)); } }
        [DataSourceProperty] public bool Card3Dimmed { get => _card3Dimmed; set { if (value == _card3Dimmed) return; _card3Dimmed = value; OnPropertyChangedWithValue(value, nameof(Card3Dimmed)); } }
        [DataSourceProperty] public bool Card4Dimmed { get => _card4Dimmed; set { if (value == _card4Dimmed) return; _card4Dimmed = value; OnPropertyChangedWithValue(value, nameof(Card4Dimmed)); } }
        [DataSourceProperty] public bool Card5Dimmed { get => _card5Dimmed; set { if (value == _card5Dimmed) return; _card5Dimmed = value; OnPropertyChangedWithValue(value, nameof(Card5Dimmed)); } }

        private string _card0Name = "", _card0Vector = "", _card0Labels = "", _card0Values = "", _card0ButtonLabel = "";
        private string _card1Name = "", _card1Vector = "", _card1Labels = "", _card1Values = "", _card1ButtonLabel = "";
        private string _card2Name = "", _card2Vector = "", _card2Labels = "", _card2Values = "", _card2ButtonLabel = "";
        private string _card3Name = "", _card3Vector = "", _card3Labels = "", _card3Values = "", _card3ButtonLabel = "";
        private string _card4Name = "", _card4Vector = "", _card4Labels = "", _card4Values = "", _card4ButtonLabel = "";
        private string _card5Name = "", _card5Vector = "", _card5Labels = "", _card5Values = "", _card5ButtonLabel = "";
        private float _card0Fit, _card1Fit, _card2Fit, _card3Fit, _card4Fit, _card5Fit;
        private bool _card0Dimmed, _card1Dimmed, _card2Dimmed, _card3Dimmed, _card4Dimmed, _card5Dimmed;

        /// <summary>
        /// 一次性写入某张卡的内容（开屏时调用，且必须在 LoadMovie 之前——Fit 是 FillBar 的初始值）。
        /// </summary>
        public void SetCardContent(
            int index, string name, string vector, float fit,
            string labels, string values, string buttonLabel)
        {
            switch (index)
            {
                case 0: Card0Name = name; Card0Vector = vector; Card0Fit = fit; Card0Labels = labels; Card0Values = values; Card0ButtonLabel = buttonLabel; break;
                case 1: Card1Name = name; Card1Vector = vector; Card1Fit = fit; Card1Labels = labels; Card1Values = values; Card1ButtonLabel = buttonLabel; break;
                case 2: Card2Name = name; Card2Vector = vector; Card2Fit = fit; Card2Labels = labels; Card2Values = values; Card2ButtonLabel = buttonLabel; break;
                case 3: Card3Name = name; Card3Vector = vector; Card3Fit = fit; Card3Labels = labels; Card3Values = values; Card3ButtonLabel = buttonLabel; break;
                case 4: Card4Name = name; Card4Vector = vector; Card4Fit = fit; Card4Labels = labels; Card4Values = values; Card4ButtonLabel = buttonLabel; break;
                case 5: Card5Name = name; Card5Vector = vector; Card5Fit = fit; Card5Labels = labels; Card5Values = values; Card5ButtonLabel = buttonLabel; break;
            }
        }

        /// <summary>设置某张卡是否置灰（不可提交/付不起，整卡降透明度但仍可点选）。</summary>
        public void SetCardDimmed(int index, bool dimmed)
        {
            switch (index)
            {
                case 0: Card0Dimmed = dimmed; break;
                case 1: Card1Dimmed = dimmed; break;
                case 2: Card2Dimmed = dimmed; break;
                case 3: Card3Dimmed = dimmed; break;
                case 4: Card4Dimmed = dimmed; break;
                case 5: Card5Dimmed = dimmed; break;
            }
        }

        /// <summary>只改某张卡的按钮标签（选中态变化时用，避免整卡重刷）。</summary>
        public void SetCardButtonLabel(int index, string buttonLabel)
        {
            switch (index)
            {
                case 0: Card0ButtonLabel = buttonLabel; break;
                case 1: Card1ButtonLabel = buttonLabel; break;
                case 2: Card2ButtonLabel = buttonLabel; break;
                case 3: Card3ButtonLabel = buttonLabel; break;
                case 4: Card4ButtonLabel = buttonLabel; break;
                case 5: Card5ButtonLabel = buttonLabel; break;
            }
        }

        // —— 命令落点（prefab 的 Command.Click）——
        // 六个独立方法而非 CommandParameter 传参：后者在本机程序集上未验证（M2-界面草稿.md §七），
        // 先用确定能跑的写法把原型立起来。

        public void ExecuteSelect0() => SelectRequested?.Invoke(0);
        public void ExecuteSelect1() => SelectRequested?.Invoke(1);
        public void ExecuteSelect2() => SelectRequested?.Invoke(2);
        public void ExecuteSelect3() => SelectRequested?.Invoke(3);
        public void ExecuteSelect4() => SelectRequested?.Invoke(4);
        public void ExecuteSelect5() => SelectRequested?.Invoke(5);

        public void ExecutePrimary() => ConfirmRequested?.Invoke();
        public void ExecuteAbstain() => AbstainRequested?.Invoke();
    }
}
