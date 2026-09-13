using System;
using System.Collections.Generic;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// 通用选择界面的一项（2026-09-12 全套 UI 重建）。
    ///
    /// 对应原生 `MultiSelectionInquiryData` 里的一个 `InquiryElement`：
    /// Id（回调带回）+ 标题 + 提示 + 是否可选 + 不可选原因 + 选中后的详情。
    /// </summary>
    public sealed class M2ChoiceItem
    {
        /// <summary>回调带回的标识（与原 InquiryElement.Identifier 同义）。</summary>
        public string Id;

        /// <summary>行主标题（左列，墨棕，最大字号档）。</summary>
        public string Title;

        /// <summary>行右列提示（短句，右对齐；留空则整行只有标题）。</summary>
        public string Hint;

        /// <summary>是否可选。false ⇒ 仍显示、仍可点，但点了只在详情带说明原因（不静默）。</summary>
        public bool Enabled = true;

        /// <summary>不可选原因（Enabled=false 时点它，显示在详情带）。</summary>
        public string DisabledReason;

        /// <summary>选中后进详情带的文案；留空则用「标题 —— 提示」。</summary>
        public string Detail;

        public M2ChoiceItem() { }

        public M2ChoiceItem(string id, string title, string hint = "", bool enabled = true,
                            string disabledReason = null, string detail = null)
        {
            Id = id;
            Title = title;
            Hint = hint;
            Enabled = enabled;
            DisabledReason = disabledReason;
            Detail = detail;
        }
    }

    /// <summary>
    /// **数字输入模式**的配置（2026-09-12，"第二套组件"）。
    ///
    /// 为什么要有它：Gauntlet **没有原生输入框 / ComboBox**，原版一律用 `TextInquiryData`。
    /// 于是"替代支付点数"与"竞标出价"这两处在全量自绘后会露出原生小框——本配置就是补这一块：
    /// 由通用选择界面切换到"数字键盘"模式（列表隐藏、键盘出现），输入结果仍走同一套确认/返回语义。
    ///
    /// 交互：**自绘数字键盘**（0-9 / ⌫ / 清空）+ 四个档位微调键（−10 / −1 / +1 / +10）。
    /// 每一步都调用 <see cref="Preview"/> 把"这个数值意味着什么"写进详情带
    /// （如"替代 200 点 ⇒ 影响力 1000 / 第纳尔 200000"），让玩家在按确认前就看到代价。
    ///
    /// 口径：数值一律**钳在 [Min, Max]**（键盘输入不会越界）；`Preview` 必须是**纯函数**
    /// （会被反复调用），有副作用的计算留在 `OnConfirm` 里。
    /// </summary>
    public sealed class M2NumberInputSpec
    {
        /// <summary>最小值（含）。确认时不会低于它。</summary>
        public int Min;

        /// <summary>最大值（含）。键盘输入与档位微调都不会超过它。</summary>
        public int Max = 9999999;

        /// <summary>初始值（会被钳进 [Min, Max]）。</summary>
        public int Initial;

        /// <summary>数值单位（显示在数值右侧，如「点」「第纳尔」）。</summary>
        public string UnitLabel = "";

        /// <summary>档位微调的步长（默认 1 / 10）。</summary>
        public int StepSmall = 1;
        public int StepLarge = 10;

        /// <summary>
        /// 数值 → 详情带预览文案（**必须是纯函数**，会被每次按键调用）。可空。
        /// </summary>
        public Func<int, string> Preview;

        /// <summary>确认回调：带回最终数值（已钳进 [Min, Max]）。</summary>
        public Action<int> OnConfirm;
    }

    /// <summary>
    /// 通用选择界面的一次请求（2026-09-12 全套 UI 重建）。
    ///
    /// 设计口径：把原生 `MultiSelectionInquiryData` 的**全部语义**装进来
    /// （单选 / 多选 / 最少最多 / 主次按钮文案 / 确认与取消回调），
    /// 于是"议事单 / 分封决策 / 角逐 / 城池分配 / 协防 / 政体 / 目标选择 / 游说拉票"
    /// 这些原本各写一份的原生弹窗，全都塌缩成"装配一次 M2ChoiceRequest"。
    ///
    /// 为什么不做成每屏一个 prefab：skill `references/ui-sop.md` 的扩散期纪律——
    /// **只允许替换内容与布局，不允许引入新色、新按钮样式、新分隔线**；
    /// 一屏一套 prefab 必然长出十套按钮与十套分隔线，正是本轮要消灭的"两套现形"。
    /// 需要新组件时先回样板页做成"第二套"，再统一铺开。
    /// </summary>
    public sealed class M2ChoiceRequest
    {
        /// <summary>牌匾标题（= 界面上最醒目的真标题，骑在面板上沿线上）。</summary>
        public string Title = "";

        /// <summary>会议头第一行（左对齐，1280 宽居中列）：这次选择要交代的背景。</summary>
        public string HeadLine = "";

        /// <summary>会议头第三行左段（右段自动显示"共 N 项 / 已选 M 项"）。</summary>
        public string SubLine = "";

        /// <summary>未选中任何项时详情带的默认文案（操作提示）。</summary>
        public string FootNote = "";

        /// <summary>选项（顺序即显示顺序；超过一页自动分页，7 项一页）。</summary>
        public List<M2ChoiceItem> Items = new List<M2ChoiceItem>();

        /// <summary>多选模式（默认单选）。多选时点击 = 勾选/取消，主按钮一次性提交全部已勾选项。</summary>
        public bool MultiSelect;

        /// <summary>主按钮文案（确定 / 提出此提案 / 就该城拍板 …）。</summary>
        public string PrimaryLabel = CalradiaRoundtable.Core.Localizer.Get("m2_default_primary");

        /// <summary>次按钮文案（取消 / 稍后决定 / 不介入 …）。</summary>
        public string CancelLabel = CalradiaRoundtable.Core.Localizer.Get("m2_default_cancel");

        /// <summary>
        /// 是否显示次按钮（默认显示）。纯"通知类"单按钮弹层（如"知道了"）设为 false——
        /// 这类弹窗不该给玩家一个与主按钮同义的第二个出口。此时 ESC 仍等于取消。
        /// </summary>
        public bool ShowCancel = true;

        /// <summary>确认回调：带回**已勾选/已选中项**的 Id 列表（单选时长度为 1）。</summary>
        public Action<List<string>> OnConfirm;

        /// <summary>取消回调（次按钮或 ESC）。</summary>
        public Action OnCancel;

        /// <summary>日志前缀（各界面自报家门，便于多屏排查）。</summary>
        public string LogTag = "[选择界面]";

        /// <summary>
        /// 非 null 时本界面进入**数字输入模式**：隐藏选项列表、显示数字键盘，
        /// 主按钮确认时回调 <see cref="M2NumberInputSpec.OnConfirm"/>（此时请求级 OnConfirm 不用）。
        /// </summary>
        public M2NumberInputSpec NumberInput;
    }
}
