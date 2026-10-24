using System;
using System.Collections.Generic;
using System.Linq;
using CalradiaRoundtable.Models;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **专制独有机制 · 皇室吸纳**（**2026-10-04 用户设计**；见 `docs/design/变更案-2026-10-04-政体大修.md` §八）。
    ///
    /// **一给一取**：既有"赐婚·嫁女"是皇室**失去**一名女性（原生从夫居，她入对方家族）；
    /// 吸纳是反过来的——把封臣家的未婚男女**吸进皇室**：皇室**＋1 人**，对方家**−1 人**。
    /// 用户原话："专制政体不止可以让其他封臣家族的男性入赘，也可以外娶，**走入赘的同一个通道**。"
    ///
    /// **同一通道**（本文件刻意**不另写一套**）：
    ///   · 候选＝`FindEligible`／`StillEligible`（与嫁女同源）；
    ///   · 成婚＋**归宗**＝`Marry(royal, outsider, receiver: RulingClan)` —— 它内部已"两位都落在接收方"，
    ///     并跳过族长（`h.Clan?.Leader == h` 不动）⇒ **归宗方向由它一手包办**（原计划的"抽 `MigrateHero` 共用"
    ///     经核对**不必要**：`Marry` 就是那条通道本身）；
    ///   · 意愿＝`MatchWillingness.Score`（与嫁女同式）；
    ///   · 婉拒＝`NoteRefusal`（**唯一落点**：AI 婉拒 与 "玩家婉拒"回调共用 ⇒ 数值不会两套）。
    ///
    /// **只存在于专制**：读 `GovernmentProfile.RoyalIntakeEnabled`（档案字段，不按枚举名写死）。
    ///
    /// **数值（用户六条裁决 · 2026-10-04）**：关系 **+30**／君恩 **+3**（高于嫁女的 +20/+2 ——
    /// "皇室血脉中从此有对方家族血脉"＝荣恩）；婉拒 ⇒ 关系 **−30** ＋ 不忠 **+2**（"回绝皇室赐婚
    /// 在封建专制政治下等于宣告不忠"）；冷却 **84 天（＝一年一次）**；门第闸 **Tier ≥ 2**。
    /// </summary>
    public static partial class MatchmakingEngine
    {
        // ── 数值（**单一数据源**：界面文案也读这里）─────────────────────────────

        /// <summary>吸纳冷却（天）：**84 ＝ 一年一次**（用户裁决；玩家君主与 AI 君主共用同一个国级键）。</summary>
        public const int IntakeCooldownDays = 84;

        /// <summary>门第闸：目标家族 `Tier ≥ 2`（防"把平民吸进皇室"——吸纳是大族级的荣恩）。</summary>
        public const int IntakeMinTier = 2;

        /// <summary>目标家族与君主的关系下限（沿用嫁女门槛 ≥ 0）。</summary>
        public const int IntakeMinRelation = 0;

        /// <summary>成事：**对方家族 ↔ 君主** 关系 +30（高于嫁女的 +20）。</summary>
        public const int IntakeRelationGain = 30;

        /// <summary>成事：**君恩 +3** 记在**对方家族**（高于嫁女的 +2）。</summary>
        public const float IntakeRoyalFavor = 3f;

        /// <summary>成事：**被选者本人 ↔ 君主** 关系 +10（本人从此是皇室成员）。</summary>
        public const int IntakeChosenRelationGain = 10;

        /// <summary>婉拒：两家族长关系 **−30**（用户："至少 −30"）。</summary>
        public const int IntakeRefusalRelationPenalty = 30;

        /// <summary>婉拒：对方家族**不忠 +2**（用户："等于宣告不忠"——与既有褫夺门槛链联动）。</summary>
        public const float IntakeRefusalDisloyaltyGain = 2f;

        /// <summary>不忠流水的 Localizer 键（`StateManager.AddDisloyalty` 的唯一入口要用键）。</summary>
        public const string IntakeRefusalReasonKey = "obedience_reason_royal_intake_refused";

        /// <summary>吸纳方向：**入赘**（封臣家男性 → 皇室）／**外娶**（封臣家女性 → 皇室）。</summary>
        public enum IntakeDirection
        {
            /// <summary>入赘：他家男丁进皇室（娶皇室未婚女性）。</summary>
            AbsorbMale = 0,
            /// <summary>外娶：他家女子进皇室（嫁皇室未婚男性）。</summary>
            AbsorbFemale = 1,
        }

        /// <summary>方向的中文名（日志与界面共用；英文走 `Localizer.Pick` 的第二个参数）。</summary>
        public static string IntakeDirectionName(IntakeDirection dir)
            => dir == IntakeDirection.AbsorbMale ? "入赘" : "外娶";

        // ── 开关与冷却 ──────────────────────────────────────────────────

        /// <summary>本机制是否可用：**案一开关开着 且 该国政体是专制**（档案字段）。</summary>
        public static bool IntakeEnabled(Kingdom kingdom)
            => Enabled && kingdom != null && RoundtableEngine.GetGovernment(kingdom).RoyalIntakeEnabled;

        /// <summary>冷却是否已过（84 天；从未用过 ⇒ 可以）。</summary>
        public static bool IsIntakeDue(Kingdom kingdom, KingdomState state)
            => AiActionLedger.IsDue(state?.AiActions, kingdom?.StringId,
                                    AiActionLedger.RoyalIntake, RoundtableEngine.CurrentDay, IntakeCooldownDays);

        /// <summary>冷却剩余天数（0 ＝ 可用；从未用过 ⇒ 0 —— 既有 `AiActionLedger.LastDay` 以 −1 表示"无记录"）。</summary>
        public static int IntakeCooldownLeft(Kingdom kingdom, KingdomState state)
        {
            int last = AiActionLedger.LastDay(state?.AiActions, kingdom?.StringId, AiActionLedger.RoyalIntake);
            if (last < 0) return 0;
            int left = IntakeCooldownDays - (RoundtableEngine.CurrentDay - last);
            return left > 0 ? left : 0;
        }

        // ── 候选挑选（带闸；界面与 AI 共用同一份判据）────────────────────────

        /// <summary>
        /// **皇室这一侧**候选：未婚、适龄、指定性别、**非族长**；**先老后小**（与 AI 嫁女同口径：
        /// 皇室婚配的既有规矩是"先老后小／30 岁前必嫁"，吸纳沿用同一套排序，免得两处口味不同）。
        /// </summary>
        private static Hero PickRoyal(Clan ruling, bool wantFemale)
            => ruling?.Heroes?
                .Where(h => h != null && h.IsAlive && h.Spouse == null && h.Age >= AdultAge
                            && h.IsFemale == wantFemale && h != ruling.Leader)
                .OrderByDescending(h => h.Age)
                .FirstOrDefault();

        /// <summary>
        /// **封臣家这一侧**候选：未婚、适龄、指定性别，且**走得了**（见 <see cref="IsSafeToLeave"/>）；
        /// **取最有分量者**（吸纳的本意就是"汲取人才与血脉"）。
        /// </summary>
        private static Hero PickOutsider(Clan target, bool wantFemale)
            => target?.Heroes?
                .Where(h => h != null && h.IsAlive && h.Spouse == null && h.Age >= AdultAge
                            && h.IsFemale == wantFemale && IsSafeToLeave(target, h))
                .OrderByDescending(h => h.Level)   // "分量"用 `Hero.Level`（与 ClanMeetingUI/Engine 的既有口径一致）
                .FirstOrDefault();

        /// <summary>
        /// **走得了吗**（两道防 NRE 的硬闸，2026-10-04 登记）：
        /// ① **族长永不迁**（沿用 2026-09-26 立族规则：族长一走 ⇒ 源家族当场空首领 ⇒ 原版 NRE）；
        /// ② **男丁不是"最后一个成年男丁"**（迁走他，源家族至少还留得下一位成年领主）。
        /// </summary>
        private static bool IsSafeToLeave(Clan source, Hero hero)
        {
            if (source == null || hero == null) return false;
            if (source.Leader == hero) return false;
            if (hero.IsFemale) return true;
            return source.Heroes != null
                && source.Heroes.Any(h => h != null && h != hero && h.IsAlive && !h.IsFemale && h.Age >= AdultAge);
        }

        private static bool PickPair(Kingdom kingdom, Clan target, IntakeDirection dir,
            out Hero royal, out Hero outsider)
        {
            royal = null;
            outsider = null;
            if (kingdom?.RulingClan == null || target == null) return false;

            bool royalFemale = dir == IntakeDirection.AbsorbMale;   // 入赘 ⇒ 皇室出女；外娶 ⇒ 皇室出男
            royal = PickRoyal(kingdom.RulingClan, royalFemale);
            outsider = PickOutsider(target, !royalFemale);
            return royal != null && outsider != null;
        }

        /// <summary>
        /// 硬闸（界面置灰与 AI 过滤共用）：开关／对象／门第／关系／双方都要有人。
        /// <paramref name="reason"/> 为 null ⇒ 通过。
        /// </summary>
        public static bool CanIntake(Kingdom kingdom, Clan target, IntakeDirection dir, out string reason)
        {
            reason = null;
            if (!IntakeEnabled(kingdom) || kingdom?.RulingClan == null) { reason = Localizer.Pick("吸纳不可用（非专制／未启用）", "Intake unavailable"); return false; }
            if (target == null) { reason = Localizer.Pick("目标家族不存在", "No such house"); return false; }
            if (target == kingdom.RulingClan) { reason = Localizer.Pick("本国君主家不用吸纳", "The ruling house needs none"); return false; }
            if (target.Leader == null) { reason = Localizer.Pick("他家已无族长", "No leader"); return false; }
            if (target.Tier < IntakeMinTier) { reason = Localizer.Pick($"门第不足（{target.Tier} < {IntakeMinTier}）", $"Tier too low ({target.Tier} < {IntakeMinTier})"); return false; }

            int rel = kingdom.RulingClan.GetRelationWithClan(target);
            if (rel < IntakeMinRelation) { reason = Localizer.Pick($"关系不足（{rel} < {IntakeMinRelation}）", $"Relation too low ({rel} < {IntakeMinRelation})"); return false; }

            if (!PickPair(kingdom, target, dir, out _, out _))
            {
                reason = dir == IntakeDirection.AbsorbMale
                    ? Localizer.Pick("皇室无适龄未婚女性／他家无适龄未婚男丁（或那人走不得）", "No eligible pair")
                    : Localizer.Pick("皇室无适龄未婚男性／他家无适龄未婚女子（或那人走不得）", "No eligible pair");
                return false;
            }
            return true;
        }

        /// <summary>
        /// 被选方是否愿意（同嫁女的意愿式；<paramref name="will"/> 供界面显示"会婉拒"）。
        /// **界面向导与 AI 路径共用**这一份 ⇒ 界面上写的意愿与 AI 实际用的判据永远是同一个数。
        /// </summary>
        public static bool WouldAccept(Kingdom kingdom, Clan target, Hero royal, Hero outsider, out int will)
        {
            will = 0;
            if (kingdom?.RulingClan == null || target?.Leader == null || royal == null || outsider == null) return false;
            will = MatchWillingness.Score(
                kingdom.RulingClan.GetRelationWithClan(target), royal.Age, outsider.Age,
                kingdom.RulingClan.Tier, target.Tier, 0);
            return MatchWillingness.IsWilling(will);
        }

        /// <summary>**界面向导用**：他家可被吸纳的候选（已过闸；按分量降序 —— 与 AI 挑人同一份判据）。</summary>
        public static List<Hero> IntakeCandidates(Clan target, IntakeDirection dir)
        {
            bool wantFemale = dir == IntakeDirection.AbsorbFemale;   // 外娶 ⇒ 他家出女
            if (target?.Heroes == null) return new List<Hero>();
            return target.Heroes
                .Where(h => h != null && h.IsAlive && h.Spouse == null && h.Age >= AdultAge
                            && h.IsFemale == wantFemale && IsSafeToLeave(target, h))
                .OrderByDescending(h => h.Level)   // 同 `PickOutsider`：分量用等级
                .ToList();
        }

        /// <summary>**界面向导用**：皇室这一侧的那一位（入赘 ⇒ 皇室女；外娶 ⇒ 皇室男；先老后小）。</summary>
        public static Hero RoyalForIntake(Kingdom kingdom, IntakeDirection dir)
            => kingdom?.RulingClan == null ? null : PickRoyal(kingdom.RulingClan, dir == IntakeDirection.AbsorbMale);

        // ── 执行（唯一落点：AI 即时落账 与 "玩家应允"回调共用）────────────────

        /// <summary>
        /// **吸纳落账**：复核 ⇒ 成婚＋归宗（`Marry`，含族长保护与"两位都落在接收方"）⇒ 关系／君恩／冷却／留痕。
        /// 返回 true ＝ 真的办成了（任何一步未过都如实留痕、不落账）。
        /// </summary>
        public static bool ApplyIntake(Kingdom kingdom, KingdomState state, Clan target, Hero royal, Hero outsider)
        {
            if (kingdom?.RulingClan == null || state == null || target == null) return false;

            // 复核（等答复期间局面会变：人死了／成婚了／改宗了）
            // **2026-10-24**：`StillEligible` 已不再按族长身份排除（联姻侧改为"只拦被迁出的一方"），
            // 但**吸纳是"把 outsider 迁进皇室"** ⇒ 迁出方是族长时一律不办
            // （沿用 2026-09-26 立族规则：族长一走 ⇒ 源家族当场空首领）。
            if (!StillEligible(royal) || !StillEligible(outsider)
                || IsLeaderOfHisClan(royal) || IsLeaderOfHisClan(outsider)
                || royal.Clan != kingdom.RulingClan || outsider.Clan != target)
            {
                RoundtableDiagnostics.LogError(
                    $"[吸纳] 复核未过 ⇒ 本次不落账：{royal?.Name}／{outsider?.Name}（{target.Name}）");
                return false;
            }

            // 成婚 ＋ 归宗：**同一份 Marry**（receiver ＝ 皇室 ⇒ 对方那位进皇室；族长会被它跳过）
            if (!Marry(royal, outsider, kingdom.RulingClan))
            {
                // **成婚未成也记冷却**（**2026-10-05 读日志揪出**）：同一对被原生拒绝后**天天重试**
                //   ⇒ 日志里同一行刷到 73 次（"瓦拉 × 拉塔戈斯特"）。成婚不成＝这次没办成，
                //   但**按下一次冷却**才不会每天空转（冷却走 `AiActionLedger.RoyalIntake` 同一把尺）。
                AiActionLedger.Note(state.AiActions, kingdom.StringId, AiActionLedger.RoyalIntake, RoundtableEngine.CurrentDay);
                RoundtableDiagnostics.LogError(
                    $"[吸纳] 成婚未成 ⇒ 本次不落账（已记冷却 {IntakeCooldownDays} 天）："
                    + $"{royal.Name} × {outsider.Name}（{target.Name}）");
                return false;
            }

            var ruler = kingdom.RulingClan.Leader;
            if (ruler != null) ChangeRelationSafe(ruler, target.Leader, IntakeRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, target.StringId, (int)IntakeRoyalFavor, RoundtableEngine.CurrentDay);
            if (ruler != null) ChangeRelationSafe(ruler, outsider, IntakeChosenRelationGain);

            AiActionLedger.Note(state.AiActions, kingdom.StringId, AiActionLedger.RoyalIntake, RoundtableEngine.CurrentDay);

            string dirName = IntakeDirectionName(outsider.IsFemale ? IntakeDirection.AbsorbFemale : IntakeDirection.AbsorbMale);
            RoundtableDiagnostics.Log(
                $"[吸纳] {kingdom.Name} 君主 {ruler?.Name} 收纳 {target.Name} 的 {outsider.Name}（{dirName}，与皇室 {royal.Name} 成婚）"
                + $"｜关系 +{IntakeRelationGain}｜君恩 +{IntakeRoyalFavor:F0}｜本人关系 +{IntakeChosenRelationGain}");

            if (kingdom == Clan.PlayerClan?.Kingdom)
            {
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    $"[吸纳] {target.Name} 的 {outsider.Name} 入皇室（{dirName}）：关系 +{IntakeRelationGain}、君恩 +{IntakeRoyalFavor:F0}",
                    $"[Intake] {outsider.Name} of {target.Name} joined the royal house"));
            }
            return true;
        }

        /// <summary>
        /// **婉拒落账**（**唯一落点**：AI 婉拒 与 "玩家婉拒"回调共用）：
        /// 关系 **−30**（两家族长之间）＋ 对方家族**不忠 +2**（"回绝皇室赐婚＝宣告不忠"）。
        /// </summary>
        public static void NoteRefusal(Kingdom kingdom, KingdomState state, Clan target, string who)
        {
            if (kingdom?.RulingClan == null || target == null) return;

            var ruler = kingdom.RulingClan.Leader;
            if (ruler != null && target.Leader != null)
                ChangeRelationSafe(ruler, target.Leader, -IntakeRefusalRelationPenalty);

            if (state != null)
            {
                StateManager.AddDisloyalty(state, target.StringId, IntakeRefusalDisloyaltyGain,
                    IntakeRefusalReasonKey);
                // 拒受皇室 ＝ 一次动作（记入冷却：**不再天天逼问** —— 每天重问一次会把"重罚"变成骚扰）
                AiActionLedger.Note(state.AiActions, kingdom.StringId, AiActionLedger.RoyalIntake, RoundtableEngine.CurrentDay);
            }

            RoundtableDiagnostics.Log(
                $"[吸纳] {who}（{target.Name}）婉拒皇室吸纳：关系 −{IntakeRefusalRelationPenalty}、不忠 +{IntakeRefusalDisloyaltyGain:F1}");

            if (kingdom == Clan.PlayerClan?.Kingdom)
            {
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    $"[吸纳] {target.Name} 婉拒皇室吸纳：关系 −{IntakeRefusalRelationPenalty}、不忠 +{IntakeRefusalDisloyaltyGain:F0}",
                    $"[Intake] {target.Name} declined the royal intake"));
            }
        }

        // ── AI 君主自动用（每日，一处调用）──────────────────────────────────

        /// <summary>
        /// **AI 君主的每日尝试**（由 `StateManager` 每日管线调用一次；与 AI 嫁女／做媒同一挂点）。
        /// 口径：
        ///   · **玩家当君主的国不代决**（"玩家所在的国不代决"——玩家走御前会议 → 恩典 → 吸纳）；
        ///   · 冷却 84 天内不再动作（**成事与婉拒都记冷却**：婉拒后不再天天逼问）；
        ///   · 方向：**先试入赘、再试外娶**（入赘进的是领主／战力，收益更实，且是用户点名的那一手）；
        ///   · 选家：门第高 ＞ 影响力高 ＞ **关系冷**（拉拢性质，与 AI 嫁女的"选冷门家"同构）；
        ///   · 目标是**玩家家族** ⇒ **交 `ConsentAsk` 问玩家**（不代决；冷却在询问时记下）。
        /// </summary>
        public static void TryAutoIntake(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            if (!IntakeEnabled(kingdom)) return;
            if (kingdom.RulingClan == null || kingdom.RulingClan == Clan.PlayerClan) return;
            if (!IsIntakeDue(kingdom, state)) return;

            foreach (var dir in new[] { IntakeDirection.AbsorbMale, IntakeDirection.AbsorbFemale })
            {
                var best = kingdom.Clans?
                    .Where(c => c != null && c != kingdom.RulingClan && CanIntake(kingdom, c, dir, out _))
                    .OrderByDescending(c => c.Tier)
                    .ThenByDescending(c => c.Influence)
                    .ThenBy(c => kingdom.RulingClan.GetRelationWithClan(c))
                    .FirstOrDefault();
                if (best == null) continue;

                if (!PickPair(kingdom, best, dir, out var royal, out var outsider)) continue;

                // 玩家家族 ⇒ 问玩家（跨家族施加 ⇒ 走《否决权》§一"施加必过闸"）
                if (best == Clan.PlayerClan)
                {
                    string dirName = IntakeDirectionName(dir);
                    string verb = dir == IntakeDirection.AbsorbMale ? "入赘" : "外娶";
                    UI.ConsentAsk.Enqueue(new UI.ConsentAsk.Ask
                    {
                        Kind = ConsentEngine.RequestKind.RoyalIntake,
                        From = kingdom.RulingClan,
                        To = best,
                        LogTag = "[吸纳]",
                        HeadLine = Localizer.Pick(
                            $"{kingdom.Name} 的君主 {kingdom.RulingClan.Leader?.Name} 指名要你家的 {outsider.Name}（{outsider.Age:F0} 岁）进皇室（{dirName}，与 {royal.Name} 成婚）。",
                            $"{kingdom.Name}'s ruler wants {outsider.Name} of your house to join the royal clan."),
                        AcceptHint = Localizer.Pick(
                            $"同意：{outsider.Name} 入皇室｜关系 +{IntakeRelationGain}、君恩 +{IntakeRoyalFavor:F0}、本人 +{IntakeChosenRelationGain}",
                            $"Accept: {outsider.Name} joins the royal clan"),
                        RefuseHint = Localizer.Pick(
                            $"婉拒：关系 −{IntakeRefusalRelationPenalty}、不忠 +{IntakeRefusalDisloyaltyGain:F0}（＝宣告不忠）",
                            $"Decline: relation -{IntakeRefusalRelationPenalty}, disloyalty +{IntakeRefusalDisloyaltyGain:F0}"),
                        RefuseRelation = 0,   // 后果全在 OnRefuse（−30 与不忠 +2 走同一个唯一落点）
                        OnAccept = () => ApplyIntake(kingdom, state, best, royal, outsider),
                        OnRefuse = () => NoteRefusal(kingdom, state, best, "你"),
                    });
                    // 已问过 ⇒ 记冷却（防未表态期间每日重复入队）
                    AiActionLedger.Note(state.AiActions, kingdom.StringId, AiActionLedger.RoyalIntake, RoundtableEngine.CurrentDay);
                    return;
                }

                // AI 家：先问意愿（不过 ⇒ 重罚落账，且**记冷却**（不再天天逼问），本日收手）
                if (!WouldAccept(kingdom, best, royal, outsider, out int will))
                {
                    NoteRefusal(kingdom, state, best,
                        $"意愿 {will} < 0 ⇒ {best.Name}");
                    return;
                }

                if (ApplyIntake(kingdom, state, best, royal, outsider)) return;
            }
        }
    }
}
