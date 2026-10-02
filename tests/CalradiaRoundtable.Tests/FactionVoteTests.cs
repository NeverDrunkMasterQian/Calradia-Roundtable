using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **派系计票**（2026-10-02 第 2 批 · 案二 §八）的运行期测试。
    ///
    /// 纯函数 ⇒ 可穷举：空派系、中庸弃权、平票不拦、严格多数拦、权重为 0 的派系不参与、方向取反、
    /// 以及"谨慎/强硬"的分流线。**数值本身**（门槛是"严格多数"）也在这里固定下来 —— 改它会改玩家可见的成败。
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
            // 平票：反对 == 支持 ⇒ **不拦**（与 ReformBlockReason 的 `against <= with` 同口径）
            var tie = FactionVote.Tally(new[] { -1, 1 }, new[] { 100f, 100f }, ProDisintegration);
            Assert.True(tie.IsTie);
            Assert.False(tie.Blocked);

            // 严格多数 ⇒ 拦
            var strict = FactionVote.Tally(new[] { -1, 1 }, new[] { 101f, 100f }, ProDisintegration);
            Assert.Equal(1, strict.AgainstCount);
            Assert.True(strict.Blocked);
        }

        [Fact]
        public void Direction_decides_who_is_for_and_who_is_against()
        {
            // 立族＝权力稀释：分权派（+1）支持；把方向取反后，同一批派系立场互换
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
    }
}
