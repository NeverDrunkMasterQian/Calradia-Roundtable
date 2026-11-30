using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;   // ChangeClanInfluenceAction：扣请求方影响力
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.Core.Settings;   // 决策模块开关（变更案 v1.3.0）

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 协防请求引擎（2026-09-09，⑨）：
    /// 每日检视本国各封臣据点是否遭敌威胁；遭威胁且其领主尚未提出请求时，生成协防请求。
    ///   · 被请求方是**玩家家族** → 弹确认框由玩家定夺；
    ///   · AI 之间 → 自动裁定，只在玩家所属王国给一行提示（避免全球数千条刷屏）。
    /// 批准效果（2026-09-10 改制后）：出兵家族从自家城池**抽出民兵**进驻求援据点
    /// （`settlement.Militia += sent`，拆东墙补西墙），请求方按 **1 民兵 = 10 第纳尔 = 1 影响力**
    /// 混合支付给出兵各家；**不碰**国库、繁荣度与治安/忠诚。请求方更感倚仗（不忠略降）。
    /// 驳回：关系 −10；不忠仅当"本帮得上却拒绝"时才记。威胁已解的请求自动作罢，不触发效果。
    /// </summary>
    public static class DefenseRequestEngine
    {
        /// <summary>判定"遭敌威胁"的敌军半径（世界单位，约等同 Bannerlord 地图距离）。</summary>
        private const float ThreatRadius = 35f;

        /// <summary>
        /// 协防冷却天数：同一家族就**同一地区**向**同一被请求家族**求援，至少间隔 7 天。
        /// 键＝「请求家族 | 据点 | 被请求家族」，存于 <see cref="KingdomState.DefenseCooldowns"/>。
        ///
        /// 用户反馈"现在整天就在那忙着批协防了"——敌军团在境内游弋的时间远不止一天，
        /// 旧逻辑下每天都重新提请一次，玩家被同一个求援反复打断。
        /// 冷却按**地区**而非按家族全局计算：A 城告急不妨碍 B 城同时求援，
        /// 但同一座城 7 天内只惊动同一家一次。
        /// </summary>
        public const int DefenseCooldownDays = 7;

        /// <summary>一名民兵折算的第纳尔代价（**1 民兵 = 10 第纳尔**）。</summary>
        public const int DenarsPerMilitia = 10;

        /// <summary>一名民兵折算的影响力代价（**1 民兵 = 1 影响力**）。</summary>
        public const int InfluencePerMilitia = 1;

        /// <summary>
        /// 单次协防征调民兵的**基准量**。实际派出量还要受两头限制：
        ///   ① 统治家族名下城镇/城堡**可调出的民兵总数**——协防是拆东墙补西墙，不凭空造兵；
        ///   ② 请求方**付得起的量**（按 1 民兵 = 10 第纳尔 / 1 影响力折算，支持混合支付）。
        ///
        /// 2026-09-10 改制（用户定策）：旧实现是"凭空 +250 民兵且连带属村 +80，再抽当地繁荣度"，
        /// 实测副作用是"一旦敌方协防基本等于打不进去"——凭空造兵只会让守方越来越硬。
        /// 改为**调动**后，守军总量不变、只是从王室直辖城池挪到求援据点，
        /// 王室自己的城因此变空虚，攻方仍有机可乘。
        /// </summary>
        /// <summary>城市作为求援据点时的民兵需求基准。</summary>
        public const int TownMilitiaNeed = 300;

        /// <summary>城堡作为求援据点时的民兵需求基准。</summary>
        public const int CastleMilitiaNeed = 200;

        /// <summary>求援据点每座下辖村庄追加的民兵需求。</summary>
        public const int VillageMilitiaNeed = 80;

        /// <summary>
        /// 一次协防**需要多少民兵**——按求援据点自身的规模**算出来**，而不是写死一个数：
        ///   城市 300 ＋ 每座属村 80；城堡 200 ＋ 每座属村 80。
        ///
        /// 例：城市「拉格塔」下辖 3 座村 → 300 ＋ 3×80 = **540 名**，按 1 民兵 10 第纳尔折 **5400 第纳尔**。
        /// 早期这是笔咬牙的开支；后期前线则请得起——且可以**一次请很多家一起来**（见 Resolve 的多家分摊）。
        ///
        /// 2026-09-10 用户定策：原先写死 250，既与据点规模脱节，也让"大城与小堡同样价钱"说不通。
        /// </summary>
        public static int RequiredMilitia(Settlement target)
        {
            if (target == null) return 0;

            int baseNeed = target.IsTown ? TownMilitiaNeed
                         : (target.IsCastle ? CastleMilitiaNeed : 0);

            int villages = 0;
            try { villages = target.BoundVillages?.Count ?? 0; }
            catch { /* 取属村失败则按 0 计，不影响主城需求 */ }

            return baseNeed + villages * VillageMilitiaNeed;
        }

        /// <summary>驳回协防请求时，请求方与出兵方之间的**关系**代价（扣 10 点）。</summary>
        private const int DenyRelationPenalty = 10;

        /// <summary>
        /// 关系代价折算成不忠的**折扣比例**：不忠 = 关系代价 × 5% = 0.5。
        ///
        /// 且**仅当"本帮得上却拒绝"时才记这 0.5 点不忠**：
        /// 因无兵可出、或请求方付不起而驳回，属于"帮不了"而非"不肯帮"，
        /// 再记不忠便是冤枉——偏偏这类正是驳回的绝大多数（实测驳回率超 80%，
        /// 根因是许多家族被烧村、本就没有足够民兵）。
        /// </summary>
        private const float RelationToDisloyaltyRatio = 0.05f;

        /// <summary>够格当被请求方的"有钱"门槛（第纳尔）。</summary>
        private const int ProviderGoldBar = 20000;

        /// <summary>够格当被请求方的"有影响力"门槛。</summary>
        private const float ProviderInfluenceBar = 100f;

        /// <summary>够格当被请求方的"兵力充足"门槛（名下城池民兵总量）。</summary>
        private const int ProviderMilitiaBar = 400;

        /// <summary>已裁决请求的留存天数（超过即从列表清除，允许同一据点日后再次请援）。</summary>
        private const int ResolvedKeepDays = 25;

        /// <summary>每日调用：生成/裁处本国的协防请求。</summary>
        public static void UpdateDefenseRequests(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            state.DefenseRequests ??= new List<DefenseRequest>();

            // **v2.0 二批**：先刷新威胁台账（运行期），供本日求援/战令共读。
            V2DefenseLedger.Refresh(kingdom, state);

            int today = RoundtableEngine.CurrentDay;

            // 清理：已裁决且超过留存期的请求删除，腾出名额让同据点可再次请援
            state.DefenseRequests.RemoveAll(r => r.Resolved && today - r.Day > ResolvedKeepDays);

            bool playerRuler = RoundtableEngine.IsPlayerRuler(kingdom);

            // 1) 遍历本国封臣据点：遭威胁且尚无未裁决请求 → 生成请求
            foreach (var settlement in Settlement.All)
            {
                if (!IsOwnVassalSettlement(settlement, kingdom)) continue;
                // 付不起协防代价就不提请——让 AI 在求援上更审慎，而不是一有风吹草动就张口
                if (!CanRequesterPay(settlement.OwnerClan)) continue;
                if (!IsTriggeredForRequest(settlement, kingdom)) continue;
                if (state.DefenseRequests.Any(r => !r.Resolved && r.SettlementId == settlement.StringId))
                    continue;   // 已有待裁决请求，不重复生成

                // **v2.0 二批**：换家上限 3；到顶后不再生成新的守土请求。
                if (!V2DefenseLedger.CanRelay(state, settlement.StringId))
                {
                    RoundtableDiagnostics.Log(
                        $"[V2·台账] {kingdom.Name}：「{settlement.Name}」换家已达上限 ⇒ 不再求援");
                    continue;
                }

                // 被请求方＝王国内**够格的另一家**（有钱 / 有影响力 / 领地安全且兵力充足）
                var provider = PickProviderClan(kingdom, settlement.OwnerClan, settlement);
                if (provider == null) continue;   // 举国无人帮衬得起，本次不提请

                // 冷却：同一家族就同一地区、向同一被请求家族求援，7 天内只提一次
                string requesterId = settlement.OwnerClan?.StringId;
                if (IsOnCooldown(state, requesterId, settlement.StringId, provider.StringId, today))
                    continue;
                RecordCooldown(state, requesterId, settlement.StringId, provider.StringId, today);

                state.DefenseRequests.Add(new DefenseRequest
                {
                    RequestingClanId = settlement.OwnerClan?.StringId,
                    ProviderClanId = provider.StringId,
                    SettlementId = settlement.StringId,
                    Day = today,
                });
            }

            // 2) 处理所有未裁决请求：威胁已解则作罢；否则玩家君主入队追问、AI 君主自动裁定
            foreach (var req in state.DefenseRequests.Where(r => !r.Resolved).ToList())
            {
                var settlement = FindSettlement(req.SettlementId);
                if (settlement == null || !IsTriggeredForRequest(settlement, kingdom))
                {
                    req.Resolved = true;   // 威胁解除，作罢（不触发效果）
                    continue;
                }

                var provider = FindClan(req.ProviderClanId);
                if (provider == null)
                {
                    // 被请求方已覆灭或失效：补挑一家，仍挑不到就作罢
                    provider = PickProviderClan(kingdom, FindClan(req.RequestingClanId), settlement);
                    if (provider == null) { req.Resolved = true; continue; }
                    req.ProviderClanId = provider.StringId;
                }

                if (provider == Clan.PlayerClan)
                {
                    // AI 请**玩家家族**出兵 → 弹确认框，由玩家定夺（不代玩家决定）
                    //
                    // **P3 §6.3（2026-10-01 交叉审核）· 重问降频**：`DefenseRequest` 是**未裁决就留着**的
                    // （UI 的\"稍后\"只做 `OnResolved`，**不置 `Resolved`**），而本段原先**每天**把它重新入队
                    // ⇒ 玩家\"稍后再议\"之后**次日必再弹**（报告原话\"每日重问、永不过期\"）；
                    // 创建侧的 7 天冷却只约束\"新建\"，对\"同一份挂着不裁\"毫无作用。
                    // 现口径：**重问与新建复用同一个节流常量**（`DefenseCooldownDays`，7 天）——
                    // 一个节奏常量、避免两套时钟漂移（§六 单一数据源）；请求当天即问一次
                    // （`today - req.Day == 0`），此后每 7 天问一次，其余日子静默跳过（威胁解除仍即时作罢）。
                    int askAge = today - req.Day;
                    if (askAge > 0 && askAge % DefenseCooldownDays != 0) continue;

                    UiPort.EnqueueDefenseRequest(kingdom, state, req);
                    continue;
                }

                // AI 之间互相请求 → 自动裁定，只给一行提示，不打断玩家
                Resolve(kingdom, state, req, AutoApprove(kingdom, req));
            }
        }

        /// <summary>是否"本国封臣（非统治家族）拥有的城镇/城堡"。</summary>
        private static bool IsOwnVassalSettlement(Settlement s, Kingdom k)
        {
            if (s == null || (!s.IsTown && !s.IsCastle)) return false;
            if (s.MapFaction != k) return false;
            var owner = s.OwnerClan;
            if (owner == null || owner.Kingdom != k) return false;
            return owner != k.RulingClan;   // 君主自己的城不向自己请援
        }

        /// <summary>
        /// 据点是否遭敌威胁：**必须有敌国军团（Army）**逼近到 ThreatRadius 内才算。
        ///
        /// 2026-09-10 收紧（用户反馈"随便有个部队跑过去就要求协防"）：
        /// 原判定只要**任意**敌国领主部队路过就成立，而战役里领主部队四处游弋本就是常态，
        /// 于是协防请求满天飞、玩家"整天就在那忙着批协防"。
        /// 一支散兵路过构不成威胁，**成建制的军团压境**才值得惊动国内调兵。
        /// （围城方就贴在据点上、距离≈0；若围城部队隶属军团则照常命中。）
        /// </summary>
        private static bool IsThreatened(Settlement s, Kingdom k)
        {
            var sp = s.GetPosition2D;
            foreach (var party in MobileParty.All)
            {
                if (party == null || !party.IsLordParty || party.LeaderHero == null) continue;
                // 只认军团：Army 非空表示该部队隶属某个军团（军团长本人的部队亦然）
                if (party.Army == null) continue;
                var pf = party.MapFaction;
                if (pf == null || pf == k || !(pf is Kingdom enemy)) continue;
                if (!k.IsAtWarWith(enemy)) continue;
                if (sp.Distance(party.GetPosition2D) <= ThreatRadius) return true;
            }
            return false;
        }

        /// <summary>
        /// **v2.0 一批 · 求援触发判据**（2026-11-30）：
        /// `DefenseUnderSiegeOnly` 开 ⇒ 只认 `Settlement.IsUnderSiege`（P-SIEGE 已离线取证：
        /// `Settlement.IsUnderSiege` 为 public get）；关 ⇒ 逐字沿用 `IsThreatened`（敌军团 35 内）。
        /// </summary>
        private static bool IsTriggeredForRequest(Settlement s, Kingdom k)
        {
            if (V2CommandSettings.UnderSiegeOnly)
                return s != null && s.IsUnderSiege;
            return IsThreatened(s, k);
        }

        /// <summary>
        /// 描述据点当前受到的威胁（"谁、在哪、被谁威胁"），供协防问询显示。
        ///
        /// 存在理由（2026-09-10）：玩家反馈"协防感觉不大"。根因之一是只说了"某家族某据点遭威胁"，
        /// 却没说**敌军是谁、离多远**——信息不足时批准/驳回都成了无脑按钮，自然没有决策感。
        /// 把威胁来源摆在明面上，玩家才谈得上判断"值不值得救"。
        /// </summary>
        public static string ThreatText(Settlement s, Kingdom k)
        {
            if (s == null || k == null) return Localizer.Get("defense_threat_unknown");

            var sp = s.GetPosition2D;
            MobileParty nearest = null;
            float best = float.MaxValue;

            foreach (var party in MobileParty.All)
            {
                if (party == null || !party.IsLordParty || party.LeaderHero == null) continue;
                if (party.Army == null) continue;   // 与 IsThreatened 同口径：只认军团
                var pf = party.MapFaction;
                if (pf == null || pf == k || !(pf is Kingdom enemy)) continue;
                if (!k.IsAtWarWith(enemy)) continue;

                float d = sp.Distance(party.GetPosition2D);
                if (d <= ThreatRadius && d < best) { best = d; nearest = party; }
            }

            if (nearest == null) return Localizer.Get("defense_no_enemy_army");
            string who = nearest.LeaderHero?.Name?.ToString() ?? Localizer.Get("defense_some_lord");
            string faction = nearest.MapFaction?.Name?.ToString() ?? Localizer.Get("defense_enemy_realm");
            return Localizer.Get("defense_threat_desc", faction, who, best);
        }

        /// <summary>
        /// 该据点当前是否遭敌军威胁（对外暴露，供"选兵源"界面把**前线**领地标注出来）。
        /// 玩家若从前线要塞抽兵，等于自拆屏障，界面必须让他看得见这个风险。
        /// </summary>
        public static bool IsSettlementThreatened(Settlement s, Kingdom k) => IsThreatened(s, k);

        /// <summary>既有的协防批准关系门槛（**旧轨数值，勿动**；新轨以它为中性基准）。</summary>
        private const int BaseApproveRelation = -20;

        /// <summary>
        /// 决策模块轨：性格对"忍耐下限"的影响幅度（关系点数）。
        /// affinity 每偏离中性 1/3 一个单位，门槛随之浮动这么多点；取 60 时性格极端者的门槛
        /// 约落在 −32 ~ −8 之间（基准 −20）——拉得开差别，又不至于荒谬。
        /// </summary>
        private const float RelationToleranceScale = 60f;

        /// <summary>
        /// 协防的立场画像（变更案 v1.3.0）：被请求出兵方"愿不愿意帮"的性格取向。
        ///   超我 0.50 —— 荣誉/仁慈/慷慨：盟约就是盟约，见死不救有损名节；
        ///   本我 0.32 —— 勇武与私交：想打，也看在旧情上；
        ///   自我 0.18 —— 算计：这一步纯是成本，故权重最低（但不为零——精算者并非铁石心肠）。
        /// 参数顺序与 IndexWeights.Normalize 一致：(本我, 自我, 超我)。
        /// </summary>
        private static readonly IndexWeights DefenseStance = IndexWeights.Normalize(0.32f, 0.18f, 0.50f);

        /// <summary>
        /// 协防的立场画像 · **五特质版**（变更案 v1.5.0）：
        ///   勇武 0.32 —— 想打，也看在旧情上（与三维版同值）；
        ///   荣誉 0.25 —— 盟约就是盟约，见死不救有损名节（**故列超我三支之首**）；
        ///   算计 0.18 —— 这一步纯是成本，故权重最低（与三维版同值）；
        ///   仁慈 0.15 / 慷慨 0.10 —— 道义的另一面，但弱于名节。
        ///
        /// 三维版只能把后三者笼统合成为"超我 0.50"，于是**"重名节者"与"滥好人"在驰援上被判成同一种人**；
        /// 本版把名节与仁慈/慷慨分开，区分度由此恢复——这正是本次换核心的目的。
        /// 参数顺序同 <see cref="TraitProfile.Normalize"/>：(勇武, 算计, 荣誉, 仁慈, 慷慨)。
        /// </summary>
        private static readonly TraitProfile DefenseStanceTrait =
            TraitProfile.Normalize(0.32f, 0.18f, 0.25f, 0.15f, 0.10f);

        /// <summary>
        /// 协防的"意愿 → 数量"增益（变更案 v1.3.0 第二轮）。
        ///
        /// 由来：门槛路线已被**实测证伪**——关系值落在浮动门槛带 [−21,−13] 内的仅 1%，
        /// 把 <see cref="RelationToleranceScale"/> 拉到 360（门槛带 −61 ~ +18，已属荒谬）
        /// 分歧率也只有 7.2%。天花板太低，不是参数没调好，是"批不批"这个二元结果本身
        /// 没有分化空间（389 条样本里 98% 都落在批准侧）。
        /// 故把性格接到**真正有量纲的地方**：驰援规模。同一条关系值下，仁君与算计者
        /// 给出的兵数终于不同——这是二元判定永远给不了的观感。
        ///
        /// 这一层**刻意不放进 DecisionModule**：那里只管"权重 → 选项打分"（离散选择），
        /// 援兵数是连续量，语义不同（见 <see cref="DecisionModule"/> 类注释的边界声明）。
        ///
        /// 取 1.8 时，实测契合度区间 [0.2271, 0.4482]（相对 <see cref="DefenseStance"/>）
        /// 对应倍数约 [0.81, 1.21]：超我主导者多派约两成、自我主导者少派约两成。
        ///
        /// ⚠ 2026-09-16 订正：本值曾误写为 `180f`（**大 100 倍**，与上面这行注释自相矛盾）。
        /// 后果不是"更敏感"，而是**全部撞钳位**——实测 253 条 `[协防]` 的意愿倍数
        /// **253 条全部等于 0.60 或 1.40、零中间值**，连续通道退化成二元开关，
        /// 恰恰回到了本变更要摆脱的那个形态。判据：该增益下不钳位窗口仅
        /// `affinity ∈ (0.3311, 0.3356)`（宽 0.0045），而实测契合度跨度 0.25 ⇒ 必然钳位。
        /// 详见 `docs/archive/变更案-v1.3.0.md` §9.11。
        /// </summary>
        private const float DefenseWillingnessGain = 1.8f;

        /// <summary>
        /// 意愿倍数的**安全边界**。这不是装饰：契合度的理论区间是 <see cref="DefenseStance"/>
        /// 的最小分量 0.18 ~ 最大分量 0.50，经〈增益 1.8〉映射后为 **[0.72, 1.30]**——
        /// 当前参数下**永不触发**，但**边界必须由代码守住**：
        /// 一旦有人调大 <see cref="DefenseWillingnessGain"/>（历史上正是 180 那次），
        /// 未钳位值会跌成负数（180 时为 1 + (0.18 − 1/3) × 180 ≈ −26.6），
        /// `goal * scale` 随之翻号、判定直接倒向"派不出兵"——一个性格极端的新家族
        /// 就能让协防静默失效。不能靠"样本里没出现"。
        /// </summary>
        private const float MinWillingness = 0.6f;
        private const float MaxWillingness = 1.4f;

        /// <summary>
        /// 协防性格契合度 · **五特质轨**（变更案 v1.5.0）：与 <see cref="DefenseStanceTrait"/> 的归一化点积，
        /// 再乘 <see cref="DecisionModule.TraitToSharedScale"/> **换回与三维轨同一尺度**。
        ///
        /// 为什么这里必须换算（而族性诊断那类 argmax 处不必）：本值参与的都是**有量纲**的运算——
        /// 门槛浮动（<see cref="RelationToleranceScale"/>）与派兵倍数（<see cref="DefenseWillingnessGain"/>）
        /// 都是按"affinity 偏离中性 1/3 多少个单位"标定出来的。5 维点积的中性值是 1/5，
        /// 不换算则偏离幅度只剩 0.6 倍、性格分化**变窄**——与本次"提高区分度"的目标正好相反。
        /// </summary>
        private static float DefenseAffinityTrait(Clan provider)
            => DecisionModule.Score(
                   RoundtableEngine.GetClanTraitProfile(provider).Spread(DraftGenerator.DecisionSpreadFactor),
                   DefenseStanceTrait)
               * DecisionModule.TraitToSharedScale;

        /// <summary>意愿倍数的钳位（三条轨共用；由原三处内联钳位**纯提取**，取值与行为不变）。</summary>
        private static float ClampWillingness(float scale)
        {
            if (scale < MinWillingness) return MinWillingness;
            if (scale > MaxWillingness) return MaxWillingness;
            return scale;
        }

        /// <summary>
        /// 被请求出兵方的驰援意愿倍数（1.0 = 按需足额，即旧行为）。钳位见 <see cref="MinWillingness"/>。
        /// 开关关闭或家族缺失时返回 1.0，逐字保持旧行为。**2026-10-02 第 1 批**：追加第三层"关系层"（盟约/同派/敌对），
        /// 请求方信息由调用点传入（保持本函数纯粹），见 <see cref="RelationReliefFactor"/>。
        /// </summary>
        private static float ReliefWillingnessScale(Clan provider, Clan requester)
        {
            if (provider == null) return 1f;

            // **2026-09-27**：拆成"性格/决策模块核" ＋ "**军事轴立场调制（④-2）**"两层。
            // ⚠️ 立场这一层**独立于**性格与决策模块两个开关 —— 否则三个开关互相依赖，验收时根本验不动。
            // **2026-10-03 订正（用户裁决"搞"）**：关系层**移到钳位之外**。

            // 病（实机取证）：`意愿 ×1.20`（同派）出现 7 次，而 `意愿 ×1.50`（盟约）**一次都没出现** ——

            // 因为关系层被 `ClampWillingness` 的上限吃掉了（1.5 越界 ⇒ 夹回上限）。

            // 语义依据：钳位管的是"**性格核 × 立场调制**"这两层的性情区间；而"愿不愿意为盟友多出把力"是

            // **关系**加上去的，两者不该互相压制（案二 §四：盟约档必须与同派档拉开量级）。

            return ClampWillingness(ReliefWillingnessScaleCore(provider) * StanceReliefFactor(provider))

                * RelationReliefFactor(provider, requester);
        }

        /// <summary>
        /// **军事轴立场对驰援意愿的调制（④-2）**（**常开**：2026-09-29 随派系立场体系转正，原开关已删）：
        /// **守成派 ×1.2**（协防＝守土，正合其意）、**主战派 ×0.9**（更想自己出击，不愿被动守）、中庸 1.0。
        /// ⚠️ 与设计原话的一处差异：设计写的是"主战派对**进攻性**请求加成"，但本 mod 的协防**只有"守土"这一类请求**
        ///    （`DefenseRequestEngine` 的语义就是"某城告急、请人驰援"）⇒ 按"**守成派更愿守土**"落地，口径记录在案。
        /// </summary>
        private static float StanceReliefFactor(Clan provider)
        {
            if (provider?.Kingdom == null) return 1f;
            var f = RoundtableEngine.FactionOf(
                RoundtableEngine.GetOrCreateState(provider.Kingdom), provider);
            if (f == null) return 1f;

            return f.StanceMil < 0 ? StanceReliefHoldBonus
                 : f.StanceMil > 0 ? StanceReliefWarPenalty
                 : 1f;
        }

        private const float StanceReliefHoldBonus = 1.2f;
        private const float StanceReliefWarPenalty = 0.9f;
        // ══ **第三层：关系层**（2026-10-02 第 1 批 · 案二 §四「品性即通道」）══════════════
        // 前两层（性格核 / 军事轴立场）都不认"请求方是谁"；本层补上：盟约 ×1.5、同派 ×1.2、
        // 敌对派系 0（直拒）、无关 1.0。**开关关闭 ⇒ 恒 1.0**（`RelationReliefFactor` 首行即返回），
        // 故关态与原实现逐字一致。映射本体在 `ReliefRelationLayer`（纯函数，可单测）。
        private static float RelationReliefFactor(Clan provider, Clan requester)
        {
            if (RoundtableSettings.Instance?.PactFactionDepthEnabled != true) return 1f;
            if (provider?.Kingdom == null || requester == null || provider == requester) return 1f;

            var state = RoundtableEngine.GetOrCreateState(provider.Kingdom);
            bool pact = RoundtableEngine.HasPactOfKind(state, provider, requester, PactKinds.Military);
            bool same = RoundtableEngine.SameFaction(state, provider, requester);
            bool hostile = !pact && !same && FactionRelations.AreHostile(
                RoundtableEngine.FactionOf(state, provider), RoundtableEngine.FactionOf(state, requester));

            return ReliefRelationLayer.FactorFor(pact, same, hostile);
        }

        /// <summary>驰援意愿的**性格核**：按提供方家族的**五特质画像**与"驰援"立场的契合度缩放。</summary>
        private static float ReliefWillingnessScaleCore(Clan provider)
        {
            if (provider == null) return 1f;

            // **2026-09-28 转正（统一）**：五特质／三维两轨与两代开关判据**一并删除** ⇒ 只剩这一条路
            //（原"恒 1f、不随性格"与"三维决策模块"两条旧路都不复存在）。
            float traitAffinity = DefenseAffinityTrait(provider);
            float traitScale = ClampWillingness(
                1f + (traitAffinity - DecisionModule.NeutralBase) * DefenseWillingnessGain);

            RoundtableDiagnostics.Log(
                $"[决策·协防·量] 提供方={provider.Name}性格{RoundtableEngine.GetClanTraitProfile(provider)}"
                + $" 契合={traitAffinity:F4} → 倍数={traitScale:F3}");

            return traitScale;
        }

        /// <summary>AI 君主是否批准：与请求方关系尚可且国库付得起即批准。</summary>
        private static bool AutoApprove(Kingdom kingdom, DefenseRequest req)
        {
            var clan = FindClan(req.RequestingClanId);
            if (clan == null) return false;   // 孤儿请求（领主家族缺失）不批准

            // 请求方付不起就不批——派兵按"1 民兵 = 10 第纳尔 = 1 影响力"计价，不是白给
            if (!CanRequesterPay(clan)) return false;

            // 被请求方自己无兵可调时也不批：协防是拆东墙补西墙，没有东墙可拆就无从驰援
            var settlement = FindSettlement(req.SettlementId);
            var provider = FindClan(req.ProviderClanId);
            if (ClanMilitiaAvailable(provider, settlement) <= 0) return false;

            int rel = kingdom.RulingClan != null ? clan.GetRelationWithClan(kingdom.RulingClan) : 0;

            // ── 决策模块轨（变更案 v1.3.0，双轨并行 · 实验轨）────────────────────────
            // 旧轨：所有 AI 君主共用下面这条写死的线，与性格/国情/政体全无关系 →
            //       仁君与暴君在协防上表现完全一致，正是"国家行为没有区别"的成因之一。
            // 新轨：让"多差的关系还愿意忍"随性格浮动——超我主导者重道义，门槛更松；
            //       自我主导者精算成本，门槛更严；性格恰为等权者门槛仍等于基准（与旧轨一致）。
            // 开关默认关闭（代码规范 §九），**测试时请手动开启**。
            //
            // ── 五特质画像轨（变更案 v1.5.0，总开关）────────────────────────────────
            // 优先级最高，结构与三维轨完全同构，只是契合度换五维（已用 TraitToSharedScale
            // 换算回同一尺度，故 RelationToleranceScale 这类按 1/3 标定的常量无需改动）。
            // **2026-09-28 转正（统一）**：原五维/三维两轨与两代开关判据（v1.5.0 五特质 / v1.3.0 决策模块）
            // **一并删除** ⇒ 一律按**五特质**算协防门槛（"所有 AI 君主共用同一条写死的线"的旧轨不复存在）。
            if (provider != null)
            {
                float traitAffinity = DefenseAffinityTrait(provider);
                float traitThreshold = BaseApproveRelation
                                       + (DecisionModule.NeutralBase - traitAffinity) * RelationToleranceScale;
                bool traitApprove = rel >= traitThreshold;

                RoundtableDiagnostics.Log(
                    $"[决策·协防] 提供方={provider.Name}性格{RoundtableEngine.GetClanTraitProfile(provider)}"
                    + $" 契合={traitAffinity:F4} 门槛={traitThreshold:F1} 关系={rel}"
                    + $" → {(traitApprove ? "批准" : "驳回")}");

                return traitApprove;
            }

            // **provider 为空时的兜底**（无从算性格 ⇒ 退回基准关系线）——原"旧轨"已随开关转正删除。
            return rel >= BaseApproveRelation;
        }

        /// <summary>裁定协防请求：落定效果并标记已裁决（重复裁定由 req.Resolved 守卫）。</summary>
        /// <param name="sourceIds">
        /// 可选的**指定兵源**（据点 StringId 列表）：由出兵方在界面上手动挑选"从哪几块领地抽兵"。
        /// 给了就**只在指定范围内抽**，抽多少算多少（哪怕凑不满需求也不动别的领地）——
        /// 自动算法按民兵余量从多到少取，很可能把**前线要塞**的兵抽空，故必须由玩家说了算。
        /// 不指定（AI 之间）则走原来的"本家优先、不足再请别家"。
        /// </param>
        public static void Resolve(Kingdom kingdom, KingdomState state, DefenseRequest req, bool approve,
            List<string> sourceIds = null)
        {
            if (req == null || req.Resolved) return;
            req.Resolved = true;

            var settlement = FindSettlement(req.SettlementId);
            var clan = FindClan(req.RequestingClanId);
            var provider = FindClan(req.ProviderClanId);   // 被请求出兵的家族（非王室专属）
            string sName = settlement?.Name?.ToString() ?? Localizer.Get("defense_fallback_settlement");
            string cName = clan?.Name?.ToString() ?? Localizer.Get("defense_fallback_clan");
            string pName = provider?.Name?.ToString() ?? Localizer.Get("defense_fallback_provider");

            if (approve)
            {
                // 协防 = **拆东墙补西墙**：自统治家族名下的城镇/城堡**征调**民兵，送往求援据点。
                // 守军总量不变、只是挪了地方，故王室自己的城会相应空虚——
                // 旧实现"凭空造兵"正是"一旦敌方协防基本打不进去"的根源，此处从根上改掉。
                int sent = 0;
                bool hostileRefusal = false;   // 第 1 批：敌对派系直拒（免道义账）
                int sources = 0;
                string costText = Localizer.Get("defense_cost_no_royal_militia");
                string willText = string.Empty;   // 决策模块轨的意愿信息；关开关时为空，日志逐字同旧

                if (settlement != null)
                {
                    bool manual = sourceIds != null && sourceIds.Count > 0;

                    // 需求量按据点规模算：城市 300 + 属村 80/座，城堡 200 + 属村 80/座
                    int need = RequiredMilitia(settlement);
                    // 派得出多少，还受"请求方付得起多少"限制（1 民兵 = 10 第纳尔 = 1 影响力）
                    int affordable = AffordableMilitia(clan);
                    int goal = Math.Min(need, affordable);

                    // ── 决策模块轨（变更案 v1.3.0 第二轮）：意愿 → 数量 ──────────────────
                    // 门槛路线已证伪（见 DefenseWillingnessGain），改让**驰援规模**随性格浮动。
                    // **夹回 affordable**：多派的兵仍要请求方掏钱，他付不起就多给不了。
                    // 手动兵源（玩家在自家领地上指定抽兵）不受影响——那是玩家说了算，与 AI 性格无关。
                    // 口径：日志打出"意愿 ×K"与调整后的目标，验收时直接按 K 分组比对"目标/需求"。
                    if (goal > 0 && !manual)
                    {
                        float willingness = ReliefWillingnessScale(provider, clan);
                        if (willingness <= 0f)
                        {
                            // **第 1 批（案二 §四 第四档）**：敌对派系 ⇒ 直拒（意愿 ×0）。
                            // "道不同"是公开立场、**不是背信** ⇒ 免道义账（拒绝侧的罚则在下方 else 分支同步免除）。
                            goal = 0;
                            willText = Localizer.Get("defense_will_hostile_refusal");
                            hostileRefusal = true;
                        }
                        else if (willingness != 1f)
                        {
                            goal = Math.Min((int)(goal * willingness), affordable);
                            willText = $"意愿 ×{willingness:F2}，目标 {goal} 名；";
                            // 案二 §十二（2026-10-03 补齐）：意愿行补**关系层读数**（关态不追加 ⇒ 逐字同旧）。
                            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true)
                                willText = $"意愿 ×{willingness:F2}（关系层 ×{RelationReliefFactor(provider, clan):F2}），目标 {goal} 名；";
                        }
                    }

                    if (goal <= 0)
                    {
                        costText = hostileRefusal ? Localizer.Get("defense_cost_hostile_refusal") : Localizer.Get("defense_cost_requester_cannot_pay");
                    }
                    else
                    {
                        int missing = goal;
                        var parts = new List<string>();

                        // 2026-09-11 审核修正：手动兵源路径必须过滤 null。
                        // provider 由 FindClan(ProviderClanId) 解析而来，家族灭亡/读档失效时会是 null，
                        // 而下面 `c.Name` / `PayMixed(clan, c, ...)` 会直接 NRE。
                        var contributors = manual
                            ? (provider != null ? new List<Clan> { provider } : new List<Clan>())
                            : BuildContributors(kingdom, clan, settlement, provider);

                        foreach (var c in contributors)
                        {
                            if (missing <= 0) break;

                            // 手动指定兵源时只在选定领地里抽；否则按该家族民兵余量从多到少自动取
                            int take;
                            int n;
                            if (manual) take = DrawFromSettlements(sourceIds, settlement, missing, out n);
                            else take = DrawMilitiaFromClan(c, settlement, missing, out n);

                            if (take <= 0) continue;

                            sent += take;
                            sources += n;
                            missing -= take;
                            parts.Add(Localizer.Get("defense_part_line", c.Name, PayMixed(clan, c, take)));

                            if (manual) break;   // 指定兵源只此一家（玩家自己的领地）
                        }

                        if (sent > 0)
                        {
                            settlement.Militia += sent;
                            costText = parts.Count > 0
                                ? string.Join(Localizer.Get("defense_part_sep"), parts)
                                : Localizer.Get("defense_cost_none_sent");
                        }
                    }
                }

                // 请求方更感倚仗：不忠略降
                // **P2-8（2026-10-01 交叉审核）**：**零驰援不给忠诚** —— `sent` 可为 0（请求方付不起、
                // 或抽不到兵），原先**无条件** `-1.0f`：玩家君主可反复"批准零驰援"（同城 7 天冷却一次）
                // 给封臣**刷忠诚**。口径：只有**真的派出了兵**才算"倚仗"。
                if (sent > 0) AdjustDisloyalty(state, clan, -1.0f, settlement);
                // **v2.0 二批**：真派了兵才下守土战令（散兵层；不建真军团）。
                if (sent > 0) V2DefenseLedger.OnRequestApproved(kingdom, state, settlement, clan, provider, sent);

                // **第 1 批（案二 §四 正向联动 / §七 记账事件 ③）**：盟约"打仗时真出力"要记人情。
                // 方向口径：**驰援方记功** ⇒ creditor=出兵方（provider）、debtor=请求方（clan）。
                // 只记"有盟约的驰援"（无盟者帮忙是既有行为，不新开账目线）。
                if (sent > 0 && RoundtableSettings.Instance?.PactFactionDepthEnabled == true
                    && provider != clan && RoundtableEngine.HasPactOfKind(state, provider, clan, PactKinds.Military))
                {
                    if (FavorLedger.RecordFavor(state.PactFavors, provider.StringId, clan.StringId, 1, RoundtableEngine.CurrentDay))
                        RoundtableDiagnostics.Log($"[人情账] {provider.Name} 驰援 {clan.Name}「{sName}」记 +1（盟约履约）");
                }

                RoundtableDiagnostics.Log(
                    $"[协防] {kingdom.Name}：应 {cName} 之请驰援「{sName}」，需求 {RequiredMilitia(settlement)} 名，"
                    + $"实到 {sent} 名（{willText}动用 {sources} 座城池，起于 {pName}）；请求方付出 {costText}");

                // AI 之间只在玩家所属王国里给一行提示（否则全球几千条会淹没对话栏）
                if (provider != Clan.PlayerClan && kingdom == Clan.PlayerClan?.Kingdom)
                    RoundtableDiagnostics.Notify(
                        Localizer.Get("defense_notify_reinforce", pName, sent, cName, sName, costText));
            }
            else
            {
                // 本帮得上却拒绝，才算政治上的怠慢；帮不了的（无兵/对方付不起）只损关系、不记不忠
                bool couldHelp = ClanMilitiaAvailable(provider, settlement) > 0
                                 && AffordableMilitia(clan) > 0;

                // **第 1 批（案二 §四 道义账分层）**：拒绝的代价按关系分层 ——
                //   盟友：关系 −10（不改既有值）＋ 人情**负账** +1（方向：请求方记债权 ⇒ 出兵方欠；
                //         负账累计 ≥2 ⇒ 盟约破裂 ＋ 背盟污点，在**第 5 批**实现）
                //   同派系：关系 −5（轻罚，**不接凝聚力** —— 避免动现有聚合逻辑）
                //   敌对派系：**全免**（"道不同"是公开立场，不是背信）
                //   无关：沿用既有 DenyRelationPenalty（用 null 表示"不覆盖"，不复制常量值）
                // 开关关闭 ⇒ layeredPenalty=null / hostileExempt=false ⇒ 行为与日志**逐字同旧**。
                int? layeredPenalty = null;
                bool hostileExempt = false;
                if (RoundtableSettings.Instance?.PactFactionDepthEnabled == true && provider != clan)
                {
                    bool pact = RoundtableEngine.HasPactOfKind(state, provider, clan, PactKinds.Military);
                    bool same = RoundtableEngine.SameFaction(state, provider, clan);
                    bool hostile = !pact && !same && FactionRelations.AreHostile(
                        RoundtableEngine.FactionOf(state, provider), RoundtableEngine.FactionOf(state, clan));

                    layeredPenalty = ReliefRelationLayer.RefusalRelationPenalty(pact, same, hostile);
                    hostileExempt = hostile;

                    if (pact && couldHelp
                        && FavorLedger.RecordFavor(state.PactFavors, clan.StringId, provider.StringId, 1, RoundtableEngine.CurrentDay))
                    {
                        RoundtableDiagnostics.Log($"[人情账] {provider.Name} 拒绝驰援 {clan.Name}（本可出兵）记负账 +1");
                    }
                }

                int denyPenalty = layeredPenalty ?? DenyRelationPenalty;
                if (denyPenalty != 0) AdjustRelation(provider, clan, -denyPenalty);
                if (couldHelp && !hostileExempt)
                    AdjustDisloyalty(state, clan, denyPenalty * RelationToDisloyaltyRatio, settlement);

                RoundtableDiagnostics.Log(
                    $"[协防·否决] {kingdom.Name}：{pName} 驳回 {cName} 对「{sName}」的协防请求"
                    + (hostileExempt
                        ? "（敌对派系：道义账全免 —— 公开立场不是背信）"
                        : $"（关系 -{denyPenalty}"
                          + (couldHelp ? $"；本可出兵却拒绝，不忠 +{denyPenalty * RelationToDisloyaltyRatio:F1}" : "；无兵/对方付不起，不记不忠")
                          + "）"));

                if (provider == Clan.PlayerClan)
                    RoundtableDiagnostics.Notify(
                        Localizer.Get("defense_notify_deny_player", cName, sName, DenyRelationPenalty));
            }
        }

        /// <summary>
        /// 调整两家族族长之间的个人关系（协防被驳回时，请求方自然对出兵方有怨）。
        /// 走 ChangeRelationAction 以复用原生的关系变更流程与边界处理。
        /// </summary>
        private static void AdjustRelation(Clan a, Clan b, int delta)
        {
            var ha = a?.Leader;
            var hb = b?.Leader;
            if (ha == null || hb == null || ha == hb) return;
            try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(ha, hb, delta); }
            catch { /* 关系调整失败不影响协防判定 */ }
        }

        /// <summary>微调请求方家族的不忠值（封臣对君主的离心）。
        /// **P2-2（2026-10-01 交叉审核）**：改走 `StateManager` 的**唯一公开入口**（不再直写 `DisloyaltyScore`）——
        /// 原实现只改数值、**不写流水**（`Violations`）："协防被驳回"这种政治怠慢在家族的离心账面上
        /// 查不到来由；两处直写（本方法 ＋ `GovernmentUI` 的改革震荡）也正是报告点名的口子。</summary>
        private static void AdjustDisloyalty(KingdomState state, Clan clan, float delta, Settlement settlement = null)
        {
            if (state == null || clan == null || delta == 0f) return;
            string sName = settlement?.Name?.ToString() ?? "";

            if (delta > 0f)
                StateManager.AddDisloyalty(state, clan.StringId, delta, "violation_defense_denied",
                    ViolationEntry.Text(sName));
            else
                StateManager.ReduceDisloyalty(state, clan, -delta, "violation_merit_reinforce", sName);
        }


        /// <summary>
        /// 御前会议「议协防」：君主**主动**为某座城调拨守备（2026-09-10）。
        ///
        /// 与批准一次协防请求是**同一套后果**（抽调民兵 + 请求方按 1 民兵 = 10 第纳尔付款；**不扣繁荣度**），
        /// 差别只在发起方：这里是君主先手加强防务，而不是等封臣张口求援。
        /// 城若由封臣领有，仍向其索取影响力——受益者付费；王室自领则由王室自担。
        /// </summary>
        public static void ProactiveReinforce(Kingdom kingdom, KingdomState state, Settlement settlement)
        {
            if (kingdom == null || state == null || settlement == null) return;

            // 主动协防同样走"征调"：从**玩家家族**名下其他城池调兵过去，由受益方按民兵计价买单
            var provider = Clan.PlayerClan;
            int sources = 0;
            int sent = DrawMilitiaFromClan(provider, settlement, RequiredMilitia(settlement), out sources);
            if (sent > 0) settlement.Militia += sent;

            var owner = settlement.OwnerClan;
            string costText = (owner != null && owner != provider)
                ? PayMixed(owner, provider, sent)
                : Localizer.Get("defense_cost_own_land");

            RoundtableDiagnostics.Log(
                $"[协防] {kingdom.Name} 主动为「{settlement.Name}」调拨守备"
                + $"（自 {sources} 座王室城池征调民兵 {sent} 名；{costText}）");
            RoundtableDiagnostics.Notify(
                Localizer.Get("defense_notify_proactive", settlement.Name, sources, sent, costText));
        }

        /// <summary>
        /// 从统治家族名下城镇/城堡**征调**民兵（拆东墙补西墙），返回实际征调数；
        /// sources 返回动用了几座王室城池。
        ///
        /// 只从城镇/城堡征调、不动村庄：村庄并非独立封地，可调之兵也有限。
        /// 按民兵余量从多到少取——先抽兵最多的城，尽量少动几座城、少伤几处防务。
        /// </summary>
        private static int DrawMilitiaFromClan(Clan provider, Settlement target, int need, out int sources)
        {
            sources = 0;
            if (provider == null || target == null || need <= 0) return 0;

            var pool = Settlement.All
                .Where(s => s != null && (s.IsTown || s.IsCastle)
                            && s.OwnerClan == provider && s != target && s.Militia >= 1f)
                .OrderByDescending(s => s.Militia)
                .ToList();
            if (pool.Count == 0) return 0;

            int sent = 0;
            foreach (var s in pool)
            {
                if (sent >= need) break;
                int take = (int)Math.Min(s.Militia, need - sent);
                if (take <= 0) continue;

                s.Militia -= take;
                sent += take;
                sources++;
            }
            return sent;
        }

        /// <summary>
        /// 请求方按"**1 民兵 = 10 第纳尔 = 1 影响力**"**混合支付**：先用第纳尔，不足部分折算成影响力。
        /// 第纳尔交付给出兵的统治家族（出兵的补偿），影响力为政治代价、直接消耗。
        /// 返回用于日志/提示的文案。
        /// </summary>
        private static string PayMixed(Clan payer, Clan payee, int militia)
        {
            int totalDenars = militia * DenarsPerMilitia;
            if (payer?.Leader == null || totalDenars <= 0) return Localizer.Get("defense_pay_unpayable");

            int gold = (int)Math.Min(totalDenars, Math.Max(0, payer.Gold));
            if (gold > 0)
            {
                try { payer.Leader.ChangeHeroGold(-gold); }
                catch { gold = 0; }
            }

            int remain = totalDenars - gold;
            int influence = remain / DenarsPerMilitia;
            if (influence > 0)
            {
                try
                {
                    ChangeClanInfluenceAction.Apply(payer,
                        -Math.Min(influence, Math.Max(0f, payer.Influence)));
                }
                catch { /* 扣费失败不影响协防生效 */ }
            }

            if (gold > 0 && payee?.Leader != null && payee != payer)
            {
                // **静默 catch 的说明（2026-09-29 全量审核补）**：付款是**协防的后续动作**，
                // 不是判定本身——主角/领主可能在协防生效与付款之间被原版移除（阵亡、被俘、
                // 家族解散），此时 `ChangeHeroGold` 可能抛；吞掉它可保证**协防本身照常生效**，
                // 且钱不动（无副作用），比"为了扣一笔钱让整条协防判定失败"更安全。
                try { payee.Leader.ChangeHeroGold(gold); } catch { }
            }

            return Localizer.Get("defense_cost_pay_mixed", gold, influence);
        }

        /// <summary>某家族名下城镇/城堡当前可调出的民兵总数（**只读**，不改动任何数值）。</summary>
        public static int ClanMilitiaAvailable(Clan provider, Settlement target)
        {
            if (provider == null) return 0;

            float sum = 0f;
            foreach (var s in Settlement.All)
            {
                if (s == null || s == target) continue;
                if (!s.IsTown && !s.IsCastle) continue;
                if (s.OwnerClan != provider) continue;
                sum += s.Militia;
            }
            return (int)sum;
        }

        /// <summary>
        /// 该家族是否**够格当被请求方**（2026-09-10 用户定策，条件从简）：
        ///   ① 有钱（Gold ≥ ProviderGoldBar），或
        ///   ② 有影响力（Influence ≥ ProviderInfluenceBar），或
        ///   ③ 领地安全且兵力充足（名下城池民兵总量达标，且自家没有遭威胁的据点）。
        /// 三条任一满足即可——封臣之间本就是"谁拿得出谁帮衬"，不必人人都是豪强。
        /// </summary>
        private static bool IsQualifiedProvider(Clan clan, Kingdom kingdom, Settlement target)
        {
            if (clan?.Leader == null || !clan.Leader.IsAlive) return false;
            if (kingdom != null && clan.Kingdom != kingdom) return false;

            if (clan.Gold >= ProviderGoldBar) return true;
            if (clan.Influence >= ProviderInfluenceBar) return true;

            // 领地安全且兵力充足：自家没有遭威胁的据点，且城池民兵总量够看
            if (ClanMilitiaAvailable(clan, target) >= ProviderMilitiaBar
                && !HasThreatenedSettlement(clan)) return true;

            return false;
        }

        /// <summary>出兵方顺序：本家优先，其后为国内其余够格家族（多家分摊）。</summary>
        private static List<Clan> BuildContributors(Kingdom kingdom, Clan requester, Settlement target, Clan primary)
        {
            var list = new List<Clan> { primary };
            list.AddRange(OtherProviders(kingdom, requester, target, primary));
            return list;
        }

        /// <summary>
        /// 只在**玩家选定的领地**里抽兵（按给定顺序），返回实抽数；used 为动用的领地数。
        /// 凑不满也不动其它领地——宁可少派，也不能擅自动前线要塞的守军。
        /// </summary>
        private static int DrawFromSettlements(List<string> sourceIds, Settlement target, int need, out int used)
        {
            used = 0;
            if (sourceIds == null || target == null || need <= 0) return 0;

            int sent = 0;
            foreach (var id in sourceIds)
            {
                if (sent >= need) break;
                var s = FindSettlement(id);
                if (s == null || s == target) continue;

                int take = (int)Math.Min(s.Militia, need - sent);
                if (take <= 0) continue;

                s.Militia -= take;
                sent += take;
                used++;
            }
            return sent;
        }

        /// <summary>
        /// 除"被请求的本家"与请求方自己以外，国内其余够格的家族（可调民兵多者排前）。
        /// 用于"一家出不满、再请别家一起分摊"——后期前线的大城需求常达数百，单靠一家凑不齐。
        /// </summary>
        private static List<Clan> OtherProviders(Kingdom kingdom, Clan requester, Settlement target, Clan exclude)
        {
            var list = new List<Clan>();
            if (kingdom?.Clans == null) return list;

            foreach (var c in kingdom.Clans)
            {
                // **2026-10-09 用户口径**：雇佣兵家族不计入协防/征调的候选（不参与王国内政与君权机制）。
                if (c == null || c == requester || c == exclude || RoundtableEngine.IsMercenaryClan(c)) continue;
                if (!IsQualifiedProvider(c, kingdom, target)) continue;
                list.Add(c);
            }
            // **案二 §四（2026-10-03 补齐）**：**盟友候选置顶** —— 私盟 > 同派 > 其余，组内仍按可出兵数降序。
            // **v2.0 一批**：`DefenseProviderAiFirst` 开 ⇒ 玩家家族再垫到最末；关 ⇒ 首项恒 0，逐字同旧排序。
            var st = RoundtableEngine.GetOrCreateState(kingdom);
            return list.OrderBy(c => V2CommandSettings.ProviderAiFirst && c == Clan.PlayerClan ? 1 : 0)
                       .ThenByDescending(c => RoundtableEngine.HasPactOfKind(st, c, requester, PactKinds.Military) ? 2
                                            : RoundtableEngine.SameFaction(st, c, requester) ? 1 : 0)
                       .ThenByDescending(c => ClanMilitiaAvailable(c, target)).ToList();
        }

        /// <summary>自家名下是否有据点正遭敌军威胁——自家都火烧眉毛了，就不该被拉去帮别人。</summary>
        private static bool HasThreatenedSettlement(Clan clan)
        {
            if (clan?.Kingdom == null) return false;
            foreach (var s in Settlement.All)
            {
                if (s == null || s.OwnerClan != clan) continue;
                if (!s.IsTown && !s.IsCastle) continue;
                if (IsTriggeredForRequest(s, clan.Kingdom)) return true;
            }
            return false;
        }

        /// <summary>
        /// 挑一个被请求出兵的家族：王国内除请求方自己以外、够格的家族里
        /// 取"可调民兵最多"的一家（最能拿出兵的优先）。找不到则返回 null。
        /// </summary>
        private static Clan PickProviderClan(Kingdom kingdom, Clan requester, Settlement target)
        {
            if (kingdom?.Clans == null) return null;

            // 开关关：逐字保持旧实现（可调民兵最多者）。
            if (!V2CommandSettings.ProviderAiFirst)
            {
                Clan legacy = null;
                int legacyMilitia = 0;
                foreach (var c in kingdom.Clans)
                {
                    if (c == null || c == requester || RoundtableEngine.IsMercenaryClan(c)) continue;
                    if (!IsQualifiedProvider(c, kingdom, target)) continue;

                    int have = ClanMilitiaAvailable(c, target);
                    if (have > legacyMilitia) { legacyMilitia = have; legacy = c; }
                }
                return legacy;
            }

            // v2：AI 家族优先，玩家家族垫底；仅当没有 AI 够格者时才落到玩家。
            Clan bestAi = null, player = null;
            int bestAiMilitia = 0, playerMilitia = 0;
            foreach (var c in kingdom.Clans)
            {
                if (c == null || c == requester || RoundtableEngine.IsMercenaryClan(c)) continue;
                if (!IsQualifiedProvider(c, kingdom, target)) continue;

                int have = ClanMilitiaAvailable(c, target);
                if (c == Clan.PlayerClan)
                {
                    if (have > playerMilitia) { playerMilitia = have; player = c; }
                }
                else if (have > bestAiMilitia)
                {
                    bestAiMilitia = have;
                    bestAi = c;
                }
            }
            return bestAi ?? player;
        }

        /// <summary>请求方付得起多少民兵（第纳尔与影响力合并折算）。</summary>
        public static int AffordableMilitia(Clan clan)
        {
            if (clan?.Leader == null) return 0;
            return (int)(Math.Max(0, clan.Gold) / DenarsPerMilitia
                         + Math.Max(0f, clan.Influence) / InfluencePerMilitia);
        }

        /// <summary>请求方是否至少付得起一名民兵（请求生成与 AI 审批的门槛）。</summary>
        private static bool CanRequesterPay(Clan clan)
            => clan != null && (clan.Gold >= DenarsPerMilitia || clan.Influence >= InfluencePerMilitia);

        private static string CooldownKey(string requesterId, string settlementId, string providerId)
            => $"{requesterId}|{settlementId}|{providerId}";

        /// <summary>该「家族 × 地区 × 被请求家族」组合是否仍在冷却中。</summary>
        private static bool IsOnCooldown(KingdomState state, string requesterId, string settlementId,
            string providerId, int today)
        {
            if (state?.DefenseCooldowns == null || string.IsNullOrEmpty(settlementId)) return false;
            if (!state.DefenseCooldowns.TryGetValue(
                    CooldownKey(requesterId, settlementId, providerId), out int lastDay)) return false;
            return today - lastDay < DefenseCooldownDays;
        }

        /// <summary>记下本次提请的日子，开始 7 天冷却（批准或驳回都一样——问过一次就是问过了）。</summary>
        private static void RecordCooldown(KingdomState state, string requesterId, string settlementId,
            string providerId, int today)
        {
            if (state == null || string.IsNullOrEmpty(settlementId)) return;
            if (state.DefenseCooldowns == null) state.DefenseCooldowns = new Dictionary<string, int>();
            state.DefenseCooldowns[CooldownKey(requesterId, settlementId, providerId)] = today;
        }

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s.StringId == id);
        private static Clan FindClan(string id)
            => string.IsNullOrEmpty(id) ? null : Clan.All.FirstOrDefault(c => c.StringId == id);
    }
}
