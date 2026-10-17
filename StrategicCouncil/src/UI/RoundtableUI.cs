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

        /// <summary>
        /// **封臣表态之后的收口**（**2026-09-30 第二轮** · 用户裁决口径：
        /// 「**战占多 ⇒ 正常进御前会议**；和占多 ⇒ 君主定夺；和占多且君主停战 ⇒ **议会可以不开**
        /// （但**议和以后的和平期政策决定会仍必须有**——那条是 `IsResolutionTargetLost` 的"战后重整会议"，
        /// 与本届会议无关，见 `RoundtableEngine`）」）：
        ///   ① 当刻结算众议（`TryResolvePeaceQuestion`）；
        ///   ② **已停战** ⇒ **散会**（仗都停了，这届会议无意义；停战播报由引擎发出）；
        ///   ③ 其余（战占多 ／ 君主否决众议）⇒ **照常进圆桌会议**，玩家可就"**扩大战事**"（升档）提案。
        /// </summary>
        private static void AfterPeaceLobby(Kingdom kingdom, KingdomState state)
        {
            var verdict = WarObjectiveEngine.PeaceVerdict.Waiting;
            try { WarObjectiveEngine.TryResolvePeaceQuestion(kingdom, state, out verdict); }
            catch { /* 结算异常不得拖垮界面：退化为"照常开会" */ }
            if (verdict == WarObjectiveEngine.PeaceVerdict.PeaceMade) return;
            ShowCouncil(kingdom, state);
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
                // **2026-09-29 转正（统一）**：删掉原生问询兜底 ⇒ 只剩自绘（M2）这一条路
                //（原"关掉自绘界面就走原生两选项"的分支已不存在；口径未变：两个选项、1~1 选）。
                // **2026-09-30 第二轮**：① 把**众议**摆到屏上（君主是"**参照众议**拍板"，不是凭空决定）；
                // ② 若此刻选"继续作战"＝**否决主和的众议**，把**按政体决定**的代价**预告**在选项里
                //    （玩家君主与 AI 君主同口径，见 `WarObjectiveEngine.DecidePeaceByPlayer`）。
                string peaceVetoCost = WarObjectiveEngine.DescribePeaceVetoCost(kingdom, state);
                // **P1-9（2026-10-01 交叉审核）**：玩家君主与 AI **同一门槛**（`CanVetoPeaceMajority`）——
                // 门不够就把"继续作战"**置灰并说明原因**，不许"先付代价试错"。
                bool canVeto = WarObjectiveEngine.CanVetoPeaceMajority(kingdom, state, out string vetoWhy);
                var peaceItems = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem("peace", Localizer.Get("peace_q_yes"),
                        Localizer.Get("peace_q_yes_hint"), true, null, Localizer.Get("peace_q_yes_detail")),
                    new M2ChoiceItem("war", Localizer.Get("peace_q_no"),
                        Localizer.Get("peace_q_no_hint"), canVeto,
                        canVeto ? null : vetoWhy,
                        Localizer.Get("peace_q_no_detail")
                        + (string.IsNullOrEmpty(peaceVetoCost) ? "" : "\n" + peaceVetoCost)),
                };
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("peace_q_title"),
                    HeadLine = Localizer.Get("peace_q_head", peaceFoe.Name),
                    SubLine = Localizer.Get("peace_q_sub") + WarObjectiveEngine.DescribePeaceTally(kingdom, state),
                    FootNote = Localizer.Get("peace_q_foot"),
                    Items = peaceItems,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("peace_q_confirm"),
                    // **P1-8（2026-10-01 交叉审核）**：取消/ESC **不再**等同"否决众议"——那是按政体计代价、
                    // 不可回退的政治动作，而原先取消与"继续作战"**共用同一标签、同一调用** ⇒ 玩家只想退出，
                    // 却落定了一次否决（且无二次确认）。现改为「**稍后再议**」：不落定、不付代价，
                    // 问题**保留**（`PendingPeaceEnemyId` 不动），下次会议开场会再问。
                    CancelLabel = Localizer.Get("peace_q_later"),
                    LogTag = "[停战复核]",
                    OnConfirm = ids => WarObjectiveEngine.DecidePeaceByPlayer(
                        kingdom, state, ids != null && ids.Count > 0 && ids[0] == "peace"),
                    OnCancel = () =>
                    {
                        // **P1-8**：取消＝**稍后再议**（问题保留；不落定、不付代价）
                        RoundtableDiagnostics.LogError(
                            $"[战争目标] 玩家（{kingdom?.Name} 君主）把停战复核**留待稍后再议**（不落定、不付代价）");
                        RoundtableDiagnostics.Notify(Localizer.Get("notify_peace_postponed"));
                    },
                });
                return;
            }

            // ══════════════════════════════════════════════════════════════
            //  **停战复核 · 玩家参与（封臣游说）**（**2026-09-30** · 用户口径：「让玩家有点参与感，
            //  同时也可以视情况决定要不要战争扩大化」）。
            //
            //  口径：**决议权仍在君主**（AI 若为国君则由 `WarObjectiveEngine.ResolvePeaceByAI` 票决）；
            //  玩家（有提案权的封臣）在这届「停战复核」上**游说**主和／主战 —— 游说票按影响力加权计入票决，
            //  随后**照常进入圆桌会议**，玩家可就"**扩大战事**"（升档）提案（复用既有提案链，不另造入口）。
            // ⚠️ 只在**尚未表态**时问一次（`PlayerPeaceLobby` 为空）——否则重进本界面会反复弹。
            // ⚠️ 必须**先于** `CurrentResolution == null` 守卫：目标达成时决议可能是空/旧的，
            //    那条守卫会让这届会议的问询**凭空消失**（与上方君主分支同一教训）。
            // ══════════════════════════════════════════════════════════════
            if (kingdom != null && state != null
                && WarObjectiveEngine.TryGetPendingPeaceEnemy(state, out var lobbyFoe)
                && WarObjectiveEngine.IsPlayerLobbyCourt(kingdom)
                && string.IsNullOrEmpty(state.PlayerPeaceLobby))
            {
                var lobbyItems = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem(WarObjectiveEngine.LobbyPeace, Localizer.Get("peace_lobby_yes"),
                        Localizer.Get("peace_lobby_yes_hint"), true, null, Localizer.Get("peace_lobby_yes_detail")),
                    new M2ChoiceItem(WarObjectiveEngine.LobbyWar, Localizer.Get("peace_lobby_no"),
                        Localizer.Get("peace_lobby_no_hint"), true, null, Localizer.Get("peace_lobby_no_detail")),
                };
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("peace_lobby_title"),
                    HeadLine = Localizer.Get("peace_lobby_head", lobbyFoe.Name),
                    SubLine = Localizer.Get("peace_lobby_sub"),
                    FootNote = Localizer.Get("peace_lobby_foot"),
                    Items = lobbyItems,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("peace_lobby_confirm"),
                    CancelLabel = Localizer.Get("peace_lobby_skip"),
                    LogTag = "[停战复核·游说]",
                    OnConfirm = ids =>
                    {
                        WarObjectiveEngine.RecordPlayerPeaceLobby(kingdom, state,
                            ids != null && ids.Count > 0 && ids[0] == WarObjectiveEngine.LobbyPeace
                                ? WarObjectiveEngine.LobbyPeace
                                : WarObjectiveEngine.LobbyWar);
                        // 表态完**当刻结算众议**（2026-09-30 第二轮）——挂到下一帧，避开"回调后本框关闭"的时序坑
                        ShowInquiryNextFrame(() => AfterPeaceLobby(kingdom, state));
                    },
                    OnCancel = () =>
                    {
                        WarObjectiveEngine.RecordPlayerPeaceLobby(kingdom, state, WarObjectiveEngine.LobbyNone);
                        ShowInquiryNextFrame(() => AfterPeaceLobby(kingdom, state));
                    },
                });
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
            // **2026-09-29 转正（统一）**：本入口**只走自绘**——原"关掉自绘就回退原生六选一"那条
            //（`ShowProposalSelection`）已删；新一轮会议清空上次游说记录的口径不变。
            _lobbiedClans.Clear();
            M2CouncilSelectScreen.Request(kingdom, state);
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
            // **2026-09-29 转正（统一）**：只走自绘——"回到第一阶段"不再需要回退原生。
            _lobbiedClans.Clear();
            M2CouncilSelectScreen.Request(kingdom, state);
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

        // ⚠️ **2026-09-29 全量审核（死代码清理见 CHANGELOG (十)）**：此处原有 `DescribeSupportFor`
        //   与 `Bar` 两个私有辅助方法 —— 它们的**唯一调用方是被删掉的原生提案界面链
        //   （`BuildProposalOptions` / `BuildCouncilText`）** ⇒ 属"级联死代码"，已随本批删除。
        //   自绘屏（`M2CouncilSelectScreen`）自带同类展示，不需要它们。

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

            // 下游分流（游说 or 直进付费确认）——**单一数据源**见 `BeginProposalDownstream`
            //（2026-10-07：**两条**提案入口共用它，防"改一处漏一处"）。
            BeginProposalDownstream(kingdom, state, playerClan, level, influenceCost, goldCost, opponents);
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
            // **2026-10-18 用户实测（"我作为君主，怎么定决议还要走游说流程"）**：
            // **君主绝不进游说** —— 这里加**兜底闸**：只要本方法被君主调用，立刻转付费确认。
            //
            // 上游 `BeginProposalDownstream` 已按 `isRuler` 分流（君主 ⇒ `ShowCostConfirmation`），
            // 本闸是**第二道**：历史上出过"**两条提案入口只改了一条**"的翻车（见该方法注释），
            // 且"君主被要求游说"属于**一眼可见的荒谬**，值得用一道幂等闸彻底封死。
            // ⚠️ 幂等：上游已正确分流时，本方法根本不会被调用 ⇒ 无副作用。
            if (isRuler || RoundtableEngine.IsPlayerRuler(kingdom))
            {
                BeginRulerAdjudication(kingdom, state, playerClan, level, influenceCost, goldCost);
                return;
            }

            _lobbiedClans.Clear();
            var monarch = kingdom.RulingClan;
            var lobbyable = new List<M2ChoiceItem>();
            int perVote = ResolutionCost.LobbyGoldCost(1);   // 单价一次算出，循环内共用

            // ══ **政治格局 · 两类参政者**（**2026-10-07 用户口径 · 四政体通用**）══════════════
            // 用户口径（原话）："把参政人员分成两类：**有派系与无派系** —— 有派系直接**游说派系**，
            // 无派系**游说家族**，这样就能看明白国内的政治格局、派系多少、谁是少数派。"
            //
            // ⇒ 本屏**同时列两组**：① **派系组**（谈领袖、整派跟票、按成员数计费、显示成员数与合力影响力）
            //   ② **独立家族组**（无派系者单谈）。"几个派、谁少数派"一眼可见 ✓
            // ⚠️ **两组不重叠**：家族组排除一切有派系者（下方 `FactionOf` 判据）。
            // ⚠️ 判据复用 `RepublicRule.CanLobbyFaction`（**目标一致性 ＋ 派系三维距离 ≤ 1**）——
            //    它原为共和专属（2026-10-04 政体大修批二），**现按用户口径升为四政体通用**：
            //    **只改"启用面"，判定逻辑一字未动**（暂寄 `RepublicRule`，纯粹搬家留后续批）。
            // ⚠️ 谈不拢的派系**根本不可选、并摊开原因**（"付了钱没效果"是最坏体验）。
            // ⚠️ **两组共用同一个列表**（`lobbyable`，本方法开头已声明）⇒ 一道屏、一次多选、一次付费。
            if (state?.Factions != null && state.Factions.Count > 0)
            {
                foreach (var f in state.Factions)
                {
                    if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) continue;
                    var fMembers = f.MemberClanIds
                        .Select(id => Clan.All.FirstOrDefault(x => x != null && x.StringId == id))
                        .Where(x => x != null).ToList();
                    if (fMembers.Count == 0) continue;

                    var leaderClan = Clan.All?.FirstOrDefault(x => x != null && x.StringId == f.LeaderClanId);
                    float mul = 1f;
                    bool hasStance = leaderClan != null
                                     && RoundtableEngine.TryDraftStanceBonus(state, leaderClan, level, out mul);
                    bool alreadyBacks = hasStance && mul >= 1.5f - 0.01f;   // 立场一致（×1.5）⇒ 本来就支持
                    string why = null;                                       // ⚠️ 必须先赋值：短路时不进 CanLobby 的 out
                    bool ok = !alreadyBacks && RepublicRule.CanLobbyFaction(kingdom, state, f, level, out why);
                    int cost = perVote * fMembers.Count;   // 游说一个派系 = 拉它**全体成员**的票
                    lobbyable.Add(new M2ChoiceItem("f:" + f.LeaderClanId,
                        RoundtableEngine.FactionMembersLine(f) ?? "派系",
                        Localizer.Pick($"{fMembers.Count} 家｜合力 {RoundtableEngine.FactionInfluenceSum(f):F0}",
                                       $"{fMembers.Count} houses"),
                        ok,
                        ok ? null
                           : alreadyBacks
                               ? Localizer.Pick("该派本来就支持本案", "Already backs this")
                               : (why ?? Localizer.Pick("谈不拢", "Cannot be lobbied")),
                        Localizer.Pick($"游说该派 ＝ 其 {fMembers.Count} 家一起押上影响力附议｜花费 {cost} 第纳尔",
                                       $"Lobby the whole faction: {cost} denars")));
                }
            }

            // ② **独立家族组**（无派系者）——与派系组**同屏同列表**（`lobbyable`）；
            //    有派系者一律归派系组（上方判据），此处**不重复列**（用户口径："有派系游说派系、无派系游说家族"）。
            foreach (var c in kingdom.Clans)
            {
                if (c == playerClan || c.Leader == null) continue;
                if (RoundtableEngine.FactionOf(state, c) != null) continue;   // **有派系 ⇒ 归派系组**

                // ── **王室位置表**（**2026-10-07 用户口径 · 第 2 步**）────────────────────────────
                // 四政体下王室在会议里的**位置不同** ⇒ 能否被游说也不同：
                //   · **专制＝定调者**（一言九鼎）⇒ **不可**游说（封臣的出口是派系内**建议**流）；
                //   · **寡头＝首族**（他就在投票里）⇒ **可**（且**费用更高** —— 计费倍率随 2b 落地）；
                //   · **共和＝议长／裁决人**（中立）⇒ **可**（一定可 ✓ 用户原话）；
                //   · **联邦＝首席城邦**（中央最弱）⇒ **可**；"须经其派系"是**自然结果**：
                //     王室若属某派 ⇒ 上面已被**派系组**覆盖，此处不会再单独出现；不属任何派 ⇒ 按独立家族单谈 ✓
                // ⚠️ 实现口径：本行**按政体类型**判定（`Autocracy` 除外均可）。若日后要**逐政体调参**，
                //    把本行换成读 `GovernmentProfile.RoyalLobbyable` / `RoyalLobbyCostScale`
                //    （档案参数化留后续批 —— 届时计费与名单必须**同批**改，否则界面与实际收费会漂）。
                if (c == monarch && (RoundtableEngine.GetGovernment(kingdom)?.Type ?? GovernmentType.Autocracy)
                                   == GovernmentType.Autocracy) continue;

                float support = DraftGenerator.CalculateClanSupportForDraft(state, c, level);
                if (support >= SupportThreshold) continue;   // 已支持：无需游说

                string stance = Localizer.Get(support > NeutralStanceThreshold
                    ? "lobby_stance_neutral" : "lobby_stance_oppose");
                string detail = Localizer.Get("lobby_detail", stance, support, perVote);
                // **王室行的提示**（**2026-10-07 第 2 步 b**）：明写"费用 ×倍率"——
                // 否则玩家只看到**贵一截**，会以为是 bug（倍率与计费同源 = `ResolutionCost.RoyalLobbyCostScale`）。
                string hint = Localizer.Get("lobby_row_hint", stance, support);
                if (c == monarch)
                    hint += Localizer.Pick($"（王室：游说费 ×{ResolutionCost.RoyalLobbyCostScale:0.#}）",
                                           $" (royal house: x{ResolutionCost.RoyalLobbyCostScale:0.#} cost)");
                lobbyable.Add(new M2ChoiceItem(c.StringId, c.Name?.ToString() ?? c.StringId,
                    hint, true, null, detail));
            }

            if (lobbyable.Count == 0)
            {
                // 没有可游说的家族（都已支持）→ 直接进代价确认
                ShowCostConfirmation(kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler);
                return;
            }

            // —— 自绘路径（默认）：多选列表，右下「确认游说」/「不游说，直接提案」——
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
                OnConfirm = ids =>
                {
                    // **2026-10-07**：勾选项可能是**派系**（id 形如 `f:<族长家族id>`）或**独立家族**（id 即 StringId）——
                    // **派系先展开为其全体成员**（"整派一起押上影响力附议"），再由 `ConfirmLobby` 统一计费与记录
                    // （`ConfirmLobby` 内部按"能解析到的家族"计费 ⇒ 传脏 id 只会让玩家"付了钱却少票"）。
                    var expanded = new List<string>();
                    if (ids != null)
                        foreach (var id in ids)
                        {
                            if (string.IsNullOrEmpty(id)) continue;
                            if (id.StartsWith("f:"))
                            {
                                var ff = state?.Factions?.FirstOrDefault(x => x != null && x.LeaderClanId == id.Substring(2));
                                if (ff?.MemberClanIds != null) expanded.AddRange(ff.MemberClanIds);
                            }
                            else expanded.Add(id);
                        }
                    ConfirmLobby(kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler, expanded);
                },
                // 「不游说，直接提案」：跳过游说、直接进入代价确认（ShowCostConfirmation 内部已挂到下一帧）。
                // 这里若退回第一阶段重选档位，就与按钮文案不符了——属最伤信任的文案/行为漂移。
                OnCancel = () => ShowCostConfirmation(kingdom, state, playerClan, level,
                    influenceCost, goldCost, opponents, isRuler),
            });
            return;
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
            // **王室之票按倍率计价**（**2026-10-07 用户口径**：寡头"可以被游说的，**费用更高**"；
            // 其余政体的王室同价 —— 倍率与 `ResolutionCost` 单一数据源）。
            int royalCount = lobbied.Count(x => x == kingdom.RulingClan);
            int lobbyGold = ResolutionCost.LobbyGoldCost(count, royalCount);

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
        /// 提案继续：影响力已扣除后，进攻性决议进第二阶段点名目标，否则直接落定。
        /// </summary>
        private static void ContinueProposal(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level, bool isRuler,
            int influenceCost, int goldCost)
        {
            // **2026-09-30（用户口径）**：进攻性决议**君主与封臣都进第二阶段点名目标**。
            // 旧写法 `isRuler &&` 只放君主进——封臣连"选哪一处"的机会都没有（用户报为 bug）。
            // 封臣点名的目标是否生效，由 `GenerateResolutionWithPlayerProposal` 按
            // "**裁定是否采纳玩家那一档**"决定；若采纳的是君主/议会主张，目标仍由 AI 按类型自选（原行为）。
            if (DraftGenerator.IsOffensive(level))
            {
                // **2026-10-07 批 4b（用户口径）**：**君主**在这一步先**裁决各家之议**——
                // "档位已定 ⇒ 各家给方向 ⇒ 采纳其一 or 自行决定 ⇒ 盖棺定论"。
                // 封臣**逐字保持原路径**（他们无权定方向；点名目标是否生效由裁定决定）⇒ 零回归。
                ShowInquiryNextFrame(isRuler
                    ? (Action)(() => ShowPlanAdjudication(kingdom, state, playerClan, level, isRuler, influenceCost, goldCost))
                    : (Action)(() => ShowTargetSelection(kingdom, state, playerClan, level, isRuler, influenceCost, goldCost)));
                return;
            }

            FinalizeResolution(kingdom, state, playerClan, level, null, isRuler, influenceCost, goldCost);
        }

        /// <summary>
        /// **批 4b · 各家之议（势力裁决屏）**（**2026-10-07 用户口径**）。
        ///
        /// 流程位置：**档位已定、代价已付**之后，**目标选择之前**（原先这里直接弹"选择进攻目标"，
        /// 玩家看不到任何家族的意向 —— 用户报为"逻辑不太对"）。
        ///
        /// 内容与选项（口径＝用户原话"确认是使用已有提案或自己决定一个方向"）：
        ///   · **各家一条**：谁提的 ＋ 该家自家主张的档位 ＋ 它主张打**哪个国家** ＋ 一句理由
        ///     （数据来自 `CouncilPlanEngine`，**会前**就预算好了：各家方向按"封地就近 ＋ 胆略"分化）；
        ///   · **采纳其一** ⇒ 以该国为方向**直接盖棺定论**（目标＝该国**全部**符合本档矛头的据点，
        ///     骚扰档的城/堡仍由账本层展开为属村）；
        ///   · **自行决定** ⇒ 照旧进目标选择屏，自己点（含多选）。
        ///
        /// ⚠️ **无提案时不卡流程**：和平期（各家 `Target` 为 null）或本国无家族 ⇒ 直接退回目标选择屏
        /// （与 `ShowTargetSelection` 里"候选为空就落地交给 AI 自选"同一条安全原则）。
        /// ⚠️ 采纳时若该国**一个符合矛头的据点都没有**（如和平期假想敌）⇒ 同样退回目标选择屏。
        /// </summary>
        private static void ShowPlanAdjudication(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level, bool isRuler,
            int influenceCost, int goldCost)
        {
            const string SelfId = "self";

            var plans = (CouncilPlanEngine.PlansFor(kingdom, state, level) ?? new List<CouncilPlan>())
                .Where(p => p != null && p.Suggested != null && p.Suggested.Count > 0)
                .ToList();

            if (plans.Count == 0)
            {
                ShowTargetSelection(kingdom, state, playerClan, level, isRuler, influenceCost, goldCost);
                return;
            }

            // ⚠️ **标题＝家族名 · 族长名**、**右列＝目标国 · 目标领地（≤3，可跨多国）**、**详情＝为什么**
            // （**2026-10-07 用户口径**）。标题不再带"主张X 档位"：档位已定，再出现"主张建设"只会打架。
            var items = plans.Select((p, i) => new M2ChoiceItem(
                i.ToString(),
                string.IsNullOrEmpty(p.LeaderName) ? p.ClanName : $"{p.ClanName} · {p.LeaderName}",
                p.TargetLine,
                true, null,
                p.Reason)).ToList();

            items.Add(new M2ChoiceItem(SelfId,
                Localizer.Pick("自行决定方向", "Decide the direction myself"),
                "",
                true, null,
                Localizer.Pick("不看各家之议，下一步自己点目标（可多选）。",
                               "Skip the proposals and pick target(s) yourself next.")));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                // **2026-10-07 标题规范**：首段＝**御前会议**（国是），本页属"各家之议 → 定方向"。
                Title = Localizer.Pick("御前会议 · 各家之议 · 定方向", "Privy Council - councillors' proposals"),
                HeadLine = Localizer.Pick(
                    $"「{DraftGenerator.NameOf(level)}」已定。听谁的？（采纳即以其方向盖棺定论）",
                    $"``{DraftGenerator.NameOf(level)}`` is settled. Whose direction?"),
                SubLine = Localizer.Pick("采纳：以该国为进攻方向（据点由本档矛头定）／自行决定：下一步自己点。",
                                         "Adopt: strike that realm (targets follow the spearhead). Myself: pick next."),
                FootNote = Localizer.Pick("各家的方向不重复：按「封地就近 ＋ 胆略」分化（会前已备好）。",
                                          "Each house differs by proximity and boldness."),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Pick("就此定夺", "Decide"),
                CancelLabel = Localizer.Pick("返回重选战略", "Back"),
                LogTag = "[裁决定向]",
                OnConfirm = ids =>
                {
                    string id = (ids != null && ids.Count > 0) ? ids[0] : null;
                    if (string.IsNullOrEmpty(id)) return;

                    if (id == SelfId)
                    {
                        ShowInquiryNextFrame(() => ShowTargetSelection(kingdom, state, playerClan, level, isRuler, influenceCost, goldCost));
                        return;
                    }

                    if (!int.TryParse(id, out int idx) || idx < 0 || idx >= plans.Count) return;
                    var chosen = plans[idx];

                    // 采纳 ⇒ **就用他提议的那几处**（≤3 个；**2026-10-07 用户口径**："提议具体进攻哪里"，
                    // 采纳自然就是打他说的这几处）。若为空（理论上不会）⇒ 退回"该国全部符合本档矛头的据点"。
                    var targets = (chosen.Suggested != null && chosen.Suggested.Count > 0)
                        ? new List<Settlement>(chosen.Suggested)
                        : Settlement.All
                            .Where(s => s != null && s.MapFaction == chosen.Target
                                   && DraftGenerator.IsSettlementMatchingKind(s, level))
                            .ToList();

                    if (targets.Count == 0)
                    {
                        // 该国没有本档矛头类的据点（如和平期假想敌）⇒ 退回自己点，绝不落一个空目标
                        RoundtableDiagnostics.Notify(Localizer.Pick(
                            $"「{chosen.Target.Name}」没有本档可打的据点 ⇒ 请自行点名目标。",
                            $"No matching targets in {chosen.Target.Name} - pick manually."));
                        ShowInquiryNextFrame(() => ShowTargetSelection(kingdom, state, playerClan, level, isRuler, influenceCost, goldCost));
                        return;
                    }

                    RoundtableDiagnostics.LogError(
                        $"[裁决定向] 君主采纳 {chosen.ClanName} 之议 ⇒ 方向 {chosen.Target.Name}"
                        + $"（据点 {targets.Count} 处，档位 {DraftGenerator.NameOf(level)}）｜盖棺定论");
                    FinalizeResolution(kingdom, state, playerClan, level, targets, isRuler, influenceCost, goldCost);
                },
                OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
            });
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

            // **强推的加倍代价**（用户口径"至少翻倍"）：**算一次、两处共用** —— 界面显示与下游落定
            // 用的是同一个数（沿参数链带下去）⇒ 落定处**不再乘**（否则成 4×）。
            // ⚠️ 必须声明在**对象初始化器之外**（初始化器里不能声明局部变量 —— 曾因此报 CS1525）；
            //    `System.Math` 用全名（本文件不保证有 `using System;` —— 血泪在前一轮）。
            int forceInfluence = (int)System.Math.Round(influenceCost * ResolutionCost.ForcePassInfluenceScale);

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

                    // ── **强推（硬过）**（**2026-10-07 用户口径 · 第 3 步**）────────────────────────────
                    // 口径原话："允许硬过，但是要给足够高的条件要求 —— 至少得**翻倍影响力消耗**。"
                    // · **只给封臣**：君主本就一言九鼎（他的提案即决议）⇒ 给他摆这项等于多收一倍钱，故 `!isRuler` 才给；
                    // · **可负担性按加倍后判定**（否则会出现"选了却付不起"的死路）；
                    // · 选中 ⇒ 走**同一条下游**（提案继续 → 选目标 → 落定），只是代价换成加倍值、
                    //   并在落定时**跳过裁定**（见 `FinalizeResolution` 的 `hardPass`）。
                    !isRuler ? new M2ChoiceItem("force",
                        Localizer.Pick("强推（跳过裁定）", "Force it through"),
                        Localizer.Pick($"×{ResolutionCost.ForcePassInfluenceScale:0.#} 影响力",
                                       $"x{ResolutionCost.ForcePassInfluenceScale:0.#} influence"),
                        ResolutionCost.CanAfford(playerClan, forceInfluence, totalGold),
                        Localizer.Pick("加倍后的影响力不足", "Not enough influence (doubled)"),
                        Localizer.Pick($"付 {forceInfluence} 影响力（原 {influenceCost}）⇒ **该档直接成文**，不再交圆桌裁定。",
                                       $"Pay {forceInfluence} influence - passes without a vote."))
                    : null,
                }.Where(x => x != null).ToList(),
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("proposal_cost_confirm"),
                CancelLabel = Localizer.Get("proposal_cost_cancel"),
                LogTag = "[提案代价]",
                OnConfirm = ids =>
                {
                    bool force = ids != null && ids.Count > 0 && ids[0] == "force";
                    int cost = force ? forceInfluence : influenceCost;
                    if (force) _forcePassArmed = true;   // ⇒ 落定时**跳过裁定**（见 `FinalizeResolution`）

                    // 该档位允许用钱替代时，先让玩家自己决定替代多少（变更案 §6.1 第 2 步）。
                    // 此前是按档位的固定比例自动替代，玩家只能全盘接受。
                    // ⚠️ **强推不走这一支**：替代会把"加倍后的影响力"换算丢掉 ⇒ 退回原价（等于白送硬过）。
                    if (!force && ResolutionCost.MaxSubstituteInfluence(state, playerClan, level) > 0)
                    {
                        ShowSubstituteInput(kingdom, state, playerClan, level, totalGold, opponents, isRuler);
                        return;
                    }
                    // 二次核验：即使按钮可见（或将来改动绕过界面）也不放行付不起的提案
                    if (!ResolutionCost.CanAfford(playerClan, cost, totalGold)) return;
                    // 此处**只放行、不扣费**：后面还有"选国 / 选具体目标"两步，玩家在那里点"返回"合法；
                    // 若此刻就扣，中途退出即成"钱花了、决议没定"（实测：付了 42636 却没落定大远征）。
                    // ⚠️ **强推的代价就沿这条参数链带下去**（`ContinueProposal` → 选目标 → `FinalizeResolution` 的
                    //    `PayProposalCost`）—— 所以**不需要**在落定处再乘一次（乘两次就成 4× 了）。
                    ContinueProposal(kingdom, state, playerClan, level, isRuler, cost, totalGold);
                },
                OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
            });
            return;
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
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level, bool isRuler,
            int influenceCost, int goldCost)
        {
            // 大远征的矛头是"国家"：第二阶段改走选国流程，让玩家从敌国里挑一个主攻对象
            if (level == MobilizationLevel.GreatExpedition)
            {
                ShowTargetKingdomSelection(kingdom, state, playerClan, isRuler, influenceCost, goldCost);
                return;
            }

            var candidates = DraftGenerator.GetTargetCandidates(kingdom, state, level, MaxTargetOptions);

            // 无对应类型的敌方据点（如敌国一座城都没有）时直接落地，
            // 退回"按类型由 AI 自选"的既有行为，绝不弹空列表把流程卡住
            if (candidates.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("target_none", DraftGenerator.TargetKindOf(level)));
                FinalizeResolution(kingdom, state, playerClan, level, null, isRuler, influenceCost, goldCost);
                return;
            }

            // —— 自绘路径（默认）：一屏列出候选据点，单行一项 ——
            // ⚠️ **逐行标签取"据点自身类型"**（`KindLabelOf`），**不是**档位级的矛头文案（`TargetKindOf`）：
            //    骚扰档的矛头文案是"城堡与城市"，若逐行也用它 ⇒ 一列全同、分不清城与堡
            //    （**2026-10-06 用户实测反馈**）。标题/说明仍用档位级文案（那里讲的是整个档位打哪两类）。
            var items = candidates.Select(s => new M2ChoiceItem(
                s.StringId,
                s.Name?.ToString() ?? "",
                DraftGenerator.KindLabelOf(s),
                true, null,
                Localizer.Get("target_item_hint", DraftGenerator.KindLabelOf(s),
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
                    FinalizeResolution(kingdom, state, playerClan, level, picked, isRuler, influenceCost, goldCost);
                },
                OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
            });
            return;
        }

        /// <summary>
        /// 大远征专属第二阶段：选定远征哪一国（主攻国）。
        /// 列出可远征的敌国（本次会议战线优先 → 已交战敌国 → 全境和平则所有他国），
        /// 多国交战时玩家可从中挑一个"主要打的"。选中后决议锁该国的全国加成，
        /// 表现为"全面远征那个国家"（具体据点由 AI 在类型加成下自行挑选）。
        /// </summary>
        private static void ShowTargetKingdomSelection(
            Kingdom kingdom, KingdomState state, Clan playerClan, bool isRuler, int influenceCost, int goldCost)
        {
            var candidates = DraftGenerator.GetTargetKingdomCandidates(kingdom, state);

            if (candidates.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("target_none",
                    DraftGenerator.TargetKindOf(MobilizationLevel.GreatExpedition)));
                FinalizeResolution(kingdom, state, playerClan, MobilizationLevel.GreatExpedition, null, isRuler,
                    influenceCost, goldCost);
                return;
            }

            // —— 自绘路径（默认）：一屏列出可远征的敌国，单行一项 ——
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
                    if (ids == null || ids.Count == 0) { RoundtableDiagnostics.LogError("[提案目标] 回调空选（已忽略，不改变状态）"); return; }   // P3 §6.3：补判空
                    var target = Kingdom.All.FirstOrDefault(x => x.StringId == ids[0]);
                    FinalizeResolution(kingdom, state, playerClan, MobilizationLevel.GreatExpedition,
                        null, isRuler, influenceCost, goldCost, target);
                },
                OnCancel = () => ShowInquiryNextFrame(() => ReturnToProposalSelection(kingdom, state)),
            });
            return;
        }

        /// <summary>
        /// 落定决议：
        ///   - 君主（isRuler=true）：玩家提案即决议，直接采用其选择（不再被全局重打分覆盖）；
        ///   - 封臣（isRuler=false）：提案押上家族影响力，与 AI 君主的提案竞争裁定，最终决定权在君主。
        /// </summary>
        /// <param name="targets">玩家点名的具体据点（**可多选**）；**2026-09-30** 起**君主与封臣都可点名**，为空则退回 AI 按类型自选。</param>
        private static void FinalizeResolution(
            Kingdom kingdom, KingdomState state, Clan playerClan,
            MobilizationLevel level, List<Settlement> targets, bool isRuler,
            int influenceCost, int goldCost, Kingdom targetKingdom = null, bool forcePass = false)
        {
            var lobbiedClans = ResolveLobbiedClans();

            // **强推（硬过）**（**2026-10-07 用户口径 · 第 3 步**）：付了 `ForcePassInfluenceScale` 倍的影响力 ⇒
            // **跳过裁定**，玩家档位**直接成为决议**（与君主"提案即决议"**同一条路**，复用 `GeneratePlayerResolution`）。
            // ⚠️ **君主本就一言九鼎**（上面的 `isRuler` 分支即提案 ⇒ 他的提案本来就是决议）⇒ 强推**只对封臣有意义**；
            //    故 `hardPass` 里显式 `&& !isRuler` —— 免得日后接界面时给君主也摆一项"多花一倍钱买本来就有的东西"。
            // ⚠️ 代价（2×）由**调用方**算好再传（见 `ResolutionCost.ForcePassInfluenceScale`）——
            //    本方法只负责"跳过裁定"，不重复计价（单一数据源）。
            // **读即清**：本次落定用掉标志；万一中途退出/失败，也不会残留到下一次提案（否则会白送一次硬过）。
            bool armed = _forcePassArmed;
            _forcePassArmed = false;
            bool hardPass = (forcePass || armed) && !isRuler;

            if (isRuler || hardPass)
            {
                // 君主：玩家提案即决议（大远征传 targetKingdom，其余档传 targets＝**可多选**的据点列表）
                // 封臣 + 强推：同上 —— **跳过 AI 裁定**，玩家那一档直接成文。
                state.CurrentResolution =
                    DraftGenerator.GeneratePlayerResolution(kingdom, state, playerClan, level, targets, targetKingdom, lobbiedClans);

                if (hardPass)
                {
                    RoundtableDiagnostics.LogError(
                        $"[提案] **强推**：{playerClan.Name} 以 {ResolutionCost.ForcePassInfluenceScale:0.#}× 影响力"
                        + $"硬推「{DraftGenerator.NameOf(level)}」 ⇒ **跳过裁定**，直接成文（应付 {influenceCost} 影响力 / {goldCost} 第纳尔）");
                }
            }
            else
            {
                // 封臣：提案押上家族影响力，最终由 AI 君主裁定（君主提案与玩家提案竞争）
                var monarch = kingdom.RulingClan;
                var monarchProposal = monarch != null
                    ? DraftGenerator.GetClanProposal(kingdom, monarch)
                    : MobilizationLevel.Build;
                // **2026-09-30**：封臣点名的目标一并传入；只有"裁定采纳的是玩家那一档"才会并入决议
                state.CurrentResolution = DraftGenerator.GenerateResolutionWithPlayerProposal(
                    kingdom, state, monarch, monarchProposal, playerClan, level, lobbiedClans,
                    targets, targetKingdom);

                // 留痕（验收口径）：采纳的是谁的主张、玩家点名的目标有没有用上
                if (DraftGenerator.IsOffensive(level))
                {
                    var adopted = state.CurrentResolution;
                    bool adoptedPlayer = adopted != null && adopted.Level == level;
                    string targetText = adopted != null
                                        && adopted.TargetSettlements != null
                                        && adopted.TargetSettlements.Count > 0
                        ? string.Join("、", adopted.TargetSettlements.Select(x => x.Name?.ToString()))
                        : adopted?.TargetKingdom?.Name?.ToString() ?? "-";
                    RoundtableDiagnostics.Log(
                        $"[提案目标] 封臣点名目标：玩家主张={DraftGenerator.NameOf(level)}"
                        + $" ⇒ 裁定档位={DraftGenerator.NameOf(adopted?.Level ?? level)}"
                        + $"（{(adoptedPlayer ? "采纳玩家主张 ⇒ 用玩家点名目标" : "未采纳玩家主张 ⇒ 改由 AI 按类型自选")}）"
                        + $"｜最终目标={targetText}");
                }
            }

            // **决议落定（唯一入口）**（**P1-1 · 2026-10-01 交叉审核**）：计时起点 ＋ **战争目标入账**
            // ＋ 议和封锁/动员代价留痕 —— 与 `TriggerCouncil` 共用 `RoundtableEngine.CommitResolution`。
            // ⚠️ 原先此处**只补刷 StartDay、漏了目标入账** ⇒ **玩家点名的城从不进"战争目标账本"**，
            //    停战复核判的是"那份被丢弃的 AI 预案"（玩家打完点名的城也可能不开会，反之亦然）。
            RoundtableEngine.CommitResolution(kingdom, state, "玩家定稿");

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

        /// <summary>玩家已在自绘界面选定档位：与 OnPropose 同口径进入**下游分流**（君主直进付费确认／封臣游说）→ 落定。</summary>
        public static void ProposeFromExternal(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            var playerClan = Clan.PlayerClan;
            if (playerClan == null) return;

            _lobbiedClans.Clear();
            ResolutionCost.CalculateFinalCost(state, playerClan, level, out int influenceCost, out int goldCost);
            var opponents = DraftGenerator.GetOpposingClans(kingdom, level);
            BeginProposalDownstream(kingdom, state, playerClan, level, influenceCost, goldCost, opponents);
        }

        /// <summary>
        /// **强推（硬过）的待用标志**（**2026-10-07 用户口径 · 第 3 步**）：
        /// 玩家在"付费确认"屏选了**强推** ⇒ 置 true；`FinalizeResolution` **读即清**（用掉一次即复位）。
        /// ⚠️ **运行期、不落盘**（它描述的是"这一屏的选择"，读档无意义）；
        /// ⚠️ 之所以用标志而不是加参数：强推要**穿四层**（付费确认 → 提案继续 → 选目标 → 落定），
        ///    沿途签名改动面大；而"加倍后的代价"**沿既有参数带下去** ⇒ 只剩"跳过裁定"这一个信息要传 ✓
        /// </summary>
        private static bool _forcePassArmed;

        /// <summary>
        /// **提案的下游分流**（**2026-10-07 新增 · 单一数据源**）—— 君主与封臣在这里分道：
        ///   · **君主**：**不做游说**（一言九鼎、只做裁决）⇒ 直进**付费确认**
        ///     （与游说页的「不游说，直接提案」**同一去处**，不另开路径）；
        ///   · **封臣**：进**游说拉票**（他们没有一言九鼎，得花钱把别人的票拉过来）。
        /// ⇒ 君主的完整流程：**会议开启 → 定档 → 各家提议定方向／自定 → 盖棺定论**（**中间没有游说**）。
        ///
        /// ⚠️⚠️ **为什么必须抽成一处**（**2026-10-07 实测翻车记录**）：
        /// 本 MOD 有**两条**提案入口 —— 原生链 `OnPropose` 与 **M2 自绘屏的交接点 `ProposeFromExternal`**
        /// （**玩家实际走的是后者**）。上一轮只改了 `OnPropose` ⇒ 玩家那边**照旧弹"游说拉票"**，
        /// 而日志与编译**都不会报**（两条路都合法，只是其中一条没改）。
        /// ⇒ 规矩：**凡"玩家可见的流程分叉"，先找齐入口、再抽共用**，勿在单条路径上就地加判断。
        /// </summary>
        private static void BeginProposalDownstream(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int influenceCost, int goldCost, List<Clan> opponents)
        {
            bool isRuler = RoundtableEngine.IsPlayerRuler(kingdom);
            if (isRuler)
            {
                // **2026-10-18 用户实测（"战后会议跳出来的提案影响力消耗界面"）**：
                // **君主流程没有"提案确认"这一屏** —— 那屏是给封臣用的（"你提案…以下领主不同意"），
                // 君主在这里既不是提案者、也没有"反对名单"可看，屏上只会剩"无代价／共 1 项"。
                // 落实到本方法上方的口径：**会议 → 定档 → 各家之议／自定 → 盖棺定论**。
                //   · **进攻档** ⇒ 直接进「各家之议」（`ShowPlanAdjudication`），采纳后当场落定；
                //   · **建设／防御档** ⇒ 本就没有方向可议、也没有目标 ⇒ **直接落定**，不弹任何确认屏。
                BeginRulerAdjudication(kingdom, state, playerClan, level, influenceCost, goldCost);
                return;
            }
            ShowLobby(kingdom, state, playerClan, level, influenceCost, goldCost, opponents, isRuler);
            }

            /// <summary>
            /// **君主的裁决入口**（**2026-10-18 用户实测**："战后会议跳出来的提案影响力消耗界面"）。
            ///
            /// 君主**没有**"提案 → 游说 → 代价确认"这三步（那三步是封臣的：
            /// 他们没有一言九鼎，得花钱拉票、还得先看"以下领主不同意"）。
            /// 君主只有：**定档 → 各家之议／自定 → 盖棺定论**。
            ///
            /// 由 `BeginProposalDownstream` 与 `ShowLobby` 的兜底闸共同调用 ⇒
            /// **单一出口**：任何路径把君主送到这里，都不会再弹那张封臣屏。
            ///   · **进攻档** ⇒ 进「各家之议」（`ShowPlanAdjudication`），采纳或自定后落定；
            ///   · **建设／防御档** ⇒ 没有方向可议、也没有目标 ⇒ `FinalizeResolution(targets: null)` **直接落定**。
            /// </summary>
            private static void BeginRulerAdjudication(
            Kingdom kingdom, KingdomState state, Clan playerClan, MobilizationLevel level,
            int influenceCost, int goldCost)
            {
            if (DraftGenerator.IsOffensive(level))
            {
                ShowPlanAdjudication(kingdom, state, playerClan, level, true, influenceCost, goldCost);
                return;
            }
            FinalizeResolution(kingdom, state, playerClan, level, null, true, influenceCost, goldCost);
            }

        /// <summary>玩家在自绘界面明确选择"交由圆桌决定 / 附议君主裁定"。</summary>
        public static void AbstainFromExternal(Kingdom kingdom, KingdomState state)
            => OnAbstain(kingdom, state);
    }
}
