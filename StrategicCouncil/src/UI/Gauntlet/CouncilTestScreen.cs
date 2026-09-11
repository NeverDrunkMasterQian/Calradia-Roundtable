using System.Text;
using TaleWorlds.Library;   // InputUsageMask 在此（已反射确认，不在 TaleWorlds.InputSystem）
using CalradiaRoundtable.Core;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.ScreenSystem;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M1 连通性测试屏幕（2026-09-11）。
    ///
    /// 这是本 MOD 的第一块自绘 Gauntlet 界面，唯一目的是**验证链路**：
    ///   prefab 扫描 → ScreenBase 挂 GauntletLayer → ViewModel 绑定 → 按钮回调 → 正常关闭。
    ///
    /// 关键 API 均已反射本机程序集确认（不靠记忆）：
    ///   · <c>ScreenBase</c> 为抽象类，<c>OnInitialize/OnFinalize</c> 是 <c>protected virtual</c>；
    ///   · <c>GauntletLayer(string name, int localOrder, bool shouldClear)</c>；
    ///   · <c>GauntletLayer.LoadMovie(string movieName, ViewModel dataSource)</c>，
    ///     其中 movieName 对应 prefab **文件名**（`GUI/Prefabs/CouncilTest.xml` → `"CouncilTest"`）；
    ///   · <c>ScreenManager.PushScreen(ScreenBase)</c> / <c>PopScreen()</c> 为静态方法。
    ///
    /// 此处**不用** `ViewCreatorManager.CreateScreenView`：本机程序集里没有该类型，
    /// 而 <c>ScreenBase</c> 自带无参构造函数，直接 new 即可，少一层依赖。
    /// </summary>
    public class CouncilTestScreen : ScreenBase
    {
        /// <summary>与 `GUI/Prefabs/CouncilTest.xml` 的文件名一致。</summary>
        private const string MovieName = "CouncilTest";

        private GauntletLayer _layer;
        private CouncilTestViewModel _viewModel;

        private static bool _pendingOpen;

        /// <summary>输入诊断节流计时（0.25 秒刷一次界面读数）。</summary>
        private float _diagTimer;

        /// <summary>全局左键按下计数：只读全局输入，不受层焦点影响，用来证明"点击确实发生了"。</summary>
        private int _leftClickCount;

        /// <summary>
        /// 请求打开测试界面。**只登记、不当场推屏**——触发点在问询回调里，
        /// 与问询关闭同帧推屏容易互相踩到；挂到下一帧处理是本项目既有的惯例
        /// （见 RoundtableUI.ShowInquiryNextFrame 等）。
        /// </summary>
        public static void Request()
        {
            _pendingOpen = true;
        }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            if (!_pendingOpen) return;
            _pendingOpen = false;

            try
            {
                ScreenManager.PushScreen(new CouncilTestScreen());
                RoundtableDiagnostics.Log("[M1] 自绘界面已推屏");
            }
            catch (System.Exception ex)
            {
                // 失败必须留痕：这是 M1 唯一要判定的事，静默失败就等于白测一轮
                RoundtableDiagnostics.LogError(
                    $"[M1] 自绘界面打开失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();

            _viewModel = new CouncilTestViewModel(
                "卡拉狄亚圆桌会议 · 自绘界面连通性测试",
                BuildBodyText(),
                "关闭");
            _viewModel.CloseRequested += OnCloseRequested;

            _layer = new GauntletLayer("CouncilTestLayer", 1, false);
            _layer.IsFocusLayer = true;
            AddLayer(_layer);

            // —— 输入接通（2026-09-11 三次实测修正）——
            // ⚠ 更正上一轮的错误结论：早先注释断言"`SetInputRestrictions` 第二参是阻断语义，
            //   传 `InputUsageMask.All` 会把点击全挡在层外"——**该结论已被反射证伪**：
            //     · `SetInputRestrictions` 不在 `ScreenLayer` 上，而在
            //       `TaleWorlds.ScreenSystem.InputRestrictions` 上；
            //     · 签名为 `SetInputRestrictions(bool isMouseVisible = true, InputUsageMask mask = All)`，
            //       IL 只做 `set_InputUsageMask` + `SetMouseVisibility`；
            //       故"**无参**"与"传 `(true, All)`"**完全等价**——两轮实测的输入限制状态
            //       本来就一模一样，它**不是**点击失效的原因，别再从这条线索改。
            //   · 枚举全貌：`Invalid=0 | MouseButtons=1 | MouseWheels=2 | Mouse=3 |
            //     Keyboardkeys=4 | All=7 | BlockEverythingWithoutHitTest=8`
            //     （最后一项供遮挡层用，与本例无关）。保持放行全部类别。
            //   ① 取焦点须在 **OnActivate**：OnInitialize 时屏幕尚未推入完成，
            //      此刻 `TrySetFocus` 不生效（官方模板即在 OnActivate 取、OnDeactivate 还）。
            // 另：`MouseVisible = true` 在本机 v1.5.2 上实测必要（不设则光标不出现），保留。
            MouseVisible = true;
            _layer.InputRestrictions.SetInputRestrictions();

            _layer.LoadMovie(MovieName, _viewModel);
        }

        /// <summary>屏幕推入/激活后才取焦点（对齐官方模板：焦点在 OnActivate 取、OnDeactivate 还）。</summary>
        protected override void OnActivate()
        {
            base.OnActivate();
            if (_layer != null)
            {
                ScreenManager.TrySetFocus(_layer);
                RoundtableDiagnostics.Log(
                    $"[M1] OnActivate：TrySetFocus 后 FocusedLayer={Describe(ScreenManager.FocusedLayer)}"
                    + $" isTop={ScreenManager.TopScreen == this} layerActive={_layer.IsActive}");
            }
            else
            {
                RoundtableDiagnostics.LogError("[M1] OnActivate 时 _layer 为 null —— 层没建起来，输入必然不通");
            }
        }

        protected override void OnDeactivate()
        {
            base.OnDeactivate();
            RoundtableDiagnostics.Log("[M1] OnDeactivate");
            if (_layer != null)
            {
                _layer.IsFocusLayer = false;
                ScreenManager.TryLoseFocus(_layer);
            }
        }

        protected override void OnFinalize()
        {
            RoundtableDiagnostics.Log("[M1] OnFinalize");
            if (_viewModel != null) _viewModel.CloseRequested -= OnCloseRequested;
            if (_layer != null)
            {
                RemoveLayer(_layer);
                _layer = null;
            }
            _viewModel = null;
            MouseVisible = false;

            base.OnFinalize();
        }

        /// <summary>
        /// 输入诊断（**读数直接印在界面上**）＋ ESC 兜底退出。
        ///
        /// 为什么放到屏幕上而不只写日志：鼠标点不动时"点击根本没进 VM"，日志里注定没有
        /// 点击行，只能靠翻文件猜；而界面内容一定渲染得出来（已实测），所以把决定输入
        /// 归属的那几个开关直接显示出来，念一行即可定位。
        ///
        /// 字段（`1`=真 `0`=假）：
        ///   top   本屏是否 ScreenManager.TopScreen（0 = 输入发给别的屏了）
        ///   focus ScreenManager.FocusedLayer 是否本层（0 = 焦点被别人抢走）
        ///   in    ScreenLayer.IsFocusedOnInput() —— ⚠ **已证伪为无效读数，可忽略**。
        ///         基类 `ScreenLayer` 的这方法 IL 只有 2 字节（`16 2A` = `ldc.i4.0; ret`，写死 false），
        ///         是 virtual，实际执行的是 `GauntletLayer` 的重写版本，其 IL 解出来是：
        ///           `return !(UIContext.EventManager.FocusedWidget is EditableTextWidget);`
        ///         即"Gauntlet 当前焦点**不在可编辑文本框上**"。本界面里没有任何 EditableTextWidget，
        ///         这里读到 0 只说明 Gauntlet 里有个**残留的 EditableTextWidget 占着焦点**
        ///         （多半是开界面前那个问询框留下的），**与鼠标点击能否送达无关**。
        ///         教训：探针字段必须先确认它的真实语义，否则会把人往错方向带一整轮。
        ///   mouse `_layer.Input.IsMouseButtonAllowed` —— 层自己的鼠标键放行开关，
        ///         由 `ScreenLayer.ProcessEvents()` 依 `_usedInputs` 设置（IL 实证）；
        ///         为 0 即"鼠标键没送到本层的 Gauntlet 上下文"
        ///   hit   此刻光标位置上的 `_layer.HitTest(pointerPosition)` —— ScreenManager
        ///         正靠 HitTest 挑 `FirstHitLayer`（IL 实证），为 0 即"引擎认为光标不在本层上"
        ///   frm   `IsHitThisFrame`（引擎本帧判定）    me `Input.MouseOnMe`
        ///   ord   `ScreenOrderInLastFrame`（跨屏全局层排序序号）
        ///   clk   全局左键按下计数（证明"点击确实发生了"）
        ///   f     当前聚焦层名字（不是本层时，能看出被谁抢了）
        /// </summary>
        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);

            // 全局左键计数：只读全局输入，不依赖层是否拿到焦点。
            if (TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.LeftMouseButton))
            {
                _leftClickCount++;
                RoundtableDiagnostics.Log($"[M1] 全局检测到左键按下 #{_leftClickCount}");
            }

            _diagTimer += dt;
            if (_diagTimer >= 0.25f)
            {
                _diagTimer = 0f;
                UpdateDiagReadout();
            }

            // 兜底：无论按钮能不能点，都留一条确定能退出的路；
            // 全局 ESC 能生效即证明"输入事件本身可达"，据此把故障分成两类。
            if (TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.Escape))
            {
                RoundtableDiagnostics.Log("[M1] 收到 ESC（全局输入可达），执行 PopScreen");
                ScreenManager.PopScreen();
            }
        }

        /// <summary>把"输入归属"的各开关刷到界面上（字段含义见 OnFrameTick 注释）。</summary>
        private void UpdateDiagReadout()
        {
            if (_viewModel == null) return;

            if (_layer == null)
            {
                _viewModel.Diag = "layer=null，层没建起来";
                return;
            }

            bool isTop = ScreenManager.TopScreen == this;
            bool sameFocused = ScreenManager.FocusedLayer == _layer;
            bool focusedOnInput = _layer.IsFocusedOnInput();
            bool mouseAllowed = _layer.Input.IsMouseButtonAllowed;
            bool hitThisFrame = _layer.IsHitThisFrame;
            bool mouseOnMe = _layer.Input.MouseOnMe;
            int order = _layer.ScreenOrderInLastFrame;

            // 与 ScreenManager 挑 FirstHitLayer 用的是同一个判定：光标当前是否打在本层上。
            // 用**无参**重载 `HitTest()`：带参重载收 `System.Numerics.Vector2`（在未引用的
            // `System.Numerics.Vectors` 程序集里，编译期就会 CS0012），无参版等价且零新依赖。
            bool hitNow = false;
            try { hitNow = _layer.HitTest(); }
            catch { /* 取不到光标位置时保持 0，不影响其余读数 */ }

            ScreenLayer focused = ScreenManager.FocusedLayer;
            string focusedName = focused == null ? "<null>" : focused.Name;
            if (focusedName.Length > 14) focusedName = focusedName.Substring(0, 14);

            _viewModel.Diag =
                $"top={B(isTop)} focus={B(sameFocused)} in={B(focusedOnInput)} mouse={B(mouseAllowed)}"
                + $" hit={B(hitNow)} frm={B(hitThisFrame)} me={B(mouseOnMe)}"
                + $" ord={order} clk={_leftClickCount} hov={_viewModel.HoverCount} f={focusedName}";
        }

        private static string B(bool value)
        {
            return value ? "1" : "0";
        }

        private static string Describe(ScreenLayer layer)
        {
            return layer == null ? "<null>" : layer.Name;
        }

        private void OnCloseRequested()
        {
            RoundtableDiagnostics.Log("[M1] 关闭回调已到达 Screen，执行 PopScreen");
            ScreenManager.PopScreen();
        }

        /// <summary>
        /// 正文里塞入实时数据，顺带验证"ViewModel 能读到游戏状态"——
        /// 若这几行数字是真实的，说明链路不只是能显示静态文本。
        /// </summary>
        private static string BuildBodyText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("如果你能看到这个窗口，说明自绘界面链路已经打通。");
            sb.AppendLine();
            sb.AppendLine("已通过的环节：");
            sb.AppendLine("  1. prefab 扫描（GUI/Prefabs 自动加载，无需注册）");
            sb.AppendLine("  2. ScreenBase 推屏 + GauntletLayer 挂载");
            sb.AppendLine("  3. prefab 绑定（@Title / @Body 取到了 ViewModel 的值）");
            sb.AppendLine();
            sb.AppendLine("请再点一次下方按钮——能正常关闭，则按钮命令回调也通过。");
            sb.AppendLine();
            sb.AppendLine($"游戏状态读取测试：王国 {Kingdom.All.Count} 个");

            var player = Clan.PlayerClan;
            sb.AppendLine(player?.Kingdom != null
                ? $"  你效忠于：{player.Kingdom.Name}"
                : "  你目前没有效忠任何王国");

            return sb.ToString();
        }
    }
}
