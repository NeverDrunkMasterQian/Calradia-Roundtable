using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;   // ChangeClanInfluenceAction：提案扣影响力
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 圆桌会议界面（蓝图 §4.1 第三步：展示 UI，要求"事件卡片风格、30 秒内完成交互"）。
    ///
    /// 交互形态：单选式提案（六选一），而非简单的赞成/反对。
    ///   蓝图 §4.1 第二步要求"各贵族根据性格权重计算个人最优解"——即每位领主都有自己的方案，
    ///   第三步又要求"显示关键领主提案摘要"。因此玩家同样应当能**提出自己的提案**，
    ///   而不是只能对既定方案点头或摇头。
    ///
    /// 权力结构：决议由王国统治者决断，但玩家可参与。
    ///   - 玩家是君主：弹出本界面，由玩家提案/定为决议（贵族支持不足时仍会被议会推翻）；
    ///   - 玩家是封臣：也弹出本界面，但只能提案（押上家族影响力），最终由 AI 君主裁定；
    ///   - 玩家不在该国：不弹窗，由 AI 君主静默裁定并驱动 AI。
    ///
    /// 选型说明：采用原生 MultiSelectionInquiryData（单选模式）而非自建 Gauntlet 界面。
    ///   1. 原生问询框观感与游戏一致，且支持多条目选择，正好承载"提案六选一"；
    ///   2. 不引入 Gauntlet XML，避免在模块无法运行时产生只有运行时才暴露的布局错误；
    ///   3. 将来升级为带仪表盘的完整界面时，只需替换本类，业务逻辑无需改动。
    /// </summary>
    public static class RoundtableUI
    {
        /// <summary>指数文本条长度（一格代表 10 点）。</summary>
        private const int BarLength = 10;

        /// <summary>界面上展示的关键领主提案数量（定义已上移 RoundtableUIConstants，M2 自绘界面共用）。</summary>
        private const int SummaryProposalCount = RoundtableUIConstants.SummaryProposalCount;

        /// <summary>
        /// 第二阶段目标列表的最大条目数。候选按距离取最近的若干条，
        /// 避免敌国据点众多时问询框长出几十上百条难以翻阅。
        /// </summary>
        private const int MaxTargetOptions = 12;

        /// <summary>
        /// 判定某家族对某草案"支持 / 反对"的支持度分界线（0-100）。
        /// 单一数据源：可游说筛选（ShowLobby）与支持度拆解（DescribeLobbySupport）共用同一阈值，
        /// 否则会出现"拆解里说他已支持、游说列表里却还能买到他"的口径漂移。
        /// </summary>
        private const float SupportThreshold = RoundtableUIConstants.SupportThreshold;

        /// <summary>支持度高于此值（但未达支持线）视为"中立"，否则视为"反对"。仅用于游说面板的立场文案。</summary>
        private const float NeutralStanceThreshold = RoundtableUIConstants.NeutralStanceThreshold;

        /// <summary>挂起到下一帧再显示的问询（同一时刻只允许一个）。</summary>
        private static Action _pendingInquiry;

        /// <summary>本次圆桌会议已游说的家族（变更案 §3 游说拉票；短期状态，不持久化）。每次重开会议清空。</summary>
        private static readonly HashSet<string> _lobbiedClans = new HashSet<string>();

        /// <summary>
        /// 把弹窗挂起到下一帧，而不是在当前问询的回调里直接弹。
        ///
        /// 原因：原生问询管理器在用户点按钮时「先执行回调、后关闭本框」，
        /// 若在同一帧内直接弹下一个框，新框会被紧接着的关闭动作一并关掉，
        /// 表现为"点了确定却什么都没发生"。挂起到下一帧即可彻底避开这个时序问题。
        /// </summary>
        private static void ShowInquiryNextFrame(Action showAction)
            => _pendingInquiry = showAction;

        /// <summary>
        /// 执行挂起的问询。由 RoundtableSubModule.OnApplicationTick 每帧调用——
        /// 该 tick 不受游戏暂停影响（圆桌会议问询本身会暂停游戏），故弹窗必定能落地。
        /// </summary>
        public static void ProcessPendingInquiry()
        {
            var pending = _pendingInquiry;
            if (pending == null) return;
            _pendingInquiry = null;
            try { pending(); }
            catch { /* 弹窗失败最多是没有第二阶段，不能拖垮游戏 */ }
        }

        public static void ShowCouncil(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;

            // ══════════════════════════════════════════════════════════════
            //  **停战复核**（**2026-09-28** · 用户口径：「达成既定目标 ⇒ 触发一次停战；
            //  这个停战要**先开御前会议讨论要不要停战**，再看**会议结果决定要不要引用原版停战裁定**」）。
            //
            //  ⚠️ 必须**先于** `CurrentResolution == null` 的守卫：目标达成时决议可能是空/旧的，
            //     那条守卫会让这届会议的问询**凭空消失**（玩家永远看不到"要不要停战"）。
            //  ⚠️ 只在**玩家是本国君主**时问；AI 王国由 `WarObjectiveEngine` 按派系立场票决收口。
            // ══════════════════════════════════════════════════════════════
            if (kingdom != null && state != null
                && WarObjectiveEngine.TryGetPendingPeaceEnemy(state, out var peaceFoe)
                && WarObjectiveEngine.IsPlayerRulerOf(kingdom))
            {
                if (M2Ui.Enabled)
                {
                    var peaceItems = new List<M2ChoiceItem>
                    {
                        new M2ChoiceItem("peace", Localizer.Get("peace_q_yes"),
                            Localizer.Get("peace_q_yes_hint"), true, null, Localizer.Get("peace_q_yes_detail")),
                        new M2ChoiceItem("war", Localizer.Get("peace_q_no"),
                            Localizer.Get("peace_q_no_hint"), true, null, Localizer.Get("peace_q_no_detail")),
                    };
                    M2ChoiceScreen.Request(new M2ChoiceRequest
                    {
                        Title = Localizer.Get("peace_q_title"),
                        HeadLine = Localizer.Get("peace_q_head", peaceFoe.Name),
                        SubLine = Localizer.Get("peace_q_sub"),
                        FootNote = Localizer.Get("peace_q_foot"),
                        Items = peaceItems,
                        MultiSelect = false,
                        PrimaryLabel = Localizer.Get("peace_q_confirm"),
                        CancelLabel = Localizer.Get("peace_q_no"),
                        LogTag = "[停战复核]",
                        OnConfirm = ids => WarObjectiveEngine.DecidePeaceByPlayer(
                            kingdom, state, ids != null && ids.Count > 0 && ids[0] == "peace"),
                        OnCancel = () => WarObjectiveEngine.DecidePeaceByPlayer(kingdom, state, false),
                    });
                    return;
                }

                // 原生兜底（MCM 关掉自绘界面时）——与自绘路**同一口径**：两个选项，1~1 选
                var peaceOptions = new List<InquiryElement>
                {
                    new InquiryElement("peace", Localizer.Get("peace_q_yes"), null, true, Localizer.Get("peace_q_yes_hint")),
                    new InquiryElement("war", Localizer.Get("peace_q_no"), null, true, Localizer.Get("peace_q_no_hint")),
                };
                var peaceData = new MultiSelectionInquiryData(
                    Localizer.Get("peace_q_title"),
                    Localizer.Get("peace_q_head", peaceFoe.Name) + "　" + Localizer.Get("peace_q_sub"),
                    peaceOptions, false, 1, 1,
                    Localizer.Get("peace_q_confirm"), Localizer.Get("peace_q_no"),
                    (List<InquiryElement> sel) => WarObjectiveEngine.DecidePeaceByPlayer(
                        kingdom, state, sel != null && sel.Count > 0 && (sel[0].Identifier as string) == "peace"),
                    (List<InquiryElement> sel) => WarObjectiveEngine.DecidePeaceByPlayer(kingdom, state, false),
                    "", false);
                MBInformationManager.ShowMultiSelectionInquiry(peaceData, true, false);
                return;
            }

            if (state.CurrentResolution == null) return;
            // 君主与封臣玩家都可看到界面：君主决断、封臣提案（最终决定权在 AI 君主）
            if (playerClan == null || playerClan.Kingdom != kingdom) return;
            // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8 第 6 处）：雇佣军不得进任何国事入口，
            //    圆桌会议界面也在其列。关态该判据与上一行等价 ⇒ 关态行为一行不变。
            if (!RoundtableEngine.IsPlayerProposer(kingdom)) return;

            // 触发圆桌会议时（可选）播放"建国议事"围桌即时演算 CG（场景 scn_kingdom_made）
            // 使用自定义 RoundtableSceneNotificationItem 显示圆桌会议专用文案，而非"建立新王国"
            try
            {
                if (RoundtableSettings.Instance?.CouncilCutsceneEnabled ?? true)
                    MBInformationManager.ShowSceneNotification(new RoundtableSceneNotificationItem(kingdom));
            }
            catch { }

            // ⚠ 2026-09-12 全套 UI 重建：**正式流程改走自绘决议选择界面**（M2CouncilSelect）。
            //
            // 为什么必须在这里改：`UiPort.ShowCouncil` 是引擎触发会议的唯一出口
            // （战况触发 / 读档补弹 / 御前会议「重议国是」都走它）。此前它一律调原生六选一，
            // 自绘屏只能从议事单的**临时项**进入 —— 于是"读档后自动发起的第一次会议"
            // 看到的仍是原生界面（用户实测报告）。
            //
            // 交接口径（与自绘屏约定一致，勿改）：自绘屏只负责"选定哪一档"，
            // 确认/退出分别接回 `ProposeFromExternal` / `AbstainFromExternal`，
            // 与原生**共用同一条下游链路**（游说 → 代价确认 → 目标选择 → 落定），
            // 保证"同一输入同一输出"。MCM「新版自绘界面」关闭即回退下面的原生路径。
            if (M2Ui.Enabled)
            {
                // 新一轮会议：清空上次的游说记录（原生路径在 ShowProposalSelection 里清）
                _lobbiedClans.Clear();
                M2CouncilSelectScreen.Request(kingdom, state);
                return;
            }

            // —— 原生路径（兜底，原样保留）——
            ShowProposalSelection(kingdom, state);
        }

        /// <summary>
        /// 替代支付失败时的提示。
        ///
        /// 2026-09-12 修正：原文只说"请减少替代点数"——**方向是错的/至少是片面的**：
        /// 替代点数**加大**省影响力但更花钱，**减小**省钱但更花影响力；
        /// 究竟该往哪边调，取决于缺的是哪一头。故这里先判"缺谁"再说怎么调。
        /// </summary>
        private static void NotifySubstituteShortfall(Clan playerClan, int influence, int gold)
        {
            string lack = Localizer.Get(playerClan.Influence < influence ? "unit_influence" : "unit_denars");
            RoundtableDiagnostics.Notify(Localizer.Get("substitute_shortfall", influence, gold, lack));
        }

        /// <summary>
        /// **回到第一阶段选档**：自绘 / 原生两条路径的唯一入口。
        ///
        /// ⚠ 存在的理由（真机实测踩过，别再改回去）：所有"返回重选档位"的路径
        /// （游说取消 / 代价确认取消 / 付不起退回 / 目标选择取消）原先**直接调
        /// `ShowProposalSelection`**，那是原生函数，于是绕过了 MCM 的自绘开关——
        /// 表现为"财力不足退回后弹出的还是旧的原生六选一"（用户截图报告）。
        /// 自绘化之后，"回到第一阶段"必须走本方法，由它按开关决定去哪一边。
        /// </summary>
        private static void ReturnToProposalSelection(Kingdom kingdom, KingdomState state)
        {
            if (M2Ui.Enabled)
            {
                // 与 ShowCouncil 的自绘分支同口径：新一轮选档要清掉上一轮的游说记录
                //（原生路径在 ShowProposalSelection 里清，自绘路径在这里清）
                _lobbiedClans.Clear();
                M2CouncilSelectScreen.Request(kingdom, state);
                return;
            }

            ShowProposalSelection(kingdom, state);
        }

        /// <summary>
        /// 第一阶段：动员等级六选一（"打什么仗"）。
        /// 单独成法，是因为第二阶段点"返回"要回到这里——回到时不再重播过场动画。
        /// ⚠ 调用方一律走 <see cref="ReturnToProposalSelection"/>，不要直接调本方法。
        /// </summary>
        private static void ShowProposalSelection(Kingdom kingdom, KingdomState state)
        {
            _lobbiedClans.Clear();   // 新一轮会议：清空上次的游说记录
            bool isRuler = RoundtableEngine.IsPlayerRuler(kingdom);

            var data = new MultiSelectionInquiryData(
                isRuler ? Localizer.Get("council_title_ruler") : Localizer.Get("council_title_vassal"),
                BuildCouncilText(kingdom, state, isRuler),
                BuildProposalOptions(kingdom, state),
                true,   // 显示"退出"：有提案的自由，也有不提案的自由（直接关闭，沿用默认裁定）
                1,      // 至少选一项
                1,      // 至多选一项 —— 单选，即提案六选一
                isRuler ? Localizer.Get("propose_ruler") : Localizer.Get("propose_vassal"),
                isRuler ? Localizer.Get("abstain_ruler") : Localizer.Get("abstain_vassal"),
                (List<InquiryElement> selected) => OnPropose(kingdom, state, selected),
                (List<InquiryElement> selected) => OnAbstain(kingdom, state),
                "",     // 音效路径
                false); // 不插队

            // 注意：多选问询走 MBInformationManager（TaleWorlds.Core），
            // InformationManager 只提供 ShowInquiry / ShowTextInquiry。
            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>构造提案选项：只列出当前具备可行性的草案。</summary>
        private static List<InquiryElement> BuildProposalOptions(Kingdom kingdom, KingdomState state)
        {
            var options = new List<InquiryElement>();

            foreach (MobilizationLevel level in Enum.GetValues(typeof(MobilizationLevel)))
            {
                if (!DraftGenerator.IsFeasible(kingdom, state, level)) continue;

                var target = DraftGenerator.GetTargetFor(kingdom, state, level);
                // kindId 只用于逻辑判断（语言无关标识，不随语言变）；显示一律取 kindLabel（本地化）。
                // 两者分工见 DraftGenerator.TargetKindIdOf / TargetKindOf 的注释。
                string kindId = DraftGenerator.TargetKindIdOf(level);
                string kindLabel = DraftGenerator.TargetKindOf(level);
                // 各挡位是**跷跷板**（2026-09-24）：悬浮提示点明本档每日效果——内政端会**增益**、
                // 中线全零、军事端才下滑，让玩家看清"选这一档我拿什么、付什么"。
                string cost = StateManager.DescribeMobilizationCost(level);
                // 战争欲望是战况驱动后挡位的核心语义：选挡位即等于定下"这仗打到什么程度才收手"，
                // 必须在玩家做决定时就摊开讲明，而不是等他发现国家死活不肯议和。
                string desire = DraftGenerator.WarDesireText(level);
                // 进攻性提案补一句"下一步"提示：大远征是选国家，其余档是点名具体据点
                string nextStep = kindId == "kingdom"
                    ? Localizer.Get("proposal_next_kingdom")
                    : Localizer.Get("proposal_next_target");
                string hint = target != null
                    ? Localizer.Get("proposal_option_with_target", kindLabel, target.Name, desire, cost, nextStep)
                    : Localizer.Get("proposal_option_no_target", desire, cost);

                // 变更案 §6.3：拍板前就看清谁站哪边，而不是等落定日志才知道
                string stance = DescribeSupportFor(kingdom, state, level);
                if (!string.IsNullOrEmpty(stance)) hint += "\n" + stance;

                // 签名：InquiryElement(标识, 标题, 图标, 是否可选, 悬浮提示)
                options.Add(new InquiryElement(level, DraftGenerator.NameOf(level), null, true, hint));
            }

            return options;
        }

        /// <summary>
        /// 替代支付输入框（变更案 §6.1 第 2 步）：在档位允许的比例内，让玩家自己决定
        /// 用多少第纳尔去替代多少影响力——而不是只能接受固定比例。
        ///
        /// 用 `TextInquiryData`（`InquiryData` 不支持文本输入，见 FiefAuctionUI 的说明）。
        /// 这里同样**只放行、不扣费**，扣费留给 FinalizeResolution 落定时。
        /// </summary>
        private static void ShowSubstituteInput(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int lobbyGold, List<Clan> opponents, bool isRuler)
        {
            int baseInfluence = ResolutionCost.BaseInfluenceCost(state, playerClan, level);
            int maxSubstitute = ResolutionCost.MaxSubstituteInfluence(state, playerClan, level);
            int perInfluence = RoundtableSettings.Instance?.GoldPerInfluence ?? 1000;

            // —— 自绘路径（默认）：通用界面的**数字键盘模式**（第二套组件）——
            if (M2Ui.Enabled)
            {
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("substitute_title"),
                    HeadLine = Localizer.Get("substitute_head", DraftGenerator.NameOf(level),
                        baseInfluence, maxSubstitute, perInfluence,
                        lobbyGold > 0 ? Localizer.Get("substitute_lobby_note", lobbyGold) : ""),
                    SubLine = Localizer.Get("substitute_subline"),
                    FootNote = Localizer.Get("substitute_footnote"),
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("substitute_confirm"),
                    CancelLabel = Localizer.Get("substitute_cancel"),
                    LogTag = "[提案代价]",
                    NumberInput = new M2NumberInputSpec
                    {
                        Min = 0,
                        Max = maxSubstitute,
                        Initial = 0,
                        UnitLabel = Localizer.Get("unit_points"),
                        StepSmall = 1,
                        StepLarge = 10,
                        // ⚠ Preview 必须是纯函数：ApplySubstitute 只做算术、无副作用（已核验源码）
                        Preview = v =>
                        {
                            ResolutionCost.ApplySubstitute(state, playerClan, level, v, lobbyGold,
                                out int inf, out int gold);
                            bool ok = ResolutionCost.CanAfford(playerClan, inf, gold);
                            return Localizer.Get("substitute_preview", v, inf, gold)
                                 + (ok ? "" : Localizer.Get("substitute_preview_short"));
                        },
                        OnConfirm = v =>
                        {
                            ResolutionCost.ApplySubstitute(state, playerClan, level, v, lobbyGold,
                                out int influence, out int gold);
                            if (!ResolutionCost.CanAfford(playerClan, influence, gold))
                            {
                                NotifySubstituteShortfall(playerClan, influence, gold);
                                ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state));
                                return;
                            }
                            ContinueProposal(kingdom, state, playerClan, level, isRuler, influence, gold);
                        },
                    },
                    // 取消：回到重选档位（与原生 TextInquiryData 的取消语义一致）
                    OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                });
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine(Localizer.Get("substitute_native_head", DraftGenerator.NameOf(level), baseInfluence));
            sb.AppendLine(Localizer.Get("substitute_native_max", maxSubstitute, perInfluence));
            if (lobbyGold > 0) sb.AppendLine(Localizer.Get("substitute_native_lobby", lobbyGold));
            sb.AppendLine();
            sb.AppendLine(Localizer.Get("substitute_native_prompt", maxSubstitute));

            ShowInquiryNextFrame(() => InformationManager.ShowTextInquiry(new TextInquiryData(
                Localizer.Get("substitute_title"),
                sb.ToString(),
                true,
                true,
                Localizer.Get("substitute_confirm"),
                Localizer.Get("substitute_cancel"),
                input =>
                {
                    int substituted;
                    if (!int.TryParse(input?.Trim(), out substituted)) substituted = 0;

                    ResolutionCost.ApplySubstitute(state, playerClan, level, substituted, lobbyGold,
                        out int influence, out int gold);

                    if (!ResolutionCost.CanAfford(playerClan, influence, gold))
                    {
                        NotifySubstituteShortfall(playerClan, influence, gold);
                        ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state));
                        return;
                    }

                    ContinueProposal(kingdom, state, playerClan, level, isRuler, influence, gold);
                },
                // 取消：回到重选档位（代价确认的局部变量不在本方法作用域，故不回弹它）
                () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                false)));
        }

        /// <summary>
        /// 某档位的支持/反对名单（变更案 §6.3）：列出影响力最大的若干家族各自站哪边。
        /// 让玩家在拍板前就看清"谁支持、谁反对"，而不是等落定日志才看到——
        /// 这也直接影响他要不要花钱去游说。
        /// </summary>
        private static string DescribeSupportFor(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            var supporters = new List<string>();
            var opposers = new List<string>();

            foreach (var c in kingdom.Clans.OrderByDescending(x => x.Influence).Take(5))
            {
                if (c?.Leader == null) continue;
                float s = DraftGenerator.CalculateClanSupportForDraft(state, c, level);
                if (s >= SupportThreshold) supporters.Add(c.Name.ToString());
                else opposers.Add(c.Name.ToString());
            }

            if (supporters.Count == 0 && opposers.Count == 0) return "";
            return $"{RoundtableUIConstants.SupportPrefix}{string.Join("、", supporters)}"
                 + $" / {RoundtableUIConstants.OpposePrefix}{string.Join("、", opposers)}";
        }

        /// <summary>
        /// 拼装圆桌会议正文：三角指数条 + 国情倾向 + 关键领主提案摘要 + 身份说明。
        /// 对应蓝图 §4.1 第三步的"显示三角指数仪表盘 / 显示关键领主提案摘要"。
        /// </summary>
        private static string BuildCouncilText(Kingdom kingdom, KingdomState state, bool isRuler)
        {
            var sb = new StringBuilder();
            // 战况驱动后会议不再按会期排队，标题要点明"第几届、为何而开"，
            // 否则同一年里的数场会议看起来毫无区别，玩家无从判断这次要决断什么
            string termLabel = string.IsNullOrEmpty(state.CouncilTermLabel)
                ? Localizer.Get("term_annual")
                : state.CouncilTermLabel;
            sb.AppendLine(Localizer.Get("council_term_line",
                kingdom.Name, state.CouncilYear, state.CouncilTerm, termLabel));

            string reason = RoundtableEngine.ReasonPhrase(state.RoundtableReason, state);
            if (!string.IsNullOrEmpty(reason)) sb.AppendLine(reason.TrimEnd('，', '：'));

            // 和平期常设会议务必讲清"不会替你宣战"，否则玩家选了进攻档却发现没开战会一头雾水
            if (state.RoundtableReason == RoundtableReason.Peacetime)
            {
                sb.AppendLine();
                sb.AppendLine(Localizer.Get("note_peacetime"));
            }

            // 政体（2026-09-11）：先讲清"本国是怎么议事的"。
            // 提案者权重、通过门槛、提案代价全都随政体变；不先亮制度，
            // 玩家随后看到的支持度与代价会显得莫名其妙（"为什么我的提案比别人贵"）。
            var gov = RoundtableEngine.GetGovernment(kingdom);
            sb.AppendLine($"{Localizer.Get("gov_label")}{Localizer.Pick(gov.Name, gov.NameEn)}"
                          + $"{Localizer.Get("gov_summary_sep")}{Localizer.Pick(gov.Summary, gov.SummaryEn)}");

            sb.AppendLine();
            sb.AppendLine(Localizer.Get("council_index_id", Bar(state.IdIndex), state.IdIndex));
            sb.AppendLine(Localizer.Get("council_index_ego", Bar(state.EgoIndex), state.EgoIndex));
            sb.AppendLine(Localizer.Get("council_index_superego", Bar(state.SuperEgoIndex), state.SuperEgoIndex));
            sb.AppendLine();
            sb.AppendLine($"{Localizer.Get("national_tendency")}{DraftGenerator.NameOf(DraftGenerator.GetNationalTendency(state))}");
            sb.AppendLine();
            sb.AppendLine(Localizer.Get("key_clan_proposals"));

            foreach (var proposal in DraftGenerator.BuildProposals(kingdom, state, SummaryProposalCount))
            {
                sb.AppendLine($"  {ClanName(proposal.ClanId)}：{DraftGenerator.Describe(proposal)}");
            }

            sb.AppendLine();
            sb.AppendLine(isRuler
                ? Localizer.Get("identity_ruler")
                : Localizer.Get("identity_vassal"));

            return sb.ToString();
        }

        /// <summary>把 0-100 的指数画成文本进度条；无仪表盘时用它直观比较三项指数。</summary>
        private static string Bar(float value)
        {
            int filled = (int)Math.Round(value / 100f * BarLength);
            filled = Math.Max(0, Math.Min(BarLength, filled));
            return new string('█', filled) + new string('░', BarLength - filled);
        }

        private static string ClanName(string clanId)
        {
            var clan = Clan.All.FirstOrDefault(c => c.StringId == clanId);
            return clan != null ? clan.Name.ToString() : clanId;
        }

        /// <summary>
        /// 提出提案：玩家家族对该草案押上全部影响力，其余家族仍按性格与国情表态，
        /// 重新裁定后得出决议。提案能否过关，取决于提案者的影响力够不够大。
        /// </summary>
        private static void OnPropose(Kingdom kingdom, KingdomState state, List<InquiryElement> selected)
        {
            var playerClan = Clan.PlayerClan;
            if (playerClan == null || selected == null || selected.Count == 0) return;

            var level = (MobilizationLevel)selected[0].Identifier;
            bool isRuler = RoundtableEngine.IsPlayerRuler(kingdom);

            // 代价：按档位固定影响力；远征/大远征可用第纳尔替代部分或全部（变更案 §3，见 ResolutionCost）。
            ResolutionCost.CalculateFinalCost(state, playerClan, level, out int influenceCost, out int goldCost);
            var opponents = DraftGenerator.GetOpposingClans(kingdom, level);

            // 进入游说拉票步骤（变更案 §3，P3）：先决定要不要花钱买票，再一并付费落定。
            ShowLobby(kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler);
        }

        /// <summary>
        /// 游说拉票（变更案 §3，P3）：玩家定档后、付费前，可花第纳尔把其他家族的票拉到自己这边。
        /// 每票消耗 <see cref="ResolutionCost.LobbyGoldCost"/>（默认 20000 第纳尔 ＝ 20 影响力 ×「影响力兑金比率」，
        /// 100% 可替代），在裁定里把被游说家族对该档的支持度拉满（等同押上影响力附议）。
        /// 已支持本档（支持度 ≥ 50）的家族不列入可游说对象；多选、可跳过。短期状态，不持久化。
        /// </summary>
        private static void ShowLobby(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int influenceCost, int goldCost, List<Clan> opponents, bool isRuler)
        {
            _lobbiedClans.Clear();
            var monarch = kingdom.RulingClan;
            var lobbyable = new List<M2ChoiceItem>();
            int perVote = ResolutionCost.LobbyGoldCost(1);   // 单价一次算出，循环内共用

            foreach (var c in kingdom.Clans)
            {
                if (c == playerClan || c == monarch || c.Leader == null) continue;
                float support = DraftGenerator.CalculateClanSupportForDraft(state, c, level);
                if (support >= SupportThreshold) continue;   // 已支持：无需游说

                string stance = Localizer.Get(support > NeutralStanceThreshold
                    ? "lobby_stance_neutral" : "lobby_stance_oppose");
                string detail = Localizer.Get("lobby_detail", stance, support, perVote);
                lobbyable.Add(new M2ChoiceItem(c.StringId, c.Name?.ToString() ?? c.StringId,
                    Localizer.Get("lobby_row_hint", stance, support), true, null, detail));
            }

            if (lobbyable.Count == 0)
            {
                // 没有可游说的家族（都已支持）→ 直接进代价确认
                ShowCostConfirmation(kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler);
                return;
            }

            // —— 自绘路径（默认）：多选列表，右下「确认游说」/「不游说，直接提案」——
            if (M2Ui.Enabled)
            {
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("lobby_title"),
                    HeadLine = Localizer.Get("lobby_head", DraftGenerator.NameOf(level), perVote),
                    SubLine = Localizer.Get("lobby_subline", ResolutionCost.DescribeCost(influenceCost, goldCost)),
                    FootNote = Localizer.Get("lobby_footnote"),
                    Items = lobbyable,
                    MultiSelect = true,
                    PrimaryLabel = Localizer.Get("lobby_confirm"),
                    CancelLabel = Localizer.Get("lobby_skip"),
                    LogTag = "[游说]",
                    OnConfirm = ids => ConfirmLobby(kingdom, state, playerClan, level,
                        influenceCost, goldCost, opponents, isRuler, ids),
                    // 「不游说，直接提案」：跳过游说、直接进入代价确认（ShowCostConfirmation 内部已挂到下一帧）。
                    // 这里若退回第一阶段重选档位，就与按钮文案不符了——属最伤信任的文案/行为漂移。
                    OnCancel = () => ShowCostConfirmation(kingdom, state, playerClan, level,
                        influenceCost, goldCost, opponents, isRuler),
                });
                return;
            }

            // —— 原生兜底（MCM「新版自绘界面」关闭时走这条）——
            var nativeOptions = new List<InquiryElement>();
            foreach (var item in lobbyable)
            {
                var clan = Clan.All.FirstOrDefault(x => x.StringId == item.Id);
                if (clan != null)
                    nativeOptions.Add(new InquiryElement(clan, item.Title, null, true, item.Detail));
            }

            var sb = new StringBuilder();
            sb.AppendLine(Localizer.Get("lobby_native_head", DraftGenerator.NameOf(level)));
            sb.AppendLine(Localizer.Get("lobby_native_price", ResolutionCost.LobbyGoldCost(1)));
            sb.AppendLine(Localizer.Get("lobby_native_cost", ResolutionCost.DescribeCost(influenceCost, goldCost)));
            sb.AppendLine(Localizer.Get("lobby_native_hint"));

            var data = new MultiSelectionInquiryData(
                Localizer.Get("lobby_title"),
                sb.ToString(),
                nativeOptions,
                true,   // 允许退出
                0,      // 至少 0 项（可不选 = 不游说）
                nativeOptions.Count,
                Localizer.Get("lobby_confirm"),
                Localizer.Get("lobby_skip"),
                (List<InquiryElement> sel) => ConfirmLobby(kingdom, state, playerClan, level,
                    influenceCost, goldCost, opponents, isRuler, ToClanIds(sel)),
                (List<InquiryElement> sel) => ShowCostConfirmation(
                    kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler),
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>原生勾选结果 → 家族 StringId 列表（自绘与原生两条路径的统一入参口径）。</summary>
        private static List<string> ToClanIds(List<InquiryElement> selected)
        {
            var ids = new List<string>();
            if (selected == null) return ids;
            foreach (var e in selected)
                if (e.Identifier is Clan c && c != null) ids.Add(c.StringId);
            return ids;
        }

        /// <summary>
        /// 游说确认：记录被选中的家族，预览游说后的支持度，再进入合并代价确认（提案 + 游说一并付费）。
        /// </summary>
        private static void ConfirmLobby(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int influenceCost, int goldCost, List<Clan> opponents, bool isRuler, List<string> clanIds)
        {
            _lobbiedClans.Clear();
            if (clanIds != null)
            {
                foreach (var id in clanIds)
                {
                    if (!string.IsNullOrEmpty(id)) _lobbiedClans.Add(id);
                }
            }

            // 按"实际解析得出家族"的票数计费，而非按勾选项数：
            // 若某家族在弹窗与确认之间已覆灭，解析不到就不该收钱——
            // 否则会出现"付了 N 票的钱、只生效 M 票"的错位。
            var lobbied = ResolveLobbiedClans();
            int count = lobbied.Count;
            int lobbyGold = ResolutionCost.LobbyGoldCost(count);

            if (count > 0)
            {
                var names = string.Join("、", lobbied.Select(c => c.Name.ToString()));
                // 同样用 LogError 始终写入：游说扣费是核对"付了多少、买了几票"的依据，须可查
                RoundtableDiagnostics.LogError($"[游说] {playerClan.Name} 花费 {lobbyGold} 第纳尔游说 {count} 家：{names}");
            }

            // 预览游说后的支持度（仅展示，落定时会再算一次真实值）
            float? preview = null;
            if (count > 0)
            {
                preview = isRuler
                    ? DraftGenerator.GeneratePlayerResolution(kingdom, state, playerClan, level, null, null, lobbied).PassedScore
                    : DraftGenerator.GenerateResolutionWithPlayerProposal(
                        kingdom, state, kingdom.RulingClan,
                        DraftGenerator.GetClanProposal(kingdom, kingdom.RulingClan),
                        playerClan, level, lobbied).PassedScore;
            }

            ShowCostConfirmation(kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler,
                lobbyGold, count, preview);
        }

        /// <summary>把已游说的家族 ID 解析为 Clan 列表（传给 DraftGenerator 参与裁定）。</summary>
        private static List<Clan> ResolveLobbiedClans()
        {
            var list = new List<Clan>();
            foreach (var c in Clan.All)
                if (_lobbiedClans.Contains(c.StringId)) list.Add(c);
            return list;
        }

        /// <summary>
        /// 决议支持度拆解（变更案 §6.3 游说状态显示）：列出支持/反对家族，
        /// 被游说者附「已游说✓」标记。用于落定日志，让玩家看清这一票是怎么拉来的。
        /// </summary>
        private static string DescribeLobbySupport(Kingdom kingdom, StrategicResolution resolution)
        {
            var supporters = new List<string>();
            var opposers = new List<string>();
            foreach (var c in kingdom.Clans)
            {
                if (c.Leader == null) continue;
                float s = resolution.ClanSupport.TryGetValue(c.StringId, out float v) ? v : 0f;
                string mark = _lobbiedClans.Contains(c.StringId) ? $"（{RoundtableUIConstants.LobbiedMark}）" : "";
                if (s >= SupportThreshold) supporters.Add($"{c.Name}{mark}");
                else opposers.Add($"{c.Name}{mark}");
            }
            return $"{RoundtableUIConstants.SupportPrefix}{string.Join("、", supporters)} / {RoundtableUIConstants.OpposePrefix}{string.Join("、", opposers)}";
        }

        /// <summary>
        /// 提案继续：影响力已扣除后，君主+进攻性进入第二阶段点名目标，否则直接落定。
        /// </summary>
        private static void ContinueProposal(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level, bool isRuler,
            int influenceCost, int goldCost)
        {
            // 君主 + 进攻性决议进入第二阶段：光定"打什么仗"不够，还得定"打哪一处"。
            // 封臣只提案、不决定目标，故不进第二阶段（用兵目标由君主裁定）。
            if (isRuler && DraftGenerator.IsOffensive(level))
            {
                ShowInquiryNextFrame(
                    () => ShowTargetSelection(kingdom, state, playerClan, level, influenceCost, goldCost));
                return;
            }

            FinalizeResolution(kingdom, state, playerClan, level, null, isRuler, influenceCost, goldCost);
        }

        /// <summary>
        /// 扣除提案代价：影响力走 ChangeClanInfluenceAction；第纳尔只能走 Hero.ChangeHeroGold
        /// （Clan.Gold 与 Town.Gold 均为只读，直接写会编译不过——见 StateManager 注释）。
        /// </summary>
        private static void PayProposalCost(Clan clan, int influence, int gold)
        {
            // 扣费统一走 ResolutionCost.ApplyCost（单一数据源）：
            // UI（玩家）与 Engine（AI）共用同一出口，避免两处各写一份而出现"玩家扣了、AI 没扣"的漂移。
            ResolutionCost.ApplyCost(clan, influence, gold);
        }

        /// <summary>
        /// 提案代价的二次确认：列出反对派与总消耗（影响力/第纳尔），玩家确认后扣费并继续，
        /// 取消则回到第一阶段重选。
        /// </summary>
        private static void ShowCostConfirmation(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int influenceCost, int goldCost, List<Clan> opponents, bool isRuler,
            int lobbyGold = 0, int lobbyCount = 0, float? previewScore = null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Localizer.Get("costconfirm_opposed_head", DraftGenerator.NameOf(level)));
            foreach (var c in opponents.Take(4))
            {
                sb.AppendLine(Localizer.Get("costconfirm_opposed_row", c.Name,
                    DraftGenerator.NameOf(DraftGenerator.GetClanProposal(kingdom, c))));
            }
            if (opponents.Count > 4)
                sb.AppendLine(Localizer.Get("costconfirm_opposed_more", opponents.Count));
            if (lobbyCount > 0)
            {
                sb.AppendLine(Localizer.Get("costconfirm_lobby_line", lobbyCount, lobbyGold));
                if (previewScore.HasValue)
                    sb.AppendLine(Localizer.Get("costconfirm_lobby_preview", previewScore.Value));
            }
            sb.AppendLine();
            // 代价文案由 ResolutionCost 统一给出（单一数据源），避免界面与实扣口径漂移。
            int totalGold = goldCost + lobbyGold;
            // 付不起必须当场讲清：代价是约束而不是装饰——否则会出现"只有 4 万金币却推行了
            // 需要 19 万的决议"（扣费被 clamp 到 0，提案照样生效）。
            bool affordable = ResolutionCost.CanAfford(playerClan, influenceCost, totalGold);
            sb.AppendLine(Localizer.Get("costconfirm_total", ResolutionCost.DescribeCost(influenceCost, totalGold)));
            sb.AppendLine(Localizer.Get("costconfirm_wealth", playerClan.Influence, playerClan.Leader?.Gold ?? playerClan.Gold));
            sb.AppendLine(affordable
                ? Localizer.Get("costconfirm_ask")
                : Localizer.Get("costconfirm_unaffordable"));

            // —— 自绘路径（默认）：一行"确认并提案" + 会议头摊开反对派 + 详情带摊开总账 ——
            // ⚠ 文案要压进三层（会议头 2 行 / 信息行 1 行 / 详情带 ≈4 行），比原生 sb 紧：
            //   详情带高度由 prefab 定死（SuggestedHeight 118），超出的会被裁，
            //   故反对派只列前 4 家 + 计数（与原生同口径，只是更紧）。
            if (M2Ui.Enabled)
            {
                string oppLine = Localizer.Get("costconfirm_opp_line",
                    string.Join("、", opponents.Take(4).Select(c => c.Name.ToString()))
                    + (opponents.Count > 4 ? Localizer.Get("costconfirm_opp_more", opponents.Count) : ""));

                var detail = new StringBuilder();
                detail.Append(Localizer.Get("costconfirm_total", ResolutionCost.DescribeCost(influenceCost, totalGold)));
                detail.Append("\n" + Localizer.Get("costconfirm_wealth",
                    playerClan.Influence, playerClan.Leader?.Gold ?? playerClan.Gold));
                if (lobbyCount > 0)
                    detail.Append("\n" + Localizer.Get("costconfirm_lobby_compact", lobbyCount, lobbyGold)
                        + (previewScore.HasValue
                            ? Localizer.Get("costconfirm_lobby_preview_inline", previewScore.Value) : ""));
                detail.Append(affordable
                    ? Localizer.Get("costconfirm_detail_confirm")
                    : Localizer.Get("costconfirm_detail_unaffordable"));

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("proposal_cost_title"),
                    HeadLine = Localizer.Get("costconfirm_head", DraftGenerator.NameOf(level), oppLine),
                    SubLine = Localizer.Get("costconfirm_total", ResolutionCost.DescribeCost(influenceCost, totalGold))
                              + (lobbyCount > 0 ? Localizer.Get("costconfirm_subline_lobby", lobbyGold) : ""),
                    FootNote = affordable
                        ? Localizer.Get("costconfirm_foot_ok")
                        : Localizer.Get("costconfirm_foot_no"),
                    Items = new List<M2ChoiceItem>
                    {
                        new M2ChoiceItem("ok",
                            affordable ? Localizer.Get("costconfirm_item_ok") : Localizer.Get("costconfirm_item_no"),
                            affordable ? ResolutionCost.DescribeCost(influenceCost, totalGold) : Localizer.Get("costconfirm_item_pay_no"),
                            affordable,
                            Localizer.Get("costconfirm_item_pay_no_detail", ResolutionCost.DescribeCost(influenceCost, totalGold)),
                            detail.ToString()),
                    },
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("proposal_cost_confirm"),
                    CancelLabel = Localizer.Get("proposal_cost_cancel"),
                    LogTag = "[提案代价]",
                    OnConfirm = ids =>
                    {
                        // 该档位允许用钱替代时，先让玩家自己决定替代多少（变更案 §6.1 第 2 步）。
                        // 此前是按档位的固定比例自动替代，玩家只能全盘接受。
                        if (ResolutionCost.MaxSubstituteInfluence(state, playerClan, level) > 0)
                        {
                            ShowSubstituteInput(kingdom, state, playerClan, level, totalGold, opponents, isRuler);
                            return;
                        }
                        // 二次核验：即使按钮可见（或将来改动绕过界面）也不放行付不起的提案
                        if (!ResolutionCost.CanAfford(playerClan, influenceCost, totalGold)) return;
                        // 此处**只放行、不扣费**：后面还有"选国 / 选具体目标"两步，玩家在那里点"返回"合法；
                        // 若此刻就扣，中途退出即成"钱花了、决议没定"（实测：付了 42636 却没落定大远征）。
                        ContinueProposal(kingdom, state, playerClan, level, isRuler, influenceCost, totalGold);
                    },
                    OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                });
                return;
            }

            // 挂到下一帧再弹：与 ShowInquiryNextFrame 同理——当前问询（六选一）的回调里直接弹新框，
            // 新框会被紧接着的"关闭旧框"动作一并关掉/卡住，须避开同帧时序。
            ShowInquiryNextFrame(() => InformationManager.ShowInquiry(new InquiryData(
                Localizer.Get("proposal_cost_title"),
                sb.ToString(),
                affordable,   // 付不起时不显示"确认"按钮，只能返回重选
                true,
                Localizer.Get("proposal_cost_confirm"),
                Localizer.Get("proposal_cost_cancel"),
                () =>
                {
                    // 该档位允许用钱替代时，先让玩家自己决定替代多少（变更案 §6.1 第 2 步）。
                    // 此前是按档位的固定比例自动替代，玩家只能全盘接受。
                    if (ResolutionCost.MaxSubstituteInfluence(state, playerClan, level) > 0)
                    {
                        ShowSubstituteInput(kingdom, state, playerClan, level, totalGold, opponents, isRuler);
                        return;
                    }

                    // 二次核验：即使按钮可见（或将来改动绕过界面）也不放行付不起的提案
                    if (!ResolutionCost.CanAfford(playerClan, influenceCost, totalGold)) return;

                    // 此处**只放行、不扣费**：后面还有"选国 / 选具体目标"两步，
                    // 玩家在那里点"返回"是合法操作；若此刻就扣，中途退出即成"钱花了、决议没定"
                    // （实测：玩家付了 42636 后并未落定大远征决议）。
                    // 扣费推迟到 FinalizeResolution 真正落定决议时。
                    ContinueProposal(kingdom, state, playerClan, level, isRuler, influenceCost, totalGold);
                },
                () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                ""), true, false));
        }

        /// <summary>
        /// 第二阶段：点名具体用兵目标（"打哪一处"，大远征除外——大远征走 ShowTargetKingdomSelection 选国）。
        /// 只列出该等级矛头类型对应的敌方据点——骚扰选村镇、袭击选城堡、远征选城市；
        /// 大远征以"国家"为矛头，不在据点层点名，改由 UI 让玩家选定远征哪一国。
        /// 按距我方疆域由近及远排序，避免把上百个据点一股脑塞进问询框。
        ///
        /// "返回"回到第一阶段重选等级；此时国情数据照旧，仅重新展示，不重播过场。
        /// </summary>
        private static void ShowTargetSelection(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int influenceCost, int goldCost)
        {
            // 大远征的矛头是"国家"：第二阶段改走选国流程，让玩家从敌国里挑一个主攻对象
            if (level == MobilizationLevel.GreatExpedition)
            {
                ShowTargetKingdomSelection(kingdom, state, playerClan, influenceCost, goldCost);
                return;
            }

            var candidates = DraftGenerator.GetTargetCandidates(kingdom, state, level, MaxTargetOptions);

            // 无对应类型的敌方据点（如敌国一座城都没有）时直接落地，
            // 退回"按类型由 AI 自选"的既有行为，绝不弹空列表把流程卡住
            if (candidates.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("target_none", DraftGenerator.TargetKindOf(level)));
                FinalizeResolution(kingdom, state, playerClan, level, null, true, influenceCost, goldCost);
                return;
            }

            // —— 自绘路径（默认）：一屏列出候选据点，单行一项 ——
            if (M2Ui.Enabled)
            {
                var items = candidates.Select(s => new M2ChoiceItem(
                    s.StringId,
                    s.Name?.ToString() ?? "",
                    DraftGenerator.TargetKindOf(level),
                    true, null,
                    Localizer.Get("target_item_hint", DraftGenerator.TargetKindOf(level),
                        s.MapFaction?.Name?.ToString() ?? "", s.Name))).ToList();

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("target_title"),
                    HeadLine = Localizer.Get("target_desc", DraftGenerator.NameOf(level),
                        DraftGenerator.TargetKindOf(level)),
                    SubLine = Localizer.Get("target_subline", MaxTargetOptions),
                    FootNote = Localizer.Get("target_footnote"),
                    Items = items,
                    MultiSelect = true,      // **2026-09-28**：目标**可多选**（"单一多选"：矛头仍单一，据点多选）
                    PrimaryLabel = Localizer.Get("target_confirm"),
                    CancelLabel = Localizer.Get("target_back"),
                    LogTag = "[提案目标]",
                    OnConfirm = ids =>
                    {
                        // 多选：把选中的**全部**据点交给决议（**全部达成**才算完成既定任务）
                        var picked = (ids ?? new List<string>())
                            .Select(id => Settlement.All.FirstOrDefault(x => x.StringId == id))
                            .Where(x => x != null).ToList();
                        FinalizeResolution(kingdom, state, playerClan, level, picked, true, influenceCost, goldCost);
                    },
                    OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                });
                return;
            }

            var options = new List<InquiryElement>();
            foreach (var settlement in candidates)
            {
                string owner = settlement.MapFaction?.Name?.ToString() ?? "";
                // 悬浮提示补上所属国与类型，同名据点也能区分
                string hint = Localizer.Get("target_native_hint", DraftGenerator.TargetKindOf(level), owner);
                options.Add(new InquiryElement(settlement, settlement.Name?.ToString() ?? "", null, true, hint));
            }

            var data = new MultiSelectionInquiryData(
                Localizer.Get("target_title"),
                Localizer.Get("target_desc", DraftGenerator.NameOf(level), DraftGenerator.TargetKindOf(level)),
                options,
                false,  // 不显示"退出"
                1,      // 至少选一项
                candidates.Count,   // **至多 = 候选数**（**2026-09-28**：目标由"单选"改为**可多选**）
                Localizer.Get("target_confirm"),
                Localizer.Get("target_back"),
                (List<InquiryElement> sel) =>
                {
                    if (sel == null || sel.Count == 0) return;
                    var picked = sel.Select(e => e?.Identifier as Settlement).Where(s => s != null).ToList();
                    FinalizeResolution(kingdom, state, playerClan, level, picked, true,
                        influenceCost, goldCost);
                },
                (List<InquiryElement> sel) => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                "",     // 音效路径
                false); // 不插队

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>
        /// 大远征专属第二阶段：选定远征哪一国（主攻国）。
        /// 列出可远征的敌国（本次会议战线优先 → 已交战敌国 → 全境和平则所有他国），
        /// 多国交战时玩家可从中挑一个"主要打的"。选中后决议锁该国的全国加成，
        /// 表现为"全面远征那个国家"（具体据点由 AI 在类型加成下自行挑选）。
        /// </summary>
        private static void ShowTargetKingdomSelection(
            Kingdom kingdom, KingdomState state, Clan playerClan, int influenceCost, int goldCost)
        {
            var candidates = DraftGenerator.GetTargetKingdomCandidates(kingdom, state);

            if (candidates.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("target_none",
                    DraftGenerator.TargetKindOf(MobilizationLevel.GreatExpedition)));
                FinalizeResolution(kingdom, state, playerClan, MobilizationLevel.GreatExpedition, null, true,
                    influenceCost, goldCost);
                return;
            }

            // —— 自绘路径（默认）：一屏列出可远征的敌国，单行一项 ——
            if (M2Ui.Enabled)
            {
                var items = candidates.Select(k =>
                {
                    int fiefs = k.Fiefs != null ? k.Fiefs.Count : 0;
                    return new M2ChoiceItem(k.StringId, k.Name?.ToString() ?? "",
                        Localizer.Get("target_kingdom_item_hint", fiefs),
                        true, null,
                        Localizer.Get("target_kingdom_item_detail", fiefs));
                }).ToList();

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("target_title"),
                    HeadLine = Localizer.Get("target_kingdom_desc"),
                    SubLine = Localizer.Get("target_kingdom_subline"),
                    FootNote = Localizer.Get("target_kingdom_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("target_confirm"),
                    CancelLabel = Localizer.Get("target_back"),
                    LogTag = "[提案目标]",
                    OnConfirm = ids =>
                    {
                        var target = Kingdom.All.FirstOrDefault(x => x.StringId == ids[0]);
                        FinalizeResolution(kingdom, state, playerClan, MobilizationLevel.GreatExpedition,
                            null, true, influenceCost, goldCost, target);
                    },
                    OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                });
                return;
            }

            var options = new List<InquiryElement>();
            foreach (var k in candidates)
            {
                int fiefs = k.Fiefs != null ? k.Fiefs.Count : 0;
                string hint = Localizer.Get("target_kingdom_native_hint", fiefs);
                options.Add(new InquiryElement(k, k.Name?.ToString() ?? "", null, true, hint));
            }

            var data = new MultiSelectionInquiryData(
                Localizer.Get("target_title"),
                Localizer.Get("target_kingdom_desc"),
                options,
                false,  // 不显示"退出"
                1,      // 至少选一项
                1,      // 至多选一项 —— 单选一个主攻国
                Localizer.Get("target_confirm"),
                Localizer.Get("target_back"),
                (List<InquiryElement> sel) =>
                {
                    if (sel == null || sel.Count == 0) return;
                    FinalizeResolution(kingdom, state, playerClan, MobilizationLevel.GreatExpedition,
                        null, true, influenceCost, goldCost, sel[0].Identifier as Kingdom);
                },
                (List<InquiryElement> sel) => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
                "",     // 音效路径
                false); // 不插队

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>
        /// 落定决议：
        ///   - 君主（isRuler=true）：玩家提案即决议，直接采用其选择（不再被全局重打分覆盖）；
        ///   - 封臣（isRuler=false）：提案押上家族影响力，与 AI 君主的提案竞争裁定，最终决定权在君主。
        /// </summary>
        /// <param name="targets">君主点名的具体据点（**可多选**）；封臣不点名（null），由 AI 按类型自行挑选。</param>
        private static void FinalizeResolution(
            Kingdom kingdom, KingdomState state, Clan playerClan,
            MobilizationLevel level, List<Settlement> targets, bool isRuler,
            int influenceCost, int goldCost, Kingdom targetKingdom = null)
        {
            var lobbiedClans = ResolveLobbiedClans();

            if (isRuler)
            {
                // 君主：玩家提案即决议（大远征传 targetKingdom，其余档传 targets＝**可多选**的据点列表）
                state.CurrentResolution =
                    DraftGenerator.GeneratePlayerResolution(kingdom, state, playerClan, level, targets, targetKingdom, lobbiedClans);
            }
            else
            {
                // 封臣：提案押上家族影响力，最终由 AI 君主裁定（君主提案与玩家提案竞争）
                var monarch = kingdom.RulingClan;
                var monarchProposal = monarch != null
                    ? DraftGenerator.GetClanProposal(kingdom, monarch)
                    : MobilizationLevel.Build;
                state.CurrentResolution = DraftGenerator.GenerateResolutionWithPlayerProposal(
                    kingdom, state, monarch, monarchProposal, playerClan, level, lobbiedClans);
            }

            // **决议计时起点**（**2026-09-28**）：玩家在 UI 落定决议时直接写 CurrentResolution、
            // 不经过 TriggerCouncil，故必须在此补刷 StartDay。
            // ⚠️ 按用户口径，**只有大远征**有时间上限（它不能议和、没有别的出口）；
            //    骚扰/袭击/远征的出口是"**目标达成**"（见 `WarObjective` 账本），**不设时间**。
            if (state.CurrentResolution != null)
                state.CurrentResolution.StartDay =
                    RoundtableEngine.HasTerm(state.CurrentResolution.Level) ? state.CouncilDay : 0;

            // 代价在决议**真正落定**时才扣。
            // 此前扣在"代价确认"那一步，但后面还有选国/选目标两步且允许返回，
            // 中途退出就成了"钱花了、决议没定"（实测：玩家付了 42636 却没落定大远征）。
            PayProposalCost(playerClan, influenceCost, goldCost);

            string supportLine = _lobbiedClans.Count > 0
                ? " | " + DescribeLobbySupport(kingdom, state.CurrentResolution)
                : "";
            RoundtableDiagnostics.Log(
                $"[提案] {playerClan.Name}（影响力 {playerClan.Influence:F0}）提出「{DraftGenerator.NameOf(level)}」"
                + (targets != null && targets.Count > 0
                    ? $"，点名目标 {string.Join("、", targets.Select(t => t.Name?.ToString()))}（{targets.Count} 个）"
                    : "（未点名具体目标）")
                + (lobbiedClans.Count > 0 ? $"，游说 {lobbiedClans.Count} 家" : "")
                + $" → 决议 {DraftGenerator.Describe(state.CurrentResolution)}{supportLine}");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_council_resolution",
                DraftGenerator.Describe(state.CurrentResolution)));
            _lobbiedClans.Clear();
        }

        /// <summary>
        /// 不提案：君主交由议会决定；封臣附议君主裁定——均沿用 TriggerCouncil 已算好的决议。
        /// </summary>
        private static void OnAbstain(Kingdom kingdom, KingdomState state)
        {
            RoundtableDiagnostics.Log($"[附议] {kingdom.Name}：沿用议会裁定 {DraftGenerator.Describe(state.CurrentResolution)}");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_council_abstain",
                DraftGenerator.Describe(state.CurrentResolution)));
        }

        // ———— M2 自绘界面的交接点（M2-设计简报.md §二"替换点"）————
        // 自绘屏只负责"选定哪一档"，选定后从这里交回原生后续流程（游说 → 代价确认 → 目标选择 → 落定）。
        // 原生与自绘共用同一条下游链路，保证"同一输入同一输出"（M2-设计简报.md §七 验收 3）。
        // 注意：调用方须保证本方法在**下一帧**执行（见 M2CouncilSelectScreen.ProcessPendingHandoff）。

        /// <summary>玩家已在自绘界面选定档位：与 OnPropose 同口径进入游说 → 代价确认 → 落定。</summary>
        public static void ProposeFromExternal(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            var playerClan = Clan.PlayerClan;
            if (playerClan == null) return;

            _lobbiedClans.Clear();
            ResolutionCost.CalculateFinalCost(state, playerClan, level, out int influenceCost, out int goldCost);
            var opponents = DraftGenerator.GetOpposingClans(kingdom, level);
            ShowLobby(kingdom, state, playerClan, level, influenceCost, goldCost, opponents,
                RoundtableEngine.IsPlayerRuler(kingdom));
        }

        /// <summary>玩家在自绘界面明确选择"交由圆桌决定 / 附议君主裁定"。</summary>
        public static void AbstainFromExternal(Kingdom kingdom, KingdomState state)
            => OnAbstain(kingdom, state);
    }
}
