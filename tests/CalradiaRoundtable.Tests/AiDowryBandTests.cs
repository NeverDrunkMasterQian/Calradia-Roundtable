using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **AI 皇室嫁女的年龄口径**（用户 2026-10-03 拍板）：**先老后小**、**30 岁前必须出嫁**、**40 岁及以上不参与**。
    /// 这三条落在两个纯函数上（`InDowryBand` / `IsDowryUrgent`）—— 改口径必须先改这里。
    /// </summary>
    public class AiDowryBandTests
    {
        [Theory]
        [InlineData(17f, false)]   // 未成年
        [InlineData(18f, true)]    // 刚成年
        [InlineData(28f, true)]    // 软线
        [InlineData(30f, true)]    // 硬线（仍参与，只是要赶）
        [InlineData(39.5f, true)]  // 临界内侧
        [InlineData(40f, false)]   // **40 岁及以上不参与**（按 ≥40 取，宁严不宽）
        [InlineData(55f, false)]
        public void Only_adults_under_forty_take_part(float age, bool expected)
            => Assert.Equal(expected, MatchmakingEngine.InDowryBand(age));

        [Theory]
        [InlineData(18f, false)]
        [InlineData(27.9f, false)]
        [InlineData(28f, true)]    // 软线：不再等 2 年窗口
        [InlineData(30f, true)]    // 已破硬线：照办
        [InlineData(39f, true)]
        public void Urgency_starts_at_twenty_eight(float age, bool expected)
            => Assert.Equal(expected, MatchmakingEngine.IsDowryUrgent(age));

        [Fact]
        public void Cadence_is_about_two_years_once()
            => Assert.Equal(720, MatchmakingEngine.AiDowryIntervalDays);

        [Fact]
        public void Hard_line_is_thirty_and_band_cap_is_forty()
        {
            Assert.Equal(30f, MatchmakingEngine.AiDowryHardAge);
            Assert.Equal(40f, MatchmakingEngine.AiDowryMaxAge);
        }
    }
}
