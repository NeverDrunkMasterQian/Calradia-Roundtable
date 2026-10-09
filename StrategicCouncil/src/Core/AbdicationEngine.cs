using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **批三 · 君主退位机制**（**2026-10-04 用户八条裁决**；定稿见 `docs/design/变更案-2026-10-04-政体大修.md` §十二）。
    ///
    /// 四模式（<see cref="GovernmentProfile.AbdicationMode"/>）：
    ///   · **0** 不可被逼退（基线／未启用政体）
    ///   · **1 寡头 · 大族逼宫**：**实力碾压持续**（望族分 ≥ 皇室 ×1.5 且连续 30 天）—— **不读不满/君恩**
    ///     （用户原话："单纯算不满……皇室可以用皇恩来强行控制，反而没那个味了"）
    ///   · **2 共和 · 表决**：影响力加权支持罢免者 ≥ 50%
    ///   · **3 联邦 · 邦联推举**：**不满家族 ≥ 1/4** 即启动罢免流程（各邦 1 票 ⇒ 过半）—— 最易，"皇室地位更易受冲击"
    ///   · **4 专制 · 极压政变**：**阈值全档最高**（不忠 ≥8 ＋ 关系 ≤−50 ＋ 派系覆盖 ≥2/3 三重闸全过）
    ///
    /// 代价与冷却（用户#5）：**失败 −100（血仇）＋ 不忠 +3 ＋ 90 天**；**成功 420 天（84×5 ＝ 五年）**内不得再逼。
    /// 旧君私盟（用户#7）：退位**当场全部解除、无背盟惩罚、不留污点**。
    ///
    /// ⚠️ **换君走原生唯一入口 `ChangeRulingClanAction`**（DLL 实证存在）；**首次换君必须实测**（变更案 §12.5）。
    /// </summary>
    public static class AbdicationEngine
    {
        // ── 定稿参数（数值集中本处；改一处全表变）────────────────────────────

        /// <summary>**成功**后的再逼宫冷却：**420 天 ＝ 五年**（用户#5："成功了至少得给五年"；纪年 84 天/年 ⇒ 84×5）。</summary>
        public const int SuccessCooldownDays = 420;

        /// <summary>**失败**后的冷却（90 天）。</summary>
        public const int FailureCooldownDays = 90;

        /// <summary>**失败**：发起方对君主关系 **−100（血仇）** —— 用户#5："别人都要刺王杀驾了……直接 -100 进血仇"。</summary>
        public const int FailureRelationPenalty = 100;

        /// <summary>**失败**：发起方不忠 **+3**（我的补充，可调；用户只点名了 −100）。</summary>
        public const float FailureDisloyalty = 3f;

        /// <summary>专制三重闸 ①：不忠 ≥ 本值。</summary>
        public const float AutocracyDisloyaltyBar = 8f;

        /// <summary>专制三重闸 ②：与君主关系 ≤ 本值。</summary>
        public const float AutocracyRelationBar = -50f;

        /// <summary>专制三重闸 ③：发起方所在派系的家族覆盖 ≥ 本比例（占全国家族数）。</summary>
        public const float AutocracyFactionShare = 2f / 3f;

        /// <summary>新君资格闸：**门第 ≥ 本值**（用户#6："关闭一下可能性窗口也不错"）。</summary>
        public const int NewRulerMinTier = 3;

        /// <summary>成功：旧君对推动者关系（骨架 §3.4）。</summary>
        public const int SuccessOldRulerRelation = 15;

        /// <summary>「不满」判据（共和/联邦用）：关系 &lt; 0 **或** 不忠 ≥ 3（借用现成的账，不造新尺）。</summary>
        public const float DissatisfiedDisloyaltyBar = 3f;

        /// <summary>该政体是否可能被逼宫（`AbdicationMode ≥ 1`）。</summary>
        public static bool Enabled(Kingdom kingdom)
            => kingdom != null && RoundtableEngine.GetGovernment(kingdom).AbdicationMode >= 1;

        /// <summary>模式名（界面与日志共用；未知 ⇒ 空串）。</summary>
        public static string ModeName(int mode)
            => Localizer.Pick(
                mode == 1 ? "大族逼宫" : mode == 2 ? "表决" : mode == 3 ? "邦联推举" : mode == 4 ? "极压政变" : "",
                mode == 1 ? "Oligarch coup" : mode == 2 ? "Vote" : mode == 3 ? "Confederation" : mode == 4 ? "Extreme coup" : "");

        // ══ 每日判定（由 `StateManager` 每日管线调用）══════════════════════════

        /// <summary>
        /// 每日判定：按政体四模式检查是否触发逼宫；触发 ⇒ 换君／走玩家问询。
        /// 冷却分流：上次**成功** ⇒ 420 天；上次**失败** ⇒ 90 天。
        /// </summary>
        public static void TryDaily(Kingdom kingdom, KingdomState state)
        {
            try
            {
                if (kingdom?.RulingClan == null || state == null) return;
                var gov = RoundtableEngine.GetGovernment(kingdom);
                if (gov.AbdicationMode < 1) return;                 // 0 ＝ 不可被逼退
                if (kingdom.RulingClan.Leader == null) return;

                int today = RoundtableEngine.CurrentDay;
                int cooldown = state.AbdicationSucceeded ? SuccessCooldownDays : FailureCooldownDays;
                if (state.AbdicationDay > 0 && today - state.AbdicationDay < cooldown) return;

                // **2026-10-09 用户口径**：雇佣兵家族不计入逼宫盘面（它们不参与王国内政）。
            var clans = kingdom.Clans?.Where(c => c?.Leader != null && !RoundtableEngine.IsMercenaryClan(c)).ToList();
                if (clans == null || clans.Count < 2) return;

                Clan challenger = null;
                string why = null;
                bool passed = false;

                switch (gov.AbdicationMode)
                {
                    case 1:   // 寡头 · 大包逼宫：实力碾压持续
                        {
                            float rulingScore = ClanRankEngine.PowerScore(kingdom.RulingClan);
                            var top = clans.Where(c => c != kingdom.RulingClan)
                                           .OrderByDescending(ClanRankEngine.PowerScore).FirstOrDefault();
                            if (top == null) return;
                            bool dominates = ClanRankEngine.PowerScore(top) >= rulingScore * gov.AbdicationDominanceRatio;
                            // **持续计数**（用户#1："凌驾于皇室之上，并且持续一段时间"）
                            state.DominanceDays = dominates ? state.DominanceDays + 1 : 0;
                            if (state.DominanceDays >= gov.AbdicationDominanceDays)
                            {
                                challenger = top;
                                why = Localizer.Pick($"望族分碾压皇室已 {state.DominanceDays} 天",
                                                     $"house power over the crown for {state.DominanceDays} days");
                                passed = true;   // 闸本身就是"碾压持续" ⇒ 过了即触发
                            }
                            else if (dominates && state.DominanceDays > 0 && state.DominanceDays % 10 == 0)
                            {
                                RoundtableDiagnostics.Log(
                                    $"[政体·逼宫] {kingdom.Name}：{top.Name} 望族分已达皇室 ×{gov.AbdicationDominanceRatio:F1} "
                                    + $"⇒ 连续第 {state.DominanceDays}/{gov.AbdicationDominanceDays} 天（到点自然逼宫）");
                            }
                            break;
                        }

                    case 2:   // 共和 · 表决（影响力加权支持罢免 ≥ 门槛）
                        {
                            float total = clans.Sum(c => Math.Max(0f, c.Influence));
                            float against = clans.Where(c => c != kingdom.RulingClan && IsDissatisfied(state, kingdom, c))
                                                 .Sum(c => Math.Max(0f, c.Influence));
                            if (total > 0f && against / total >= gov.AbdicationSupportFraction)
                            {
                                challenger = clans.Where(c => c != kingdom.RulingClan && IsDissatisfied(state, kingdom, c))
                                                  .OrderByDescending(c => c.Influence).FirstOrDefault();
                                why = Localizer.Pick(
                                    $"表决：影响力加权支持罢免 {against / total:P0}（门槛 {gov.AbdicationSupportFraction:P0}）",
                                    $"vote: {against / total:P0} for removal");
                                passed = true;
                            }
                            break;
                        }

                    case 3:   // 联邦 · 邦联推举：不满家族 ≥ 1/4 即启动（各邦 1 票 ⇒ 过半）
                        {
                            var others = clans.Where(c => c != kingdom.RulingClan).ToList();
                            if (others.Count == 0) return;
                            var angry = others.Where(c => IsDissatisfied(state, kingdom, c)).ToList();
                            if (angry.Count == 0) return;
                            bool start = (float)angry.Count / others.Count >= gov.AbdicationClanFraction;
                            if (!start) return;
                            // 启动后的**邦联表决**：1 家 1 票 ⇒ 过半才**真的动手**
                            passed = angry.Count * 2 >= others.Count;
                            why = Localizer.Pick(
                                $"邦联推举：{angry.Count}/{others.Count} 家不满（≥1/4 启动）⇒ 票 {angry.Count}／需 {others.Count / 2 + 1}",
                                $"confederation: {angry.Count}/{others.Count} houses");
                            if (!passed)
                            {
                                // **不发动手 ⇒ 不付代价**（用户#5："这个代价要加入到 AI 的判断逻辑里"）：
                                // 1/4 只是"成气候"的**启动线**，票不够就**不冲上去送死** —— 只有真动手失败才付血仇。
                                RoundtableDiagnostics.Log(
                                    $"[政体·逼宫] {kingdom.Name}：{angry.Count}/{others.Count} 家不满已过启动线"
                                    + $"⇒ 但票 {angry.Count}＜需 {others.Count / 2 + 1} ⇒ **未发动手（不记代价、不记冷却）**");
                                return;
                            }
                            challenger = angry.OrderByDescending(c => c.Influence).FirstOrDefault();
                            break;
                        }

                    case 4:   // 专制 · 极压政变：三重闸（全档最高）
                        {
                            foreach (var c in clans.Where(c => c != kingdom.RulingClan))
                            {
                                float dis = GraceEngine.DisloyaltyOf(state, c);
                                int rel = kingdom.RulingClan.Leader.GetRelation(c.Leader);
                                if (dis < AutocracyDisloyaltyBar || rel > AutocracyRelationBar) continue;
                                // 闸③：发起方所在派系须覆盖 ≥2/3 家族
                                var f = RoundtableEngine.FactionOf(state, c);
                                int share = (f?.MemberClanIds?.Count ?? 1);
                                if (share < clans.Count * AutocracyFactionShare) continue;
                                challenger = c;
                                why = Localizer.Pick(
                                    $"三重极端：不忠 {dis:F0}／关系 {rel}／派系覆盖 {share}/{clans.Count}",
                                    $"triple extreme: disloyalty {dis:F0}, relation {rel}, faction {share}/{clans.Count}");
                                passed = true;
                                break;
                            }
                            break;
                        }

                    default: return;
                }

                if (challenger == null) return;

                if (!passed)
                {
                    // 启动条件到了但**表决没过**（联邦特有）⇒ **失败重罚**（政变有代价）
                    ApplyFailure(kingdom, state, challenger, why);
                    return;
                }

                var newRuler = PickNewRuler(kingdom, clans, gov.AbdicationMode, challenger);
                if (newRuler == null || newRuler == kingdom.RulingClan)
                {
                    RoundtableDiagnostics.LogError($"[政体·逼宫] {kingdom.Name}：无合格新君（门第 ≥{NewRulerMinTier}）⇒ 本次不触发");
                    return;
                }

                // **玩家是君主** ⇒ 不代决：弹确认页（退位／抗拒）
                if (kingdom.RulingClan == Clan.PlayerClan)
                {
                    AskPlayerRuler(kingdom, state, challenger, newRuler, why);
                    return;
                }

                Execute(kingdom, state, challenger, newRuler, why, false);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[政体·逼宫] {kingdom?.Name} 判定异常（已隔离）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        // ══ 判定助手 ═══════════════════════════════════════════════════════

        /// <summary>「不满」＝ 对君主关系 &lt; 0 **或** 不忠 ≥ `DissatisfiedDisloyaltyBar`（现成的账）。</summary>
        public static bool IsDissatisfied(KingdomState state, Kingdom kingdom, Clan clan)
        {
            if (kingdom?.RulingClan?.Leader == null || clan?.Leader == null) return false;
            if (kingdom.RulingClan.Leader.GetRelation(clan.Leader) < 0) return true;
            return GraceEngine.DisloyaltyOf(state, clan) >= DissatisfiedDisloyaltyBar;
        }

        /// <summary>
        /// **新君推举**（票源按政体）：专制 ⇒ 发起方（政变者上位，换族）；
        /// 寡头 ⇒ **望族分**最高；共和 ⇒ **影响力加权**第一；联邦 ⇒ **家族数**（各邦 1 票）⇒ 取不满阵营中影响力最高者。
        /// 先过**我方门第闸**（≥<see cref="NewRulerMinTier"/>）。
        /// </summary>
        private static Clan PickNewRuler(Kingdom kingdom, List<Clan> clans, int mode, Clan challenger)
        {
            switch (mode)
            {
                case 1: return challenger;   // 政变者上位（"刺王杀驾"）
                case 4: return challenger;
                case 2:
                    return clans.Where(c => c != kingdom.RulingClan && c.Tier >= NewRulerMinTier)
                                .OrderByDescending(c => c.Influence).FirstOrDefault();
                case 3:
                    return clans.Where(c => c != kingdom.RulingClan && c.Tier >= NewRulerMinTier)
                                .OrderByDescending(c => c.Influence).FirstOrDefault();
                default: return null;
            }
        }

        /// <summary>
        /// **执行换君**（唯一落点）：① **旧君私盟当场清零**（用户#7：无背盟惩罚、不留污点）
        /// ② **原生 `ChangeRulingClanAction`** 换族 ③ 后果（旧君对推动者 −15、君恩结转即自然口径）
        /// ④ 冷却记档 ⑤ 留痕 ＋ 播报。
        /// </summary>
        private static void Execute(Kingdom kingdom, KingdomState state, Clan challenger, Clan newRuler,
            string why, bool playerResisted)
        {
            var oldClan = kingdom.RulingClan;
            int today = RoundtableEngine.CurrentDay;

            int dissolved = RoundtableEngine.DissolveAllPactsOfClan(state, oldClan);

            ChangeRulingClanAction.Apply(kingdom, newRuler);

            if (oldClan?.Leader != null && challenger?.Leader != null)
                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                    oldClan.Leader, challenger.Leader, -SuccessOldRulerRelation, true);

            state.AbdicationDay = today;
            state.AbdicationSucceeded = true;
            state.DominanceDays = 0;

            string line = $"[政体·退位] {kingdom.Name} 君主 {oldClan?.Name} 退位（{why}）⇒ 新君 {newRuler.Name}"
                          + $"｜旧君关系 −{SuccessOldRulerRelation}"
                          + (dissolved > 0 ? $"｜旧君私盟当场解除 {dissolved} 份（无背盟惩罚）" : "")
                          + (playerResisted ? "｜（玩家抗拒失败）" : "");
            RoundtableDiagnostics.LogError(line);
            GraceEngine.Announce(Localizer.Pick(
                $"[退位] {kingdom.Name}：{oldClan?.Name} 下台，{newRuler.Name} 继位（{why}）",
                $"[Abdication] {kingdom.Name}: {newRuler.Name} takes the throne"));
        }

        /// <summary>**失败重罚**（用户#5）：发起方关系 **−100（血仇）** ＋ 不忠 **+3** ＋ 90 天冷却；留痕。</summary>
        public static void ApplyFailure(Kingdom kingdom, KingdomState state, Clan challenger, string why)
        {
            var ruler = kingdom?.RulingClan;
            if (challenger == null || state == null) return;

            if (ruler?.Leader != null && challenger.Leader != null)
                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                    ruler.Leader, challenger.Leader, -FailureRelationPenalty, true);

            StateManager.AddDisloyalty(state, challenger.StringId, FailureDisloyalty,
                "obedience_reason_abdication_failed");

            state.AbdicationDay = RoundtableEngine.CurrentDay;
            state.AbdicationSucceeded = false;

            RoundtableDiagnostics.LogError(
                $"[政体·逼宫·失败] {kingdom.Name}：{challenger.Name} 逼宫失败（{why}）"
                + $"⇒ 关系 −{FailureRelationPenalty}（血仇）、不忠 +{FailureDisloyalty:F0}、冷却 {FailureCooldownDays} 天");
        }

        /// <summary>
        /// **玩家是君主时才走这里**：不代决 —— 弹确认页「退位／抗拒」。
        /// 抗拒 ⇒ 消耗影响力硬顶（够 ⇒ 逼宫失败、发起方按失败重罚；不够 ⇒ 只能退位）。
        /// </summary>
        private static void AskPlayerRuler(Kingdom kingdom, KingdomState state, Clan challenger, Clan newRuler, string why)
        {
            int resistCost = ResistInfluenceCost(kingdom);
            float myInfl = kingdom.RulingClan.Influence;
            bool canResist = myInfl >= resistCost;

            RoundtableDiagnostics.Log(
                $"[政体·逼宫] {kingdom.Name}：{challenger.Name} 逼宫（{why}）⇒ **玩家是君主**，已挂起等裁决"
                + $"（抗拒需影响力 {resistCost:F0}，现有 {myInfl:F0}）");

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 逼宫 · 定抉择", "Privy Council - the throne is challenged"),
                HeadLine = Localizer.Pick(
                    $"{challenger.Name} 逼宫（{why}）⇒ 新君将立 {newRuler.Name}。"
                    + $"退位＝体面下台（保留家族与封地）；抗拒＝耗影响力 {resistCost:F0} 硬顶（现有 {myInfl:F0}）。",
                    $"{challenger.Name} challenges the throne ({why})."),
                Items = new List<M2ChoiceItem>
                {
                    new M2ChoiceItem("abdicate",
                        Localizer.Pick("退位", "Abdicate"),
                        Localizer.Pick("体面下台，保留家族与封地", "Step down gracefully"),
                        true, null,
                        Localizer.Pick("旧君私盟当场清零（无背盟惩罚）。", "Old pacts dissolve without penalty.")),
                    new M2ChoiceItem("resist",
                        Localizer.Pick("抗拒", "Resist"),
                        Localizer.Pick($"耗影响力 {resistCost:F0} 硬顶逼宫", $"Spend {resistCost:F0} influence"),
                        canResist, canResist ? null : Localizer.Pick("影响力不足 ⇒ 只能退位", "Not enough influence"),
                        Localizer.Pick("成功 ⇒ 逼宫者按失败重罚（关系 −100 血仇）；失败 ⇒ 照样退位且代价加倍。",
                                       "Success punishes the challenger; failure means abdication anyway.")),
                },
                PrimaryLabel = Localizer.Pick("裁决", "Decide"),
                LogTag = "[逼宫]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == "resist" && canResist)
                    {
                        kingdom.RulingClan.Influence -= resistCost;   // 硬顶成本
                        ApplyFailure(kingdom, state, challenger,
                            Localizer.Pick($"被玩家以影响力 {resistCost:F0} 硬顶", "the player resisted"));
                        GraceEngine.Announce(Localizer.Pick(
                            $"[逼宫] 君主硬顶成功（耗影响力 {resistCost:F0}）：{challenger.Name} 逼宫失败、关系 −{FailureRelationPenalty}",
                            $"[Abdication] The ruler resisted; the challenger is punished"));
                    }
                    else
                    {
                        Execute(kingdom, state, challenger, newRuler, why, false);
                    }
                },
                OnCancel = () => { },   // ESC ＝ 暂不裁决（下次判定再来）
            });
        }

        /// <summary>**抗拒成本**：与本次逼宫票面规模成比例（发起方影响力 ×2，下限 500）—— 强者逼宫更难硬顶。</summary>
        public static int ResistInfluenceCost(Kingdom kingdom)
        {
            float infl = kingdom?.RulingClan?.Influence ?? 0f;
            int cost = (int)Math.Max(500f, infl * 0.5f);
            return cost;
        }

        /// <summary>
        /// **玩家主动退位**（全档可用）：**与逼宫走同一条换君通道**（`ChangeRulingClanAction`），
        /// 旧君私盟同样**当场清零无惩罚**（用户#7 的口径对主动退位一并适用）。
        ///
        /// ⚠️ **登记**：DLL 里确有 `AbdicateTheThrone`／`IsPlayerKingdomAbdicationPossible`，但**不在 `Kingdom` 上**
        /// （编译实证"Kingdom 未包含该定义"）⇒ 宿主未定位；本实现改用**已编译通过的原生换君入口**
        /// `ChangeRulingClanAction.Apply(kingdom, newRuler)`（同一份原生流水线，含 `oldRulingClan`／`newRulerClan` 与
        /// `OnRulingClanChanged` 广播）——**待实测**换君后的界面/资格一致性（变更案 §12.5）。
        /// </summary>
        public static bool PlayerAbdicate(Kingdom kingdom, Clan newRuler)
        {
            try
            {
                if (kingdom?.RulingClan == null || kingdom.RulingClan != Clan.PlayerClan) return false;
                if (newRuler == null || newRuler == kingdom.RulingClan || newRuler.Leader == null) return false;

                var oldClan = kingdom.RulingClan;
                int dissolved = RoundtableEngine.DissolveAllPactsOfClan(RoundtableEngine.GetOrCreateState(kingdom), oldClan);

                ChangeRulingClanAction.Apply(kingdom, newRuler);

                var st = RoundtableEngine.GetOrCreateState(kingdom);
                st.AbdicationDay = RoundtableEngine.CurrentDay;
                st.AbdicationSucceeded = true;
                st.DominanceDays = 0;

                RoundtableDiagnostics.LogError(
                    $"[政体·退位] {kingdom.Name}：**玩家主动退位** ⇒ 新君 {newRuler.Name}"
                    + (dissolved > 0 ? $"｜旧君私盟当场解除 {dissolved} 份（无背盟惩罚）" : ""));
                GraceEngine.Announce(Localizer.Pick(
                    $"[退位] {kingdom.Name}：你让位给 {newRuler.Name}", ""));
                return true;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[政体·退位] 玩家主动退位异常：{ex.GetType().Name}: {ex.Message}");
                return false;
            }
        }
    }
}
