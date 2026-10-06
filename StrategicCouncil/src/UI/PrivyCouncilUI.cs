using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 御前会议 · 议事单（2026-09-10 立；**2026-09-12 全套 UI 重建：改为自绘界面**）。
    ///
    /// 定位：御前会议是**玩家过问国是的统一入口**——玩家召集会议后先出这张单子，
    /// 由玩家挑"本次要议什么事"，再进入对应功能。
    ///
    /// 为什么不在对话菜单里分列多个对话项：
    ///   1. 御前会议是"开会「，议题是」议什么"，二者不该混为一谈；
    ///   2. MOD 能影响的事项都该可议，若每加一项功能就多一条对话项，
    ///      对话菜单会越长越乱，且玩家要猜该用哪一条。
    /// 故对话只负责"开会"（见 RoundtableSubModule.RegisterConversationLines），
    /// 议题集中在此处，日后新增可议事项只需在 BuildAgenda 加一项、在 Route 给出去处。
    ///
    /// ⚠ 本轮（UI 重建）改了什么：展示层由原生 `MultiSelectionInquiryData` 换成
    /// <see cref="M2ChoiceScreen"/>（通用选择界面）。**议题数据、路由逻辑一字未改**，
    /// 只是「装进 InquiryElement」变成"装进 M2ChoiceItem"——这正是自绘化的正确姿势：
    /// 动的是展示层，不动业务。
    /// 原生路径**保留**作兜底（MCM「新版自绘界面」关掉即回退），与 `UiPort` 双实现口径一致。
    /// </summary>
    public static class PrivyCouncilUI
    {
        private static Kingdom _pending;
        private static bool _showing;

        // ── **一级四项的"选择 ID"**（**2026-10-06 批 1c 常量化**）─────────────────────────────
        // 这些 ID 只在 `M2ChoiceScreen` 的 `ids[0]` 回传里用，**不落盘、不进日志**；
        // 但**首参（下方各处 `M2ChoiceItem`）与 `Route` 的 `case` 标签必须逐字一致** ——
        // 写错＝点了没反应，且**不报错、不留痕迹**（所以值得常量化：两处从此同源）。
        // ⚠️ **同名多义登记**：`IdPardon = "pardon"` 与**存档键** `GraceKinds.Pardon` 同值**不同域**
        //    （界面 ID 改了只影响触发；存档键改了老档读回错位）；`IdSeize` 与恩典**组前缀** `GraceKinds.SeizeGroup` 同理。
        //    ⇒ **刻意不共用同一个常量**，别"顺手统一"。
        private const string IdPardon = "pardon";
        private const string IdGrace = "grace";
        private const string IdSeize = "seize";
        private const string IdAgenda = "agenda";

        /// <summary>
        /// **议程二级的"训示派系"**（**2026-10-06 用户口径**）：与 `Route` 的 `case IdDirective` **同源**。
        /// 它进的是**政治生态里那条现成的训示链**（`PoliticalEcologyUI.OpenDirectiveChain`）——
        /// 训示的执行逻辑（`PlayerIssueDirective`）与关系门槛／90 日有效期一处都没改，只是**多开一个门**。
        /// ⚠️ 议程二级其余 ID（`strategy`／`fief`／`defense`／`expedite`／`government`／`politics`／`motion`／`m2ui`）
        ///    仍是裸字符串 —— 与本常量的口径**并存**，统一登记留后续批次（本轮只保证新 ID 不再裸写）。
        /// </summary>
        private const string IdDirective = "directive";

        // ── **议程二级的其余 ID**（**2026-10-07 批 1c**）──────────────────────────────────────
        // 与 `Route` 的 `case` 标签**同源**：此前 items 与 case **各写一遍裸字符串**，
        // 改一处漏一处＝"点了没反应，且不报错、不留痕"（本文件类注释里点名的坑）。
        // ⚠️ 这些 ID **不落盘**（纯界面回传值）；与**存档键**（如 `GraceKinds.Pardon`）**同值不同域**，
        //    故**刻意不共用常量**（共用会把两个域绑死，将来改一边会静默带动另一边）。
        private const string IdStrategy = "strategy";
        private const string IdFief = "fief";
        private const string IdDefense = "defense";
        private const string IdExpedite = "expedite";
        private const string IdGovernment = "government";
        private const string IdPolitics = "politics";
        private const string IdMotion = "motion";
        private const string IdM2Ui = "m2ui";

        /// <summary>由引擎（ProcessPendingManualCouncil）调用：登记一次御前会议，下一帧出示议事单。</summary>
        public static void Request(Kingdom kingdom)
        {
            _pending = kingdom;
        }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;

            var kingdom = _pending;
            _showing = true;
            try
            {
                ShowAgenda(kingdom);
            }
            catch (Exception ex)
            {
                // 弹窗构造/展示抛异常时必须复位，否则御前会议入口会被永久卡住
                RoundtableDiagnostics.LogError($"[御前会议] 议事单异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset()
        {
            _showing = false;
            _pending = null;
        }

        /// <summary>
        /// **一级界面（2026-10-03 用户口径）**：君主身份下**恒为四项** —— **赦免 ／ 恩典 ／ 褫夺 ／ 议程**。
        /// 前三项各自走 **L1-L2-L3**（选中它 ＝ L1 ⇒ L2 选对象 ⇒ L3 选方式 ⇒ 执行）；
        /// **既有全部议程项收进「议程」**（二级，见 <see cref="ShowAgendaList"/>）。
        /// 非君主（封臣）没有赦/赏/夺之权（案一 §四"君主之惠"）⇒ 直接进议事单，**与旧版逐字一致**（零回归）。
        /// </summary>
        private static void ShowAgenda(Kingdom kingdom)
        {
            if (!RoundtableEngine.IsPlayerRuler(kingdom) || !GraceEngine.Enabled)
            {
                ShowAgendaList(kingdom);
                return;
            }

            // ── **本界面的"选择 ID"**（`M2ChoiceScreen` 的 `ids[0]` 回传用，**不落盘**）──
            // 一级四项＝`pardon` / `grace` / `seize` / `agenda`：下方各 `M2ChoiceItem` 的**首参**必须与
            // `Route` 里的 `case` 标签**逐字一致**（写错＝点了没反应，且不报错、不留痕迹）。
            // ⚠️ **同名多义登记（2026-10-06 批 1b 尾项）**：`pardon` 与**存档键** `GraceKinds.Pardon`
            //    同值不同域：这边是界面回传 ID（改了只影响触发），那边是**落盘/判据键**（改了老档读回错位）。
            //    `seize` 与恩典**组前缀** `GraceKinds.SeizeGroup` 同理。⇒ **刻意不共用常量**，别"顺手统一"。
            // **2026-10-06 批 1c**：四个 ID 已在**类顶常量化**（`IdPardon` / `IdGrace` / `IdSeize` / `IdAgenda`）
            // ⇒ 首参（下方各处）与 `Route` 的 `case` 标签**从此同源**，不会"改一处漏一处"。
            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(IdPardon,
                    Localizer.Pick("赦免", "Pardon"),
                    Localizer.Pick("宽赦封臣", "Pardon a vassal"),
                    true, null,
                    Localizer.Pick("以威赦罪（平）：先选对象，再定案 —— 影响力 150 ＋ 2000×不忠值。",
                                   "Pardon: pick a house, then confirm.")),

                new M2ChoiceItem(IdGrace,
                    Localizer.Pick("恩典", "Royal Grace"),
                    Localizer.Pick("赏赐封臣", "Reward a vassal"),
                    true, null,
                    Localizer.Pick("赐（钱／地／物）与婚（嫁女／撮合）都是君主私事、不必过会；三行各走三步，选中即执行。",
                                   "Gifts and marriage belong to the ruler alone; three rows, three steps each.")),

                new M2ChoiceItem(IdSeize,
                    Localizer.Pick("褫夺", "Seize"),
                    Localizer.Pick("惩处封臣", "Punish a vassal"),
                    true, null,
                    Localizer.Pick("罚（夺）：罚要立得住、罚必留痕，被夺者会记恨 —— 不忠不够者置灰并写明原因。",
                                   "Seize: punishment must be justified; greyed rows explain why.")),

                new M2ChoiceItem(IdAgenda,
                    Localizer.Pick("议程", "Agenda"),
                    Localizer.Pick("其余国是",
                                   "Strategy / fiefs / defence / expedite / government / motions / marriage / politics"),
                    true, null,
                    Localizer.Pick("既有全部议程项（原来的一级列表）整体下移到这里，一字未改。",
                                   "All previous agenda items, moved here unchanged.")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("privy_agenda_title"),
                HeadLine = Localizer.Pick("君主之权：赦／赏／夺，其余入「议程」。",
                                          "Ruler's own: pardon / reward / seize; everything else sits under Agenda."),
                SubLine = Localizer.Get("privy_agenda_hint_line"),
                FootNote = Localizer.Pick("三项各走三步（选对象 → 选方式 ⇒ 执行）；ESC ＝ 不办。",
                                          "Each takes three steps (house -> way -> applies); ESC = do nothing."),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("privy_agenda_confirm"),
                CancelLabel = Localizer.Get("privy_agenda_cancel"),
                LogTag = "[御前会议]",
                OnConfirm = ids =>
                {
                    Reset();
                    if (ids != null && ids.Count > 0) Route(kingdom, ids[0]);
                },
                OnCancel = Reset,
            });
        }

        /// <summary>**二级「议程」＝既有全部议程项**（原一级列表整体下移；条目文案与 <see cref="Route"/> 分支一字未改）。</summary>
        private static void ShowAgendaList(Kingdom kingdom)
        {
            var items = BuildAgenda(kingdom);
            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                // **2026-10-07 标题规范**（用户："两段式或三段式 —— 首段＝御前会议（国是）／家族会议（家事），
                // 二段＝二级类型，三段＝具体内容"）。
                Title = Localizer.Pick("御前会议 · 议程 · 选一项", "Privy Council - agenda"),
                HeadLine = Localizer.Get("privy_agenda_desc_full"),
                SubLine = Localizer.Get("privy_agenda_hint_line"),
                FootNote = Localizer.Get("privy_agenda_footnote"),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("privy_agenda_confirm"),
                CancelLabel = Localizer.Get("privy_agenda_cancel"),
                LogTag = "[御前会议]",
                OnConfirm = ids =>
                {
                    Reset();
                    if (ids != null && ids.Count > 0) Route(kingdom, ids[0]);
                },
                OnCancel = Reset,
            });
        }
        /// <summary>
        /// 议事单：MOD 能影响、且适合由玩家在御前会议上提出的事项都列在这里。
        /// 现有五项——战略决议、城池分配（按身份分档）、协防、催办分封、议政体（后三项仅君主）；
        /// 日后新增可议事项在本方法追加一项、并在 <see cref="Route"/> 给出去处即可。
        ///
        /// 字段口径（自绘界面用）：`Title` 行主标题 / `Hint` 行右列短提示 /
        /// `Detail` 选中后进详情带的长说明（原生路径只用到 Title 与 Detail）。
        /// </summary>
        private static List<M2ChoiceItem> BuildAgenda(Kingdom kingdom)
        {
            bool playerRuler = RoundtableEngine.IsPlayerRuler(kingdom);
            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(IdStrategy, Localizer.Pick("重议国是", "Strategy"),
                    "", true, null,
                    Localizer.Get("privy_agenda_strategy_detail")),

                // 城池分配：君主是"处置「，封臣是」申领"——同一个议题，两种身份两种说法
                new M2ChoiceItem(IdFief,
                    playerRuler ? Localizer.Pick("分配领地", "Assign fiefs")
                                : Localizer.Pick("申领领地", "Claim a fief"),
                    "",
                    true, null,
                    playerRuler
                        ? Localizer.Get("privy_agenda_fief_ruler_detail")
                        : Localizer.Get("privy_agenda_fief_vassal_detail", FiefCouncilUI.ClaimInfluenceCost)),
            };

            // 以下三项只有统治者家族（君主）可议——都要动用国力，封臣无权发起
            if (playerRuler)
            {
                items.Add(new M2ChoiceItem(IdDefense, Localizer.Pick("议协防", "Defence"),
                    "", true, null,
                    Localizer.Get("privy_agenda_defense_detail")));

                items.Add(new M2ChoiceItem(IdExpedite, Localizer.Pick("催办分封", "Expedite"),
                    "", true, null,
                    Localizer.Get("privy_agenda_expedite_detail")));

                // 政体改革（2026-09-11 政体更新）：只有君主能改制度——
                // 封臣的提案权本就是制度给的，谈不上改制度。
                var gov = RoundtableEngine.GetGovernment(kingdom);
                items.Add(new M2ChoiceItem(IdGovernment, Localizer.Pick("议政体", "Government"),
                    "",
                    true, null,
                    string.Format(Localizer.Get("privy_agenda_gov_detail"),
                        Localizer.Pick(gov.Name, gov.NameEn),
                        Localizer.Pick(gov.Summary, gov.SummaryEn),
                        GovernmentUI.ReformInfluenceCost,
                        GovernmentUI.ReformGoldCost)));

                        // ── **训示派系**（**2026-10-06 用户口径**：训示要能从议程菜单点得到）────────────────────
                        // **为什么它属"国是"而不属"家事"**：训示是君主对**朝中派系**的**公开过问**
                        // （令其一派「主动出击」或「固守本土」，落到具体部队身上）——
                        // 与"私盟／结派／解盟"（桌下的家事，2026-09-28 起整项留在家族会议）分属两个域。
                        // ⚠️ **刻意两处并存**：家族会议里那条入口**保留不动**（那份口径没被推翻），
                        //    这里只是**多开一个门**；两个门进的是**同一条链**（`PoliticalEcologyUI.OpenDirectiveChain`）。
                        // ⚠️ **不限政体**：置灰依据取引擎同名方法（与二级逐行判据**同源**：君主 或 派系领袖 ＋ 本国至少有派系），
                        //    其中**没有任何政体条件** ⇒ 各政体一律可用（用户口径："所有的政体都要有"）。
                        var directiveState = RoundtableEngine.GetOrCreateState(kingdom);
                        string directiveGate = RoundtableEngine.PlayerDirectiveActionBlockReason(kingdom, directiveState);
                        items.Add(new M2ChoiceItem(IdDirective,
                        Localizer.Get("politics_act_directive"),
                        // **2026-10-07 用户**：右列"本国 N 个派系"删掉（议程项不带读数；明细进界面再说）。
                    "",
                        directiveGate == null, directiveGate,
                        string.Format(Localizer.Get("politics_act_directive_detail"),
                        RoundtableEngine.DirectiveObeyRelation, RoundtableEngine.DirectiveDurationDays)));


            }

            // 政治生态（2026-09-13）：**不限君主**——封臣同样身在朝中、同样要经营人脉；
            // 而此前的私盟与派系对玩家完全不可见（只在详细日志里留痕），却实实在在影响投票背书与角逐让位。
            // "看「与」做"都收在这一项里（看：全貌列表；做：结盟 / 结派 / 解盟）。
            //
            // ⚠️ 2026-09-28 **转正（统一）**：私盟 / 派系是**桌下的事**、属**家事** ⇒ 整项**只留在家族会议**
            //   （入口只换，`PoliticalEcologyUI` 一字不改）。此前这里还留着一条"关态旧路"
            //   （把政治议程放回御前会议），随立族总开关转正**一并删除** ⇒ 同一件事只剩一个入口。
            if (playerRuler)
            {
                // ⚠️ 2026-09-21（P3a · 《两级会议体系》§3.5 **第二级**）：**待批立族动议**。
                // 两级链的第二级就在这里——家族会议（家事）产出动议，**君主**在此批准 / 否决。
                // 三条显示条件缺一不可：
                //   · **开态**（关态零新增，口径 8）；
                //   · **仅君主**——审批权在君主手上（封臣是申请方，其动议送 AI 君主，见 §3.5 按身份分场合）；
                //   · **确有待批动议**——常态不给议事单加项（§八 风险 3：「第二次会只在有动议时出现」）。
                var pending = ClanMotionRegistry.PendingFor(kingdom);
                if (pending.Count > 0)
                {
                    items.Add(new M2ChoiceItem(IdMotion,
                        Localizer.Get("privy_agenda_motion"),
                        "",
                        true, null,
                        Localizer.Get("privy_agenda_motion_detail", pending.Count)));
                }
            }

            return items;
        }

        /// <summary>按所选议题跳到对应功能。</summary>
        private static void Route(Kingdom kingdom, string agenda)
        {
            switch (agenda)
            {
                case IdStrategy:
                    // 复用圆桌会议全套 UI，仅会议名显示为「御前会议」
                    RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.Manual, true, true);
                    return;

                case IdM2Ui:
                    // 2026-09-12 已删除入口：自绘决议选择已**正式接入** RoundtableUI.ShowCouncil，
                    // 走「重议国是」（上面 case "strategy"）即可，原先的临时项与这条分支一并移除。
                    RoundtableDiagnostics.LogError("[御前会议] 收到已下线的议程 m2ui（自绘决议选择已正式接入，请走「重议国是」）");
                    return;

                case IdMotion:
                    // 待批立族动议（2026-09-21 · P3a · 两级链的**第二级**）：三级递进——
                    // 选动议 → 批准 / 否决 → （批准时）指定封地。
                    ClanMotionUI.Request(kingdom);
                    return;

                case IdFief:
                    FiefCouncilUI.Request(kingdom);   // 两级问询：先选城，再选处置/申领
                    return;

                case IdDefense:
                    DefenseCouncilUI.Request(kingdom);   // 君主主动调拨守备
                    return;


                 // **三项恩典（2026-10-03 用户口径）**：一级四项里的赦/恩/夺，各自 L1-L2-L3。
                 // **2026-10-06 批 1c**：改用类顶常量（与下方各项的 `M2ChoiceItem` 首参**同源**）。
                 case IdPardon:
                     GraceUI.ShowPardon(kingdom);
                     return;

                 case IdGrace:
                     GraceUI.ShowReward(kingdom);
                     return;

                 case IdSeize:
                     GraceUI.ShowSeize(kingdom);
                     return;

                 case IdAgenda:
                     ShowAgendaList(kingdom);
                     return;


                case IdExpedite:
                    FiefExpediteUI.Request(kingdom);    // 立刻推进某城的归属
                    return;

                // **训示派系**（**2026-10-06 用户口径**）：进的是政治生态里**那条现成的训示链**
            // （选派系 → 选训示 → 确认／收回），执行逻辑与关系门槛／90 日有效期一处未改。
            case IdDirective:
                PoliticalEcologyUI.OpenDirectiveChain(kingdom);
                return;

            case IdGovernment:
                    GovernmentUI.Request(kingdom);      // 议政体：改制度（仅君主）
                    return;

                case IdPolitics:
                    // **2026-10-07**：带入口身份（一级＝御前会议，二级＝政治生态）。
                PoliticalEcologyUI.RequestAs(kingdom, 0, "御前会议", "政治生态");
                    return;

                default:
                    return;
            }
        }
    }
}
