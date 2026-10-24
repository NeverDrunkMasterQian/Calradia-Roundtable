using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;                                    // 取名要走反射（Campaign.NameGenerator 是 internal）
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;                     // ChangeOwnerOfSettlementAction / DestroyClanAction
using TaleWorlds.CampaignSystem.CharacterDevelopment;        // DefaultTraits（显式补五特质）
using TaleWorlds.CampaignSystem.ComponentInterfaces;         // ClanTierModel（Tier=2 用原生常数）
using TaleWorlds.CampaignSystem.Extensions;                  // MBEquipmentRosterExtensions（GetBattleEquipments/GetCivilianEquipments）
using TaleWorlds.CampaignSystem.Party;                        // MobileParty.NavigationType（建队落点按陆上选点）
using TaleWorlds.CampaignSystem.Party.PartyComponents;        // LordPartyComponent（⑮ 族长独立化：建领主队伍）
using TaleWorlds.CampaignSystem.Settlements;                 // Settlement
using TaleWorlds.Core;                                       // Banner / Occupation
using TaleWorlds.Library;                                    // MBReadOnlyList<T>（文化旗帜图标池）
using TaleWorlds.Localization;                               // TextObject（族名）
using TaleWorlds.ObjectSystem;                               // MBObjectManager（取定制模板）
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **立族核心 · 动议受理与裁决组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：两级链第二级（AI 君主 / 玩家君主受理待批动议，2026-09-25 订正补齐断链）—— ResolvePendingMotions（含 2026-10-02 立的落地复检两道闸）＋ ExecuteMotion ＋ 封地挑选。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        // ══════════════════════════════════════════════════════════════════
        //  两级链第二级 · **AI 君主受理待批动议**（2026-09-25 订正 · 补齐断链）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **AI 君主受理待批动议**——两级链第二级在"非玩家君主"一侧的落地。
        ///
        /// ⚠️ **为什么必须有**（2026-09-25 实测断链）：修复前，AI 侧唯一的裁决点是
        /// <see cref="ProduceAiPropose"/> 里那句"自己产、自己批"，而它挑源家族时**显式跳过
        /// `Clan.PlayerClan`**；玩家侧的审批界面又要 `IsPlayerRuler` 才出现（`PrivyCouncilUI`
        /// 的「待批动议」项）⇒ **玩家（封臣）提的立族动议没有任何审批者**，永远停在"待批"
        /// （实测 `player_faction_26481_6` / `player_faction_26489_8`，提案日 26481 与 26489）。
        ///
        /// 受理口径（用户 2026-09-25 **两次**裁决）：
        ///   · **时限**：动议**提出后满 <see cref="MotionApprovalDelayDays"/> 天**才受理
        ///     （未到期的留在待批——那是正常等待期，**不是积压**）；
        ///   · **玩家是该国君主时一律不介入**——审批权在玩家手上，AI 不得代行；
        ///   · **每国每次至多裁决 <see cref="MaxMotionsPerSweep"/> 条**，其余顺延**次日**；
        ///   · **玩家家族的动议优先**——否则 AI 的历史积压会把玩家的请求一直挤在队尾；
        ///   · **地轨**：准其拆（主家出地、不出钱）；**钱轨**：君主划得出地才批，划不出**否决**；
        ///   · **超时作废**（**兜底**）：<see cref="Models.GovernmentProfile.MotionExpiryDays"/> 内仍未被裁决 ⇒ 过期
        ///     （**不是"否决"**：没人裁与君主不准，责任方不同，故状态分开记）。
        ///
        /// ⚠️ **调用点**：`RoundtableBehavior.OnDailyTick`（**每日**、对所有王国）。
        /// **红线 7 由此修订**：AI **提议**仍只在会议窗口产出（<see cref="ProduceAiMotions"/>），
        /// **受理**与会议解耦——理由见 <see cref="MotionApprovalDelayDays"/> 注释。
        /// </summary>
        public static void ResolvePendingMotions(Kingdom kingdom)
        {
            if (kingdom == null) return;
            if (RoundtableEngine.IsPlayerRuler(kingdom)) return;   // 审批权在玩家手上，AI 不代行

            int day = RoundtableEngine.CurrentDay;

            // ── ⓪ 时限闸门：**只受理"提出后满 MotionApprovalDelayDays 天"的**（2026-09-25 二次订正）──
            //    未到期的留在待批：那是**正常等待期**，不是积压——到点那天的每日 tick 就会被裁。
            var pending = new List<ClanMotionRecord>();
            int waiting = 0;
            foreach (var m in ClanMotionRegistry.PendingFor(kingdom))
            {
                if (day - m.ProposedDay >= MotionApprovalDelayDays) pending.Add(m);
                else waiting++;
            }
            if (pending.Count == 0)
            {
                if (waiting > 0)
                {
                    // 排出"**最早一条何时开裁**"（2026-09-25 二次订正）：否则玩家看着"待批"却不知道排期，
                    // 会把**正常等待**误判成"没反应"（用户反馈原话："等了三天没反应"）。
                    ClanMotionRecord soonest = null;
                    foreach (var m in ClanMotionRegistry.PendingFor(kingdom))
                        if (soonest == null || m.ProposedDay < soonest.ProposedDay) soonest = m;

                    int due = soonest != null ? soonest.ProposedDay + MotionApprovalDelayDays : day;
                    RoundtableDiagnostics.LogError(
                        $"[立族·受理] {kingdom.Name} 有 {waiting} 条动议未到时限"
                        + $"（须满 {MotionApprovalDelayDays} 天，本日不裁决）"
                        + (soonest != null
                            ? $"｜最早一条 {soonest.Id}（提案日 {soonest.ProposedDay}）"
                              + $"**第 {due} 天开裁**（还需 {due - day} 天）"
                            : ""));
                }
                return;
            }

            // ── ① 排序：玩家家族优先（他被 AI 积压挤到队尾，就等于这条断链没修），同级**先提先裁** ──
            var live = new List<ClanMotionRecord>(pending);
            live.Sort((a, b) =>
            {
                int mine = (b.IsFromPlayerClan ? 1 : 0).CompareTo(a.IsFromPlayerClan ? 1 : 0);
                return mine != 0 ? mine : a.ProposedDay.CompareTo(b.ProposedDay);
            });

            // ── ② 逐条裁决并**立即执行**（为什么必须执行，见 ExecuteMotion 注释）──
            // ⚠️ **先裁、后清**（顺序不可颠倒）：本方法**每日跑一次**，若把"超时作废"排在裁决之前，
            //    一条等了很久、**今天终于轮到**的动议会被**先作废掉**——那就永远轮不到它。
            int acted = 0;
            foreach (var m in live)
            {
                if (acted >= MaxMotionsPerSweep)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·受理] {kingdom.Name} 本日已达上限 {MaxMotionsPerSweep} 条，"
                        + $"余 {live.Count - acted} 条顺延至明日（防积压一次性爆发）");
                    break;
                }

                var source = ClanMotionRegistry.ResolveClan(m.SourceClanId);

                // ══════════════════════════════════════════════════════════════════
                //  **落地复检（2026-10-02 立 · 用户实机日志取证：新家族被"同源动议"掏空）**
                //
                //  病（`council_debug.log` 2026-10-02 实证）：动议在**提出时**就把随迁名单算好存进
                //  `ClanMotionRecord.MemberIds`，而**两条同源动议**（同一主家、同一对夫妻）可以并存、
                //  数天内先后落地。第二条落地时名单里的人**早已随第一条迁进了新家族**，却仍被照单迁走：
                //    01:05/01:07 两条动议（奥米多夫 · 伊斯凡 × 瓦尔卡娃）⇒
                //    01:12:32 鲁汉诺夫成立（随迁 4 ＋ 注入 3）⇒ 01:14:28 苏拉托夫成立（**同一个伊斯凡**）
                //    ⇒ 鲁汉诺夫两秒内换两任族长、01:20:30 成员=**3**（只剩注入的定制 NPC）。
                //  治法（两道闸，都放在**执行之前**；任一不过 ⇒ 该动议**作废**并留痕）：
                //    ① **名单复检**：每个随迁者必须仍属于动议指定的源家族（`Clan == source`）；
                //       有人已改属他族（正是"被第二条动议带走"的形态）⇒ 作废。
                //       （`h.Clan == null` 视为无害：无族可偷，且玩家同伴路径可能如此。）
                //    ② **限速复检**：同王国 `FoundRateLimitDays` 天内已成立过 ⇒ 作废 —— 原先限速**只在
                //       "提出动议"时**算，两条并存动议谁也拦不住（这正是本条病的并发窗口）。
                // ══════════════════════════════════════════════════════════════════
                {
                    string why = null;
                    // 播报给玩家的**原因键**（与 `why` 的日志原文分开：界面必须走本地化，日志按项目惯例写中文）。
                    string reasonKey = "motion_reason_invalidated";
                    if (source == null)
                    {
                        why = "源家族已不存在";
                    }
                    else if (HasReachedFoundLimit(source))
                    {
                        // **2026-10-25 用户口径**：每个家族只允许一次立族 —— 同源的第二次必须**当场作废**，
                        // 不退回待批（那只会让它在后续每一轮重复撞闸，还会占掉当日的裁决名额）。
                        why = $"主家 {source.Name} 已立过一次族"
                            + $"（上限 {MaxFoundingsPerSourceClan} 次，每族终身一次）";
                        reasonKey = "motion_reason_clan_limit";
                    }
                    else
                    {
                        var strayed = new List<string>();
                        foreach (var id in m.MemberIds)
                        {
                            var h = ClanMotionRegistry.ResolveHero(id);
                            if (h == null || !h.IsAlive) { strayed.Add(id + "（已不在世）"); continue; }
                            if (h.Clan != null && h.Clan != source)
                                strayed.Add($"{h.Name}（现在 {h.Clan.Name}）");
                        }
                        if (strayed.Count > 0)
                            why = $"随迁名单已过期：{strayed.Count} 人已不属于源家族 —— " + string.Join("；", strayed);
                        // ⚠️ **口径（2026-10-02 自查订正）**：限速**只约束 AI 动议** —— 与提议侧同口径
                        //    （原话："限速只约束 AI；玩家自己的动议不受此闸影响"）。玩家所提的动议
                        //    **只过名单复检**（那是正确性护栏，不是冷却）；若把限速也套到玩家头上，
                        //    会出现"别人的家族 3 天前成立过 ⇒ 我这份动议被作废"这种违背口径的误杀。
                        else if (!m.IsFromPlayerClan
                                 && !RateLimitAllows(kingdom, out var limitClanId, out var limitFoundDay))
                            why = $"立族限速：{kingdom.Name} 距上次成立（`{limitClanId}` 第 {limitFoundDay} 天）"
                                + $"不足 {FoundRateLimitDaysFor(kingdom)} 天（今天第 {day} 天）";
                    }

                    // ══ **派系正式表态（2026-10-02 第 2 批 · 案二 §八）** ══════════════════════
                    // 立族＝朝中权力稀释 ⇒ **集权派（StancePol < 0）反对、分权派（> 0）支持、中庸弃权**；
                    // 反对派合计影响力 > 支持派 ⇒ 门槛层生效（**严格多数**，平票不拦 —— 与政体改革同口径）。
                    // 权重口径 = 派系成员家族影响力之和（`RoundtableEngine.FactionInfluenceSum`）。
                    // 分流（案二 §八）：**谨慎型（荣誉+仁慈 ≥ 勇武+算计）⇒ 搁置**（动议驳回、留痕）；
                    //   **强硬型 ⇒ 照推**（不驳回，只留痕 —— 其"付派系成员不忠"的代价属**数值口径未定**，
                    //   留待后续批次，本期不发明数字）。
                    // 红线 8：本闸**只作用于 AI 君主**（方法开头对玩家君主已提前返回）；玩家侧将来走"UI 预告代价"。
                    if (why == null
                        && Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true
                        && !m.IsFromPlayerClan)
                    {
                        var state2 = RoundtableEngine.GetOrCreateState(kingdom);
                        var vote = RoundtableEngine.TallyFactionVote(
                            state2, FactionVote.ProDisintegration, out var voteLines, out var opposingClanIds);

                        if (vote.Total > 0 && voteLines.Count > 0)
                        {
                            foreach (var line in voteLines)
                                RoundtableDiagnostics.Log($"[派系表态] {kingdom.Name} 动议 {m.Id}｜{line}");

                            // ★ **政体大修 · 批二（共和 · 派系表决）**：**君主不能独断** ——
                            //   共和下**没有**"谨慎驳回／强硬照推"的分流，直接**照票数裁**：
                            //   反对派影响力 ＞ 支持派 ⇒ 驳回（留痕写明票数）；否则照准、继续往下执行。
                            //   （非共和：下面那条既有的君主分流**一字未动**。）
                            if (RepublicRule.Applies(kingdom))
                            {
                                if (vote.Blocked)
                                {
                                    why = $"共和·派系表决**否决**：{vote.AgainstCount}/{vote.Total} 派反对"
                                        + $"（合计影响力 {vote.Against:F0} > {vote.With:F0}）—— **君主不能独断**";
                                }
                                else
                                {
                                    RoundtableDiagnostics.LogError(
                                        $"[派系表态] {kingdom.Name}：动议 {m.Id} 交付**共和·派系表决**："
                                        + $"{vote.Total} 派参与，支持 {vote.With:F0} ≥ 反对 {vote.Against:F0} ⇒ **照准**执行");
                                }
                            }
                            else if (vote.Blocked)
                            {
                                var profile = RoundtableEngine.GetClanTraitProfile(kingdom.RulingClan);
                                if (FactionVote.IsCautiousRuler(profile.Valor, profile.Calculating, profile.Honor, profile.Mercy))
                                {
                                    why = $"{vote.AgainstCount}/{vote.Total} 派反对（合计影响力 {vote.Against:F0} > {vote.With:F0}）：朝中权力再稀释要出乱子";
                                }
                                else
                                {
                                    // **照推的代价（2026-10-02 用户拍板：强硬 2~3 ／ 中等 1~2 ／ 软弱 0~1）**：
                                    // 各派照旧挡不住，但**反对派系的成员家族**要为此记不忠（唯一入口 StateManager.AddDisloyalty）。
                                    // 幅度按君主画像分三档（纯函数 `FactionVote.PushThroughDisloyalty` ＋ 门禁 [M] 守值域）。
                                    float pushCost = FactionVote.PushThroughDisloyalty(
                                        profile.Valor, profile.Calculating, profile.Honor, profile.Mercy);
                                    int pushed = 0;
                                    foreach (var cid in opposingClanIds)
                                    {
                                        if (string.IsNullOrEmpty(cid)) continue;
                                        StateManager.AddDisloyalty(state2, cid, pushCost, "obedience_reason_faction_pushthrough");
                                        pushed++;
                                    }

                                    RoundtableDiagnostics.LogError(
                                        $"[派系表态] {kingdom.Name}：{vote.AgainstCount}/{vote.Total} 派反对动议 {m.Id}"
                                        + $"（{vote.Against:F0} > {vote.With:F0}），但君主为**强硬型** ⇒ **照推**"
                                        + $"：反对派 {pushed} 家各记不忠 +{pushCost:F1}"
                                        + "（档位：强硬 2~3 / 中等 1~2 / 软弱 0~1）");
                                }
                            }
                        }
                    }
                    if (why != null)
                    {
                        ClanMotionRegistry.Decide(m, false, null, day);
                        RoundtableDiagnostics.LogError(
                            $"[立族·落地复检] {kingdom.Name} 的动议 {m.Id} **不予执行 ⇒ 作废**：{why}"
                            + $"｜来源 {source?.Name}｜随迁名单 {m.MemberIds.Count} 人｜提案日 {m.ProposedDay}"
                            + "（三道闸：名单仍属源家族 ＋ 立族限速 ＋ 每族终身一次；见本处注释与 CHANGELOG（二十三））");
                        if (m.IsFromPlayerClan)
                            RoundtableDiagnostics.Notify(Localizer.Get("motion_ruler_rejected",
                                kingdom.Name, Localizer.Get(reasonKey)));
                        acted++;
                        continue;
                    }
                }

                bool payInGold = string.IsNullOrEmpty(m.OfferedSettlementId);
                string fiefId = payInGold ? PickRulerFief(kingdom) : m.OfferedSettlementId;

                // ★ **地轨失效 ⇒ 本轮"重新裁决"，不再退回待批反复重试**（**2026-10-03 读日志揪出**）
                //   实证（`council_debug.log` 10-02 15:09 ~ 23:01）：同一条动议 `clan_khuzait_1_91217_5`
                //   被"自批 → 中止（地轨拟拆的 阿格尔特堡 已不在主家手里）→ 退回待批"**滚了 8 轮**
                //   （末段已到 20 秒一轮），每轮还附赠 `[派系表态]` 若干行 ⇒ **空转 + 刷屏**。
                //   口径依据：`Found` 中止处本就写着"**如需改走钱轨，须由审批方重新裁决**"——而这里**就是**审批方
                //   （AI 君主）⇒ 正确做法是**当场重新裁决**：钱轨可行就改走钱轨，不可行就**当场作废**，
                //   而不是退回待批、下一轮拿同一条失效轨再撞一次。
                //   同源先例：本文件 ③ 处注释记的"僵尸动议"死循环（2026-09-27 订正）。
                if (!payInGold)
                {
                    var offeredFief = Settlement.All.FirstOrDefault(s => s != null && s.StringId == m.OfferedSettlementId);
                    if (offeredFief == null || offeredFief.OwnerClan != source)
                    {
                        string goldFief = PickRulerFief(kingdom);
                        bool goldOk = source != null && source.Gold >= SourceSupportGoldFor(kingdom)
                                      && !string.IsNullOrEmpty(goldFief);
                        if (goldOk)
                        {
                            RoundtableDiagnostics.LogError(
                                $"[立族·审批] {kingdom.Name} 的动议 {m.Id} **地轨已失效**"
                                + $"（{m.OfferedSettlementId} 现属 {offeredFief?.OwnerClan?.Name}）"
                                + $" ⇒ **改走钱轨重新裁决**：主家 {source.Name} 出 {SourceSupportGoldFor(kingdom)} 金"
                                + $"｜授封地 {goldFief}｜执行建族");
                            m.OfferedSettlementId = "";   // 落定：代价轨已改为钱轨（`payInGold` 的判据与之同源）
                            payInGold = true;
                            fiefId = goldFief;
                        }
                        else
                        {
                            ClanMotionRegistry.Decide(m, false, null, day);
                            RoundtableDiagnostics.LogError(
                                $"[立族·审批] {kingdom.Name} 的动议 {m.Id} **否决并作废**：地轨已失效"
                                + $"（{m.OfferedSettlementId} 现属 {offeredFief?.OwnerClan?.Name}）且钱轨不可行"
                                + $"（主家金 {source?.Gold:F0} / 需 {SourceSupportGoldFor(kingdom)}；君主可划地「{goldFief}」）"
                                + " —— **不再退回待批反复重试**"
                                + (m.IsFromPlayerClan ? "｜**玩家家族所提**" : ""));
                            if (m.IsFromPlayerClan)
                                RoundtableDiagnostics.Notify(Localizer.Get("motion_ruler_rejected",
                                    kingdom.Name, Localizer.Get("motion_reason_invalidated")));
                            acted++;
                            continue;
                        }
                    }
                }

                if (string.IsNullOrEmpty(fiefId))
                {
                    ClanMotionRegistry.Decide(m, false, null, day);
                    RoundtableDiagnostics.LogError(
                        $"[立族·审批] {kingdom.Name} 的 AI 君主**否决**动议 {m.Id}"
                        + $"｜来源 {source?.Name}｜**钱轨**但君主名下无可划拨的封地"
                        + $"（须自留 ≥ {RulerFiefKeepMin} 块）｜**否决**"
                        + (m.IsFromPlayerClan ? "｜**玩家家族所提**" : ""));
                    if (m.IsFromPlayerClan)
                        RoundtableDiagnostics.Notify(Localizer.Get("motion_ruler_rejected",
                            kingdom.Name, Localizer.Get("motion_reason_no_ruler_fief")));
                    acted++;
                    continue;
                }

                ClanMotionRegistry.Decide(m, true, fiefId, day, payInGold);
                RoundtableDiagnostics.LogError(
                    $"[立族·审批] {kingdom.Name} 的 AI 君主自批通过动议 {m.Id}"
                    + $"｜来源 {source?.Name}｜随迁 {m.MemberIds.Count} 人｜授封地 {fiefId}"
                    + $"｜**代价轨 {(payInGold ? $"主家出钱 {SourceSupportGoldFor(kingdom)}" : "主家出地（准其拆）")}**"
                    + "｜**执行建族**"
                    + (m.IsFromPlayerClan ? "｜**玩家家族所提**" : ""));
                ExecuteMotion(kingdom, m, fiefId, payInGold);
                acted++;
            }

            // ── ③ 清"排不上队且已超期"的（**必须在本轮裁决之后**，见 ② 的顺序说明）──
            //    口径：家族会议的决定只该在**下一次**御前会议被处理；玩家家族的动议排在最前、
            //    不受上限挤压，故这条只对 AI 积压生效。超期即作废，族中可再提（不设冷却）。
            int expired = 0;
            foreach (var m in live)
            {
                // ⚠️ **2026-09-27 订正（实机日志取证 · 修"僵尸动议"死循环）**：此处旧版还有一句
                //    `if (handled.Contains(m.Id)) continue;`（"本轮已裁的不再作废"）。它与 ② 的
                //    "**批了但没建成 ⇒ `Revert` 回待批**"合起来成了**死循环**：
                //      失败件回到待批 ⇒ 它是**最老**的 ⇒ 每轮都排在最前被"自批" ⇒ 又进 `handled`
                //      ⇒ **永远轮不到作废**；同时**每轮吃掉 `MaxMotionsPerSweep` 的配额**，
                //      把新动议挤成"顺延至明日"。
                //    实证（`council_debug.log` 09-26 22:40 ~ 09-27 03:58，新 dll 窗口）：
                //      5 条动议（`clan_empire_north_3_26528_15` / `_26529_16` / `clan_battania_4_26604_6`
                //      / `clan_battania_3_26640_6` / `clan_nord_4_26691_25`）各被"自批→中止→退回" **49 次**，
                //      而它们的提案日是 **26528 / 26529 / 26604 / 26640 / 26691**（距今数百天）；
                //      同窗口 `立族·作废` **0 次**、`超期` 仅 3 条（都是别的动议）。
                //      ⇒ 这正是用户 B 项①「**地轨失效 ⇒ 不再无限重试**」**未被真正满足**的证据。
                //    ⇒ 现改为**只看状态**：`Pending` 且超期 ⇒ 作废。
                //      「先裁、后清」的本意（让等了很久的动议**先拿到它那一次机会**）已由 ② 保证：
                //      它在本轮**已被裁决过一次**，成功了就不再是 `Pending`（本行自然跳过），
                //      失败了说明**条件仍然不成立**，此时按部就班作废才是对的。
                if (!m.IsPending) continue;             // 别的原因已非待批（含本轮成功执行的）
                int age = day - m.ProposedDay;
                // **政体大修 · 批二（共和）**：时效按**档案**（默认 10 ＝ 现行；共和 **14** —— 立族门槛更高的配套）。
                int expiryDays = RoundtableEngine.GetGovernment(kingdom).MotionExpiryDays;
                // 档案未填（≤0）时的回落：**取档案自己的默认常量**（2026-10-06 起不再有第二份字面量）
                if (expiryDays <= 0) expiryDays = Models.GovernmentProfile.DefaultMotionExpiryDays;
                if (age <= expiryDays) continue;

                ClanMotionRegistry.Expire(m, day);
                expired++;
                RoundtableDiagnostics.LogError(
                    $"[立族·审批] {kingdom.Name} 的动议 {m.Id} **超时作废**"
                    + $"｜来源 {ClanMotionRegistry.ResolveClan(m.SourceClanId)?.Name}"
                    + $"｜提案日 {m.ProposedDay}（距今 {age} 天 > 时效 {expiryDays} 天）"
                    + "｜族中可再提，不设冷却");
                if (m.IsFromPlayerClan)
                    RoundtableDiagnostics.Notify(
                        Localizer.Get("motion_ruler_expired", m.ProposedDay, expiryDays));
            }
            if (expired > 0)
                RoundtableDiagnostics.LogError(
                    $"[立族·审批] {kingdom.Name} 本轮另清掉 {expired} 条超期动议（时效 {RoundtableEngine.GetGovernment(kingdom).MotionExpiryDays} 天）");
        }

        /// <summary>同一动议**连续执行失败**的计数上限（内存态，不落档）：到线即**当场作废**，不再退回待批（2026-10-03 防空转）。</summary>
        private static readonly Dictionary<string, int> MotionFailCounts = new Dictionary<string, int>();
        private const int MotionFailRetryLimit = 2;

        /// <summary>
        /// **AI 裁决后的执行**——`Found()` 的**第二个调用点**（第一个是玩家审批界面
        /// `ClanMotionUI.DecideApprove`）。
        ///
        /// ⚠️ **为什么必须有**：修复前 `Found()` 全仓**只有一个调用点**（玩家界面），而 AI 那一路
        /// 只 `Decide()` 一句就写"待执行" ⇒ **354 条自批全是空头批文、一条家族都没建出来**
        /// （实测 `[立族·成立]` 自 2026-09-21 起归零，而动议积到 342 条）。
        ///
        /// 执行失败的处置：`Found` 内部**整段回滚**，动议**退回待批**（`ClanMotionRegistry.Revert`）——
        /// 下次会议重试、超时效则作废；**不留"已批准却永不执行"的死批文**（2026-09-25 订正：
        /// 旧版保留"已批准"，而 `PendingFor` 只筛待批 ⇒ 那条批文谁都再也看不到，正是"批了没动静"）。
        /// 来源是玩家家族时**同时告知玩家**。
        /// </summary>
        private static void ExecuteMotion(Kingdom kingdom, ClanMotionRecord motion, string fiefId, bool payInGold)
        {
            var fief = Settlement.All.FirstOrDefault(s => s != null && s.StringId == fiefId);
            if (fief == null)
            {
                // 封地解析不到 ⇒ 未执行：**退回待批**（下次会议重试），且**不静默改授别的封地**。
                ClanMotionRegistry.Revert(motion);
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 中止：动议 {motion.Id} 的封地 {fiefId} 解析不到——**未执行，已退回待批**"
                    + "（不静默改授别的封地）");
                if (motion.IsFromPlayerClan) RoundtableDiagnostics.Notify(Localizer.Get("motion_exec_failed"));
                return;
            }

            bool ok = false;
            try
            {
                ok = Found(kingdom, motion, fief, payInGold);
            }
            catch (Exception ex)
            {
                // Found 内部已回滚；这里兜住"连回滚都抛"的极端情况，绝不冒泡进会议主流程
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 执行异常（Found 内部应已回滚）：{ex.GetType().Name}: {ex.Message}");
            }

            // 没建成 ⇒ **退回待批**（下次会议重试；超过时效会被清掉），不留死批文
            if (!ok)
            {
                ClanMotionRegistry.Revert(motion);
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 动议 {motion.Id} 执行未成功 ⇒ **已退回待批**"
                    + "（下次会议重试；超过时效则作废 —— 时效按政体档案，见 `GovernmentProfile.MotionExpiryDays`）");
            }

            // ★ **失败别无限重试**（2026-10-03 读日志揪出）：同一动议连续失败到线 ⇒ **当场作废**
            //   （旧的"退回待批"会每轮拿同一条失效轨重撞一遍：实测 8 轮、每轮还附赠 `[派系表态]` 若干行）；
            //   成功即清计数，避免误伤"偶尔失败一次"的动议。
            if (ok)
            {
                MotionFailCounts.Remove(motion.Id);
            }
            else
            {
                int fails = MotionFailCounts.TryGetValue(motion.Id, out var fc) ? fc + 1 : 1;
                MotionFailCounts[motion.Id] = fails;
                if (fails >= MotionFailRetryLimit)
                {
                    MotionFailCounts.Remove(motion.Id);
                    ClanMotionRegistry.Decide(motion, false, null, RoundtableEngine.CurrentDay);
                    RoundtableDiagnostics.LogError($"[立族·成立] 动议 {motion.Id} 连续执行失败 {fails} 次 ⇒ **当场作废**（不再退回待批；2026-10-03 防空转）");
                }
            }
            // AI 家族的成立不必逐个打扰玩家（会议播报会带出）；只有**玩家自己提的**才必须回报。
            if (!motion.IsFromPlayerClan) return;

            string fiefName = fief.Name?.ToString() ?? fiefId;
            RoundtableDiagnostics.Notify(ok
                ? (payInGold
                    ? Localizer.Get("motion_ruler_approved_gold", kingdom.Name, fiefName, SourceSupportGoldFor(kingdom))
                    : Localizer.Get("motion_ruler_approved_fief", kingdom.Name, fiefName))
                : Localizer.Get("motion_exec_failed"));

        }

        /// <summary>
        /// **主家提议拆出的自家封地**（**双轨制 · 2026-09-21**）——动议"带地"的取数口。
        ///
        /// 拿得出（<see cref="SourceCanOfferFief"/>）⇒ 返回自家一块地（**稳定取 `StringId` 最小者**，
        /// 不随意挑：同存档两次求值必须同结果，否则动议内容会飘）；拿不出 ⇒ 空串（⇒ **钱轨**）。
        ///
        /// ⚠️ 这只是**提议**——是否真的拆由审批方（君主）定，落在 `ClanMotionRecord.CostPaidInGold`。
        /// </summary>
        private static string PickOfferFief(Clan source)
        {
            var own = SourceOwnFiefs(source);
            return own.Count >= SourceOfferFiefMinFiefs ? own[0].StringId : "";
        }

        /// <summary>
        /// **君主从自己的封地里划一块**（**钱轨专用 · 2026-09-21 订正**）。
        ///
        /// ⚠️ **旧版 `PickAutoFief` 先从主家封地挑**——等于把"地轨"的语义**写死在了 AI 自批里**，
        /// 而玩家审批路径根本没有这一条 ⇒ 就是用户指出的断点。现按双轨拆开：
        /// **主家出不出地由动议的 `OfferedSettlementId` 表达**，本方法**只管君主自己出地**。
        ///
        /// 选不出时返回空串：动议仍记为已批准，**封地留待执行序列 ⓪ 拦截**——
        /// 不在此处硬造一块地（那会越权改世界，违反红线 8）。
        /// </summary>
        private static string PickRulerFief(Kingdom kingdom)
        {
            // ⚠️⚠️ **2026-09-25 订正（一次真的坏过事的口径错）**：`Clan.Fiefs` 的元素是 **`Town`**，
            //    而 `Town.StringId` **不是**据点的 `StringId` —— 实测（NavalDLC 地图）
            //    `castle_V4`（据点）↔ `castle_comp_V4`（Town）；旧版直接取 `Town.StringId` 会得到一个
            //    **任何 `Settlement` 都不匹配**的 id ⇒ `ExecuteMotion` 只能中止。
            //    实机证据：`[立族·成立] 中止：动议 … 的封地 castle_comp_B8 / castle_comp_V4 解析不到`
            //    （2026-09-25 14:45:56，两条钱轨动议双双未执行）。
            //    口径与 `SourceOwnFiefs` / `FiefAuctionEngine` 一致：**要的是 `Town.Settlement` 这层壳**。
            var ruler = kingdom?.RulingClan?.Fiefs?
                .Where(s => s != null && (s.IsTown || s.IsCastle) && s.Settlement != null)
                .Select(s => s.Settlement)
                .ToList();
            // 2026-09-25 订正：**划完仍须自留 <see cref="RulerFiefKeepMin"/> 块**——君主只剩一座城时，
            // 不该为了给别人立族而把自己变成无地家族（用户 2026-09-25 指出的场景）。
            // 划不出 ⇒ 返回空串 ⇒ 调用方**否决**动议（不写空头批文）。
            if (ruler != null && ruler.Count > RulerFiefKeepMin)
            {
                ruler.Sort((a, b) => string.CompareOrdinal(a.StringId, b.StringId));
                return ruler[0].StringId;
            }
            return "";
        }

    }
}
