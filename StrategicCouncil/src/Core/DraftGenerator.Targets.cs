using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;   // Vec2：候选目标按距离排序
using CalradiaRoundtable.Core.Settings;   // 提案影响力对冲比例等 MCM 设置
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>**DraftGenerator —— 目标遴选与文案**（2026-10-02 纯搬移；见 CHANGELOG（二十二））。</summary>
    public static partial class DraftGenerator
    {

        /// <summary>
        /// 本次会议所针对的战线：把 KingdomState.PreferredTargetIds 里的 StringId 解析回 Kingdom，
        /// 并只保留当前仍与我交战的敌国（已停战的战线不再算数，否则会把矛头指向已经讲和的一方）。
        ///
        /// 战线偏好存 ID 而非 Kingdom 对象，原因见 <see cref="KingdomState.PreferredTargetIds"/>——
        /// List&lt;Kingdom&gt; 缺容器定义会让反序列化进入死循环。解析动作统一收在此处，
        /// 使三处取用者（FindWeakestEnemy / GetTargetCandidates / GetTargetKingdomCandidates）口径一致。
        /// </summary>
        private static List<Kingdom> PreferredEnemyKingdoms(Kingdom kingdom, KingdomState state)
        {
            var result = new List<Kingdom>();
            var ids = state?.PreferredTargetIds;
            if (kingdom == null || ids == null || ids.Count == 0) return result;

            foreach (var id in ids)
            {
                var k = FindKingdom(id);
                if (k != null && k != kingdom && kingdom.IsAtWarWith(k)) result.Add(k);
            }
            return result;
        }

        /// <summary>按 StringId 取王国；王国已覆灭或 ID 无效时返回 null（也用于读档恢复决议时解析目标国）。</summary>
        public static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k.StringId == id);

        /// <summary>取列表中领地最少的一方（领地数即国力代理）。</summary>
        private static Kingdom WeakestOf(List<Kingdom> candidates)
        {
            Kingdom weakest = null;
            int minFiefs = int.MaxValue;

            foreach (var other in candidates)
            {
                int fiefs = other.Fiefs != null ? other.Fiefs.Count : 0;
                if (fiefs < minFiefs)
                {
                    minFiefs = fiefs;
                    weakest = other;
                }
            }
            return weakest;
        }

        /// <summary>
        /// 该国当前可选的决议档位（变更案 §5.3，国家行为规则差异化）。
        /// 受战略文化约束：
        ///   · `CanDeclareWar=false` 且未处于交战 → 只能建设/防御（如巴旦尼亚不主动挑事）；
        ///   · `CanRaidVillages=false` → 排除骚扰档（不烧村）；
        /// 已交战时仍允许进攻档——被打却不能还手不合理。
        ///
        /// 注意边界：这只约束"制定什么战略方向"，**不阻止原生外交宣战**（MOD 不代行外交决策，
        /// 代码规范 §五）。已配置国家见 <see cref="StrategicCultureFactory"/>。
        /// </summary>
        public static List<MobilizationLevel> GetAvailableResolutions(Kingdom kingdom)
        {
            var culture = StrategicCultureFactory.Get(kingdom);
            var result = new List<MobilizationLevel> { MobilizationLevel.Build, MobilizationLevel.Defend };

            bool atWar = StrategicCulture.IsKingdomAtWar(kingdom);
            if (culture.CanDeclareWar || atWar)
            {
                if (culture.CanRaidVillages) result.Add(MobilizationLevel.Harass);
                result.Add(MobilizationLevel.Raid);
                result.Add(MobilizationLevel.Expedition);
                // 大远征**独立化**（用户 2026-09-24）：它不是跷跷板上的下一格，而是需要硬性门槛的
                // 非常态总动员。未达标 ⇒ **不进候选** ⇒ AI 的家族提案（GetClanProposal 走本表）、
                // 裁定与玩家界面（IsFeasible）全都够不到它。门槛与理由见 GreatExpeditionGate。
                if (GreatExpeditionGate.Allowed(kingdom, RoundtableEngine.GetState(kingdom)))
                    result.Add(MobilizationLevel.GreatExpedition);
            }
            return result;
        }

        /// <summary>骚扰及以上的等级需要对外用兵。</summary>
        public static bool IsOffensive(MobilizationLevel level)
            => level >= MobilizationLevel.Harass;

        /// <summary>
        /// AI 决策的**离差放大系数**（2026-09-10）：把家族性格与国情倾向的偏好差异拉开多少倍。
        /// 由 MCM「AI 决策极端度」控制：≤50 → ×1（不放大，旧行为）；100（默认）→ ×2；200 → ×4。
        ///
        /// 用途边界（重要）：**只用于"决策侧"**——家族提案、国情倾向、裁定打分、各家族支持度；
        /// **不用于** <see cref="NationalAlignment"/>。后者是给「逆势提案代价」定价的**度量**，
        /// 度量应保持真实；若一并放大，就会与代价乘子的强度重复叠加、双双顶到钳位，玩家只看到"一律最贵"。
        /// </summary>
        internal static float DecisionSpreadFactor
        {
            get
            {
                float f = (RoundtableSettings.Instance?.AiDecisionSpread ?? 100) / 50f;
                if (f < 1f) f = 1f;
                if (f > 4f) f = 4f;
                return f;
            }
        }

        /// <summary>
        /// 是否处于"宜守宜建"的情绪：战后重整（TargetLost）或全境无战事。
        ///
        /// 设计依据（2026-09-09）：和平期与战后应倾向防御和建设。
        /// 实测出现过「战后重整会议却定骚扰、敌国 0 还照付进攻动员代价」的荒唐局面
        /// （西帝国 第67届 战后重整会议，交战 0，决议 骚扰→巴旦尼亚）——
        /// 战线刚结束就去挑新战端，既不合"重整"之名，也让王国在无战事时空耗国力。
        /// 故这两种情形下把候选档位收敛到建设 / 防御。
        ///
        /// 注意：本判定只约束 AI 的自动裁定与家族提案；
        /// 玩家在界面仍可依 <see cref="GetAvailableResolutions"/> 自选进攻档（备战自由留给玩家）。
        /// </summary>
        public static bool IsDefensiveMood(Kingdom kingdom, KingdomState state)
        {
            // 战后重整：本次会议因战线结束而召开，先收拾摊子，不宜再启战端
            if (state != null && state.RoundtableReason == RoundtableReason.TargetLost) return true;
            // 和平期：全境无战事，休养生息
            if (kingdom == null) return false;
            return !StrategicCulture.IsKingdomAtWar(kingdom);
        }

        /// <summary>
        /// 该草案当前是否**可提交**（第一阶段选项闸门 + 玩家提案放行）。
        ///
        /// 2026-09-11 修正一处回归：旧实现为 `!IsOffensive(level) || FindWeakestEnemy != null`，
        /// 依赖"假想敌"来判定进攻档可行；而 2026-09-10 的「假想敌死循环」修复已让
        /// `FindWeakestEnemy` **和平期返回 null**，于是**和平期所有进攻档都被剪掉**——
        /// 玩家在第一阶段看不到任何进攻档，自然也就进不了第二阶段"点名用兵目标"。
        /// 症状即用户报告：**"之前决议以后可以选目标，现在选不了了"**。
        ///
        /// 这与 <see cref="GetTargetCandidates"/> 的既有设计**直接矛盾**：后者专门为和平期写了
        /// "退化到所有其他王国"的兜底，注释明写"和平期决议是备战方向，也该有可点的目标"。
        ///
        /// 修正口径：进攻档只要世上还有他国可作矛头候选即可提交（**备战自由**，
        /// 与蓝图 §一"MOD 不代行宣战、宣战归原生外交"一致）。
        /// **AI 侧不受影响**：AI 的和平期收敛由 <see cref="IsDefensiveMood"/> 与
        /// `Adjudicate` 的 `hasEnemy` 控制，二者都不经过本方法。
        /// </summary>
        public static bool IsFeasible(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            if (!IsOffensive(level)) return true;
            // 大远征**独立化**（用户 2026-09-24）：除"有交战敌国"外，还要过 §GreatExpeditionGate 的硬性门槛
            // （在战 / 国力尚在 / 多面受敌或敌军入境或久战不下）。玩家界面（M2CouncilSelectScreen）与
            // 生成路径（GeneratePlayerResolution / Adjudicate）共用本判据，故门槛对玩家与 AI 一视同仁。
            if (level == MobilizationLevel.GreatExpedition) return GreatExpeditionGate.Allowed(kingdom, state);
            // 和平期 / 战后无交战敌国（FindWeakestEnemy 第三遍返回 null）→ 进攻档不可提交。
            // 与 Adjudicate 的「无交战国时进攻草案不可行」同口径；草稿 §六「和平期进攻档被剪掉」。
            return FindWeakestEnemy(kingdom, state) != null;
        }

        /// <summary>取某等级对应的用兵目标；非进攻性等级返回 null。</summary>
        public static Kingdom GetTargetFor(Kingdom kingdom, KingdomState state, MobilizationLevel level)
            => IsOffensive(level) ? FindWeakestEnemy(kingdom, state) : null;

        /// <summary>
        /// 第二阶段目标选择的候选列表（大远征除外）：列出该等级"矛头类型"所对应的敌方据点。
        /// 骚扰→村镇、袭击→城堡、远征→城市；大远征的矛头是"国家"，改由 GetTargetKingdomCandidates
        /// 提供敌国列表、在 UI 第二阶段让玩家选定远征哪一国（其余据点统一享受全国加成）。
        ///
        /// 候选国范围与 FindWeakestEnemy 保持一致：优先本次会议所针对的战线，其次已交战的敌国，
        /// 全境和平时退化到所有其他王国（和平期决议是"备战方向"，也该有可点的目标）。
        /// 排序按"距我方疆域重心由近及远"，让玩家先看到最便于用兵的目标；
        /// 数量过多时只取最近的 maxCount 个，避免问询框长出上百条。
        /// </summary>
        public static List<Settlement> GetTargetCandidates(
            Kingdom kingdom, KingdomState state, MobilizationLevel level, int maxCount = 12)
        {
            var candidates = new List<Settlement>();
            if (kingdom == null || !IsOffensive(level)) return candidates;

            // 大远征的"矛头"是国家：第二阶段改由 UI 呈现敌国列表让玩家选定远征哪一国，
            // 此处不提供据点候选（据点层面统一享受全国加成，由 RoundtableEngine.KindMatches 处理）
            if (level == MobilizationLevel.GreatExpedition) return candidates;

            // 候选敌国：本次会议的战线优先，其次交战国，和平期则涵盖所有他国
            var enemies = PreferredEnemyKingdoms(kingdom, state);
            if (enemies.Count == 0)
            {
                enemies = Kingdom.All
                    .Where(k => k != kingdom && kingdom.IsAtWarWith(k))
                    .ToList();
            }
            if (enemies.Count == 0)
                enemies = Kingdom.All.Where(k => k != kingdom).ToList();
            if (enemies.Count == 0) return candidates;

            // 国家行为规则（变更案 §5）：只打邻国（如巴旦尼亚、瓦兰迪亚）。
            // 无现成"接壤"API，用疆域最近距离近似；**过滤后为空则放弃该约束**（安全兜底，避免无目标可点）。
            if (StrategicCultureFactory.Get(kingdom).MustTargetAdjacent)
            {
                var adjacent = enemies.Where(e => StrategicCultureFactory.IsAdjacent(kingdom, e)).ToList();
                if (adjacent.Count > 0) enemies = adjacent;
            }

            var enemySet = new HashSet<Kingdom>(enemies);

            // 走 Settlement.All 而非 Kingdom.Settlements：前者在各版本均可用，且可直接用 MapFaction 归类
            foreach (var settlement in Settlement.All)
            {
                if (settlement?.MapFaction == null) continue;
                if (!enemySet.Contains(settlement.MapFaction as Kingdom)) continue;
                if (IsSettlementMatchingKind(settlement, level)) candidates.Add(settlement);
            }

            if (candidates.Count == 0) return candidates;

            // 排序：该国偏好的矛头类型优先，其次"靠近我方者优先"
            // （以我方疆域重心为原点，无疆域时退回主英雄所在位置）
            var origin = GetKingdomCenter(kingdom);
            return candidates
                .OrderBy(s => StrategicCultureFactory.IsPreferredType(kingdom, s) ? 0 : 1)
                .ThenBy(s => s.GetPosition2D.Distance(origin))
                .Take(maxCount)
                .ToList();
        }

        /// <summary>
        /// 大远征档的"选国"候选：列出本次会议可远征的敌国，供玩家在第二阶段选定主攻国。
        /// 候选范围与 FindWeakestEnemy 一致（本次会议战线优先 → 已交战敌国 → 全境和平则所有他国），
        /// 多国交战时玩家可从中挑一个"主要打的"。
        /// 选中后决议只锁该国的全国加成（RoundtableEngine.KindMatches 对 GreatExpedition 返回 true），
        /// 表现为"全面远征那个国家"。
        /// </summary>
        public static List<Kingdom> GetTargetKingdomCandidates(Kingdom kingdom, KingdomState state)
        {
            var list = new List<Kingdom>();
            if (kingdom == null) return list;

            var enemies = PreferredEnemyKingdoms(kingdom, state);
            if (enemies.Count == 0)
                enemies = Kingdom.All.Where(k => k != kingdom && kingdom.IsAtWarWith(k)).ToList();
            if (enemies.Count == 0)
                enemies = Kingdom.All.Where(k => k != kingdom).ToList();

            // 国家行为规则（变更案 §5）：只打邻国；过滤后为空则放弃该约束（安全兜底）
            if (StrategicCultureFactory.Get(kingdom).MustTargetAdjacent)
            {
                var adjacent = enemies.Where(e => StrategicCultureFactory.IsAdjacent(kingdom, e)).ToList();
                if (adjacent.Count > 0) enemies = adjacent;
            }

            // 按国力由弱到强排序，让玩家优先看到"最划算"的远征对象
            return enemies.OrderBy(k => k.Fiefs != null ? k.Fiefs.Count : 0).ToList();
        }

        /// <summary>
        /// 据点是否属于该等级所指的**候选矛头类型**（供 `:213` 的候选筛选使用；**只有一个调用点**）。
        ///
        /// ⚠️ **2026-10-06 用户口径订正（骚扰档）**：骚扰的**选择层**改用 **城堡与城市** ——
        /// 原先是 `IsVillage`（直接把村庄当候选）⇒ 一屏几十个村、**太乱**，且与"以交战国的城市与城堡为参照"
        /// 的既有口径（`politics_ord_raid_detail`）自相矛盾。
        /// 选中后的**展开在下游**：账本层把城/堡**展开为其下辖村庄**（见 `RoundtableEngine.MergeWarObjective`）
        /// ⇒ "玩家点的是城/堡、部队掠的是村庄"两件事分开，**判定口径不变**（骚扰的"搞定"仍是
        /// **预定村镇全被掠夺**，`WarObjectiveEngine`）。
        /// </summary>
        public static bool IsSettlementMatchingKind(Settlement settlement, MobilizationLevel level)
        {
            if (settlement == null) return false;
            switch (level)
            {
                case MobilizationLevel.Harass: return settlement.IsCastle || settlement.IsTown;
                case MobilizationLevel.Raid: return settlement.IsCastle;
                case MobilizationLevel.Expedition: return settlement.IsTown;
                // **P3 §6.2（2026-10-01 交叉审核）**：大远征的矛头是**整个国家**，据点层面**任何据点都算匹配**
                // （与 `KindMatches` 对该档返回 `true` 的口径对齐）。原实现写 `IsTown`，与 `KindMatches` **相悖**；
                // 当前调用点（`:906` 起）在该档会提前返回，故这是一条**不可达的潜在坑**——一旦日后有人
                // 在新路径上用它，就会把"整国目标"静默缩成"只认城市"。
                case MobilizationLevel.GreatExpedition: return true;
                default: return false;
            }
        }

        /// <summary>
        /// 我方疆域重心（各封地位置的算术平均），用于把候选目标按距离排序。
        /// 无封地时退回主英雄位置，再退化为原点——仅为排序服务，精度不影响功能。
        /// </summary>
        private static Vec2 GetKingdomCenter(Kingdom kingdom)
        {
            Vec2 sum = default;
            int count = 0;

            if (kingdom?.Fiefs != null)
            {
                foreach (var fief in kingdom.Fiefs)
                {
                    var settlement = fief?.Settlement;
                    if (settlement == null) continue;
                    sum += settlement.GetPosition2D;
                    count++;
                }
            }

            if (count > 0) return sum / (float)count;

            // 无封地（流亡/新建势力）时退回主英雄所在处：优先其所属部队坐标，其次所在据点坐标
            var hero = Hero.MainHero;
            if (hero?.PartyBelongedTo != null) return hero.PartyBelongedTo.GetPosition2D;
            if (hero?.CurrentSettlement != null) return hero.CurrentSettlement.GetPosition2D;
            return default;
        }

        /// <summary>
        /// 国情倾向：与当前国情最契合的草案，即"客观条件指向哪条路"。
        /// 它只是倾向，不是决议——最终还要看贵族支持度。
        /// </summary>
        public static MobilizationLevel GetNationalTendency(KingdomState state)
        {
            var weights = IndexWeights.Normalize(state.IdIndex, state.EgoIndex, state.SuperEgoIndex)
                .Spread(DecisionSpreadFactor);
            // 和平期 / 战后：国情倾向同样收敛到建设与防御
            bool defensive = IsDefensiveMood(FindKingdom(state?.KingdomId), state);

            // 决策模块（变更案 v1.3.0）：与家族提案、族性诊断同口径
            // 大远征独立化（用户 2026-09-24）：**国情倾向同样受准入门槛约束**——
            // 门槛未达标时，"客观条件指向大远征"这句话本身就不成立，倾向里就不该出现它
            // （否则 FitPower 的幂次会把裁定又推回大远征，门槛形同虚设）。
            var tendencyKingdom = FindKingdom(state?.KingdomId);
            bool greatOk = GreatExpeditionGate.Allowed(tendencyKingdom, state);
            var candidates = DraftNationalProfiles.Keys.Where(k =>
                !(defensive && IsOffensive(k))
                && (k != MobilizationLevel.GreatExpedition || greatOk));
            return DecisionModule.PickBest(weights, candidates, k => DraftNationalProfiles[k],
                MobilizationLevel.Build, out _);
        }

        /// <summary>决议的人类可读摘要，用于游戏内提示与日志。</summary>
        public static string Describe(StrategicResolution resolution)
        {
            if (resolution == null) return Localizer.Get("resolution_none");
            string level = NameOf(resolution.Level);
            // 进攻性决议点明矛头类型（城堡/村镇/城市/国家），让 AI 目的更直观
            if (resolution.Level >= MobilizationLevel.Harass && resolution.TargetKingdom != null)
            {
                string kind = TargetKindOf(resolution.Level);
                // 玩家点名了具体据点时点出据点名，否则只说类型（由 AI 自行挑选）
                if (resolution.TargetSettlement != null)
                    return Localizer.Get("resolution_desc_with_target", level, kind,
                        resolution.TargetSettlement.Name, resolution.TargetKingdom.Name, resolution.PassedScore);
                return Localizer.Get("resolution_desc_kingdom", level, kind,
                    resolution.TargetKingdom.Name, resolution.PassedScore);
            }
            return Localizer.Get("resolution_desc_plain", level, resolution.PassedScore);
        }

        /// <summary>
        /// 各进攻挡位矛头类型的**逻辑标识**（2026-09-13，变更案 §八）：与语言无关，只供代码判断用
        /// （例如 RoundtableUI 判断"是否为大远征/选国家"）。界面、播报的显示文本一律取
        /// <see cref="TargetKindOf"/>，二者分离以免"改显示名连带改坏逻辑"。
        /// 骚扰→village、袭击→castle、远征→city、大远征→kingdom；非进攻挡位返回空串。
        /// </summary>
        public static string TargetKindIdOf(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Harass => "village",
            MobilizationLevel.Raid => "castle",
            MobilizationLevel.Expedition => "city",
            MobilizationLevel.GreatExpedition => "kingdom",
            _ => ""
        };

        /// <summary>
        /// 各进攻挡位对应的**显示名**（随语言切换，用于界面与播报）。
        ///
        /// ⚠️ **两层语义，别混（2026-10-06 用户口径订正后）**：
        ///   · **选择层**（玩家在界面上点什么）＝ `IsSettlementMatchingKind` 的候选：骚扰＝**城堡与城市**；
        ///   · **执行层**（部队实际去打什么）＝ 账本层把选中的城/堡**展开为其下辖村庄**（`MergeWarObjective`）。
        /// ⇒ 骚扰档的显示名现为"**城堡与城市**"（文案键 `target_kind_village` 的**值**已按此更新；
        ///   **键名刻意不改** —— 它是本地化契约，改名会让语言包失配）。
        /// 袭击→城堡、远征→城市、大远征→国家；非进攻挡位返回空串。
        /// </summary>
        public static string TargetKindOf(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Harass => Localizer.Get("target_kind_village"),
            MobilizationLevel.Raid => Localizer.Get("target_kind_castle"),
            MobilizationLevel.Expedition => Localizer.Get("target_kind_city"),
            MobilizationLevel.GreatExpedition => Localizer.Get("target_kind_kingdom"),
            _ => ""
        };

        /// <summary>
        /// **单个据点的类型显示名**（**2026-10-06 用户口径**：逐行标签要"**城市写城市、城堡写城堡**"）。
        ///
        /// ⚠️ 它与 <see cref="TargetKindOf"/> **不是一回事，别互替**：
        ///   · `TargetKindOf(level)` ＝ **档位级**的矛头文案（骚扰档现写作"城堡与城市"），用于**标题/说明**
        ///     （"以「城堡与城市」为矛头"）—— 那里讲的是**整个档位要打哪两类**；
        ///   · `KindLabelOf(settlement)` ＝ **据点级**的类型名（**这一个**点是城还是堡），用于**逐行标签**。
        /// 原先**逐行也取档位级文案** ⇒ 一列全写"城堡与城市"，玩家分不清哪个是城、哪个是堡
        /// （用户 2026-10-06 实测反馈，截图：目标列表右列七行全同）。
        /// 未知/村庄 ⇒ 退回 `target_kind_village`（与旧行为一致，**绝不留空标签**）。
        /// </summary>
        public static string KindLabelOf(Settlement s)
        {
            if (s == null) return Localizer.Get("target_kind_village");
            if (s.IsTown) return Localizer.Get("target_kind_city");
            if (s.IsCastle) return Localizer.Get("target_kind_castle");
            return Localizer.Get("target_kind_village");
        }

        /// <summary>提案的人类可读摘要。</summary>
        public static string Describe(RoundtableProposal proposal)
        {
            if (proposal == null) return Localizer.Get("resolution_proposal_none");
            string target = proposal.TargetKingdom != null ? proposal.TargetKingdom.Name.ToString() : "";
            return string.IsNullOrEmpty(target) ? NameOf(proposal.Level) : $"{NameOf(proposal.Level)}({target})";
        }

        /// <summary>
        /// 各挡位的「战争欲望」：对议和评分的修正值。正值=更愿意罢手，负值=更不愿罢手。
        ///
        /// 这是战况驱动之后挡位语义的核心：同一场战争，定"骚扰"的国家乐于见好就收，
        /// 定"远征"的国家不夺下重镇不肯罢休。玩家选挡位即等于定下"这仗打到什么程度才收手"。
        ///
        /// 与大远征配套的绝对否决在 RoundtableEngine.IsPeaceBlocked —— 扣分是相对的，
        /// 拦不住原生高分议和（惨败时议和意愿本身就可能高达数千），死战档必须直接改写评分。
        ///
        /// 单一数据源：数值与 WarDesireText 同在此处定义，外交层（DiplomacyPatches）与界面都取用同一份，
        /// 避免"界面说见好就收、实际却死战不退"的口径漂移。
        /// </summary>
        public static float PeaceBias(MobilizationLevel level)
            => level switch
            {
                // 战时办内政：恨不得立刻脱身，只要对方肯谈就谈
                MobilizationLevel.Build => 400f,
                // 守土为主：对方愿意停火正中下怀
                MobilizationLevel.Defend => 300f,
                // 低烈度施压本就是为逼对方让步，敌国肯投降即达成目的
                MobilizationLevel.Harass => 200f,
                // 夺城堡的仗打得不大，略有战果即可收手
                MobilizationLevel.Raid => 50f,
                // 远征奔着重镇而去，没拿下城池就议和等于白打
                MobilizationLevel.Expedition => -100f,
                _ => 0f,
            };

        /// <summary>
        /// 各挡位战争欲望的人类可读描述（界面与日志用），须与 PeaceBias 的取值口径一致。
        ///
        /// 2026-09-13 批次 2a：文案移入 <see cref="Localizer"/>（`level_desire_*`），本方法只做枚举→键映射，
        /// 与 <see cref="NameOf"/> 同属档位显示文案族——原先硬编码中文会让英文版出现"英文档位名 + 中文收手倾向"。
        /// </summary>
        public static string WarDesireText(MobilizationLevel level)
            => level switch
            {
                MobilizationLevel.Build => Localizer.Get("level_desire_build"),
                MobilizationLevel.Defend => Localizer.Get("level_desire_defend"),
                MobilizationLevel.Harass => Localizer.Get("level_desire_harass"),
                MobilizationLevel.Raid => Localizer.Get("level_desire_raid"),
                MobilizationLevel.Expedition => Localizer.Get("level_desire_expedition"),
                MobilizationLevel.GreatExpedition => Localizer.Get("level_desire_great_expedition"),
                _ => ""
            };

        /// <summary>
        /// 动员等级的显示名（随 MCM 语言切换）。
        ///
        /// 2026-09-13 批次 2a：此前档位名在此与 <see cref="RoundtableObserver.Describe"/> 各硬编码一份中文，
        /// 违反"单一数据源"；现统一取 <see cref="Localizer"/> 的 `level_*` 键（中英齐备，照 `文本规范.md` §2.3）。
        /// </summary>
        public static string NameOf(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => Localizer.Get("level_build"),
            MobilizationLevel.Defend => Localizer.Get("level_defend"),
            MobilizationLevel.Harass => Localizer.Get("level_harass"),
            MobilizationLevel.Raid => Localizer.Get("level_raid"),
            MobilizationLevel.Expedition => Localizer.Get("level_expedition"),
            MobilizationLevel.GreatExpedition => Localizer.Get("level_great_expedition"),
            _ => level.ToString()
        };
    }
}
