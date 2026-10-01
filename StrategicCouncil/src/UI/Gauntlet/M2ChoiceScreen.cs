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

        /// <summary>
        /// 帧号（2026-09-21 新增）：由 <see cref="BeginFrame"/> 每帧 +1，`RoundtableSubModule.OnApplicationTick`
        /// **最开头**调用。仅用于 <see cref="_pendingFrame"/> 的"下一帧才落地"判定。
        /// </summary>
        private static int _frame;

        /// <summary>
        /// 本次登记**允许落地**的帧号（= 登记时的 <see cref="_frame"/> + 1）。
        ///
        /// 存在理由（2026-09-21 修 · 时序硬伤）：tick 里"先登记、后挂层"是**同一个 tick 内顺序执行**的
        /// （`PrivyCouncilUI.ProcessPending` 在 tick 第 203 行登记，`M2ChoiceScreen.ProcessPending` 在
        /// 第 226 行消费），于是"延后到下一帧"这句注释从来没真正成立过 —— 挂层与触发它的那一步同帧完成，
        /// 正是本类注释开头警告的"同帧挂层会互踩"。钉住帧号后，同帧登记一律等到下一帧才挂层。
        /// </summary>
        private static int _pendingFrame;

        /// <summary>
        /// **清理跨战局的界面静态残留**（P3 §6.4 · 2026-10-01 交叉审核；由
        /// <see cref="CalradiaRoundtable.Core.RoundtableSessionReset"/> 在换局/读档时调用）。
        ///
        /// 不清的后果：`_req` / `_vm` / `_pendingHandoff` 是**静态**的 ⇒ 换局后可能把**上一局的回调**
        /// （绑着旧战局的 `Kingdom` / `Clan`）在**新局**里执行一次。`CloseInternal()` 已负责摘层与清
        /// `_pendingOpen/_pendingReq/_pendingHandoff`（2026-10-01 补），这里再复位帧号与其"允许落地"的帧号，
        /// 免得新局首帧被旧局的 `_pendingFrame` 判定卡一下。
        /// </summary>
        public static void ResetSessionStatics()
        {
            try { CloseInternal(); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[会话] 共用选择屏清理失败（已跳过）：{ex.GetType().Name}: {ex.Message}");
            }
            _frame = 0;
            _pendingFrame = 0;
        }

        /// <summary>界面是否已挂上（供外部判断，如防止叠加弹窗）。</summary>
        public static bool IsOpen => Host.IsOpen;

        /// <summary>
        /// 由 `RoundtableSubModule.OnApplicationTick` **每帧最开头**调用：推进帧号。
        /// 必须早于本 tick 内任何 <see cref="Request"/>，否则"下一帧"会被判成本帧。
        /// </summary>
        public static void BeginFrame() => _frame++;

        /// <summary>
        /// **被受理的请求计数**（**P0-1 · 2026-10-01 交叉审核补**）。
        ///
        /// 本屏是**全 MOD 二十多个入口共用**的单例；`Request` 在"屏已开 / 已有挂起请求"时**静默拒收**。
        /// 调用方若在此前就置了自己的 `_showing = true`，被拒后**不会再有任何回调**来复位它
        /// ⇒ 该入口在**本次存档内永久打不开**（`DefenseRequestUI` 队列还会因此永不推进）。
        ///
        /// 用法：调用方**调用前后比对本计数** —— 没变即"这次请求没交出去"，保持未置位、下帧重试。
        /// （等价于"让 `Request` 返回 bool"，但不必改六个 `ShowXxx` 的签名。）
        /// </summary>
        public static int AcceptedCount { get; private set; }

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
            _pendingFrame = _frame + 1;   // 同帧登记 → 强制等到下一帧才挂层（见 _pendingFrame 注释）
            AcceptedCount++;              // **P0-1（2026-10-01 交叉审核）**：受理计数（见属性注释）
            RoundtableDiagnostics.Log(
                $"{request.LogTag} 选择界面已登记（{request.Items?.Count ?? 0} 项），落地帧 {_pendingFrame}（当前 {_frame}）");
        }

        /// <summary>
        /// 由 `RoundtableSubModule.OnApplicationTick` 每帧驱动：落地开屏请求。
        ///
        /// **2026-09-21 加固（本方法此前是整条 M2 链上唯一没有护栏的一环）**：
        /// 它原本裸奔 —— `new M2ChoiceViewModel()` / `SetHeader` / `RenderPage` 任何一处抛出，
        /// 都会冒泡进 `OnApplicationTick`，**中断该帧后续全部逻辑**（含 `SettingsPersistence.Tick()`），
        /// 并且在 `council_debug.log` 里**一行痕迹都不留**（故障当次即表现为"日志断在上一行、界面没了"）。
        /// 这与 `UiPort` 明示的"UI 异常一律不得中断推演"口径相违。现补齐：
        ///   · 整段包 try/catch，异常必留痕（`LogError` 不受「详细日志」开关控制）；
        ///   · 装配完成 / 即将挂层 处埋一条**关键分界日志**——崩在"装配完成"之前是虚拟机装配问题，
        ///     在"装配完成"之后仍无"已挂层 / 挂层失败"，则崩在 `M2LayerHost.Open` 内部或其前置检查。
        /// </summary>
        public static void ProcessPending()
        {
            if (!_pendingOpen) return;

            // ⚠ 时序硬伤（2026-09-21 修）：登记与挂层可能落在**同一帧**（tick 内先 Request 后本方法），
            //   与原注释"延后到下一帧执行"不符。未到允许落地的帧号就原样留着，等下一帧再来。
            if (_frame < _pendingFrame) return;

            _pendingOpen = false;

            var req = _pendingReq;
            _pendingReq = null;
            if (req == null) return;

            try
            {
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

                // 关键分界：这行之后的失败只可能来自事件订阅或挂层本身（见方法注释）
                RoundtableDiagnostics.LogError(
                    $"{req.LogTag} 装配完成（{req.Items?.Count ?? 0} 项 / {pages} 页），即将挂层");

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
                    // 挂层失败（TopScreen 不是地图屏等）：摘干净，并**把"取消"交回调用方**。
                    // ⚠️ **P0-1（2026-10-01 交叉审核）**：请求此时已算"**已受理**"（`AcceptedCount++`），
                    //    但屏没开 ⇒ **永远不会有 OnConfirm/OnCancel** ⇒ 调用方若已置 `_showing` 就**永久卡死**
                    //    （本次存档内该入口再也打不开）。故必须回调取消口，与 ESC 分支同规：
                    //    挂到**下一帧**执行，避免同帧摘层/开层互踩。
                    RoundtableDiagnostics.LogError($"{req.LogTag} 选择界面挂层失败（已回调取消口，避免调用方卡住）");
                    var cancelOnMountFail = req.OnCancel;
                    CloseInternal();
                    if (cancelOnMountFail != null) _pendingHandoff = cancelOnMountFail;
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"{req.LogTag} 选择界面开屏异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                CloseInternal();
            }
        }

        /// <summary>
        /// 由 `RoundtableSubModule.OnApplicationTick` 每帧驱动：ESC 轮询 + 执行挂起的交接。
        /// </summary>
        public static void ProcessPendingHandoff()
        {
            // **P2-15（2026-10-01 交叉审核）**：**宿主脱落检测** —— 若原版把宿主屏弹掉（换屏 / 原生接管），
            // 本层随之消失，而 `Host.IsOpen` 仍是 true：此后帧处理与 ESC 轮询全部提前返回，
            // `CloseInternal()`（**唯一**还原战役时间之处）**永远不会被走到** ⇒ 战役时间可能**永久停在 `Stop`**。
            // 这里每帧核对一次（连续两帧确认才收口，避开刚挂层时的瞬时假阳性），按"取消"处理。
            if (Host.IsOpen && Host.ConfirmDetached())
            {
                RoundtableDiagnostics.LogError(
                    $"{_req?.LogTag} 宿主屏已脱落（层不在宿主上）⇒ 按取消收口，并还原战役时间");
                var detachedReq = _req;
                if (detachedReq != null) DetachEvents();
                var detachedCancel = detachedReq?.OnCancel;
                CloseInternal();
                if (detachedCancel != null) _pendingHandoff = detachedCancel;
                return;
            }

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
            if (handoff == null) return;

            // 护栏（2026-09-21）：交接回调直接驱动业务（如 Route → 开下一屏 / 触发圆桌会议），
            // 与 ProcessPending 同源——异常必须留痕，不得冒泡进 OnApplicationTick。
            try
            {
                handoff();
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"{_req?.LogTag} 交接回调异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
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
            // **P3 §6.3（2026-10-01）**：**把挂起项一并清掉** —— 原先只摘层、不动 `_pendingOpen`/`_pendingHandoff`，
            // 而 ESC 分支与挂层失败分支都会在 `CloseInternal()` **之后**再设 `_pendingHandoff`（顺序安全）；
            // 不清的话，上一位"待交接的取消回调"会在后续某一帧被消费 ⇒ 连按两次 ESC 可能多开一屏。
            _pendingOpen = false;
            _pendingReq = null;
            _pendingHandoff = null;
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
