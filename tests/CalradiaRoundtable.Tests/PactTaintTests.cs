using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **背盟污点**（2026-10-02 第 5 批 · 案二 §六）的运行期测试。
    ///
    /// 三条硬语义在这里钉死：① **无污点 ⇒ 门槛/倍率逐字同旧**（关态安全）；
    /// ② **荣誉主导 = 严格最高**（并列不算）；③ **负账触发破裂不看盟龄，关系恶化才看**（两档判据不混）。
    /// </summary>
    public class PactTaintTests
    {
        [Fact]
        public void No_taint_means_no_threshold_and_no_price_change()
        {
            Assert.False(PactTaint.HasTaint(0));
            Assert.Equal(0, PactTaint.ThresholdBonusFor(0));
            Assert.Equal(1f, PactTaint.CostMultiplierFor(0));
        }

        [Fact]
        public void Any_taint_in_window_raises_threshold_and_price()
        {
            Assert.True(PactTaint.HasTaint(1));
            Assert.Equal(PactTaint.ThresholdBonus, PactTaint.ThresholdBonusFor(1));
            Assert.Equal(PactTaint.CostMultiplier, PactTaint.CostMultiplierFor(3));
        }

        [Theory]
        [InlineData(0.10f, 0.10f, 0.60f, 0.10f, 0.10f, true)]    // 荣誉独占最高
        [InlineData(0.30f, 0.10f, 0.30f, 0.15f, 0.15f, false)]   // 与勇武并列最高 ⇒ 不算主导
        [InlineData(0.25f, 0.25f, 0.25f, 0.25f, 0.00f, false)]   // 平分 ⇒ 不算
        public void Honor_dominance_requires_strictly_highest(float v, float c, float h, float m, float g, bool dominant)
        {
            Assert.Equal(dominant, PactTaint.IsHonorDominant(v, c, h, m, g));
        }

        [Fact]
        public void Debt_break_ignores_pact_age()
        {
            // 刚结盟就欠了两笔 ⇒ 照样破裂（案二 §四 表）
            Assert.True(PactTaint.ShouldAiBreak(pactAgeDays: 1, relation: 50f, debtCount: PactTaint.DebtBreakThreshold));
            Assert.NotNull(PactTaint.BreakReason(1, 50f, PactTaint.DebtBreakThreshold));
        }

        [Fact]
        public void Relation_break_needs_both_negative_relation_and_age()
        {
            Assert.False(PactTaint.ShouldAiBreak(PactTaint.AiBreakMinPactAgeDays - 1, -30f, 0));   // 盟龄不够
            Assert.False(PactTaint.ShouldAiBreak(PactTaint.AiBreakMinPactAgeDays, 0f, 0));          // 关系不为负（0 不算）
            Assert.True(PactTaint.ShouldAiBreak(PactTaint.AiBreakMinPactAgeDays, -1f, 0));          // 两条都满足
            Assert.Null(PactTaint.BreakReason(1, 50f, 0));                                          // 不该破 ⇒ 无原因串
        }

        [Fact]
        public void Window_matches_the_favor_ledger_window()
        {
            // 两者都是"滚动两个游戏年"；改一个必须同步改另一个（这条断言就是那份提醒）
            Assert.Equal(FavorLedger.FavorWindowDays, PactTaint.WindowDays);
        }
    }
}
