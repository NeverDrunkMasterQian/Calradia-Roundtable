using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.UI.Gauntlet
{
    /// <summary>
    /// M2 原型 · 决议选择界面（2026-09-11）。
    ///
    /// ⚠ 架构说明（2026-09-11 第二次迭代改定）：**不推屏，往地图屏挂层**。
    /// 首版用 ScreenManager.PushScreen 推独立 ScreenBase，实测两个问题：
    ///   ① 被 pushed screen 压住后，地图屏进入不稳定的隔帧渲染，透过半透明面板看到
    ///      的背景以 20-30Hz 闪烁（肉眼明显）；
    ///   ② 推屏模式下地图画面本来就该由"原屏 + 叠层"呈现——原版的背包 / 编队 / 逃跑菜单
    ///      全是往地图屏挂 GauntletLayer，而非推屏。
    /// 故本类改为**静态层控制器**：向 ScreenManager.TopScreen（地图屏）AddLayer，
    /// 关闭时 RemoveLayer。类名保留（引用方不变），但**不再继承 ScreenBase**。
    /// （ScreenBase.AddLayer/RemoveLayer 已反射确认为 public；TopScreen 为公开静态属性。）
    ///
    /// 目标（M2-设计简报.md §一）：六档决议**同屏、无滚动、横向对比**。
    /// 原生实现（RoundtableUI.ShowProposalSelection）保留作兜底，本屏入口是御前会议议事单临时项。
    ///
    /// 数据口径（务必与引擎一致，M2-设计简报.md §四）：
    ///   · 代价 / 付得起     —— ResolutionCost.CalculateFinalCost / CanAfford（单一数据源，不自算）；
    ///   · 国情契合 / 最优档 —— DraftGenerator.NationalAlignment / GetNationalTendency；
    ///   · 支持度           —— CalculateClanSupportForDraft 逐家族调用（开屏算一次并缓存）；
    ///   · 通过分           —— RecalculatePassedScore。
    ///   ⚠ 预览口径：不含 BuildClanSupport 的提案者关系修正（仇敌×0.6、同派/私盟加成、提案者自持），
    ///     "通过分"是预览值；正式实现应把矩阵计算上移到 DraftGenerator 的公开入口（设计简报 §四.1/§四.2）。
    ///
    /// 交互：**整卡即按钮**（卡片在 prefab 里是 ButtonWidget）＝选中；主按钮＝交回原生后续流程
    /// （游说 → 代价确认 → 目标选择 → 落定）；退出按钮＝交由圆桌决定 / 附议君主裁定；
    /// ESC＝关屏，什么都不发生（由 ProcessPendingHandoff 每帧轮询全局 ESC）。
    /// 选中与退出都**挂到下一帧**再交回原生（ProcessPendingHandoff），避免同帧时序互踩。
    /// </summary>
    public class M2CouncilSelectScreen
    {
        /// <summary>与 `GUI/Prefabs/M2CouncilSelect.xml` 的文件名一致。</summary>
        private const string MovieName = "M2CouncilSelect";

        private const string LayerName = "M2CouncilSelectLayer";

        /// <summary>
        /// 通用层控制器（2026-09-12 全套 UI 重建时接入）：
        /// 挂层/摘层、输入接通、**精灵类别显式加载**（卷轴卡用 SPKingdom\Decision\option，属 ui_kingdom
        /// 类别；该类别只在原版王国界面打开时才加载，不显式加载则贴图缺失、画刷渲染为空——
        /// 2026-09-11 实测卡片底完全消失）、ESC 轮询、以及**开关屏时暂停/还原战役时间**，
        /// 全部收在 M2LayerHost 一处，与本 MOD 其余自绘界面共用同一套写法。
        /// </summary>
        private static readonly M2LayerHost Host = new M2LayerHost("[M2]", LayerName);

        private static M2CouncilSelectViewModel _viewModel;

        private static Kingdom _kingdom;
        private static KingdomState _state;
        private static Clan _playerClan;
        private static bool _isRuler;
        /// <summary>政体说明（2026-09-12 设计语言统一轮由会议头政体行移到此，交底部提示行承载）。</summary>
        private static string _govSummary = "";
        private static List<CardData> _cards;
        private static int _selected = -1;

        private static bool _pendingOpen;
        private static Kingdom _pendingKingdom;
        private static KingdomState _pendingState;
        private static Action _pendingHandoff;

        /// <summary>
        /// **清理跨战局的界面静态残留**（P3 §6.4 · 2026-10-01 交叉审核；由
        /// <see cref="CalradiaRoundtable.Core.RoundtableSessionReset"/> 在换局/读档时调用）。
        ///
        /// 本屏的 `_kingdom` / `_state` / `_playerClan` / `_cards` / `_pendingKingdom` / `_pendingHandoff`
        /// **全是 static** ⇒ 换局后若不清理，会握着**上一局的战局对象**（`Kingdom` / `Clan` 已失效），
        /// 且 `_pendingHandoff` 可能把旧局回调在新局执行一次。
        /// </summary>
        public static void ResetSessionStatics()
        {
            try { if (Host.IsOpen) Close(); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[会话] 决议选择屏清理失败（已跳过）：{ex.GetType().Name}: {ex.Message}");
            }
            _viewModel = null;
            _kingdom = null;
            _state = null;
            _playerClan = null;
            _isRuler = false;
            _govSummary = "";
            _cards = null;
            _selected = -1;
            _pendingOpen = false;
            _pendingKingdom = null;
            _pendingState = null;
            _pendingHandoff = null;
        }

        /// <summary>
        /// 请求打开界面。**只登记、不当场挂层**——触发点在问询回调里，与问询关闭同帧操作会互踩
        /// （M1 既有惯例）。
        /// </summary>
        public static void Request(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null)
            {
                RoundtableDiagnostics.LogError("[M2] Request 被拒：kingdom 或 state 为 null（该国尚无状态数据）");
                return;
            }
            if (Host.IsOpen || _pendingOpen)
            {
                RoundtableDiagnostics.LogError("[M2] Request 被拒：界面已打开（重复请求）");
                return;
            }
            _pendingKingdom = kingdom;
            _pendingState = state;
            _pendingOpen = true;
        }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动：落地开屏请求。</summary>
        public static void ProcessPending()
        {
            if (!_pendingOpen) return;
            _pendingOpen = false;

            if (Clan.PlayerClan == null)
            {
                RoundtableDiagnostics.LogError("[M2] 玩家无家族，不打开决议选择界面");
                return;
            }

            try
            {
                if (Open())
                    RoundtableDiagnostics.Log("[M2] 决议选择界面已挂到地图屏（层 " + LayerName + "）");
                else
                    Close();   // 挂层失败：把事件订阅与静态状态一并复位，避免卡住后续会议
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[M2] 打开失败：{ex.GetType().Name}: {ex.Message}");
                Close();   // 挂层挂了一半（层已加、电影没加载）时也要把层摘干净
            }
        }

        /// <summary>
        /// 由 SubModule 每帧驱动，承担两件事：
        ///   ① ESC 轮询——挂层模式下没有 ScreenBase.OnFrameTick，改在这里查全局 ESC；
        ///   ② 执行挂起的交接（选定档位 / 明确退出）。交接会立刻弹原生问询（游说单），
        ///      必须在层已摘除后的下一帧执行，避免同帧互踩。
        /// </summary>
        public static void ProcessPendingHandoff()
        {
            // **P2-15（2026-10-01 交叉审核）**：**宿主脱落检测**（与兄弟类 `M2ChoiceScreen` 同规）——
            // 宿主屏被原版弹掉时 `Host.IsOpen` 仍为 true，`Close()`（**唯一**还原战役时间之处）就走不到 ⇒
            // 战役时间可能**永久停在 `Stop`**。本屏 ESC 语义是"关屏、什么都不发生" ⇒ 直接关屏即可。
            if (Host.IsOpen && Host.ConfirmDetached())
            {
                RoundtableDiagnostics.LogError(
                    $"[M2] 宿主屏已脱落（层不在宿主上）⇒ 关屏并还原战役时间");
                Close();
                return;
            }

            if (Host.IsOpen && TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.Escape))
            {
                RoundtableDiagnostics.Log("[M2] ESC 关闭（未做任何决定）");
                Close();
                return;
            }

            var handoff = _pendingHandoff;
            _pendingHandoff = null;
            if (handoff == null) return;

            // **P0-2（2026-10-01 交叉审核）**：本方法此前是**整条每帧链上唯一裸奔点**——
            // 交接回调直接驱动业务（`ResolutionCost` 实算 / `GetOpposingClans` / `ShowLobby`），
            // 异常会冒泡进 `OnApplicationTick`，**中断该帧后续全部逻辑**（含 `SettingsPersistence.Tick()`）
            // 且在日志里几乎无痕。与兄弟类 `M2ChoiceScreen.ProcessPendingHandoff` 同规补齐护栏。
            try
            {
                handoff();
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[M2] 决议选择交接回调异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        // ———— 开 / 关（挂层模式）———

        /// <summary>装配数据并挂层。返回 false 表示没挂上（调用方据此复位，避免卡住后续会议）。</summary>
        private static bool Open()
        {
            _kingdom = _pendingKingdom;
            _state = _pendingState;
            _playerClan = Clan.PlayerClan;
            _isRuler = RoundtableEngine.IsPlayerRuler(_kingdom);
            _cards = BuildCards();
            _selected = -1;

            // ⚠ 2026-09-12 用户批注轮的两步：① 牌匾（prefab 的 @Title）改显示届次行
            //   「国名 · 届次 · 会期 · 触发原因」——用户认定它才是真标题；
            //   ② 会议头原第一行「卡拉迪亚圆桌会议 · 领主提案」按用户要求**整行删除**，
            //   故 VM 的 SubTitle 绑定与 prefab 的 @SubTitle 控件都已移除（无死绑定）。
            _viewModel = new M2CouncilSelectViewModel(
                BuildSessionLine(), BuildGovLine(), BuildSummary(),
                Localizer.Get(_isRuler ? "propose_ruler" : "propose_vassal"),
                Localizer.Get(_isRuler ? "abstain_ruler" : "abstain_vassal"));
            // ⚠ 国力带与卡片内容都必须在 LoadMovie 之前写入：进度条的长度走 FillBarWidget 的
            //   InitialAmountAsFloat，只在装配时读一次（之后改属性不会重画）。
            _viewModel.SetTopIndices(
                Norm01(_state.IdIndex / 100f), Norm01(_state.EgoIndex / 100f), Norm01(_state.SuperEgoIndex / 100f),
                $"{_state.IdIndex:F0}", $"{_state.EgoIndex:F0}", $"{_state.SuperEgoIndex:F0}",
                // **P3 §6.3（2026-10-01）**：改走 `Localizer`（原先硬编码中文 ⇒ 切英文后**中英混排**）
                Localizer.Get("m2_head_spirit", $"{_state.NationalSpirit:F0}"),
                Localizer.Get("m2_head_wealth", $"{_playerClan.Influence:F0}", $"{_playerClan.Leader?.Gold ?? _playerClan.Gold}"));
            for (int i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                _viewModel.SetCardContent(i, card.Name, card.Vector, card.Fit,
                    card.Labels, card.Values, card.DefaultButtonLabel);
                // 不可提交 / 付不起 → 整卡置灰（验收第 7、8 条：置灰但可点选查看原因，提交仍被拦截）。
                _viewModel.SetCardDimmed(i, !card.Feasible || !card.Affordable);
            }
            UpdateDetail();

            _viewModel.SelectRequested += OnSelectRequested;
            _viewModel.ConfirmRequested += OnConfirmRequested;
            _viewModel.AbstainRequested += OnAbstainRequested;

            // 挂层交给通用层控制器（层序 500 / 输入接通 / ui_kingdom 精灵类别 / 暂停战役时间 都在它里面）。
            // 卷轴卡的贴图属 ui_kingdom 类别，必须显式加载且在 LoadMovie 之前——故作为参数传进去。
            return Host.Open(MovieName, _viewModel, "ui_kingdom");
        }

        // ⚠ 地图交互封锁不需要任何额外代码（2026-09-11 反编译实证 + 用户实测修正）：
        // MapScreen.decompiled L1640 显示地图点击的闸门是 `ScreenManager.FirstHitLayer == SceneLayer`。
        // 此前误用 MapScreen.SetIsInTownManagement 旗标——反编译证实它只是 UI 记账、不进点击路径，已撤除。
        // 真正的机关在 prefab：全屏遮罩 M2Overlay 必须接受事件（去掉 DoNotAcceptEvents），
        // 空白处点击才会计入本层命中，FirstHitLayer 才会从 SceneLayer 变为本层，地图点击随之关闭。
        // 详见 M2CouncilSelect.xml 遮罩处的注释。

        private static void Close()
        {
            if (_viewModel != null)
            {
                _viewModel.SelectRequested -= OnSelectRequested;
                _viewModel.ConfirmRequested -= OnConfirmRequested;
                _viewModel.AbstainRequested -= OnAbstainRequested;
            }

            // 摘层 / 卸载精灵类别 / 还原战役时间：全部由通用层控制器处理（幂等，未开时无副作用）
            Host.Close();

            _viewModel = null;
            _cards = null;
            _selected = -1;
        }

        // ———— 交互 ————

        private static void OnSelectRequested(int index)
        {
            if (_cards == null || index < 0 || index >= _cards.Count) return;
            _selected = index;
            SetButtonLabels();
            UpdateDetail();
            RoundtableDiagnostics.Log($"[M2] 选中第 {index + 1} 卡「{DraftGenerator.NameOf(_cards[index].Level)}」");
        }

        private static void OnConfirmRequested()
        {
            if (_selected < 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("m2_select_pick_first"));
                return;
            }

            var card = _cards[_selected];
            if (!card.Feasible)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("m2_select_infeasible", DraftGenerator.NameOf(card.Level)));
                return;
            }
            if (!card.Affordable)
            {
                RoundtableDiagnostics.Notify(
                    Localizer.Get("m2_select_unaffordable", card.InfluenceCost, card.GoldCost));
                return;
            }

            RoundtableDiagnostics.Log(
                $"[M2] 选定「{DraftGenerator.NameOf(card.Level)}」，下一帧交回原生流程（君主管线：代价确认 → 落定；封臣：游说 → 代价确认 → 落定）");
            var kingdom = _kingdom;
            var state = _state;
            var level = card.Level;
            _pendingHandoff = () => RoundtableUI.ProposeFromExternal(kingdom, state, level);
            Close();
        }

        private static void OnAbstainRequested()
        {
            RoundtableDiagnostics.Log("[M2] 玩家选择退出（交由圆桌决定 / 附议君主裁定）");
            var kingdom = _kingdom;
            var state = _state;
            _pendingHandoff = () => RoundtableUI.AbstainFromExternal(kingdom, state);
            Close();
        }

        private static void SetButtonLabels()
        {
            for (int i = 0; i < _cards.Count; i++)
                _viewModel.SetCardButtonLabel(i, i == _selected ? Localizer.Get("m2_select_selected") : _cards[i].DefaultButtonLabel);
        }

        private static void UpdateDetail()
        {
            if (_selected < 0)
            {
                // 2026-09-12 设计语言统一轮：政体说明从会议头政体行移到提示行首行——
                // 它是"背景说明"而非"本次会议的数据"，占会议头一整行会把四行都拉成同一重量。
                _viewModel.Detail = _govSummary + "\n"
                    + Localizer.Get("m2_select_hint_line");
                return;
            }
            var card = _cards[_selected];
            // 不可提交（和平期/战后无交战敌国的进攻档）→ ⑤ 改显示原因，而非正常支持明细（草稿 §六）
            _viewModel.Detail = card.Feasible ? card.DetailText : Localizer.Get("note_peacetime");
        }

        // ———— 数据装配 ————

        private sealed class CardData
        {
            public MobilizationLevel Level;
            public string Name;
            public string Vector;
            /// <summary>国情契合条长（0~1，已归一化；交 FillBarWidget）。</summary>
            public float Fit;
            /// <summary>卡内左列标签（多行）。</summary>
            public string Labels;
            /// <summary>卡内右列数值（多行，行数与顺序必须与 Labels 一致）。</summary>
            public string Values;
            public string DefaultButtonLabel;
            public string DetailText;
            public bool Feasible;
            public bool Affordable;
            public int InfluenceCost;
            public int GoldCost;
        }

        private static List<CardData> BuildCards()
        {
            var cards = new List<CardData>();
            var gov = RoundtableEngine.GetGovernment(_kingdom);
            var clans = _kingdom.Clans.Where(c => c?.Leader != null).ToList();
            MobilizationLevel tendency = DraftGenerator.GetNationalTendency(_state);

            foreach (MobilizationLevel level in Enum.GetValues(typeof(MobilizationLevel)))
            {
                bool feasible = DraftGenerator.IsFeasible(_kingdom, _state, level);
                ResolutionCost.CalculateFinalCost(_state, _playerClan, level, out int influenceCost, out int goldCost);
                bool affordable = ResolutionCost.CanAfford(_playerClan, influenceCost, goldCost);
                float fit = DraftGenerator.NationalAlignment(_state, level);
                bool isTendency = level == tendency;

                // —— 支持矩阵（M2-设计简报.md §四.1）：每家族 × 每档一次调用，开屏算一次并缓存。
                //    预览口径：不含提案者关系修正（见类注释）。正式实现须上移到 DraftGenerator。——
                var support = new Dictionary<string, float>();
                int supporters = 0;
                foreach (var clan in clans)
                {
                    // **政体大修 · 批二（寡头 · 步②）**：预览与落定**同一条 A 段规则**（君恩 ≥3 的望族票跟随皇室）
                    // —— 预览里显示的支持度，就是落定时真正用的那个数。
                    float s = OligarchyRule.TryBoundSupport(_kingdom, _state, clan, level, out float boundSupport)
                        ? boundSupport
                        : DraftGenerator.CalculateClanSupportForDraft(_state, clan, level);
                    support[clan.StringId] = s;
                    if (s >= RoundtableUIConstants.SupportThreshold) supporters++;
                }

                var preview = new StrategicResolution { Level = level, ClanSupport = support };
                float passed = DraftGenerator.RecalculatePassedScore(_kingdom, preview);
                // **同一判据**（寡头＝三席投入分胜负；其余政体＝阈值）⇒ 预览说能过，落定就一定过。
                bool passGate = DraftGenerator.Adoptable(_kingdom, _state, preview, out _);

                string kind = DraftGenerator.TargetKindOf(level);
                var target = DraftGenerator.GetTargetFor(_kingdom, _state, level);
                // 卡片正文宽 196px、一行约 11 个汉字：所有行**手动拆行**、不许自动折行——
                // 长行自动折行会把版面挤糊（2026-09-11 实测：整卡文字糊成一团）。
                string spearhead = string.IsNullOrEmpty(kind)
                    ? Localizer.Get("m2_card_spearhead_none")
                    : (target != null
                        ? Localizer.Get("m2_card_spearhead_target", kind, target.Name)
                        : Localizer.Get("m2_card_spearhead", kind));
                string vector = spearhead + "\n" + DraftGenerator.WarDesireText(level);

                // 卡内五行的两列（第七轮）：左列标签、右列数值，两列**同序同行数**；
                // 行数一变，prefab 里那对 120 高的两列控件就会错位，增删行务必同步。
                string rowLabels = Localizer.Get("m2_card_row_labels");
                string rowValues = string.Join("\n", new[]
                {
                    $"{influenceCost}",
                    $"{goldCost}",
                    $"{supporters}/{clans.Count}",
                    $"{passed:F1}{(passGate ? " ✓" : "")}",
                    DailyLabel(level),
                });

                var detail = new StringBuilder();
                var sup = new List<string>();
                var opp = new List<string>();
                foreach (var clan in clans.OrderByDescending(c => c.Influence).Take(5))
                {
                    float s = support.TryGetValue(clan.StringId, out float v) ? v : 0f;
                    if (s >= RoundtableUIConstants.SupportThreshold) sup.Add($"{clan.Name} {s:F0}");
                    else opp.Add($"{clan.Name} {s:F0}");
                }
                detail.AppendLine(
                    $"{RoundtableUIConstants.SupportPrefix}{string.Join(Localizer.Get("m2_list_sep"), sup)}"
                    + (opp.Count > 0 ? $"    {RoundtableUIConstants.OpposePrefix}{string.Join(Localizer.Get("m2_list_sep"), opp)}" : ""));
                // 2026-09-12 设计语言统一轮：删掉「（当前财力：…）」——会议头国力带已有一份，
                // 同一条信息出现两处正是用户反馈的"内容太杂"。口径：一条信息只出现一次。
                detail.AppendLine(Localizer.Get("m2_card_cost_line", ResolutionCost.DescribeCost(influenceCost, goldCost)));
                // 跷跷板双端（2026-09-24 批次 C）：明细带此前**完全没有"战力"一侧**——
                // 玩家看得到选内政端要花多少影响力，却看不到"要付什么战力代价"。数值取自 StanceBalance。
                detail.AppendLine(Localizer.Get("m2_stance_line",
                    StanceBalance.ProsperityPerDay(level), StanceBalance.ArmySizeFactor(level)));
                detail.Append(StateManager.DescribeMobilizationCost(level));

                cards.Add(new CardData
                {
                    Level = level,
                    Name = (isTendency ? "★ " : "") + DraftGenerator.NameOf(level),
                    Vector = vector,
                    Fit = Norm01(fit / 0.6f),
                    Labels = rowLabels,
                    Values = rowValues,
                    DefaultButtonLabel = feasible
                        ? (affordable ? Localizer.Get("m2_card_btn_select") : Localizer.Get("m2_card_btn_unaffordable"))
                        : Localizer.Get("m2_card_btn_infeasible"),
                    DetailText = detail.ToString(),
                    Feasible = feasible,
                    Affordable = affordable,
                    InfluenceCost = influenceCost,
                    GoldCost = goldCost,
                });
            }

            return cards;
        }

        // 2026-09-12 已删除 BuildTitle()：它产出「卡拉迪亚圆桌会议 · 领主/君主提案 · M2 原型」，
        // 原用于会议头第一行；用户要求整行去删，方法随之移除（不留死代码）。
        // Localizer 的 `council_title_ruler` 键**保留**——原生兜底路径 RoundtableUI 仍会用到。
        // ⚠️ **2026-10-01 订正（交叉审核 P2-9）**：本注释原先写"ruler / **vassal** 两键保留"，
        //    但封臣侧的原生兜底早已随 2026-09-29「自绘界面转正」删除 ⇒ `council_title_vassal`
        //    全仓零引用，属**死键**，已一并删除（注释同步收口，避免下一位读者据此以为它还在用）。

        /// <summary>
        /// 会议头届次行：国名 · 届次 · 会期 · 触发原因。
        /// ⚠ 2026-09-12 起它进**牌匾**（prefab 的 @Title），即界面上最醒目的"真标题"。
        /// </summary>
        private static string BuildSessionLine()
        {
            string termLabel = string.IsNullOrEmpty(_state.CouncilTermLabel)
                ? Localizer.Get("term_annual")
                : _state.CouncilTermLabel;
            string reason = RoundtableEngine.ReasonPhrase(_state.RoundtableReason, _state);

            var sb = new StringBuilder();
            sb.Append(Localizer.Get("m2_session_line", _kingdom.Name, _state.CouncilYear, _state.CouncilTerm, termLabel));
            if (!string.IsNullOrEmpty(reason)) sb.Append($" · {reason.TrimEnd('，', '：', '。', ',', ':', '.')}");
            return sb.ToString();
        }

        /// <summary>
        /// 会议头第二段（左对齐）：政体 · 通过门槛。
        ///
        /// 2026-09-11 第七轮从届次行里拆出来：一个 TextWidget 只能有一种文本对齐，
        /// 而届次要居中、政体段要左对齐（参考图即如此），故必须拆成两个控件。
        ///
        /// 2026-09-12 设计语言统一轮：**政体说明（gov.Summary，约 30 字）从本行移出**，
        /// 存进 <see cref="_govSummary"/> 交给底部提示行（M2Detail）承载。
        /// 理由：它是"背景说明"，与届次/门槛/国力/倾向同处会议头时四行视觉重量完全一致，
        /// 会议头没有主次（用户反馈"内容太杂、设计语言不统一"）。
        ///
        /// 2026-09-12 字符排查：和平期「只定建设/防御」提示不再放本行——它已由 ⑤ 在点开
        /// 不可提交档时显示（草稿 §六「⑤ 位置改为 note_peacetime」），同一句放两处正是"内容太杂"。
        /// </summary>
        private static string BuildGovLine()
        {
            var gov = RoundtableEngine.GetGovernment(_kingdom);
            _govSummary = Localizer.Pick(gov.Summary, gov.SummaryEn);

            // **政体大修 · 批二（寡头 · 步②）**：寡头**不显示阈值** —— 规则是"三席投入多者胜"，
            // 显示旧门槛会让玩家按错口径算票；顺带把三席摊在政体行上（可查）。
            if (ClanRankEngine.IsOligarchy(_kingdom))
            {
                return Localizer.Get("gov_label") + Localizer.Pick(
                    $"寡头 · 三族共治：{ClanRankEngine.DescribeTop(_kingdom)}｜三席投入多者胜",
                    $"Oligarchy: {ClanRankEngine.DescribeTop(_kingdom)} | seats decide by committed influence");
            }

            return Localizer.Get("gov_label")
                   + string.Format(Localizer.Get("gov_gate"),
                       Localizer.Pick(gov.Name, gov.NameEn), gov.PassThreshold);
        }

        private static string BuildSummary()
        {
            var sb = new StringBuilder();
            // 2026-09-12 设计语言统一轮：去掉 ★ —— 最优档原先标在三处（卡名前缀 / 国情数值后缀 /
            // 本行），现只保留卡片名「★ 骚扰」一处。
            sb.Append($"{Localizer.Get("national_tendency")}{DraftGenerator.NameOf(DraftGenerator.GetNationalTendency(_state))}");

            var proposals = DraftGenerator.BuildProposals(_kingdom, _state, RoundtableUIConstants.SummaryProposalCount);
            if (proposals.Count > 0)
            {
                var items = proposals.Select(p => $"{ClanDisplayName(p.ClanId)}→{DraftGenerator.Describe(p)}");
                sb.Append($"    {Localizer.Get("key_clan_proposals")}{string.Join(" · ", items)}");
            }
            return sb.ToString();
        }

        // ———— 小工具 ————

        /// <summary>
        /// 把任意数值压进 0~1（进度条只吃 0~1）。
        /// 第七轮起国力带与国情条都改图形条（原生 FillBarWidget + float），文本条（█░）全部退役：
        /// 一是楷体下 █/░ 未必有字形，二是文本条既表达不了小数、也无法与两列文本对齐。
        /// 国情满格基准仍取 0.6（点积理论上限 1、实践约 0.6，见 M2-界面草稿.md §九 待定项 2），
        /// 归一化在 BuildCards 里做（Norm01(fit / 0.6f)）。
        /// </summary>
        private static float Norm01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        /// <summary>
        /// 卡片第五行的**跷跷板双端读数**（2026-09-24 批次 C）：左＝内政侧（每日繁荣增量，`+` 为增益），
        /// 右＝军事侧（领主部队规模系数）。数值全部取自 <see cref="StanceBalance"/>（唯一数据源）。
        ///
        /// 为什么不再用文字档位（原 `m2_daily_*` 五档词）：① 那套词是"国耗"口径，跷跷板下
        /// 建设/防御是**增益**，词义已反；② 五个键两条语言共十行，改成纯数字后全部删除，
        /// 少十行维护面，且**语言无关**（不必为它维护中英两套）。
        /// 行标签见 `m2_card_row_labels` 第 5 行「内政/战力」。
        /// </summary>
        private static string DailyLabel(MobilizationLevel level)
        {
            float prosperity = StanceBalance.ProsperityPerDay(level);
            string civic = (prosperity > 0f ? "+" : "") + prosperity.ToString("0");
            return civic + "|" + StanceBalance.ArmySizeFactor(level).ToString("0.00") + "x";
        }

        private static string ClanDisplayName(string clanId)
            => Clan.All.FirstOrDefault(c => c.StringId == clanId)?.Name?.ToString() ?? clanId;
    }
}
