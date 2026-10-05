using System;
using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.UI.Gauntlet;
using CalradiaRoundtable.Models;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **否决权 · 玩家侧"待表态"闸口**（**2026-10-04 · 批次四** · 见 `docs/design/变更案-2026-10-04-否决权.md` §五／§六）。
    ///
    /// 场合：**AI 主动改变玩家处境**（拉你家入派／与你家另结新派／与你家缔私盟／向你求配 …）。
    /// 口径（变更案 §一.3）：受影响方是玩家 ⇒ **弹自绘确认页**（`M2ChoiceScreen` 两行制：同意／婉拒，各写明后果），
    /// 玩家点「婉拒」⇒ **走与 AI 同一条婉拒路径**（同一张后果表 `ConsentEngine.RefusalRelationOf` ＋ 同一条 `[否决·…]` 留痕）；
    /// 点「同意」⇒ 执行调用方交来的 `OnAccept`（**照原路落账**，与 AI-AI 即时落账共用同一个"唯一落点"方法）。
    ///
    /// **为什么必须有队列**（批次四的任务）：`M2ChoiceScreen.Request` 在"屏已开／已有挂起请求"时**静默拒收**，
    /// 而每日政治 tick 可能一次抛出多条请求（私盟＋结派＋求配同帧）⇒ 不加队列必然互相踩掉。
    /// 本类**一次只放行一条**，前一条闭环（同意／婉拒／未表态）后才放下一条。
    ///
    /// **不消耗请求的两道等待**：① 选择界面正被别的入口占用；② 宿主屏不可挂（战斗／对话／攻城结算／菜单）。
    /// 后者尤其重要：`M2LayerHost.Open` 在非地图屏（或家族屏）上会失败并把"取消"回抛 ⇒ 若照抛即弃，
    /// 玩家在战斗中收到的请求会被白白吞掉。这里改为**原地等**，等回到地图屏再弹。
    ///
    /// ⚠ 队列是**内存态**：存档／读档会丢掉尚未表态的请求（丢掉无害——什么都没发生；不写存档字段）。
    /// </summary>
    public static class ConsentAsk
    {
        /// <summary>一条"待玩家表态"的请求（由 AI 主动路径装配）。</summary>
        public sealed class Ask
        {
            /// <summary>事由（决定留痕名与默认后果）。</summary>
            public ConsentEngine.RequestKind Kind;

            /// <summary>施加方（AI 家族）。</summary>
            public Clan From;

            /// <summary>受影响方（**玩家家族**）。</summary>
            public Clan To;

            /// <summary>页头一句话（谁要你做什么；不写则用默认模板）。</summary>
            public string HeadLine;

            /// <summary>未选中时的脚注（不写则用默认模板：把两条后果摊开 ＋ ESC 说明）。</summary>
            public string FootNote;

            /// <summary>「同意」那一行的短提示（写明要照办什么）。</summary>
            public string AcceptHint;

            /// <summary>「婉拒」那一行的短提示（不写则显示"关系 −N"）。</summary>
            public string RefuseHint;

            /// <summary>选中「同意」时详情带的说明。</summary>
            public string AcceptDetail;

            /// <summary>选中「婉拒」时详情带的说明。</summary>
            public string RefuseDetail;

            /// <summary>婉拒代价：与施加方族长之间**关系 −N**（0 ⇒ 不扣；赐婚等自带落账的走 <see cref="OnRefuse"/>）。</summary>
            public int RefuseRelation;

            /// <summary>同意时执行（调用方给：照原路落账；内部自带前置校验）。</summary>
            public Action OnAccept;

            /// <summary>自定义婉拒落账（非空则它负责后果，本类不再按 <see cref="RefuseRelation"/> 扣关系）。</summary>
            public Action OnRefuse;

            /// <summary>自定义两行（赐婚等已有自家文案的入口用它，保留原文案）。</summary>
            public List<M2ChoiceItem> CustomItems;

            /// <summary>牌匾标题（不写则用"有人要你表态"）。</summary>
            public string Title;

            /// <summary>主按钮文案（不写则"答复"）。</summary>
            public string PrimaryLabel;

            /// <summary>日志前缀。</summary>
            public string LogTag = "[表态]";
        }

        /// <summary>同一事由两次"问玩家"之间的冷却（天）——防**每日**追问刷屏（拒绝后关系掉一档，往往仍够门槛）。</summary>
        public const int ConsentAskCooldownDays = 30;

        /// <summary>交不出去时的重试间隔（毫秒）——防每帧重试把日志刷爆。</summary>
        public const int ConsentAskRetryGapMs = 1000;

        /// <summary>待表态队列（FIFO；一次只放行队首）。</summary>
        private static readonly List<Ask> Pending = new List<Ask>();

        /// <summary>已交给选择界面的那一条（等它闭环）。</summary>
        private static Ask _current;

        /// <summary>当前这条是否已有答复（同意／婉拒／未表态——三种都由回调置位）。</summary>
        private static bool _resolved;

        /// <summary>下次允许尝试交出的时刻（毫秒）。</summary>
        private static int _nextAttemptMs;

        /// <summary>判定"这个家族就是玩家家"（唯一判据，供各 AI 路径共用）。</summary>
        public static bool IsPlayerClan(Clan clan) => clan != null && clan == Clan.PlayerClan;

        /// <summary>入队（由 AI 主动路径调用；调用方随后**不得**当场落账）。</summary>
        public static bool Enqueue(Ask ask)
        {
            if (ask == null || ask.From == null || ask.To == null) return false;

            Pending.Add(ask);
            RoundtableDiagnostics.Log(
                $"{ask.LogTag} 待你表态：{ask.From.Name} 的{ConsentEngine.KindName(ask.Kind)}请求"
                + $"（队列 {Pending.Count} 条）");
            return true;
        }

        /// <summary>
        /// 由 `RoundtableSubModule.OnApplicationTick` 每帧驱动：**一次只放一条**，闭环后再放下一条。
        /// </summary>
        public static void Tick()
        {
            // ① 已交出去的那条：等它闭环（同意／婉拒／未表态都经回调置 _resolved）
            if (_current != null)
            {
                if (!_resolved) return;
                _current = null;
                _resolved = false;
                if (Pending.Count > 0) Pending.RemoveAt(0);
                return;   // 下一帧再放下一条（不与刚关掉的屏抢帧）
            }

            if (Pending.Count == 0) return;
            if (M2ChoiceScreen.IsOpen) return;                             // 别的入口正开着屏 ⇒ 等
            if (!M2LayerHost.IsHostAllowedNow()) return;                   // 战斗／对话／菜单 ⇒ 原地等（不消耗）
            if (Environment.TickCount < _nextAttemptMs) return;            // 重试节流（防日志刷屏）
            _nextAttemptMs = Environment.TickCount + ConsentAskRetryGapMs;

            var ask = Pending[0];
            int before = M2ChoiceScreen.AcceptedCount;
            M2ChoiceScreen.Request(BuildRequest(ask));
            if (M2ChoiceScreen.AcceptedCount != before)
            {
                _current = ask;
                _resolved = false;
                RoundtableDiagnostics.Log(
                    $"{ask.LogTag} 已弹确认页（{ConsentEngine.KindName(ask.Kind)}：{ask.From?.Name} ⇒ {ask.To?.Name}）");
            }
            else
            {
                RoundtableDiagnostics.LogError($"{ask.LogTag} 待表态暂时交不出去（选择界面忙）⇒ 稍后重试");
            }
        }

        /// <summary>换局复位（换档后不把上一局的待表态带过去）。</summary>
        public static void ResetSessionStatics()
        {
            Pending.Clear();
            _current = null;
            _resolved = false;
            _nextAttemptMs = 0;
        }

        // ══════════════════════════════════════════════════════════════
        // 便捷入口（各 AI 主动路径调用；口径与文案集中在这里，避免各写一套）
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// 私盟：AI 家族向玩家家求盟（变更案 §二.3）。
        ///
        /// **2026-10-05 用户报**："AI 主动结盟怎么没说明白结的是什么私盟？" ⇒ 根因有两层：
        /// ① 这个页面**没写类别**；② 更根本的是 **AI 侧此前从不写类别**（`FormPactRow` 不设 `Kind` ⇒ 一律默认＝军事），
        /// 所以"三类私盟"当时只对玩家成立。现在 AI 会先选轨（`PickPactKind`），本页把**类别 ＋ 该轨给什么 ＋ 期限**
        /// 一次写清（效果文案走 `RoundtableEngine.PactKindEffectLine` 单一数据源，数值读政体档案）。
        /// </summary>
        public static void AskPact(Kingdom kingdom, KingdomState state, Clan requester, Clan playerClan,
            int kind, string kindWhy, Action onAccept)
        {
            if (!CooldownOk(state, kingdom, AiActionLedger.PactAsk)) return;

            int pen = ConsentEngine.RefusalRelationOf(ConsentEngine.RequestKind.Pact);
            string kindName = RoundtableEngine.PactKindName(kind);
            string effect = RoundtableEngine.PactKindEffectLine(kingdom, kind);
            int days = RoundtableEngine.ProactivePactDurationDays;

            Enqueue(new Ask
            {
                Kind = ConsentEngine.RequestKind.Pact,
                From = requester,
                To = playerClan,
                HeadLine = Localizer.Pick(
                    $"{requester?.Name} 想与你家缔结**{kindName}**（{days} 天）：{effect}。"
                    + (string.IsNullOrEmpty(kindWhy) ? "" : $"（对方的盘算：{kindWhy}）"),
                    $"{requester?.Name} proposes a {kindName} pact ({days} days): {effect}."),
                AcceptHint = Localizer.Pick($"私盟成立（{kindName}）", $"the {kindName} pact is signed"),
                RefuseRelation = pen,
                AcceptDetail = Localizer.Pick(
                    $"两家结对（**{kindName}**）：{effect}。"
                    + $"盟期内双方在**同一轨**上各只此一份；到期可续，也可在污点与裂痕下被撕毁（撕毁记背盟污点）。",
                    $"A {kindName} pact is recorded: {effect}."),
                RefuseDetail = Localizer.Pick(
                    $"驳了这家的面子：与 {requester?.Name} 的关系 −{pen}（事不成，但代价照记）。",
                    $"You turn them down: relation with {requester?.Name} -{pen}."),
                OnAccept = onAccept,
                LogTag = "[表态·私盟]",
            });
        }

        /// <summary>结派·入伙：AI 家族要把玩家家拉进它所在的派系（变更案 §二.6）。</summary>
        public static void AskFactionJoin(Kingdom kingdom, KingdomState state, Clan requester, Clan playerClan, Action onAccept)
        {
            if (!CooldownOk(state, kingdom, AiActionLedger.FactionAsk)) return;

            int pen = ConsentEngine.RefusalRelationOf(ConsentEngine.RequestKind.ForgeFaction);
            Enqueue(new Ask
            {
                Kind = ConsentEngine.RequestKind.ForgeFaction,
                From = requester,
                To = playerClan,
                HeadLine = Localizer.Pick(
                    $"{requester?.Name} 想拉你家入它的派系：进派之后，投票与分封都按派内同进退。",
                    $"{requester?.Name} wants your house in its faction: voting and grants move together."),
                AcceptHint = Localizer.Pick("入派（派内同进退）", "you join the faction"),
                RefuseRelation = pen,
                AcceptDetail = Localizer.Pick(
                    "入派之后你会被计入该派：派内容量有限，且领袖凭影响力说话（你若影响最高，就是你当家）。",
                    "You are counted in the faction; its leader is whoever holds the most influence."),
                RefuseDetail = Localizer.Pick(
                    $"婉拒之后：关系 −{pen}，你家仍是无派之身（日日再议）。",
                    $"Refused: relation -{pen}; your house stays unaffiliated."),
                OnAccept = onAccept,
                LogTag = "[表态·结派]",
            });
        }

        /// <summary>结派·另立：AI 家族要与玩家家**合立新派**（变更案 §二.6）。</summary>
        public static void AskFactionForm(Kingdom kingdom, KingdomState state, Clan requester, Clan playerClan, Action onAccept)
        {
            if (!CooldownOk(state, kingdom, AiActionLedger.FactionAsk)) return;

            int pen = ConsentEngine.RefusalRelationOf(ConsentEngine.RequestKind.ForgeFaction);
            Enqueue(new Ask
            {
                Kind = ConsentEngine.RequestKind.ForgeFaction,
                From = requester,
                To = playerClan,
                HeadLine = Localizer.Pick(
                    $"{requester?.Name} 想与你家另立新派：两家同心（关系与立场都合得来），合成一派之后共进退。",
                    $"{requester?.Name} proposes to found a new faction together with your house."),
                AcceptHint = Localizer.Pick("合立新派", "a new faction is founded"),
                RefuseRelation = pen,
                AcceptDetail = Localizer.Pick(
                    "合立之后：派内领袖＝两家影响力更高者；派系是投票与分封的集团，立场不合时成员会退出（聚散无常）。",
                    "The faction is founded; its leader is whoever holds more influence."),
                RefuseDetail = Localizer.Pick(
                    $"婉拒之后：关系 −{pen}，两家仍是各自为政。",
                    $"Refused: relation -{pen}; both houses stay independent."),
                OnAccept = onAccept,
                LogTag = "[表态·结派]",
            });
        }

        // ══════════════════════════════════════════════════════════════
        // 内部：装配自绘确认页 ＋ 三种答复的落账
        // ══════════════════════════════════════════════════════════════

        private static M2ChoiceRequest BuildRequest(Ask ask)
        {
            string fromName = ask.From?.Name?.ToString() ?? "?";
            string kindName = ConsentEngine.KindName(ask.Kind);
            string acceptHint = ask.AcceptHint ?? Localizer.Pick("照办", "proceed");
            string refuseHint = ask.RefuseHint ?? (ask.RefuseRelation > 0
                ? Localizer.Pick($"关系 −{ask.RefuseRelation}", $"relation -{ask.RefuseRelation}")
                : Localizer.Pick("不落代价", "no penalty"));

            var items = ask.CustomItems ?? new List<M2ChoiceItem>
            {
                new M2ChoiceItem("yes",
                    Localizer.Pick("同意", "Accept"),
                    acceptHint, true, null,
                    ask.AcceptDetail ?? Localizer.Pick("同意即照办。", "Accept: it is done.")),
                new M2ChoiceItem("no",
                    Localizer.Pick("婉拒", "Decline"),
                    refuseHint, true, null,
                    ask.RefuseDetail ?? Localizer.Pick("婉拒：事不成，代价照记。",
                                                       "Decline: nothing happens, the price is paid.")),
            };

            return new M2ChoiceRequest
            {
                Title = ask.Title ?? Localizer.Pick("有人要你表态", "Someone asks for your consent"),
                HeadLine = ask.HeadLine ?? Localizer.Pick($"{fromName} 请你对{kindName}表态。",
                                                          $"{fromName} asks for your answer."),
                FootNote = ask.FootNote ?? Localizer.Pick(
                    $"同意 ⇒ {acceptHint}；婉拒 ⇒ {refuseHint}。ESC＝暂不表态（不扣关系）。",
                    $"Accept: {acceptHint}; decline: {refuseHint}. ESC leaves it unanswered."),
                Items = items,
                PrimaryLabel = ask.PrimaryLabel ?? Localizer.Pick("答复", "Answer"),
                LogTag = ask.LogTag,
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == "yes") Accept(ask);
                    else Refuse(ask);
                },
                OnCancel = () => Defer(ask),
            };
        }

        /// <summary>同意 ⇒ 照原路落账（与 AI-AI 即时落账同源）。</summary>
        private static void Accept(Ask ask)
        {
            _resolved = true;
            try
            {
                ask.OnAccept?.Invoke();
                RoundtableDiagnostics.LogError(
                    $"[否决·同意] 你同意了 {ask.From?.Name} 的{ConsentEngine.KindName(ask.Kind)}请求 ⇒ 已照办"
                    + $"（{ask.AcceptHint}）");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[否决·同意] {ask.From?.Name} 的{ConsentEngine.KindName(ask.Kind)}请求落账异常："
                    + $"{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>婉拒 ⇒ 与 AI 同一条路径：同一张后果表 ＋ 同一条 `[否决·…]` 留痕。</summary>
        private static void Refuse(Ask ask)
        {
            _resolved = true;
            try
            {
                if (ask.OnRefuse != null)
                {
                    ask.OnRefuse();
                    return;
                }

                string terms = Localizer.Pick($"玩家裁决（关系 −{ask.RefuseRelation}）",
                                              $"player decision (relation -{ask.RefuseRelation})");
                ConsentEngine.LogRefusal(ask.Kind, ask.From, ask.To, terms);
                ConsentEngine.ApplyRefusalRelation(ask.From, ask.To, ask.RefuseRelation);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[否决·婉拒] {ask.From?.Name} 的{ConsentEngine.KindName(ask.Kind)}请求落账异常："
                    + $"{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>ESC／次按钮＝**暂不表态**：事不成、**不扣关系**（与"婉拒"区分），本次请求作废。</summary>
        private static void Defer(Ask ask)
        {
            _resolved = true;
            RoundtableDiagnostics.LogError(
                $"[否决·未表态] {ask.From?.Name} 的{ConsentEngine.KindName(ask.Kind)}请求未获答复（ESC/关闭）"
                + $"⇒ 本次作废（不扣关系；按冷却 {ConsentAskCooldownDays} 天后才可能再问）");
        }

        /// <summary>入队前的冷却闸（同一国同一事由 30 天内只问一次）。</summary>
        private static bool CooldownOk(KingdomState state, Kingdom kingdom, string action)
        {
            if (!AiActionLedger.IsDue(state?.AiActions, kingdom?.StringId, action,
                                      RoundtableEngine.CurrentDay, ConsentAskCooldownDays))
            {
                return false;
            }
            AiActionLedger.Note(state?.AiActions, kingdom?.StringId, action, RoundtableEngine.CurrentDay);
            return true;
        }
    }
}
