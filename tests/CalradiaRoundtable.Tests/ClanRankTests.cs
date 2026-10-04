using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **寡头 · 望族榜**（**2026-10-04 政体大修 · 批二 · 步①**）：
    /// 钉死用户公式与权重（"首先是人数总数，其次是可调用人数，然后是可用部队数…再加上当前影响力"）
    /// 与三族共治的门槛（A＝3／B＝8）。
    /// </summary>
    public class ClanRankTests
    {
        [Theory]
        [InlineData(0, 0, 0, 0f, 0f)]              // 空家 ⇒ 0
        [InlineData(10, 7, 4, 1500f, 51f)]         // 3×10 ＋ 2×7 ＋ 1×4 ＋ 1500÷500 = 51
        [InlineData(3, 0, 2, 0f, 11f)]             // 小族：9 ＋ 0 ＋ 2 ＋ 0 = 11
        public void Power_score_follows_the_user_formula(int members, int callable, int tier, float influence, float expected)
            => Assert.Equal(expected, ClanRankEngine.PowerScore(members, callable, tier, influence), 3);

        [Fact]
        public void Member_weight_outranks_the_others()
        {
            // 用户口径"首先是人数总数"：＋1 成员（+3）＞ ＋1 可调用（+2）＞ ＋1 等级（+1）
            Assert.True(ClanRankEngine.MemberWeight > ClanRankEngine.CallableWeight);
            Assert.True(ClanRankEngine.CallableWeight > ClanRankEngine.TierWeight);
        }

        [Fact]
        public void Negative_callable_is_clamped_to_zero()
            => Assert.Equal(ClanRankEngine.PowerScore(2, 0, 1, 0f), ClanRankEngine.PowerScore(2, -5, 1, 0f), 3);

        [Fact]
        public void Seats_and_favor_thresholds_match_the_decision()
        {
            Assert.Equal(3, ClanRankEngine.Seats);                     // 三族共治
            Assert.Equal(3, ClanRankEngine.FavorBindThreshold);        // A 段：亏欠 ⇒ 票跟随皇室
            Assert.Equal(8, ClanRankEngine.FavorDominanceThreshold);   // B 段：厚重 ⇒ 功高震主
            Assert.Equal(500f, ClanRankEngine.InfluencePerPoint);      // 影响力归一（抗"成员补充"失稳）
        }
    }
}
