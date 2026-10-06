using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>**RoundtableEngine —— 指数刷新与会期处理**（2026-10-02 纯搬移；见 CHANGELOG（二十二））。</summary>
    public static partial class RoundtableEngine
    {

        /// <summary>
        /// 重算一个王国的**国情**（本我 / 自我 / 超我）并补一次国家精神初始化。
        ///
        /// 2026-09-11 从 <see cref="TriggerCouncil"/> 里抽出来，为的是把"开会"拆成两段：
        ///   · **算国情** —— 第一段，任何需要国情的时候都能单独做；
        ///   · **定决议** —— 第二段，只在真的要开会时做。
        /// 起因：读档时决议已由存档恢复的王国会**跳过整场会议**（见 ResolutionRestored），
        /// 连带把三角指数也算不成了——指数恒为 0，而 `UpdateNationalSpirit` 用它算精神
        /// （target = 50+(0−50)×2 → 夹为 0），于是"精神低落"的全部后果
        /// （叛国阈值下浮到 60%、封臣不忠累积放大、厌战加速）被**凭空触发**。
        ///
        /// 另外澄清一个设计判断：**国情不需要持久化**。三角指数是**世界状态的函数**
        /// （关系/金币/治安/交战数/忠诚/文化/治理，再被**已持久化的**国民度四项侵蚀），
        /// 读档时世界并未变化，故重算得到的与存档时**完全一致**；持久化反而会随天数陈旧。
        /// 真正缺的只是"读档时别忘了算它"。

        public static void RefreshNationalIndices(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;

            state.IdIndex = CalculateIdIndex(kingdom);                // 本我
            state.EgoIndex = CalculateEgoIndex(kingdom);              // 自我
            state.SuperEgoIndex = CalculateSuperEgoIndex(kingdom);    // 超我

            // 精神不持久化 ⇒ 读档后为 0；指数刚算好，立刻补初始化。
            // 否则：①诊断行显示"精神 0"（会被误读成精神崩溃）；
            // ②DivergenceMultiplier 在精神 0 时把逆势加价放大到 2 倍，提案代价凭空虚高。
            StateManager.EnsureNationalSpiritInitialized(state);
        }

        /// <summary>
        /// 圆桌会议触发入口：由 RoundtableBehavior 的 DailyTick 在战况变化或兜底条件满足时调用。
        ///
        /// <paramref name="reason"/> 决定本次会议的定位：
        ///   · WarOpened —— 新开战线（我国宣战他国，或被他国宣战），最主要的触发场景；
        ///   · TargetLost —— 决议所指目标已停战，决议落空，重定方针；
        ///   · Peacetime —— 长期无战事的时间兜底，只定决议方向，绝不自动宣战；
        ///   · Reload —— 读档/开局首帧的静默补齐，只重算战略状态，不弹窗、不播报。
        /// <paramref name="showUi"/> 为 false 时（读档后首帧）不立刻弹出玩家互动界面，
        /// 改为挂起 PlayerCouncilPending，等玩家回到大地图后补弹——静默只代表"稍后再弹"，绝不意味着作废。
        /// <paramref name="notify"/> 为 false 时（读档后首帧）不播报他国决议，
        /// 否则每次读档都会把同一场会议的各国决议重新播报一遍。
        /// </summary>
        public static void TriggerCouncil(
            Kingdom kingdom, RoundtableReason reason, bool showUi = true, bool notify = true)
        {
            var state = GetOrCreateState(kingdom);

            // ══════════════════════════════════════════════════════════════════
            //  **同日去重（P2-5 · 2026-10-01 交叉审核）**：同一天内，同一王国**至多开一届**会议。
            //
            //  来由：自动入口有**两条互相独立**的链——每日战况链（`RoundtableBehavior`：WarOpened /
            //  TargetLost / Peacetime / 到期复核）与战争目标链（`WarObjectiveEngine` → 停战复核）。
            //  两条在同一格里先后命中，就会**同一天连开两届**：后一届把前届刚定下的决议悄悄顶掉
            //  （日志里表现为同一天两条 `[圆桌会议]`，而前一条决议从未生效）。
            //
            //  三条**刻意例外**（都不去重，理由各自独立）：
            //   · `Reload` —— 读档/开局首帧的**静默补齐**，只重算状态、不弹窗不播报（去重会让它永远补不上）；
            //   · `Manual` —— 玩家**主动**召集的御前会议（点了没反应是"坏掉了"的体感；宁多开、勿拒开）；
            //   · `ObjectiveReached` —— **停战复核**：本 MOD 最要紧的一次集体决策（2026-09-30 用户实机
            //     报过"停战以后没开御前会议"）⇒ 宁可多开一届，**也绝不把它吞掉**。
            //  被跳过的自动原因**留痕**（不是静默丢弃），且它自己已写好的状态
            //  （`PendingPeaceEnemyId` / `PreferredTargetIds` 等）**保持不动** ⇒ 下次会议照样看得到。
            // ══════════════════════════════════════════════════════════════════
            if (reason != RoundtableReason.Reload
                && reason != RoundtableReason.Manual
                && reason != RoundtableReason.ObjectiveReached
                && state.CouncilTerm > 0
                && state.CouncilDay == CurrentDay)
            {
                RoundtableDiagnostics.Log(
                    $"[圆桌会议] {kingdom.Name} 第 {CurrentDay} 天已开过会议（第 {state.CouncilTerm} 届："
                    + $"{state.CouncilTermLabel}）⇒ 本次「{BuildTermLabel(reason)}」**不再重复召开**"
                    + "（P2-5 同日去重；被跳过者已写的状态保持不动，下次会议照常生效）");
                return;
            }

            // **会期快照**（**2026-10-06 批 1b-4**）：三样显示信息**一次写好**（原先三个字段分别赋值，
            // 加一项就要在这里多写一行）。`CouncilTerm`／`CouncilYear`／`CouncilTermLabel` 三个历史读法
            // 现均为派生属性（见 `KingdomState`），故本处**只认这一个快照**。
            state.Council = new CouncilSession
            {
                // **届数改为"每国累计、随存档"**（**2026-10-07 用户反馈**）：原 `++_councilSeq` 是**静态**的，
                // 读档后被 `ResetStatics` 归零 ⇒ 届数又从 1 起（用户："总共开了几届会的计数也是不对的"）。
                // 现在走 `KingdomState.CouncilSeqTotal`（持久化于 `RoundtableSaveState[26]`）⇒ 跨读档连续。
                // ⚠️ 仍**只做显示**，不参与任何判定（与旧口径一致）。
                Seq = ++state.CouncilSeqTotal,          // 召开序号：仅用于日志/界面显示
                Label = BuildTermLabel(reason),
                Year = CampaignTime.Now.GetYear,
            };
            state.RoundtableReason = reason;
            // **会前预案**（**2026-10-06 批 4a · 用户口径"预算会前预案"**）：每次开会**清一次缓存** ⇒
            // 下次查询即按**当下国情**重算 —— 各家在**档位定下来之前**就备好自己的方向，
            // 君主定完档位**立刻**能列出来裁决（原状是"定完档位当场才想"，中间没有时间间隔）。
            CouncilPlanEngine.Reset(kingdom);
            state.PlayerCouncilPending = false;
            state.CouncilDay = CurrentDay;      // 兜底会议与目标失效重开的共同计时起点

            // 战线偏好只在"为这条战线开的会"里有效，会后即弃：
            // 留着会让后续每一次会议都把矛头指向这条旧战线，哪怕它是为别的战争召开的。
            if (reason != RoundtableReason.WarOpened) state.PreferredTargetIds.Clear();

            // 第一步：收集数据
            // 第一步：收集数据
            RefreshNationalIndices(kingdom, state);

            // 决议由王国统治者决断：玩家是君主 → 弹 UI 由玩家决断；
            // 玩家是封臣 → 先由 AI 君主按统治家族提案裁定，再弹 UI 让玩家提案（只能提案、不能决定）；
            // 玩家不在该国 → 由 AI 君主静默裁定，玩家不干预。
            //
            // 第二步 + 第三步（生成草案、各家族表态、裁定最终决议，蓝图 §4.1）**下放到各分支内**，
            // 因为两条路径的裁定方式不同（无提案 vs 统治家族提案），放在这里统一算会重复裁定：
            // 原实现先按"无提案"算一遍并广播 RaiseResolutionPassed、写诊断行，
            // AI 分支随后按提案覆盖一遍——等于同一次会议裁定两次，且**广播出去的是被覆盖前的旧决议**，
            // 诊断行也显示错误结果（日志里常见「[圆桌会议] 决议 建设」紧跟「[提案] 决议 骚扰」）。
            bool isPlayerRuler = IsPlayerRuler(kingdom);
            // 提案资格收口（变更案 2026-09-20 §4.2）：改走单一入口 IsPlayerProposer。
            // 此处只要"封臣"那一支（君主分支下面单独处理），故与 !isPlayerRuler 相与。
            // 关态与旧写法逐字等价；开态多一条雇佣军排除。
            bool isPlayerVassal = !isPlayerRuler && IsPlayerProposer(kingdom);

            if (isPlayerRuler)
            {
                // 玩家是君主：先按无提案裁定一版，作为"玩家弃权/不提案时"的决议；
                // 玩家若在界面上提案，由 RoundtableUI.FinalizeResolution 覆盖它。
                state.CurrentResolution = DraftGenerator.GenerateResolution(kingdom, state);
                RoundtableEvents.RaiseResolutionPassed(kingdom, state.CurrentResolution);
                RoundtableDiagnostics.Log("[圆桌会议] " + BuildDiagnosticLine(kingdom, state));

                // 玩家是君主：弹出圆桌会议界面（事件卡片风格，蓝图 §4.1 第三步），由玩家提案/定决议。
                // showUi=false（读档后首帧自动重算）时不立刻弹窗，避免刚读档就被打断；
                // 而是挂起标记，等玩家回到大地图后由 ProcessPendingPlayerCouncil 补弹。
                ShowOrPendCouncil(kingdom, state, showUi);
            }
            else
            {
                // 其余王国（含玩家仅作封臣的王国，其统治者是 AI）：由王国领袖（统治家族）提出其"个人最优解"作为决议方向，
                // 决议静默生效并驱动 AI（蓝图 §4.1：贵族提案 → 议会裁定）。
                // 提案者的资格属于君主——领袖的意志主导圆桌会议走向，而非单纯影响力最大的家族。
                // 此前 AI 王国无提案者，通过分恒低于阈值而回退建设，导致 MOD 战略只影响玩家王国；
                // 现在由统治家族提案并以其影响力 rallied 支持度，进攻性决议得以落地。
                var proposer = kingdom.RulingClan
                    ?? (kingdom.Leader != null ? kingdom.Leader.Clan : null);
                var proposal = proposer != null
                    ? DraftGenerator.GetClanProposal(kingdom, proposer)
                    : MobilizationLevel.Build;

                // **各家之议 → AI 裁决**（**2026-10-07 用户口径 · 中型工程**："直接上你说的中型工程"）：
                // AI 世界也跑提案机制 —— **档位**已由统治家族定下（上一步），**方向**则由各家提、君主裁。
                // 与玩家侧**共用同一份** `CouncilPlanEngine.PlansFor`（单一数据源），并按政体分流：
                //   寡头 ⇒ 三席之首之议；共和 ⇒ 最大派系之议；联邦 ⇒ 最强派系之议；
                //   **专制 ⇒ null**（用户口径："专制如果是 AI 应该是君主视档位代价等自定，**复用老逻辑，不用动**"）。
                // `null`（含和平期/无提案）⇒ 不传目标国 ⇒ `PickAiTargets` 逐字走原逻辑 ⇒ **零回归**。
                var verdict = DraftGenerator.IsOffensive(proposal)
                    ? CouncilPlanEngine.AiVerdict(kingdom, state, proposal)
                    : null;

                state.CurrentResolution =
                    DraftGenerator.GenerateResolutionWithProposal(
                        kingdom, state, proposer, proposal, verdict?.Target);
                if (verdict != null)
                    RoundtableDiagnostics.LogError(
                        $"[AI 裁决] {kingdom.Name} 采纳 {verdict.ClanName} 之议 ⇒ 方向 {verdict.Target?.Name}"
                        + $"（档位 {DraftGenerator.NameOf(proposal)}｜席位随政体：寡头=三席之首／共和=最大派／联邦=最强派／专制=君主自定）");
                RoundtableEvents.RaiseResolutionPassed(kingdom, state.CurrentResolution);
                RoundtableDiagnostics.Log("[圆桌会议] " + BuildDiagnosticLine(kingdom, state));

                if (proposer != null)
                {
                    // 提案是否被采纳为最终决议——收费与否就看它：
                    // 为被否决的提案扣费是"花了钱还没效果"（实测可见"提骚扰 → 决议建设"却照扣 30 影响力）。
                    bool adopted = state.CurrentResolution != null
                                   && state.CurrentResolution.Level == proposal;

                    // 变更案 §3：AI 提案同样要付出代价。此前只接了玩家侧，AI 分文未付——
                    // 于是"用钱替代影响力"这个财政出口对 AI 完全不生效，大国可以无限穷兵黩武。
                    // 两条前提：①提案被采纳；②读档首帧的静默补齐（Reload）只是重算、并非真的开会，不重复扣费。
                    // （建设/防御档代价本就为 0，走到这里自然不扣。）
                    if (adopted && reason != RoundtableReason.Reload)
                    {
                        ResolutionCost.CalculateAICost(state, proposer, proposal,
                            out int aiInfluence, out int aiGold);
                        ResolutionCost.ApplyCost(proposer, aiInfluence, aiGold);
                    }

                    RoundtableDiagnostics.Log(
                        $"[提案] {proposer.Name}（影响力 {proposer.Influence:F0}）提出「{DraftGenerator.NameOf(proposal)}」"
                        + (adopted ? "（已采纳）" : "（未获采纳，不收费）")
                        + $" → 决议 {DraftGenerator.Describe(state.CurrentResolution)}");
                }

                // 他国决议播报：去除学术化指数，改为直观的"这一仗打到什么程度 + 矛头指向"
                var fr = state.CurrentResolution;
                string strategyText;
                if (fr.Level >= MobilizationLevel.Harass && fr.TargetKingdom != null)
                {
                    strategyText = Localizer.Get("foreign_strategy_with_target",
                        DraftGenerator.NameOf(fr.Level), DraftGenerator.TargetKindOf(fr.Level),
                        fr.TargetKingdom.Name);
                    // **2026-09-30**：AI 也点名目标了（含多选）⇒ 留痕"点了哪几处"，便于验收
                    RoundtableDiagnostics.Log(
                        $"[AI目标] {kingdom.Name} {DraftGenerator.NameOf(fr.Level)}"
                        + $"｜目标国={fr.TargetKingdom?.Name?.ToString() ?? "-"}"
                        + "｜据点=" + ((fr.TargetSettlements != null && fr.TargetSettlements.Count > 0)
                            ? string.Join("、", fr.TargetSettlements.Select(s => s.Name?.ToString()))
                            : "（未点名，按类型自选）"));
                }
                else
                {
                    strategyText = Localizer.Get("foreign_strategy", DraftGenerator.NameOf(fr.Level));
                }
                // 他国决议播报改为「强提示」（toast，带君主头像，观感类似"关系提升"），
                // 而非左下角普通消息：圆桌会议是国之大政，值得玩家一眼看到。
                // notify=false（读档后首帧重算）时不播报：这一场的结果玩家此前已经看过一次了。
                if (notify)
                {
                    RoundtableDiagnostics.StrongNotify(
                        Localizer.Get("notify_foreign_council", kingdom.Name, state.CouncilTermLabel,
                            ReasonPhrase(reason, state), strategyText),
                        kingdom.Leader?.CharacterObject);
                }

                // 玩家是封臣：再弹 UI 让其提案（只能提案、不能决定，最终决定权在君主）。
                // showUi=false（读档后首帧重算）时同样挂起，回大地图后补弹。
                if (isPlayerVassal)
                    ShowOrPendCouncil(kingdom, state, showUi);
            }

            // 立族动议 · **AI 侧评审**（2026-09-21 · P3a · 《两级会议体系》§3.6 / 《立族稿》§4.10 D）：
            // **搭已有会议的顺风车**——放在这里（两个身份分支都走完之后）是因为：
            //   · 玩家是君主时，AI 家族的分家动议要产出并**留作待批**，玩家的御前会议随即能看到它
            //     （用户口径一"玩家是君主时能感知 AI 的想法"的验收点）；
            //   · 玩家不在该国 / 只是封臣时，同一份判据产出后由 AI 君主**自批**。
            // ⚠️ **红线 7「触发源唯一」**：立族**不新增开会理由**，故**只**在此处评估，
            //    绝不可挂到每日 tick 或任何独立触发器上。
            // ⚠️ `reason == Reload`（读档 / 开局首帧）只是重算、不是真开会，由方法内部跳过。
            try
            {
                ClanFoundationEngine.ProduceAiMotions(kingdom, reason == RoundtableReason.Reload);
            }
            catch (Exception ex)
            {
                // 立族评审绝不能拖垮会议本身——它只是"顺风车"，抛异常就当日无此议题
                RoundtableDiagnostics.LogError(
                    $"[立族·AI 提议] 评审异常（已忽略，不影响本次会议）：{ex.GetType().Name}: {ex.Message}");
            }

            // **决议落定（唯一入口）**（**P1-1 · 2026-10-01 交叉审核**）：
            // 计时起点 ＋ **战争目标入账** ＋ 议和封锁/动员代价留痕，全部收进 `CommitResolution`；
            // 玩家在界面上的定稿（`RoundtableUI.FinalizeResolution`）走**同一处**
            // —— 否则账本记的是"那份将被丢弃的 AI 预案"（详见该方法的 doc）。
            CommitResolution(kingdom, state, "会议裁定");


            // ⚠️ **动员代价留痕已随 P1-1 移入 `CommitResolution`**（原先此处另有一份，两份并存会重复刷日志）。
            }


        /// <summary>
        /// 召开原因的短句前缀，用于播报与日志——点明"这回是为何而开"。
        /// 战况驱动后，会议本身即是对局势的反应，不说清因由会让玩家摸不着头脑。
        /// </summary>
        public static string ReasonPhrase(RoundtableReason reason, KingdomState state)
        {
            switch (reason)
            {
                case RoundtableReason.WarOpened:
                    // 点名是跟谁打起来的：这一场会议正是为它而开
                    // 战线偏好存的是 StringId（P4：List<Kingdom> 缺容器定义会导致反序列化死循环）
                    var foe = DraftGenerator.FindKingdom(state.PreferredTargetIds.FirstOrDefault());
                    return foe != null
                        ? Localizer.Get("reason_war_opened_foe", foe.Name)
                        : Localizer.Get("reason_war_opened");

                case RoundtableReason.TargetLost:
                    // 上一场的目标已经议和，决议落空，重定方针
                    return Localizer.Get("reason_target_lost");

                case RoundtableReason.Peacetime:
                    return Localizer.Get("reason_peacetime");

                case RoundtableReason.GreatExpeditionExpired:
                    return Localizer.Get("reason_great_expedition_expired");

                case RoundtableReason.TargetExpired:
                    // **2026-09-28**：由"仅大远征"推广到各档 ⇒ 文案带上**档位名**（红线 4：说得清是哪一档到期）
                    return Localizer.Get("reason_policy_expired",
                        DraftGenerator.NameOf(state?.CurrentResolution?.Level ?? MobilizationLevel.Build));

                case RoundtableReason.ObjectiveReached:
                    // **2026-09-28 新增**：目标达成 ⇒ 停战复核（带上**对手国名**，红线 4）
                    return Localizer.Get("reason_objective_reached",
                        DraftGenerator.FindKingdom(state?.PendingPeaceEnemyId)?.Name?.ToString() ?? "");

                case RoundtableReason.Manual:
                    return Localizer.Get("reason_manual");

                default:
                    return "";
            }
        }

        /// <summary>
        /// 补弹被挂起的玩家圆桌会议。由 SubModule.OnApplicationTick 每帧调用（不受游戏暂停影响）。
        ///
        /// 起因：读档后首帧为避免打断玩家而静默重算，但若重算即视为"这场已经开完"，
        /// 玩家本该看到的圆桌会议界面就再也不会弹出——只要读过一次档，它就永久消失。
        /// 因此静默重算只做数据，界面挂起到玩家回到大地图后再补上。
        /// </summary>
        public static void ProcessPendingPlayerCouncil()
        {
            // 本方法每帧都被调用（含主菜单），此时 Campaign 尚未就绪，
            // 访问 Clan/Hero 等静态集合可能抛异常；一律吞掉，绝不影响游戏。
            try
            {
                if (Campaign.Current == null) return;

                var kingdom = Clan.PlayerClan?.Kingdom;
                if (kingdom == null) return;

                var state = GetState(kingdom);
                if (state == null || !state.PlayerCouncilPending) return;

                // 决议为空说明重算没产生结果，没有可弹的内容，直接丢弃挂起
                if (state.CurrentResolution == null)
                {
                    state.PlayerCouncilPending = false;
                    return;
                }

                if (!IsSafeToShowCouncil()) return;

                state.PlayerCouncilPending = false;
                _playerCouncilShownKey = CouncilKey(state);
                RoundtableDiagnostics.LogError(
                    $"[补弹圆桌会议] {kingdom.Name} {state.CouncilTermLabel}（{ReasonPhrase(state.RoundtableReason, state)}读档后补开）");
                UiPort.ShowCouncil(kingdom, state);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[补弹圆桌会议] 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>御前会议（玩家主动召集）的待处理请求：在 OnApplicationTick 中落地，避开对话与问询同帧冲突。</summary>
        private static Kingdom _pendingManualCouncil = null;

        /// <summary>
        /// 玩家通过对话主动召集御前会议：仅登记意图，实际开会延后到下一帧（对话已结束时）执行，
        /// 否则问询会被紧接着的对话关闭动作一并吞掉。
        /// </summary>
        public static void RequestManualCouncil(Kingdom kingdom)
        {
            if (kingdom == null) return;
            _pendingManualCouncil = kingdom;
        }

        /// <summary>
        /// 每帧由 SubModule 调用：落地待处理的御前会议请求。
        ///
        /// 2026-09-10 改：不再直接开圆桌会议，而是**先出示议事单**（<see cref="PrivyCouncilUI"/>）。
        /// 御前会议是玩家过问国是的统一入口，MOD 能影响的事项都该在这里可议；
        /// 至于本次议哪一件事，由玩家在议事单上挑——而不是在对话菜单里用不同对话项区分。
        /// </summary>
        public static void ProcessPendingManualCouncil()
        {
            var kingdom = _pendingManualCouncil;
            if (kingdom == null) return;
            _pendingManualCouncil = null;
            try
            {
                // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8 第 2 处）：改走单一判据——
                //    开态下雇佣军**开不了御前会议**。关态该判据与旧写法逐字等价 ⇒ 关态行为一行不变。
                if (IsPlayerProposer(kingdom))
                    UiPort.RequestPrivyAgenda(kingdom);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[御前会议] 召集异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 弹圆桌会议界面，或把界面挂起到"玩家回到大地图"之后再弹。
        ///
        /// 挂起条件限定为「本次游戏进程内这一场会议还没给玩家看过」（以召开天数+原因+目标为标识）：
        /// 该去重标记不持久化，读档后无从判断玩家此前是否看过，若无条件挂起，
        /// 玩家反复读档就会被反复弹窗；而旧实现又走向另一个极端——
        /// 静默重算直接当作已经开完，读一次档就把这场圆桌会议永久吞掉。
        /// 去重后两者兼顾：同一场会议一定会给玩家看到一次，且只此一次。
        /// </summary>
        private static void ShowOrPendCouncil(Kingdom kingdom, KingdomState state, bool showUi)
        {
            // showUi 为 true 也未必能当场弹：战况驱动的会议可能正撞上玩家在战斗、围城或身处场景中，
            // 此时弹出的问询会被随后的界面切换吞掉。故统一先判是否安全，不安全则挂起，回大地图再补上。
            if (showUi && IsSafeToShowCouncil())
            {
                UiPort.ShowCouncil(kingdom, state);
                _playerCouncilShownKey = CouncilKey(state);
                return;
            }

            if (_playerCouncilShownKey != CouncilKey(state))
                state.PlayerCouncilPending = true;
        }

        /// <summary>
        /// 是否适合弹出圆桌会议界面：必须已进战役且正处于大地图。
        /// 场景/战斗/菜单中弹出的问询会被后续界面切换吞掉，宁可再多等一帧。
        /// </summary>
        private static bool IsSafeToShowCouncil()
        {
            try
            {
                if (Campaign.Current == null) return false;
                if (Game.Current?.GameStateManager?.ActiveState == null) return false;
                return Game.Current.GameStateManager.ActiveState is MapState;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>把三角指数、全部子项与最终决议拼成一行，便于在日志里核对数值是否合理。</summary>
        public static string BuildDiagnosticLine(Kingdom kingdom, KingdomState state)
        {
            // 带上届次与召开原因：战况驱动后会议不再按会期排队，
            // 日志里不写清"第几届、为何而开"就无法区分同一天的数场会议
            return $"{kingdom.Name} | {state.CouncilYear}年 第{state.CouncilTerm}届 {state.CouncilTermLabel}"
                 + $" | 本我 {state.IdIndex:F1} 自我 {state.EgoIndex:F1} 超我 {state.SuperEgoIndex:F1}"
                 + $" | 家族 {kingdom.Clans.Count} 领地 {kingdom.Fiefs.Count} 敌国 {CountEnemyKingdoms(kingdom)}"
                 + $" | 经济 {CalculateEconomicMassScore(kingdom):F1} 治安 {CalculateSecurityScore(kingdom):F1}"
                 + $" 忠诚 {CalculateLoyaltyScore(kingdom):F1} 文化 {CalculateCultureUnityScore(kingdom):F1}"
                 + $" 治理 {CalculateGovernanceScore(kingdom):F1}"
                 // 国民度四项 + 国家精神：此前完全不可见，无法判断"决议代价为何变贵 / 精神是否低落"，
                 // 而它们正是三角指数的侵蚀来源与「逆势提案代价」的放大依据，必须能观察。
                 + $" | 精神 {state.NationalSpirit:F0} 疲劳 {state.WarFatigue:F0}"
                 + $" 敌意 {state.DiplomaticEnmity:F0} 透支 {state.FiscalOverdraft:F0}"
                 + $" 厌战 {state.PublicWeariness:F0}"
                 // 政体（2026-09-11）：诊断行必须能看出"这次会议是按什么制度开的"——
                 // 提案者权重、通过阈值、代价乘子全都随它变，不给出来就无法解释裁定结果。
                 + $" | 政体 {GetGovernment(kingdom).Name}"
                 // **政体大修 · 批二（寡头 · 步①）**：寡头下必须一眼看到"谁是望族、我家第几"——
                 // 这正是"分量感"的落点（用户原话："让玩家…都能感觉到自己提议的分量（前提是玩家是望族）"）。
                 // 非寡头 ⇒ 一个字符都不加（**关态文案逐字同旧**）。
                 + (ClanRankEngine.IsOligarchy(kingdom) ? $" | 望族 {ClanRankEngine.DescribeTop(kingdom)}" : string.Empty)
                 // 大远征门槛（2026-09-24 独立化）：决策链上最关键的一道闸，日志里必须能一眼看出
                 // "这次为什么没上大远征"——否则"被门槛拒了"与"AI 自己没选"在事后无法区分。
                 + $" | 大远征 {GreatExpeditionGate.Describe(kingdom, state)}"
                 + $" | 决议 {DraftGenerator.Describe(state.CurrentResolution)}";
        }



        private static float Clamp0To1(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp0To100(float v) => v < 0f ? 0f : (v > 100f ? 100f : v);
    }
}
