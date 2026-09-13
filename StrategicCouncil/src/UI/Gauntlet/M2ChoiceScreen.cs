using System;
using System.Collections.Generic;
using System.Text;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// 通用选择界面（2026-09-12 全套 UI 重建的**主干控件**）。
    ///
    /// 定位：把 MOD 里所有"列几项让玩家挑"的原生弹窗（`MultiSelectionInquiryData`）
    /// 统一换成一屏自绘界面 —— 议事单 / 分封决策 / 角逐收买 / 城池分配 / 协防 / 政体 /
    /// 目标选择 / 游说拉票，全部塌缩成"装配一次 <see cref="M2ChoiceRequest"/>"。
    ///
    /// 与样板页（`M2CouncilSelectScreen`）的关系：样板页是**六档横向对比**（要并排比较，故用卡片矩阵）；
    /// 本页是**纵向列表**（选项之间不需要并排比较，只需要一行一项 + 说明）。
    /// 两者的**面板 / 牌匾 / 会议头 / 按钮 / 分隔线 / 配色**逐层一致——扩散期纪律：
    /// 只替换内容与布局，不引入新色、新按钮样式、新分隔线。
    ///
    /// 生命周期（照抄样板页的三段式，实测有效）：
    ///   ① <see cref="Request"/> 只登记，不当场挂层（调用点在问询回调里，同帧挂层会互踩）；
    ///   ② <see cref="ProcessPending"/> 由 `RoundtableSubModule.OnApplicationTick` 每帧驱动，落地挂层；
    ///   ③ <see cref="ProcessPendingHandoff"/> 每帧驱动：轮询 ESC + 执行挂起的交接
    ///      （确认/取消会立刻驱动后续流程，必须等本层摘干净后的下一帧）。
    /// </summary>
    public static class M2ChoiceScreen
    {
        /// <summary>与 `GUI/Prefabs/M2Choice.xml` 的文件名一致。</summary>
        private const string MovieName = "M2Choice";

        /// <summary>一页显示几项。⚠ 必须与 prefab 里的行数、VM 的槽位数三处一致。</summary>
        private const int SlotsPerPage = 7;

        private static readonly M2LayerHost Host = new M2LayerHost("[选择界面]", "M2ChoiceLayer");

        private static M2ChoiceViewModel _vm;
        private static M2ChoiceRequest _req;

        /// <summary>已选中/已勾选的项 Id（顺序即点击顺序）。</summary>
        private static readonly List<string> _selected = new List<string>();

        /// <summary>当前详情带显示的项（最后碰过的那一项，用于多选时的说明）。</summary>
        private static string _detailId;

        private static int _page;

        /// <summary>数字输入模式的配置（非 null 时处于键盘模式）；<see cref="_value"/> 是当前数值。</summary>
        private static M2NumberInputSpec _number;
        private static int _value;

        private static bool _pendingOpen;
        private static M2ChoiceRequest _pendingReq;
        private static Action _pendingHandoff;

        /// <summary>界面是否已挂上（供外部判断，如防止叠加弹窗）。</summary>
        public static bool IsOpen => Host.IsOpen;

        /// <summary>登记一次选择请求（下一帧落地）。已有界面打开或已有挂起请求时拒绝并留痕。</summary>
        public static void Request(M2ChoiceRequest request)
        {
            if (request == null)
            {
                RoundtableDiagnostics.LogError("[选择界面] Request 被拒：request 为 null");
                return;
            }
            // 数字输入模式可以没有选项行（列表整块被键盘取代）
            if (request.NumberInput == null && (request.Items == null || request.Items.Count == 0))
            {
                RoundtableDiagnostics.LogError($"{request.LogTag} Request 被拒：没有任何选项");
                return;
            }
            if (Host.IsOpen || _pendingOpen)
            {
                RoundtableDiagnostics.LogError($"{request.LogTag} Request 被拒：选择界面已打开（重复请求）");
                return;
            }
            _pendingReq = request;
            _pendingOpen = true;
        }

        /// <summary>由 `RoundtableSubModule.OnApplicationTick` 每帧驱动：落地开屏请求。</summary>
        public static void ProcessPending()
        {
            if (!_pendingOpen) return;
            _pendingOpen = false;

            var req = _pendingReq;
            _pendingReq = null;
            if (req == null) return;

            _req = req;
            _selected.Clear();
            _detailId = null;
            _page = 0;
            _number = req.NumberInput;
            _value = 0;

            int pages = PageCount(req);
            _vm = new M2ChoiceViewModel();
            // ⚠ 所有绑定必须在 LoadMovie 之前写入（与样板页同口径：装配时读一次）
            _vm.SetHeader(req.Title, req.HeadLine, req.SubLine, "", req.FootNote,
                req.PrimaryLabel, req.CancelLabel, pages > 1, req.ShowCancel);

            if (_number != null)
            {
                // —— 数字输入模式：隐藏七个选项行，显示数字键盘 ——
                _value = Clamp(_number.Initial, _number.Min, _number.Max);
                _vm.SetNumberMode(true, Format(_value), _number.UnitLabel, BuildRangeHint(_number));
                for (int i = 0; i < SlotsPerPage; i++)
                    _vm.SetSlot(i, "", " ", M2ChoicePalette.RowFill, false);
                _vm.Detail = PreviewText();
            }
            else
            {
                RenderPage();
            }

            _vm.ChoiceRequested += OnChoiceRequested;
            _vm.PrimaryRequested += OnPrimaryRequested;
            _vm.CancelRequested += OnCancelRequested;
            _vm.PrevPageRequested += OnPrevPageRequested;
            _vm.NextPageRequested += OnNextPageRequested;
            _vm.DigitRequested += OnDigitRequested;
            _vm.BackspaceRequested += OnBackspaceRequested;
            _vm.ClearRequested += OnClearRequested;
            _vm.StepRequested += OnStepRequested;

            if (Host.Open(MovieName, _vm))
            {
                RoundtableDiagnostics.Log(_number != null
                    ? $"{req.LogTag} 数字输入界面已打开：范围 {_number.Min} ~ {_number.Max}，初值 {_value}"
                    : $"{req.LogTag} 选择界面已打开：共 {req.Items.Count} 项，"
                      + $"{(req.MultiSelect ? "多选" : "单选")}，{pages} 页");
            }
            else
            {
                // 挂层失败（通常是 TopScreen 不是地图屏）：摘干净，让调用方有机会回退原生弹窗
                RoundtableDiagnostics.LogError($"{req.LogTag} 选择界面挂层失败");
                CloseInternal();
            }
        }

        /// <summary>
        /// 由 `RoundtableSubModule.OnApplicationTick` 每帧驱动：ESC 轮询 + 执行挂起的交接。
        /// </summary>
        public static void ProcessPendingHandoff()
        {
            if (Host.PollEscape())
            {
                RoundtableDiagnostics.Log($"{_req?.LogTag} ESC 关闭（等同取消）");
                var req = _req;
                if (req != null) DetachEvents();
                var cancel = req?.OnCancel;
                CloseInternal();
                if (cancel != null) _pendingHandoff = cancel;
                // ⚠ ESC 分支必须**当帧返回**：取消回调可能立刻开新层或弹原生问询，
                //   而本帧刚刚摘层，同帧交接会互踩（与"选中/取消都挂到下一帧"同一条实测结论）。
                return;
            }

            var handoff = _pendingHandoff;
            _pendingHandoff = null;
            handoff?.Invoke();
        }

        // ———— 交互 ————

        private static void OnChoiceRequested(int slot)
        {
            var item = ItemAtSlot(slot);
            if (item == null) return;

            if (!item.Enabled)
            {
                // 不可选项：不静默（原生会灰掉、玩家不知道为什么），点它只把原因写进详情带
                string reason = string.IsNullOrEmpty(item.DisabledReason) ? Localizer.Get("m2_disabled_default") : item.DisabledReason;
                _detailId = item.Id;
                _vm.Detail = Localizer.Get("m2_detail_disabled", item.Title, reason);
                RoundtableDiagnostics.Log($"{_req.LogTag} 点击不可选项「{item.Title}」：{reason}");
                return;
            }

            _detailId = item.Id;
            if (_req.MultiSelect)
            {
                if (_selected.Contains(item.Id)) _selected.Remove(item.Id);
                else _selected.Add(item.Id);
            }
            else
            {
                _selected.Clear();
                _selected.Add(item.Id);
            }

            RenderPage();
            RoundtableDiagnostics.Log($"{_req.LogTag} {( _req.MultiSelect ? "勾选" : "选中")}「{item.Title}」"
                + $"，已选 {_selected.Count} 项");
        }

        private static void OnPrimaryRequested()
        {
            // —— 数字输入模式：主按钮 = 提交这个数值 ——
            if (_number != null)
            {
                int value = _value;
                var onConfirm = _number.OnConfirm;
                RoundtableDiagnostics.Log($"{_req.LogTag} 数字输入确认：{value}");
                DetachEvents();
                CloseInternal();
                if (onConfirm != null) _pendingHandoff = () => onConfirm(value);
                return;
            }

            if (_selected.Count == 0)
            {
                _vm.Detail = Localizer.Get("m2_detail_pick_first");
                RoundtableDiagnostics.Notify(Localizer.Get("m2_notify_none_selected"));
                return;
            }

            var picks = new List<string>(_selected);
            var confirm = _req.OnConfirm;
            RoundtableDiagnostics.Log($"{_req.LogTag} 提交选择：{string.Join(" / ", picks)}");
            DetachEvents();
            CloseInternal();
            if (confirm != null) _pendingHandoff = () => confirm(picks);
        }

        private static void OnCancelRequested()
        {
            var cancel = _req?.OnCancel;
            RoundtableDiagnostics.Log($"{_req?.LogTag} 取消");
            DetachEvents();
            CloseInternal();
            if (cancel != null) _pendingHandoff = cancel;
        }

        // ———— 数字输入（第二套组件：自绘数字键盘）————

        private static void OnDigitRequested(int digit)
        {
            if (_number == null) return;
            int next = _value * 10 + digit;
            // 非负、且不越过上限；越界则直接取上限（而不是忽略这次按键——玩家按了没反应最恼人）
            if (next < 0 || next > _number.Max) next = _number.Max;
            SetNumberValue(next);
        }

        private static void OnBackspaceRequested()
        {
            if (_number == null) return;
            SetNumberValue(_value / 10);
        }

        private static void OnClearRequested()
        {
            if (_number == null) return;
            // 清空回**下限**（不是回 0）：竞标出价的合法下限就是"当前最高价 +1"，回 0 反而非法
            SetNumberValue(_number.Min);
        }

        private static void OnStepRequested(int unit)
        {
            if (_number == null) return;
            // 传进来的是"步进单位"：绝对值 10 = 大档、1 = 小档（见 M2ChoiceViewModel 的命令注释）
            int magnitude = Math.Abs(unit) == 10 ? _number.StepLarge : _number.StepSmall;
            SetNumberValue(_value + Math.Sign(unit) * magnitude);
        }

        private static void SetNumberValue(int value)
        {
            _value = Clamp(value, _number.Min, _number.Max);
            _vm.InputText = Format(_value);
            _vm.Detail = PreviewText();
        }

        /// <summary>详情带文案：优先用页面给的纯函数预览，没有则退回请求自带的提示。</summary>
        private static string PreviewText()
        {
            string preview = _number?.Preview != null ? _number.Preview(_value) : null;
            return string.IsNullOrEmpty(preview) ? _req.FootNote : preview;
        }

        private static string BuildRangeHint(M2NumberInputSpec spec)
        {
            string hint = Localizer.Get("m2_range_hint", spec.Min, spec.Max);
            if (spec.StepSmall != 0 || spec.StepLarge != 0)
                hint += Localizer.Get("m2_range_step", spec.StepSmall, spec.StepLarge);
            // ⚠ 文案避开 ⌫ 之类的符号字形（简体中文映射到楷体，符号未必有字形 ⇒ 显示成方框）
            return hint + Localizer.Get("m2_range_foot");
        }

        private static int Clamp(int v, int min, int max)
            => v < min ? min : (v > max ? max : v);

        private static string Format(int v) => v.ToString("N0");

        private static void OnPrevPageRequested()
        {
            if (_page <= 0) return;
            _page--;
            RenderPage();
        }

        private static void OnNextPageRequested()
        {
            if (_page >= PageCount(_req) - 1) return;
            _page++;
            RenderPage();
        }

        // ———— 渲染 ————

        /// <summary>把当前页写进 VM（开屏前调用一次；翻页 / 选中变化时再调）。</summary>
        private static void RenderPage()
        {
            int total = _req.Items.Count;
            int pages = PageCount(_req);
            if (_page >= pages) _page = pages - 1;
            if (_page < 0) _page = 0;

            for (int i = 0; i < SlotsPerPage; i++)
            {
                int index = _page * SlotsPerPage + i;
                if (index >= total)
                {
                    // 末页空缺槽：IsVisible=false（不占位、不接收事件）
                    _vm.SetSlot(i, "", " ", M2ChoicePalette.RowFill, false);
                    continue;
                }

                var item = _req.Items[index];
                bool selected = _selected.Contains(item.Id);
                string fill = !item.Enabled ? M2ChoicePalette.RowFillDisabled
                            : selected ? M2ChoicePalette.RowFillSelected
                            : M2ChoicePalette.RowFill;
                string title = (selected ? M2ChoicePalette.SelectedMark : "") + item.Title;
                _vm.SetSlot(i, title, string.IsNullOrEmpty(item.Hint) ? " " : item.Hint, fill, true);
            }

            var sb = new StringBuilder();
            if (pages > 1) sb.Append(Localizer.Get("m2_page_of", _page + 1, pages));
            sb.Append(Localizer.Get("m2_total_items", total));
            if (_req.MultiSelect) sb.Append(Localizer.Get("m2_selected_count", _selected.Count));
            _vm.SubRight = sb.ToString();

            _vm.Detail = BuildDetail();
        }

        /// <summary>详情带：碰过的那一项优先，否则显示请求自带的操作提示。</summary>
        private static string BuildDetail()
        {
            if (string.IsNullOrEmpty(_detailId)) return _req.FootNote;

            var item = _req.Items.Find(x => x.Id == _detailId);
            if (item == null) return _req.FootNote;

            if (!string.IsNullOrEmpty(item.Detail)) return item.Detail;
            if (!string.IsNullOrEmpty(item.Hint)) return $"{item.Title} —— {item.Hint}";
            return item.Title;
        }

        private static M2ChoiceItem ItemAtSlot(int slot)
        {
            if (slot < 0 || slot >= SlotsPerPage) return null;
            int index = _page * SlotsPerPage + slot;
            if (index < 0 || index >= _req.Items.Count) return null;
            return _req.Items[index];
        }

        private static int PageCount(M2ChoiceRequest req)
        {
            if (req?.Items == null || req.Items.Count == 0) return 1;
            return (req.Items.Count + SlotsPerPage - 1) / SlotsPerPage;
        }

        // ———— 开 / 关 ————

        private static void DetachEvents()
        {
            if (_vm == null) return;
            _vm.ChoiceRequested -= OnChoiceRequested;
            _vm.PrimaryRequested -= OnPrimaryRequested;
            _vm.CancelRequested -= OnCancelRequested;
            _vm.PrevPageRequested -= OnPrevPageRequested;
            _vm.NextPageRequested -= OnNextPageRequested;
            _vm.DigitRequested -= OnDigitRequested;
            _vm.BackspaceRequested -= OnBackspaceRequested;
            _vm.ClearRequested -= OnClearRequested;
            _vm.StepRequested -= OnStepRequested;
        }

        private static void CloseInternal()
        {
            Host.Close();
            _vm = null;
            _req = null;
            _selected.Clear();
            _detailId = null;
            _page = 0;
            _number = null;
            _value = 0;
        }
    }
}
