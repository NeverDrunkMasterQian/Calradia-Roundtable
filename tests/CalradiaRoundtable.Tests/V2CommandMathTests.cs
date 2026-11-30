using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **v2.0 一批 · 指挥层纯函数**（2026-11-30）：兵力比→档、档位平移、层/角色、主次线份额。
    /// 不依赖游戏对象；用于锁住默认关态之外的“开态”口径。
    /// </summary>
    public class V2CommandMathTests
    {
        [Fact]
        public void Ratio_HandlesZeroAndNormal()
        {
            Assert.Equal(2f, V2CommandMath.Ratio(100, 50));
            Assert.Equal(0f, V2CommandMath.Ratio(0, 50));
            Assert.Equal(2f, V2CommandMath.Ratio(100, 0));
        }

        [Theory]
        [InlineData(2.0f, MobilizationLevel.Expedition)]
        [InlineData(1.99f, MobilizationLevel.Raid)]
        [InlineData(1.3f, MobilizationLevel.Raid)]
        [InlineData(1.29f, MobilizationLevel.Harass)]
        [InlineData(0.75f, MobilizationLevel.Harass)]
        [InlineData(0.74f, MobilizationLevel.Defend)]
        [InlineData(0.5f, MobilizationLevel.Defend)]
        public void LevelForRatio_MatchesSwing(float ratio, MobilizationLevel expected)
        {
            Assert.Equal(expected, V2CommandMath.LevelForRatio(ratio));
        }

        [Fact]
        public void ShiftLevel_ClampsInsideWartimeSwing()
        {
            Assert.Equal(MobilizationLevel.Harass, V2CommandMath.ShiftLevel(MobilizationLevel.Defend, 1));
            Assert.Equal(MobilizationLevel.Defend, V2CommandMath.ShiftLevel(MobilizationLevel.Defend, -1));
            Assert.Equal(MobilizationLevel.Expedition, V2CommandMath.ShiftLevel(MobilizationLevel.Expedition, 1));
            Assert.Equal(MobilizationLevel.Expedition, V2CommandMath.ShiftLevel(MobilizationLevel.Raid, 2));
        }

        [Fact]
        public void LayerAndRole_FollowDistanceAndTier()
        {
            Assert.Equal(V2ClanLayer.Frontier, V2CommandMath.LayerForDistance(100f));
            Assert.Equal(V2ClanLayer.Near, V2CommandMath.LayerForDistance(200f));
            Assert.Equal(V2ClanLayer.Rear, V2CommandMath.LayerForDistance(300f));

            Assert.Equal(V2FrontRole.Forward, V2CommandMath.RoleFor(V2ClanLayer.Frontier, 2));
            Assert.Equal(V2FrontRole.Main, V2CommandMath.RoleFor(V2ClanLayer.Frontier, 3));
            Assert.Equal(V2FrontRole.Main, V2CommandMath.RoleFor(V2ClanLayer.Near, 5));
            Assert.Equal(V2FrontRole.Reserve, V2CommandMath.RoleFor(V2ClanLayer.Near, 2));
            Assert.Equal(V2FrontRole.Reserve, V2CommandMath.RoleFor(V2ClanLayer.Rear, 6));
        }

        [Fact]
        public void HatredAndRelay_BoundsAreStable()
        {
            Assert.Equal(0f, V2CommandMath.ClampHatred(-5f));
            Assert.Equal(100f, V2CommandMath.ClampHatred(120f));
            Assert.Equal(42f, V2CommandMath.ClampHatred(42f));

            Assert.True(V2CommandMath.CanRelay(0));
            Assert.True(V2CommandMath.CanRelay(2));
            Assert.False(V2CommandMath.CanRelay(3));
        }

        [Fact]
        public void SplitShares_MainIs65Percent_RestSplits()
        {
            var one = V2CommandMath.SplitShares(1);
            Assert.Single(one);
            Assert.Equal(1f, one[0]);

            var three = V2CommandMath.SplitShares(3);
            Assert.Equal(3, three.Length);
            Assert.Equal(0.65f, three[0], 3);
            Assert.Equal(0.175f, three[1], 3);
            Assert.Equal(1f, three[0] + three[1] + three[2], 3);
        }
    }
}
