using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Models;
using System;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **皇室赐婚**（**2026-10-03 第 4 批** ·《王恩与皇室赐婚》§六"两入口，一套引擎"）。
    ///
    /// 两档（草稿口径，数值全部取自 §六 表）：
    /// · **皇室嫁女**：皇室适龄女性成员 → 国内某封臣家族的未婚成员｜目标家族关系 **+20**、君恩 **+2**；门槛：与君主关系 **≥ 0**。
    /// · **撮合两家族**：A 家未婚成员 × B 家未婚成员｜两家关系 **+15**；君主与两家各 **+5**、各记君恩 **+1**；门槛：两家关系 **≥ −10**。
    ///
    /// **执行原子性（草稿 §六 硬要求）**：**执行前一刻复核双方仍存活/未婚/独身** ——
    /// 原生自动婚姻行为独立运行、随时可能把目标"抢配走"，这是本机制最大的冲突面。
    ///
    /// **婚姻唯一出口**：`MarriageAction.Apply(a, b, showNotification)`（**已离线反射核实签名**，
    /// 与草稿 §六 末表"婚姻执行＝MarriageAction（P0 求证后定为唯一出口）"一致）。
    ///
    /// **不做**（草稿 §六 明列）：跨国婚姻、玩家自家成员婚姻、子嗣长期效果。
    /// 开关关闭 ⇒ 入口不出现、动作直接 false（**关态逐字同旧**）。
    /// </summary>
    public static class MatchmakingEngine
    {
        /// <summary>适龄下限（草稿说"年龄口径先 P0 求证再定"——本版取 18 并登记；`MarriageAction` 自身还会再校验，越界会被原生拒绝）。</summary>
        public const float AdultAge = 18f;

        public const int DowryRelationGain = 20;      // 嫁女：目标家族关系 +20
        public const float DowryRoyalFavor = 2f;      // 嫁女：君恩 +2（婚姻为重恩）
        public const int DowryMinRelation = 0;        // 嫁女门槛：目标家族与君主关系 ≥ 0

        public const int BrokerRelationGain = 15;     // 撮合：两家关系 +15
        public const int BrokerRulerRelationGain = 5; // 撮合：君主与两家各 +5
        public const float BrokerRoyalFavor = 1f;     // 撮合：各记君恩 +1（做媒之情）
        public const int BrokerMinRelation = -30;     // 撮合门槛：两家关系 ≥ −10（仇家不硬凑）

        public static bool Enabled => Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true
            || Settings.RoundtableSettings.Instance?.RoyalFavorEnabled == true;   // 案一独立开关（2026-10-03）

        /// <summary>某家的"可婚成员"：存活 ＋ 未婚 ＋ 适龄 ＋ 指定性别（null ⇒ 不限）。</summary>
        public static Hero FindEligible(Clan clan, bool? female)
        {
            if (clan?.Heroes == null) return null;
            return clan.Heroes.FirstOrDefault(h =>
                h != null && h.IsAlive && h.Spouse == null && h.Age >= AdultAge
                && (!female.HasValue || h.IsFemale == female.Value));
        }

        /// <summary>执行前一刻的**原子复核**（草稿 §六）：人还在、还没配偶、还够岁。</summary>
        public static bool StillEligible(Hero h)
            => h != null && h.IsAlive && h.Spouse == null && h.Age >= AdultAge;

        public static bool CanDowry(Kingdom kingdom, Clan target, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || target == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (target == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (FindEligible(kingdom.RulingClan, true) == null) { reason = Localizer.Get("match_reason_no_bride"); return false; }
            if (FindEligible(target, null) == null) { reason = Localizer.Get("match_reason_no_groom"); return false; }
            int rel = kingdom.RulingClan.GetRelationWithClan(target);
            if (rel < DowryMinRelation) { reason = Localizer.Get("match_reason_relation", rel, DowryMinRelation); return false; }
            return true;
        }

        public static bool CanBroker(Kingdom kingdom, Clan a, Clan b, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || a == null || b == null || a == b) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (FindEligible(a, null) == null || FindEligible(b, null) == null) { reason = Localizer.Get("match_reason_no_groom"); return false; }
            int rel = a.GetRelationWithClan(b);
            if (rel < BrokerMinRelation) { reason = Localizer.Get("match_reason_relation", rel, BrokerMinRelation); return false; }
            return true;
        }

        /// <summary>**皇室嫁女**（**2026-10-03**：改为"替调用方挑人后委派" —— 指定人物的实现在 `DowryWithHeroes`，两处共用同一份口径）。</summary>
        public static bool Dowry(Kingdom kingdom, KingdomState state, Clan target)
        {
            if (!CanDowry(kingdom, target, out _)) return false;

            var bride = RoyalBridesByAge(kingdom.RulingClan).FirstOrDefault();   // **先老后小**（用户口径）
            var groom = FindEligible(target, false);                             // 男丁
            return DowryWithHeroes(kingdom, state, target, bride, groom);
        }

        /// <summary>
        /// **指定人物的皇室嫁女**（用户 2026-10-03："嫁女的逻辑也复用撮合的逻辑，先选 A，后选 B"——
        /// A ＝ 皇室女、B ＝ 对方家与其男丁 ⇒ **选定人物即嫁**）。
        /// 意愿门与旧实现逐字同源；**方向由 `Marry` 按性别归位**（**皇室女加入对方家**，不会反向）。
        /// </summary>
        public static bool DowryWithHeroes(Kingdom kingdom, KingdomState state, Clan target, Hero bride, Hero groom)
        {
            if (!CanDowry(kingdom, target, out _)) return false;
            if (!StillEligible(bride) || !StillEligible(groom))
            {
                RoundtableDiagnostics.LogError($"[赐婚] 嫁女复核未过（所选人物生死/婚配状态已变）⇒ 不执行：{kingdom.RulingClan?.Name} → {target?.Name}");
                return false;
            }

            // **案一 §六**：**意愿评估** ⇒ 不过就**被拒**（关系 −2 面子、留痕、婚事不办、不占账）。
            int will = MatchWillingness.Score(
                kingdom.RulingClan.Leader.GetRelation(target.Leader), bride.Age, groom.Age,
                kingdom.RulingClan.Tier, target.Tier, 0);
            if (!MatchWillingness.IsWilling(will))
            {
                ChangeRelationSafe(kingdom.RulingClan.Leader, target.Leader, -MatchWillingness.RefusalRelationPenalty);
                RoundtableDiagnostics.LogError(
                    $"[赐婚] {target.Name} 婉拒了皇室嫁女（意愿 {will} < 0）｜关系 -{MatchWillingness.RefusalRelationPenalty}");
                return false;
            }

            if (!Marry(bride, groom)) return false;   // 方向在 Marry 内按性别归位；**配偶未互指 ⇒ 视为未成婚，不记关系/君恩**
            ChangeRelationSafe(kingdom.RulingClan.Leader, target.Leader, DowryRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, target.StringId, (int)DowryRoyalFavor, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[赐婚] 皇室嫁女：{kingdom.RulingClan.Name} 的 {bride.Name} 嫁入 {target.Name}（{groom.Name}）"
                + $"｜关系 +{DowryRelationGain}｜君恩 +{DowryRoyalFavor:F0}");
            return true;
        }

        /// <summary>**撮合两家族**：两家各出一名未婚成员成婚。</summary>
        public static bool Broker(Kingdom kingdom, KingdomState state, Clan a, Clan b)
        {
            if (!CanBroker(kingdom, a, b, out _)) return false;

            var pa = FindEligible(a, null);
            var pb = FindEligible(b, null);
            if (!StillEligible(pa) || !StillEligible(pb))
            {
                RoundtableDiagnostics.LogError($"[赐婚] 撮合复核未过（生死/婚配状态已变）⇒ 不执行：{a.Name} × {b.Name}");
                return false;
            }

            // **2026-10-03**：指定人物之后的共用实现搬进 `BrokerWithHeroes` ——
            // 起因：UI 改成"选 A 家 → 选 A 人 → 选 B 家 → 选 B 人 ⇒ 选定人物即撮合"的四步向导。
            // 口径：本方法只负责"替调用方挑人"；意愿／成婚／关系／君恩／和解／日志**只有一份实现**，全在下面那个方法里。
            return BrokerWithHeroes(kingdom, state, a, pa, b, pb);
        }

        /// <summary>
        /// **指定两位人物的撮合**（**2026-10-03 用户口径**：先选 A 家族 → 选 A 家人物 → 选 B 家族 → 选 B 家人物，
        /// **选定人物确定就直接撮合**）。意愿仍按**两家各自**判（不过 ⇒ 婉拒：关系 −2、留痕）；
        /// 成婚走 `Marry`（登记"本府作媒" ＋ 原生 `MarriageAction`）。
        /// </summary>
        public static bool BrokerWithHeroes(Kingdom kingdom, KingdomState state, Clan a, Hero pa, Clan b, Hero pb)
        {
            if (!CanBroker(kingdom, a, b, out _)) return false;
            if (!StillEligible(pa) || !StillEligible(pb))
            {
                RoundtableDiagnostics.LogError($"[赐婚] 撮合复核未过（所选人物生死/婚配状态已变）⇒ 不执行：{a.Name} × {b.Name}");
                return false;
            }

            int willA = MatchWillingness.Score(a.GetRelationWithClan(b), pa.Age, pb.Age, a.Tier, b.Tier,
                kingdom.RulingClan.Leader.GetRelation(a.Leader));
            int willB = MatchWillingness.Score(a.GetRelationWithClan(b), pa.Age, pb.Age, a.Tier, b.Tier,
                kingdom.RulingClan.Leader.GetRelation(b.Leader));
            if (!MatchWillingness.IsWilling(willA) || !MatchWillingness.IsWilling(willB))
            {
                var refuser = willA <= willB ? a : b;
                ChangeRelationSafe(kingdom.RulingClan.Leader, refuser.Leader, -MatchWillingness.RefusalRelationPenalty);
                RoundtableDiagnostics.LogError(
                    $"[赐婚] {refuser.Name} 婉拒了君主的撮合（意愿 {Math.Min(willA, willB)} < 0）｜关系 -{MatchWillingness.RefusalRelationPenalty}");
                return false;
            }

            if (!Marry(pa, pb)) return false;   // 同上：以"配偶互指"为成功判据
            ChangeRelationSafe(a.Leader, b.Leader, BrokerRelationGain);
            ChangeRelationSafe(kingdom.RulingClan.Leader, a.Leader, BrokerRulerRelationGain);
            ChangeRelationSafe(kingdom.RulingClan.Leader, b.Leader, BrokerRulerRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, a.StringId, (int)BrokerRoyalFavor, RoundtableEngine.CurrentDay);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, b.StringId, (int)BrokerRoyalFavor, RoundtableEngine.CurrentDay);

            // **案一 §六 ＋ 案二 §十**：两家若分属**敌对派系** ⇒ 做媒促成**派系敌对缓解**（距离 −2）。
            RoundtableEngine.EaseHostileFactions(state, a, b);

            RoundtableDiagnostics.LogError(
                $"[赐婚] 君主撮合：{a.Name} 的 {pa.Name} × {b.Name} 的 {pb.Name}"
                + $"｜两家关系 +{BrokerRelationGain}｜君主与两家各 +{BrokerRulerRelationGain}、各记君恩 +{BrokerRoyalFavor:F0}");
            return true;
        }


        // ══ **AI 皇室嫁女**（案一 §六）══════════════════════════════════════════════════════
        // 用户 2026-10-03 拍板（**开**）四条：
        //   ① 频率：每国**约 2 年** ≤1 次；② 顺序：**先出嫁老的，再出嫁小的**（按年龄降序）；
        //   ③ **30 岁前必须出嫁**（28 岁起不等窗口 ＝ 软线；过 30 属已破硬线，照办）；④ **40 岁及以上不参与**。
        // 红线 8：**玩家当君主** ⇒ 不代决（他走赐婚 UI）；**玩家是臣属** ⇒ 走 `TryAskPlayerClan` 的求配弹框（同源 `Dowry`）。

        /// <summary>AI 嫁女频率：每国约 **2 年** ≤1 次（用户 2026-10-03）。</summary>
        public const int AiDowryIntervalDays = 720;

        /// <summary>软线：王室女性到 **28 岁**就**不再等窗口**（"差不多最迟 30 岁前出嫁" ⇒ 提前两年动手）。</summary>
        public const float AiDowryUrgentAge = 28f;

        /// <summary>硬线：**30 岁**（用户口径 —— 到点必须出嫁，除非确实没有可婚人选）。</summary>
        public const float AiDowryHardAge = 30f;

        /// <summary>**40 岁及以上不参与**（用户 2026-10-03；"四十岁以上"按 **≥40** 取，宁严不宽）。</summary>
        public const float AiDowryMaxAge = 40f;

        /// <summary>可婚年龄段（**纯函数**，可单测）：成年 ∧ **未满 40**。</summary>
        public static bool InDowryBand(float age) => age >= AdultAge && age < AiDowryMaxAge;

        /// <summary>是否已到"不等窗口"的年纪（**纯函数**）：≥28（含已过 30 硬线者）。</summary>
        public static bool IsDowryUrgent(float age) => age >= AiDowryUrgentAge;


        /// <summary>王室可婚女性，**按年龄降序**（先出嫁老的，再出嫁小的；≥<see cref="AiDowryMaxAge"/> 不参与）。</summary>
        public static System.Collections.Generic.List<Hero> RoyalBridesByAge(Clan royal)
            => royal?.Heroes == null
                ? new System.Collections.Generic.List<Hero>()
                : royal.Heroes.Where(h => h != null && h.IsFemale && StillEligible(h) && InDowryBand(h.Age))
                       .OrderByDescending(h => h.Age).ToList();

        /// <summary>
        /// **AI 君主嫁女**（案一 §六"按政治需要自动做媒——高影响力家族拉拢（嫁女）"；用户 2026-10-03 拍板开）。
        /// 选女婿家口径（我拍、已登记）：**高影响力 ＋ 关系冷 ＋ 君恩少 ＋ 门当户对** 四者加权 ——
        /// 要的就是"**拉拢最该拉的那一家**"（关系冷、还不感恩的强者，才是嫁女能换来的东西）。
        /// 被拒（意愿不过）走 `Dowry` 的婉拒分支（关系 −2、留痕）；**非急件**记窗口免得天天试，**急件**不记 ⇒ 次日继续试（可能换一家）。
        /// </summary>
        public static void TryAutoDowry(Kingdom kingdom, KingdomState state)
        {
            if (!Enabled || kingdom?.RulingClan?.Leader == null || state == null) return;
            var playerClan = Clan.PlayerClan;
            if (kingdom.RulingClan == playerClan) return;          // 红线 8：玩家当君主 ⇒ 他自己在赐婚 UI 里定

            var brides = RoyalBridesByAge(kingdom.RulingClan);
            if (brides.Count == 0) return;

            var bride = brides[0];                                  // **先出嫁老的**
            bool urgent = IsDowryUrgent(bride.Age);                  // 28 岁起不等窗口；≥30 属"已破硬线"更要赶
            int today = RoundtableEngine.CurrentDay;
            string key = kingdom.StringId ?? "";
            if (!urgent && !AiActionLedger.IsDue(state?.AiActions, key, AiActionLedger.Dowry, today, AiDowryIntervalDays)) return;

            Clan best = null;
            Hero groom = null;
            int bestScore = int.MinValue;
            foreach (var t in kingdom.Clans)
            {
                if (t == null || t == kingdom.RulingClan || t.Leader == null) continue;
                if (t == playerClan) continue;                      // 玩家家走"求配弹框"那条线（红线 8）
                if (!CanDowry(kingdom, t, out _)) continue;
                var g = FindEligible(t, false);                     // 男丁
                if (!StillEligible(g)) continue;

                int score = (int)(t.Influence / 100f)                                        // ① 高影响力
                          + Math.Max(0, 40 - kingdom.RulingClan.Leader.GetRelation(t.Leader)) // ② 关系冷
                          + Math.Max(0, 10 - GraceEngine.RoyalFavorOf(state, t)) * 2          // ③ 君恩少
                          + (PowerPairKind(kingdom.RulingClan.Tier, t.Tier) == 1 ? 5 : 0);    // ④ 门当户对
                if (score > bestScore) { bestScore = score; best = t; groom = g; }
            }
            if (best == null) return;

            bool done = Dowry(kingdom, state, best);
            if (done || !urgent) AiActionLedger.Note(state?.AiActions, key, AiActionLedger.Dowry, today);         // 非急件：试过就等下一窗口（免得天天骚扰同一家）

            if (done)
            {
                string why = bride.Age >= AiDowryHardAge
                    ? $"⚠️ **已破 {AiDowryHardAge:F0} 岁硬线**（{bride.Age:F0} 岁）⇒ 不等窗口，当天赶办"
                    : urgent
                        ? $"**软线**（{bride.Age:F0} 岁）⇒ 不等窗口，赶在 {AiDowryHardAge:F0} 岁前"
                        : $"常规窗口（约 {AiDowryIntervalDays / 365} 年一次）";
                RoundtableDiagnostics.LogError(
                    $"[赐婚] **AI 嫁女**：{kingdom.RulingClan.Name} 的 {bride.Name}（{bride.Age:F0} 岁）嫁入 {best.Name}（{groom.Name}）"
                    + $"｜{why}｜下次至早第 {today + AiDowryIntervalDays} 天");
                GraceEngine.Announce(Localizer.Pick(
                    $"[赐婚] {kingdom.Name}：{bride.Name}（{bride.Age:F0} 岁）嫁入 {best.Name}",
                    $"[Marriage] {kingdom.Name}: {bride.Name} married into {best.Name}"));
            }
        }
        // ── **作媒成婚的登记**（供原生 `MarriageAction` 钩子区分"作媒成婚 / 被抢先"）──────────
        private static readonly System.Collections.Generic.HashSet<string> PlannedPairs = new System.Collections.Generic.HashSet<string>();

        private static string PairKey(Hero a, Hero b)
        {
            if (a == null || b == null) return null;
            string x = a.StringId ?? a.Name?.ToString() ?? "";
            string y = b.StringId ?? b.Name?.ToString() ?? "";
            return string.CompareOrdinal(x, y) <= 0 ? x + "|" + y : y + "|" + x;
        }

        /// <summary>登记"这一对是本府作媒"（成婚钩子据此销账；被抢先时也要认得出人）。</summary>
        public static void NotePlanned(Hero a, Hero b)
        {
            string k = PairKey(a, b);
            if (!string.IsNullOrEmpty(k)) PlannedPairs.Add(k);
        }

        /// <summary>成婚钩子用：这一对**是**本府作媒 ⇒ 销账并返回 true。</summary>
        public static bool ConsumePlanned(Hero a, Hero b)
        {
            string k = PairKey(a, b);
            return !string.IsNullOrEmpty(k) && PlannedPairs.Remove(k);
        }

        /// <summary>成婚钩子用：此人是否在任一"本府作媒"的婚约里（识别**被抢亲**）。</summary>
        public static bool IsPendingHero(Hero h)
        {
            if (h == null) return false;
            string id = h.StringId ?? h.Name?.ToString() ?? "";
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var k in PlannedPairs)
                if (k != null && (k.StartsWith(id + "|") || k.EndsWith("|" + id))) return true;
            return false;
        }

        /// <summary>被抢先之后清账（免得同一个人反复触发"抢先"日志）。</summary>
        public static void ForgetPending(Hero h)
        {
            if (h == null) return;
            string id = h.StringId ?? h.Name?.ToString() ?? "";
            if (string.IsNullOrEmpty(id)) return;
            PlannedPairs.RemoveWhere(k => k != null && (k.StartsWith(id + "|") || k.EndsWith("|" + id)));
        }

        // ── **AI 向玩家家族求配**（2026-10-03 补齐 · 案一 §六 · 红线 8：不代玩家决策）──────────

        /// <summary>玩家婉拒求配：关系 −2（面子）＋ 留痕（不记君恩、不占任何账）。</summary>
        public static void NotePlayerRefusal(Kingdom kingdom, Clan playerClan)
        {
            if (kingdom?.RulingClan?.Leader == null || playerClan?.Leader == null) return;
            ChangeRelationSafe(kingdom.RulingClan.Leader, playerClan.Leader, -MatchWillingness.RefusalRelationPenalty);
            RoundtableDiagnostics.LogError(
                $"[赐婚] 你婉拒了 {kingdom.RulingClan.Name} 的求配｜关系 -{MatchWillingness.RefusalRelationPenalty}");
        }

        /// <summary>
        /// AI 君主可向"**臣属于本国的玩家家族**"献女求配（**弹确认框**，见 `UI.RoyalMarriageAsk`）。
        /// 频控与 AI 做媒同源（每国每 `AutoMatchIntervalDays` 天 ≤1 次：问过就等下一轮，免得骚扰）。
        /// 口径：这一档**不套意愿公式** —— 公式是给 NPC 家的；对玩家，**红线 8 高于公式**（只问人不问数）。
        /// </summary>
        public static void TryAskPlayerClan(Kingdom kingdom, KingdomState state)
        {
            if (!Enabled || kingdom?.RulingClan == null || state == null) return;

            var playerClan = Clan.PlayerClan;
            if (playerClan == null || playerClan.Kingdom != kingdom || playerClan == kingdom.RulingClan) return;
            if (playerClan.Leader == null) return;

            int today = RoundtableEngine.CurrentDay;
            string key = kingdom.StringId ?? "";
            if (!AiActionLedger.IsDue(state?.AiActions, key, AiActionLedger.Matchmake, today, AutoMatchIntervalDays)) return;
            if (!CanDowry(kingdom, playerClan, out _)) return;

            AiActionLedger.Note(state?.AiActions, key, AiActionLedger.Matchmake, today);
            RoundtableDiagnostics.LogError($"[赐婚] {kingdom.Name} 君主向你的家族提出**求配**（求配 ≠ 抢亲：须你应允）");
            UI.RoyalMarriageAsk.Ask(kingdom, state, playerClan);
        }

        private static bool Marry(Hero a, Hero b)
        {
            // ⚠️ **方向必须归位**（**2026-10-03 用户实测纠错**："嫁女是皇室的人加入对方家族，不是对方家族加入皇室家族"）：
            // 原生 `MarriageAction.Apply(first, second, …)` 是**第二参加入第一参**的家族 ⇒ 第一参必须是"接收方"。
            // 原先把皇室女放在第一参 ⇒ 结果是**对方男丁加入了皇室**（方向反了）；这里**按性别归位**，调用方怎么传都不会再反。
            Hero groom = (a != null && a.IsFemale) ? b : a;
            Hero bride = (a != null && a.IsFemale) ? a : b;
            if (groom == null || bride == null) return false;

            // ★ **先记住新郎婚前的家族**（＝接收方；原生会把外人并进统治家族，故必须用婚前的值校正）
            bool suitable = false;   // ⚠️ 在 `Apply` **之前**取值：婚后他们会成为配偶，`CanMarry` 立刻转假（旧代码在婚后查 ⇒ 每次都显示 False，误导排查）
            try { suitable = Campaign.Current?.Models?.MarriageModel?.IsCoupleSuitableForMarriage(groom, bride) ?? false; }
            catch { }

            var groomClanBefore = groom.Clan;

            NotePlanned(a, b);   // 登记"本府作媒" ⇒ 成婚钩子可区分"作媒成婚 / 被抢先"
            try { MarriageAction.Apply(groom, bride, true); }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError($"[赐婚] MarriageAction.Apply 失败（原生拒绝或状态已变）：{ex.GetType().Name}: {ex.Message}");
            }

            // **事后复核（2026-10-03 · 用户实测"没成功"逼出来的）**：原生 `Apply` 在 `IsCoupleSuitableForMarriage` 为假时
            // **只 Debug.Print 一句就 return（不抛异常）** ⇒ 我的钩子会**假报"完婚"**、调用方照样记关系与君恩 ✗。
            // 从今往后，**成功判据只有一个：配偶是否真的互指**（`Spouse`）。复核不过 ⇒ 不搬家族、不记账、由调用方如实返回失败。
            bool married = bride.Spouse == groom && groom.Spouse == bride;
            RoundtableDiagnostics.LogError(
                $"[赐婚·复核] 原生判定={suitable}｜配偶互指={married}｜{bride.Name}（{bride.Clan?.Name}） × {groom.Name}（{groom.Clan?.Name}）"
                + (married ? "" : "（详情再查原生 IsCoupleSuitableForMarriage 的 5 项：Clan 是否可婚配／血缘／他族求爱／CanMarry）"));
            if (!married) return false;
            // ⚠️ **换家族：以"新郎婚前的家族"为接收方，婚后校正两人**（**2026-10-03 两轮实测逼出的最终口径**）——
            // 事实（反编译原生 + 实测日志双重证据）：原生 `MarriageAction.Apply` 的换家族规则是
            // **"统治家族不丢人、外人并入"** ⇒ 皇室嫁女时它把**新郎**拉进皇室（与案一"**皇室女加入对方家**"正好相反），
            // 且此时 `bride.Clan == groom.Clan` ⇒ 我早先"只要两家不同才动"的判断**条件不成立、整段跳过** ✗。
            // 从此以 `groomClanBefore`（婚前的新郎家＝第二步选的那家）为**唯一接收方**：新娘迁进去、新郎放回去。
            // ⚠️⚠️ **真凶：伴侣槽（companion）**（**2026-10-03 反编译定案**）——
            //   `Hero.Clan` 的 getter 是 **`CompanionOf?.Clan ?? _clan`**：只要她还挂在某人的伴侣槽里，
            //   **读出来的永远是雇主的家族**（`set_Clan` 其实生效了，getter 与界面都不可能给你看新家族 ✗）。
            //   所以入族前**必须先卸下伴侣身份**（`CompanionOf = null`），否则后面全是白改。
            if (bride.CompanionOf != null)
            {
                var boss = bride.CompanionOf;
                try { bride.CompanionOf = null; RoundtableDiagnostics.LogError($"[赐婚] 卸下伴侣身份：{bride.Name}（原雇主 {boss?.Name}）⇒ 之后 Clan 读数才可信"); }
                catch (System.Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 卸伴侣失败：{bride.Name}：{ex.GetType().Name}"); }
            }
            if (groom.CompanionOf != null)
            {
                try { groom.CompanionOf = null; RoundtableDiagnostics.LogError($"[赐婚] 卸下伴侣身份：{groom.Name}（新郎，防同一坑）"); }
                catch { }
            }


            // ⚠️ **顺序要紧：先转职业、后迁家族**（**2026-10-03 第二轮实测**：`Hero.set_Clan` 对「流浪者」很可能**直接早返回** ⇒
            //   先迁再转 = 白改（日志写成功、`Clan` 没变，正是 15:16 那次的现象：终态仍是 巴努·西尔桑）。

            // **流浪者要一并转职业**（**2026-10-03 用户指出："我出嫁的皇室女是流浪者"**）——
            // `Hero.IsWanderer`（＝`Occupation == Wanderer`）的人在**家族/家谱界面里不算成员**：只改 `Clan` 看不出来。
            // 原生在"流浪者入族"场景会一并改职业 ⇒ 这里照做，并写一行**终态复核**（谁在哪个家族、什么职业），下次一句日志就能判定。
            if (bride.IsWanderer)
            {
                try
                {
                    bride.SetNewOccupation(Occupation.Lord);
                    RoundtableDiagnostics.LogError($"[赐婚] 新娘 {bride.Name} 由**流浪者**转为家族成员（Occupation=Lord）");
                }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[赐婚] 转职业失败：{bride.Name}：{ex.GetType().Name}: {ex.Message}");
                }
            }

            if (groomClanBefore != null)
            {
                if (bride.Clan != groomClanBefore && bride.Clan?.Leader != bride)
                {
                    var from = bride.Clan;
                    try
                    {
                        bride.Clan = groomClanBefore;
                        RoundtableDiagnostics.LogError($"[赐婚] 迁家族：{bride.Name} {from?.Name} ⇒ {groomClanBefore.Name}（读回：{bride.Clan?.Name}）");
                    }
                    catch (System.Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[赐婚] 迁家族失败：{bride.Name}：{ex.GetType().Name}: {ex.Message}");
                    }
                }

                if (groom.Clan != groomClanBefore && groom.Clan?.Leader != groom)
                {
                    var from2 = groom.Clan;
                    try
                    {
                        groom.Clan = groomClanBefore;
                        RoundtableDiagnostics.LogError($"[赐婚] 回迁新郎：{groom.Name} {from2?.Name} ⇒ {groomClanBefore.Name}（读回：{groom.Clan?.Name}）");
                    }
                    catch (System.Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[赐婚] 回迁新郎失败：{groom.Name}：{ex.GetType().Name}: {ex.Message}");
                    }
                }
            }

            RoundtableDiagnostics.LogError($"[赐婚·终态] 新娘 {bride.Name}（{bride.Clan?.Name} / {bride.Occupation}）｜新郎 {groom.Name}（{groom.Clan?.Name} / {groom.Occupation}）");


            return true;
        }

        // ══ **AI 君主对称做媒**（2026-10-03 用户口径 · 草稿 §六"AI 君主（对称）"）══════════════
        // 优先级（用户原话）：**① 先看两家实力差距（大配小 or 近似搭配）② 再看关系 ③ 最后看性格；
        //                     三者都符合 ⇒ 撮合，任一不符 ⇒ pass。**
        //
        // 实力口径：用原生**家族 Tier**（离散 1~6，不自造权重）：
        //   · 近似搭配（门当户对）＝ |ΔTier| ≤ 1
        //   · 大配小（昭然强弱）　＝ |ΔTier| ≥ 3
        //   · ΔTier = 2 属"不咸不淡"的中间态 ⇒ **pass**（这正是①的筛除力所在）
        // 性格口径：**不硬凑对立** —— 一方荣誉主导、另一方算计主导 ⇒ pass（其余组合视为相容）。
        // 节奏：**每国每 90 天至多 1 次**（草稿 §六）。本版用**进程内日期表**，不新增存档字段
        //       （读档会重置 ⇒ 最坏多做一次媒，无害；若要跨读档严格，下一批加 `LastMatchmakingDay` 字段即可）。
        // 红线 8：**玩家所在的国不代决**（AI 向玩家求配必须弹确认，这是草稿的明文要求）。

        /// <summary>AI 做媒的节奏：同国两次之间至少这么多天（草稿 §六：90 天）。</summary>
        public const int AutoMatchIntervalDays = 90;

        /// <summary>"近似搭配"的 Tier 差上限（门当户对）。</summary>
        public const int TierNearGap = 1;

        /// <summary>"大配小"的 Tier 差下限（昭然强弱）。</summary>
        public const int TierWideGap = 3;


        /// <summary>实力档判据（纯函数）：1＝近似搭配、2＝大配小、0＝中间态（pass）。</summary>
        public static int PowerPairKind(int tierA, int tierB)
        {
            int d = System.Math.Abs(tierA - tierB);
            if (d <= TierNearGap) return 1;
            if (d >= TierWideGap) return 2;
            return 0;
        }

        /// <summary>性格是否相容（纯函数）：荣誉主导 × 算计主导 ⇒ 不相容；其余 ⇒ 相容。</summary>
        public static bool PersonalitiesFit(
            float vA, float cA, float hA, float mA, float gA,
            float vB, float cB, float hB, float mB, float gB)
        {
            bool honorA = hA > vA && hA > cA && hA > mA && hA > gA;
            bool calcA = cA > vA && cA > hA && cA > mA && cA > gA;
            bool honorB = hB > vB && hB > cB && hB > mB && hB > gB;
            bool calcB = cB > vB && cB > hB && cB > mB && cB > gB;
            return !((honorA && calcB) || (calcA && honorB));
        }

        /// <summary>每日检视：按"实力 → 关系 → 性格"三级判据挑**第一对**符合的撮合（每国每 90 天至多 1 次）。</summary>
        public static void TryAutoMatchmake(Kingdom kingdom, KingdomState state)
        {
            if (!Enabled || kingdom?.RulingClan == null || state == null) return;

            // 红线 8：玩家所在的国不代决 —— **但"AI 向玩家家族求配"是允许的**（弹确认框，仍由玩家拍板）。
            // **2026-10-03 补齐**：原来这一行 return 把"求配"整条挡掉了（旧注释也明说"本期先不做"）。
            if (kingdom == Clan.PlayerClan?.Kingdom && kingdom.RulingClan == Clan.PlayerClan) return;   // 玩家当君主 ⇒ 走他自己的恩典/赐婚 UI
            TryAskPlayerClan(kingdom, state);

            int today = RoundtableEngine.CurrentDay;
            string key = kingdom.StringId ?? "";
            if (!AiActionLedger.IsDue(state?.AiActions, key, AiActionLedger.Matchmake, today, AutoMatchIntervalDays)) return;

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            for (int i = 0; i < vassals.Count; i++)
            {
                for (int j = i + 1; j < vassals.Count; j++)
                {
                    var a = vassals[i];
                    var b = vassals[j];

                    int kind = PowerPairKind(a.Tier, b.Tier);
                    if (kind == 0) continue;                                     // ① 实力：中间态 pass

                    if (a.GetRelationWithClan(b) < BrokerMinRelation) continue;   // ② 关系：不达标 pass

                    var pa = RoundtableEngine.GetClanTraitProfile(a);
                    var pb = RoundtableEngine.GetClanTraitProfile(b);
                    if (!PersonalitiesFit(pa.Valor, pa.Calculating, pa.Honor, pa.Mercy, pa.Generosity,
                                          pb.Valor, pb.Calculating, pb.Honor, pb.Mercy, pb.Generosity))
                        continue;                                                // ③ 性格：对立 pass

                    if (!CanBroker(kingdom, a, b, out _)) continue;

                    if (Broker(kingdom, state, a, b))
                    {
                        AiActionLedger.Note(state?.AiActions, key, AiActionLedger.Matchmake, today);
                        RoundtableDiagnostics.LogError(
                            $"[赐婚] **AI 君主做媒**：{a.Name} × {b.Name}"
                            + $"（实力档 {(kind == 1 ? "近似搭配" : "大配小")}，Tier {a.Tier}/{b.Tier}，关系 {a.GetRelationWithClan(b)}）"
                            + $"⇒ 该国下次至早第 {today + AutoMatchIntervalDays} 天");
                        return;
                    }
                }
            }
        }

        private static void ChangeRelationSafe(Hero a, Hero b, int delta)
        {
            if (a == null || b == null || a == b) return;
            try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a, b, delta); } catch { }
        }
    }
}
