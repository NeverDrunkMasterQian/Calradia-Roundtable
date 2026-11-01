using System.Collections.Generic;
using System.Linq;
using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **战功待偿的纯计算**（2026-11-01）：权重归一化、分红拆分、关系罚。
    /// 只测 `FiefClaimMath`（不碰任何游戏对象），可在游戏外稳定跑。
    /// </summary>
    public class FiefClaimTests
    {
        [Fact]
        public void Normalize_SplitsPoolByMerit()
        {
            var weights = FiefClaimMath.Normalize(new List<float> { 40f, 30f, 20f, 10f }, 3f);

            Assert.Equal(4, weights.Length);
            Assert.Equal(1.2f, weights[0], 3);
            Assert.Equal(0.9f, weights[1], 3);
            Assert.Equal(0.6f, weights[2], 3);
            Assert.Equal(0.3f, weights[3], 3);
            Assert.Equal(3f, weights.Sum(), 3);
        }

        [Fact]
        public void Normalize_NoMerit_ReturnsZeros()
        {
            var weights = FiefClaimMath.Normalize(new List<float> { 0f, 0f }, 3f);

            Assert.All(weights, w => Assert.Equal(0f, w));
        }

        [Fact]
        public void SplitPool_SumsExactlyToPool_RemainderToLargest()
        {
            var shares = FiefClaimMath.SplitPool(100, new List<float> { 1f, 1f, 1f });

            Assert.Equal(100, shares.Sum());
            // 先各 33，余 1 给权重最大者（并列时取第一个）
            Assert.Equal(34, shares[0]);
            Assert.Equal(33, shares[1]);
            Assert.Equal(33, shares[2]);
        }

        [Fact]
        public void SplitPool_ZeroPool_ReturnsZeros()
        {
            var shares = FiefClaimMath.SplitPool(0, new List<float> { 1f, 2f });

            Assert.All(shares, s => Assert.Equal(0, s));
        }

        [Fact]
        public void RelationPenalty_ScalesAndCanRequireAtLeastOne()
        {
            Assert.Equal(3, FiefClaimMath.RelationPenalty(6f, 0.5f));
            Assert.Equal(1, FiefClaimMath.RelationPenalty(6f, 0.01f));       // 与君主：最低 1
            Assert.Equal(0, FiefClaimMath.RelationPenalty(3f, 0.01f, false)); // 与受封者：可为 0
            Assert.Equal(0, FiefClaimMath.RelationPenalty(3f, 0f));
        }
    }
}
