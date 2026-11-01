using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **婚配优先级**（2026-11-01）：门第 / 民族 / 关系 / 年龄差 / 催婚的纯函数。
    /// 只测 `MatchPriority` 的标量入口；`IsAutoEligible` 靠游戏对象，不在此测。
    /// </summary>
    public class MatchPriorityTests
    {
        [Fact]
        public void DoorScore_Closeness()
        {
            Assert.Equal(50, MatchPriority.DoorScore(3, 3, 2, 2, 10, 10));
            Assert.Equal(43, MatchPriority.DoorScore(3, 4, 2, 2, 10, 10)); // tier -7
            Assert.Equal(44, MatchPriority.DoorScore(3, 3, 2, 4, 10, 10)); // fief -6
            Assert.Equal(47, MatchPriority.DoorScore(3, 3, 2, 2, 10, 13)); // members -3
            Assert.Equal(22, MatchPriority.DoorScore(3, 5, 2, 5, 10, 15)); // 11 + 6 + 5
        }

        [Fact]
        public void CultureScore_SameAndPairs()
        {
            Assert.Equal(20, MatchPriority.CultureScore("khuzait", "khuzait"));
            Assert.Equal(-25, MatchPriority.CultureScore("empire", "battania"));
            Assert.Equal(-10, MatchPriority.CultureScore("empire", "sturgia"));
            Assert.Equal(-10, MatchPriority.CultureScore("vlandia", "battania"));
            Assert.Equal(-5, MatchPriority.CultureScore("sturgia", "battania"));
            Assert.Equal(-5, MatchPriority.CultureScore("aserai", "khuzait"));
            Assert.Equal(-5, MatchPriority.CultureScore("empire", "aserai"));
            Assert.Equal(0, MatchPriority.CultureScore(null, "empire"));
        }

        [Fact]
        public void RelationScore_PrefersPoorRelations()
        {
            Assert.Equal(20, MatchPriority.RelationScore(-10));
            Assert.Equal(20, MatchPriority.RelationScore(0));
            Assert.Equal(15, MatchPriority.RelationScore(10));
            Assert.Equal(10, MatchPriority.RelationScore(20));
            Assert.Equal(0, MatchPriority.RelationScore(40));
            Assert.Equal(0, MatchPriority.RelationScore(60));
        }

        [Fact]
        public void AgeGapScore_CloserIsBetter()
        {
            Assert.Equal(15, MatchPriority.AgeGapScore(25, 25));
            Assert.Equal(15, MatchPriority.AgeGapScore(25, 30));
            Assert.Equal(5, MatchPriority.AgeGapScore(25, 35));
            Assert.Equal(0, MatchPriority.AgeGapScore(25, 40));
            Assert.Equal(0, MatchPriority.AgeGapScore(25, 45));
        }

        [Fact]
        public void UrgeScore_PeaksAt25To35()
        {
            Assert.Equal(5, MatchPriority.UrgeScore(25));
            Assert.Equal(5, MatchPriority.UrgeScore(30));
            Assert.Equal(5, MatchPriority.UrgeScore(35));
            Assert.Equal(3, MatchPriority.UrgeScore(20));
            Assert.Equal(3, MatchPriority.UrgeScore(24));
            Assert.Equal(3, MatchPriority.UrgeScore(36));
            Assert.Equal(3, MatchPriority.UrgeScore(40));
            Assert.Equal(1, MatchPriority.UrgeScore(18));
            Assert.Equal(1, MatchPriority.UrgeScore(19));
            Assert.Equal(1, MatchPriority.UrgeScore(41));
            Assert.Equal(1, MatchPriority.UrgeScore(45));
            Assert.Equal(0, MatchPriority.UrgeScore(17));
            Assert.Equal(0, MatchPriority.UrgeScore(46));
        }
    }
}
