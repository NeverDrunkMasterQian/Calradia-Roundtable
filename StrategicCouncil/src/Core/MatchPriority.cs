using System;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **婚配优先级**（**2026-11-01 用户口径**）—— 与 `MatchWillingness` **分工不同**：
    ///
    /// · `MatchWillingness` ＝ **能不能成**（关系越好越愿意；不过就婉拒、关系 −2）；
    /// · 本类 ＝ **先给谁做**（在"能成"的配对里排序）。两者混在一起会打架：
    ///   "关系不好优先"是排序偏好，不是"关系不好更愿意嫁"。
    ///
    /// 排序权重（用户口径的顺序：门第 ＞ 民族 ＞ 关系 ＞ 年龄差 ＞ 催婚）：
    ///   门第 50（家族等级 25 ＋ 领地数 15 ＋ 家族总人数 10）
    ///   民族 20（同文化 +20；帝国×巴旦尼亚 −25；其它跨文化 −5 起）
    ///   关系 20（关系越差分越高：−10~0 拿满 20，+40 归 0）
    ///   年龄差 15（≤5 岁满分；>15 岁自动排除）
    ///   催婚 10（25~35 每人 5；20~24/36~40 每人 3；18~19/41~45 每人 1）
    ///
    /// 硬门槛（仅**自动媒官/媒人台**使用；手动赐婚仍允许 40 岁以上与 >15 岁年龄差，只标警告）：
    ///   · 女方 18 ≤ 年龄 &lt; 40（40 岁起无生育窗口，不再自动安排）；
    ///   · 年龄差 ≤ 15 岁（防老少配）；
    ///   · 双方仍可婚、无军团/战斗/订婚等硬阻断、族长迁出规则可成立。
    /// </summary>
    public static class MatchPriority
    {
        public const int DoorMax = 50;
        public const int CultureMax = 20;
        public const int RelationMax = 20;
        public const int AgeMax = 15;
        public const int UrgeMax = 10;
        public const int TotalMax = DoorMax + CultureMax + RelationMax + AgeMax + UrgeMax;

        /// <summary>**自动媒官**的女方年龄上限（不含）：40 岁起不再安排。</summary>
        public const int AutoMaxFemaleAge = 40;

        /// <summary>**自动媒官**的年龄差上限（含）：>15 岁不再安排（手动仍可办，界面标警告）。</summary>
        public const int AutoMaxAgeGap = 15;

        // ══════════════════════════════════════════════════════════════════
        //  门第（50）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>门第分（纯函数）：等级差 25 分制 ＋ 领地差 15 分制 ＋ 总人数差 10 分制。</summary>
        public static int DoorScore(int tierA, int tierB, int fiefA, int fiefB, int membersA, int membersB)
        {
            int tier = Math.Max(0, 25 - 7 * Math.Abs(tierA - tierB));
            int fief = Math.Max(0, 15 - 3 * Math.Abs(fiefA - fiefB));
            int members = Math.Max(0, 10 - Math.Abs(membersA - membersB));
            return tier + fief + members;
        }

        public static int DoorScore(Clan a, Clan b)
        {
            if (a == null || b == null) return 0;
            return DoorScore(a.Tier, b.Tier, FiefCount(a), FiefCount(b), MemberCount(a), MemberCount(b));
        }

        // ══════════════════════════════════════════════════════════════════
        //  民族（20）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 民族文化分（纯函数）：同文化 +20；帝国×巴旦尼亚 −25；帝国×斯特吉亚/库塞特、瓦兰迪亚×巴旦尼亚 −10；
        /// 斯特吉亚×巴旦尼亚、阿塞莱×库塞特 −5；其它跨文化 −5。
        /// ⚠️ 这是一张**可调小矩阵**（用户口径只点名了"库塞特×库塞特高、帝国×巴旦尼亚低"），
        ///    以后要加格直接在 `CulturePairScore` 里补，不要把权重散到调用方。
        /// </summary>
        public static int CultureScore(string cultureA, string cultureB)
        {
            if (string.IsNullOrEmpty(cultureA) || string.IsNullOrEmpty(cultureB)) return 0;
            if (string.Equals(cultureA, cultureB, StringComparison.OrdinalIgnoreCase))
                return CultureMax;

            bool eA = Is(cultureA, "empire"), eB = Is(cultureB, "empire");
            bool bA = Is(cultureA, "battania"), bB = Is(cultureB, "battania");
            bool sA = Is(cultureA, "sturgia"), sB = Is(cultureB, "sturgia");
            bool vA = Is(cultureA, "vlandia"), vB = Is(cultureB, "vlandia");
            bool kA = Is(cultureA, "khuzait"), kB = Is(cultureB, "khuzait");
            bool aA = Is(cultureA, "aserai"), aB = Is(cultureB, "aserai");

            if ((eA && bB) || (bA && eB)) return -25;                       // 帝国 × 巴旦尼亚
            if ((eA && sB) || (sA && eB)) return -10;                       // 帝国 × 斯特吉亚
            if ((eA && kB) || (kA && eB)) return -10;                       // 帝国 × 库塞特
            if ((vA && bB) || (bA && vB)) return -10;                       // 瓦兰迪亚 × 巴旦尼亚
            if ((sA && bB) || (bA && sB)) return -5;                        // 斯特吉亚 × 巴旦尼亚
            if ((aA && kB) || (kA && aB)) return -5;                        // 阿塞莱 × 库塞特
            return -5;                                                      // 其它跨文化
        }

        public static int CultureScore(Clan a, Clan b)
            => CultureScore(a?.Culture?.StringId, b?.Culture?.StringId);

        // ══════════════════════════════════════════════════════════════════
        //  关系（20）—— 越差越优先（联姻改善关系的边际收益）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>关系分（纯函数）：`clamp(20 − 关系/2, 0, 20)`；−10~0 拿满，+40 归 0。</summary>
        public static int RelationScore(int relation)
        {
            int score = RelationMax - (int)Math.Round(relation / 2.0);
            return Clamp(score, 0, RelationMax);
        }

        public static int RelationScore(Clan a, Clan b)
            => (a == null || b == null) ? 0 : RelationScore(a.GetRelationWithClan(b));

        // ══════════════════════════════════════════════════════════════════
        //  年龄差（15）＋ 催婚（10）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>年龄差分（纯函数）：≤5 岁 15；10 岁 5；15 岁 0（>15 由硬门槛排除）。</summary>
        public static int AgeGapScore(float ageA, float ageB)
        {
            float gap = Math.Abs(ageA - ageB);
            int score = AgeMax - (int)Math.Round(2 * Math.Max(0f, gap - 5f));
            return Clamp(score, 0, AgeMax);
        }

        /// <summary>催婚分（单人，最多 5）：25~35 最强；20~24/36~40 次之；18~19/41~45 最低。</summary>
        public static int UrgeScore(float age)
        {
            if (age >= 25f && age <= 35f) return 5;
            if ((age >= 20f && age < 25f) || (age > 35f && age <= 40f)) return 3;
            if ((age >= 18f && age < 20f) || (age > 40f && age <= 45f)) return 1;
            return 0;
        }

        // ══════════════════════════════════════════════════════════════════
        //  合成与硬门槛
        // ══════════════════════════════════════════════════════════════════

        /// <summary>一对具体男女的总分（0~115；民族文化可能为负 ⇒ 总分也可能为负）。</summary>
        public static int TotalScore(Clan a, Clan b, Hero ha, Hero hb)
        {
            if (a == null || b == null || ha == null || hb == null) return 0;
            return DoorScore(a, b)
                   + CultureScore(a, b)
                   + RelationScore(a, b)
                   + AgeGapScore(ha.Age, hb.Age)
                   + UrgeScore(ha.Age)
                   + UrgeScore(hb.Age);
        }

        /// <summary>
        /// **自动媒官/媒人台的硬门槛**：女方 18~39、年龄差 ≤15、双方可婚且无硬阻断、族长迁出规则成立。
        /// ⚠️ 手动赐婚**不调用**本方法——40 岁以上、>15 岁年龄差仍可由玩家手动办（界面只标警告）。
        /// </summary>
        public static bool IsAutoEligible(Hero a, Hero b)
        {
            if (a == null || b == null) return false;
            if (!MatchmakingEngine.IsMarriageable(a) || !MatchmakingEngine.IsMarriageable(b)) return false;
            if (a.IsFemale == b.IsFemale) return false;

            var female = a.IsFemale ? a : b;
            if (female.Age >= AutoMaxFemaleAge) return false;              // 40 岁起无生育窗口
            if (Math.Abs(a.Age - b.Age) > AutoMaxAgeGap) return false;      // 老少配
            if (MatchmakingEngine.MarriageBlockReasonKey(a) != null) return false;
            if (MatchmakingEngine.MarriageBlockReasonKey(b) != null) return false;
            if (!MatchmakingEngine.CanPairByLeaderRule(a, b)) return false;
            return true;
        }

        // ══════════════════════════════════════════════════════════════════
        //  私有
        // ══════════════════════════════════════════════════════════════════

        private static int FiefCount(Clan c) => c?.Fiefs?.Count ?? 0;

        private static int MemberCount(Clan c)
            => c?.Heroes == null ? 0 : System.Linq.Enumerable.Count(c.Heroes, h => h != null && h.IsAlive);

        private static bool Is(string culture, string id)
            => string.Equals(culture, id, StringComparison.OrdinalIgnoreCase);

        private static int Clamp(int value, int min, int max)
            => value < min ? min : (value > max ? max : value);
    }
}
