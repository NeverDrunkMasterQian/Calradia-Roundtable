using System;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M2 自绘界面的**通用挂层控制器**（2026-09-12 全套 UI 重建时抽出）。
    ///
    /// 为什么要有它：M1/M2 已经把"怎么把一屏 Gauntlet 界面挂到地图屏上"踩完了，
    /// 结论全部集中在 <see cref="M2CouncilSelectScreen"/> 里；重建其余十个界面时若各抄一遍，
    /// 会出现"十套挂层写法"——正是本轮要消灭的不统一。故把这段**与内容无关**的机械动作抽到这里，
    /// 各界面（M2Choice / 后续各页）只保留"自己的数据与交互"。
    ///
    /// 抄自 M2 的实证结论（改动前先读 `M2CouncilSelect.xml` 头部注释与 `代码规范.md` §十二）：
    ///   · **挂层而非推屏**：`PushScreen` 压住的地图屏会隔帧渲染（背景 20-30Hz 闪烁）；
    ///     原版背包 / 编队 / 逃跑菜单也全是往地图屏挂 `GauntletLayer`。
    ///   · **层序 500**：压过地图名牌与百科层 310。
    ///   · **`SetInputRestrictions()` 无参**：等价 `(true, All)`，其 IL 会顺带 `SetMouseVisibility`。
    ///   · **全屏遮罩必须接受事件**（prefab 侧，见各 prefab 的 M2Overlay 注释）；
    ///     地图点击闸门是 `ScreenManager.FirstHitLayer == SceneLayer`。
    ///   · **带前缀的精灵类别要显式加载**（如 `ui_kingdom`），且必须**在 LoadMovie 之前**；
    ///     未加载 ⇒ 相关贴图静默渲染为空。
    ///     ⚠ `LoadSpriteCategory` 对**未知类别名会抛 NRE**（不是返回 null），必须 try/catch。
    ///   · **摘层失败不得拖垮游戏**：宿主屏可能在挂层期间被弹掉（进城内菜单等），
    ///     故 RemoveLayer 一律 try/catch（历史上"界面开着进城镇"就是这条路径）。
    ///
    /// 用法（每个"自绘屏"持有一个实例）：
    /// <code>
    /// private static readonly M2LayerHost Host = new M2LayerHost("[议事单]", "M2ChoiceLayer");
    /// Host.Open("M2Choice", vm);          // 开
    /// if (Host.PollEscape()) { ... }       // 每帧轮询 ESC（挂层模式没有 ScreenBase.OnFrameTick）
    /// Host.Close();                        // 关
    /// </code>
    /// </summary>
    public sealed class M2LayerHost
    {
        /// <summary>日志前缀（各界面自己给，便于多屏排查时区分）。</summary>
        private readonly string _tag;

        /// <summary>层名（同一时刻只应有一个同名的活动层）。</summary>
        private readonly string _layerName;

        /// <summary>层序：500 压过地图名牌与百科层（310）。</summary>
        private readonly int _order;

        private ScreenBase _hostScreen;
        private GauntletLayer _layer;
        private SpriteCategory _spriteCategory;

        /// <summary>开屏前的战役时间流速（用于关屏时还原）；null = 本次没有暂停过。</summary>
        private TaleWorlds.CampaignSystem.CampaignTimeControlMode? _savedTimeControl;

        /// <summary>当前是否已挂层（Open 成功到 Close 之间为 true）。</summary>
        public bool IsOpen { get; private set; }

        public M2LayerHost(string tag, string layerName, int order = 500)
        {
            _tag = tag;
            _layerName = layerName;
            _order = order;
        }

        /// <summary>
        /// 挂层并加载 prefab。返回 false 表示没挂上（调用方据此决定是否回退原生弹窗）。
        /// </summary>
        /// <param name="movieName">`GUI/Prefabs/` 下的文件名（不含扩展名），必须与 prefab 文件同名。</param>
        /// <param name="viewModel">数据源；**所有** FillBar 类初值须在调用前写好。</param>
        /// <param name="spriteCategoryName">可空：带前缀的精灵类别（如 `ui_kingdom`），在 LoadMovie 之前加载。</param>
        public bool Open(string movieName, ViewModel viewModel, string spriteCategoryName = null,
                         bool pauseCampaign = true)
        {
            if (IsOpen)
            {
                RoundtableDiagnostics.LogError($"{_tag} 开屏被拒：本界面已打开");
                return false;
            }
            if (viewModel == null)
            {
                RoundtableDiagnostics.LogError($"{_tag} 开屏被拒：viewModel 为 null");
                return false;
            }

            var host = ScreenManager.TopScreen;
            if (host == null)
            {
                RoundtableDiagnostics.LogError($"{_tag} 开屏被拒：TopScreen 为 null（自绘界面只在地图屏上可用）");
                return false;
            }

            try
            {
                _hostScreen = host;
                _layer = new GauntletLayer(_layerName, _order, false);
                _layer.IsFocusLayer = true;
                _hostScreen.AddLayer(_layer);

                // 输入接通：无参重载等价 (true, All) —— 鼠标可见性由它负责，不再另设
                _layer.InputRestrictions.SetInputRestrictions();

                if (!string.IsNullOrEmpty(spriteCategoryName))
                {
                    try
                    {
                        _spriteCategory = UIResourceManager.LoadSpriteCategory(spriteCategoryName);
                    }
                    catch (Exception ex)
                    {
                        // 未知类别名会抛 NRE；这里留痕后继续（贴图缺失只会渲染为空，不该整屏开不出来）
                        RoundtableDiagnostics.LogError(
                            $"{_tag} 精灵类别 {spriteCategoryName} 加载失败：{ex.GetType().Name}: {ex.Message}");
                    }
                }

                _layer.LoadMovie(movieName, viewModel);
                IsOpen = true;

                // ⚠ 与原生弹窗行为对齐（2026-09-12）：原生 `MultiSelectionInquiryData` /
                //   `TextInquiryData` 都是**暂停游戏**的（ShowMultiSelectionInquiry 的 pause 参数为 true），
                //   而自绘层只是"挂一层"，默认**不会**暂停——世界会照常推进（AI 行动、季节流逝），
                //   玩家在决策时挨打。迁移不该改变这条语义，故这里显式暂停，并在摘层时还原原流速。
                if (pauseCampaign) PauseCampaign();
                RoundtableDiagnostics.Log($"{_tag} 已挂层：宿主={host.GetType().Name}，层={_layerName}，movie={movieName}");
                return true;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"{_tag} 挂层失败：{ex.GetType().Name}: {ex.Message}");
                Close();   // 挂了一半（层已加、movie 没加载）也要摘干净
                return false;
            }
        }

        /// <summary>把战役时间流速压到 Stop 并记住原值（任一环节失败都只留痕，不影响界面本身）。</summary>
        private void PauseCampaign()
        {
            try
            {
                var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
                if (campaign == null) return;
                _savedTimeControl = campaign.TimeControlMode;
                campaign.TimeControlMode = TaleWorlds.CampaignSystem.CampaignTimeControlMode.Stop;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"{_tag} 暂停战役时间失败：{ex.GetType().Name}: {ex.Message}");
                _savedTimeControl = null;
            }
        }

        /// <summary>还原开屏前的战役时间流速（未暂停过则什么都不做）。</summary>
        private void RestoreCampaignTime()
        {
            if (_savedTimeControl == null) return;
            try
            {
                var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
                if (campaign != null) campaign.TimeControlMode = _savedTimeControl.Value;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"{_tag} 还原战役时间失败：{ex.GetType().Name}: {ex.Message}");
            }
            _savedTimeControl = null;
        }

        /// <summary>摘层（幂等：未开时调用无副作用）。</summary>
        public void Close()
        {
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
                RoundtableDiagnostics.LogError($"{_tag} 摘层异常：{ex.GetType().Name}: {ex.Message}");
            }

            RestoreCampaignTime();
            _layer = null;
            if (_spriteCategory != null)
            {
                try { _spriteCategory.Unload(); }   // 对称卸载（照抄原版 OnDeactivate 生命周期）
                catch (Exception ex) { RoundtableDiagnostics.LogError($"{_tag} 精灵类别卸载异常：{ex.Message}"); }
                _spriteCategory = null;
            }
            _hostScreen = null;
            IsOpen = false;
        }

        /// <summary>
        /// 轮询全局 ESC（挂层模式没有 ScreenBase.OnFrameTick，只能在每帧 tick 里查）。
        /// 返回 true 表示"本帧因 ESC 关闭了界面"，调用方据此执行取消回调。
        /// </summary>
        public bool PollEscape()
        {
            if (!IsOpen) return false;
            if (!TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.Escape)) return false;

            Close();
            return true;
        }
    }
}
