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
                // **2026-10-22 用户实测（"阵亡后选继承人，按钮能点但没用，流程还过了两三遍"）**：
                // **僵死自愈** —— `IsOpen = true` 而层已不在宿主上，是"宿主屏被原版弹掉"留下的
                // 单向死锁：层随宿主消失 ⇒ `Close()` 永远走不到 ⇒ `IsOpen` 永久为 true。
                // 旧实现对此只会打印"开屏被拒"并 return false，症状就是**功能点了没反应**；
                // 若层实际还留在屏上（带全屏输入限制），症状升级为**原版界面全部点不动**。
                // ⇒ 现在先判真相：层真的没了就复位状态、继续开屏；层还在就照旧拒绝。
                bool layerGone = _layer == null || _hostScreen == null || !_hostScreen.HasLayer(_layer);
                if (layerGone)
                {
                    RoundtableDiagnostics.LogError(
                        $"{_tag} ⚠️ 开屏自愈：`IsOpen` 仍为 true 但层已不在宿主上"
                        + $"（宿主={(_hostScreen == null ? "null" : _hostScreen.GetType().Name)}）"
                        + "⇒ 复位后重开（旧实现在这里直接拒绝，表现为「点了没反应」）");
                    _layer = null;
                    _hostScreen = null;
                    _orphaned = false;
                    IsOpen = false;
                    RestoreCampaignTime();
                }
                else
                {
                    RoundtableDiagnostics.LogError($"{_tag} 开屏被拒：本界面已打开");
                    return false;
                }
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

            // ⚠ 2026-09-21 补：**只判 null 不够**。本类注释早就写着"挂层失败（通常是 TopScreen 不是地图屏）"，
            //   但代码从未真的判断过屏的类型——TopScreen 完全可能是**对话屏 / 攻城结算屏 / 菜单屏**，
            //   往它们身上挂层会得到一个"立刻随宿主屏一起消失"的悬空层，随后访问即异常。
            //   **最典型的触发场景正是"刚打完攻城战就找领主开会"**：对话结束到地图屏复位之间有一两帧真空。
            //   ⚠ 不用 `host is MapScreen`：War Sails DLC 的地图屏类名是 `NavalMapScreen`（本 MOD 日志实测宿主
            //     即它，92 次挂层全在此屏上），未必是 `MapScreen` 的子类；按类型名后缀判定可同时覆盖两者，
            //     且**不引入对 DLC 程序集的强依赖**。
            if (!IsAllowedHost(host))
            {
                RoundtableDiagnostics.LogError(
                    $"{_tag} 开屏被拒：TopScreen={host.GetType().Name} 不是可挂屏（仅地图屏 / 家族界面）");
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

        /// <summary>**P2-15**：宿主脱落观察计数（**连续两帧确认**才收口，避开"刚 AddLayer、枚举尚未反映"的瞬时假阳性）。</summary>
        private int _detachedStrikes;

    /// <summary>
    /// **摘层失败、层可能仍留在宿主屏上**（**2026-10-22**）。此时 `_layer` 被刻意保留，
    /// 由后续 `Close()` / `ConfirmDetached()` 重试，绝不静默丢弃句柄。
    /// </summary>
    private bool _orphaned;

        /// <summary>
        /// **宿主屏是否仍挂着我方层**（**P2-15 / 2026-10-01 交叉审核**）。
        ///
        /// `IsOpen` 只是"本层认为自己是开的"；若原版流程把**宿主屏**弹掉（换屏 / 原生接管），
        /// 层会随之消失而 `IsOpen` 仍为 true ⇒ 帧处理与 ESC 轮询都提前返回、`Close()`（**唯一**还原
        /// 战役时间之处）永远走不到 ⇒ **战役时间可能被永久钉在 `Stop`**（世界不再推进）。
        /// </summary>
        public bool StillAttached
            => _layer != null && _hostScreen != null && _hostScreen.HasLayer(_layer);

        /// <summary>
        /// 连续两帧确认"宿主已脱落"才返回 true（供每帧交接处调用；调用方据此按取消收口）。
        /// 见 <see cref="StillAttached"/> 的说明。
        /// </summary>
        public bool ConfirmDetached()
        {
            // **2026-10-22**：摘层曾经失败过（`_orphaned`）⇒ 每帧顺手重试一次 `Close()`。
            // 层若已随宿主屏消失，这次重试会走正常路径把状态复位（幂等）；
            // 层若还在，重试只会再记一条"摘层失败"，不会更糟。
            if (_orphaned && _layer != null) Close();

            if (StillAttached) { _detachedStrikes = 0; return false; }
            _detachedStrikes++;
            return _detachedStrikes >= 2;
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
                // **2026-10-22 用户实测（"阵亡后选继承人，按钮能点但点了没用，而且流程过了两三遍"）**：
                // **摘层失败时绝不丢弃引用**。旧实现在这里 catch 完照样把 `_layer` 置 null ⇒
                // 层还挂在宿主屏上、却再也拿不到句柄 ⇒ 它带着 `IsFocusLayer = true` ＋
                // `SetInputRestrictions()`（**全屏输入接管**）永久留在 `MapState` 上 ⇒
                // **原版的一切点击（含"选定控制角色"的确认）全部被它吞掉**，
                // 而我们的日志里一行都没有（`已挂层` 走 `Log`，默认档位不写盘）。
                // ⇒ 现在：还原时间、保留 `_layer` / `_hostScreen`、`IsOpen` 保持 true，
                //    并把"失败"用 `LogError` 记下（不受日志档位影响），下一次 `Close()` 或
                //    `Open()` 的自愈分支会重试。
                // ⚠️ 只在**首次**记一条：`ConfirmDetached()` 会每帧重试，否则日志会被刷爆。
                if (!_orphaned)
                {
                    RoundtableDiagnostics.LogError(
                        $"{_tag} ⚠️ **摘层失败**（层可能残留在宿主屏上吞掉全部输入）："
                        + $"{ex.GetType().Name}: {ex.Message}");
                }
                RestoreCampaignTime();
                _orphaned = true;
                return;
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
            _orphaned = false;   // 成功摘净 ⇒ 复位"曾失败"标记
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

        /// <summary>
        /// 宿主屏是否地图屏（2026-09-21 新增）。
        ///
        /// 判据取**类型名后缀**而非 `is MapScreen`：原版地图屏是 `MapScreen`，War Sails DLC 的是
        /// `NavalMapScreen`（本项目日志实测宿主屏名），两者都以 `MapScreen` 结尾；用 `is` 判定则须
        /// 确认 DLC 屏是否继承 `MapScreen`，且若将来再出第三种命名会静默漏判。
        /// 代价是"任何以 MapScreen 结尾的屏都放行"——对"只在地图屏上挂 UI"这个用途足够。
        /// </summary>
        /// <summary>
        /// 当前这一刻能否挂自绘层（**2026-09-21 新增**）。
        ///
        /// 用途：某些自绘屏的**入口可能在非地图屏上触发**——最典型是家族会议（入口是"跟队伍里的同伴 /
        /// 族人说话"，多半发生在**据点菜单**里）。那条路径上，对话结束后回到的是**据点菜单屏**而不是
        /// 大地图，直接请求挂层会被 <see cref="IsMapScreen"/> 拒绝，表现为"点了没反应"。
        /// 调用方据此**保持挂起**，等玩家出城、TopScreen 变回地图屏时再开。
        /// </summary>
        public static bool CanOpenNow() => IsAllowedHost(ScreenManager.TopScreen);

        /// <summary>
        /// 该屏能否作为自绘层的宿主（**2026-09-21 二次订正**）。
        ///
        /// **为什么放宽到家族界面**：家族会议最自然的发起处就是"在**家族界面**里跟队伍内同伴说话"。
        /// 早先的做法是"**代为退出**家族界面再开议"（`ScreenManager.PopScreen()`）——**已实测导致卡死**：
        /// 拆屏会连带激活下一层（地图屏），而此刻地图屏刚 `HandleActivate/HandleResume`、**尚未稳住**，
        /// 紧接着往它身上挂层，画面就**定格在加载态**（2026-09-21 10:11 日志：`已代为退出这一层`
        /// 与 `已挂层：宿主=NavalMapScreen` 落在**同一秒**，随后按 ESC、日志再无一行）。
        ///
        /// **家族界面是可以安全宿主的**：它是**玩家主动打开的稳定屏**（不像对话屏 / 攻城结算屏那样
        /// 转瞬即逝），界面直接叠上去即可——**既不切屏、也不产生悬空层**；玩家关掉自绘层后仍留在家族界面。
        ///
        /// ⚠ 判据的本质是"**稳定屏**"：据点菜单同样稳定，但**出入口语义不同**
        /// （见 `ClanMeetingUI`：那里选"挂起、等玩家出城"而非代退），故**不**在此一并放行——
        /// "**能挂**"与"**该不该自动开**"是两件事，分开决定。
        /// </summary>
        /// <summary>
        /// **当下**是否可挂（**2026-10-04 · 否决权批次四**）：供"待表态"队列在交出请求**之前**探路 ——
        /// 宿主不可挂时（战斗／对话／攻城结算／菜单）**原地等**，不消耗请求、不刷日志；回到地图屏／家族屏再弹。
        /// 判据与 `Open` 内部**完全同源**（<see cref="IsAllowedHost"/>），不新增第二把尺。
        /// </summary>
        public static bool IsHostAllowedNow() => IsAllowedHost(ScreenManager.TopScreen);

        private static bool IsAllowedHost(ScreenBase screen)
            => IsMapScreen(screen) || IsClanScreen(screen);

        /// <summary>
        /// 宿主屏是否**家族界面**（原版 `GauntletClanScreen` / War Sails DLC `NavalGauntletClanScreen`；
        /// 判据同 <see cref="IsMapScreen"/>，取类型名后缀）。
        ///
        /// 它只被 <see cref="IsAllowedHost"/> 用来**放行这一类宿主**——**仅用于"判断能不能挂"**。
        /// ⚠️ **不要**据此写"代玩家退出这一层"的代码：那条路（`ScreenManager.PopScreen()`）
        /// 已于 2026-09-21 实测导致**画面卡在加载态**，细节见 <see cref="IsAllowedHost"/> 的注释。
        /// </summary>
        private static bool IsClanScreen(ScreenBase screen)
            => screen != null
               && screen.GetType().Name.EndsWith("ClanScreen", StringComparison.Ordinal);

        private static bool IsMapScreen(ScreenBase screen)
            => screen != null
               && screen.GetType().Name.EndsWith("MapScreen", StringComparison.Ordinal);
    }
}
