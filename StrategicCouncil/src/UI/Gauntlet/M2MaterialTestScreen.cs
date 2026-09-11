using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M2 视觉可行性测试页（2026-09-12）——**只用于验可行性，不进正式流程**。
    ///
    /// 起因：M2 界面还有三处视觉差距，共同点是"原版大概没有现成资源"：
    ///   ① 材质质感（用户建议：纯色 + 花纹蒙版）
    ///   ② UI 边框的装饰（几何实现 ⇒ 自绘拼件）
    ///   ③ 展示面板四角的金属雕花包角（最难）
    /// 直接改正式界面去试成本太高（每次都要走完整开会流程），故单开一页"样片墙"，
    /// 把候选一次性摆出来实机看；确认可用后**回迁到 M2CouncilSelect.xml，本页再删**。
    /// 这是本项目 M1 既定的做法：先验证再铺开。
    ///
    /// ⚠ 架构照抄 M2 决议选择屏（2026-09-11 第二次迭代定案）：**不推屏，往地图屏挂层**。
    ///   PushScreen 会压得地图屏隔帧渲染，背景以 20-30Hz 闪烁（实测）；
    ///   层序同样取 500（压过地图名牌层与百科层 310）。
    /// ⚠ 与正式屏的一个区别：本页要用到 `Kingdom.*` 与 `Popup.*` 画刷，属 `ui_kingdom` 类别，
    ///   必须在 LoadMovie 之前显式 LoadSpriteCategory（否则文字/按钮渲染为空、不报错）。
    /// </summary>
    public class M2MaterialTestScreen
    {
        /// <summary>与 `GUI/Prefabs/M2MaterialTest.xml` 的文件名一致。</summary>
        private const string MovieName = "M2MaterialTest";

        private const string LayerName = "M2MaterialTestLayer";

        private static ScreenBase _hostScreen;
        private static GauntletLayer _layer;
        private static M2MaterialTestViewModel _viewModel;
        private static SpriteCategory _spriteCategory;

        private static bool _open;
        private static bool _pendingOpen;

        /// <summary>请求打开。**只登记、不当场挂层**——触发点在问询回调里，与问询关闭同帧会互踩。</summary>
        public static void Request()
        {
            _pendingOpen = true;
        }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动：落地开屏请求。</summary>
        public static void ProcessPending()
        {
            if (!_pendingOpen) return;
            _pendingOpen = false;

            try
            {
                Open();
                RoundtableDiagnostics.Log("[M2-样片] 视觉可行性测试页已挂到地图屏（层 " + LayerName + "）");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[M2-样片] 打开失败：{ex.GetType().Name}: {ex.Message}");
                Close();
            }
        }

        /// <summary>
        /// 由 SubModule 每帧驱动：ESC 轮询。挂层模式下没有 ScreenBase.OnFrameTick，
        /// 只能在这里查全局 ESC（与 M2 正式屏同款做法）。
        /// </summary>
        public static void ProcessPendingHandoff()
        {
            if (_open && TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.Escape))
            {
                RoundtableDiagnostics.Log("[M2-样片] ESC 关闭");
                Close();
            }
        }

        private static void Open()
        {
            var host = ScreenManager.TopScreen;
            if (host == null)
            {
                RoundtableDiagnostics.LogError("[M2-样片] 没有宿主屏（TopScreen 为 null）——只在地图上可用");
                return;
            }

            _viewModel = new M2MaterialTestViewModel(
                "M2 原生贴图候选墙 · 装饰件平滑化",
                "自建贴图已证不通（模块 GUI/SpriteParts 不被注册），改挑原生自带贴图："
                + "① 渐变类替换 3 条硬色带；② 实心圆角类替换阶梯倒角。每格标了 sprite 名。");
            _viewModel.CloseRequested += OnCloseRequested;

            _hostScreen = host;
            _layer = new GauntletLayer(LayerName, 500, false);
            _layer.IsFocusLayer = true;
            _hostScreen.AddLayer(_layer);

            _layer.InputRestrictions.SetInputRestrictions();
            // 文字画刷（Kingdom.* / Popup.*）属 ui_kingdom 类别，须在 LoadMovie 之前显式加载
            _spriteCategory = UIResourceManager.LoadSpriteCategory("ui_kingdom");
            // ⚠ 自建精灵（模块自带 GUI/SpriteParts）已实测**不可用**，此处不再尝试，结论留档：
            //   ① `UIResourceManager.LoadSpriteCategory("ui_roundtable")` 对**未知类别名**不是返回 null，
            //      而是**抛 NullReferenceException** —— 不兜住会打断整个 Open()，表现为"层加了又被摘掉、
            //      页面打不开"（2026-09-12 实测踩到，排查见 CHANGELOG）。
            //   ② 引擎只认 `GUI/GauntletUI/`（+ SpriteParts/SpriteSheets 两个路径属性），游戏自身 UI 图集
            //      打包在资源包里、不在磁盘上；模块往 GUI/SpriteParts 放散图**不会被扫描注册**。
            //   ③ 要让我们自己的贴图生效，得走官方资源包（.tpac）打包工具链，成本远超收益，放弃。
            //   ⇒ 装饰件的平滑化只能靠**原生自带贴图**（贴图边缘由 GPU 采样，天然抗锯齿）。


            _layer.LoadMovie(MovieName, _viewModel);
            _open = true;
        }

        private static void Close()
        {
            if (_viewModel != null) _viewModel.CloseRequested -= OnCloseRequested;

            try
            {
                if (_layer != null && _hostScreen != null && _hostScreen.HasLayer(_layer))
                {
                    _layer.IsFocusLayer = false;
                    ScreenManager.TryLoseFocus(_layer);
                    _hostScreen.RemoveLayer(_layer);
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[M2-样片] 摘层异常：{ex.GetType().Name}: {ex.Message}");
            }

            _layer = null;
            _viewModel = null;
            if (_spriteCategory != null)
            {
                _spriteCategory.Unload();
                _spriteCategory = null;
            }
            _hostScreen = null;
            _open = false;
        }

        private static void OnCloseRequested()
        {
            RoundtableDiagnostics.Log("[M2-样片] 关闭按钮回调已到达 Screen");
            Close();
        }
    }
}
