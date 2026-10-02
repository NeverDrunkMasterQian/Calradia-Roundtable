using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **婚配意愿**（案一 §六）—— 意愿公式与"被拒"的验收判据。
    /// 系数由本版拍定（案里未给），故此处的算术即口径本身：改系数必须先改这里。
    /// </summary>
    public class MatchWillingnessTests
    {
        [Fact]
        public void Neutral_pair_is_willing()
            => Assert.True(MatchWillingness.IsWilling(
                MatchWillingness.Score(0, 20f, 22f, 3, 3, 0)));   // 20 + 0 + 10 - 0 + 0 = 30

        [Fact]
        public void Poor_relation_and_gap_in_tier_make_it_refuse()
            => Assert.False(MatchWillingness.IsWilling(
                MatchWillingness.Score(-30, 18f, 40f, 6, 1, -9))); // 20 - 15 + 0 - 25 - 3 = -23

        [Fact]
        public void Relation_bonus_is_capped()
            => Assert.Equal(MatchWillingness.Base + MatchWillingness.RelationCap + MatchWillingness.AgeBonus,
                MatchWillingness.Score(100, 20f, 20f, 3, 3, 0));

        [Fact]
        public void Relation_penalty_is_capped()
            => Assert.Equal(MatchWillingness.Base - MatchWillingness.RelationCap + MatchWillingness.AgeBonus,
                MatchWillingness.Score(-100, 20f, 20f, 3, 3, 0));

        [Theory]
        [InlineData(5f, true)]    // 差 5 岁：刚好给 bonus
        [InlineData(6f, false)]   // 差 6 岁：不给
        public void Age_bonus_boundary(float gap, bool expected)
        {
            int withBonus = MatchWillingness.Score(0, 20f, 20f, 3, 3, 0);
            int actual = MatchWillingness.Score(0, 20f, 20f + gap, 3, 3, 0);
            Assert.Equal(expected, actual == withBonus);
        }

        [Fact]
        public void Zero_score_still_counts_as_willing()
            => Assert.True(MatchWillingness.IsWilling(0));

        [Fact]
        public void Refusal_penalty_matches_the_design()
            => Assert.Equal(2, MatchWillingness.RefusalRelationPenalty);
    }
}
