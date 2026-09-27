using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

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

        /// <summary>由御前会议议事单调用：登记一次政治生态界面，下一帧挂牌。</summary>
        public static void Request(Kingdom kingdom) { _pending = kingdom; }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;
            var kingdom = _pending;
            _showing = true;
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
            items.Add(new M2ChoiceItem("act_pact",
                Localizer.Get("politics_act_pact"),
                string.Format(Localizer.Get("politics_act_pact_hint"),
                    RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost),
                pactGate == null, pactGate,
                string.Format(Localizer.Get("politics_act_pact_detail"),
                    RoundtableEngine.PlayerPactMinRelation,
                    RoundtableEngine.PlayerPactInfluenceCost, RoundtableEngine.PlayerPactGoldCost)));

            items.Add(new M2ChoiceItem("act_faction",
                Localizer.Get("politics_act_faction"),
                string.Format(Localizer.Get("politics_act_faction_hint"), RoundtableEngine.PlayerFactionRelation),
                factionGate == null, factionGate,
                string.Format(Localizer.Get("politics_act_faction_detail"), RoundtableEngine.PlayerFactionRelation)));

            var myPacts = playerClan != null
                ? RoundtableEngine.ActivePacts(state)
                    .Where(p => p.ClanAId == playerClan.StringId || p.ClanBId == playerClan.StringId)
                    .ToList()
                : new List<ClanPactRecord>();

            items.Add(new M2ChoiceItem("act_break",
                Localizer.Get("politics_act_break"),
                string.Format(Localizer.Get("politics_act_break_hint"), myPacts.Count),
                myPacts.Count > 0,
                myPacts.Count > 0 ? null : Localizer.Get("politics_act_break_none"),
                Localizer.Get("politics_act_break_detail")));

            // 君主专属（2026-09-13）：君主自己不结党，但可以过问朝中已有的派系。
            // 非君主、或本国尚无派系时，在这一级就置灰写明原因。
            items.Add(new M2ChoiceItem("act_directive",
                Localizer.Get("politics_act_directive"),
                string.Format(Localizer.Get("politics_act_directive_hint"), state.Factions?.Count ?? 0),
                directiveGate == null, directiveGate,
                string.Format(Localizer.Get("politics_act_directive_detail"),
                    RoundtableEngine.DirectiveObeyRelation, RoundtableEngine.DirectiveDurationDays)));

            // —— 现状行（只读：置灰但可点，点开看成员，不提交）——
            string readOnlyReason = Localizer.Get("politics_readonly_reason");

            foreach (var f in state.Factions ?? new List<ClanFaction>())
            {
                if (f?.MemberClanIds == null) continue;
                string leaderName = RoundtableEngine.ClanNameById(f.LeaderClanId);
                bool mine = playerClan != null && f.MemberClanIds.Contains(playerClan.StringId);
                // 君主一眼该看出门道：这一派眼下奉着什么训示（只读行也得能看出这一点）
                var activeDirective = RoundtableEngine.ActiveDirective(f);
                string directiveNote = activeDirective == FactionDirective.None
                    ? ""
                    : string.Format(Localizer.Get("politics_row_faction_directive"),
                        RoundtableEngine.DirectiveName(activeDirective),
                        RoundtableEngine.DirectiveRemainingDays(f));
                // **⑤ 立场标签与凝聚力**（2026-09-27 派系立场体系 · 开关默认关）：
                //   行标题带**自然聚类标签**（拍板 7：不显式命名三派，如"集权·主战·功绩"），
                //   副行带**纪律档位与凝聚力/从属度**——这正是"派系存在感差"的显示侧补丁：
                //   玩家一眼能看出"朝中有哪几派、各自主张什么、内部齐不齐"。
                string stanceTitle = RoundtableEngine.StanceEnabled
                    ? "【" + RoundtableEngine.FactionStanceLabel(f) + "】" : "";
                string stanceHint = RoundtableEngine.StanceEnabled
                    ? " · " + RoundtableEngine.DisciplineName(f.Cohesion)
                      + $"（凝聚 {f.Cohesion}／从属 {f.Adherence}）"
                    : "";

                items.Add(new M2ChoiceItem(
                    "faction_" + f.LeaderClanId,
                    stanceTitle + string.Format(Localizer.Get("politics_row_faction"), leaderName)
                        + (mine ? Localizer.Get("politics_row_mine") : ""),
                    string.Format(Localizer.Get("politics_row_faction_hint"), f.MemberClanIds.Count)
                        + stanceHint
                        + directiveNote,
                    false, readOnlyReason,
                    string.Format(Localizer.Get("politics_row_faction_detail"),
                        leaderName, RoundtableEngine.FactionMembersLine(f))));
            }

            foreach (var p in RoundtableEngine.ActivePacts(state))
            {
                string a = RoundtableEngine.ClanNameById(p.ClanAId);
                string b = RoundtableEngine.ClanNameById(p.ClanBId);
                bool mine = playerClan != null
                    && (p.ClanAId == playerClan.StringId || p.ClanBId == playerClan.StringId);
                items.Add(new M2ChoiceItem(
                    "pact_" + p.ClanAId + "_" + p.ClanBId,
                    string.Format(Localizer.Get("politics_row_pact"), a, b)
                        + (mine ? Localizer.Get("politics_row_mine") : ""),
                    string.Format(Localizer.Get("politics_row_pact_hint"), RoundtableEngine.PactRemainingDays(p)),
                    false, readOnlyReason,
                    string.Format(Localizer.Get("politics_row_pact_detail"), a, b)));
            }

            string headLine = string.Format(Localizer.Get("politics_head"),
                RoundtableEngine.ActivePacts(state).Count, (state.Factions?.Count ?? 0));

            if (M2Ui.Enabled)
            {
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("politics_title"),
                    HeadLine = headLine,
                    SubLine = Localizer.Get("politics_sub"),
                    FootNote = Localizer.Get("politics_footnote"),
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

            // —— 原生兜底（MCM「新版自绘界面」关闭时走这条）——
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                Localizer.Get("politics_title"),
                headLine,
                ToInquiryElements(items),
                true, 1, 1,
                Localizer.Get("politics_next"), Localizer.Get("politics_close"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        RouteAction(kingdom, sel != null && sel.Count > 0 ? sel[0].Identifier as string : null);
                        return;   // 交接到二级，本层不复位
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[政治生态] 举措跳转异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    Reset();
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false), true, false);
        }

        /// <summary>把一级选中的举措交接到二级。</summary>
        private static void RouteAction(Kingdom kingdom, string action)
        {
            switch (action)
            {
                case "act_pact": PickPactTarget(kingdom); return;
                case "act_faction": PickFactionTarget(kingdom); return;
                case "act_break": PickBreakPact(kingdom); return;
                case "act_directive": PickDirectiveFaction(kingdom); return;
                default:
                    // 只读行被提交（理论上置灰后不可选中，这里是第二道闸）
                    Reset();
                    return;
            }
        }

        // ———————————————— 二级：选定对象并执行 ————————————————

        /// <summary>
        /// 二级 · 训示哪一派（君主专属）。
        /// 这里列的是**派系**而非家族——君主过问的对象是"一派"，不是某一家。
        /// </summary>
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
                    string.Format(Localizer.Get("politics_row_faction"), leaderName),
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
                        RoundtableEngine.PlayerIssueDirective(kingdom, state, faction, (FactionDirective)kind);
                    }
                    return false;
                });
        }

        /// <summary>二级 · 缔结私盟：列出本国各家族，能结的亮、不能结的置灰并写明原因。</summary>
        private static void PickPactTarget(Kingdom kingdom)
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
                    RoundtableEngine.PlayerPactMinRelation),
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

            if (M2Ui.Enabled)
            {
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

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                title, headLine,
                ToInquiryElements(items),
                true, 1, 1,
                primaryLabel, Localizer.Get("politics_close"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel != null && sel.Count > 0 && sel[0].Identifier is string id)
                        {
                            onConfirm(new List<string> { id });
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[政治生态] 执行异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    Reset();
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false), true, false);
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
    }
}
