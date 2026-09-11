using System;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M2 原型 · 决议选择界面的 ViewModel（2026-09-11）。
    ///
    /// 结构：全局 7 个绑定 + 六张卡片各 4 个绑定（Name / Vector / Body / ButtonLabel）。
    /// 卡片正文先合并成一个多行字符串（对应 M2-界面草稿.md §三 的分节排布），
    /// 等视觉定稿后再按需拆成独立控件——拆分只动本类与 prefab，数据装配（Screen 侧）不动。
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
        private string _subTitle;
        private string _indices;
        private string _summary;
        private string _detail = "";
        private string _primaryLabel;
        private string _abstainLabel;

        public M2CouncilSelectViewModel(
            string title, string subTitle, string indices, string summary,
            string primaryLabel, string abstainLabel)
        {
            _title = title;
            _subTitle = subTitle;
            _indices = indices;
            _summary = summary;
            _primaryLabel = primaryLabel;
            _abstainLabel = abstainLabel;
        }

        // —— 全局绑定 ——

        [DataSourceProperty]
        public string Title
        {
            get => _title;
            set { if (value == _title) return; _title = value; OnPropertyChangedWithValue(value, nameof(Title)); }
        }

        [DataSourceProperty]
        public string SubTitle
        {
            get => _subTitle;
            set { if (value == _subTitle) return; _subTitle = value; OnPropertyChangedWithValue(value, nameof(SubTitle)); }
        }

        [DataSourceProperty]
        public string Indices
        {
            get => _indices;
            set { if (value == _indices) return; _indices = value; OnPropertyChangedWithValue(value, nameof(Indices)); }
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

        // —— 卡片绑定：Card{n}Name / Vector / Body / ButtonLabel，n = 0..5 ——

        [DataSourceProperty] public string Card0Name { get => _card0Name; set { if (value == _card0Name) return; _card0Name = value; OnPropertyChangedWithValue(value, nameof(Card0Name)); } }
        [DataSourceProperty] public string Card0Vector { get => _card0Vector; set { if (value == _card0Vector) return; _card0Vector = value; OnPropertyChangedWithValue(value, nameof(Card0Vector)); } }
        [DataSourceProperty] public string Card0Body { get => _card0Body; set { if (value == _card0Body) return; _card0Body = value; OnPropertyChangedWithValue(value, nameof(Card0Body)); } }
        [DataSourceProperty] public string Card0ButtonLabel { get => _card0ButtonLabel; set { if (value == _card0ButtonLabel) return; _card0ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card0ButtonLabel)); } }

        [DataSourceProperty] public string Card1Name { get => _card1Name; set { if (value == _card1Name) return; _card1Name = value; OnPropertyChangedWithValue(value, nameof(Card1Name)); } }
        [DataSourceProperty] public string Card1Vector { get => _card1Vector; set { if (value == _card1Vector) return; _card1Vector = value; OnPropertyChangedWithValue(value, nameof(Card1Vector)); } }
        [DataSourceProperty] public string Card1Body { get => _card1Body; set { if (value == _card1Body) return; _card1Body = value; OnPropertyChangedWithValue(value, nameof(Card1Body)); } }
        [DataSourceProperty] public string Card1ButtonLabel { get => _card1ButtonLabel; set { if (value == _card1ButtonLabel) return; _card1ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card1ButtonLabel)); } }

        [DataSourceProperty] public string Card2Name { get => _card2Name; set { if (value == _card2Name) return; _card2Name = value; OnPropertyChangedWithValue(value, nameof(Card2Name)); } }
        [DataSourceProperty] public string Card2Vector { get => _card2Vector; set { if (value == _card2Vector) return; _card2Vector = value; OnPropertyChangedWithValue(value, nameof(Card2Vector)); } }
        [DataSourceProperty] public string Card2Body { get => _card2Body; set { if (value == _card2Body) return; _card2Body = value; OnPropertyChangedWithValue(value, nameof(Card2Body)); } }
        [DataSourceProperty] public string Card2ButtonLabel { get => _card2ButtonLabel; set { if (value == _card2ButtonLabel) return; _card2ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card2ButtonLabel)); } }

        [DataSourceProperty] public string Card3Name { get => _card3Name; set { if (value == _card3Name) return; _card3Name = value; OnPropertyChangedWithValue(value, nameof(Card3Name)); } }
        [DataSourceProperty] public string Card3Vector { get => _card3Vector; set { if (value == _card3Vector) return; _card3Vector = value; OnPropertyChangedWithValue(value, nameof(Card3Vector)); } }
        [DataSourceProperty] public string Card3Body { get => _card3Body; set { if (value == _card3Body) return; _card3Body = value; OnPropertyChangedWithValue(value, nameof(Card3Body)); } }
        [DataSourceProperty] public string Card3ButtonLabel { get => _card3ButtonLabel; set { if (value == _card3ButtonLabel) return; _card3ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card3ButtonLabel)); } }

        [DataSourceProperty] public string Card4Name { get => _card4Name; set { if (value == _card4Name) return; _card4Name = value; OnPropertyChangedWithValue(value, nameof(Card4Name)); } }
        [DataSourceProperty] public string Card4Vector { get => _card4Vector; set { if (value == _card4Vector) return; _card4Vector = value; OnPropertyChangedWithValue(value, nameof(Card4Vector)); } }
        [DataSourceProperty] public string Card4Body { get => _card4Body; set { if (value == _card4Body) return; _card4Body = value; OnPropertyChangedWithValue(value, nameof(Card4Body)); } }
        [DataSourceProperty] public string Card4ButtonLabel { get => _card4ButtonLabel; set { if (value == _card4ButtonLabel) return; _card4ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card4ButtonLabel)); } }

        [DataSourceProperty] public string Card5Name { get => _card5Name; set { if (value == _card5Name) return; _card5Name = value; OnPropertyChangedWithValue(value, nameof(Card5Name)); } }
        [DataSourceProperty] public string Card5Vector { get => _card5Vector; set { if (value == _card5Vector) return; _card5Vector = value; OnPropertyChangedWithValue(value, nameof(Card5Vector)); } }
        [DataSourceProperty] public string Card5Body { get => _card5Body; set { if (value == _card5Body) return; _card5Body = value; OnPropertyChangedWithValue(value, nameof(Card5Body)); } }
        [DataSourceProperty] public string Card5ButtonLabel { get => _card5ButtonLabel; set { if (value == _card5ButtonLabel) return; _card5ButtonLabel = value; OnPropertyChangedWithValue(value, nameof(Card5ButtonLabel)); } }

        private string _card0Name = "", _card0Vector = "", _card0Body = "", _card0ButtonLabel = "";
        private string _card1Name = "", _card1Vector = "", _card1Body = "", _card1ButtonLabel = "";
        private string _card2Name = "", _card2Vector = "", _card2Body = "", _card2ButtonLabel = "";
        private string _card3Name = "", _card3Vector = "", _card3Body = "", _card3ButtonLabel = "";
        private string _card4Name = "", _card4Vector = "", _card4Body = "", _card4ButtonLabel = "";
        private string _card5Name = "", _card5Vector = "", _card5Body = "", _card5ButtonLabel = "";

        /// <summary>一次性写入某张卡的内容（开屏时调用；之后仅按钮标签会随选中态变化）。</summary>
        public void SetCardContent(int index, string name, string vector, string body, string buttonLabel)
        {
            switch (index)
            {
                case 0: Card0Name = name; Card0Vector = vector; Card0Body = body; Card0ButtonLabel = buttonLabel; break;
                case 1: Card1Name = name; Card1Vector = vector; Card1Body = body; Card1ButtonLabel = buttonLabel; break;
                case 2: Card2Name = name; Card2Vector = vector; Card2Body = body; Card2ButtonLabel = buttonLabel; break;
                case 3: Card3Name = name; Card3Vector = vector; Card3Body = body; Card3ButtonLabel = buttonLabel; break;
                case 4: Card4Name = name; Card4Vector = vector; Card4Body = body; Card4ButtonLabel = buttonLabel; break;
                case 5: Card5Name = name; Card5Vector = vector; Card5Body = body; Card5ButtonLabel = buttonLabel; break;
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
