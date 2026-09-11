using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;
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

        private static ScreenBase _hostScreen;
        private static GauntletLayer _layer;
        private static M2CouncilSelectViewModel _viewModel;

        /// <summary>
        /// 开屏时按需加载的精灵类别（卷轴卡用 SPKingdom\Decision\option，属 ui_kingdom 类别）。
        /// 该类别只在原版王国界面打开时才加载——直接开层时贴图缺失，画刷渲染为空
        /// （2026-09-11 实测：卡片底完全消失）。照抄原版 GauntletKingdomScreen 的生命周期：
        /// OnActivate 里 LoadSpriteCategory、OnDeactivate 里 Unload，我们对应 Open/Close。
        /// </summary>
        private static SpriteCategory _spriteCategory;

        private static Kingdom _kingdom;
        private static KingdomState _state;
        private static Clan _playerClan;
        private static bool _isRuler;
        /// <summary>政体说明（2026-09-12 设计语言统一轮由会议头政体行移到此，交底部提示行承载）。</summary>
        private static string _govSummary = "";
        private static List<CardData> _cards;
        private static int _selected = -1;

        private static bool _open;
        private static bool _pendingOpen;
        private static Kingdom _pendingKingdom;
        private static KingdomState _pendingState;
        private static Action _pendingHandoff;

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
            if (_open)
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
                Open();
                RoundtableDiagnostics.Log("[M2] 决议选择原型已挂到地图屏（层 " + LayerName + "）");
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
            if (_open && TaleWorlds.InputSystem.Input.IsKeyPressed(TaleWorlds.InputSystem.InputKey.Escape))
            {
                RoundtableDiagnostics.Log("[M2] ESC 关闭（未做任何决定）");
                Close();
                return;
            }

            var handoff = _pendingHandoff;
            _pendingHandoff = null;
            handoff?.Invoke();
        }

        // ———— 开 / 关（挂层模式）———

        private static void Open()
        {
            var host = ScreenManager.TopScreen;
            if (host == null)
            {
                RoundtableDiagnostics.LogError("[M2] 没有宿主屏（TopScreen 为 null）——只在地图上可用");
                return;
            }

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
                $"国家精神 {_state.NationalSpirit:F0}",
                $"财力：影响力 {_playerClan.Influence:F0} / 第纳尔 {_playerClan.Leader?.Gold ?? _playerClan.Gold}");
            for (int i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                _viewModel.SetCardContent(i, card.Name, card.Vector, card.Fit,
                    card.Labels, card.Values, card.DefaultButtonLabel);
            }
            UpdateDetail();

            _viewModel.SelectRequested += OnSelectRequested;
            _viewModel.ConfirmRequested += OnConfirmRequested;
            _viewModel.AbstainRequested += OnAbstainRequested;

            _hostScreen = host;
            // 层序 500：地图名牌（马凯布等部队标记）所在的层序更高，序 1 时会浮在我们的面板之上
            // 且可交互（用户实测）；500 同样压过百科层 310（skill 参考经验）。挂层时整层盖住地图全部 UI。
            _layer = new GauntletLayer(LayerName, 500, false);
            _layer.IsFocusLayer = true;
            _hostScreen.AddLayer(_layer);

            // 输入接通照抄 M1 实测结论：SetInputRestrictions 无参（等价 (true, All)），
            // 其 IL 会顺带 SetMouseVisibility，鼠标可见性由它负责，不再另设。
            _layer.InputRestrictions.SetInputRestrictions();
            // 卷轴卡贴图属 ui_kingdom 类别，须显式加载（在 LoadMovie 之前，装配时精灵必须在场）
            _spriteCategory = UIResourceManager.LoadSpriteCategory("ui_kingdom");

            _layer.LoadMovie(MovieName, _viewModel);
            _open = true;

            RoundtableDiagnostics.Log($"[M2] 宿主屏={host.GetType().Name}，层已加载 movie={MovieName}");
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
                // 宿主屏可能在挂层期间被弹掉（进了城内菜单等），摘层失败只留痕、不拖垮游戏
                RoundtableDiagnostics.LogError($"[M2] 摘层异常：{ex.GetType().Name}: {ex.Message}");
            }

            _layer = null;
            _viewModel = null;
            if (_spriteCategory != null)
            {
                _spriteCategory.Unload();   // 对称卸载（原版 OnDeactivate 同款）
                _spriteCategory = null;
            }
            _hostScreen = null;
            _cards = null;
            _selected = -1;
            _open = false;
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
                RoundtableDiagnostics.Notify("[M2 原型] 请先在六张卡片中选定一档");
                return;
            }

            var card = _cards[_selected];
            if (!card.Feasible)
            {
                RoundtableDiagnostics.Notify($"[M2 原型] 「{DraftGenerator.NameOf(card.Level)}」当前不可提交");
                return;
            }
            if (!card.Affordable)
            {
                RoundtableDiagnostics.Notify(
                    $"[M2 原型] 财力不足：需 影响力 {card.InfluenceCost} / 第纳尔 {card.GoldCost}（正式拦截在原生代价确认环节）");
                return;
            }

            RoundtableDiagnostics.Log(
                $"[M2] 选定「{DraftGenerator.NameOf(card.Level)}」，下一帧交回原生流程（游说 → 代价确认 → 落定）");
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
                _viewModel.SetCardButtonLabel(i, i == _selected ? "已选中" : _cards[i].DefaultButtonLabel);
        }

        private static void UpdateDetail()
        {
            if (_selected < 0)
            {
                // 2026-09-12 设计语言统一轮：政体说明从会议头政体行移到提示行首行——
                // 它是"背景说明"而非"本次会议的数据"，占会议头一整行会把四行都拉成同一重量。
                _viewModel.Detail = _govSummary + "\n"
                    + "点击卡片任意位置选中该档；「不可提交 / 付不起」的档位同样可以点开看原因。"
                    + "选定后按右下按钮继续。";
                return;
            }
            _viewModel.Detail = _cards[_selected].DetailText;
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
                    float s = DraftGenerator.CalculateClanSupportForDraft(_state, clan, level);
                    support[clan.StringId] = s;
                    if (s >= RoundtableUIConstants.SupportThreshold) supporters++;
                }

                var preview = new StrategicResolution { Level = level, ClanSupport = support };
                float passed = DraftGenerator.RecalculatePassedScore(_kingdom, preview);
                bool passGate = passed >= gov.PassThreshold;

                string kind = DraftGenerator.TargetKindOf(level);
                var target = DraftGenerator.GetTargetFor(_kingdom, _state, level);
                // 卡片正文宽 196px、一行约 11 个汉字：所有行**手动拆行**、不许自动折行——
                // 长行自动折行会把版面挤糊（2026-09-11 实测：整卡文字糊成一团）。
                string spearhead = string.IsNullOrEmpty(kind)
                    ? "矛头 —"
                    : (target != null ? $"矛头 {kind}（{target.Name}）" : $"矛头 {kind}");
                string vector = spearhead + "\n" + DraftGenerator.WarDesireText(level);

                // 卡内五行的两列（第七轮）：左列标签、右列数值，两列**同序同行数**；
                // 行数一变，prefab 里那对 120 高的两列控件就会错位，增删行务必同步。
                const string rowLabels = "影响力\n第纳尔\n支持\n通过\n日耗";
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
                    $"{RoundtableUIConstants.SupportPrefix}{string.Join("、", sup)}"
                    + (opp.Count > 0 ? $"    {RoundtableUIConstants.OpposePrefix}{string.Join("、", opp)}" : ""));
                // 2026-09-12 设计语言统一轮：删掉「（当前财力：…）」——会议头国力带已有一份，
                // 同一条信息出现两处正是用户反馈的"内容太杂"。口径：一条信息只出现一次。
                detail.AppendLine($"代价：{ResolutionCost.DescribeCost(influenceCost, goldCost)}");
                detail.Append(StateManager.DescribeMobilizationCost(level));

                cards.Add(new CardData
                {
                    Level = level,
                    Name = (isTendency ? "★ " : "") + DraftGenerator.NameOf(level),
                    Vector = vector,
                    Fit = Norm01(fit / 0.6f),
                    Labels = rowLabels,
                    Values = rowValues,
                    DefaultButtonLabel = feasible ? (affordable ? "选 择" : "付不起") : "不可提交",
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
        // Localizer 的 council_title_ruler / _vassal 两键**保留**——原生兜底路径 RoundtableUI 仍可能用到。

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
            sb.Append($"{_kingdom.Name} · {_state.CouncilYear}年 第{_state.CouncilTerm}届 {termLabel}");
            if (!string.IsNullOrEmpty(reason)) sb.Append($" · {reason.TrimEnd('，', '：')}");
            return sb.ToString();
        }

        /// <summary>
        /// 会议头第二段（左对齐）：政体 · 通过门槛；和平期另起一行提示。
        ///
        /// 2026-09-11 第七轮从届次行里拆出来：一个 TextWidget 只能有一种文本对齐，
        /// 而届次要居中、政体段要左对齐（参考图即如此），故必须拆成两个控件。
        ///
        /// 2026-09-12 设计语言统一轮：**政体说明（gov.Summary，约 30 字）从本行移出**，
        /// 存进 <see cref="_govSummary"/> 交给底部提示行（M2Detail）承载。
        /// 理由：它是"背景说明"，与届次/门槛/国力/倾向同处会议头时四行视觉重量完全一致，
        /// 会议头没有主次（用户反馈"内容太杂、设计语言不统一"）。
        /// </summary>
        private static string BuildGovLine()
        {
            var gov = RoundtableEngine.GetGovernment(_kingdom);
            _govSummary = gov.Summary;
            var sb = new StringBuilder();
            sb.Append($"{Localizer.Get("gov_label")}{gov.Name}（通过门槛 {gov.PassThreshold:F0}）");
            if (_state.RoundtableReason == RoundtableReason.Peacetime)
                sb.Append("\n" + Localizer.Get("note_peacetime"));
            return sb.ToString();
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
        /// 每日国耗的档位级摘要（卡片上只放强度级，完整数字在详情带）。
        /// 简单映射档位而非换算 MCM 强度——精确数值交给 DescribeMobilizationCost，不重复实现。
        /// </summary>
        private static string DailyLabel(MobilizationLevel level)
        {
            switch (level)
            {
                case MobilizationLevel.Build:
                case MobilizationLevel.Defend: return "无";
                case MobilizationLevel.Harass: return "低";
                case MobilizationLevel.Raid: return "中";
                case MobilizationLevel.Expedition: return "高";
                case MobilizationLevel.GreatExpedition: return "极高";
                default: return "—";
            }
        }

        private static string ClanDisplayName(string clanId)
            => Clan.All.FirstOrDefault(c => c.StringId == clanId)?.Name?.ToString() ?? clanId;
    }
}
