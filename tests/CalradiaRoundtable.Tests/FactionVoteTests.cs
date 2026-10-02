using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **派系计票与"照推的代价"**（2026-10-02 第 2 批 · 案二 §八）的运行期测试。
    ///
    /// 纯函数 ⇒ 可穷举：空派系、中庸弃权、平票不拦、严格多数拦、权重为 0 的派系不参与、方向取反、
    /// 谨慎/强硬分流线，以及**照推代价的三档**（2026-10-02 用户拍板：强硬 2~3 ／ 中等 1~2 ／ 软弱 0~1）。
    /// 数值本身由门禁 `[M]` 与这些用例**双重**固定 —— 改它会改玩家可见的成败。
    /// </summary>
    public class FactionVoteTests
    {
        private const int ProDisintegration = FactionVote.ProDisintegration;

        [Fact]
        public void Empty_or_weightless_factions_never_block()
        {
            Assert.False(FactionVote.Tally(null, null, ProDisintegration).Blocked);

            var none = FactionVote.Tally(new[] { -1, -1 }, new[] { 0f, 0f }, ProDisintegration);
            Assert.Equal(0, none.Total);
            Assert.False(none.Blocked);

            Assert.False(FactionVote.Tally(new int[0], new float[0], ProDisintegration).Blocked);
        }

        [Fact]
        public void Centrists_abstain_but_still_count_as_a_faction()
        {
            var r = FactionVote.Tally(new[] { 0, 0, 1 }, new[] { 100f, 100f, 50f }, ProDisintegration);
            Assert.Equal(3, r.Total);
            Assert.Equal(50f, r.With);
            Assert.Equal(0f, r.Against);
            Assert.False(r.Blocked);
        }

        [Fact]
        public void Strict_majority_blocks_a_tie_does_not()
        {
            var tie = FactionVote.Tally(new[] { -1, 1 }, new[] { 100f, 100f }, ProDisintegration);
            Assert.True(tie.IsTie);
            Assert.False(tie.Blocked);

            var strict = FactionVote.Tally(new[] { -1, 1 }, new[] { 101f, 100f }, ProDisintegration);
            Assert.Equal(1, strict.AgainstCount);
            Assert.True(strict.Blocked);
        }

        [Fact]
        public void Direction_decides_who_is_for_and_who_is_against()
        {
            var pro = FactionVote.Tally(new[] { 1, -1 }, new[] { 10f, 90f }, FactionVote.ProDisintegration);
            Assert.Equal(10f, pro.With);
            Assert.Equal(90f, pro.Against);
            Assert.True(pro.Blocked);

            var con = FactionVote.Tally(new[] { 1, -1 }, new[] { 10f, 90f }, -FactionVote.ProDisintegration);
            Assert.Equal(90f, con.With);
            Assert.Equal(10f, con.Against);
            Assert.False(con.Blocked);
        }

        [Fact]
        public void Mismatched_input_lengths_are_tolerated()
        {
            var r = FactionVote.Tally(new[] { -1, -1, -1 }, new[] { 100f }, ProDisintegration);
            Assert.Equal(1, r.Total);
            Assert.Equal(100f, r.Against);
        }

        [Theory]
        [InlineData(0.2f, 0.1f, 0.4f, 0.3f, true)]    // 荣誉+仁慈 0.7 ≥ 勇武+算计 0.3 ⇒ 谨慎型
        [InlineData(0.4f, 0.4f, 0.1f, 0.1f, false)]   // 0.2 < 0.8 ⇒ 强硬型
        [InlineData(0.25f, 0.25f, 0.25f, 0.25f, true)] // 平分 ⇒ 归谨慎（保守默认）
        public void Ruler_split_is_cautious_vs_hard_line(float valor, float calculating, float honor, float mercy, bool cautious)
        {
            Assert.Equal(cautious, FactionVote.IsCautiousRuler(valor, calculating, honor, mercy));
        }

        [Theory]
        [InlineData(0.5f, 0.4f, 0.05f, 0.05f, FactionVote.PushThroughDisloyaltyHard)]      // 强硬 ⇒ 高档
        [InlineData(0.28f, 0.28f, 0.25f, 0.25f, FactionVote.PushThroughDisloyaltyModerate)]   // 之差 0.06（明确在带宽内）⇒ 中等
        public void Push_through_cost_tiers_cover_hard_and_soft(float v, float c, float h, float m, float expected)
        {
            // 注：上一行的期望值由用例自身给出 —— 用 InlineData 枚举"画像 → 档位"的映射（改动档位必须改这里）
            Assert.Equal(expected, FactionVote.PushThroughDisloyalty(v, c, h, m));
        }

        [Fact]
        public void Push_through_cost_tiers_are_ordered_and_within_the_agreed_bands()
        {
            // 用户拍板的三档：强硬 2~3 ／ 中等 1~2 ／ 软弱 0~1
            Assert.InRange(FactionVote.PushThroughDisloyaltyHard, 2f, 3f);
            Assert.InRange(FactionVote.PushThroughDisloyaltyModerate, 1f, 2f);
            Assert.InRange(FactionVote.PushThroughDisloyaltySoft, 0f, 1f);

            // 顺序不可倒（硬 > 中 > 软）
            Assert.True(FactionVote.PushThroughDisloyaltyHard > FactionVote.PushThroughDisloyaltyModerate);
            Assert.True(FactionVote.PushThroughDisloyaltyModerate > FactionVote.PushThroughDisloyaltySoft);

            // 极端画像落到两端；平均画像落中间
            Assert.Equal(FactionVote.PushThroughDisloyaltyHard,
                FactionVote.PushThroughDisloyalty(0.5f, 0.5f, 0f, 0f));
            Assert.Equal(FactionVote.PushThroughDisloyaltySoft,
                FactionVote.PushThroughDisloyalty(0f, 0f, 0.5f, 0.5f));
            Assert.Equal(FactionVote.PushThroughDisloyaltyModerate,
                FactionVote.PushThroughDisloyalty(0.25f, 0.25f, 0.25f, 0.25f));

            // 带宽内（之差 ≤ 0.1）⇒ 一律中等，不轻易给极端档
            Assert.Equal(FactionVote.PushThroughDisloyaltyModerate,
                FactionVote.PushThroughDisloyalty(0.26f, 0.25f, 0.25f, 0.24f));
        }
    }
}
