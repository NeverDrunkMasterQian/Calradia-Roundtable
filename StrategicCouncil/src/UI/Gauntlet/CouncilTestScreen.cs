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
            _layer.LoadMovie(MovieName, _viewModel);

            // —— 输入接通（2026-09-11 首测暴露的问题）——
            // 只推屏而不开输入权限时，界面**能显示但鼠标不可见、按钮点不动**
            // （实测：靠切窗口能找回光标，按钮仍无响应）。
            // 三件缺一不可：
            //   ① 屏幕层声明鼠标可见（ScreenBase.MouseVisible）
            //   ② 本层允许鼠标输入（ScreenLayer.InputRestrictions）
            //   ③ 本层取得焦点（ScreenLayer.IsFocusLayer + ScreenManager.TrySetFocus）
            // 签名均已反射本机程序集确认：InputRestrictions.SetInputRestrictions(bool, InputUsageMask)。
            MouseVisible = true;
            _layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.All);
            _layer.IsFocusLayer = true;

            AddLayer(_layer);
            ScreenManager.TrySetFocus(_layer);
        }

        protected override void OnFinalize()
        {
            if (_viewModel != null) _viewModel.CloseRequested -= OnCloseRequested;
            if (_layer != null)
            {
                // 交还输入：不清掉的话，退出本界面后大地图会继续以为"有层在接管鼠标"
                _layer.IsFocusLayer = false;
                _layer.InputRestrictions.ResetInputRestrictions();
                RemoveLayer(_layer);
                _layer = null;
            }
            _viewModel = null;
            MouseVisible = false;

            base.OnFinalize();
        }

        private void OnCloseRequested()
        {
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
