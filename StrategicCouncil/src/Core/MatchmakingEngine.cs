using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Models;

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

        public static bool Enabled => Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true;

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

        /// <summary>**皇室嫁女**：皇室女性成员 × 目标家未婚成员。</summary>
        public static bool Dowry(Kingdom kingdom, KingdomState state, Clan target)
        {
            if (!CanDowry(kingdom, target, out _)) return false;

            var bride = FindEligible(kingdom.RulingClan, true);
            var groom = FindEligible(target, null);
            if (!StillEligible(bride) || !StillEligible(groom))
            {
                RoundtableDiagnostics.LogError($"[赐婚] 嫁女复核未过（生死/婚配状态已变）⇒ 不执行：{kingdom.RulingClan.Name} → {target.Name}");
                return false;
            }

            Marry(bride, groom);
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

            Marry(pa, pb);
            ChangeRelationSafe(a.Leader, b.Leader, BrokerRelationGain);
            ChangeRelationSafe(kingdom.RulingClan.Leader, a.Leader, BrokerRulerRelationGain);
            ChangeRelationSafe(kingdom.RulingClan.Leader, b.Leader, BrokerRulerRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, a.StringId, (int)BrokerRoyalFavor, RoundtableEngine.CurrentDay);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, b.StringId, (int)BrokerRoyalFavor, RoundtableEngine.CurrentDay);

            // ⚠️ 草稿还要求"两家若分属敌对派系 ⇒ 派系敌对缓解"——派系敌对（第一案机制七）本轮尚未实施，
            //    故此处**只留接口位**，等机制七落地后在此追加一次"敌对缓解"调用（不留假逻辑）。
            RoundtableDiagnostics.LogError(
                $"[赐婚] 君主撮合：{a.Name} 的 {pa.Name} × {b.Name} 的 {pb.Name}"
                + $"｜两家关系 +{BrokerRelationGain}｜君主与两家各 +{BrokerRulerRelationGain}、各记君恩 +{BrokerRoyalFavor:F0}");
            return true;
        }

        private static void Marry(Hero a, Hero b)
        {
            try { MarriageAction.Apply(a, b, true); }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError($"[赐婚] MarriageAction.Apply 失败（原生拒绝或状态已变）：{ex.GetType().Name}: {ex.Message}");
            }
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

        private static readonly System.Collections.Generic.Dictionary<string, int> LastAutoMatch =
            new System.Collections.Generic.Dictionary<string, int>();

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

            // 红线 8：玩家所在的国不代决（AI 向玩家求配要弹确认；本期先不做"求配"，只做 AI 之间的）
            if (kingdom == Clan.PlayerClan?.Kingdom) return;

            int today = RoundtableEngine.CurrentDay;
            string key = kingdom.StringId ?? "";
            if (LastAutoMatch.TryGetValue(key, out int last) && today - last < AutoMatchIntervalDays) return;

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
                        LastAutoMatch[key] = today;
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
