using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;      // ChangeRelationAction：撕毁盟约时降族长关系
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Party;        // MobileParty / AiBehavior：君主训示要落到部队上
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **RoundtableEngine · 家族政治组 —— 玩家人脉与君主训示**（两个 `#region` 原样保留；
    /// **2026-10-02 纯搬移** · 评价报告 §五 第 3 件「顶千行类」）。
    ///
    /// 搬移原则：**逻辑与注释一字不改、公共 API 与调用点零改动**；本类早已是 `partial`。
    /// 归组依据：作者原文件的 `#region` 分界（见段内标记）。
    /// </summary>
    public static partial class RoundtableEngine
    {
        #region 玩家亲自经营人脉（2026-09-13）

        // 需求背景（用户点名）："NPC 拉了私盟也看不出来，玩家也不参与这个模块的活动"。
        // 事实核查后确认两点都是真的：
        //   · 私盟/派系**只**在详细日志里留痕，玩家在界面上无从得知谁与谁结了盟——
        //     而它们实实在在影响投票背书与角逐让位，等于玩家的政治判断被蒙在鼓里；
        //   · 唯一的玩家侧路径是 TryFormPacts 的**自动**结盟（关系 ≥30 自己就结上了），
        //     玩家不但没得选，甚至事后才知道。
        // 本区补上"看得见 + 做得了"两件事：上面那些只读查询供界面列全貌，
        // 下面这些是玩家**亲自出手**的三个动作（结盟 / 解盟 / 结派）。

        /// <summary>玩家主动缔结私盟需付的影响力。</summary>
        public const int PlayerPactInfluenceCost = 100;

        /// <summary>玩家主动缔结私盟需付的第纳尔。</summary>
        public const int PlayerPactGoldCost = 20000;

        /// <summary>
        /// 玩家主动缔结私盟的关系下限。
        /// **刻意低于自动路径的 <see cref="ProactivePactRelation"/>(30)**：自动路径只认"关系够好"，
        /// 玩家则可以用钱与影响力补上人情的差额——这正是"玩家能动性"的落点。
        /// 但再低也不能低于 0：仇家不会因为几万第纳尔就与你结盟，那是收买不是结盟。
        /// </summary>
        public const int PlayerPactMinRelation = 0;

        /// <summary>撕毁盟约的关系代价（对方族长对你的观感下降）。</summary>
        private const int BreakPactRelationPenalty = 10;

        /// <summary>
        /// 玩家结派所需的关系门槛——**与自动路径同一把尺子**（<see cref="FactionPairRelation"/>，2026-09-27 由 40 调为 25）。
        /// 此处只作对外暴露，不给任何折扣：结盟可以花钱补人情（见 PlayerPactMinRelation），
        /// 结派不行——那是政治认同，买来的派系一遇风浪就散，不如不给玩家这条捷径。
        /// </summary>
        public static int PlayerFactionRelation => FactionPairRelation;

        /// <summary>
        /// 玩家**能否做"缔结私盟"这件事**——与具体对象无关的那部分前置条件。
        ///
        /// 为何单独抽出来：界面**一级的动作行**与**二级的每一行**必须说同一句话。
        /// 旧版一级动作行一律点亮，玩家钻进去却看到一整屏灰（君主点"组建派系"必是如此），
        /// 与类注释所标榜的"不静默"背道而驰。故此处既是二级
        /// <see cref="PlayerPactBlockReason"/> 的前半段，也是界面一级的置灰依据——
        /// "同源"由此落在代码结构上，而不只是句口号。
        /// </summary>
        public static string PlayerPactActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 与自动路径同规（见 TryFormPacts）：仗没打完，政治重心不在此
            if (StrategicCulture.IsKingdomAtWar(kingdom)) return Localizer.Get("politics_block_at_war");
            return null;
        }

        /// <summary>
        /// 玩家**能否做"组建派系"这件事**——与具体对象无关的那部分前置条件（同
        /// <see cref="PlayerPactActionBlockReason"/>：一级与二级同源）。
        /// </summary>
        public static string PlayerFactionActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 与自动路径同规：**君主不结派**（君主本就是派系的天然对立面，下场结派等于国中之国）
            if (playerClan == kingdom.RulingClan) return Localizer.Get("politics_block_ruler_no_faction");
            if (HasFaction(state, playerClan)) return Localizer.Get("politics_block_already_in_faction");
            return null;
        }

        /// <summary>
        /// 玩家能否与 <paramref name="other"/> 缔结私盟；能则返回 null，不能则返回原因。
        /// **判据与执行同源**：<see cref="PlayerForgePact"/> 用的是同一个方法，
        /// 于是界面上显示的"为何不可"与真正拒绝的理由**不可能出现两套说法**。
        /// </summary>
        public static string PlayerPactBlockReason(Kingdom kingdom, KingdomState state, Clan other)
        {
            // 先过"这件事本身能不能做"的闸（与一级动作行共用），再看与具体对象的条件
            string gate = PlayerPactActionBlockReason(kingdom, state);
            if (gate != null) return gate;

            var playerClan = Clan.PlayerClan;
            if (other == null || other == playerClan) return Localizer.Get("politics_block_pact_self");
            if (other.Leader == null) return Localizer.Get("politics_block_pact_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (HasPact(state, playerClan, other)) return Localizer.Get("politics_block_pact_exists", other.Name);

            // **私盟排他**（**2026-09-26 用户裁决**）：**两侧都要还有余量**才能谈 ——
            //   ① 自己已满 ⇒ 先撕一份再来；② **对方已满** ⇒ 同样不能结（只拦玩家自己等于白拦：
            //   AI 之间照样能把某一家堆成"多盟在身"）。两条判据与 AI 两处创建点**同源**（`CanClanFormNewPact`）。
            // ⚠️ 放在"是否已有盟约"（上一行）**之后**：同一对家族重复结盟的提示更具体，优先报那条。
            if (!CanClanFormNewPact(state, playerClan))
                return Localizer.Get("politics_block_pact_full", MaxPactsPerClan, PactCountOf(state, playerClan));
            if (!CanClanFormNewPact(state, other))
                return Localizer.Get("politics_block_pact_target_full", other.Name, MaxPactsPerClan);

            // **按类型排他 · 玩家侧同一把尺**（**2026-10-05 补**）：此前只有 `CanSignPact`（AI 私人行为那条路）核同类，
            // 玩家界面与 `PlayerForgePact` 都没核 ⇒ **非联邦也能签两份军事盟**（破坏 2026-10-04 定的基线）。
            // 判据与 AI 侧同源（`PactKindCountOf`／`PactKindCapOf` 读政体档案：基准 1 份/轨、**联邦 2 份/轨**）；
            // 类别取 `PendingPactKind`（UI 选轨后写入，落账时用的也是它）。
            if (!PactKindHasRoom(state, playerClan, PendingPactKind))
                return Localizer.Get("pact_reason_same_kind", playerClan.Name, PactKindName(PendingPactKind));
            if (!PactKindHasRoom(state, other, PendingPactKind))
                return Localizer.Get("pact_reason_same_kind", other.Name, PactKindName(PendingPactKind));

            int rel = playerClan.GetRelationWithClan(other);

            // **背盟污点（2026-10-02 第 5 批 · 案二 §六；三处同源之②③：界面禁批 ＋ 执行前拦截，两处都走本方法）**：
            // 对方有污点 ⇒ 门槛 +15、费用 ×1.5；**我**背过盟 ∧ 对方是名节之士 ⇒ 对方拒签（只拦 NPC 一侧，
            // 玩家自己的取向不拦 —— 红线 8：不代玩家决策）。开关关闭 ⇒ 污点按 0 读，逐字同旧。
            bool depthOn = RoundtableSettings.Instance?.PactFactionDepthEnabled == true;
            int myTaint = depthOn ? TaintOf(state, playerClan) : 0;
            int otherTaint = depthOn ? TaintOf(state, other) : 0;
            int needRel = PlayerPactMinRelation + PactTaint.ThresholdBonusFor(otherTaint);

            if (rel < needRel)
                return otherTaint > 0
                    ? Localizer.Get("politics_block_pact_taint_relation", other.Name, rel, needRel)
                    : Localizer.Get("politics_block_pact_relation", other.Name, rel, needRel);

            var po = GetClanTraitProfile(other);
            if (myTaint > 0
                && PactTaint.IsHonorDominant(po.Valor, po.Calculating, po.Honor, po.Mercy, po.Generosity))
                return Localizer.Get("politics_block_pact_taint_honor", other.Name);

            int infCost = (int)(PlayerPactInfluenceCost * PactTaint.CostMultiplierFor(otherTaint));
            int goldCost = (int)(PlayerPactGoldCost * PactTaint.CostMultiplierFor(otherTaint));

            if (playerClan.Influence < infCost)
                return Localizer.Get("politics_block_pact_influence", infCost, (int)playerClan.Influence);
            if (playerClan.Gold < goldCost)
                return Localizer.Get("politics_block_pact_gold", goldCost, playerClan.Gold);
            return null;
        }

        /// <summary>
        /// 玩家**亲自**与某家族缔结私盟：付影响力 + 第纳尔，盟约即刻生效（期限同主动路径 90 天）。
        /// 盟约的作用与 AI 之间的一致——议会上互相背书、角逐中倾向让位（见 DraftGenerator / FiefAuctionEngine）。
        /// </summary>
        public static bool PlayerForgePact(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = kingdom != null ? GetOrCreateState(kingdom) : null;

            string block = PlayerPactBlockReason(kingdom, state, other);
            if (block != null)
            {
                // 界面已置灰，这里是**第二道闸**（防界面放了行、状态却已变），失败必留痕并告知玩家
                RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_block", block));
                RoundtableDiagnostics.LogError($"[私盟] 玩家缔盟被拒：{block}");
                return false;
            }

            // 费用与门槛同源（案二 §六：污点对手 ⇒ ×1.5；开关关闭 ⇒ 倍率 1.0）
            // ★ **否决权（2026-10-04 · 批次二）**：对方家族**有权说不** —— 私盟是**两家的约定**，不是单方宣布。
            // **按轨画像判婉拒**（2026-10-05）：对方"愿不愿意"要看**哪一轨**（军事=勇武荣誉／经济=算计慷慨／政治=荣誉仁慈）
            // —— 与 AI 主动路径的 `PactKindWilling` 同一份事由画像（`StanceOfPactKind`），不再用泛指 Pact 画像。
            if (!ConsentEngine.Ask(ConsentEngine.RequestKind.Pact, state, playerClan, other, out string pterms,
                    ConsentEngine.StanceOfPactKind(PendingPactKind)))
            {
                ConsentEngine.LogRefusal(ConsentEngine.RequestKind.Pact, playerClan, other, pterms);
                if (playerClan.Leader != null && other.Leader != null)
                {
                    try { TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(playerClan.Leader, other.Leader, -PactRefusedRelationPenalty); }
                    catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[否决·私盟] 关系变更失败：{ex.GetType().Name}"); }
                }
                RoundtableDiagnostics.Notify(Localizer.Get("veto_pact_refused", other.Name, PactRefusedRelationPenalty));
                return false;
            }

            bool depthOnPay = RoundtableSettings.Instance?.PactFactionDepthEnabled == true;
            int payInf = (int)(PlayerPactInfluenceCost * PactTaint.CostMultiplierFor(depthOnPay ? TaintOf(state, other) : 0));
            int payGold = (int)(PlayerPactGoldCost * PactTaint.CostMultiplierFor(depthOnPay ? TaintOf(state, other) : 0));

            playerClan.Influence -= payInf;
            playerClan.Leader.ChangeHeroGold(-payGold);

            state.Pacts ??= new List<ClanPactRecord>();
            state.Pacts.Add(new ClanPactRecord
            {
                ClanAId = playerClan.StringId,
                ClanBId = other.StringId,
                StartDay = CurrentDay,
                DurationDays = ProactivePactDurationDays,
                Kind = PendingPactKind,   // 三类私盟：按 UI 选定类别（2026-10-05 并入初值，去掉事后补写）
            });

            // 玩家亲自出手是**低频、且事后最需要核对**的事件，故用 LogError（不受「详细日志」
            // 开关控制）——否则开关一关，"玩家到底做过什么"就零留痕（2026-09-13 曾因此误判）。
            // **2026-10-05**：留痕写明**哪一轨 ＋ 该轨给什么**（回合制效果走单一数据源，联邦增强自动出现）。
            RoundtableDiagnostics.LogError(
                $"[私盟] 玩家亲自与 {other.Name} 缔结**{PactKindName(PendingPactKind)}**"
                + $"（关系 {playerClan.GetRelationWithClan(other)}，代价：影响力 {payInf}、{payGold} 第纳尔"
                + $"｜{PactKindEffectLine(kingdom, PendingPactKind)}）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_self", other.Name));
            return true;
        }

        /// <summary>
        /// 玩家主动撕毁与某家族的盟约。**不是免费的**：对方族长对你的观感下降 10 点——
        /// 否则玩家可以随时结盟解盟当调参面板用，而"盟约"二字也就没了分量。
        /// </summary>
        public static bool PlayerBreakPact(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = GetState(kingdom);
            if (playerClan?.Leader == null || other == null || state?.Pacts == null) return false;
            if (!HasPact(state, playerClan, other)) return false;

            state.Pacts.RemoveAll(p => p != null
                && ((p.ClanAId == playerClan.StringId && p.ClanBId == other.StringId)
                 || (p.ClanAId == other.StringId && p.ClanBId == playerClan.StringId)));

                // **背盟污点（2026-10-02 第 5 批 · 案二 §六）**：**盟期中主动撕毁**要留痕（到期自然消散不记），
                // 窗口 720 天、滚动；撕毁的关系代价沿用既有 −10（污点是"新增层"而非"加重层"）。
                // 开关关闭 ⇒ 不记（关态逐字同旧）。
                if (RoundtableSettings.Instance?.PactFactionDepthEnabled == true)
                {
                    FavorLedger.RecordBetrayal(state.PactBetrayals, playerClan.StringId, CurrentDay);
                    RoundtableDiagnostics.LogError(
                        $"[背盟] 玩家 **主动撕毁**与 {other.Name} 的盟约 —— 记背盟污点 +1"
                        + $"（窗口 {PactTaint.WindowDays} 天）");
                }

            var ha = playerClan.Leader;
            var hb = other.Leader;
            if (ha != null && hb != null && ha != hb)
            {
                // 走原生关系变更流程，复用其边界处理（与协防驳回同一套做法）
                try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(ha, hb, -BreakPactRelationPenalty); }
                catch { /* 关系调整失败不影响解盟本身 */ }
            }

            RoundtableDiagnostics.LogError(
                $"[私盟] 玩家撕毁与 {other.Name} 的盟约（关系 −{BreakPactRelationPenalty}）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_broken_self", other.Name));
            return true;
        }

        /// <summary>
        /// 玩家能否与 <paramref name="other"/> 结派（与它结为新派，或加入它所在的派）；
        /// 能则返回 null，不能则返回原因。判据与自动路径同一套阈值（<see cref="FactionPairRelation"/> 等），
        /// 不做付费折扣——结派是政治认同，买不来。
        /// </summary>
        public static string PlayerFactionBlockReason(Kingdom kingdom, KingdomState state, Clan other)
        {
            // 先过"这件事本身能不能做"的闸（与一级动作行共用），再看与具体对象的条件
            string gate = PlayerFactionActionBlockReason(kingdom, state);
            if (gate != null) return gate;

            var playerClan = Clan.PlayerClan;
            if (other == null || other == playerClan) return Localizer.Get("politics_block_faction_self");
            if (other.Leader == null) return Localizer.Get("politics_block_faction_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (other == kingdom.RulingClan) return Localizer.Get("politics_block_faction_ruling", other.Name);

            int rel = playerClan.GetRelationWithClan(other);
            if (rel < PlayerFactionRelation)
                return Localizer.Get("politics_block_faction_relation", other.Name, rel, PlayerFactionRelation);

            // 对方已在派中 → 走"加入"的判据：派未满、与派领袖未反目
            var hisFaction = state.Factions?.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));
            if (hisFaction != null)
            {
                if (hisFaction.MemberClanIds.Count >= MaxFactionSize)
                    return Localizer.Get("politics_block_faction_full", ClanNameOf(hisFaction.LeaderClanId), MaxFactionSize);

                var fLeader = Clan.All.FirstOrDefault(c => c.StringId == hisFaction.LeaderClanId);
                if (fLeader != null && playerClan.GetRelationWithClan(fLeader) < FactionBreakRelationFor(kingdom))
                    return Localizer.Get("politics_block_faction_rival", fLeader.Name, FactionBreakRelationFor(kingdom));

                // 自动路径要求"派内至少有一人与自己关系够好"——此处不必重复要求，
                // 因为玩家**指名**要加入的就是 other 所在的派，而上面已核过与 other 的关系。
                return null;
            }

            return null;   // 双方皆无派 → 结为新派
        }

        /// <summary>
        /// 玩家亲自出手结派：对方无派则结为新派，对方在派中则加入该派。
        /// 领袖仍按**影响力最高者**定（与自动路径同规，见 <see cref="RefreshFactionLeader"/>）——
        /// 于是玩家可能一进去就凭影响力当了首领，也可能只是入伙。
        /// </summary>
        public static bool PlayerForgeFaction(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = kingdom != null ? GetOrCreateState(kingdom) : null;

            string block = PlayerFactionBlockReason(kingdom, state, other);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_block", block));
                RoundtableDiagnostics.LogError($"[派系] 玩家结派被拒：{block}");
                return false;
            }

            // ★ **否决权（2026-10-04）**：对方家族**有权说不**（结派＝两家的约定，不是单方宣布）。
            if (!ConsentEngine.Ask(ConsentEngine.RequestKind.ForgeFaction, state, playerClan, other, out string fterms))
            {
                ConsentEngine.LogRefusal(ConsentEngine.RequestKind.ForgeFaction, playerClan, other, fterms);
                if (playerClan.Leader != null && other.Leader != null)
                {
                    try { TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(playerClan.Leader, other.Leader, -ForgeRefusedRelationPenalty); }
                    catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[否决·结派] 关系变更失败：{ex.GetType().Name}"); }
                }
                RoundtableDiagnostics.Notify(Localizer.Get("veto_forge_refused", other.Name, ForgeRefusedRelationPenalty));
                return false;
            }

            state.Factions ??= new List<ClanFaction>();

            var target = state.Factions.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));

            if (target != null)
            {
                string leaderBefore = ClanNameOf(target.LeaderClanId);
                target.MemberClanIds.Add(playerClan.StringId);
                RefreshFactionLeader(target);
                bool becameLeader = target.LeaderClanId == playerClan.StringId;
                RoundtableDiagnostics.LogError(becameLeader
                    ? $"[派系] 玩家加入以 {leaderBefore} 为首的派系，并凭影响力成为新首领"
                    : $"[派系] 玩家加入以 {leaderBefore} 为首的派系");
                RoundtableDiagnostics.Notify(Localizer.Get(becameLeader
                    ? "notify_faction_player_join_leader"
                    : "notify_faction_player_join", leaderBefore));
                return true;
            }

            // **2026-10-09 用户口径**：雇佣兵**可入派但不可掌印** ⇒ 其一为雇佣兵则另一方领头；
            // **双雇佣兵不许结新派**（同上：谁都不该掌印）。
            if (RoundtableEngine.IsMercenaryClan(playerClan) && RoundtableEngine.IsMercenaryClan(other))
            {
                RoundtableDiagnostics.LogError(
                    $"[派系] 双方均为雇佣兵 ⇒ 不结新派：{playerClan.Name} × {other.Name}");
                return false;
            }
            var leader = RoundtableEngine.IsMercenaryClan(playerClan) ? other
                       : RoundtableEngine.IsMercenaryClan(other) ? playerClan
                       : (playerClan.Influence >= other.Influence ? playerClan : other);
            var junior = leader == playerClan ? other : playerClan;
            state.Factions.Add(new ClanFaction
            {
                LeaderClanId = leader.StringId,
                MemberClanIds = new List<string> { leader.StringId, junior.StringId },
                StartDay = CurrentDay,
            });
            RoundtableDiagnostics.LogError($"[派系] 玩家与 {other.Name} 结为新派系，以 {leader.Name} 为首");
            RoundtableDiagnostics.Notify(Localizer.Get(leader == playerClan
                ? "notify_faction_player_form_self_leader"
                : "notify_faction_player_form_other_leader", other.Name));
            return true;
        }

        /// <summary>
        /// 贵族对国政的基线满意度（蓝图 §4.1 第二步公式）：
        /// 支持度 = 本我指数×本我权重 + 自我指数×自我权重 + 超我指数×超我权重。
        /// 它衡量"愿不愿意跟国家干"；对具体草案还要再乘一层性格契合度（见 DraftGenerator）。
        /// </summary>
        public static float CalculateClanSupport(KingdomState state, Clan clan)
        {
            if (clan.Leader == null) return 0f;

            var w = GetClanTraitWeights(clan);
            return Clamp0To100(state.IdIndex * w.Id + state.EgoIndex * w.Ego + state.SuperEgoIndex * w.Super);
        }

        /// <summary>
        /// 特质等级 [-2,2] 归一化到 [0,1]。
        /// 直接接收等级值而非 TraitObject：该类型的命名空间在 1.5.2 中未能确认，
        /// 传值可以完全绕开对它的引用，语义不变。
        /// </summary>
        private static float NormalizeTraitLevel(int traitLevel)
            => Clamp0To1((traitLevel + 2) / 4f);

        #endregion

        #region 君主训示（2026-09-13 立）

        // 缘起：玩家是君主，三条政治动作却全不可用——缔结私盟要和平（他常年作战）、
        // 组建派系**永久不可**（君主不结党）、解除盟约要有盟可解（他从没结成过）。
        // 于是点开界面只能看，什么也做不了。
        //
        // 定案（用户 2026-09-13）：开战就安心打仗，结党营私留到和平时期；
        // 君主**能看、能给派系老大递句话**就够了——"你们这一派多拉些军团打一打"、
        // "你们这个派系该多守守本土"。故本段只做「训示」，不开战时的口子。

        /// <summary>训示的有效期（游戏日）。到期自然失效，君主需重申——免得一次点击定终身。</summary>
        public const int DirectiveDurationDays = 90;

        /// <summary>
        /// 首领愿意领命所需的关系门槛。
        /// 训示是「建议」而非「命令」：交情不够，对方**婉拒**——于是"君主能否号令朝堂"
        /// 落回平日的人情经营，而不是一个按下必成的按钮。
        /// </summary>
        public const int DirectiveObeyRelation = 10;

        /// <summary>倾向调剂的持续小时数。超时后游戏自身的判断自动接管，故每日需重新下发。</summary>
        private const float DirectiveInitiativeHours = 30f;

        /// <summary>主动出击的倾向：高进攻、低规避。</summary>
        private const float AggressiveAttackInitiative = 2f;
        private const float AggressiveAvoidInitiative = 0.5f;

        /// <summary>固守本土的倾向：低进攻、高规避。</summary>
        private const float DefensiveAttackInitiative = 0.5f;
        private const float DefensiveAvoidInitiative = 2f;

        /// <summary>训示的名称。界面与日志共用这一份，避免两处各写一套说法。</summary>
        public static string DirectiveName(FactionDirective directive)
        {
            switch (directive)
            {
                case FactionDirective.Aggressive: return Localizer.Get("directive_aggressive");
                case FactionDirective.Defensive: return Localizer.Get("directive_defensive");
                default: return Localizer.Get("directive_none");
            }
        }

        /// <summary>该派系**当前仍然有效**的训示（没下过、或已过期，都返回 None）。</summary>
        public static FactionDirective ActiveDirective(ClanFaction faction)
        {
            if (faction == null || faction.Directive <= 0) return FactionDirective.None;
            if (CurrentDay - faction.DirectiveDay >= DirectiveDurationDays) return FactionDirective.None;
            return (FactionDirective)faction.Directive;
        }

        /// <summary>训示剩余天数；无训示返回 0。</summary>
        public static int DirectiveRemainingDays(ClanFaction faction)
        {
            if (ActiveDirective(faction) == FactionDirective.None) return 0;
            int left = DirectiveDurationDays - (CurrentDay - faction.DirectiveDay);
            return left > 0 ? left : 0;
        }

        /// <summary>
        /// 玩家（君主）能否训示派系；能则返回 null，否则返回原因。
        /// 与其余玩家动作同规：**一级动作行的置灰依据，就是执行时的判据**。
        /// </summary>
        public static string PlayerDirectiveActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 2026-10-03 封臣口径：君主可训示；非君主时**若我正是某派系的领袖**也可直接训示（优先级：君主 > 领袖 > 成员建议）
            if (playerClan != kingdom.RulingClan)
            {
                var myFaction = RoundtableEngine.FactionOf(state, playerClan);
                if (myFaction == null || myFaction.LeaderClanId != playerClan.StringId)
                    return Localizer.Get("politics_block_directive_not_ruler");
            }
            if ((state.Factions?.Count ?? 0) == 0)
                return Localizer.Get("politics_block_directive_no_faction");
            return null;
        }
        /// <summary>
        /// **成员提建议**（2026-10-03 用户口径：领袖可直接训示；**成员只能提建议，由派系领袖裁决是否通过**）。
        /// 能提的条件：我是某派系成员（非领袖）且该派系当前没有待裁决建议。
        /// </summary>
        public static string PlayerAdviceActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            var f = FactionOf(state, playerClan);
            if (f == null) return Localizer.Get("politics_block_advice_not_member");
            if (f.LeaderClanId == playerClan.StringId) return Localizer.Get("politics_block_advice_is_leader");
            if (!string.IsNullOrEmpty(f.PendingAdviceFromClanId)) return Localizer.Get("politics_block_advice_pending");
            return null;
        }

        /// <summary>提出建议：写入派系**待裁决位**（不直接改派系立场）。</summary>
        public static bool PlayerProposeAdvice(Kingdom kingdom, KingdomState state, ClanFaction faction, FactionDirective advice)
        {
            if (faction == null || PlayerAdviceActionBlockReason(kingdom, state) != null) return false;
            faction.PendingAdviceFromClanId = Clan.PlayerClan?.StringId;
            faction.PendingAdviceKind = (int)advice;
            faction.PendingAdviceDay = CurrentDay;
            RoundtableDiagnostics.LogError($"[派系·建议] {Clan.PlayerClan?.Name} 向派系提出建议（{advice}）⇒ 待领袖裁决");
            return true;
        }

        /// <summary>**领袖裁决**能否进行：我是该派系领袖（或本国君主）且确有在待裁决的建议。</summary>
        public static string PlayerAdviceResolveBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan == null) return Localizer.Get("politics_block_no_data");
            var f = FactionOf(state, playerClan);
            if (f == null || string.IsNullOrEmpty(f.PendingAdviceFromClanId)) return Localizer.Get("politics_block_advice_none");
            bool canJudge = playerClan == kingdom.RulingClan || f.LeaderClanId == playerClan.StringId;
            return canJudge ? null : Localizer.Get("politics_block_advice_not_leader");
        }

        /// <summary>裁决：**通过 ⇒ 按正式训示执行**（复用 `PlayerIssueDirective`）；**驳回 ⇒ 清位并留痕**。</summary>
        public static bool PlayerResolveAdvice(Kingdom kingdom, KingdomState state, bool accept)
        {
            if (PlayerAdviceResolveBlockReason(kingdom, state) != null) return false;
            var f = FactionOf(state, Clan.PlayerClan);
            if (f == null) return false;
            var kind = (FactionDirective)f.PendingAdviceKind;
            string from = f.PendingAdviceFromClanId;
            f.PendingAdviceFromClanId = null;
            f.PendingAdviceKind = 0;
            f.PendingAdviceDay = 0;
            if (accept)
            {
                PlayerIssueDirective(kingdom, state, f, kind);
                RoundtableDiagnostics.LogError($"[派系·裁决] **通过**：{from} 的建议成为派系正式方针");
            }
            else
            {
                RoundtableDiagnostics.LogError($"[派系·裁决] **驳回**：{from} 的建议未获通过");
            }
            return true;
        }
        /// <summary>派系命令的影响力代价（2026-10-03 拍板值，登记可改）。</summary>
        public const int FactionOrderInfluenceCost = 50;

        /// <summary>
        /// **派系命令 · 下达**（2026-10-03 派系指挥案）：领袖（或君主）对派系发出的军令。
        /// 复用**已验证**链：`SetMoveBesiegeSettlement` / `SetMoveDefendSettlement`（先例 `ClanPolitics.Player.cs:682/688`）；
        /// 只对"**非主队、未在编军团、行为空闲**"的家族部队下令（口径同既有军令 `:654/661`）；
        /// 影响力按既有惯例扣（`ChangeClanInfluenceAction` ＋ `-Math.Min(cost, 现有)` ＋ try/catch）。
        /// </summary>
        public static bool IssueFactionOrder(Kingdom kingdom, KingdomState state, ClanFaction faction, bool attack, Settlement target, bool raid, out int moved, out string obeyed, out string refused)
        {
            moved = 0;
            obeyed = ""; refused = "";
            var ob = new System.Collections.Generic.List<string>();
            var rf = new System.Collections.Generic.List<string>();
            if (kingdom == null || state == null || faction == null || target == null) return false;
            var orderAsk      = Clan.All.FirstOrDefault(x => x != null && x.StringId == faction.LeaderClanId);   // 施加方（派系领袖家）
            int ordered = 0;
            foreach (var id in faction.MemberClanIds ?? new System.Collections.Generic.List<string>())
            {
                var c = Clan.All.FirstOrDefault(x => x != null && x.StringId == id);
                var party = c?.Leader?.PartyBelongedTo;
                string cname = c?.Name?.ToString() ?? id;

                // ★ **否决权（2026-10-04）**：被征调的家族**有权说不**（部队不是领袖的私产）。婉拒 ⇒ 归入"未动"名单、关系 −5。
                if (orderAsk != null && !ConsentEngine.Ask(ConsentEngine.RequestKind.Mobilize, state, orderAsk, c, out string mterms))
                {
                    rf.Add(cname);
                    ConsentEngine.LogRefusal(ConsentEngine.RequestKind.Mobilize, orderAsk, c, mterms);
                    if (orderAsk.Leader != null && c?.Leader != null)
                    {
                        try { TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(orderAsk.Leader, c.Leader, -MobilizeRefusedRelationPenalty); }
                        catch { }
                    }
                    continue;
                }
                if (party == null || party == MobileParty.MainParty || party.Army != null) { rf.Add(cname); RoundtableDiagnostics.Log($"[派系·命令] {cname} 未动：无可用部队（无部伍／在主队／在军团）"); continue; }
                if (party.DefaultBehavior != AiBehavior.None && party.DefaultBehavior != AiBehavior.Hold) { rf.Add(cname); RoundtableDiagnostics.Log($"[派系·命令] {cname} 未动：部队正忙（{party.DefaultBehavior}）"); continue; }
                try
                {
                    if (raid) { foreach (var v in target.BoundVillages) { var vs = v?.Settlement; if (vs != null) party.SetMoveRaidSettlement(vs, MobileParty.NavigationType.Default, false); } }
                    else if (attack) party.SetMoveBesiegeSettlement(target, MobileParty.NavigationType.Default);
                    else party.SetMoveDefendSettlement(target, false, MobileParty.NavigationType.Default);
                    ob.Add(cname);
                    ordered++;
                }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[派系·命令] {c?.Name} 下令失败：{ex.GetType().Name}: {ex.Message}");
                    rf.Add(cname);
                }
            }
            moved = ordered;
            obeyed = string.Join(Localizer.Get("politics_list_sep"), ob);
            refused = string.Join(Localizer.Get("politics_list_sep"), rf);
            if (ordered <= 0)
            {
                RoundtableDiagnostics.Log($"[派系·命令] 无可下令的家族部队（目标 {target.Name}）⇒ 本次不消耗影响力");
                return false;
            }
            var me = Clan.PlayerClan;
            if (me != null && me.Influence > 0f)
            {
                try { TaleWorlds.CampaignSystem.Actions.ChangeClanInfluenceAction.Apply(me, -Math.Min((float)FactionOrderInfluenceCost, me.Influence)); }
                catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[派系·命令] 影响力扣除失败：{ex.GetType().Name}"); }
            }
            RoundtableDiagnostics.LogError(
                $"[派系·命令] {me?.Name} 下达**{(raid ? "机动攻击" : attack ? "主动出击" : "领土防御")}** → {target.Name}｜调动 {ordered} 支部队｜影响力 -{FactionOrderInfluenceCost}");
            return true;
        }

        /// <summary>
        /// **派系命令 · 建议**（成员）：复用同一套选择链，但**只写待裁决位（含目标）**，不执行。
        /// </summary>
        public static bool ProposeFactionOrder(Kingdom kingdom, KingdomState state, ClanFaction faction, bool attack, Settlement target, bool raid = false)
        {
            if (faction == null || target == null) return false;
            if (PlayerAdviceActionBlockReason(kingdom, state) != null) return false;
            faction.PendingAdviceFromClanId = Clan.PlayerClan?.StringId;
            faction.PendingAdviceKind = raid ? 3 : (attack ? 1 : 2);                 // 自有编码：1＝主动出击／2＝领土防御
            faction.PendingAdviceTargetId = target.StringId;
            faction.PendingAdviceDay = CurrentDay;
            RoundtableDiagnostics.LogError(
                $"[派系·命令·建议] {Clan.PlayerClan?.Name} 建议**{(attack ? "主动出击" : "领土防御")}** → {target.Name}｜待领袖裁决");
            return true;
        }

        /// <summary>缩小：把某家族踢出本派系（2026-10-03 拍板：关系 −25 ＋ 双向留痕；**不记背盟污点**）。</summary>
        public const int FactionExpelRelationPenalty = 25;

        /// <summary>**否决权的婉拒代价**（2026-10-04 · 变更案《否决权》§四）：吸收 −10／征调 −5／结派 −5。</summary>
        public const int AbsorbRefusedRelationPenalty = 10;
        public const int MobilizeRefusedRelationPenalty = 5;
        public const int ForgeRefusedRelationPenalty = 5;
        public const int PactRefusedRelationPenalty = 3;

        /// <summary>**吸收**的关系收益（与"踢出"的惩罚对称：拉进来是好事）。</summary>
        public const int FactionAbsorbRelationGain = 10;

        /// <summary>
        /// **派系控制 · 扩大 ⇒ 吸收新家族**（2026-10-03 夜 · 用户四改："扩大派系……这里不是应该是一个吸收新家族加入派系的页面吗？"）。
        ///
        /// 与"结派"（`PlayerForgeFaction`）的语义差别（**这正是用户指出的**）：
        ///   · 结派＝**双方都在局外** ⇒ 生新派；或对方在派中 ⇒ **我入伙**；
        ///   · 吸收＝**我已在本派当家** ⇒ 把一个**无派**家族**拉进我的派**，**领袖不变**（仍按影响力最高者，见 `RefreshFactionLeader`）。
        /// 故结派页（"与谁结派"）**不能**拿来当吸收页用：它把"我已入派"判为禁行（"先退出再说"），吸收恰恰要在这时进行。
        ///
        /// 判据（**复用既有常量与闸门口径**，不新立一套）：我是本派系领袖（或君主）；目标家**不在任何派系**；
        /// 在本王国、有家主、非统治家族；与**我**关系 ≥ `PlayerFactionRelation`；本派系未满（`MaxFactionSize`）。
        /// 返回 null ＝可吸收；否则返回**具名禁行理由**（可直接用作行内置灰原因）。
        /// </summary>
        public static string AbsorbBlockReason(Kingdom kingdom, KingdomState state, ClanFaction faction, Clan other)
        {
            var me = Clan.PlayerClan;
            if (state == null || faction == null) return Localizer.Get("politics_block_absorb_no_faction");
            if (me == null || (faction.LeaderClanId != me.StringId && me != kingdom?.RulingClan))
                return Localizer.Get("politics_block_absorb_not_leader");
            if (other == null || other == me) return Localizer.Get("politics_block_faction_self");
            if (other.Leader == null) return Localizer.Get("politics_block_faction_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (other == kingdom.RulingClan) return Localizer.Get("politics_block_faction_ruling", other.Name);

            // ⚠ 已在派中的家族**不属本页**：吸收只管"无派 ⇒ 入我派"，对方有派要走结派/入伙（否则会把人从别派硬拽走）
            var hisFaction = state.Factions?.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));
            if (hisFaction != null)
                return Localizer.Get("politics_block_absorb_in_faction", other.Name, ClanNameOf(hisFaction.LeaderClanId));

            if (faction.MemberClanIds != null && faction.MemberClanIds.Count >= MaxFactionSize)
                return Localizer.Get("politics_block_faction_full", ClanNameOf(faction.LeaderClanId), MaxFactionSize);

            int rel = me.GetRelationWithClan(other);
            if (rel < PlayerFactionRelation)
                return Localizer.Get("politics_block_faction_relation", other.Name, rel, PlayerFactionRelation);

            return null;
        }

        /// <summary>
        /// **吸收执行**：判据走 <see cref="AbsorbBlockReason"/>；关系 ＋<see cref="FactionAbsorbRelationGain"/>；
        /// 双向留痕 ＋ 左下角通知（用户口径：动作反馈走通知，不另开回执页）。
        /// </summary>
        public static bool AbsorbIntoFaction(Kingdom kingdom, KingdomState state, ClanFaction faction, Clan other)
        {
            string block = AbsorbBlockReason(kingdom, state, faction, other);
            if (block != null)
            {
                RoundtableDiagnostics.LogError($"[派系·扩大] 吸收被拒：{block}");
                RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_block", block));
                return false;
            }

            var me = Clan.PlayerClan;
            // ★ **否决权（2026-10-04）**：被吸收家族**有权说不**（变更案《否决权》§二.1）。
            //   AI 走性格函数裁决；玩家侧由界面弹确认页（批次四，走同一条婉拒路径）。
            if (!ConsentEngine.Ask(ConsentEngine.RequestKind.Absorb, state, me, other, out string cterms))
            {
                ConsentEngine.LogRefusal(ConsentEngine.RequestKind.Absorb, me, other, cterms);
                if (me.Leader != null && other.Leader != null)
                {
                    try { TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(me.Leader, other.Leader, -AbsorbRefusedRelationPenalty); }
                    catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[否决·吸收] 关系变更失败：{ex.GetType().Name}"); }
                }
                RoundtableDiagnostics.Notify(Localizer.Get("veto_absorb_refused", other.Name, AbsorbRefusedRelationPenalty));
                return false;
            }

            string leaderIdBefore = faction.LeaderClanId;   // ⚠ 记 **ID**（原来记的是"名字"却拿去和 ID 比 ⇒ `leaderChanged` 恒真、每次都假报"领袖改任"，2026-10-03 夜 读日志揪出）
            if (faction.MemberClanIds == null) faction.MemberClanIds = new System.Collections.Generic.List<string>();
            faction.MemberClanIds.Add(other.StringId);
            RefreshFactionLeader(faction);
            bool leaderChanged = faction.LeaderClanId != leaderIdBefore;

            if (me?.Leader != null && other.Leader != null)
            {
                try
                {
                    TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                        me.Leader, other.Leader, FactionAbsorbRelationGain);
                }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[派系·扩大] 关系变更失败：{ex.GetType().Name}");
                }
            }

            RoundtableDiagnostics.LogError(
                $"[派系·扩大] {me?.Name} 吸收 {other.Name} 入派｜现在 {faction.MemberClanIds.Count} 家｜关系 +{FactionAbsorbRelationGain}"
                + (leaderChanged ? $"｜⚠ 领袖改由 {ClanNameOf(faction.LeaderClanId)} 担任（影响力更高）" : ""));
            RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_absorb", other.Name, ClanNameOf(faction.LeaderClanId)));
            return true;
        }

        public static bool ExpelFromFaction(Kingdom kingdom, KingdomState state, ClanFaction faction, Clan target)
        {
            var me = Clan.PlayerClan;
            if (faction == null || target == null || me == null || state == null) return false;
            if (faction.LeaderClanId != me.StringId && me != kingdom?.RulingClan) return false;
            if (faction.MemberClanIds == null || !faction.MemberClanIds.Contains(target.StringId)) return false;
            if (target.StringId == faction.LeaderClanId) return false;
            faction.MemberClanIds.Remove(target.StringId);
            if (me.Leader != null && target.Leader != null)
            {
                try { TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(me.Leader, target.Leader, -FactionExpelRelationPenalty, true); }
                catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[派系·缩小] 关系变更失败：{ex.GetType().Name}"); }
            }
            RoundtableDiagnostics.LogError($"[派系·缩小] {me.Name} 把 {target.Name} 踢出派系｜关系 -{FactionExpelRelationPenalty}｜双向留痕（不记背盟污点）");
            return true;
        }

        /// <summary>定位调整：改本派系三标签（政治／军事／经济，各一档）。</summary>
        public static bool ReAlignFaction(Kingdom kingdom, KingdomState state, ClanFaction faction, int pol, int mil, int eco)
        {
            var me = Clan.PlayerClan;
            if (faction == null || me == null || state == null) return false;
            if (faction.LeaderClanId != me.StringId && me != kingdom?.RulingClan) return false;
            // ★ **异议过半回退的锚点**（**2026-10-04 · 变更案《国策与派系异议》#10③**）：
            // 调整**之前**先把当前三标签存成"上次定位快照"，并记录调整日（兼作回退冷却锚点）——
            // 若派内离心成员**过半数**，`UpdateFactions` 会把三标签**退回这一版**（并清纪律下限）。
            faction.PrevStancePol = faction.StancePol;
            faction.PrevStanceMil = faction.StanceMil;
            faction.PrevStanceEco = faction.StanceEco;
            faction.LastReAlignDay = CurrentDay;

            faction.StancePol = Math.Max(-1, Math.Min(1, pol));
            faction.StanceMil = Math.Max(-1, Math.Min(1, mil));
            faction.StanceEco = Math.Max(-1, Math.Min(1, eco));
            RoundtableDiagnostics.LogError($"[派系·定位] {me.Name} 调整三标签 ⇒ 政治 {faction.StancePol}／军事 {faction.StanceMil}／经济 {faction.StanceEco}");
            return true;
        }

        /// <summary>
        /// **异议罢免领袖 · 发起罢免（玩家侧 · 可用性判据）**（**2026-10-04** · 用户口径："**人头过半**即可罢免"）。
        /// null ⇒ 可用；否则给出**置灰原因**（UI 用它显隐/置灰；执行入口再做一次同样判定 ⇒ 两道闸同源）。
        /// </summary>
        public static string FactionRecallBlockReason(KingdomState state)
        {
            var me = Clan.PlayerClan;
            if (state == null || me == null) return Localizer.Pick("没有政局数据", "No politics state");

            var f = FactionOf(state, me);
            if (f == null) return Localizer.Pick("我不在任何派系里", "You are in no faction");
            if (f.LeaderClanId == me.StringId) return Localizer.Pick("我是本派领袖——罢免自己说不通", "You lead this faction");
            if (CurrentDay - f.LastRecallDay < FactionRecallCooldownDays)
                return Localizer.Pick($"本派刚罢免过领袖（{FactionRecallCooldownDays} 天冷却中）", "A recall was held recently");

            var dissent = DissentMembers(f, out int nonLeaderCount);
            float need = FactionRecallThresholdRatio(state);
            if (nonLeaderCount <= 0 || dissent.Count <= nonLeaderCount * need)
                return Localizer.Pick($"离心成员 {dissent.Count}/{nonLeaderCount} 未过门槛（需 ＞{need:P0}）",
                                      $"Dissent {dissent.Count}/{nonLeaderCount} below the bar (>{need:P0})");
            return null;
        }

        /// <summary>
        /// **异议罢免领袖 · 发起罢免（玩家侧）**（**2026-10-04**）。
        /// **多数决、不走 `ConsentEngine`** —— 罢免不是跟领袖谈判（那是权柄的回收，不是谈判桌上的事）；
        /// 条件满足即成立，落账与 AI 自动检视共用 `ExecuteRecall`（唯一落点 ⇒ 换人规则与留痕不会两套）。
        /// </summary>
        public static bool PlayerRecallFactionLeader(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return false;
            if (FactionRecallBlockReason(state) != null) return false;   // 第二道闸

            var f = FactionOf(state, Clan.PlayerClan);
            if (f?.MemberClanIds == null) return false;

            var dissent = DissentMembers(f, out int nonLeaderCount);
            bool ok = ExecuteRecall(kingdom, state, f, dissent.Count, nonLeaderCount);
            if (ok)
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    $"[派系罢免] 你发起了罢免：本派已改选领袖（离心 {dissent.Count}/{nonLeaderCount}）",
                    $"[Faction recall] You called a recall: the faction has a new leader ({dissent.Count}/{nonLeaderCount})"));
            return ok;
        }

        /// <summary>
        /// **派系主张异议 · 退派抗议（玩家侧 · 可用性判据）**（**2026-10-04 · 变更案《国策与派系异议》#10②**）。
        /// null ⇒ 可用；否则给出**置灰原因**（UI 用它显隐/置灰；执行入口再做一次同样判定 ⇒ 两道闸同源）。
        /// </summary>
        public static string PlayerFactionProtestBlockReason(KingdomState state)
        {
            var me = Clan.PlayerClan;
            if (state == null || me == null) return Localizer.Pick("没有政局数据", "No politics state");

            var f = FactionOf(state, me);
            if (f == null) return Localizer.Pick("我不在任何派系里", "You are in no faction");
            if (f.LeaderClanId == me.StringId) return Localizer.Pick("我是本派领袖——异议自己说不通", "You lead this faction");

            int dist = StanceDistanceToFaction(f, me);
            if (dist < FactionStanceDisagree)
                return Localizer.Pick($"我与本派主张距离 {dist} < {FactionStanceDisagree}，无由抗议",
                                      $"Stance gap {dist} < {FactionStanceDisagree} - no grounds to protest");
            return null;
        }

        /// <summary>
        /// **派系主张异议 · 退派抗议（玩家侧）**（**2026-10-04 · 变更案《国策与派系异议》#10②** · 用户口径"三条全上"）。
        ///
        /// 适用：我是**成员而非领袖**，且与本派主张距离 ≥ `FactionStanceDisagree`（离心）。
        /// 效果：**退出该派 ＋ 与领袖关系 −5（`FactionProtestRelationPenalty`）＋ 留痕播报**。
        /// 为什么补这条路：此前玩家身为成员只有"忍着"或"等距离 ≥4 自动退派"两种，**没有个体异议的表达**；
        /// AI 成员侧走同一段口径（见 `UpdateFactions` 里的退派抗议分支）。
        /// </summary>
        public static bool PlayerLeaveFactionProtest(Kingdom kingdom, KingdomState state)
        {
            var me = Clan.PlayerClan;
            if (kingdom == null || state == null || me == null) return false;
            if (PlayerFactionProtestBlockReason(state) != null) return false;   // 第二道闸

            var f = FactionOf(state, me);
            if (f?.MemberClanIds == null) return false;

            int dist = StanceDistanceToFaction(f, me);
            var leader = Clan.All.FirstOrDefault(c => c != null && c.StringId == f.LeaderClanId);

            f.MemberClanIds.Remove(me.StringId);
            f.LastProtestDay = CurrentDay;

            if (leader?.Leader != null && me.Leader != null)
            {
                try
                {
                    TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                        me.Leader, leader.Leader, -FactionProtestRelationPenalty);
                }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[派系·异议] 关系变更失败：{ex.GetType().Name}");
                }
            }

            RoundtableDiagnostics.LogError(
                $"[派系·异议] 你**退派抗议**：与本派主张距离 {dist} ≥ {FactionStanceDisagree}"
                + $"｜与领袖 {leader?.Name} 关系 −{FactionProtestRelationPenalty}");
            RoundtableDiagnostics.Notify(Localizer.Pick(
                $"[派系异议] 你已退派抗议（不认同本派主张，距离 {dist}）｜与 {leader?.Name} 关系 −{FactionProtestRelationPenalty}",
                $"[Faction dissent] You protested and left (stance gap {dist}); relation -{FactionProtestRelationPenalty}"));
            return true;
        }

        /// <summary>纪律档位（0/1/2）→ 凝聚力下限（0／`CohesionLoose`／`CohesionStrict`）。</summary>
        public static int DisciplineFloorOf(int tierIndex)
            => tierIndex == 2 ? CohesionStrict : tierIndex == 1 ? CohesionLoose : 0;

        /// <summary>
        /// **派系控制 · 定位调整 ⇒ 派系纪律**（**2026-10-03 夜 · 用户六改**："加一个派系纪律的调整项，就是进出派系纪律那个"）。
        ///
        /// 玩家定的是**方针（凝聚力下限）**，不是把 `Cohesion` 写死——该值每日平滑（`(旧×3＋从属度)/4`），
        /// 直接写值次日就被拉回去；托底之后"强制纪律"才维持得住（见 `ClanFaction.DisciplineFloor` 与每日结算处的托底）。
        /// 档位：0＝各凭本心（不设下限）／1＝半强制（40）／2＝强制（70）。权限：本派系领袖或君主（与 `ReAlignFaction` 同口径）。
        /// 纪律的可感差异只有一个（`TryDraftStanceBonus`）：**动员加成用谁的立场** —— 强制＝派系立场、半强制＝与个人取平均、自由＝个人立场。
        /// </summary>
        public static bool SetFactionDiscipline(Kingdom kingdom, KingdomState state, ClanFaction faction, int tierIndex)
        {
            var me = Clan.PlayerClan;
            if (faction == null || me == null || state == null) return false;
            if (faction.LeaderClanId != me.StringId && me != kingdom?.RulingClan) return false;
            int floor = DisciplineFloorOf(Math.Max(0, Math.Min(2, tierIndex)));
            faction.DisciplineFloor = floor;
            if (floor > 0 && faction.Cohesion < floor) faction.Cohesion = floor;   // 当场生效；次日结算继续托底
            string name = DisciplineName(faction.Cohesion);
            RoundtableDiagnostics.LogError($"[派系·纪律] {me.Name} 把派系纪律定为「{name}」（凝聚力下限 {floor}）｜当前凝聚力 {faction.Cohesion}");
            RoundtableDiagnostics.Notify(Localizer.Get("politics_disc_notify", name, floor));
            return true;
        }

        /// <summary>君主向某派系下达训示；返回是否被接受（首领婉拒时为 false）。</summary>
        public static bool PlayerIssueDirective(Kingdom kingdom, KingdomState state,
            ClanFaction faction, FactionDirective directive)
        {
            string block = PlayerDirectiveActionBlockReason(kingdom, state);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_block", block));
                RoundtableDiagnostics.LogError($"[训示] 玩家训示未成：{block}");
                return false;
            }
            if (faction == null || directive == FactionDirective.None) return false;

            var playerClan = Clan.PlayerClan;
            var leaderClan = Clan.All.FirstOrDefault(c => c?.StringId == faction.LeaderClanId);
            if (leaderClan?.Leader == null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_no_leader"));
                RoundtableDiagnostics.LogError($"[训示] 玩家训示失败：首领 {faction.LeaderClanId} 已无族长");
                return false;
            }

            string leaderName = ClanNameById(faction.LeaderClanId);
            string directiveName = DirectiveName(directive);
            int relation = playerClan.GetRelationWithClan(leaderClan);

            if (relation < DirectiveObeyRelation)
            {
                // 不听。这是「建议」的固有代价，也正是这个动作的性子所在。
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_declined",
                    leaderName, directiveName, relation));
                RoundtableDiagnostics.LogError(
                    $"[训示] 玩家训示 {leaderName} 一派「{directiveName}」被婉拒："
                    + $"关系 {relation} < {DirectiveObeyRelation}");
                return false;
            }

            faction.Directive = (int)directive;
            faction.DirectiveDay = CurrentDay;

            // 真刀真枪的调度只在此刻做一次；日常维护只用柔和的倾向调剂（见 UpdateDirectives）
            int moved = ApplyDirective(kingdom, faction, directive, true);

            RoundtableDiagnostics.LogError(
                $"[训示] 玩家令 {leaderName} 一派「{directiveName}」（关系 {relation}）："
                + $"当场调度 {moved} 支部队，有效 {DirectiveDurationDays} 日");
            RoundtableDiagnostics.Notify(Localizer.Get(moved > 0
                ? "notify_directive_obey_moved"
                : "notify_directive_obey", leaderName, directiveName, moved));
            return true;
        }

        /// <summary>君主收回对某派系的训示，任其自行其是。</summary>
        public static bool PlayerRevokeDirective(Kingdom kingdom, KingdomState state, ClanFaction faction)
        {
            string block = PlayerDirectiveActionBlockReason(kingdom, state);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_block", block));
                return false;
            }
            if (faction == null) return false;

            string leaderName = ClanNameById(faction.LeaderClanId);
            string was = DirectiveName(ActiveDirective(faction));
            faction.Directive = 0;
            faction.DirectiveDay = 0;

            RoundtableDiagnostics.LogError($"[训示] 玩家收回对 {leaderName} 一派的训示（原为「{was}」）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_revoked", leaderName, was));
            return true;
        }

        /// <summary>
        /// 每日维护训示（挂在 <see cref="StateManager.DailyUpdate"/>，紧随 UpdateFactions 之后）。
        ///
        /// **为什么不每天重下军令**：行军令会打断部队手上正在做的事，日日重下就是日日打断——
        /// 本国刚修过"退出→加入"的日日空转（见 CHANGELOG 2026-09-12），同类教训不犯第二次。
        /// 故这里只做一件事：用 <c>MobilePartyAi.SetInitiative</c> 这味**自带复位**的柔和调剂
        /// 给派内部队加一点攻守倾向（超时后游戏自身的判断自动接管）；
        /// 真刀真枪的调度只在下达的那一刻做一次。
        /// </summary>
        public static void UpdateDirectives(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.Factions == null) return;

            for (int i = 0; i < state.Factions.Count; i++)
            {
                var faction = state.Factions[i];
                if (faction == null) continue;

                var active = ActiveDirective(faction);
                if (active == FactionDirective.None)
                {
                    if (faction.Directive > 0)
                    {
                        // 刚过期：清掉标记并留痕——玩家该知道训示不再生效了
                        RoundtableDiagnostics.LogError(
                            $"[训示] 对 {ClanNameById(faction.LeaderClanId)} 一派的训示已满 "
                            + $"{DirectiveDurationDays} 日，自然失效");
                        faction.Directive = 0;
                        faction.DirectiveDay = 0;
                    }

                    // ── **⑥ AI 训示**（**2026-09-27 派系立场体系**；**2026-09-29 转正·常开**）──
                    //   非玩家统治的国家里，AI 派系**按自己的军事立场自主行事**：主战派下「主动出击」、
                    //   守成派下「固守本土」（与 `PlayerIssueDirective` 用**同一套落地逻辑**，只是没有"婉拒"）。
                    //   ⇒ 这才让"**派系能指挥部队**"在 AI 世界里真正发生——此前全量日志里 `[训示]` **只有 2 行**
                    //     （且都是玩家当君主时点的），派系最强的这条影响实际上一场空。
                    if (!RoundtableEngine.IsPlayerRuler(kingdom)
                        && faction.LeaderClanId != Clan.PlayerClan?.StringId
                        && faction.StanceMil != 0)
                    {
                        var auto = faction.StanceMil > 0
                            ? FactionDirective.Aggressive : FactionDirective.Defensive;
                        faction.Directive = (int)auto;
                        faction.DirectiveDay = CurrentDay;
                        int moved = ApplyDirective(kingdom, faction, auto, true);

                        RoundtableDiagnostics.LogError(
                            $"[训示] **AI 派系自主**：{ClanNameById(faction.LeaderClanId)} 一派"
                            + $"（{(faction.StanceMil > 0 ? "主战" : "守成")}立场）自行下达"
                            + $"「{DirectiveName(auto)}」，调度 {moved} 支部队，有效 {DirectiveDurationDays} 日");
                    }
                    continue;
                }

                try
                {
                    ApplyDirective(kingdom, faction, active, false);
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log(
                        $"[训示] 维护 {ClanNameById(faction.LeaderClanId)} 一派训示时出错：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 把训示落到派内各家族族长的部队上，返回被触及的部队数。
        ///
        /// <paramref name="issueOrders"/> 为 true 时才下**行军令**，且只在下达那一刻；
        /// 日常维护传 false，只调倾向、不碰行军。
        ///
        /// 三处不碰：玩家自己的队伍（不替玩家做主）、已在军团中的队伍（军团自有其调度，
        /// 插手只会把军团拆散）、以及没有族长带队的家族。
        /// </summary>
        private static int ApplyDirective(Kingdom kingdom, ClanFaction faction,
            FactionDirective directive, bool issueOrders)
        {
            if (faction?.MemberClanIds == null || directive == FactionDirective.None) return 0;

            bool aggressive = directive == FactionDirective.Aggressive;
            float attack = aggressive ? AggressiveAttackInitiative : DefensiveAttackInitiative;
            float avoid = aggressive ? AggressiveAvoidInitiative : DefensiveAvoidInitiative;

            int touched = 0;
            foreach (var memberId in faction.MemberClanIds)
            {
                var clan = Clan.All.FirstOrDefault(c => c?.StringId == memberId);
                var party = clan?.Leader?.PartyBelongedTo;
                if (party == null || party.IsMainParty || party.Army != null) continue;

                try
                {
                    party.Ai.SetInitiative(attack, avoid, DirectiveInitiativeHours);

                    // 只在对方**手上没活**的时候才下军令——免得把正在围城/守城的队伍拽走
                    bool idle = party.DefaultBehavior == AiBehavior.None
                                || party.DefaultBehavior == AiBehavior.Hold;
                    if (issueOrders && idle) IssueDirectiveOrder(kingdom, party, aggressive);

                    touched++;
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[训示] {ClanNameById(memberId)} 的部队未能受领：{ex.GetType().Name}: {ex.Message}");
                }
            }
            return touched;
        }

        /// <summary>下发行军令：出击则扑向最近的敌国城池，固守则收回自家最近的封地。</summary>
        private static void IssueDirectiveOrder(Kingdom kingdom, MobileParty party, bool aggressive)
        {
            if (aggressive)
            {
                var target = NearestEnemySettlement(kingdom, party);
                if (target != null)
                    party.SetMoveBesiegeSettlement(target, MobileParty.NavigationType.Default);
            }
            else
            {
                var home = NearestOwnedSettlement(party);
                if (home != null)
                    party.SetMoveDefendSettlement(home, false, MobileParty.NavigationType.Default);
            }
        }

        /// <summary>本国交战方中离该队最近的城镇/城堡；无战事或无目标时返回 null。</summary>
        private static Settlement NearestEnemySettlement(Kingdom kingdom, MobileParty party)
        {
            Settlement best = null;
            float bestDistance = float.MaxValue;

            foreach (var settlement in Settlement.All)
            {
                if (settlement == null || (!settlement.IsTown && !settlement.IsCastle)) continue;

                var owner = settlement.OwnerClan?.Kingdom;
                if (owner == null || owner == kingdom || !kingdom.IsAtWarWith(owner)) continue;

                float distance = party.Position.Distance(settlement.Position);
                if (distance < bestDistance) { bestDistance = distance; best = settlement; }
            }
            return best;
        }

        /// <summary>该队所属家族离它最近的自家封地；没有封地时返回 null。</summary>
        private static Settlement NearestOwnedSettlement(MobileParty party)
        {
            var clan = party.ActualClan;
            if (clan?.Settlements == null) return null;

            Settlement best = null;
            float bestDistance = float.MaxValue;

            foreach (var settlement in clan.Settlements)
            {
                if (settlement == null) continue;

                float distance = party.Position.Distance(settlement.Position);
                if (distance < bestDistance) { bestDistance = distance; best = settlement; }
            }
            return best;
        }

        #endregion
    }
}
