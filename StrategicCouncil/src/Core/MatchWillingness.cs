using System;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **婚配意愿**（案一《王恩与皇室赐婚》§六）—— **纯函数**，可单测。
    ///
    /// 案一原文：`意愿 = 基础值 ＋ f(两家关系) ＋ g(年龄匹配) − h(家族等级差) ＋ k(与君主关系)`；
    /// **评估不过 ⇒ 被拒**：关系 −2（面子）＋ 留痕（"X 家婉拒了这门婚事"），婚事不办。
    ///
    /// 案里没给系数 ⇒ 本版取值由我拍、已登记 CHANGELOG（全部落在单调方向上：
    /// 关系越好越愿意、年龄越接近越愿意、门第差得越远越难、君主面子越大越好说）。
    /// </summary>
    public static class MatchWillingness
    {
        /// <summary>基础值：中性情形下的起点（愿意门槛为 0）。</summary>
        public const int Base = 20;

        /// <summary>f(两家关系)：关系 ÷ 此值。</summary>
        public const int RelationDivisor = 2;

        /// <summary>f 的绝对值上限（防"关系爆表 ⇒ 必成"）。</summary>
        public const int RelationCap = 15;

        /// <summary>g(年龄匹配)：年龄差 ≤ `AgeGapLimit` 才给。</summary>
        public const int AgeBonus = 10;

        /// <summary>g 的年龄差上限（岁）。</summary>
        public const int AgeGapLimit = 5;

        /// <summary>h(家族等级差)：每差 1 档扣此值（`Clan.Tier` 1~6，原生口径）。</summary>
        public const int TierPenaltyPerStep = 5;

        /// <summary>k(与君主关系)：关系 ÷ 此值。</summary>
        public const int RulerRelationDivisor = 3;

        /// <summary>被拒的关系代价（面子）：**案一 §六 原样 −2**。</summary>
        public const int RefusalRelationPenalty = 2;

        /// <summary>意愿值（≥0 ⇒ 愿意；<0 ⇒ 婉拒）。</summary>
        public static int Score(int relationBetweenHouses, float ageA, float ageB, int tierA, int tierB, int rulerRelation)
        {
            int f = Clamp(relationBetweenHouses / RelationDivisor, -RelationCap, RelationCap);
            int g = Math.Abs(ageA - ageB) <= AgeGapLimit ? AgeBonus : 0;
            int h = Math.Abs(tierA - tierB) * TierPenaltyPerStep;
            int k = rulerRelation / RulerRelationDivisor;
            return Base + f + g - h + k;
        }

        /// <summary>意愿达标（门槛 0；"评估不过"就只是不过，不做概率判定 —— 免得玩家查不出规律）。</summary>
        public static bool IsWilling(int score) => score >= 0;

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
