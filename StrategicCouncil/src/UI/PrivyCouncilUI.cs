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
    ///   1. 御前会议是"开会"，议题是"议什么"，二者不该混为一谈；
    ///   2. MOD 能影响的事项都该可议，若每加一项功能就多一条对话项，
    ///      对话菜单会越长越乱，且玩家要猜该用哪一条。
    /// 故对话只负责"开会"（见 RoundtableSubModule.RegisterConversationLines），
    /// 议题集中在此处，日后新增可议事项只需在 BuildAgenda 加一项、在 Route 给出去处。
    ///
    /// ⚠ 本轮（UI 重建）改了什么：展示层由原生 `MultiSelectionInquiryData` 换成
    /// <see cref="M2ChoiceScreen"/>（通用选择界面）。**议题数据、路由逻辑一字未改**，
    /// 只是"装进 InquiryElement"变成"装进 M2ChoiceItem"——这正是自绘化的正确姿势：
    /// 动的是展示层，不动业务。
    /// 原生路径**保留**作兜底（MCM「新版自绘界面」关掉即回退），与 `UiPort` 双实现口径一致。
    /// </summary>
    public static class PrivyCouncilUI
    {
        private static Kingdom _pending;
        private static bool _showing;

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

        private static void ShowAgenda(Kingdom kingdom)
        {
            var items = BuildAgenda(kingdom);

            if (M2Ui.Enabled)
            {
                // —— 自绘路径（默认）——
                // 回调时机：M2ChoiceScreen 把"确认/取消"挂到**摘层后的下一帧**再执行，
                // 故这里可以放心直接 Route（不会与自绘层同帧互踩）。
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("privy_agenda_title"),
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
                return;
            }

            // —— 原生兜底（MCM「新版自绘界面」关闭时走这条；全量迁移完成后再评估是否移除）——
            var data = new MultiSelectionInquiryData(
                Localizer.Get("privy_agenda_title"),
                Localizer.Get("privy_agenda_desc"),
                ToInquiryElements(items),
                true, 1, 1,
                Localizer.Get("privy_agenda_confirm"), Localizer.Get("privy_agenda_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel != null && sel.Count > 0)
                            Route(kingdom, sel[0].Identifier as string);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[御前会议] 议题跳转异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally
                    {
                        Reset();   // 议题已交接到对应功能，本层到此为止
                    }
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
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
                new M2ChoiceItem("strategy", Localizer.Get("privy_agenda_strategy"),
                    Localizer.Get("privy_agenda_strategy_hint"), true, null,
                    Localizer.Get("privy_agenda_strategy_detail")),

                // 城池分配：君主是"处置"，封臣是"申领"——同一个议题，两种身份两种说法
                new M2ChoiceItem("fief",
                    playerRuler ? Localizer.Get("privy_agenda_fief_ruler")
                                : Localizer.Get("privy_agenda_fief_vassal"),
                    playerRuler ? Localizer.Get("privy_agenda_fief_ruler_hint")
                                : Localizer.Get("fief_council_claim_hint", FiefCouncilUI.ClaimInfluenceCost),
                    true, null,
                    playerRuler
                        ? Localizer.Get("privy_agenda_fief_ruler_detail")
                        : Localizer.Get("privy_agenda_fief_vassal_detail", FiefCouncilUI.ClaimInfluenceCost)),
            };

            // 以下三项只有统治者家族（君主）可议——都要动用国力，封臣无权发起
            if (playerRuler)
            {
                items.Add(new M2ChoiceItem("defense", Localizer.Get("privy_agenda_defense"),
                    Localizer.Get("privy_agenda_defense_hint"), true, null,
                    Localizer.Get("privy_agenda_defense_detail")));

                items.Add(new M2ChoiceItem("expedite", Localizer.Get("privy_agenda_expedite"),
                    Localizer.Get("privy_agenda_expedite_hint"), true, null,
                    Localizer.Get("privy_agenda_expedite_detail")));

                // 政体改革（2026-09-11 政体更新）：只有君主能改制度——
                // 封臣的提案权本就是制度给的，谈不上改制度。
                var gov = RoundtableEngine.GetGovernment(kingdom);
                items.Add(new M2ChoiceItem("government", Localizer.Get("privy_agenda_government"),
                    string.Format(Localizer.Get("privy_agenda_gov_hint"), Localizer.Pick(gov.Name, gov.NameEn)),
                    true, null,
                    string.Format(Localizer.Get("privy_agenda_gov_detail"),
                        Localizer.Pick(gov.Name, gov.NameEn),
                        Localizer.Pick(gov.Summary, gov.SummaryEn),
                        GovernmentUI.ReformInfluenceCost,
                        GovernmentUI.ReformGoldCost)));
            }

            // 政治生态（2026-09-13）：**不限君主**——封臣同样身在朝中、同样要经营人脉；
            // 而此前的私盟与派系对玩家完全不可见（只在详细日志里留痕），却实实在在影响投票背书与角逐让位。
            // "看"与"做"都收在这一项里（看：全貌列表；做：结盟 / 结派 / 解盟）。
            //
            // ⚠️ 2026-09-21（《变更案-2026-09-21-两级会议体系》§3.3）：私盟 / 派系是**桌下的事**、属**家事**
            //   ⇒ **开态下整项迁往家族会议**（入口只换，`PoliticalEcologyUI` 一字不改）；
            //   **关态仍在原位**（口径 8：关态逐行一致——改动前什么样，关掉开关就还是什么样）。
            if (!ClanMeetingEngine.Enabled)
            {
                var polState = RoundtableEngine.GetState(kingdom);
                int pactCount = RoundtableEngine.ActivePacts(polState).Count;
                int factionCount = polState?.Factions?.Count ?? 0;
                items.Add(new M2ChoiceItem("politics", Localizer.Get("privy_agenda_politics"),
                    Localizer.Get("privy_agenda_politics_hint", pactCount, factionCount),
                    true, null,
                    Localizer.Get("privy_agenda_politics_detail", pactCount, factionCount)));
            }
            else if (playerRuler)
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
                    items.Add(new M2ChoiceItem("motion",
                        Localizer.Get("privy_agenda_motion"),
                        Localizer.Get("privy_agenda_motion_hint", pending.Count),
                        true, null,
                        Localizer.Get("privy_agenda_motion_detail", pending.Count)));
                }
            }

            return items;
        }

        /// <summary>自绘项 → 原生 `InquiryElement`（仅兜底路径用）。</summary>
        private static List<InquiryElement> ToInquiryElements(List<M2ChoiceItem> items)
        {
            var list = new List<InquiryElement>();
            foreach (var it in items)
            {
                // 原生弹窗只有"标题 + 悬浮说明"两段，故长说明放第五参数
                list.Add(new InquiryElement(it.Id, it.Title, null, it.Enabled, it.Detail));
            }
            return list;
        }

        /// <summary>按所选议题跳到对应功能。</summary>
        private static void Route(Kingdom kingdom, string agenda)
        {
            switch (agenda)
            {
                case "strategy":
                    // 复用圆桌会议全套 UI，仅会议名显示为「御前会议」
                    RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.Manual, true, true);
                    return;

                case "m2ui":
                    // 2026-09-12 已删除入口：自绘决议选择已**正式接入** RoundtableUI.ShowCouncil，
                    // 走「重议国是」（上面 case "strategy"）即可，原先的临时项与这条分支一并移除。
                    RoundtableDiagnostics.LogError("[御前会议] 收到已下线的议程 m2ui（自绘决议选择已正式接入，请走「重议国是」）");
                    return;

                case "motion":
                    // 待批立族动议（2026-09-21 · P3a · 两级链的**第二级**）：三级递进——
                    // 选动议 → 批准 / 否决 → （批准时）指定封地。
                    ClanMotionUI.Request(kingdom);
                    return;

                case "fief":
                    FiefCouncilUI.Request(kingdom);   // 两级问询：先选城，再选处置/申领
                    return;

                case "defense":
                    DefenseCouncilUI.Request(kingdom);   // 君主主动调拨守备
                    return;

                case "expedite":
                    FiefExpediteUI.Request(kingdom);    // 立刻推进某城的归属
                    return;

                case "government":
                    GovernmentUI.Request(kingdom);      // 议政体：改制度（仅君主）
                    return;

                case "politics":
                    PoliticalEcologyUI.Request(kingdom);   // 政治生态：看人脉全貌 + 亲自出手
                    return;

                default:
                    return;
            }
        }
    }
}
