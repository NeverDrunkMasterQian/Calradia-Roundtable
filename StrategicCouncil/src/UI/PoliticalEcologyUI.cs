using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;
using CalradiaRoundtable.Core.Settings;
using TaleWorlds.CampaignSystem.Settlements;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 御前会议 · **政治生态**（2026-09-13 立）。
    ///
    /// 存在理由（用户点名）："NPC 拉了私盟也看不出来，玩家也不参与这个模块的活动"。
    /// 两句话各指一个缺口，本界面一并补上：
    ///   · **看不出来** —— 私盟与派系此前只在详细日志里留痕，却实实在在影响投票背书与角逐让位；
    ///     玩家对自己的政治处境一无所知。故本界面**一进来就列全貌**（派系 + 未过期盟约）。
    ///   · **参与不进去** —— 玩家侧唯一路径是"关系够好就自动结盟"，玩家不但没得选、甚至事后才知道。
    ///     故本界面提供三个**玩家亲自出手**的动作：缔结私盟 / 组建派系 / 解除盟约。
    ///
    /// 布局口径（为什么动作在前、现状在后）：
    ///   一级是**单列表**（M2 通用选择界面不支持分段），而列表会分页（7 项一页）。
    ///   若把只读的现状行排前面，动作行可能被挤到第二页——玩家找不到入口最恼人。
    ///   故**动作行固定在前三条**（必在第一页），现状行随后依次罗列。
    ///
    /// 只读行**置灰但可点**：这是本项目一贯的"指示性"做法（见 M2ChoiceItem.Enabled 注释）——
    /// 不静默，点它就说明"这是现状、无需提交"，而不是让玩家按了半天没反应。
    ///
    /// 判据与执行**同源**：二级列表里每一项的可用性与原因，直接取自
    /// <see cref="RoundtableEngine.PlayerPactBlockReason"/> 等同名方法，
    /// 而执行时用的也是同一方法——于是"界面说能做"与"实际拒绝"不可能出现两套说法。
    /// </summary>
    public static class PoliticalEcologyUI
    {
        private static Kingdom _pending;
        private static bool _showing;

        /// <summary>
        /// 进入展示态的时刻（`Environment.TickCount`，毫秒）——**2026-09-30 加固**用。
        /// 存在理由：展示态只在"确认 / 取消"回调里复位 ⇒ 若某次请求**根本没成屏**（时序意外：
        /// 请求发出了、却始终没挂上层），就永远没有回调来复位 ⇒ 该入口**永久打不开**。
        /// 兜底判据见 <see cref="ProcessPending"/>：展示态 ＋ 未挂层 ＋ 超宽限 ⇒ 复位。
        /// </summary>
        private static int _showingSinceMs;

        /// <summary>
        /// **清理跨战局的界面静态残留**（P3 §6.4 · 2026-10-01 交叉审核；由
        /// <see cref="CalradiaRoundtable.Core.RoundtableSessionReset"/> 在换局/读档时调用）。
        /// `_pending` 是**上一局的 `Kingdom` 引用**（跨局已失效）⇒ 不清会让新局首帧拿它去挂层。
        /// </summary>
        public static void ResetSessionStatics()
        {
            Reset();                    // 私有复位：_showing = false; _pending = null;
            _showingSinceMs = 0;
        }

        /// <summary>
        /// 兜底宽限（毫秒）：正常流程是"**本帧登记、下一帧挂层**"，紧邻那一帧 `IsOpen` 仍为 false，
        /// 故必须给足宽限，否则会把正常开屏误判成卡死。2 秒足够跨过任何帧率抖动。
        /// </summary>
        private const int ShownGraceMs = 2000;

        /// <summary>由御前会议议事单调用：登记一次政治生态界面，下一帧挂牌。</summary>
        // **P2-14（2026-10-01 交叉审核）**：登记时**一并刷新计时基准**。
        // `_showingSinceMs` 是"兜底复位"（展示态超宽限仍未挂层 ⇒ 复位入口）的计时起点：
        // 二级/三级界面（`ShowPicker`）**不经过** `ProcessPending` 的写点，若只在那一处写，
        // 玩家在一级停留超过 `ShownGraceMs` 后再进二级，就会**每次**误判"本次请求没成屏"、
        // 把本类状态机静默复位并打一条**误导性** `LogError`（帧序上本类 ProcessPending 早于
        // `M2ChoiceScreen.ProcessPending`，所以二级其实没被丢弃——但日志会骗人，状态机也会乱）。
        /// <summary>本页入口：0＝私盟页 / 1＝派系页（2026-10-03 三入口拆分）。</summary>
        private static int _page = 0;

        // ── **动作 ID 常量**（**2026-10-07 批 1c**）─────────────────────────────────────────────
        // 本屏的动作项（`act_*`）在**三处**出现同一串 ID：① items 首参 ② `Route` 的 `case` 标签
        // ③ 分页过滤里的 `i.Id == "act_x"` 比较 —— 此前**各写一遍裸串**，改一处漏一处＝
        // "点了没反应/该页少一项"，而且**不报错、不留痕**。现统一走常量。
        // ⚠️ 这些 ID **不落盘**（纯界面回传值）⇒ 与任何存档键无关，**不为省事与别处共用**。
        private const string IdPact = "act_pact";
        private const string IdFaction = "act_faction";
        private const string IdBreak = "act_break";
        private const string IdDirective = "act_directive";
        private const string IdAdvice = "act_advice";
        private const string IdResolve = "act_resolve";
        private const string IdControl = "act_control";
        private const string IdOrder = "act_order";
        private const string IdStatus = "act_status";
    private static bool _adviceMode = false;   // true＝本次三级选择链的落点写成"建议"（成员建议流，2026-10-03）

        public static void Request(Kingdom kingdom, int page = 0) { _pending = kingdom; _page = page; _showingSinceMs = Environment.TickCount; }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            // **2026-09-30 加固（用户口径「先做加固吧」）**：兜底复位。
            // 展示态若"未挂层"且超过宽限 ⇒ 这次请求根本没成屏（时序意外：家族会议屏已挂起 /
            // 宿主不允许挂层…），复位入口，否则它**永久打不开**（用户实测"呼不出来"）。
            // ⚠️ 给足宽限：正常流程本帧登记、下一帧才挂层，紧邻一帧 `IsOpen` 仍为 false。
            if (_showing && !CalradiaRoundtable.UI.Gauntlet.M2ChoiceScreen.IsOpen)
            {
                int elapsed = unchecked(Environment.TickCount - _showingSinceMs);
                if (elapsed > ShownGraceMs)
                {
                    RoundtableDiagnostics.LogError(
                        $"[政治生态] 兜底复位：展示态已 {elapsed} ms 未挂层（本次请求没成屏）⇒ 复位入口，允许再次打开");
                    Reset();
                }
            }

            if (_showing || _pending == null) return;
            var kingdom = _pending;
            _showing = true;
            _showingSinceMs = Environment.TickCount;
            try { ShowOverview(kingdom); }
            catch (Exception ex)
            {
                // 弹窗构造抛异常必须复位，否则该入口会被永久卡住（与其余界面同规）
                RoundtableDiagnostics.LogError($"[政治生态] 界面异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset() { _showing = false; _pending = null; }

        // ———————————————— 一级：总览 + 举措 ————————————————


        /// <summary>
        /// **政治生态页的"账与污点"摘要**（案一 §九"君恩账明细可查" ＋ 案二 §十二"人情账／污点窗口／派系敌对可查" · **2026-10-03 补齐**）：
        /// 一屏读懂"我受的君恩、谁欠我、我欠谁、我背过盟、谁跟我敌对"。开关关闭 ⇒ 返回空串（**关态文案逐字同旧**）。
        /// </summary>
        private static string LedgerSummary(KingdomState state)
        {
            try
            {
                if (CalradiaRoundtable.Core.Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true || state == null) return string.Empty;
                int today = RoundtableEngine.CurrentDay;
                var me = Clan.PlayerClan;
                if (me == null) return string.Empty;

                var sb = new System.Text.StringBuilder();
                sb.Append(Localizer.Pick($"\n\n【账与污点】（窗口 {FavorLedger.FavorWindowDays} 天）", $"\n\n[Ledgers] (window {FavorLedger.FavorWindowDays} days)"));

                int favor = FavorLedger.RoyalFavorOf(state.RoyalFavors, me.StringId, today);
                sb.Append("\n").Append(Localizer.Pick($"君恩（我受）：{favor}", $"Royal favour (mine): {favor}"));

                // **2026-10-06 全量审核 P2-4（案一 §九）**：**君主视角**的君恩明细 —— "我给谁施过恩、与谁结过怨"。
                // 原实现只有"我受"一侧（受恩方视角）⇒ 玩家当君主时看不到自己施出去的账。
                // 口径与"我受"**同源**（同一 `RoyalFavorOf`／同一窗口），只是把主语换成**本国其他家族**。
                if (me.Kingdom != null && me.Kingdom.RulingClan == me)
                {
                    var favored = new List<string>();
                    var estranged = new List<string>();
                    foreach (var c in me.Kingdom.Clans)
                    {
                        if (c == null || c == me) continue;
                        int amt = FavorLedger.RoyalFavorOf(state.RoyalFavors, c.StringId, today);
                        if (amt > 0) favored.Add($"{c.Name}×{amt}");
                        else if (amt < 0) estranged.Add($"{c.Name}×{-amt}");
                    }
                    sb.Append("\n").Append(Localizer.Pick(
                        "君恩（我施）：" + (favored.Count > 0 ? string.Join("、", favored) : "无"),
                        "Royal favour (granted by me): " + (favored.Count > 0 ? string.Join(", ", favored) : "none")));
                    if (estranged.Count > 0)
                        sb.Append("\n").Append(Localizer.Pick(
                            "结怨（我夺）：" + string.Join("、", estranged),
                            "Estranged (seized by me): " + string.Join(", ", estranged)));
                }

                var owedToMe = new List<string>();
                var iOwe = new List<string>();
                var clanList = me.Kingdom != null ? me.Kingdom.Clans : null;
                if (clanList != null)
                {
                    foreach (var c in clanList)
                    {
                        if (c == null || c == me) continue;
                        int credit = FavorLedger.FavorBetween(state.PactFavors, me.StringId, c.StringId, today);
                        if (credit > 0) owedToMe.Add($"{c.Name}×{credit}");
                        else if (credit < 0) iOwe.Add($"{c.Name}×{-credit}");
                    }
                }
                if (owedToMe.Count > 0)
                    sb.Append("\n").Append(Localizer.Pick("人情（他欠我）：", "Favours owed to me: ")).Append(string.Join("、", owedToMe));
                if (iOwe.Count > 0)
                    sb.Append("\n").Append(Localizer.Pick("人情（我欠他）：", "Favours I owe: ")).Append(string.Join("、", iOwe));

                int taint = FavorLedger.BetrayalCount(state.PactBetrayals, me.StringId, today);
                if (taint > 0)
                    sb.Append("\n").Append(Localizer.Pick(
                        $"背盟污点：{taint}（缔约门槛 +{PactTaint.ThresholdBonus}、费用 ×{PactTaint.CostMultiplier:F1}）",
                        $"Betrayal taint: {taint} (pact threshold +{PactTaint.ThresholdBonus}, cost x{PactTaint.CostMultiplier:F1})"));

                var hostile = new List<string>();
                var myFac = RoundtableEngine.FactionOf(state, me);
                if (myFac != null && state.Factions != null)
                {
                    foreach (var f in state.Factions)
                    {
                        if (f == null || f == myFac) continue;
                        if (FactionRelations.AreHostile(myFac, f))
                            hostile.Add($"{RoundtableEngine.FactionLabel(f, 0)}（距离 {FactionRelations.DistanceCached(myFac, f)}）");
                    }
                }
                sb.Append("\n").Append(hostile.Count > 0
                    ? Localizer.Pick("敌对派系：" + string.Join("、", hostile), "Hostile factions: " + string.Join(", ", hostile))
                    : Localizer.Pick("敌对派系：无", "Hostile factions: none"));
                return sb.ToString();
            }
            catch { return string.Empty; }
        }
        /// <summary>
        /// 本屏**一级标题**（御前会议／家族会议）—— **由入口决定**（**2026-10-07 用户口径**）。
        /// 用户原话："你家族会议的派系页面怎么还没改标题，还是御前会议？" ⇒ 同一套页面被**两个入口复用**，
        /// 首段必须看"从哪进"，不能写死。
        /// </summary>
        private static string _top = "御前会议";

        /// <summary>本屏**二级标题**（政治生态／私盟／派系）—— 同样由入口决定（见 `RequestAs`）。</summary>
        private static string _mid = "政治生态";

        /// <summary>
        /// **带入口身份的打开**（**2026-10-07 用户口径 · 标题规范**）：
        /// `一级（御前会议／家族会议） · 二级（议事单项名） · 三级（具体内容）`，**最多三段**。
        ///
        /// 三个门：
        ///   · 御前会议 → 议程 → 政治生态 ⇒ `RequestAs(k, 0, "御前会议", "政治生态")`；
        ///   · 家族会议 → 私盟         ⇒ `RequestAs(k, 0, "家族会议", "私盟")`；
        ///   · 家族会议 → 派系         ⇒ `RequestAs(k, 1, "家族会议", "派系")`。
        ///
        /// ⚠️ **每次进入都显式设置**（不靠静态默认兜底）—— 否则"上次从家族会议进、这次从御前进"会串标题。
        /// </summary>
        public static void RequestAs(Kingdom kingdom, int page, string top, string mid)
        {
            _top = string.IsNullOrEmpty(top) ? "御前会议" : top;
            _mid = string.IsNullOrEmpty(mid) ? "政治生态" : mid;
            Request(kingdom, page);
        }

        private static void ShowOverview(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var playerClan = Clan.PlayerClan;
            var items = new List<M2ChoiceItem>();

            // —— 一级动作行的"这件事本身能不能做"闸（与具体对象无关）——
            // 不能做就在**这一级**直接置灰并写明原因。旧版把动作行一律点亮，玩家钻进去
            // 看到的是一整屏灰、却不知为何（君主点"组建派系"必然如此）——与类注释标榜的
            // "不静默"背道而驰。置灰依据取自引擎同名方法，与二级逐行判据**同源**。
            string pactGate = RoundtableEngine.PlayerPactActionBlockReason(kingdom, state);
            string factionGate = RoundtableEngine.PlayerFactionActionBlockReason(kingdom, state);
            string directiveGate = RoundtableEngine.PlayerDirectiveActionBlockReason(kingdom, state);

            // 玩家主动打开的界面极少，且"到底开没开过"事后最需要核对，故用 LogError
            // （不受「详细日志」开关控制）——开关一关就零留痕，2026-09-13 曾因此误判。
            RoundtableDiagnostics.LogError(
                $"[政治生态] 玩家打开人脉界面：盟约 {RoundtableEngine.ActivePacts(state).Count} · "
                + $"派系 {state.Factions?.Count ?? 0}，我方君主={playerClan == kingdom.RulingClan}，"
                + $"结盟闸={pactGate ?? "通"}，结派闸={factionGate ?? "通"}，训示闸={directiveGate ?? "通"}");

            // —— 动作行（固定在前四条，保证在第一页）——
            items.Add(new M2ChoiceItem(IdPact,
                Localizer.Get("politics_act_pact"),
                string.Format(Localizer.Get("politics_act_pact_hint"),
                    RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost),
                pactGate == null, pactGate,
                string.Format(Localizer.Get("politics_act_pact_detail"),
                    RoundtableEngine.PlayerPactMinRelation,
                    RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost)));

            items.Add(new M2ChoiceItem(IdFaction,
                Localizer.Get("politics_act_faction"),
                string.Format(Localizer.Get("politics_act_faction_hint"), RoundtableEngine.PlayerFactionRelation),
                factionGate == null, factionGate,
                string.Format(Localizer.Get("politics_act_faction_detail"), RoundtableEngine.PlayerFactionRelation)));

            var myPacts = playerClan != null
                ? RoundtableEngine.ActivePacts(state)
                    .Where(p => p.ClanAId == playerClan.StringId || p.ClanBId == playerClan.StringId)
                    .ToList()
                : new List<ClanPactRecord>();

            items.Add(new M2ChoiceItem(IdBreak,
                Localizer.Get("politics_act_break"),
                string.Format(Localizer.Get("politics_act_break_hint"), myPacts.Count),
                myPacts.Count > 0,
                myPacts.Count > 0 ? null : Localizer.Get("politics_act_break_none"),
                Localizer.Get("politics_act_break_detail")));

            // 君主专属（2026-09-13）：君主自己不结党，但可以过问朝中已有的派系。
            // 非君主、或本国尚无派系时，在这一级就置灰写明原因。
            items.Add(new M2ChoiceItem(IdDirective,
                Localizer.Get("politics_act_directive_own"),   // ⚠️ **家事那条**：派系领袖号令本派 —— 与议程那条（君主过问）**刻意用不同的键**（2026-10-07 用户裁决：两处都留、语义不同）
                string.Format(Localizer.Get("politics_act_directive_hint"), state.Factions?.Count ?? 0),
                directiveGate == null, directiveGate,
                string.Format(Localizer.Get("politics_act_directive_detail"),
                    RoundtableEngine.DirectiveObeyRelation, RoundtableEngine.DirectiveDurationDays)));

            // **成员建议流（2026-10-03）**：成员提建议（走训示同一条三级选择链，落点改为"建议"）；领袖/君主裁决
            string adviceGate = RoundtableEngine.PlayerAdviceActionBlockReason(kingdom, state);
            items.Add(new M2ChoiceItem(IdAdvice, Localizer.Get("politics_act_advice"), Localizer.Get("politics_act_advice_hint"), adviceGate == null, adviceGate, Localizer.Get("politics_act_advice_detail")));
            string resolveGate = RoundtableEngine.PlayerAdviceResolveBlockReason(kingdom, state);
            items.Add(new M2ChoiceItem(IdResolve, Localizer.Get("politics_act_resolve"), Localizer.Get("politics_act_resolve_hint"), resolveGate == null, resolveGate, Localizer.Get("politics_act_resolve_detail")));
            // **三入口收窄（2026-10-03 派系指挥案）**：有派系 ⇒ 只露这三项
            // **2026-10-07 用户**：右列说明**下移**到左下角详情框（"红框内框出的内容调整到左下角，做详细说明"）
            // ⇒ `Hint` 置空（右列不再挤说明）、原说明并入 `Detail`（左下角一次讲清）。
            items.Add(new M2ChoiceItem(IdControl, Localizer.Get("politics_ctl_title"), "", true, null,
                Localizer.Get("politics_ctl_head") + "\n" + Localizer.Get("politics_ctl_detail")));
            items.Add(new M2ChoiceItem(IdOrder, Localizer.Get("politics_ord_title"), "", true, null,
                Localizer.Get("politics_ord_head")));
            items.Add(new M2ChoiceItem(IdStatus, Localizer.Get("politics_sta_title"), "", true, null,
                Localizer.Get("politics_sta_head")));
        var myFactionNow = RoundtableEngine.FactionOf(state, playerClan);
        // 三入口拆分（2026-10-03）：私盟页只留私盟动作；派系页＝有派系只露三入口、无派系只露组建派系
        items = items.Where(i => i != null && (i.Id == null || !i.Id.StartsWith("act_")
                    || (_page == 0 ? (i.Id == IdPact || i.Id == IdBreak)
                                   : (myFactionNow == null ? (i.Id == IdFaction || i.Id == IdDirective) : (i.Id == IdControl || i.Id == IdOrder || i.Id == IdStatus))))).ToList();

            // ══ **批三 · 君主退位**（2026-10-04 用户八条裁决）══════════════════════
            // 君主 ⇒ 「退位」（选继任族确认）；封臣 ⇒ 「逼宫」（显示模式与代价；发起即走同日判定）。
            // ⚠️ 放在 `act_*` 白名单过滤**之后**（id 不带 act_ 前缀 ⇒ 两种页型都露）。
            {
                bool iAmRuler = playerClan != null && playerClan == kingdom.RulingClan;
                var abdGov = RoundtableEngine.GetGovernment(kingdom);
                if (iAmRuler)
                {
                    // **2026-10-07 用户裁决**：**退位交给游戏原生操作**（*"可以用游戏原生来操作，更简单，不用管"*）⇒
                    // 君主侧的 mod 入口**已撤**（原先的「退位」项，连同它那条"选继任家族"的链路）。
                    //
                    // ⚠️ **为什么没把 `case "abd"` 与 `PickAbdicationHeir` 一起删**：两者**互相引用**
                    //    （`RouteAction` 的 `case "abd"` → `PickAbdicationHeir`）⇒ 保留即**非孤儿方法**、
                    //    门禁 `dead-private` 也不会红；而**接回入口只需恢复本处这一项**（若日后又想用 mod 版退位）。
                    //    ⇒ 只撤"玩家可见的入口"，不动引擎面 —— 最省且最可逆的一刀。
                    // ⚠️ 君主若属某派系（共和/联邦等），**原生退位同样可用** ⇒ mod 无需任何处理（用户口径）。
                }
                else if (abdGov.AbdicationMode >= 1
                         && (RoundtableSettings.Instance?.FactionCoupEnabled ?? true))
                {
                    // **逼宫归派系**（**2026-10-07 用户裁决**："派系领袖能发起逼宫"）⇒ 只有**派系领袖**才给这一项：
                    // 不是领袖 ⇒ 置灰并写明原因（"显示即判据"：本项是**唯一入口**，故执行处不再重复判定；
                    // ⚠️ 若日后新增第二条入口，**必须复用同一判据**，否则会出现"绕过界面直接逼宫"）。
                    var coupFaction = RoundtableEngine.FactionOf(state, playerClan);
                    bool iLeadFaction = coupFaction != null
                                        && coupFaction.LeaderClanId == playerClan.StringId;
                    items.Add(new M2ChoiceItem("chl",
                        Localizer.Pick("逼宫", "Challenge the throne"),
                        Localizer.Pick($"本政体模式 {abdGov.AbdicationMode}｜失败 ⇒ 关系 −100（血仇）＋不忠 +{AbdicationEngine.FailureDisloyalty:F0}",
                                       $"mode {abdGov.AbdicationMode} | failure: relation -100, disloyalty +{AbdicationEngine.FailureDisloyalty:F0}"),
                        iLeadFaction,
                        iLeadFaction ? null : Localizer.Pick("须先成为某派系领袖（逼宫＝领袖带头）",
                                                             "You must lead a faction first"),
                        Localizer.Pick($"刺王杀驾（{AbdicationEngine.ModeName(abdGov.AbdicationMode)}）：成功则换君、旧君私盟清零；失败按重罚处理。",
                                       $"Coup ({AbdicationEngine.ModeName(abdGov.AbdicationMode)}): win and the throne changes hands; lose and pay dearly.")));
                }
            }

            // ══ **私盟现状页入口**（**2026-10-05 用户**："少了个本家族的私盟看板，现在是在私盟页面里面列表，
            // 表达很差，和派系一样整合一下搞个现状页面"）—— 与「③ 派系现状」同构：只讲**本家**的盟约，一屏看完。
            // ⚠️ 放在 `act_*` 白名单过滤**之后**（id 不带 act_ 前缀 ⇒ 私盟页与派系页都露）。
            items.Add(new M2ChoiceItem("pactst",
                Localizer.Pick("私盟现状", "Pact status"),   // **2026-10-07 用户**：删"（本家看板）"
                "",   // **2026-10-07 用户**：右列说明**下移左下角**（"框出来的内容改放到左下角的文本框来说明"）
                true, null,
                Localizer.Pick($"本家盟约一览：对方 / 哪一轨 / 剩几天 / 给什么。", "My pacts at a glance.")
                + "\n" + Localizer.Pick("与派系现状同构：只看你家的事，含容量读数（为什么签不了新的，一眼可查）。",
                                        "Your own pacts only, with capacity read-out.")));

            // ══ **他族私盟页入口**（**2026-10-07 用户**："其他家族的私盟状态加一个选项页面，套用私盟现状
            // 本家看板的办法，专门列**本国内其他家族**的私盟状态"）──────────────────────────────
            // 原先"他族私盟行"**直接铺在盟约页**（用户截图：四条混在动作项下面、太乱）⇒ 移入独立只读页。
            items.Add(new M2ChoiceItem("pactall",
                Localizer.Pick("他族私盟", "Pacts among others"),
                "",   // **2026-10-07 用户**：右列说明同样**下移左下角**
                true, null,
                Localizer.Pick("人脉全貌：本国其他家族之间谁跟谁、哪一轨、剩几天。",
                               "Who is bound to whom among other houses.")
                + "\n" + Localizer.Pick("只读一览：本页不做动作（结盟 / 解盟在盟约页前三项）。",
                                        "Read-only overview; actions live on the pact page.")));

            // **2026-10-07 用户（第二次反馈）**：**两个看板项只属盟约页** —— 派系页出现"私盟现状 / 他族私盟"
            // 是错的（用户："你派系怎么又会有私盟的内容，是不是你没单独建这个派系的页面？"）。
            // ⚠️ **过滤必须放在"项已添加"之后**：上一版把过滤写在 `pactst` 添加**之前** ⇒ 过滤时它还
            // 不存在，**等于没生效** —— 这正是本次返工的原因（东西都在，就是位置不对）。
            if (_page != 0)
                items = items.Where(i => i == null || (i.Id != "pactst" && i.Id != "pactall")).ToList();

            // —— 现状行已移出本屏（2026-10-07：本家 ⇒ `pactst` 看板页；他族 ⇒ `pactall` 看板页）——

             // **2026-10-07 用户**：盟约页**不再直接铺行** —— 原先"全部私盟行"（含他族）混在动作项下面
             // （用户截图：四条他族私盟挤在"私盟现状"下方，太乱）⇒ 移入两个只读页：
             //   · **本家**盟约 ⇒ 「私盟现状」（`pactst`，2026-10-05 建）；
             //   · **他族**盟约 ⇒ 「他族私盟」（`pactall`，本次新建）。
             // 盟约页自此只剩**动作项 + 两个看板入口**（"其他家族的私盟状态加一个选项页面"）。

            string headLine = string.Format(Localizer.Get("politics_head"),
                RoundtableEngine.ActivePacts(state).Count, (state.Factions?.Count ?? 0));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                // **2026-10-07 标题规范**：一级标题**看入口** —— 御前会议 →「政治生态」／家族会议 →「私盟」或「派系」。
            // （原先写死 `politics_title`＝"御前会议 · 政治生态" ⇒ 从家族会议进来也显示"御前会议"，用户报为错。）
            Title = $"{_top} · {_mid}",
                HeadLine = headLine,
                SubLine = Localizer.Get("politics_sub"),
                FootNote = Localizer.Get("politics_footnote")
                           + LedgerSummary(RoundtableEngine.GetOrCreateState(Clan.PlayerClan?.Kingdom))
                           // **政体大修 · 批二（寡头 · 步①）**：望族三席可查（"我在不在桌上、差多少"）。
                           // ⚠️ 接在 `LedgerSummary` **之外**：它是政体层信息，不该受案一/案二开关影响（非寡头 ⇒ 空串）。
                           + ClanRankEngine.OligarchySummaryForPlayer(),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("politics_next"),
                CancelLabel = Localizer.Get("politics_close"),
                LogTag = "[政治生态]",
                OnConfirm = ids =>
                {
                    try
                    {
                        RouteAction(kingdom, ids != null && ids.Count > 0 ? ids[0] : null);
                        return;   // 交接到二级，本层不复位
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[政治生态] 举措跳转异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    Reset();
                },
                OnCancel = Reset,
            });
            return;
        }

        /// <summary>把一级选中的举措交接到二级。</summary>
        private static void RouteAction(Kingdom kingdom, string action)
        {
            switch (action)
            {
                case IdPact: PickPactKind(kingdom); return;
                case IdFaction: PickFactionTarget(kingdom); return;
                case IdBreak: PickBreakPact(kingdom); return;
                case IdDirective: PickDirectiveFaction(kingdom); return;
                case "abd": PickAbdicationHeir(kingdom); return;          // 批三：君主主动退位
                case "pactst": ShowPactStatus(kingdom); return;           // 2026-10-05：本家私盟现状页
            case "pactall": ShowOtherPacts(kingdom); return;          // 2026-10-07：他族私盟页（人脉全貌）
                case "chl": DoAbdicationChallenge(kingdom); return;       // 批三：封臣逼宫
        case IdAdvice: _adviceMode = true; PickDirectiveFaction(kingdom); return;
        case IdControl: PickFactionControl(kingdom); return;
        case IdOrder: PickFactionOrder(kingdom); return;
        case IdStatus: ShowFactionStatus(kingdom); return;
        case IdResolve: PickAdviceDecision(kingdom); return;
                default:
                    // 只读行被提交（理论上置灰后不可选中，这里是第二道闸）
                    Reset();
                    return;
            }
        }

        // ══ **批三 · 君主退位**（2026-10-04 用户八条裁决）════════════════════════

        /// <summary>**主动退位 · 选继任族**（门第 ≥ `NewRulerMinTier`；选定即办）。</summary>
        private static void PickAbdicationHeir(Kingdom kingdom)
        {
            if (kingdom?.RulingClan == null || kingdom.RulingClan != Clan.PlayerClan) return;
            var cands = kingdom.Clans?.Where(c => c != null && c != kingdom.RulingClan && c.Leader != null
                                                  && c.Tier >= AbdicationEngine.NewRulerMinTier).ToList();
            if (cands == null || cands.Count == 0)
            {
                GraceEngine.Announce(Localizer.Pick(
                    $"[退位] 无合格继任家族（门第 ≥{AbdicationEngine.NewRulerMinTier}）", ""));
                return;
            }

            var items = new List<M2ChoiceItem>();
            foreach (var c in cands)
                items.Add(new M2ChoiceItem("h:" + c.StringId, c.Name.ToString(),
                    Localizer.Pick($"门第 {c.Tier}｜影响力 {c.Influence:F0}", $"tier {c.Tier} | influence {c.Influence:F0}"),
                    true, null, Localizer.Pick("选定即让位（旧君私盟当场清零、无背盟惩罚）。", "Pick to abdicate at once.")));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 退位 · 选继任家族", "Privy Council - abdicate: successor house"),
                HeadLine = Localizer.Pick(
                    "让位后你仍是贵族（保留家族与封地）；旧君私盟当场清零、无背盟惩罚；五年内不会再有逼宫。",
                    "You stay a noble; old pacts dissolve without penalty."),
                Items = items,
                PrimaryLabel = Localizer.Pick("让位", "Yield"),
                LogTag = "[退位]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0 || !ids[0].StartsWith("h:")) return;
                    var heir = kingdom.Clans?.FirstOrDefault(c => c != null && c.StringId == ids[0].Substring(2));
                    if (heir != null) AbdicationEngine.PlayerAbdicate(kingdom, heir);
                },
                OnCancel = () => { },
            });
        }

        /// <summary>
        /// **逼宫（玩家发起）**：跑一次**同日判定**（`AbdicationEngine.TryDaily` —— 与 AI 路径**同一份闸**）：
        /// 闸过 ⇒ 当场换君；闸未过/冷却中 ⇒ 播报；**启动了但表决没过** ⇒ 按失败重罚（−100 血仇）。
        /// </summary>
        private static void DoAbdicationChallenge(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            int before = state.AbdicationDay;
            bool succeeded = state.AbdicationSucceeded;
            AbdicationEngine.TryDaily(kingdom, state);

            bool ran = state.AbdicationDay != before;
            string msg = !ran
                ? Localizer.Pick("[逼宫] 当前闸未过或冷却中（详见日志与变更案 §十二 的判据）",
                                 "[Coup] Gate not met or on cooldown")
                : state.AbdicationSucceeded
                    ? Localizer.Pick("[逼宫] 成功：君主已换人（旧君私盟当场清零）", "[Coup] Success: the throne changed hands")
                    : Localizer.Pick($"[逼宫] 失败：关系 −{AbdicationEngine.FailureRelationPenalty}（血仇）＋不忠 +{AbdicationEngine.FailureDisloyalty:F0}＋冷却 {AbdicationEngine.FailureCooldownDays} 天",
                                     "[Coup] Failed: heavy penalties applied");
            GraceEngine.Announce(msg);
        }

        // ———————————————— 二级：选定对象并执行 ————————————————

        /// <summary>
        /// 二级 · 训示哪一派（君主专属）。
        /// 这里列的是**派系**而非家族——君主过问的对象是"一派"，不是某一家。
        /// </summary>
        /// <summary>四级 · **裁决建议**（通过 ⇒ 成为正式方针；驳回 ⇒ 清位留痕）。2026-10-03 成员建议流。</summary>
        private static void PickAdviceDecision(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("adv:1", Localizer.Get("politics_advice_accept"), Localizer.Get("politics_advice_accept_hint"), true, null, null),
                new M2ChoiceItem("adv:0", Localizer.Get("politics_advice_reject"), Localizer.Get("politics_advice_reject_hint"), true, null, null),
            };
            // **2026-10-07 标题规范**：派系页族全部子页带入口首段（`{一级} · 派系 · 子项`）。
            ShowPicker($"{_top} · 派系 · " + Localizer.Get("politics_advice_title"), Localizer.Get("politics_advice_head"), items, Localizer.Get("politics_advice_ok"), id =>
            {
                RoundtableEngine.PlayerResolveAdvice(kingdom, state, id == "adv:1");
                return true;
            });
        }
        /// <summary>
        /// 派系页 · **① 派系控制**（2026-10-03 派系指挥案）：**扩大 / 缩小 / 定位调整三标签**。
        /// 扩大＝吸收新家族（走既有结派链）；缩小＝踢出成员（`ExpelFromFaction`）；定位＝改派系三标签（`ReAlignFaction`）。
        /// </summary>
        private static void PickFactionControl(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var mine = RoundtableEngine.FactionOf(state, Clan.PlayerClan);
            bool canShrink = mine != null && mine.MemberClanIds != null
                && mine.MemberClanIds.Count(x => x != null && x != mine.LeaderClanId) > 0;
            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("ctl:grow", Localizer.Get("politics_ctl_grow"), Localizer.Get("politics_ctl_grow_hint"), true, null, Localizer.Get("politics_ctl_grow_detail")),
                new M2ChoiceItem("ctl:shrink", Localizer.Get("politics_ctl_shrink"), Localizer.Get("politics_ctl_shrink_hint"),
                    canShrink, canShrink ? null : Localizer.Get("politics_ctl_shrink_none"), Localizer.Get("politics_ctl_shrink_detail")),
                new M2ChoiceItem("ctl:align", Localizer.Get("politics_ctl_align"), Localizer.Get("politics_ctl_align_hint"),
                    mine != null, mine != null ? null : Localizer.Get("politics_ctl_align_none"), Localizer.Get("politics_ctl_align_detail")),
            };
            ShowPicker($"{_top} · " + Localizer.Get("politics_ctl_title"), Localizer.Get("politics_ctl_head"), items, Localizer.Get("politics_ctl_ok"), id =>
            {
                if (id == "ctl:grow") { PickAbsorbTarget(kingdom); return true; }   // **吸收页**（不是"与谁结派"：那页在"我已入派"时全灰 ✗）
                if (id == "ctl:shrink") { PickShrinkTarget(kingdom); return true; }
                if (id == "ctl:align") { PickAlignTags(kingdom); return true; }
                return false;
            });
        }

        /// <summary>缩小：选一个本派系成员家族（排除领袖）⇒ 确认即踢出（关系 −25 ＋ 双向留痕；不记背盟污点）。</summary>
        private static void PickShrinkTarget(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var me = Clan.PlayerClan;
            var mine = RoundtableEngine.FactionOf(state, me);
            if (mine == null || mine.MemberClanIds == null) { Reset(); return; }
            var items = new List<M2ChoiceItem>();
            foreach (var id in mine.MemberClanIds)
            {
                if (id == null || id == mine.LeaderClanId) continue;
                var c = Clan.All.FirstOrDefault(x => x != null && x.StringId == id);
                if (c == null) continue;
                items.Add(new M2ChoiceItem("out:" + id,
                    c.Name.ToString(),
                    string.Format(Localizer.Get("politics_sta_member_row"), c.Influence, "", me != null ? c.GetRelationWithClan(me) : 0),
                    true, null, Localizer.Get("politics_ctl_shrink_detail")));
            }
            if (items.Count == 0) { Reset(); return; }
            ShowPicker($"{_top} · 派系 · " + Localizer.Get("politics_ctl_shrink"), Localizer.Get("politics_ctl_shrink_head"), items, Localizer.Get("politics_ctl_ok"), id =>
            {
                var c = Clan.All.FirstOrDefault(x => x != null && x.StringId == id.Substring(4));
                if (c != null) RoundtableEngine.ExpelFromFaction(kingdom, state, mine, c);
                return true;
            });
        }

        /// <summary>
        /// **定位调整**（2026-10-03 夜 重做）：三标签各一行，点进去**逐挡选**（−1／0／+1）——
        /// 每挡都写明**含义与反应**（原先"点一下循环"既不顺手、玩家也看不懂各挡干什么，用户指出）。
        /// </summary>
        private static void PickAlignTags(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var mine = RoundtableEngine.FactionOf(state, Clan.PlayerClan);
            if (mine == null) { Reset(); return; }
            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("ax:0", Localizer.Get("politics_align_pol"),
                    string.Format(Localizer.Get("politics_align_now"), AxisName(0, mine.StancePol)), true, null, Localizer.Get("politics_align_note")),
                new M2ChoiceItem("ax:1", Localizer.Get("politics_align_mil"),
                    string.Format(Localizer.Get("politics_align_now"), AxisName(1, mine.StanceMil)), true, null, Localizer.Get("politics_align_note")),
                new M2ChoiceItem("ax:2", Localizer.Get("politics_align_eco"),
                    string.Format(Localizer.Get("politics_align_now"), AxisName(2, mine.StanceEco)), true, null, Localizer.Get("politics_align_note")),
                new M2ChoiceItem("ax:3", Localizer.Get("politics_align_disc"),
                    string.Format(Localizer.Get("politics_align_now"), RoundtableEngine.DisciplineName(mine.Cohesion)), true, null, Localizer.Get("politics_align_disc_note")),
            };
            ShowPicker($"{_top} · 派系 · " + Localizer.Get("politics_ctl_align"), Localizer.Get("politics_ctl_align_head"), items, Localizer.Get("politics_align_ok"), id =>
            {
                if (id != null && id.StartsWith("ax:") && int.TryParse(id.Substring(3), out int axis)) { PickAlignValue(kingdom, axis); return true; }
                return false;
            });
        }

        /// <summary>三标签的**挡位名**（复用既有字典：集权/中庸/分权 · 守成/中庸/主战 · 功绩/中庸/出价）。</summary>
        private static string AxisName(int axis, int v)
        {
            string key = axis == 0 ? (v > 0 ? "stance_pol_split" : v < 0 ? "stance_pol_central" : "stance_mid")
                : axis == 1 ? (v > 0 ? "stance_mil_war" : v < 0 ? "stance_mil_hold" : "stance_mid")
                : (v > 0 ? "stance_eco_bid" : v < 0 ? "stance_eco_merit" : "stance_mid");
            return Localizer.Get(key);
        }

        /// <summary>某轴某一挡的**含义与反应**（文案在 `politics_align_{pol|mil|eco}_{m1|0|p1}`）。</summary>
        private static string AxisEffect(int axis, int v)
        {
            string tag = axis == 0 ? "pol" : axis == 1 ? "mil" : "eco";
            return Localizer.Get("politics_align_" + tag + "_" + (v > 0 ? "p1" : v < 0 ? "m1" : "0"));
        }

        /// <summary>**定位调整 · 选挡**：−1／0／+1 三行（各带名称与反应），选定即改（`ReAlignFaction`）并回三标签页看新值。</summary>
        private static void PickAlignValue(Kingdom kingdom, int axis)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var mine = RoundtableEngine.FactionOf(state, Clan.PlayerClan);
            if (mine == null) { Reset(); return; }
            // ★ **派系纪律**（axis == 3）：三档方针 —— 每档写明"动员加成用谁的立场"与"凝聚力下限"。
            //   语义（`TryDraftStanceBonus`，纪律唯一的可感差异）：强制＝按派系立场；半强制＝派系与个人取平均；自由＝按个人立场。
            if (axis == 3)
            {
                bool curStrict = mine.DisciplineFloor >= RoundtableEngine.CohesionStrict;
                bool curHalf = mine.DisciplineFloor >= RoundtableEngine.CohesionLoose && !curStrict;
                bool curFree = mine.DisciplineFloor <= 0;
                var tiers = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem("d:2", Localizer.Get("discipline_strict") + (curStrict ? Localizer.Get("politics_align_cur") : ""),
                        Localizer.Get("politics_align_disc_eff_strict"), true, null,
                        Localizer.Get("politics_align_disc_eff_strict") + " " + string.Format(Localizer.Get("politics_align_disc_floor"), RoundtableEngine.CohesionStrict)),
                    new M2ChoiceItem("d:1", Localizer.Get("discipline_half") + (curHalf ? Localizer.Get("politics_align_cur") : ""),
                        Localizer.Get("politics_align_disc_eff_half"), true, null,
                        Localizer.Get("politics_align_disc_eff_half") + " " + string.Format(Localizer.Get("politics_align_disc_floor"), RoundtableEngine.CohesionLoose)),
                    new M2ChoiceItem("d:0", Localizer.Get("discipline_free") + (curFree ? Localizer.Get("politics_align_cur") : ""),
                        Localizer.Get("politics_align_disc_eff_free"), true, null,
                        Localizer.Get("politics_align_disc_eff_free") + " " + Localizer.Get("politics_align_disc_floor_free")),
                };
                ShowPicker($"{_top} · 派系 · " + Localizer.Get("politics_align_disc"), Localizer.Get("politics_align_disc_note"), tiers,
                    Localizer.Get("politics_align_ok"), id =>
                    {
                        if (id != null && id.StartsWith("d:")) RoundtableEngine.SetFactionDiscipline(kingdom, state, mine, id[2] - '0');
                        PickAlignTags(kingdom);   // 回三标签页（看新值）
                        return true;
                    });
                return;
            }
            int cur = axis == 0 ? mine.StancePol : axis == 1 ? mine.StanceMil : mine.StanceEco;
            string tag = axis == 0 ? "politics_align_pol" : axis == 1 ? "politics_align_mil" : "politics_align_eco";
            var items = new List<M2ChoiceItem>();
            foreach (int v in new[] { 1, 0, -1 })
            {
                items.Add(new M2ChoiceItem("v:" + v,
                    AxisName(axis, v) + (v == cur ? Localizer.Get("politics_align_cur") : ""),
                    AxisEffect(axis, v), true, null, AxisEffect(axis, v)));
            }
            ShowPicker($"{_top} · 派系 · " + Localizer.Get(tag), Localizer.Get("politics_ctl_align_head"), items, Localizer.Get("politics_align_ok"), id =>
            {
                if (id != null && id.StartsWith("v:") && int.TryParse(id.Substring(2), out int v))
                {
                    int[] val = { mine.StancePol, mine.StanceMil, mine.StanceEco };
                    val[axis] = v;
                    RoundtableEngine.ReAlignFaction(kingdom, state, mine, val[0], val[1], val[2]);
                }
                PickAlignTags(kingdom);   // 回三标签页（立刻看到新值）
                return true;
            });
        }


        /// <summary>
        /// 派系页 · **② 派系命令**（领袖＝下达；成员＝同一条链、落点为**建议**）。
        /// 主动出击 / 领土防御走既有军令链（`RoundtableEngine.PlayerIssueFactionOrder`）；机动攻击待劫掠接口求证。
        /// </summary>
        private static void PickFactionOrder(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var me = Clan.PlayerClan;
            var f = RoundtableEngine.FactionOf(state, me);
            if (f == null) { Reset(); return; }
            bool leader = me == kingdom.RulingClan || f.LeaderClanId == me?.StringId;
            string memberOnly = leader ? null : Localizer.Get("politics_ord_member_hint");
            int enemy = 0;
            foreach (var k in Kingdom.All) if (k != null && k != kingdom && kingdom.IsAtWarWith(k)) enemy++;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("ord:attack", Localizer.Get("politics_ord_attack"),
                    string.Format(Localizer.Get("politics_ord_attack_hint"), enemy),
                    enemy > 0, enemy > 0 ? memberOnly : Localizer.Get("politics_ord_no_enemy"),
                    Localizer.Get("politics_ord_attack_detail")),
                new M2ChoiceItem("ord:defend", Localizer.Get("politics_ord_defend"), Localizer.Get("politics_ord_defend_hint"),
                    true, memberOnly, Localizer.Get("politics_ord_defend_detail")),
                new M2ChoiceItem("ord:raid", Localizer.Get("politics_ord_raid"), Localizer.Get("politics_ord_raid_hint"),
                    enemy > 0, enemy > 0 ? memberOnly : Localizer.Get("politics_ord_no_enemy"), Localizer.Get("politics_ord_raid_detail")),
            };
            // **2026-10-07 标题规范**：带入口首段 ⇒ `{一级} · 派系命令`（用户："这个标题怎么变成单层了"）。
            ShowPicker($"{_top} · 派系命令", Localizer.Get("politics_ord_head"), items, Localizer.Get("politics_ord_ok"), id =>
            {
                if (id == "ord:attack") { PickOrderTarget(kingdom, true); return true; }
                if (id == "ord:defend") { PickOrderTarget(kingdom, false); return true; }
                if (id == "ord:raid") { PickOrderTarget(kingdom, true, true); return true; }
                return false;
            });
        }

        /// <summary>选目标：`attack=true` ⇒ 交战国的城市/城堡；`false` ⇒ 我方城市/城堡。选定即当场下达（或写建议）。</summary>
        private static void PickOrderTarget(Kingdom kingdom, bool attack, bool raid = false)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var me = Clan.PlayerClan;
            var f = RoundtableEngine.FactionOf(state, me);
            if (f == null) { Reset(); return; }
            bool leader = me == kingdom.RulingClan || f.LeaderClanId == me?.StringId;

            var list = new List<Settlement>();
            foreach (var s in Settlement.All)
            {
                if (s == null || !(s.IsTown || s.IsCastle) || s.OwnerClan?.Kingdom == null) continue;
                bool hostile = kingdom.IsAtWarWith(s.OwnerClan.Kingdom);
                if (attack ? (hostile && s.OwnerClan.Kingdom != kingdom) : (!hostile && s.OwnerClan.Kingdom == kingdom))
                    list.Add(s);
            }
            var items = new List<M2ChoiceItem>();
            foreach (var s in list)
                items.Add(new M2ChoiceItem("tgt:" + s.StringId,
                    s.Name?.ToString() ?? "",
                    string.Format(Localizer.Get("politics_ord_tgt_hint"), s.OwnerClan?.Name?.ToString() ?? ""),
                    true, null,
                    Localizer.Get(attack ? "politics_ord_tgt_attack_detail" : "politics_ord_tgt_defend_detail")));
            if (items.Count == 0) return;

            // **2026-10-07 标题规范**：三段 —— `{一级} · 派系命令 · 类型`（类型键已只留"主动出击/领土防御"）。
            ShowPicker($"{_top} · 派系命令 · " + Localizer.Get(attack ? "politics_ord_tgt_attack_title" : "politics_ord_tgt_defend_title"),
                Localizer.Get(leader ? "politics_ord_head" : "politics_ord_head_member"),
                items, Localizer.Get("politics_ord_ok"), id =>
                {
                    var settlement = Settlement.All.FirstOrDefault(x => x != null && x.StringId == id.Substring(4));
                    if (settlement == null) return false;
                     if (leader)
                     {
                         bool ok = RoundtableEngine.IssueFactionOrder(kingdom, state, f, attack, settlement, raid, out int moved, out string obeyed, out string refused);
                         string kind = Localizer.Get(raid ? "politics_ord_k_raid" : attack ? "politics_ord_k_attack" : "politics_ord_k_defend");
                         // **2026-10-03 夜**：不再单开回执页 —— 就地发**左下角通知**（用户口径："告诉我是哪个家族遵从、哪个没遵从"）
                         RoundtableDiagnostics.Notify(ok
                             ? Localizer.Get("politics_ord_notify_row", kind, settlement.Name?.ToString() ?? "",
                                 obeyed.Length == 0 ? Localizer.Get("politics_word_none") : obeyed,
                                 refused.Length == 0 ? Localizer.Get("politics_word_none") : refused)
                             : Localizer.Get("politics_ord_notify_row", kind, settlement.Name?.ToString() ?? "", Localizer.Get("politics_word_none"), refused));
                     }
                     else
                     {
                         bool ok = RoundtableEngine.ProposeFactionOrder(kingdom, state, f, attack, settlement, raid);
                         string kind2 = Localizer.Get(raid ? "politics_ord_k_raid" : attack ? "politics_ord_k_attack" : "politics_ord_k_defend");
                         RoundtableDiagnostics.Notify(ok
                             ? Localizer.Get("politics_ord_notify_prop", kind2, settlement.Name?.ToString() ?? "")
                             : Localizer.Get("politics_ord_notify_prop_fail"));
                     }
                     return false;   // 关掉本层 ⇒ 玩家在左下角看通知
                });
        }

        /// <summary>
        /// 派系现状的**逐行文本**（**整句陈述**：立场/纪律/训示 → 领袖家族与家主 → 成员 → 他派态度）。
        ///
        /// **2026-10-03 夜 二改（用户）**："为什么要分出来一段一段的，用一句话进行描述不行？本派系目前政治立场为集权……
        /// 最后说明领袖家族是哪个，家族领袖是谁" ⇒ 原先的标题式短行（`【本派系】立场 · 纪律 · 训示：` 等）全部改成**整句**；
        /// 成员里**领袖家族不写"与我关系"**（自己跟自己无意义，只写影响力＋（领袖））。
        /// </summary>
        private static List<string> FactionStatusLines(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var me = Clan.PlayerClan;
            var mine = RoundtableEngine.FactionOf(state, me);
            var lines = new List<string>();
            if (mine == null) return lines;

            var selfLead = Clan.All.FirstOrDefault(x => x != null && x.StringId == mine.LeaderClanId);

            // ① 一句话说清本派系：三个立场轴（复用定位调整页的挡位名）＋ 纪律 ＋ 凝聚力/从属度
            lines.Add(string.Format(Localizer.Get("politics_sta_line_stance"),
                AxisName(0, mine.StancePol), AxisName(1, mine.StanceMil), AxisName(2, mine.StanceEco),
                RoundtableEngine.DisciplineName(mine.Cohesion), mine.Cohesion, mine.Adherence));

            // ② 有训示才说（没有就不占行）
            var activeDirective = RoundtableEngine.ActiveDirective(mine);
            if (activeDirective != FactionDirective.None)
                lines.Add(string.Format(Localizer.Get("politics_sta_line_directive"),
                    RoundtableEngine.DirectiveName(activeDirective), RoundtableEngine.DirectiveRemainingDays(mine)));

            // ③ 领袖家族与**家族领袖**（用户点名要这一句）
            lines.Add(string.Format(Localizer.Get("politics_sta_line_leader"),
                selfLead?.Name?.ToString() ?? "", selfLead?.Leader?.Name?.ToString() ?? ""));

            // ④ 待裁决建议（有才说）
            if (!string.IsNullOrEmpty(mine.PendingAdviceFromClanId))
            {
                var fromAdv = Clan.All.FirstOrDefault(x => x != null && x.StringId == mine.PendingAdviceFromClanId);
                var tgtAdv = Settlement.All.FirstOrDefault(x => x != null && x.StringId == mine.PendingAdviceTargetId);
                lines.Add(string.Format(Localizer.Get("politics_sta_advice_line"),
                    fromAdv?.Name?.ToString() ?? "", Localizer.Get(FactionOrderKindKey(mine.PendingAdviceKind)),
                    tgtAdv?.Name?.ToString() ?? "", mine.PendingAdviceDay));
            }

            lines.Add("");
            lines.Add(Localizer.Get("politics_sta_members"));
            if (mine.MemberClanIds != null)
            {
                foreach (var id in mine.MemberClanIds)
                {
                    var c = Clan.All.FirstOrDefault(x => x != null && x.StringId == id);
                    if (c == null) continue;
                    bool isLeader = mine.LeaderClanId == id;
                    int gapMember = RoundtableEngine.StanceDistanceToFaction(mine, c);   // 个人立场 vs 本派主张
                    lines.Add("· " + c.Name + " · " + (isLeader
                        ? string.Format(Localizer.Get("politics_sta_member_row_leader"), c.Influence)
                        : string.Format(Localizer.Get("politics_sta_member_row"), c.Influence,
                            me != null ? c.GetRelationWithClan(me) : 0))
                        + Localizer.Pick($"，主张距离 {gapMember}", $", stance gap {gapMember}"));
                }
            }

            // **【离心】一览**（**2026-10-04 · 变更案《国策与派系异议》#10①** · 用户口径"认同一览"）：
            // 把"谁与本派主张离心"**点名**到人 —— 领袖据此看到隐患（**过半 ⇒ 定位会被迫回退**，日志/播报同步），
            // 成员据此看到自己在派内的位置。判据与引擎**同源**（`RoundtableEngine.DissentMembers`），不另写一套。
            var dissentMembers = RoundtableEngine.DissentMembers(mine, out int nonLeaderMembers);
            lines.Add("");
            lines.Add(dissentMembers.Count == 0
                ? Localizer.Pick("【离心】无 —— 派内成员与当前主张同心。",
                                 "[Dissent] none - all members align with the current stance.")
                : Localizer.Pick(
                    $"【离心】{dissentMembers.Count}/{nonLeaderMembers} 家与本派主张离心（距离 ≥{RoundtableEngine.FactionStanceDisagree}；过半 ⇒ 定位被迫回退）："
                    + string.Join("、", dissentMembers.Select(x => x.Name.ToString())),
                    $"[Dissent] {dissentMembers.Count}/{nonLeaderMembers} houses off-stance (gap >= {RoundtableEngine.FactionStanceDisagree}; majority rolls the stance back): "
                    + string.Join(", ", dissentMembers.Select(x => x.Name.ToString()))));

            // **罢免状态**（**2026-10-04 · 异议罢免领袖**）：门槛（人头 0.5 × 政体乘子）、同派冷却、以及"前领袖重选中"——
            // 领袖据此看到"离被罢免还有多远"，成员据此看到"够不够发起"。判据与引擎同源（`FactionRecallThresholdRatio` 等）。
            float recallNeed = RoundtableEngine.FactionRecallThresholdRatio(state);
            bool recallCooling = RoundtableEngine.CurrentDay - mine.LastRecallDay < RoundtableEngine.FactionRecallCooldownDays;
            string deposedNote = string.IsNullOrEmpty(mine.DeposedLeaderClanId)
                ? ""
                : Localizer.Pick($"｜前领袖 {RoundtableEngine.ClanNameById(mine.DeposedLeaderClanId)} 重选冷却中（{RoundtableEngine.FactionRecallReElectionCooldownDays} 天）",
                                 $" | deposed leader on re-election cooldown ({RoundtableEngine.FactionRecallReElectionCooldownDays}d)");
            lines.Add(Localizer.Pick(
                $"【罢免】门槛 ＞{recallNeed:P0}（离心 {dissentMembers.Count}/{nonLeaderMembers}）"
                + $"｜{(recallCooling ? $"同派冷却中（{RoundtableEngine.FactionRecallCooldownDays} 天）" : "可发起")}{deposedNote}",
                $"[Recall] bar >{recallNeed:P0} (dissent {dissentMembers.Count}/{nonLeaderMembers})" + deposedNote));

            lines.Add("");
            var others = (state.Factions ?? new List<ClanFaction>())
                .Where(f => f != null && f != mine).ToList();
            if (others.Count == 0)
            {
                lines.Add(Localizer.Get("politics_sta_no_others"));
            }
            else
            {
                lines.Add(Localizer.Get("politics_sta_attitudes"));
                foreach (var f in others)
                {
                    var lead = Clan.All.FirstOrDefault(x => x != null && x.StringId == f.LeaderClanId);
                    if (lead == null) continue;
                    lines.Add("· " + lead.Name + " · " + string.Format(Localizer.Get("politics_sta_attitude_row_s"),
                        FactionRelations.Distance(mine, f),
                        FactionRelations.AreHostile(mine, f) ? Localizer.Get("politics_sta_hostile")
                        : FactionRelations.AreClose(mine, f) ? Localizer.Get("politics_sta_close")
                        : Localizer.Get("politics_sta_neutral"),
                        RoundtableEngine.FactionStanceLabel(f)));
                }
            }
            return lines;
        }

        /// <summary>
        /// <summary>
    /// **他族私盟页**（**2026-10-07 用户**："其他家族的私盟状态加一个选项页面，套用私盟现状本家看板的办法，
    /// 专门列**本国内其他家族**的私盟状态"）。
    ///
    /// 与「本家看板」的分工：**本家看板**讲你自己名下的盟约（含容量读数与撕毁代价）；
    /// **本页**讲别人之间的盟约（人脉全貌：谁跟谁 / 哪一轨 / 剩几天 / 该轨给什么）。
    /// 这些行原先**直接铺在盟约页**（用户截图 ⇒ 太乱）⇒ 移入本页；**只读**，不做任何动作。
    /// ⚠️ 行格式与"本家看板"同源（`politics_row_pact*` 三键）——**一处改、两页同步**。
    /// </summary>
    private static void ShowOtherPacts(Kingdom kingdom)
    {
        var state = RoundtableEngine.GetOrCreateState(kingdom);
        var me = Clan.PlayerClan;
        string readOnly = Localizer.Get("politics_readonly_reason");
        var items = new List<M2ChoiceItem>();

        var others = RoundtableEngine.ActivePacts(state)
            .Where(p => p != null
                && (me == null || (p.ClanAId != me.StringId && p.ClanBId != me.StringId)))
            .ToList();

        foreach (var p in others)
        {
            string a = RoundtableEngine.ClanNameById(p.ClanAId);
            string b = RoundtableEngine.ClanNameById(p.ClanBId);
            items.Add(new M2ChoiceItem(
                "oth:" + p.ClanAId + "_" + p.ClanBId,
                string.Format(Localizer.Get("politics_row_pact"), a, b)
                    + Localizer.Pick($"｜{RoundtableEngine.PactKindName(p.Kind)}",
                                     $" | {RoundtableEngine.PactKindName(p.Kind)}"),
                string.Format(Localizer.Get("politics_row_pact_hint"), RoundtableEngine.PactRemainingDays(p)),
                false, readOnly,
                string.Format(Localizer.Get("politics_row_pact_detail"), a, b)
                    + "\n" + RoundtableEngine.PactKindEffectLine(kingdom, p.Kind)));
        }

        if (others.Count == 0)
            items.Add(new M2ChoiceItem("oth:none",
                Localizer.Pick("本国暂无他族私盟", "No pacts among other houses"),
                "",
                false, readOnly,
                Localizer.Pick("本国眼下只有你自己的盟约（或一份都没有）——等他家互相结交后再来看。",
                               "No pacts among other houses yet.")));

        M2ChoiceScreen.Request(new M2ChoiceRequest
        {
            // **2026-10-07 标题规范**：首段看入口，二段恒为「私盟」（本页就是私盟域），三段＝他族全貌。
            Title = $"{_top} · 私盟 · 他族全貌",
            HeadLine = Localizer.Pick(
                $"本国他族盟约 {others.Count} 份（你自己的不在此页；动作请回盟约页）",
                $"{others.Count} pact(s) among other houses."),
            Items = items,
            PrimaryLabel = Localizer.Get("politics_close"),
            LogTag = "[政治生态·他族私盟]",
            OnConfirm = ids => { },
            OnCancel = () => { },
        });
    }

    /// **私盟现状页**（**2026-10-05 用户**："少了个本家族的私盟看板……和派系一样整合一下搞个现状页面"）。
        /// 与「派系现状」同构：**只讲本家**的盟约 —— 对方 / 哪一轨 / 剩几天 / **该轨给什么**（读政体档案，联邦的
        /// 增强会自动出现在文案里）＋ **容量读数**（本家 N/上限、同类 N/上限 ⇒ "为什么签不了新的"一眼可查）。
        /// </summary>
        private static void ShowPactStatus(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var me = Clan.PlayerClan;
            var refClan = me ?? kingdom?.RulingClan;

            var mine = (me == null || state?.Pacts == null)
                ? new List<ClanPactRecord>()
                : RoundtableEngine.ActivePacts(state)
                    .Where(p => p != null && (p.ClanAId == me.StringId || p.ClanBId == me.StringId)).ToList();

            int cap = RoundtableEngine.PactCapOf(refClan);           // 普通 3／皇室 4（随政体）
            int kindCap = RoundtableEngine.PactKindCapOf(refClan);   // 基准 1／联邦 2

            string readOnly = Localizer.Get("politics_readonly_reason");
            var items = new List<M2ChoiceItem>();

            foreach (var p in mine)
            {
                var other = Clan.All.FirstOrDefault(x => x != null &&
                    x.StringId == (p.ClanAId == me.StringId ? p.ClanBId : p.ClanAId));
                string otherName = other?.Name?.ToString() ?? "?";
                string kindName = RoundtableEngine.PactKindName(p.Kind);
                items.Add(new M2ChoiceItem("pst:" + (other?.StringId ?? "?"),
                    Localizer.Pick($"{otherName}｜{kindName}｜剩 {RoundtableEngine.PactRemainingDays(p)} 天",
                                   $"{otherName} | {kindName} | {RoundtableEngine.PactRemainingDays(p)}d left"),
                    RoundtableEngine.PactKindEffectLine(kingdom, p.Kind),
                    false, readOnly,
                    Localizer.Pick(
                        $"撕毁：与 {otherName} 关系 −{RoundtableEngine.PactBreakRelationPenalty}、记**背盟污点**"
                        + $"（{RoundtableEngine.PactBreakCooldownDays} 天内不能再与它结）。",
                        $"Breaking costs relation and leaves a stain.")));
            }

            if (mine.Count == 0)
                items.Add(new M2ChoiceItem("pst:none",
                    Localizer.Pick("本家暂无盟约", "No pacts yet"),
                    Localizer.Pick($"容量 {cap} 份、同类 {kindCap} 份", $"cap {cap}, per kind {kindCap}"),
                    false, readOnly,
                    Localizer.Pick("与本国某家关系够好时，双方可缔结盟约；私盟分军事／经济／政治三轨，轨不同、给的东西不同。",
                                   "Three kinds of pacts: military, economic, political.")));

            // 容量读数（放在最后：先看内容、再看"还能签几份"）
            int milN = RoundtableEngine.PactKindCountOf(state, me, PactKinds.Military);
            int ecoN = RoundtableEngine.PactKindCountOf(state, me, PactKinds.Economic);
            int polN = RoundtableEngine.PactKindCountOf(state, me, PactKinds.Political);
            items.Add(new M2ChoiceItem("pst:cap",
                Localizer.Pick($"容量：{mine.Count}/{cap} 份（同类上限 {kindCap}）",
                               $"Capacity {mine.Count}/{cap} (per kind {kindCap})"),
                Localizer.Pick($"军事 {milN}／经济 {ecoN}／政治 {polN}", $"mil {milN} / eco {ecoN} / pol {polN}"),
                false, readOnly,
                Localizer.Pick("三类私盟同一把尺：每份 90 天左右到期、可续；联邦可同类签两份。",
                               "Three kinds, each lasting about 90 days and renewable.")));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                // **2026-10-07 标题规范**：首段看入口，二段恒为「私盟」，三段＝本家现状。
            Title = $"{_top} · 私盟 · 本家现状",
                HeadLine = Localizer.Pick(
                    $"本家盟约 {mine.Count} 份（上限 {cap}，同类 {kindCap}）｜三类各有各的实惠：军事看军团、经济看角逐、政治看议会。",
                    $"{mine.Count} pact(s) held (cap {cap}, per kind {kindCap})."),
                Items = items,
                PrimaryLabel = Localizer.Get("politics_close"),
                LogTag = "[政治生态·私盟]",
                OnConfirm = ids => { },
                OnCancel = () => { },
            });
        }

        /// <summary>
        /// 派系页 · **③ 派系现状**（2026-10-03 夜 二改）：菜单只留"**进全表**"与"**待裁决**"两行；
        /// 正文**不再塞进左下角小框**（用户："就放在左下角这一小块能不能看清楚嘛"）⇒ 点进去是**满铺报告页**。
        /// 待裁决：领袖且真有待裁决＝可点；领袖但无人提＝灰行写明"暂无"；非领袖＝整行不显示。
        /// </summary>
        private static void ShowFactionStatus(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var me = Clan.PlayerClan;
            var mine = RoundtableEngine.FactionOf(state, me);
            bool leader = me == kingdom.RulingClan || (mine != null && mine.LeaderClanId == me?.StringId);

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("sta:read", Localizer.Get("politics_rep_title"), Localizer.Get("politics_sta_read_hint"), true, null, Localizer.Get("politics_rep_hint")),
            };
            if (leader && mine != null)
            {
                if (!string.IsNullOrEmpty(mine.PendingAdviceFromClanId))
                {
                    var from = Clan.All.FirstOrDefault(x => x != null && x.StringId == mine.PendingAdviceFromClanId);
                    items.Add(new M2ChoiceItem("sta:advice", Localizer.Get("politics_sta_advice"),
                        string.Format(Localizer.Get("politics_sta_advice_hint"), from?.Name?.ToString() ?? ""),
                        true, null, Localizer.Get("politics_sta_advice_detail")));
                }
                else
                {
                    items.Add(new M2ChoiceItem("sta:none", Localizer.Get("politics_sta_advice"),
                        Localizer.Get("politics_sta_advice_none_new"), false, Localizer.Get("politics_sta_advice_none"),
                        Localizer.Get("politics_sta_advice_none_detail")));
                }
            }

            // ★ **退派抗议**（**2026-10-04 · 变更案《国策与派系异议》#10②** · 用户口径"三条全上"）：
            // 适用＝我是**成员而非领袖**、且与本派主张**离心**（距离 ≥ `FactionStanceDisagree`）。
            // 「悄悄等到距离 ≥4 自动退派」之外，给玩家一条**当面表态**的路（关系 −5、留痕、双方可见）。
            // 判据与执行入口**同源**（`PlayerFactionProtestBlockReason`）⇒ 界面放的，执行也放得过。
            string protestBlock = RoundtableEngine.PlayerFactionProtestBlockReason(state);
            if (protestBlock == null && mine != null && me != null)
            {
                int gapNow = RoundtableEngine.StanceDistanceToFaction(mine, me);
                items.Add(new M2ChoiceItem("sta:protest", Localizer.Pick("退派抗议", "Protest and leave"),
                    Localizer.Pick($"不认同本派主张（距离 {gapNow}）｜与领袖关系 −{RoundtableEngine.FactionProtestRelationPenalty}",
                                   $"Off-stance (gap {gapNow}); relation with leader -{RoundtableEngine.FactionProtestRelationPenalty}"),
                    true, null,
                    Localizer.Pick("当面表态：退出该派，明说\"我不认这套主张\"——比等距离到 4 自动退派更早、更明确。",
                                   "Leave openly: quit the faction to register dissent (earlier and louder than silent auto-exit).")));
            }
            else if (mine != null && mine.LeaderClanId != me?.StringId && protestBlock != null)
            {
                items.Add(new M2ChoiceItem("sta:protest", Localizer.Pick("退派抗议", "Protest and leave"),
                    Localizer.Pick("尚不可用", "Not available"), false, protestBlock, null));
            }

            // ★ **异议罢免领袖**（**2026-10-04** · 用户口径"人头过半即可罢免；被罢免者 90 天后可再当选"）：
            // 离心成员过半（× 政体乘子：联邦 0.8／共和 1.0／寡头 1.2／专制 1.5）⇒ 可**发起罢免**。
            // 与「退派抗议」的区别：**抗议＝自己走，罢免＝换人**（我留下、他下台）；且罢免是**多数决**，
            // 不走 `ConsentEngine`（不是跟领袖谈判）。判据与执行入口同源（`FactionRecallBlockReason`）。
            string recallBlock = RoundtableEngine.FactionRecallBlockReason(state);
            if (recallBlock == null && mine != null && me != null)
            {
                var dissentR = RoundtableEngine.DissentMembers(mine, out int nonLeaderR);
                float needR = RoundtableEngine.FactionRecallThresholdRatio(state);
                items.Add(new M2ChoiceItem("sta:recall", Localizer.Pick("发起罢免", "Call a recall"),
                    Localizer.Pick($"离心 {dissentR.Count}/{nonLeaderR}（门槛 ＞{needR:P0}）⇒ 改选领袖",
                                   $"Dissent {dissentR.Count}/{nonLeaderR} (bar >{needR:P0}) - replace the leader"),
                    true, null,
                    Localizer.Pick("多数决：离心成员过门槛即成立（不问领袖同不同意）。被罢免者 90 天内不参与重选，对继任者关系 −10。",
                                   "A majority decision: the leader is replaced; the deposed cannot stand again for 90 days.")));
            }
            else if (mine != null && mine.LeaderClanId != me?.StringId && recallBlock != null)
            {
                items.Add(new M2ChoiceItem("sta:recall", Localizer.Pick("发起罢免", "Call a recall"),
                    Localizer.Pick("尚不可用", "Not available"), false, recallBlock, null));
            }

            // **2026-10-07 标题规范**：`{一级} · 派系 · 现状`（三段；不再只用"派系现状"这个单层名）。
            ShowPicker($"{_top} · 派系 · 现状", Localizer.Get("politics_sta_head"), items, Localizer.Get("politics_sta_ok"), id =>
            {
                if (id == "sta:read") { ShowFactionReport(kingdom); return false; }   // 正文走**自绘文本页**（非选项）⇒ 本层正常收尾，文本页顶上来
                if (id == "sta:advice") { PickAdviceDecision(kingdom); return true; }
                if (id == "sta:protest")
                {
                    RoundtableEngine.PlayerLeaveFactionProtest(kingdom, state);
                    ShowFactionStatus(kingdom);   // 退派后重开本页：我不再是成员 ⇒ 该行自然消失
                    return false;
                }
                if (id == "sta:recall")
                {
                    RoundtableEngine.PlayerRecallFactionLeader(kingdom, state);
                    ShowFactionStatus(kingdom);   // 罢免后重开本页：领袖已换人 ⇒ 该行按新条件显隐
                    return false;
                }
                return false;
            });
        }

        /// <summary>
        /// **派系现状 · 纯文本页**（2026-10-03 夜 三改，**四改后再改**）：用户要"**独立文本，不要搞选项**" ⇒ 正文不再用选择器承载；
        /// 载体＝**自绘纯文本页** `M2TextScreen`（同壳自绘：正文满铺 ＋ 一个"关闭"按钮，**无选项、无分页、无选中态**）。
        /// ⚠️ 曾一度走原生 `InformationManager.ShowInquiry`（三改），被用户否掉 ⇒ 户口径："纯文本界面是最简单的界面，干嘛非得用原生界面？"
        /// </summary>
        private static void ShowFactionReport(Kingdom kingdom)
        {
            string body = string.Join("\n", FactionStatusLines(kingdom).ToArray());
            // **2026-10-03 夜 四改**：回**自绘**（用户："纯文本界面是最简单的界面，干嘛非得用原生界面？"）
            //   ⇒ 正文交 `M2TextScreen`（同壳自绘页：一个正文区 ＋ 一个关闭按钮，无选项、无分页、无选中态）。
            M2TextScreen.Request(Localizer.Get("politics_rep_title"), body, Localizer.Get("politics_rep_hint"));
        }

        /// <summary>命令种类键（1＝主动出击／2＝领土防御／3＝机动攻击；引擎侧编码）。</summary>
        private static string FactionOrderKindKey(int kind)
            => kind == 3 ? "politics_ord_k_raid" : kind == 2 ? "politics_ord_k_defend" : "politics_ord_k_attack";

        /// <summary>
        /// **训示链的对外入口**（**2026-10-06 用户口径**：训示要能从**议程菜单**点得到）。
        ///
        /// 为什么单开一个 public 包装、而不把 `PickDirectiveFaction` 直接改 public：
        /// 这条链的内部节奏（一级选派系 → 二级选训示 → 三级确认／收回）以后可能调整，
        /// 对外只需保证"**从哪个门进来**"稳定 —— 门是门、路是路。
        ///
        /// ⚠️ **口径并存（刻意，不是重复入口）**：家族会议（本类）里那条"政治生态 → 训示派系"**保留不动** ——
        /// 2026-09-28 你定过"私盟／派系属**家事**、整项只留家族会议"；而**训示**是君主对朝中派系的
        /// **公开过问（国是）**，故在**议程**里再给一个门，两处进的是**同一条链、同一份执行逻辑**。
        /// </summary>
        public static void OpenDirectiveChain(Kingdom kingdom) => PickDirectiveFaction(kingdom);

        private static void PickDirectiveFaction(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var factions = state.Factions ?? new List<ClanFaction>();
            var items = new List<M2ChoiceItem>();

            foreach (var faction in factions)
            {
                if (faction?.MemberClanIds == null) continue;
                string leaderName = RoundtableEngine.ClanNameById(faction.LeaderClanId);
                var active = RoundtableEngine.ActiveDirective(faction);

                items.Add(new M2ChoiceItem(
                    faction.LeaderClanId,
                    // **2026-10-07 用户**：标题带**三标签**（政治·军事·经济）—— 与「定位调整」页同一把尺
                    // （`AxisName` 就是那里用的同一个取值入口）。
                    string.Format(Localizer.Get("politics_row_faction"), leaderName,
                        AxisName(0, faction.StancePol), AxisName(1, faction.StanceMil), AxisName(2, faction.StanceEco)),
                    active == FactionDirective.None
                        ? Localizer.Get("politics_directive_hint_none")
                        : string.Format(Localizer.Get("politics_directive_hint_active"),
                            RoundtableEngine.DirectiveName(active),
                            RoundtableEngine.DirectiveRemainingDays(faction)),
                    true, null,
                    string.Format(Localizer.Get("politics_row_faction_detail"),
                        leaderName, RoundtableEngine.FactionMembersLine(faction))));
            }

            ShowPicker(
                Localizer.Get("politics_pick_directive_title"),
                string.Format(Localizer.Get("politics_pick_directive_desc"),
                    RoundtableEngine.DirectiveObeyRelation),
                items,
                Localizer.Get("politics_next"),
                id =>
                {
                    var faction = factions.FirstOrDefault(f => f != null && f.LeaderClanId == id);
                    if (faction == null)
                    {
                        RoundtableDiagnostics.Notify(Localizer.Get("politics_target_gone"));
                        return false;
                    }
                    PickDirectiveKind(kingdom, faction);
                    return true;   // 交接到三级，本层不复位
                });
        }

        /// <summary>
        /// 三级 · 选定方针。
        /// 训示是「建议」不是「命令」——首领可能婉拒，多这一级正为把这句话说清楚。
        /// </summary>
        private static void PickDirectiveKind(Kingdom kingdom, ClanFaction faction)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            string leaderName = RoundtableEngine.ClanNameById(faction.LeaderClanId);
            var current = RoundtableEngine.ActiveDirective(faction);

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(
                    ((int)FactionDirective.Aggressive).ToString(),
                    Localizer.Get("politics_directive_aggressive"),
                    Localizer.Get("politics_directive_aggressive_hint"),
                    true, null,
                    Localizer.Get("politics_directive_aggressive_detail")),
                new M2ChoiceItem(
                    ((int)FactionDirective.Defensive).ToString(),
                    Localizer.Get("politics_directive_defensive"),
                    Localizer.Get("politics_directive_defensive_hint"),
                    true, null,
                    Localizer.Get("politics_directive_defensive_detail")),
            };

            if (current != FactionDirective.None)
            {
                items.Add(new M2ChoiceItem("revoke",
                    Localizer.Get("politics_directive_revoke"),
                    string.Format(Localizer.Get("politics_directive_revoke_hint"),
                        RoundtableEngine.DirectiveName(current)),
                    true, null,
                    Localizer.Get("politics_directive_revoke_detail")));
            }

            ShowPicker(
                string.Format(Localizer.Get("politics_pick_directive_kind_title"), leaderName),
                string.Format(Localizer.Get("politics_pick_directive_kind_desc"),
                    leaderName, RoundtableEngine.DirectiveObeyRelation,
                    RoundtableEngine.DirectiveDurationDays),
                items,
                Localizer.Get("politics_next"),
                id =>
                {
                    if (id == "revoke")
                    {
                        RoundtableEngine.PlayerRevokeDirective(kingdom, state, faction);
                        return false;
                    }
                    if (int.TryParse(id, out int kind))
                    {
                        if (_adviceMode) { _adviceMode = false; RoundtableEngine.PlayerProposeAdvice(kingdom, state, faction, (FactionDirective)kind); }
            else RoundtableEngine.PlayerIssueDirective(kingdom, state, faction, (FactionDirective)kind);
                    }
                    return false;
                });
        }

        /// <summary>二级 · 缔结私盟：列出本国各家族，能结的亮、不能结的置灰并写明原因。</summary>
        /// <summary>
        /// **三类私盟 · ① 选类别**（2026-10-03 用户口径：军事／经济／政治**分开、不混为一谈**；恒三选项）。
        /// 选定后写入 `RoundtableEngine.PendingPactKind` ⇒ 缔结时按该类别记账（每家限 1 份）。
        ///
        /// **2026-10-05**：说明文字改走**单一数据源** `RoundtableEngine.PactKindEffectLine`（＋期限同源）
        /// —— 原先三行静态小字（如"军团影响力 ×0.5"）在**联邦**（档案 `PactArmyCostFactor = 0`）是**错的**，
        /// 且从不写期限。现在数值随政体档案自动变，界面与引擎不再两套话。
        /// </summary>
        private static void PickPactKind(Kingdom kingdom)
        {
            int days = RoundtableEngine.ProactivePactDurationDays;
            var items = new List<M2ChoiceItem>
            {
                KindItem(kingdom, PactKinds.Military,  "pact_kind_military",  "pact_kind_military_hint",  days),
                KindItem(kingdom, PactKinds.Economic,  "pact_kind_economic",  "pact_kind_economic_hint",  days),
                KindItem(kingdom, PactKinds.Political, "pact_kind_political", "pact_kind_political_hint", days),
            };
            ShowPicker(Localizer.Get("politics_act_pact"), Localizer.Get("pact_pick_kind_head"), items, Localizer.Get("pact_pick_kind_ok"), id =>
            {
                int kind = PactKinds.Military;
                if (id == "kind:" + PactKinds.Economic) kind = PactKinds.Economic;
                else if (id == "kind:" + PactKinds.Political) kind = PactKinds.Political;
                RoundtableEngine.PendingPactKind = kind;
                PickPactTargetOfKind(kingdom, kind);
                return true;
            });
        }

        /// <summary>选轨页的一行：副题＝类别简介（既有键）＋**期限**；详注＝**该轨给什么**（读政体档案，单一数据源）。</summary>
        private static M2ChoiceItem KindItem(Kingdom kingdom, int kind, string nameKey, string hintKey, int days)
            => new M2ChoiceItem("kind:" + kind, Localizer.Get(nameKey),
                Localizer.Pick($"{Localizer.Get(hintKey)}｜期限 {days} 天",
                               $"{Localizer.Get(hintKey)} | {days} days"),
                true, null,
                RoundtableEngine.PactKindEffectLine(kingdom, kind));

        private static void PickPactTargetOfKind(Kingdom kingdom, int kind)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var playerClan = Clan.PlayerClan;
            var items = new List<M2ChoiceItem>();

            foreach (var c in kingdom.Clans)
            {
                if (c == null || c == playerClan) continue;
                string block = RoundtableEngine.PlayerPactBlockReason(kingdom, state, c);
                items.Add(new M2ChoiceItem(
                    c.StringId,
                    c.Name.ToString(),
                    string.Format(Localizer.Get("politics_rel_hint"), playerClan.GetRelationWithClan(c)),
                    block == null, block,
                    string.Format(Localizer.Get("politics_pact_target_detail"),
                        c.Name, playerClan.GetRelationWithClan(c),
                        RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost)));
            }

            ShowTargetPicker(kingdom,
                Localizer.Get("politics_pick_pact_title"),
                string.Format(Localizer.Get("politics_pick_pact_desc"),
                    RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost,
                    RoundtableEngine.PlayerPactMinRelation)
                    // **2026-10-05**：选人页也写明"这一轨给什么 ＋ 期限"（同一数据源，选完类别不会就看不见）
                    + "\n" + Localizer.Pick($"{RoundtableEngine.PactKindName(kind)}｜期限 {RoundtableEngine.ProactivePactDurationDays} 天：",
                                            $"{RoundtableEngine.PactKindName(kind)} | {RoundtableEngine.ProactivePactDurationDays} days: ")
                    + RoundtableEngine.PactKindEffectLine(kingdom, kind),
                items,
                string.Format(Localizer.Get("politics_confirm_pact"),
                    RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost),
                clan => RoundtableEngine.PlayerForgePact(kingdom, clan));
        }

        /// <summary>二级 · 组建派系：与某家结为新派，或入伙它所在的派。</summary>
        private static void PickFactionTarget(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var playerClan = Clan.PlayerClan;
            var items = new List<M2ChoiceItem>();

            foreach (var c in kingdom.Clans)
            {
                if (c == null || c == playerClan) continue;
                string block = RoundtableEngine.PlayerFactionBlockReason(kingdom, state, c);
                bool inFaction = RoundtableEngine.HasFaction(state, c);
                items.Add(new M2ChoiceItem(
                    c.StringId,
                    c.Name.ToString(),
                    inFaction ? Localizer.Get("politics_faction_hint_join")
                              : Localizer.Get("politics_faction_hint_new"),
                    block == null, block,
                    string.Format(Localizer.Get("politics_faction_target_detail"),
                        c.Name, playerClan.GetRelationWithClan(c),
                        RoundtableEngine.PlayerFactionRelation)));
            }

            ShowTargetPicker(kingdom,
                Localizer.Get("politics_pick_faction_title"),
                Localizer.Get("politics_pick_faction_desc"),
                items,
                Localizer.Get("politics_confirm_faction"),
                clan => RoundtableEngine.PlayerForgeFaction(kingdom, clan));
        }

        /// <summary>
        /// 派系控制 · **① 扩大 ⇒ 吸收新家族**（**2026-10-03 夜 二改 · 用户**："为什么我扩大派系的界面点进去以后复用的是结成派系的页面？
        /// 这里不是应该是一个吸收新家族加入派系的页面吗？"）。
        ///
        /// **为什么不复用"与谁结派"**：那一页的语义是"**双方都在局外** ⇒ 结为新派 / 对方在派中 ⇒ **我入伙**"，
        /// 而且它把"我已入派"整体判为禁行（"你已在某个派系之中，先退出再说"）—— 吸收恰恰**要在这时**进行，
        /// 于是旧路径点进"扩大"只会看到一屏全灰 ✗（截图即此）。
        ///
        /// 本页只列**未在任何派系**的本国贵族家族（已在派中的不在此列 —— 那是"结派/入伙"的事），逐家给"可吸收 / 不可吸收（具名理由）"；
        /// 选定即吸收（引擎 `AbsorbIntoFaction`），结果走**左下角通知**（与命令反馈同口径，不另开页面）。
        /// </summary>
        private static void PickAbsorbTarget(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var mine = RoundtableEngine.FactionOf(state, Clan.PlayerClan);
            if (mine == null) { Reset(); return; }

            var items = new List<M2ChoiceItem>();
            foreach (var c in kingdom.Clans)
            {
                if (c == null || c == Clan.PlayerClan) continue;
                if (RoundtableEngine.HasFaction(state, c)) continue;   // 已在派中 ⇒ 不进本页
                string block = RoundtableEngine.AbsorbBlockReason(kingdom, state, mine, c);
                items.Add(new M2ChoiceItem("ab:" + c.StringId,
                    c.Name.ToString(),
                    block ?? Localizer.Get("politics_absorb_row_ok"),
                    block == null, block,
                    Localizer.Get("politics_absorb_row_detail")));
            }

            if (items.Count == 0)
            {
                RoundtableDiagnostics.LogError("[政治生态] 扩大：本国已无「无派」贵族家族可吸收");
                RoundtableDiagnostics.Notify(Localizer.Get("politics_absorb_none"));
                Reset();
                return;
            }

            ShowPicker(Localizer.Get("politics_absorb_title"), Localizer.Get("politics_absorb_head"), items,
                Localizer.Get("politics_absorb_ok"), id =>
                {
                    var clan = Clan.All.FirstOrDefault(c => c != null && c.StringId == id.Substring(3));
                    if (clan != null) RoundtableEngine.AbsorbIntoFaction(kingdom, state, mine, clan);
                    return false;   // 吸收即收工：本层正常收尾，结果看左下角通知
                });
        }

        /// <summary>二级 · 解除盟约：只列**你自己**名下的盟约——解别人之间的盟无从谈起。</summary>
        private static void PickBreakPact(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var playerClan = Clan.PlayerClan;
            var items = new List<M2ChoiceItem>();

            foreach (var p in RoundtableEngine.ActivePacts(state))
            {
                bool aIsMe = p.ClanAId == playerClan.StringId;
                if (!aIsMe && p.ClanBId != playerClan.StringId) continue;   // 只列自己的
                var other = Clan.All.FirstOrDefault(c => c.StringId == (aIsMe ? p.ClanBId : p.ClanAId));
                if (other == null) continue;

                items.Add(new M2ChoiceItem(
                    other.StringId,
                    other.Name.ToString(),
                    string.Format(Localizer.Get("politics_break_hint"),
                        RoundtableEngine.PactRemainingDays(p), playerClan.GetRelationWithClan(other)),
                    true, null,
                    string.Format(Localizer.Get("politics_break_detail"), other.Name)));
            }

            // 一级已按 myPacts.Count > 0 置过灰，正常不会走到空列表；
            // 但状态可能在这一帧之间变化（如盟约刚好到期），故仍给一条说明而不是开一张空屏。
            if (items.Count == 0)
            {
                items.Add(new M2ChoiceItem("none",
                    Localizer.Get("politics_act_break_none"), "", false,
                    Localizer.Get("politics_act_break_none"), null));
            }

            ShowTargetPicker(kingdom,
                Localizer.Get("politics_pick_break_title"),
                Localizer.Get("politics_pick_break_desc"),
                items,
                Localizer.Get("politics_confirm_break"),
                clan => RoundtableEngine.PlayerBreakPact(kingdom, clan));
        }

        /// <summary>
        /// 二级界面的共用外壳：选一个家族 → 执行一个动作。
        /// 三个动作（结盟 / 结派 / 解盟）的差异全在 <paramref name="act"/> 与文案上，
        /// 界面骨架完全一致——复用而非各写一屏。
        ///
        /// 为什么二级不设"再确认一次"：代价已在会议头写明、主按钮文案也带上了数额，
        /// 再插一级等于把两步变三步（对比 GovernmentUI 之所以要第三级，是因为
        /// "改制引发不忠震荡"的后果重得多，值得再拦一次）。
        /// </summary>
        private static void ShowTargetPicker(Kingdom kingdom, string title, string headLine,
            List<M2ChoiceItem> items, string primaryLabel, Func<Clan, bool> act)
        {
            ShowPicker(title, headLine, items, primaryLabel, id =>
            {
                var clan = Clan.All.FirstOrDefault(c => c.StringId == id);
                if (clan == null)
                {
                    RoundtableDiagnostics.LogError($"[政治生态] 找不到家族 {id}（可能已覆灭）");
                    RoundtableDiagnostics.Notify(Localizer.Get("politics_target_gone"));
                    return false;
                }
                return act(clan);
            });
        }

        /// <summary>
        /// 二/三级共用的选择壳。
        /// <paramref name="onPick"/> 返回 true 表示"已交接到下一层，本层**不复位**"——
        /// 训示流程要走三级（选派系 → 选方针），故这个壳得允许不复位。
        /// </summary>
        private static void ShowPicker(string title, string headLine,
            List<M2ChoiceItem> items, string primaryLabel, Func<string, bool> onPick)
        {
            // 空列表必须在这里拦掉：M2ChoiceScreen.Request 会**拒绝**没有选项的请求，
            // 而此刻 _showing 仍为 true、_pending 仍在——若不复位，这个入口就再也打不开了。
            if (items.Count == 0)
            {
                RoundtableDiagnostics.LogError($"[政治生态] 「{title}」无可选项，界面未开");
                RoundtableDiagnostics.Notify(Localizer.Get("politics_none_available"));
                Reset();
                return;
            }

            Action<List<string>> onConfirm = ids =>
            {
                try
                {
                    if (onPick(ids[0])) return;   // 交接到下一层，本层不复位
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[政治生态] 执行异常：{ex.GetType().Name}: {ex.Message}");
                }
                Reset();
            };

            // **P2-14（2026-10-01 交叉审核）**：进二级/三级时**刷新兜底复位的计时基准** ——
            // 本方法不经过 `ProcessPending` 的写点，不刷新的话：玩家在一级停留超过 `ShownGraceMs` 后
            // 每次进二级都会误判"本次请求没成屏"、把状态机静默复位并打一条**误导性** `LogError`。
            _showingSinceMs = Environment.TickCount;

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = title,
                HeadLine = headLine,
                SubLine = Localizer.Get("ui_choice_hint_line"),
                FootNote = Localizer.Get("ui_choice_footnote"),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = primaryLabel,
                CancelLabel = Localizer.Get("politics_close"),
                LogTag = "[政治生态]",
                OnConfirm = onConfirm,
                OnCancel = Reset,
            });
            return;
        }
    }
}
