using System;
using System.Collections.Generic;
using CalradiaRoundtable.Core.Settings;
using TaleWorlds.Localization;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 双语本地化：中文/英文，**由 MOD 自己的语言旋钮控制**（MCM「语言 / Language」下拉，
    /// 见 <c>RoundtableSettings.ModLanguage</c>），与游戏语言**完全脱钩**。
    /// 设计依据：P5 本地化（蓝图 §5）。
    /// 选型：用 C# 字典而非 Bannerlord XML 本地化——本 MOD 的界面文案量大、且大量是
    /// "带 {0} 参数的动态拼接"，字典比 XML 键值更好维护。
    ///
    /// **为什么不用游戏语言**（2026-09-13 定案）：曾改成探测游戏语言，但 MCM 面板文案
    /// 由 MCM 自身按游戏语言解析、自绘界面走本词典，两者机制不同、必然割裂；
    /// 改由单一旋钮全权控制后，"MOD 输出语言"只有一个来源，行为可预期。
    /// 代价与边界（**2026-10-01 订正**）：**MCM 面板的条目与标题也已听本旋钮** ——
    /// 由 <c>Core/GameTextOverride</c>（§七 批次 2e）在运行时把 `crt_*` 键改写成旋钮语言，
    /// 故旧注释里"MCM 仍跟随游戏语言、无法由 MOD 控制"**已过期**（后来者据此可能误删 `GameTextOverride`）。
    /// 仍成立的只有一条：**游戏自身的其它原生文案**（非 `crt_*`）照旧跟随**游戏语言**，
    /// 故仍建议把本旋钮与游戏语言设成一致，观感最整齐。
    /// </summary>
    public static partial class Localizer
    {
        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            ["council_title_ruler"] = "卡拉迪亚圆桌会议 · 君主提案",
            ["propose_ruler"] = "定为决议",
            ["propose_vassal"] = "提出此提案",
            ["abstain_ruler"] = "交由圆桌决定",
            ["abstain_vassal"] = "附议君主裁定",
            ["loaded"] = "卡拉迪亚圆桌会议：已加载",
            // 和平期常设会议：必须讲清它不会替玩家宣战，否则玩家会误以为选了进攻档就该开战
            ["note_peacetime"] = "当前没有战事，本次会议只定建设 / 防御方向；进攻性战略须待开战后再议（宣战与否仍由你亲自决定）。",
            // 提案影响力消耗（二次确认）
            ["proposal_cost_title"] = "提案影响力消耗",
            ["proposal_cost_confirm"] = "确认提案",
            ["proposal_cost_cancel"] = "再想想",
            ["key_clan_proposals"] = "关键领主提案：",
            ["national_tendency"] = "国情倾向：",
            // 会议名：战况驱动后按"为何而开"区分，取代原先的"上半年/下半年"会期名
            ["term_annual"] = "圆桌会议",
            ["term_war"] = "战时会议",
            ["term_postwar"] = "战后重整会议",
            ["term_peacetime"] = "常设会议",
            ["term_ge_expired"] = "大远征到期会议",
            ["term_manual"] = "御前会议",
            // 对话选项「召开御前会议」（2026-09-13 起由本 MOD 语言旋钮控制）：
            // 中英两条对话行都在 RegisterConversationLines 里注册，按 Localizer.IsEnglish 二选一显示，
            // 各自文案取自本词典的 GetIn(false/true, "privycouncil_option")。
            ["privycouncil_option"] = "召开御前会议，与诸卿重议国是",
            // 御前会议 · 议事单（2026-09-10）：议题在开会界面选，不在对话里选
            ["privy_agenda_title"] = "御前会议 · 议事单",
            ["privy_agenda_desc"] = "本次御前会议要议何事？",
            ["privy_agenda_confirm"] = "就此开议",
            ["privy_agenda_cancel"] = "暂不开议",
            ["privy_agenda_strategy"] = "重议国是（战略决议）",
            ["privy_agenda_fief_ruler"] = "分配领地（王室名下）",
            ["privy_agenda_fief_vassal"] = "申领领地",
            ["privy_agenda_defense"] = "议协防（主动调拨守备）",
            ["privy_agenda_expedite"] = "催办分封（推进领地归属）",
            // 自绘议事单（2026-09-12 UI 重建）新增两键：会议头说明行 + 详情带默认提示
            ["privy_agenda_hint_line"] = "议题按身份给出：君主议全部事项，封臣只可提案与申领。",
            ["privy_agenda_footnote"] = "点击任意一行选中议题，再按右下按钮开议；「取消」或 ESC 离开。",
            // 通用选择界面（M2Choice，2026-09-12）：所有"列几项让玩家挑"的界面共用这两句。
            // 2026-09-21 文案统一轮：句式收敛为「点击⟨整行/卡片⟩选中，再按右下按钮…；「取消」或 ESC 离开」，
            // 未选中态一律「尚未选中任何⟨一项/一档⟩。点击…选中，再按右下按钮继续。」
            // ——同一语义在全 MOD 逐字一致，新页面照抄，不再各写各的。
            ["ui_choice_hint_line"] = "点击整行选中，再按右下按钮继续；「取消」或 ESC 离开。",
            ["ui_choice_footnote"] = "尚未选中任何一项。点击整行选中，再按右下按钮继续。",
            ["m2_default_primary"] = "确定",
            ["m2_default_cancel"] = "取消",
            ["m2_prev_page"] = "上一页",
            ["m2_next_page"] = "下一页",
            ["m2_disabled_default"] = "当前不可选",
            ["m2_detail_disabled"] = "{0}：{1}",
            ["m2_detail_pick_first"] = "尚未选中任何一项。点击整行选中，再按右下按钮继续。",
            ["m2_notify_none_selected"] = "尚未选中任何一项。",
            ["m2_range_hint"] = "可输入 {0} ~ {1}",
            ["m2_range_step"] = "；也可用档位键微调（{0} / {1}）",
            ["m2_range_foot"] = "。按数字键输入；「退格」删一位、「清空」回到下限。",
            ["m2_page_of"] = "第 {0}/{1} 页 · ",
            ["m2_total_items"] = "共 {0} 项",
            ["m2_selected_count"] = " · 已选 {0} 项",
            ["m2_list_sep"] = "、",
            ["m2_select_pick_first"] = "尚未选中任何一档。点击卡片选中，再按右下按钮继续。",
            ["m2_select_infeasible"] = "「{0}」当前不可提交。",
            ["m2_select_unaffordable"] = "财力不足：需 影响力 {0}、第纳尔 {1}。",
            ["m2_select_selected"] = "已选中",
            ["m2_select_hint_line"] = "点击卡片选中该档；不可选的档也可点开看原因，再按右下按钮继续。",
            ["m2_card_row_labels"] = "影响力\n第纳尔\n支持\n通过\n内政/战力",
        // 跷跷板双端读数（2026-09-24 批次 C）：明细带此前**完全没有"战力"一侧**，
        // 玩家看不到"选内政端要付什么战力代价"。数值一律取自 StanceBalance（唯一数据源）。
        ["m2_stance_line"] = "跷跷板：内政端（繁荣 {0:+0;-0;0}/日）｜战力端（部队规模 {1:0.00}x）",
            ["m2_card_spearhead_none"] = "矛头 —",
            ["m2_card_spearhead"] = "矛头 {0}",
            ["m2_card_spearhead_target"] = "矛头 {0}（{1}）",
            ["m2_card_cost_line"] = "代价：{0}",
            ["m2_card_btn_select"] = "选择",
            ["m2_card_btn_unaffordable"] = "付不起",
            ["m2_card_btn_infeasible"] = "不可提交",
            ["m2_session_line"] = "{0} · {1}年 第{2}届 {3}",

            // —— 政体改革（2026-09-11）——
            ["gov_title"] = "御前会议 · 议政体",
            ["gov_label"] = "政体：",
            ["gov_desc"] = "{0} 现行政体为「{1}」。改制需 {2} 影响力与 {3} 第纳尔，并会引发一轮不忠震荡。要改为哪一种？",
            ["gov_confirm"] = "拟定此制",
            ["gov_cancel"] = "暂不改制",
            ["gov_confirm_title"] = "改制确认",
            ["gov_confirm_desc"] = "改行「{0}」：{1}\n改制会立刻生效，下一场圆桌会议起按新制度议事。",
            ["gov_apply"] = "确认改行「{0}」",
            ["gov_apply_yes"] = "下诏改制",
            ["gov_cannot_afford"] = "影响力或第纳尔不足，改制之议作罢。",
            // —— 政治生态：私盟与派系（2026-09-13）——
            // ⚠️ **2026-10-07 删键**：原 `politics_title` = "御前会议 · 政治生态" —— 标题改为**看入口动态**拼接
        //（`PoliticalEcologyUI._top/_mid`，见 `RequestAs`）后**零引用** ⇒ 按键纪律删除（避免 `dead-key`）。
            ["politics_head"] = "本国现有盟约 {0} 份、派系 {1} 个。前三项你可亲自出手，其后是人脉全貌。",
            ["politics_sub"] = "私盟令两家在议会互相背书；派系让几家抱成集团。",
            ["politics_footnote"] = "点击整行选中，再按右下按钮施行；「离开」退出。标「现状」的行只供查看。",
            ["politics_next"] = "就这一项",
            ["politics_close"] = "离开",
            ["politics_readonly_reason"] = "此行为现状，仅供查看。",
            // **2026-10-07 用户**：删"（亲自出手）"—— 项名不带注解（同批删了"（撕毁）""（本家看板）"）。
        ["politics_act_pact"] = "缔结私盟",
            ["politics_act_pact_hint"] = "{0} 影响力 / {1} 第纳尔",
            ["politics_act_pact_detail"] = "自掏影响力与第纳尔，与本国某家缔结 90 天盟约。关系达 {0} 即可谈。"
                + "代价：影响力 {1}、第纳尔 {2}。",
            ["politics_act_faction"] = "组建派系（结党）",
            ["politics_act_faction_hint"] = "需关系 ≥{0}",
            ["politics_act_faction_detail"] = "与本国某家结为新派，或入伙它所在的派。需关系 ≥{0}，派内以影响力最高者为首领。"
                + "不花分文，只看交情。",
            ["politics_act_break"] = "解除盟约",   // **2026-10-07 用户**：删"（撕毁）"
            ["politics_act_break_hint"] = "你名下 {0} 份",
            ["politics_act_break_none"] = "你名下暂无盟约可解。",
            ["politics_act_break_detail"] = "撕毁你名下的盟约；对方族长对你的观感下降 10 点。",
            // **2026-10-07 用户**：行标题改为"{0}派系，该派系为 {1}·{2}·{3}"（三个 XX ＝ **派系三标签**：
        // 政治·军事·经济，与定位调整页同一口径）—— 原"【派系】以 {0} 为首"看不出这一派是什么路数。
        ["politics_row_faction"] = "{0}派系，该派系为 {1}·{2}·{3}",
            ["politics_row_faction_detail"] = "派系（以 {0} 为首）成员：{1}。派内集体背书、角逐互相让位。",
            ["politics_row_pact"] = "【私盟】{0} 与 {1}",
            ["politics_row_pact_hint"] = "余 {0} 天",
            ["politics_row_pact_detail"] = "{0} 与 {1} 盟约在身：议会互相背书、角逐让位，到期失效。",
            // ⚠️ **2026-10-07 删键**：原 `politics_row_mine` = "（你）"（盟约页铺行时标记本家）。
        // 铺行块整体移入两个看板页（`pactst`/`pactall`）后，本家页本就只讲自家、他族页不讲自家
        // ⇒ 标记失去场景、**零引用**（门禁 `code` 道 `dead-key=1` 当场拦下未提交）⇒ 按键纪律删除。
            ["politics_rel_hint"] = "关系 {0}",
            ["politics_pact_target_detail"] = "与 {0} 结盟（现关系 {1}）：付 {2} 影响力、{3} 第纳尔，得 90 天盟约。",
            ["politics_faction_target_detail"] = "与 {0} 结派（现关系 {1}，需 {2}）：派内集体背书、互相让位。",
            ["politics_faction_hint_join"] = "入伙",
            ["politics_faction_hint_new"] = "结为新派",
            ["politics_pick_pact_title"] = "政治生态 · 与谁结盟",
            ["politics_pick_pact_desc"] = "选择结盟对象：需付 {0} 影响力、{1} 第纳尔，关系不低于 {2}。盟约 90 天，到期失效。",
            ["politics_confirm_pact"] = "缔结盟约（{0} 影响力 / {1} 第纳尔）",
            ["politics_pick_faction_title"] = "政治生态 · 与谁结派",
            ["politics_pick_faction_desc"] = "选择结派对象：对方无派则结为新派，已有派则入伙。首领由派内影响力最高者担任——你可能一进去就是首领。",
            ["politics_confirm_faction"] = "结派",
            ["politics_pick_break_title"] = "政治生态 · 解除盟约",
            ["politics_pick_break_desc"] = "选择要撕毁的盟约；对方族长对你的观感下降 10 点。",
            ["politics_confirm_break"] = "解除盟约（关系 -10）",
            // 补漏（2026-09-13）：这两个 key 一直被 PoliticalEcologyUI 引用，词表里却从来没有过，
            // 于是"解除盟约"这一支的提示一直显示为 key 原文——顺手补齐。
            ["politics_break_hint"] = "余 {0} 天 · 关系 {1}",
            ["politics_break_detail"] = "撕毁与 {0} 的盟约：对方族长对你的观感下降 10 点。",
            ["politics_target_gone"] = "该家族已不复存在。",
            ["politics_none_available"] = "本国眼下没有可选的家族。",
            // —— 君主训示（2026-09-13）——
            ["politics_block_advice_not_member"] = "我不在任何派系里",
            ["politics_block_advice_is_leader"] = "我是本派系领袖 ⇒ 直接训示即可",
            ["politics_block_advice_pending"] = "本派系已有待裁决的建议",
            ["politics_block_advice_none"] = "当前没有待裁决的建议",
            ["politics_block_advice_not_leader"] = "只有派系领袖（或君主）能裁决",
            ["politics_act_advice"] = "提建议（成员）",
            ["politics_act_advice_hint"] = "成员只能建议：由派系领袖裁决",
            ["politics_act_advice_detail"] = "建议走与训示同一条选择链，但不直接生效——写入待裁决位，等领袖点头。",
            ["politics_act_resolve"] = "裁决建议（领袖）",
            ["politics_act_resolve_hint"] = "通过 ⇒ 成为正式方针；驳回 ⇒ 清位留痕",
            ["politics_act_resolve_detail"] = "只有派系领袖或本国君主能裁决。",
            // **2026-10-07 标题规范**：只留子项名（"派系"由调用处拼，避免 `家族会议 · 派系 · 派系 · 裁决建议`）。
        ["politics_advice_title"] = "裁决建议",
            ["politics_advice_head"] = "通过 ⇒ 按正式训示执行；驳回 ⇒ 清位并留痕。",
            ["politics_advice_accept"] = "通过",
            ["politics_advice_accept_hint"] = "该建议成为派系正式方针",
            ["politics_advice_reject"] = "驳回",
            ["politics_advice_reject_hint"] = "清位并留痕（未获通过）",
            ["politics_advice_ok"] = "裁决",
            // **2026-10-07 用户**：去掉"（君主过问）"（议程菜单里那个括号）—— 位置本身说明身份，无需再标。
        ["politics_act_directive"] = "训示派系",
        // ⚠️ **两处训示，语义不同，文案必须分开**（**2026-10-07 用户裁决**）：
        //   · 议程里那条（`politics_act_directive`）＝**君主过问朝中派系**（他在国是层面对别人发话）；
        //   · 政治生态里那条（本键）＝**派系领袖号令本派**（家事层面、对本派成员说话）。
        //   此前两处**共用同一个键** ⇒ 玩家看到两条一模一样的入口，以为是重复功能（属"内容不符分类"的一例）。
        ["politics_act_directive_own"] = "训示（号令本派）",
            ["politics_act_directive_hint"] = "本国 {0} 个派系",
            ["politics_act_directive_detail"] = "君主不结党，但可过问朝中已有的派系：令其一派「主动出击」或「固守本土」。首领与你的关系达 {0} 才会领命，否则婉拒。训示有效 {1} 日。",
            // **2026-10-07 标题规范**：首段＝御前会议（国是）／家族会议（家事）；二段＝二级类型；三段＝具体内容。
        ["politics_pick_directive_title"] = "御前会议 · 训示派系 · 选哪一派",
            ["politics_pick_directive_desc"] = "选择要过问的派系。首领与你的关系达 {0} 才会领命，否则婉拒。",
            ["politics_pick_directive_kind_title"] = "政治生态 · 训示 {0} 一派",
            ["politics_pick_directive_kind_desc"] = "给 {0} 递句话。关系达 {1} 方会领命；训示有效 {2} 日。",
            ["politics_directive_hint_none"] = "尚无训示",
            ["politics_directive_hint_active"] = "训示：{0}（余 {1} 天）",
            ["politics_directive_aggressive"] = "主动出击：寻敌求战",
            ["politics_directive_aggressive_hint"] = "催其寻敌求战",
            ["politics_directive_aggressive_detail"] = "令这一派寻敌求战：派内各部队主动扑向最近的敌国据点。只对眼下无任务的队伍下达。",
            ["politics_directive_defensive"] = "固守本土：回防自家领地",
            ["politics_directive_defensive_hint"] = "令其回防领地",
            ["politics_directive_defensive_detail"] = "令这一派回防：派内各部队收回自家最近的领地设防，不事远征。只对眼下无任务的队伍下达。",
            ["politics_directive_revoke"] = "收回训示（不再过问）",
            ["politics_directive_revoke_hint"] = "现行：{0}",
            ["politics_directive_revoke_detail"] = "收回对这一派的训示，任其自行其是。",
            ["privy_defense_title"] = "御前会议 · 议协防",
            ["privy_defense_desc"] = "主动为哪一座领地调拨守备？不等敌军压境，先手加强防务。",
            ["privy_defense_confirm"] = "调拨守备",
            ["privy_defense_none"] = "本国没有可调拨守备的城镇或城堡。",
            ["privy_expedite_title"] = "御前会议 · 催办分封",
            ["privy_expedite_desc"] = "哪一座领地的归属要立刻推进？",
            ["privy_expedite_confirm"] = "立刻催办",
            ["privy_expedite_none"] = "当前没有待办的领地归属事宜。",
            ["privy_expedite_stage_undecided"] = "尚未定夺处置方式",
            ["privy_expedite_stage_auction"] = "竞标中",
            ["privy_expedite_stage_keep_open"] = "王室持有，可接受申领",
            ["privy_expedite_stage_keep_closed"] = "王室持有（未到申领期）",
            ["privy_expedite_stage_pending"] = "待落定",
            ["privy_expedite_item_detail"] = "评估价 {0}；当前：{1}。催办推进归属流程一步。",
            ["privy_defense_own_hint"] = "领有 {0} · 可调 {1}",
            ["privy_defense_own_detail"] = "领有：{0}（本家领地，代价自担）；可调动民兵 {1} 名。",
            ["privy_defense_pay_detail"] = "领有：{0}；可调动民兵 {1} 名；由 {0} 以 1 民兵 = {2} 第纳尔 / {3} 影响力付给你。",
            ["defense_request_title"] = "协防请求",
            ["defense_request_desc"] = "{0} 家族据点遭敌威胁，请求你协防「{1}」。",
            ["defense_request_approve"] = "批准协防（征调民兵）",
            ["defense_source_title"] = "协防 · 选定出兵领地",
            ["defense_source_desc"] = "要从你名下哪几块领地抽调民兵？可多选。前线领地抽空恐被敌军趁虚而入。",
            ["defense_source_confirm"] = "就这几处出兵",
            ["defense_source_cancel"] = "取消（按驳回处理）",
            ["defense_request_deny"] = "驳回请求",
            ["defense_request_confirm"] = "决定",
            ["defense_request_later"] = "稍后再议",
            // 御前会议 · 分配城市（2026-09-10）
            ["fief_council_title"] = "御前会议 · 分配领地",
            ["fief_council_pick_ruler"] = "王室名下现有这些领地。你要处置哪一座？",
            ["fief_council_pick_vassal"] = "君主名下有这些领地尚未分配。申领须付 {0} 影响力——你要申领哪一座？",
            ["fief_council_next"] = "就这座",
            ["fief_council_cancel"] = "算了",
            ["fief_council_confirm"] = "定夺",
            ["fief_council_back"] = "返回重选",
            ["fief_council_keep"] = "维持王室持有",
            ["fief_council_auction"] = "挂出去拍卖",
            ["fief_council_grant_to"] = "免费分给 {0}",
            ["fief_council_claim"] = "提出申领（付 {0} 影响力）",
            ["fief_council_none"] = "当前没有可供分配或申领的领地。",
            ["fief_council_price_hint"] = "评估价 {0}",
            ["fief_council_pick_detail_ruler"] = "「{0}」评估价 {1}。选中后决定：维持王室持有 / 挂出拍卖 / 论功行赏分给某位封臣。",
            ["fief_council_pick_detail_vassal"] = "「{0}」评估价 {1}。选中后申领，须付 {2} 影响力；获批与否看与君主的关系门槛。",
            ["fief_council_keep_hint"] = "暂不分配",
            ["fief_council_keep_detail"] = "维持王室持有、暂不分配；封臣日后可提出申领，由你定夺批不批。",
            ["fief_council_auction_detail"] = "立即挂出拍卖，{0} 天后价高者得。",
            ["fief_council_free_grant"] = "免费分封",
            ["fief_council_grant_detail"] = "免费分给 {0}，不收第纳尔。",
            ["fief_council_claim_hint"] = "付 {0} 影响力",
            ["fief_council_claim_detail"] = "付出 {0} 影响力向君主申领「{1}」；获批与否看与君主的关系门槛，被驳回会加一分不忠。",
            ["fief_council_back_hint"] = "返回重选",
            ["fief_council_back_detail"] = "返回第一级，重新挑一座城。",
            ["fief_council_action_headline"] = "「{0}」（评估价 {1}）——你要如何处置？",
            ["fief_council_keep_done"] = "[分封] 御前会议：「{0}」维持王室持有，暂不分配。",
            ["fief_council_grant_source"] = "御前会议论功行赏",
            // 第二阶段：点名具体进攻目标
            ["target_title"] = "选择进攻目标",
            ["target_desc"] = "「{0}」以「{1}」为矛头。请点名主攻目标（按距我方疆域由近及远排列）：",
            ["target_confirm"] = "确定目标",
            ["target_back"] = "返回重选战略",
            ["target_none"] = "当前没有可作为「{0}」矛头的敌方据点，改由将领按类型自行选定。",
            // 大远征专属第二阶段：选定远征哪一国
            ["target_kingdom_desc"] = "「大远征」以国家为矛头。请从下列敌国中选定一个远征的主攻对象（多国交战时即选主要打击国）：",
            // 游说拉票（变更案 §3，P3）：定档后、付费前，花第纳尔把其他家族的票拉到自己这边
            ["lobby_title"] = "游说拉票",
            ["lobby_confirm"] = "确认游说",
            ["lobby_skip"] = "不游说，直接提案",
            // 分封圆桌（2026-09-08 重构）：城池先归王室，再由君主决定处置方式
            ["fief_grant_title"] = "分封圆桌",
            ["fief_grant_desc"] = "「{0}」已收归王室（评估价 {1}）。你要如何处置它？",
            ["fief_grant_confirm"] = "确定",
            ["fief_grant_later"] = "稍后决定",
            ["fief_grant_keep"] = "留给自己（不分配）",
            ["fief_grant_auction"] = "挂出去拍卖",
            ["fief_grant_to"] = "免费分给 {0}",
            ["fief_grant_keep_hint"] = "留在王室",
            ["fief_grant_keep_detail"] = "领地留在统治家族名下；封臣日后可提出申领，由你定夺批不批。",
            ["fief_grant_auction_hint"] = "{0} 天后落槌",
            ["fief_grant_auction_detail"] = "由封臣以第纳尔竞标，{0} 天后价高者得（评估价 {1}）。",
            ["fief_grant_top_mark"] = "战功第一 · ",
            ["fief_grant_clan_hint"] = "影响力 {0:F0}",
            ["fief_grant_clan_detail"] = "影响力 {0:F0}、领地 {1} 处——免费分给该家族，不收第纳尔。",
            ["fief_grant_footnote"] = "点选一种处置方式（或某位受封者），按右下按钮确认；按「稍后决定」则明日再问一次。",
            // **2026-11-01 战功待偿**：分封/拍卖页的说明行。
            ["fief_claim_pending_line"] = "本城有 {0} 家参战待偿（合计权重 {1:F1}），将在分配时按取得方式结算。",
            ["fief_claim_none_line"] = "本城没有参战待偿（非战斗易主或旧档）。",
            ["fief_claim_dividend_line"] = "拍卖成交价的 {0} 将作为**战功分红**，按战功分给参战家族。",
            ["fief_claim_free_grant_line"] = "免费分封**无分红**：未获地的参战家族与君主关系 −{0}、与受封者关系 −{1}。",
            // 分封角逐会议（竞争者之间的利益交换）
            ["fief_contest_title"] = "分封角逐",
            ["fief_contest_confirm"] = "定夺",
            ["fief_contest_skip"] = "不介入（交给他们争）",
            ["fief_contest_buy"] = "以 {1} 第纳尔让 {0} 退出",
            ["fief_contest_accept"] = "接受 {0} 的 {1} 第纳尔并退出",
            ["fief_contest_overview_head"] = "角逐者：",
            ["fief_contest_status_withdrawn"] = "已退出（{0}）",
            ["fief_contest_status_buyable"] = "可被收买 {0}",
            ["fief_contest_status_firm"] = "坚持不让",
            ["fief_contest_row_you"] = "你（{0}）",
            ["fief_contest_row_clan"] = "{0}（{1}）",
            ["fief_contest_overview_tail"] = "\n勾选要收买的对手（可多选），或接受领跑者的收买；什么都不做就按「不介入」，最终由君主定夺。",
            ["fief_contest_leader_offer"] = "\n{0} 愿出 {1} 第纳尔请你退出角逐。",
            ["fief_contest_price_hint"] = "{0} 第纳尔",
            ["fief_contest_buy_detail"] = "花 {0} 第纳尔收买 {1}，让它退出「{2}」角逐（对方重实利，给钱就让位）。",
            ["fief_contest_accept_hint"] = "拿 {0} 第纳尔",
            ["fief_contest_accept_detail"] = "接受 {0} 的 {1} 第纳尔、主动退出角逐——拿钱让位，但你就与这块领地无缘了。",
            ["fief_contest_headline"] = "「{0}」评估价 {1}——利益要争取，也可交易。",
            ["fief_contest_subline"] = "可多选：收买多个对手，或接受领跑者的收买（自己拿钱退出）。",
            ["fief_contest_withdraw_took_bribe"] = "接受了 {0} 的 {1} 第纳尔，主动退出",
            ["fief_contest_withdraw_bought"] = "被你的家族以 {0} 第纳尔收买",
            // 替代支付输入框（变更案 §6.1 第 2 步）
            ["substitute_title"] = "替代支付",
            ["substitute_confirm"] = "确定",
            ["substitute_cancel"] = "返回",
            // —— 战略档位名（2026-09-13 批次 2a）——
            // 原先 DraftGenerator.NameOf 与 RoundtableObserver.Describe 各写一份中文档位名（重复数据源，
            // 改一处漏一处），且英文版下档位名仍是中文。现统一到本表，两处共用同一个出口。
            ["level_build"] = "建设",
            ["level_defend"] = "防御",
            ["level_harass"] = "骚扰",
            ["level_raid"] = "袭击",
            ["level_expedition"] = "远征",
            ["level_great_expedition"] = "大远征",
            ["level_desire_build"] = "急于脱战",
            ["level_desire_defend"] = "愿守不攻",
            ["level_desire_harass"] = "见好就收",
            ["level_desire_raid"] = "略有战果即可收手",
            ["level_desire_expedition"] = "不夺城镇不罢休",
            ["level_desire_great_expedition"] = "死战不议和",
            // —— 政体界面零碎文案（2026-09-13 批次 2a）：原先硬编码在 GovernmentUI 各处 ——
            ["gov_current_mark"] = " ← 现行",
            ["gov_state_current"] = "现行政体",
            ["gov_state_changeable"] = "可改为",
            ["gov_current_reason"] = "这就是本国现行政体，无需改革。",
            ["gov_afford_fail"] = "付不起：需 {0} 影响力与 {1} 第纳尔。",
            ["gov_reform_shock"] = "改革会引发一轮不忠震荡（反对者尤甚）。",
            ["gov_pay_line"] = "扣 {0} 影响力 / {1} 第纳尔",
            ["gov_pay_short"] = "付不起",
            ["gov_gate"] = "{0}（通过门槛 {1:F0}）",
            ["privy_agenda_gov_detail"] = "本国现行政体：{0}。{1}\n改为其他政体需 {2} 影响力与 {3} 第纳尔，并会引发一轮不忠震荡。",
            ["gov_reform_done"] = "[政体] 本国政体已改为「{0}」——下一场圆桌会议起按新制度议事。",
            // —— 协防请求界面（2026-09-13 批次 2b）：玩家可见文案统一走词表 ——
            ["defense_request_fallback_settlement"] = "据点",
            ["defense_request_fallback_clan"] = "某家族",
            ["defense_request_clan_with_lord"] = "{0} 的 {1}",
            ["defense_request_subline"] = "需求 {0} 名 · 你可调动 {1} 名 · 实派约 {2} 名",
            ["defense_request_footnote"] = "【威胁来源】{0}\n点选一行即选中，按右下按钮裁定；按「稍后再议」则次日再问。",
            ["defense_request_approve_hint"] = "实派约 {0} 名",
            ["defense_request_deny_hint"] = "不相援",
            ["defense_request_deny_detail"] = "据点须独自承压；请求方或感被弃，不忠微升。",
            ["defense_request_approve_detail"] = "「{0}」需求 {1} 名；自你的城池征调约 {2} 名（你可调动 {3} 名）。{4} 按 1 民兵 = {5} 第纳尔混合支付，你将获得约 {6} 第纳尔。{7}",
            ["defense_cost_note"] = "\n\n批准即自你的城池征调约 {0} 名民兵驰援「{1}」；{2} 按 1 民兵 = {3} 第纳尔 = {4} 影响力混合支付给你（先用其第纳尔，不足部分折算其影响力）。\n你的城池会相应空虚——协防是拆东墙补西墙，并非凭空增兵。",
            ["defense_source_row_hint"] = "民兵 {0:F0} · {1}",
            ["defense_source_row_detail"] = "现有民兵 {0:F0} · {1}{2}",
            ["defense_source_frontline"] = "【前线】",
            ["defense_source_rear"] = "后方",
            ["defense_source_frontline_note"] = "（抽空恐被敌军趁虚而入）",
            ["defense_source_subline"] = "标【前线】的领地正对敌军，抽空恐被趁虚而入；不勾选则不从该地抽兵。",
            ["defense_source_footnote"] = "勾选要从哪几块领地抽兵（可多选），按右下按钮出兵；按「取消」视同驳回。",
            // —— 分封圆桌 · 竞标与军功贷款（2026-09-13 批次 2b） ——
            ["fief_auction_notice_head"] = "「{0}」开始竞标（评估价 {1}）。",
            ["fief_auction_notice_sub"] = "你现有封地 {0} 处，已达 {1} 座门槛。",
            ["fief_auction_notice_foot"] = "这是一条通知：依惯例你不参与本次竞标，无需做任何操作。",
            ["fief_auction_not_bid"] = "不参拍",
            ["fief_auction_not_bid_detail"] = "你已拥有 {0} 座以上封地，依惯例不参与本次竞标（与 AI 同一条规则，避免大贵族无限吞并）。",
            ["fief_auction_ok"] = "知道了",
            ["fief_auction_bid_title"] = "分封圆桌 · 出价",
            ["fief_auction_bid_head"] = "「{0}」竞标，评估价 {1} 第纳尔。当前最高 {2}（{3}）；你的财富 {4}。",
            ["fief_auction_bid_sub"] = "出价必须高于 {0}；钱不够可在确认后申请军功贷款。",
            ["fief_auction_bid_foot"] = "用右侧键盘输入出价，按右下按钮提交；按「放弃」即退出本次竞标（不会替你自动出价）。",
            ["fief_auction_bid_confirm"] = "出价",
            ["fief_auction_bid_cancel"] = "放弃",
            ["fief_auction_preview_ok"] = "出价 {0} 第纳尔 —— 在你的财富之内，可直接出价。",
            ["fief_auction_preview_loan"] = "出价 {0} 第纳尔 —— 差额 {1}，确认后会询问是否申请军功贷款（年利率 {2}，期限 {3} 天）。",
            ["fief_auction_bid_done"] = "你对「{0}」出价 {1} 第纳尔。",
            ["fief_auction_loan_title"] = "分封圆桌 · 军功贷款",
            ["fief_auction_loan_head"] = "你的财富不足以支付 {0} 第纳尔，差额 {1}。",
            ["fief_auction_loan_sub"] = "年利率 {0} · 期限 {1} 天 · 逾期未还会加重封臣不满",
            ["fief_auction_loan_foot"] = "申请贷款即可立即按你的出价参与竞标；按「算了」则放弃这次出价。",
            ["fief_auction_loan_apply"] = "申请军功贷款",
            ["fief_auction_loan_hint"] = "借 {0} 第纳尔",
            ["fief_auction_loan_detail"] = "借 {0} 第纳尔补足出价，年利率 {1}、期限 {2} 天；逾期未还会加重封臣不满。获批后立即按出价参与竞标。",
            ["fief_auction_loan_confirm"] = "申请贷款",
            ["fief_auction_loan_cancel"] = "算了",
            ["fief_auction_no_bid"] = "尚无出价",
            ["unit_denars"] = "第纳尔",
            // —— 御前会议 · 议事单剩余文案（2026-09-13 批次 2b） ——
            ["privy_agenda_desc_full"] = "本次御前会议要议何事？点选一项，再按右下按钮开议。",
            ["privy_agenda_strategy_detail"] = "重开圆桌会议，重新裁定本国战略（建设 / 防御 / 骚扰 / 袭击 / 远征 / 大远征）。六档同屏横向对比，供你挑选。",
            ["privy_agenda_fief_ruler_detail"] = "处置王室名下的城池：维持持有、挂出去拍卖，或论功行赏分给某位封臣。",
            ["privy_agenda_fief_vassal_detail"] = "向统治者家族申领一座尚未分配的城，须付 {0} 影响力。",
            ["privy_agenda_defense_detail"] = "主动为一座城调拨守备，不等敌军压境；自出兵家族名下城池抽调民兵（拆东墙补西墙，不扣繁荣度），请求方按 1 民兵 = 10 第纳尔计价付给出兵各家；城若属封臣领有则同时向其索取影响力。",
            ["privy_agenda_expedite_detail"] = "把某座城的归属立刻推进：尚未定夺的现在定夺、竞标中的提前落槌、王室持有的立刻受理申领。",
            // —— 圆桌会议界面与引擎层显示文案（2026-09-13 批次 2b） ——
            ["unit_influence"] = "影响力",
            ["unit_points"] = "点",
            ["support_prefix"] = "支持：",
            ["oppose_prefix"] = "反对：",
            ["lobbied_mark"] = "已游说✓",
            // ⚠️ 键名 `target_kind_village` **刻意不改**（本地化契约：改名会让语言包失配）；
        //    值随 2026-10-06 用户口径改为**选择层**的说法 —— 骚扰档玩家点选的是"城堡与城市"，
        //    选中后由账本层展开为其下辖村庄（`RoundtableEngine.MergeWarObjective`）。
        ["target_kind_village"] = "城堡与城市",
            ["target_kind_castle"] = "城堡",
            ["target_kind_city"] = "城市",
            ["target_kind_kingdom"] = "国家",
            ["substitute_head"] = "提案「{0}」的基础代价：影响力 {1}；本档最多可用第纳尔替代 {2} 点（1 点影响力 = {3} 第纳尔）。{4}",
            ["substitute_lobby_note"] = " 另有游说费 {0} 第纳尔（不可替代）。",
            ["substitute_subline"] = "用右侧键盘输入要替代的点数；0 表示全部付影响力。",
            ["substitute_footnote"] = "输入替代点数后，下方会实时显示最终代价；按右下按钮继续。",
            ["substitute_preview"] = "替代 {0} 点 ⇒ 影响力 {1} / 第纳尔 {2}",
            ["substitute_preview_short"] = "\n财力不足：请减少替代点数，或返回改选更低档位。",
            ["substitute_shortfall"] = "财力不足以支付（需 影响力 {0} / 第纳尔 {1}，缺{2}）。可调替代点数（加大＝省影响力多花钱，减小＝省钱多花影响力），或返回改选更低档位。",
            ["lobby_stance_neutral"] = "中立",
            ["lobby_stance_oppose"] = "反对",
            ["lobby_row_hint"] = "{0} · {1:F0}",
            ["lobby_detail"] = "当前立场：{0}（支持度 {1:F0}）· 游说花费 {2} 第纳尔/票；勾选后把该家族对此档的支持度拉满（等同押上影响力附议）。",
            ["lobby_head"] = "你提案「{0}」——可花钱游说其他家族，把它们的票拉到你这边：每票 {1} 第纳尔（100% 可替代），已支持你的家族不在此列。",
            ["lobby_subline"] = "提案本身代价：{0}",
            ["lobby_footnote"] = "勾选要游说的家族（可多选），按右下按钮一并付费；也可按「不游说，直接提案」跳过。",
            ["costconfirm_opposed_head"] = "你提案「{0}」，但以下领主不同意：",
            ["costconfirm_opposed_row"] = "  · {0}（主张「{1}」）",
            ["costconfirm_opposed_more"] = "  · …等共 {0} 家反对",
            ["costconfirm_lobby_line"] = "游说拉票：买下 {0} 票，花费 {1} 第纳尔（100% 可替代）。",
            ["costconfirm_lobby_preview"] = "游说后预计支持度：{0:F0}",
            ["costconfirm_lobby_compact"] = "游说：买下 {0} 票 · {1} 第纳尔",
            ["costconfirm_lobby_preview_inline"] = " · 预计支持度 {0:F0}",
            ["costconfirm_total"] = "总开销：{0}",
            ["costconfirm_wealth"] = "当前财力：影响力 {0:F0} / 第纳尔 {1}",
            ["costconfirm_ask"] = "是否提案？",
            ["costconfirm_unaffordable"] = "财力不足，无法推行该提案——请改选更低烈度的档位，或减少游说的家族数。",
            ["costconfirm_opp_line"] = "以下领主不同意：{0}",
            ["costconfirm_opp_more"] = " 等共 {0} 家",
            ["costconfirm_detail_confirm"] = "\n确认后即按此代价推行该提案（代价在决议真正落定时才扣）。",
            ["costconfirm_detail_unaffordable"] = "\n财力不足，无法推行该提案——请返回改选更低烈度的档位，或减少游说的家族数。",
            ["costconfirm_head"] = "你提案「{0}」——{1}",
            ["costconfirm_subline_lobby"] = "（含游说 {0} 第纳尔）",
            ["costconfirm_foot_ok"] = "点击下方一行即选中，按右下按钮确认提案；按「返回」重选档位。",
            ["costconfirm_foot_no"] = "财力不足：请按「返回」改选更低烈度的档位，或减少游说的家族数。",
            ["costconfirm_item_ok"] = "确认并提案",
            ["costconfirm_item_no"] = "财力不足，无法提案",
            ["costconfirm_item_pay_no"] = "付不起",
            ["costconfirm_item_pay_no_detail"] = "付不起：需 {0}",
            ["target_subline"] = "候选按离我方疆域由近及远排序，最多列出 {0} 处。",
            ["target_footnote"] = "点选一处作为主攻目标，再按右下按钮落定决议；按「返回」重选档位。",
            ["target_item_hint"] = "{0} · {1}（{2}） —— 选中即把它定为主攻目标。",
            ["target_kingdom_item_hint"] = "领地 {0} 处",
            ["target_kingdom_item_detail"] = "远征目标国 · 领地 {0} 处 —— 选中后决议锁该国的全国加成，具体据点由 AI 在类型加成下自行挑选。",
            ["target_kingdom_subline"] = "多国交战时取其一为主攻国；这个选择决定全国加成落在谁头上。",
            ["target_kingdom_footnote"] = "点选一个国家作为远征主攻对象，再按右下按钮落定决议；按「返回」重选档位。",
            ["notify_council_resolution"] = "[圆桌会议] 决议：{0}",
            ["notify_council_abstain"] = "[圆桌会议] 已交由议会裁定（沿用 {0}），本次未扣费、未新增提案。",
            ["resolution_none"] = "无决议",
            ["resolution_proposal_none"] = "无提案",
            ["resolution_desc_with_target"] = "{0}（以{1}为矛头，主攻 {2}（{3}），支持度 {4:F0}）",
            ["resolution_desc_kingdom"] = "{0}（以{1}为矛头，指向 {2}，支持度 {3:F0}）",
            ["resolution_desc_plain"] = "{0}（支持度 {1:F0}）",
            ["mobcost_none_disabled"] = "无额外国耗（代价已在设置中关闭）",
            ["mobcost_daily"] = "每日档位效果（+ 增益 / − 损耗）：忠诚 {0:+0.00;-0.00;0.00}、治安 {1:+0.00;-0.00;0.00}、繁荣 {2:+0;-0;0}、民兵 {3:+0;-0;0}、属村户数 {4:+0;-0;0}；另军费 −{5} 起（按家族等级累进）、家族影响力 {6:+0.0;-0.0;0.0}、封臣不忠 +{7:F3}",
            ["cost_none"] = "无代价",
            ["cost_inf_gold"] = "影响力 {0} ＋ 第纳尔 {1}",
            ["cost_gold"] = "第纳尔 {0}",
            ["cost_inf"] = "影响力 {0}",
            ["reason_war_opened_foe"] = "因与{0}开战，",
            ["reason_war_opened"] = "因战事再起，",
            ["reason_target_lost"] = "战事已了，重定方针：",
            ["reason_peacetime"] = "承平已久，",
            ["reason_great_expedition_expired"] = "大远征已持续三年，",
        // **2026-09-28**：方针到期复核（各档位期限通用）
        ["term_policy_review"] = "方针复核",
        ["reason_policy_expired"] = "{0} 已到期限，",
        // **2026-09-28**：目标达成 ⇒ 停战复核（会期名 / 原因 / 问询 / 播报）
        ["term_peace_review"] = "停战复核",
        ["reason_objective_reached"] = "既定目标已全部搞定（{0}），",
        ["peace_q_title"] = "停战复核",
        ["peace_q_head"] = "{0}：既定目标已**全部搞定**",
        ["peace_q_sub"] = "御前会议议题：**是否就此停战？**",
        ["peace_q_foot"] = "停战＝引用原版停战裁定；继续＝保留既定目标与现方针。",
        ["peace_q_yes"] = "停战",
        ["peace_q_yes_hint"] = "引用原版停战裁定",
        ["peace_q_yes_detail"] = "调用原版停战裁定（本 MOD 不另拟赔款条款）；停战后既定目标清单清空。",
        ["peace_q_no"] = "继续作战",
        ["peace_q_no_hint"] = "保留既定目标",
        ["peace_q_no_detail"] = "维持现方针，目标继续保留；想改目标可主动开御前会议（目标更新后会再复核一次）。",
        ["peace_q_confirm"] = "确认",
        ["notify_peace_made"] = "御前会议决定停战：{0} 与 {1} 已停战（既定目标达成）。",
        ["notify_peace_kept"] = "御前会议决定继续对 {0} 作战（既定目标保留）。",
        ["notify_council_pending"] = "会议已挂起：当前所在界面不能开会（多半在据点菜单里），回到大地图后会自动开议。",
        // **2026-09-30**：停战复核 · 玩家参与（封臣游说）——变更案《停战复核参与感》C 条
        ["peace_lobby_title"] = "停战复核 · 军议",
        ["peace_lobby_head"] = "{0}：既定目标已**全部搞定**",
        ["peace_lobby_sub"] = "君主将就**是否停战**征询各家意见；你可在会上**游说**主战或主和。",
        ["peace_lobby_foot"] = "游说按**家族影响力**加权计入票决，最终仍由君主决断。想扩大战事，可在随后的圆桌会议上提案升档。",
        ["peace_lobby_yes"] = "主和",
        ["peace_lobby_yes_hint"] = "见好就收，游说停战",
        ["peace_lobby_yes_detail"] = "你的家族票将计入**停战派**（权重＝影响力×2）：既定目标已达成，见好就收。",
        ["peace_lobby_no"] = "主战",
        ["peace_lobby_no_hint"] = "继续打下去，游说扩大",
        ["peace_lobby_no_detail"] = "你的家族票将计入**主战派**（权重＝影响力×2）；随后可在圆桌会议上提案**升档**（骚扰→袭击→远征→大远征）。",
        ["peace_lobby_confirm"] = "记录我的态度",
        ["peace_lobby_skip"] = "不表态",
        ["notify_peace_lobby_war_lost"] = "你的**主战**游说未获采纳：御前会议决定与 {0} 停战。",
        ["notify_peace_lobby_peace_lost"] = "你的**主和**游说未获采纳：御前会议决定继续对 {0} 作战。",
        // **2026-09-30 第二轮**：计票 → 分流（战占多／和占多交君主）＋ 否决众议的代价（按政体）
        ["peace_q_tally"] = "（众议：主战 {0} / 主和 {1}）",
        ["peace_veto_cost"] = "否决众议的代价（按「{2}」政体）：影响力 −{0}、主和派离心 +{1}",
        ["notify_peace_war_majority"] = "众议**主战占多**（主战 {0} vs 主和 {1}）⇒ 本届不再议停战，方针照旧。",
        ["notify_peace_vetoed_by_ruler"] = "{0} 君主**否决**了主和的众议（主战 {1} vs 主和 {2}）——继续作战。",
        ["peace_reason_vetoed_majority"] = "否决主和的众议（主战 {0} vs 主和 {1}）",
        // **2026-10-01 交叉审核修复**：取消≠否决（P1-8）／玩家与 AI 同门槛（P1-9）
        ["peace_q_later"] = "稍后再议",
        ["peace_veto_gate"] = "你的家族影响力 {0} 不足以压过主和派（需 ≥ {1}）⇒ 无法否决众议",
        ["notify_peace_postponed"] = "停战复核已留待**稍后再议**：问题保留，下次会议开场会再问你。",
            ["reason_manual"] = "应召御前会议，",
            ["notify_foreign_council"] = "{0} 召开{1}：{2}{3}。",
            ["foreign_strategy_with_target"] = "决议「{0}」，以{1}为矛头直指 {2}",
            ["foreign_strategy"] = "决议「{0}」",
            // —— 圆桌会议过场字幕（2026-09-13 批次 2b） ——
            ["scene_rt_title"] = "{KINGDOM}开启{YEAR}年{SEASON}{DAY}日的战略圆桌会议",
            ["scene_rt_continue"] = "点击继续",
            ["season_spring"] = "春季",
            ["season_summer"] = "夏季",
            ["season_autumn"] = "秋季",
            ["season_winter"] = "冬季",
            // —— 政治生态引擎层：私盟 / 派系 / 训示（2026-09-13 批次 2b）——
            // 这些此前直接写在 RoundtableEngine.ClanPolitics.cs 里，既随 Notify 弹给玩家，
            // 也作为界面置灰原因显示。逻辑判据与显示文案共用一处，故与界面同源。
            ["notify_pact_formed_player"] = "[私盟] {0} 与你的家族缔结盟约——议会上会互相背书。",
            ["notify_pact_formed_realm"] = "[私盟] {0} 与 {1} 缔结盟约（本国）。",
            ["notify_pact_formed_self"] = "[私盟] 你已与 {0} 缔结盟约——议会上会互相背书。",
            ["notify_pact_broken_self"] = "[私盟] 你已解除与 {0} 的盟约，对方颇为不满。",
            ["notify_pact_block"] = "[私盟] {0}",
            ["notify_faction_join_new_leader"] = "[派系] {0} 加入 {1} 一派，并成为新首领。",
            ["notify_faction_join"] = "[派系] {0} 加入以 {1} 为首的派系。",
            ["notify_faction_realm_new"] = "[派系] {0} 与 {1} 结为新派系，以 {0} 为首。",
            ["notify_faction_block"] = "[派系] {0}",
            ["notify_faction_player_join_leader"] = "[派系] 你已入伙，并凭影响力成为该派新首领（原首领 {0}）。",
            ["notify_faction_player_join"] = "[派系] 你已加入以 {0} 为首的派系。",
            ["notify_faction_player_form_self_leader"] = "[派系] 你与 {0} 结为新派系，由你为首。",
            ["notify_faction_player_form_other_leader"] = "[派系] 你与 {0} 结为新派系，以 {0} 为首。",
        // —— **派系抖动治理**（2026-09-27）：退出 / 解散 / 首领更替 三条播报 ——
        //    此前这三件事**只写日志**（且退出还是"详细日志"级），玩家在游戏里感知不到派系在变，
        //    正是"派系存在感差"的显示侧原因之一（见 `docs/design/变更案-2026-09-27-派系立场体系.md` §九）。
        ["notify_faction_leave"] = "[派系] {0} 退出了以 {1} 为首的派系（{2}）。",
        ["faction_leave_relation"] = "与首领关系转差",
        ["faction_leave_stance"] = "与派系立场不合",
        ["notify_faction_dissolve"] = "[派系] 以 {0} 为首的派系解散了：{1}",
        ["faction_gone_leader"] = "首领已亡、无人接班",
        ["faction_gone_split"] = "与首领反目者众，内部分裂",
        ["notify_faction_new_leader"] = "[派系] 以 {0} 为首的派系改由 {1} 领头。",
        // —— **派系立场标签 + 纪律档位**（2026-09-27 派系立场体系 ⑤）——
        //    标签是**三轴拼短语**（拍板 7：不显式命名"激进/保守/中立"，让立场自然聚类）；
        //    纪律三档是"凝聚力"的可读化（≥70 强制 / 40~69 半强制 / <40 自由）。
        ["stance_pol_split"] = "分权",
        ["stance_pol_central"] = "集权",
        ["stance_mil_war"] = "主战",
        ["stance_mil_hold"] = "守成",
        ["stance_eco_bid"] = "出价",
        ["stance_eco_merit"] = "功绩",
        ["stance_mid"] = "中庸",
        ["discipline_strict"] = "强制纪律",
        ["discipline_half"] = "半强制",
        ["discipline_free"] = "各凭本心",
        // —— 政体改革被派系阻挠（④-3）——
        ["gov_block_faction_opposed"] = "朝中多数派系反对这个方向（{0}/{1} 派）——改革推不动",
            ["notify_directive_block"] = "[训示] {0}",
            ["notify_directive_no_leader"] = "[训示] 该派首领已不复存在，无从训示。",
            ["notify_directive_declined"] = "[训示] 你令 {0} 一派「{1}」，对方婉拒了——交情（{2}）还不足以开这个口。",
            ["notify_directive_obey_moved"] = "[训示] {0} 领命：一派即日起「{1}」，{2} 支部队已依令而动。",
            ["notify_directive_obey"] = "[训示] {0} 领命：一派即日起「{1}」。",
            ["notify_directive_revoked"] = "[训示] 已收回对 {0} 一派的「{1}」训示。",
            ["directive_aggressive"] = "主动出击",
            ["directive_defensive"] = "固守本土",
            ["directive_none"] = "无训示",
            ["politics_block_no_data"] = "本国尚无政治生态数据",
            ["politics_block_at_war"] = "国在战中，此刻不谈私盟",
            ["politics_block_ruler_no_faction"] = "你是君主，本就不该结党——派系是冲着君主来的",
            ["politics_block_already_in_faction"] = "你已在某个派系之中，先退出再说",
            ["politics_block_pact_self"] = "不能与自己结盟",
            ["politics_block_faction_self"] = "不能与自己结派",
            ["politics_block_pact_no_leader"] = "{0} 已无族长，无从结约",
            ["politics_block_faction_no_leader"] = "{0} 已无族长，无从结派",
            ["politics_block_not_in_realm"] = "{0} 已不在本国",
            ["politics_block_pact_exists"] = "你与 {0} 已有盟约在身",
        ["politics_block_pact_full"] = "你已有 {0} 份盟约（私盟上限 {1} 家）——先撕毁一份再谈",
        ["politics_block_pact_target_full"] = "{0} 的盟约已达上限（{1} 家），轮不到与你结新盟",
            ["politics_block_pact_relation"] = "你与 {0} 的关系为 {1}，低于 {2}，谈不成",
            ["politics_block_pact_influence"] = "影响力不足（需 {0}，现有 {1}）",
            ["politics_block_pact_gold"] = "第纳尔不足（需 {0}，现有 {1}）",
            ["politics_block_faction_ruling"] = "{0} 是统治家族，不与臣下结派",
            ["politics_block_faction_relation"] = "你与 {0} 的关系为 {1}，低于结派所需 {2}",
            ["politics_block_faction_full"] = "以 {0} 为首的派系已满（{1} 家）",
            ["politics_block_faction_rival"] = "你与派系领袖 {0} 已反目（低于 {1}），入不了这一派",
            ["politics_block_directive_not_ruler"] = "只有君主能训示派系——你是封臣，结党才是你的路数",
            ["politics_block_directive_no_faction"] = "本国眼下没有派系，无从训示",
            ["politics_members_none"] = "（已无成员）",
            ["politics_member_sep"] = "、",
            ["clan_name_unknown"] = "无",
            // —— 协防请求引擎：威胁描述 / 代价文案 / 玩家提示（2026-09-13 批次 2b）——
            ["defense_threat_unknown"] = "威胁不明",
            ["defense_no_enemy_army"] = "暂无敌军军团在附近",
            ["defense_some_lord"] = "某领主",
            ["defense_enemy_realm"] = "敌国",
            ["defense_threat_desc"] = "{0} 的 {1} 率军团逼近（约 {2:F0} 里）",
            ["defense_fallback_settlement"] = "据点",
            ["defense_fallback_clan"] = "某家族",
            ["defense_fallback_provider"] = "友邻家族",
            ["defense_cost_no_royal_militia"] = "无（王室无兵可调）",
            ["defense_cost_requester_cannot_pay"] = "无（请求方付不起）",
            ["defense_will_hostile_refusal"] = "敌对派系：不愿驰援（道不同）",
            ["politics_block_pact_taint_relation"] = "「{0}」背盟污点在身：与之结盟须关系 ≥{2}（你 {1}）—— 污点者门槛上浮",
            ["politics_block_pact_taint_honor"] = "「{0}」是名节之士，不愿与背盟者结盟（荣誉主导画像）",
            ["grace_title"] = "恩典",
            ["grace_head"] = "君主之惠，可施亦可夺",
            ["grace_sub"] = "三跳内完成：议事单 → 恩典屏 → 确认",
            ["grace_foot"] = "选中一行查看代价；置灰项点开有原因",
            ["grace_agenda"] = "恩典",
            ["grace_agenda_hint"] = "赦 / 赏",
            ["grace_agenda_detail"] = "赦免（清不忠）／赏赐（资金）；夺档与封地档下一版",
            ["grace_row_pardon"] = "{0} · 赦免",
            ["grace_hint_pardon"] = "影响力 {0} ＋ 金 {1} ⇒ 不忠清零，关系 +{2}",
            ["grace_detail_pardon"] = "{0} 当前不忠 {1}；赦免后归零并留痕",
            ["grace_row_reward"] = "{0} · 赏金 {1}",
            ["grace_hint_reward"] = "君主付 {0} ⇒ 关系 +{1}",
            ["grace_detail_reward"] = "该家君恩累计 {0}（窗口 720 天）",
            ["grace_row_fief"] = "{0} · 赏/夺封地",
            ["grace_hint_fief_locked"] = "需原生划拨链路",
            ["grace_reason_next_version"] = "本版暂未开放（下一版）",
            ["grace_reason_disabled"] = "恩典未启用（MCM 开关）",
            ["grace_reason_ruling"] = "不可对统治家族自己施恩",
            ["veto_marriage_refused"] = "[否决] {0} 婉拒了赐婚（关系 −{1}）",
            ["veto_pact_refused"] = "[否决] {0} 婉拒与您缔结私盟（关系 −{1}）",
            ["veto_absorb_refused"] = "[否决] {0} 婉拒加入本派系（关系 −{1}）",
            ["veto_forge_refused"] = "[否决] {0} 婉拒与您结派（关系 −{1}）",
            ["politics_disc_notify"] = "[派系] 派系纪律定为「{0}」（凝聚力下限 {1}）",
            ["politics_align_disc_floor_free"] = "选定即取消下限（凝聚力随派内分歧自然衰减）。",
            ["politics_align_disc_floor"] = "选定即把凝聚力下限设为 {0}。",
            ["politics_align_disc_eff_free"] = "各凭本心：动员加成按个人立场计（派系只是名分）。",
            ["politics_align_disc_eff_half"] = "半强制：动员加成按派系与个人立场的平均计。",
            ["politics_align_disc_eff_strict"] = "强制纪律：动员加成按派系立场计（成员个人立场不计）。",
            ["politics_align_disc_note"] = "纪律决定动员加成用谁的立场：强制＝派系立场；半强制＝派系与个人取平均；自由＝个人立场。",
            ["politics_align_disc"] = "派系纪律",
            ["politics_sta_member_row_leader"] = "影响力 {0}（领袖）",
            ["politics_sta_no_others"] = "本国暂无其他派系。",
            ["politics_sta_line_directive"] = "当前训示：「{0}」，还剩 {1} 天。",
            ["politics_sta_line_leader"] = "领袖家族是「{0}」，家族领袖是「{1}」。",
            ["politics_sta_line_stance"] = "本派系立场：政治「{0}」、军事「{1}」、经济「{2}」；纪律「{3}」（凝聚力 {4}／从属 {5}）。",
            ["politics_absorb_none"] = "[派系] 本国已无「无派」贵族家族可吸收",
            ["politics_absorb_row_detail"] = "吸收后本派系 +1 家；领袖仍按影响力最高者。",
            ["politics_absorb_row_ok"] = "可吸收",
            ["politics_absorb_ok"] = "吸收",
            ["politics_absorb_head"] = "从本国「无派」贵族家族里挑一家拉进本派系（已在派中的家族不在此列）",
            ["politics_absorb_title"] = "派系控制 · 吸收家族",
            ["notify_faction_absorb"] = "[派系] {0} 已加入以 {1} 为首的派系",
            ["politics_block_absorb_in_faction"] = "{0} 已在以 {1} 为首的派系之中",
            ["politics_block_absorb_not_leader"] = "只有本派系领袖（或君主）能主持吸收",
            ["politics_block_absorb_no_faction"] = "你不在任何派系里",
            ["m2text_close"] = "关闭",
            ["m2text_foot"] = "按「关闭」或 ESC 返回",
            ["politics_ord_notify_prop_fail"] = "[派系建议] 未提交：当前不满足条件",
            ["politics_ord_notify_prop"] = "[派系建议] 已提交：{0} → {1}（待领袖裁决）",
            ["politics_ord_notify_row"] = "[派系命令] {0} → {1}｜遵从：{2}｜未动：{3}",
            ["politics_word_none"] = "无",
            ["politics_list_sep"] = "、",
            ["politics_rep_ok"] = "关闭",
            ["politics_rep_hint"] = "点进去看全表：本派系 · 成员 · 他派态度",
            ["politics_rep_title"] = "派系现状（全表）",
            ["politics_sta_advice_none_new"] = "暂无待裁决建议（成员提建议后由你拍板）",
            ["politics_sta_attitude_row_s"] = "距离 {0}｜{1}｜{2}",
            ["politics_sta_advice_line"] = "【待裁决】{0} 的建议：{1} → {2}（第 {3} 天）",
            ["politics_ord_k_raid"] = "机动攻击",
            ["politics_ord_k_defend"] = "领土防御",
            ["politics_ord_k_attack"] = "主动出击",
            ["politics_align_eco_p1"] = "出价：角逐中可被收买（金钱能左右）",
            ["politics_align_eco_0"] = "中庸：角逐中不偏不倚",
            ["politics_align_eco_m1"] = "功绩：角逐中拒绝收买（只看功绩）",
            ["politics_align_mil_p1"] = "主战：防务支援有惩罚（求援更难获准）",
            ["politics_align_mil_0"] = "中庸：防务支援无修正",
            ["politics_align_mil_m1"] = "守成：防务支援有加成（求援更容易获准）",
            ["politics_align_pol_p1"] = "分权：支持「立族」动议（权力稀释给各家）",
            ["politics_align_pol_0"] = "中庸：立族动议上弃权",
            ["politics_align_pol_m1"] = "集权：反对「立族」动议（权力越集中越好）",
            ["politics_align_note"] = "三轴与他派的距离越大，越易被判敌对、越难亲近。",
            ["politics_align_cur"] = "（当前）",
            ["politics_align_ok"] = "确认",
            ["politics_align_now"] = "当前：{0}",
            ["politics_ctl_shrink_head"] = "缩小 · 选要踢出的家族（领袖除外）",
            ["politics_ctl_shrink_none"] = "派系里只有领袖家族，无人可踢",
            ["politics_ctl_align_head"] = "选中一行，再选挡位：政治/军事/经济各三挡、派系纪律三档；每挡都写明反应",
            ["politics_ctl_align_none"] = "我不在任何派系里",
            ["politics_ctl_align_row"] = "当前 {0} ⇒ 点后 {1}",
            ["politics_align_pol"] = "政治",
            ["politics_align_mil"] = "军事",
            ["politics_align_eco"] = "经济",
            ["politics_block_next_version"] = "本版暂未开放（下一版）",
            ["politics_ctl_title"] = "派系控制",
            ["politics_ctl_head"] = "扩大 / 缩小 / 定位调整（改本派系三标签）",
            ["politics_ctl_detail"] = "派系控制：吸收或踢出家族、调整派系定位。",
            ["politics_ctl_ok"] = "选择",
            ["politics_ctl_grow"] = "扩大（吸收家族）",
            ["politics_ctl_grow_hint"] = "把新家族拉进派系",
            ["politics_ctl_grow_detail"] = "沿用结派判据：关系门槛、名额与开关。",
            ["politics_ctl_shrink"] = "缩小（踢出家族）",
            ["politics_ctl_shrink_hint"] = "把不想要的家族清出派系",
            ["politics_ctl_shrink_detail"] = "踢出会关系下跌（−25）并双向留痕。",
            ["politics_ctl_align"] = "定位调整（三标签）",
            ["politics_ctl_align_hint"] = "三标签 ＋ 纪律",
            ["politics_ctl_align_detail"] = "改派系立场三标签（政治/军事/经济）与派系纪律（各凭本心／半强制／强制）。",
            ["politics_ord_title"] = "派系命令",
            ["politics_ord_head"] = "选目标 → 当场确认下达（领袖直接生效；成员写建议）",
            ["politics_ord_head_member"] = "选目标 → 提交**建议**（须领袖确认才执行）",
            ["politics_ord_ok"] = "下达",
            ["politics_ord_member_hint"] = "我是成员：下达后的落点是**建议**，须领袖确认",
            ["politics_ord_no_enemy"] = "当前没有交战国",
            ["politics_ord_attack"] = "主动出击",
            ["politics_ord_attack_hint"] = "交战国 {0} 个｜拉军团进攻（优先派系内家族部队）",
            ["politics_ord_attack_detail"] = "以交战国的城市与城堡为目标，集结进攻（围城）。",
            ["politics_ord_defend"] = "领土防御",
            ["politics_ord_defend_hint"] = "我方城市与城堡｜守土集结",
            ["politics_ord_defend_detail"] = "以我方城市与城堡为目标，集结防守。",
            ["politics_ord_raid"] = "机动攻击",
            ["politics_ord_raid_hint"] = "骚扰：以劫掠目标下属村落为主",
            ["politics_ord_raid_detail"] = "以交战国的城市与城堡为参照，转入对其下属村落的劫掠。",
            ["politics_ord_tgt_hint"] = "现属 {0}",
            // **2026-10-07 标题规范**：这两个键**只留"命令类型"**（首段与"派系命令"由调用处拼接，
            // 保证 `一级 · 派系命令 · 类型` 三段且不重复）—— 原先自带" · 选目标（…）"，直接拼会变四段。
            ["politics_ord_tgt_attack_title"] = "主动出击",
            ["politics_ord_tgt_defend_title"] = "领土防御",
            ["politics_ord_tgt_attack_detail"] = "选定即下达：军团向该据点集结进攻。",
            ["politics_ord_tgt_defend_detail"] = "选定即下达：部队向该据点集结防守。",
            ["politics_sta_title"] = "派系现状",
            ["politics_sta_head"] = "成员 / 他派态度 / 待裁决建议（仅领袖）",
            ["politics_sta_ok"] = "确认",
            ["politics_sta_read_hint"] = "点进去看全表（本派系 · 成员 · 他派态度）",
            ["politics_sta_members"] = "【成员】派系内家族状态：",
            ["politics_sta_member_row"] = "影响力 {0}｜与我关系 {1}",
            ["politics_sta_leader"] = "（领袖）",
            ["politics_sta_attitudes"] = "【立场】本国各派系对本派系：",
            ["politics_sta_attitude_row"] = "距离 {0}｜{1}",
            ["politics_sta_hostile"] = "敌对",
            ["politics_sta_close"] = "亲近",
            ["politics_sta_neutral"] = "一般",
            ["politics_sta_advice"] = "待裁决建议",
            ["politics_sta_advice_hint"] = "来自 {0}：进入确认或驳回",
            ["politics_sta_advice_detail"] = "通过 ⇒ 成为派系正式方针；驳回 ⇒ 清位并留痕。",
            ["politics_sta_advice_none"] = "仅领袖可裁决",
            ["politics_sta_advice_none_hint"] = "（仅领袖可见此条目）",
            ["politics_sta_advice_none_detail"] = "成员提交命令建议后，会出现在这里等你确认。",
            ["pact_kind_military_hint"] = "协防优先、军团影响力 ×0.5",
            ["pact_kind_economic_hint"] = "角逐桌上对方免费让位",
            ["pact_kind_political_hint"] = "提案在议会的支持度加成",
            ["pact_pick_kind_head"] = "第一步：选**缔结哪一类**",
            ["pact_pick_kind_ok"] = "下一步",
            ["pact_kind_military"] = "军事协定",
            ["pact_kind_economic"] = "经济协定",
            ["pact_kind_political"] = "政治协定",
            ["pact_reason_disabled"] = "私盟深化未启用（MCM 开关）",
            ["pact_reason_badpair"] = "对象不合法",
            ["pact_reason_exists"] = "两家已有私盟（同一对只留一份）",
            ["pact_reason_full"] = "{0} 的私盟份额已满（2/2）",
            ["pact_reason_cool"] = "背信未冷：还需 {0} 天",
            ["match_reason_no_bride"] = "皇室无可婚女性",
            ["match_reason_no_groom"] = "该家无可婚成员",
            ["match_reason_relation"] = "关系 {0} 低于门槛（需 ≥{1}）",
            ["grace_reason_clean"] = "该家清白，无忠可赦",
            ["grace_reason_no_leader"] = "该家无族长",
            ["grace_reason_influence"] = "影响力不足（需 {0}，现有 {1}）",
            ["grace_reason_gold"] = "第纳尔不足（需 {0}，现有 {1}）",
            ["notify_pact_broken"] = "[私盟] {0} 撕毁了与 {1} 的盟约 —— {2}",
            ["592"] = "",
            ["defense_cost_hostile_refusal"] = "敌对派系直拒 —— 无兵可派",
            ["obedience_reason_faction_pushthrough"] = "君主不顾派系反对照推（君威压派）",
            ["obedience_reason_royal_intake_refused"] = "拒受皇室吸纳（回绝皇室赐婚 ＝ 宣告不忠）",
            ["pact_reason_same_kind"] = "{0} 已有同一类型的私盟（{1}）：按类型排他，不能重复签",
            ["obedience_reason_abdication_failed"] = "逼宫君主失败（政变有代价：刺王杀驾）",
            ["defense_cost_none_sent"] = "无（无人出兵）",
            ["defense_part_line"] = "{0} 收 {1}",
            ["defense_part_sep"] = "；",
            ["defense_notify_reinforce"] = "[协防] {0} 出兵 {1} 名驰援 {2} 的「{3}」（收 {4}）。",
            ["defense_notify_deny_player"] = "你驳回了 {0} 对「{1}」的协防请求；与对方关系 -{2}。",
            ["defense_cost_own_land"] = "无（本家领地，代价由自家承担）",
            ["defense_notify_proactive"] = "你为「{0}」调拨了守备：自 {1} 座王室城池征调 {2} 名民兵；代价：{3}。",
            ["defense_cost_pay_mixed"] = "{0} 第纳尔 + {1} 影响力",
            ["defense_pay_unpayable"] = "无（请求方无法支付）",
            // —— 分封引擎：玩家提示 / 受封缘由 / 退赛缘由（2026-09-13 批次 2b）——
            // 受封缘由（grant_reason_*）由调用方解析后作为"显示文案"传入 GrantFree，
            // 御前会议 UI 侧亦沿用同一语义（传 fief_council_grant_source 的解析结果）。
            // —— 不忠越线：失申领 / 失竞标资格（2026-09-16 裁定，门槛与褫夺同源）——
            ["fief_notify_claim_blocked_disloyal"] = "[分封] 你的家族不忠已达 {0}，君主不再受理申领。封地此后只能由君主恩赐。",
            ["fief_notify_bid_blocked_disloyal"] = "[分封] 你的家族不忠已达 {0}，已无竞标资格。",
            ["fief_notify_grant_no_land_disloyal"] = "[分封] 你的家族不忠越线，而 {0} 名下已无地可赐，本次不予分封。",
            ["fief_notify_grant_lowest_disloyal"] = "[分封] 因你的家族不忠，{0} 未赐「{2}」，改赐王室评估价最低的「{1}」。",
            ["fief_council_claim_blocked_hint"] = "不忠 {0}：无权申领",
            ["fief_council_claim_blocked_detail"] = "你的家族不忠已达 {0}（门槛 {1}），君主不再受理申领；封地此后只能由君主恩赐，且只给王室评估价最低的一座。",
            ["fief_notify_claim_rejected"] = "[分封] {0} 驳回你对「{1}」的申领（与君主关系 {2}，需 {3}）。",
            ["fief_notify_granted_player"] = "[分封] {0} 将「{1}」赐予你的家族（{2}）。",
            ["grant_reason_merit"] = "论功行赏",
            ["grant_reason_approved_claim"] = "批准了你家族的申领",
            ["grant_reason_contest_win"] = "角逐胜出",
            ["fief_withdraw_same_faction"] = "与 {0} 同属一派，主动让位",
            ["fief_withdraw_relation"] = "与 {0} 关系甚好（{1}），主动让位",
            ["fief_withdraw_buyout"] = "被 {0} 以 {1} 第纳尔收买",
            ["fief_withdraw_pact"] = "与 {0} 有私盟，私盟让位",
            // —— 叛国处置（StateManager）：玩家被封地时的播报（2026-09-13 批次 2b）——
            ["notify_treason_confiscated"] = "[叛国] 你的「{0}」被 {1} 剥夺——不忠过甚的代价。",
            // —— prefab 静态标签（原写死在 GUI/Prefabs/*.xml 的 Text="" 里，改由代码注入）——
            ["m2_band_id"] = "本我",
            ["m2_band_ego"] = "自我",
            ["m2_band_superego"] = "超我",
            ["m2_card_row_header"] = "国情",
            ["m2_keypad_backspace"] = "退格",
            ["m2_keypad_clear"] = "清空",
            // —— 存档条目（ViolationEntry）与品牌名（2026-09-13 批次 2c）——
            // ViolationEntry 改为「key + 参数」存储，渲染时按当前语言拼装；
            // 参数本身也可能是 key（如分封理由），由 ViolationEntry 递归解析。
            ["violation_fief_grant"] = "分封：{0}",
            ["fief_reason_claim_rejected"] = "申领领地被君主驳回",
            ["fief_reason_loan_overdue"] = "军功贷款逾期未还",
            ["violation_disloyalty"] = "不忠值达 {0}（与统治家族关系 {1}，{2}）",
            ["violation_at_war"] = "交战中",
            ["violation_at_peace"] = "和平",
            ["violation_confiscate"] = "图谋不轨，被剥夺「{0}」",
            // **2026-11-01 战功待偿**：君主保留满 5 年、按季转不忠。
            ["violation_fief_hoarded"] = "封地久留王室：{0}",
            // 立功减项（2026-09-16）：与上面几条"过失加分"相对，这两条是**扣分**，
            // 让"参战出力"在明细里看得见——此前它根本不存在。
            ["violation_merit_siege"] = "参战攻城「{0}」，忠勤抵过",
            ["violation_merit_top"] = "攻城战功第一「{0}」，忠勤抵过",
            ["violation_reform"] = "政体改革（{0} → {1}）",
        // **2026-10-01**：协防的**两个方向**补上流水键（P2-2 —— 原先只改数值、不写来由）
        ["violation_defense_denied"] = "协防请援被驳回：「{0}」",
        ["violation_merit_reinforce"] = "驰援「{0}」，忠勤抵过",
        // **2026-10-01**：自绘界面去硬编码中文（P3 §6.3）——补 4 键
        ["m2_head_spirit"] = "国家精神 {0}",
        ["m2_head_wealth"] = "财力：影响力 {0} / 第纳尔 {1}",
            // 品牌名：MOD 自绘内容的署名（Harmony 补丁说明行经 RoundtableConstants.ModName 转发）。
            // 注意：MCM 面板标题**不**走这里——它走游戏本地化键 crt_panel_title（见 RoundtableSettings）。
            ["mod_name"] = "卡拉迪亚圆桌会议",

            // ── 家族会议（2026-09-21 · 变更案《两级会议体系》§3.4）──────────────
            // 家事在族内定：族长决断、成员表态仅展示。键名统一 clаn_/clan_agenda_ 前缀。
            ["clan_meeting_title"] = "家族会议 · 议事单",   // **2026-10-07 标题规范**：补二段（与"御前会议 · 议事单"对称）
            ["clan_meeting_hint"] = "家事在族内定：族长决断，成员表态仅供参考",
            ["clan_meeting_footnote"] = "选中一项议事，再按「族长决断」定夺。",
            ["clan_meeting_confirm"] = "族长决断",
            ["clan_meeting_cancel"] = "今日不议",
            ["clan_meeting_none"] = "族中暂无可议之事",
            ["clan_meeting_no_one"] = "  「族中人手单薄，此次由族长独断」",
            ["clan_meeting_no_one_short"] = "无成员（族长独断）",
            ["clan_meeting_lords_header"] = "家族领主：",
            ["clan_meeting_companions_header"] = "流浪者同伴：",
            ["clan_meeting_stance_row"] = "{0} —— {1}",
            ["clan_meeting_decree_note"] = "（族长决断，成员意见仅供参考）",
            ["clan_meeting_status"] = "{0}：{1} 级 · 影响力 {2} · 封地 {3} · 领主 {4} 人 · 同伴 {5} 人",
            ["clan_meeting_dialog"] = "我想召族中议事。",
            ["clan_stance_agree"] = "赞成",
            ["clan_stance_hold"] = "保留",
            ["clan_stance_oppose"] = "反对",
            ["clan_agenda_politics"] = "私盟与派系",
            ["clan_agenda_pact"] = "私盟",
            ["clan_agenda_pact_hint"] = "只看与办私盟：缔结 / 解除",
            ["clan_agenda_pact_detail"] = "私盟是两家的私下约定（军事／经济／政治三选一，每家最多两份）。",
            ["clan_agenda_faction"] = "派系",
            ["clan_agenda_faction_hint"] = "看派系全貌；训示或建议",
            ["clan_agenda_faction_detail"] = "派系让几家抱成集团：领袖可训示，成员可提建议。",
            ["clan_agenda_found"] = "立族动议",
            ["clan_agenda_found_hint"] = "分出族人另立新族（须君主批封地）",
            ["clan_agenda_found_detail"] = "分家是家事：由族长定夺是否分出成员另立门户。但新族要占一块封地，那属国事——动议通过后仍须上御前会议，由君主批准并指定封地。",

            // ── 立族动议链（2026-09-21 · P3a · 《两级会议体系》§3.5 / §6.3）──────────
            // 第一级在**家族会议**（选人 → 产出动议），第二级在**御前会议**（批准 ＋ 指定封地 / 否决）。
            // ⚠️ 真正建族（`Found()` 装配序列）是 P3b 的事——本批批准后只把动议推到"已批准待执行"。
            ["clan_found_pick_title"] = "指定分家人手",
            ["clan_found_pick_head"] = "择同伴或族人随新族开枝散叶。所选者本人、及其同族配偶与子女，将一并迁入新族；选中的若是已婚女性，由她的丈夫出任新族长。",
            ["clan_found_pick_sub"] = "可多选；至少指定一人",
            ["clan_found_pick_footnote"] = "勾选要带走的人，再按「产出动议」。立族的代价二择一：要么由你家拆出一块自家封地，要么向新族输纳 {0} 第纳尔立族钱。是否准拆、封地由谁出，都由御前会议的君主定夺。",
            ["clan_found_pick_confirm"] = "产出动议",
            ["clan_found_motion_created_fief"] = "动议已产出（随迁 {0} 人）：家主议拆自家封地「{1}」。{2}",
            ["clan_found_motion_created_gold"] = "动议已产出（随迁 {0} 人）：无地可拆，由你家出 {1} 第纳尔立族钱、封地请君主划。{2}",
            // ── 受理排期（2026-09-25 二次订正）：受理与御前会议解耦后，回执**必须带"何时给答复"**，
            //    否则"提了没人管"会以另一种形式回来（用户反馈："提动议以后等了三天没反应"）。
            ["motion_schedule_ai"] = "君主将于 **{0} 天后（第 {1} 天）**裁决——**不必等御前会议**（和平期照来）。",
            ["motion_schedule_ruler"] = "这条动议由**你在御前会议**上裁决（AI 不代行）。",
            ["motion_schedule_no_kingdom"] = "你家尚未入国 ⇒ **暂无君主可裁**，入国后即会送上。",
            ["clan_found_fief_pick_title"] = "点出要拆的自家封地",
            ["clan_found_fief_pick_head"] = "新族要有立足之地。先在家内定下打算拆出哪一块——这块地须是你家自己的城镇或城堡。是否准其拆，由御前会议的君主定夺。",
            ["clan_found_fief_pick_sub"] = "选中一块自家封地（或改走钱轨）",
            ["clan_found_fief_pick_footnote"] = "选中即为「家主提议」，动议会带着这块地上御前会议：君主可以准其拆（你家出地、不出钱），也可以不准而改由他划一块地、由你家出 {0} 第纳尔立族钱。",
            ["clan_found_fief_pick_confirm"] = "就拆这块",
            ["clan_found_fief_row_hint"] = "你名下",
            ["clan_found_fief_row_detail"] = "{0}：拟拆出给新族。",
            ["clan_found_pay_gold"] = "不拆地，改出立族钱",
            ["clan_found_pay_gold_hint"] = "由你家出 {0} 第纳尔，封地请君主划",
            ["clan_found_pay_gold_detail"] = "不拆自家封地，改为由你家向新族输纳 {0} 第纳尔立族钱；封地由君主从他名下划一块。",
            ["clan_found_no_qualify"] = "无法提起立族动议：雇佣军服役期内不得立族（立族须先入国）。",
            ["clan_found_no_companion"] = "无法提起立族动议：队伍里没有可指派的同伴，家族里也没有可外放的成年族人。",
        ["clan_found_no_family"] = "无法提起立族动议：迁走这户人之后，你家就再没有完整家庭了（立族后源家族至少要留下一户夫妻）。",
        // **2026-10-25 用户口径**：每个家族只允许一次立族（控制大后期的新家族数量）。
        ["clan_found_clan_limit"] = "无法提起立族动议：本家族已经立过一次族（每个家族只允许一次立族）。",
        ["clan_found_motion_pending"] = "无法提起立族动议：本家族已有一条立族动议在待批，请等它裁决后再议。",
        // —— 立族：成立公告 ＋ **初始关系态度五档**（2026-09-27 用户拍板）——
        //    公告第 6 项 = 新家族**对玩家家族的态度**（用户口径：不必长篇，提这一句就够）。
        ["notify_clan_founded"] = "[立族] {0} 的「{1}」自立门户——由「{2}」分家，族长 {3}，封地「{4}」｜对你家的态度：**{5}**。",
        ["attitude_hate"] = "仇恨",
        ["attitude_hostile"] = "敌视",
        ["attitude_neutral"] = "中立",
        ["attitude_friendly"] = "友善",
        ["attitude_warm"] = "热情",

            // ── 待批动议的审批（2026-09-21 · P3a · 两级链**第二级** · 御前会议）──────────
            // 君主在此批准（并**指定封地**）或否决。⚠️ 本批批准后只转"已批准待执行"，
            // 真正建族是 P3b 的 `Found()`——文案里明说"待执行"，免得被当成"批了没反应"。
            ["privy_agenda_motion"] = "待批动议（{0}）",
            ["privy_agenda_motion_detail"] = "现有 {0} 条待批立族动议。族内已定要分家，这里定的是国事那一半：准不准、准不准拆家主那块地，以及（若不拆）给新族哪一块封地。",
            ["motion_none"] = "眼下没有待批的动议。",
            ["motion_unknown_clan"] = "（已不存在）",
            ["motion_member_gone"] = "（已不在）",
            ["motion_detail"] = "来源：{0}\n提议者：{1}\n提案日：第 {2} 天\n随迁：{3}\n主家提议：{4}",
            ["motion_offer_fief"] = "拆出自家封地「{0}」（主家出地，不出钱）",
            ["motion_offer_gold"] = "无地可拆，愿出 {0} 第纳尔立族钱（封地须由你划）",
            ["motion_row_hint"] = "{0} 人 · 第 {1} 天",
            ["motion_pick_title"] = "待批动议",
            ["motion_pick_head"] = "族中送来了立族动议，请你裁决。动议怎么给新族一块立足之地，全在动议末尾的「主家提议」里。",
            ["motion_pick_sub"] = "选中一条动议",
            ["motion_pick_footnote"] = "选中一条，再按「裁决」。下一屏可选批准或否决。",
            ["motion_pick_confirm"] = "裁决",
            ["motion_pick_cancel"] = "押后再议",
            ["motion_action_title"] = "裁决此动议",
            ["motion_action_sub"] = "批准或否决",
            ["motion_action_footnote"] = "立族的代价二择一：主家出地（拆自家一块封地）或出钱（{0} 第纳尔立族钱）。批准后还要就「地由谁出、主家出不出钱」再定一步；否决则动议作废，族中可再提。",
            ["motion_action_confirm"] = "定夺",
            ["motion_action_cancel"] = "取消",
            ["motion_approve"] = "批准立族",
            ["motion_approve_hint"] = "准其分家；地／钱由哪边出，下一步再定",
            ["motion_approve_detail_fief"] = "准其分家：主家「{0}」提议拆出自家封地「{1}」。下一步你可「准其拆」（主家出地、不出钱），也可「不准而改由你划地」（主家出 {2} 第纳尔立族钱）。",
            ["motion_approve_detail_gold"] = "准其分家：主家「{0}」无地可拆，愿出 {1} 第纳尔立族钱；下一步由你从名下划一块封地给新族。",
            ["motion_approve_poor"] = "暂不可批准：主家「{0}」既拿不出自家封地，也付不起 {1} 第纳尔的立族钱——立族须由主家付出代价（出地或出钱），两样都没有，此议只能搁置。",
            ["motion_reject"] = "否决此议",
            ["motion_reject_hint"] = "动议作废，族中可再提",
            ["motion_reject_detail"] = "驳回这条动议。族中不受冷却限制、随时可再提，你尽可按当下国情裁量。",
            ["motion_split_title"] = "是否准其拆分封地",
            ["motion_split_head"] = "家主提议拆出自家封地「{0}」给新族。准其拆 ⇒ 主家出地、分文不取；不准 ⇒ 改为你从自己名下划一块，主家向新族输纳 {1} 第纳尔立族钱。",
            ["motion_split_sub"] = "准拆或不准拆",
            ["motion_split_footnote"] = "两条走到头都是「批准立族」，差别只在封地由谁出、主家出不出钱：准拆＝主家出地；不准＝你划地、主家出钱。",
            ["motion_split_confirm"] = "定夺",
            ["motion_split_yes"] = "准其拆分",
            ["motion_split_yes_hint"] = "主家出地，不出立族钱",
            ["motion_split_yes_detail"] = "准「{0}」拆出自家封地「{1}」给新族：主家出地、不出钱；动议即转「已批准」并由封地执行立族。",
            ["motion_split_no"] = "不准拆分",
            ["motion_split_no_hint"] = "改为你划地，主家出立族钱",
            ["motion_split_no_detail"] = "不准「{0}」拆自家地：改由你从名下划一块给新族，主家向新族输纳 {1} 第纳尔立族钱。",
            ["motion_fief_title"] = "授封地",
            ["motion_fief_head"] = "从你名下的领地中划一块给新族。新族无地必生后患——故无地可授时不予批准。",
            ["motion_fief_sub"] = "选中一块封地",
            ["motion_fief_footnote"] = "选中即落定：动议转「已批准」，封地随批文一并记下，主家随即向新族输纳 {0} 第纳尔立族钱。",
            ["motion_fief_confirm"] = "就此授封",
            ["motion_fief_row_hint"] = "你名下",
            ["motion_fief_row_detail"] = "{0}：划归新族，作为立族之地。",
            ["motion_no_fief"] = "无法批准：你名下没有可划拨的城镇或城堡。",
            ["motion_done_approved_fief"] = "已批准立族：{0} 的动议过关，准其拆出自家封地「{1}」，主家出地、不出钱。",
            ["motion_done_approved_gold"] = "已批准立族：{0} 的动议过关，封地定为「{1}」，主家出 {2} 第纳尔立族钱。",
            ["motion_done_rejected"] = "已否决 {0} 的立族动议：作废，族中可再提。",
            ["motion_exec_failed"] = "立族动议已批准，但建族执行失败（已整段回滚，未产生新家族）——详情见日志。",

            // ── **AI 君主受理玩家动议**的播报（2026-09-25 订正）────────────────────
            // 背景：玩家是**封臣**时，他家的立族动议由 AI 君主在御前会议受理并**当场执行**。
            // 结果必须回到玩家眼前——否则"提了没人管"的观感照旧（旧版连一条日志都没有，
            // 动议永远停在待批，实测两条：player_faction_26481_6 / player_faction_26489_8）。
            ["motion_ruler_approved_fief"] = "已批准立族：{0} 准你家拆出自家封地「{1}」，新族已立（主家出地、不出钱）。",
            ["motion_ruler_approved_gold"] = "已批准立族：{0} 授封地「{1}」，你家向新族输纳 {2} 第纳尔立族钱，新族已立。",
            ["motion_ruler_rejected"] = "已否决立族：{0} 驳回了你家的立族动议（{1}）——动议作废，族中可再提。",
            ["motion_reason_no_ruler_fief"] = "君主名下没有可划拨的封地",
            ["motion_ruler_expired"] = "立族动议已自动作废：第 {0} 天提出、逾 {1} 天无人裁决——族中可再提（不设冷却）。",
            ["motion_reason_invalidated"] = "动议在落地前复核不通过（随迁名单已过期，或同王国刚成立过新家族）",
            // **2026-10-25**：每族终身一次的专用原因（与泛化的"复核不通过"分开，玩家才知道卡在哪）。
            ["motion_reason_clan_limit"] = "该家族已经立过一次族（每个家族只允许一次立族）",
            ["motion_clan_limit_void"] = "立族动议作废：{0} 已经立过一次族（每个家族只允许一次立族）。",
            ["motion_purge_notice"] = "立族动议已按新规则清理：你先前提出的动议属历史积压，已作废；请在家族会议重新提议。",
        };

        // **英文（En）字典已移入 `Localizer.En.cs`**（2026-10-02 拆分"顶千行类"；本类早为 partial）。
        // 两文件合起来才是完整字典 —— 门禁按 `Localizer*.cs` 通配读取，勿改命名前缀。

        // ── 语言判定：由 MOD 自己的语言旋钮控制（2026-09-13 定案）──────────────
        //
        // 唯一来源：MCM 下拉项 `RoundtableSettings.ModLanguage`（值 "简体中文" / "English"）。
        // 与游戏语言**完全脱钩**——游戏切中/英不会动 MOD 输出，改 MOD 旋钮也不会动游戏。
        //
        // 为什么不探测游戏语言（旧做法，已废弃）：
        //   1) MCM 面板条目由 MCM 按游戏语言解析、自绘界面走本词典，机制不同，**必然割裂**；
        //   2) 探测要 new TextObject 还须缓存，徒增复杂度，且仍解决不了 (1)。
        // 现改为"单一旋钮全权控制"：MOD 输出语言只有一个来源，行为可预期。
        //
        // MCM 面板也一并收编（2026-09-13 二次定案）：面板文案走 `{=crt_*}` 键，由游戏本地化
        // 系统按**游戏语言**解析，本不受旋钮管；现由 GameTextOverride 把 `crt_*` 键覆盖成旋钮
        // 选中语言，于是"面板 / 自绘界面 / 对话 / 播报"四位一体、同看一个旋钮。
        // 见 GameTextOverride 的类注释（含 MCM 面板"每次打开都重新解析"的时序说明）。
        //
        // 直接读设置实例、不加缓存：读属性只是取一个字段，界面刷新路径（一帧几十上百次）
        // 也完全承受得起；换来的是**改旋钮立刻全 MOD 生效**，无需重启、无缓存失效问题。
        /// <summary>
        /// 当前是否用英文。唯一来源是 MCM 下拉项 <c>RoundtableSettings.ModLanguage</c>，
        /// 与游戏语言无关；改旋钮后所有自绘输出立即跟着变。
        ///
        /// **副作用（有意为之）**：本属性是全 MOD 取值最频繁的语言入口，故顺带把 MCM 面板用的
        /// `crt_*` 键同步成当前语言（<see cref="GameTextOverride.Sync"/>）——语言未变时只多一次字典
        /// 取值（校验上次写入的哨兵值还在不在，用于察觉 `ChangeLanguage` 清空），代价可忽略。
        /// 这样"改完旋钮"与"面板文案翻新"自然同步发生，无需额外的变更通知。
        /// </summary>
        public static bool IsEnglish
        {
            get
            {
                try
                {
                    var settings = RoundtableSettings.Instance;
                    var dropdown = settings == null ? null : settings.ModLanguage;
                    if (dropdown == null) return false;   // MCM 未就绪（主菜单阶段）→ 默认中文
                    var english = string.Equals(dropdown.SelectedValue, RoundtableSettings.LanguageEn,
                        StringComparison.Ordinal);
                    GameTextOverride.Sync(english);
                    return english;
                }
                catch
                {
                    // 语言判定绝不能抛异常影响游戏；异常时退回中文。
                    return false;
                }
            }
        }

        /// <summary>
        /// 按当前语言在「中文 / 英文」之间二选一。
        ///
        /// 专供**模型档案自带的双语文案**（`GovernmentProfile.Name/NameEn`、`Summary/SummaryEn`）取用：
        /// 这类文案与修正值同处一表，改政体时能一处同步改完，故不搬进本词典。
        /// 界面层**必须**经此方法二选一——不得把两者并列显示（历史问题：曾显示成"专制（Autocracy）"，
        /// 于是英文玩家在英文界面里看到半句中文）。
        /// </summary>
        public static string Pick(string zh, string en)
            => IsEnglish && !string.IsNullOrEmpty(en) ? en : zh;

        /// <summary>取本地化字符串（按当前界面语言）；支持 {0} 等 string.Format 占位符。</summary>
        public static string Get(string key, params object[] args) => GetIn(IsEnglish, key, args);

        /// <summary>
        /// 按**指定语言**取串，不受 MCM 语言开关影响。
        ///
        /// 用途：存档回填中性文案。`ViolationEntry.Description` 需要固化一份与"当前界面语言"无关的
        /// 可读文本——供人工排查存档，也保证万一玩家降级到旧版仍有内容可显示——故固定取中文。
        /// </summary>
        public static string GetIn(bool english, string key, params object[] args)
        {
            if (!(english ? En : Zh).TryGetValue(key, out var fmt)) return key;
            return args.Length == 0 ? fmt : string.Format(fmt, args);
        }
    }
}
