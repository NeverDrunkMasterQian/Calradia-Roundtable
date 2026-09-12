using System.Collections.Generic;
using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 双语本地化：中文/英文，由 MCM 设置 UiLanguage 切换（默认中文）。
    /// 设计依据：P5 本地化（蓝图 §5）。
    /// 选型：用 C# 字典而非 Bannerlord XML 本地化，避免依赖运行时语言加载细节，行为完全可控。
    /// </summary>
    public static class Localizer
    {
        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            ["council_title_ruler"] = "卡拉迪亚圆桌会议 · 君主提案",
            ["council_title_vassal"] = "卡拉迪亚圆桌会议 · 领主提案",
            ["propose_ruler"] = "定为决议",
            ["propose_vassal"] = "提出此提案",
            ["abstain_ruler"] = "交由圆桌决定",
            ["abstain_vassal"] = "附议君主裁定",
            ["loaded"] = "卡拉迪亚圆桌会议：已加载",
            ["identity_ruler"] = "你是君主：选定一项即为决议方向；若贵族支持不足，仍会被圆桌推翻。",
            // 和平期常设会议：必须讲清它不会替玩家宣战，否则玩家会误以为选了进攻档就该开战
            ["note_peacetime"] = "当前没有战事，本次会议只定决议方向。即便选定进攻性战略，也只是备战（影响军备投入与扩张倾向），宣战仍需你亲自在外交中决定。",
            ["identity_vassal"] = "你是封臣：可提出提案（押上家族影响力），但最终由君主裁定；不提案则附议。",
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
            ["privycouncil_option"] = "召开御前会议，与诸卿重议国是",
            // 御前会议 · 议事单（2026-09-10）：议题在开会界面选，不在对话里选
            ["privy_agenda_title"] = "御前会议 · 议事单",
            ["privy_agenda_desc"] = "本次御前会议要议何事？",
            ["privy_agenda_confirm"] = "就此开议",
            ["privy_agenda_cancel"] = "暂不开议",
            ["privy_agenda_strategy"] = "重议国是（战略决议）",
            ["privy_agenda_fief_ruler"] = "分配城池（王室名下）",
            ["privy_agenda_fief_vassal"] = "申领城池",
            ["privy_agenda_defense"] = "议协防（主动调拨守备）",
            ["privy_agenda_expedite"] = "催办分封（推进城池归属）",
            ["privy_agenda_government"] = "议政体（改革国家制度）",
            // 自绘议事单（2026-09-12 UI 重建）新增两键：会议头说明行 + 详情带默认提示
            ["privy_agenda_hint_line"] = "议题按身份给出：君主可议全部事项，封臣只可提案与申领。",
            ["privy_agenda_footnote"] = "点击任意一行即选中该议题，按右下按钮开议；按「暂不开议」或 ESC 离开。",
            // 通用选择界面（M2Choice，2026-09-12）：所有"列几项让玩家挑"的界面共用这两句
            ["ui_choice_hint_line"] = "点击整行即选中；按右下按钮确认，按「取消」或 ESC 离开。",
            ["ui_choice_footnote"] = "尚未选中任何一项。点击列表中的任意一行即可选中它，随后按右下按钮继续。",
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
            ["privy_defense_title"] = "御前会议 · 议协防",
            ["privy_defense_desc"] = "主动为哪一座城调拨守备？（不等敌军压境，先手加强防务）",
            ["privy_defense_confirm"] = "调拨守备",
            ["privy_defense_none"] = "本国没有可调拨守备的城镇或城堡。",
            ["privy_expedite_title"] = "御前会议 · 催办分封",
            ["privy_expedite_desc"] = "哪一座城的归属要立刻推进？",
            ["privy_expedite_confirm"] = "立刻催办",
            ["privy_expedite_none"] = "当前没有待办的城池归属事宜。",
            ["defense_request_title"] = "协防请求",
            ["defense_request_desc"] = "{0} 家族据点遭敌威胁，请求你协防「{1}」。",
            ["defense_request_approve"] = "批准协防（征调民兵驰援）",
            ["defense_source_title"] = "协防 · 选定出兵领地",
            ["defense_source_desc"] = "要从你名下哪几块领地抽调民兵？（可多选；⚠ 前线领地抽空恐被敌军趁虚而入）",
            ["defense_source_confirm"] = "就这几处出兵",
            ["defense_source_cancel"] = "算了（按驳回处理）",
            ["defense_request_deny"] = "驳回请求",
            ["defense_request_confirm"] = "决定",
            ["defense_request_later"] = "稍后再议",
            // 御前会议 · 分配城市（2026-09-10）
            ["fief_council_title"] = "御前会议 · 分配城市",
            ["fief_council_pick_ruler"] = "王室名下现有这些城。你要处置哪一座？",
            ["fief_council_pick_vassal"] = "君主名下有这些城尚未分配。申领须付 {0} 影响力——你要申领哪一座？",
            ["fief_council_next"] = "就这座",
            ["fief_council_cancel"] = "算了",
            ["fief_council_confirm"] = "定夺",
            ["fief_council_back"] = "返回重选",
            ["fief_council_keep"] = "维持王室持有",
            ["fief_council_auction"] = "挂出去拍卖",
            ["fief_council_grant_to"] = "免费分给 {0}",
            ["fief_council_claim"] = "提出申领（付 {0} 影响力）",
            ["fief_council_none"] = "当前没有可供分配或申领的城池。",
            // 第二阶段：点名具体进攻目标
            ["target_title"] = "选择进攻目标",
            ["target_desc"] = "「{0}」以{1}为矛头。请点名主攻目标（按距我方疆域由近及远排列）：",
            ["target_confirm"] = "确定目标",
            ["target_back"] = "返回重选战略",
            ["target_none"] = "当前没有可作为{0}矛头的敌方据点，改由将领按类型自行选定。",
            // 大远征专属第二阶段：选定远征哪一国
            ["target_kingdom_desc"] = "「大远征」以国家为矛头。请从下列敌国中选定一个远征的主攻对象（多国交战时即选主要打击国）：",
            // 游说拉票（变更案 §3，P3）：定档后、付费前，花第纳尔把其他家族的票拉到自己这边
            ["lobby_title"] = "游说拉票",
            ["lobby_confirm"] = "确认游说",
            ["lobby_skip"] = "不游说，直接提案",
            // 分封圆桌（2026-09-08 重构）：城池先归王室，再由君主决定处置方式
            ["fief_grant_title"] = "分封圆桌",
            ["fief_grant_desc"] = "「{0}」已收归王室（评估价 {1}）。你要如何处置这座城？",
            ["fief_grant_confirm"] = "确定",
            ["fief_grant_later"] = "稍后决定",
            ["fief_grant_keep"] = "留给自己（不分配）",
            ["fief_grant_auction"] = "挂出去拍卖",
            ["fief_grant_to"] = "免费分给 {0}",
            // 分封角逐会议（竞争者之间的利益交换）
            ["fief_contest_title"] = "分封角逐",
            ["fief_contest_confirm"] = "定夺",
            ["fief_contest_skip"] = "不介入（交给他们争）",
            ["fief_contest_buy"] = "以 {1} 第纳尔让 {0} 退出",
            ["fief_contest_accept"] = "接受 {0} 的 {1} 第纳尔并退出",
            // 替代支付输入框（变更案 §6.1 第 2 步）
            ["substitute_title"] = "替代支付",
            ["substitute_confirm"] = "确定",
            ["substitute_cancel"] = "返回",
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["council_title_ruler"] = "Calradia Roundtable - Ruler Proposal",
            ["council_title_vassal"] = "Calradia Roundtable - Vassal Proposal",
            ["propose_ruler"] = "Enact as Resolution",
            ["propose_vassal"] = "Make this Proposal",
            ["abstain_ruler"] = "Leave to the Roundtable",
            ["abstain_vassal"] = "Endorse the Ruler's Decision",
            ["loaded"] = "Calradia Roundtable loaded",
            ["identity_ruler"] = "You are the ruler: your pick sets the resolution; if nobles withhold support, the roundtable overrules you.",
            // Peacetime standing council: make clear it never declares war for the player
            ["note_peacetime"] = "No war is being fought; this council only sets the resolution. Even an offensive stance is mere preparation (it shapes spending and expansion appetite) - declaring war remains your call in diplomacy.",
            ["identity_vassal"] = "You are a vassal: you may propose (staking your clan influence), but the ruler makes the final decision; otherwise you endorse it.",
            // Proposal influence cost (second confirmation)
            ["proposal_cost_title"] = "Proposal Influence Cost",
            ["proposal_cost_confirm"] = "Confirm Proposal",
            ["proposal_cost_cancel"] = "Reconsider",
            ["key_clan_proposals"] = "Key clan proposals:",
            ["national_tendency"] = "National tendency:",
            // Council name: labelled by the reason it convened, replacing the old half-year terms
            ["term_annual"] = "Roundtable",
            ["term_war"] = "War Council",
            ["term_postwar"] = "Post-War Council",
            ["term_peacetime"] = "Standing Council",
            ["term_ge_expired"] = "Great Expedition Expiry Council",
            ["term_manual"] = "Privy Council",
            ["privycouncil_option"] = "Summon the Privy Council to deliberate anew",
            // Privy Council - agenda (2026-09-10): topic chosen in the council UI, not in dialogue
            ["privy_agenda_title"] = "Privy Council - Agenda",
            ["privy_agenda_desc"] = "What shall this council deliberate?",
            ["privy_agenda_confirm"] = "Begin",
            ["privy_agenda_cancel"] = "Not now",
            ["privy_agenda_strategy"] = "Revisit the realm's strategy",
            ["privy_agenda_fief_ruler"] = "Dispose of crown holdings",
            ["privy_agenda_fief_vassal"] = "Claim a holding",
            ["privy_agenda_defense"] = "Discuss defense (dispatch garrison)",
            ["privy_agenda_expedite"] = "Expedite a grant (settle ownership)",
            ["privy_agenda_government"] = "Discuss government (reform the state)",
            // Self-drawn agenda (2026-09-12 UI rebuild): header note + default detail hint
            ["privy_agenda_hint_line"] = "Topics depend on your station: a ruler may raise all, a vassal may only propose and claim.",
            ["privy_agenda_footnote"] = "Click a row to select the topic, then press the button at bottom right; press \"Not now\" or ESC to leave.",
            // Shared lines for the generic choice screen (M2Choice, 2026-09-12)
            ["ui_choice_hint_line"] = "Click a row to select it; press the button at bottom right to confirm, or Cancel / ESC to leave.",
            ["ui_choice_footnote"] = "Nothing selected yet. Click any row to select it, then press the button at bottom right.",
            // —— Government reform (2026-09-11) ——
            ["gov_title"] = "Privy Council - Government",
            ["gov_label"] = "Government: ",
            ["gov_desc"] = "{0} is currently governed as {1}. Reform costs {2} influence and {3} denars, and causes a wave of disloyalty. Which form shall it take?",
            ["gov_confirm"] = "Draft this reform",
            ["gov_cancel"] = "Leave it as is",
            ["gov_confirm_title"] = "Confirm Reform",
            ["gov_confirm_desc"] = "Adopt {0}: {1}\nThe change takes effect at once; the next roundtable will deliberate under the new form.",
            ["gov_apply"] = "Adopt {0}",
            ["gov_apply_yes"] = "Proclaim the reform",
            ["gov_cannot_afford"] = "Not enough influence or denars; the reform is abandoned.",
            ["privy_defense_title"] = "Privy Council - Defense",
            ["privy_defense_desc"] = "Which holding shall receive a garrison? (Act before the enemy arrives.)",
            ["privy_defense_confirm"] = "Dispatch",
            ["privy_defense_none"] = "Your realm holds no town or castle to reinforce.",
            ["privy_expedite_title"] = "Privy Council - Expedite Grant",
            ["privy_expedite_desc"] = "Which holding's ownership shall be settled at once?",
            ["privy_expedite_confirm"] = "Expedite",
            ["privy_expedite_none"] = "No grant is currently pending.",
            ["defense_request_title"] = "Defense Request",
            ["defense_request_desc"] = "{0}'s holding is threatened; they request your aid to defend \"{1}\".",
            ["defense_request_approve"] = "Grant defense (dispatch militia)",
            ["defense_source_title"] = "Defense - Choose Sources",
            ["defense_source_desc"] = "Draw militia from which of your holdings? (Multi-select; draining a FRONTLINE holding invites attack.)",
            ["defense_source_confirm"] = "Send from these",
            ["defense_source_cancel"] = "Never mind (counts as refusal)",
            ["defense_request_deny"] = "Deny request",
            ["defense_request_confirm"] = "Decide",
            ["defense_request_later"] = "Decide later",
            // Privy Council - city grant (2026-09-10)
            ["fief_council_title"] = "Privy Council - City Grant",
            ["fief_council_pick_ruler"] = "These holdings are in the crown's name. Which will you dispose of?",
            ["fief_council_pick_vassal"] = "The ruler holds these unassigned. Claiming costs {0} influence - which do you claim?",
            ["fief_council_next"] = "This one",
            ["fief_council_cancel"] = "Never mind",
            ["fief_council_confirm"] = "Decide",
            ["fief_council_back"] = "Back",
            ["fief_council_keep"] = "Keep under the crown",
            ["fief_council_auction"] = "Put up for auction",
            ["fief_council_grant_to"] = "Grant freely to {0}",
            ["fief_council_claim"] = "Make the claim (costs {0} influence)",
            ["fief_council_none"] = "No holding is currently available to grant or claim.",
            // Stage 2: name the concrete attack target
            ["target_title"] = "Select Attack Target",
            ["target_desc"] = "\"{0}\" strikes at {1}. Name the main objective (nearest to our lands first):",
            ["target_confirm"] = "Confirm Target",
            ["target_back"] = "Back to Strategy",
            ["target_none"] = "No enemy {0} is available as a target; generals will pick one themselves.",
            // Great Expedition stage 2: pick which realm to invade
            ["target_kingdom_desc"] = "Great Expedition strikes at a whole realm. Pick the enemy kingdom to invade (when at war with several, this is your primary target):",
            // Lobbying (change case §3, P3)
            ["lobby_title"] = "Lobby for Votes",
            ["lobby_confirm"] = "Confirm Lobby",
            ["lobby_skip"] = "Skip, Propose Directly",
            // Fief grant roundtable (2026-09-08 rework)
            ["fief_grant_title"] = "Fief Grant Roundtable",
            ["fief_grant_desc"] = "\"{0}\" has passed to the crown (valued at {1}). How will you dispose of it?",
            ["fief_grant_confirm"] = "Confirm",
            ["fief_grant_later"] = "Decide Later",
            ["fief_grant_keep"] = "Keep for myself (no grant)",
            ["fief_grant_auction"] = "Put up for auction",
            ["fief_grant_to"] = "Grant freely to {0}",
            // Fief contest (interest exchange between rivals)
            ["fief_contest_title"] = "Fief Contest",
            ["fief_contest_confirm"] = "Settle It",
            ["fief_contest_skip"] = "Stay out (let them contend)",
            ["fief_contest_buy"] = "Pay {0} {1} denars to withdraw",
            ["fief_contest_accept"] = "Accept {1} denars from {0} and withdraw",
            // Substitute payment input (change case §6.1 step 2)
            ["substitute_title"] = "Substitute Payment",
            ["substitute_confirm"] = "Confirm",
            ["substitute_cancel"] = "Back",
        };

        private static Dictionary<string, string> Current
            => (RoundtableSettings.Instance?.UiLanguage ?? 0) == 1 ? En : Zh;

        /// <summary>取本地化字符串；支持 {0}/{CLAN} 等 string.Format 占位符。</summary>
        public static string Get(string key, params object[] args)
        {
            if (!Current.TryGetValue(key, out var fmt)) return key;
            return args.Length == 0 ? fmt : string.Format(fmt, args);
        }
    }
}
