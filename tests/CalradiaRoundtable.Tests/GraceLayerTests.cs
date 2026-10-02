using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **恩典频控**（案一 §四.3）：180 天／对象／选项；赏金每周 ≤1；窗口外惰性清理。
    /// 这批用例是"防刷"三条纪律的**验收判据**：改常量或改口径时，这里必须先红。
    /// </summary>
    public class GraceCooldownTests
    {
        private static List<GraceRecord> Log(params GraceRecord[] rows) => new List<GraceRecord>(rows);

        private static GraceRecord Row(string clan, string kind, int day) => new GraceRecord { ClanId = clan, Kind = kind, Day = day };

        [Fact]
        public void Same_kind_same_clan_is_on_cooldown_within_180_days()
            => Assert.True(GraceCooldown.KindOnCooldown(Log(Row("a", GraceKinds.Pardon, 100)), "a", GraceKinds.Pardon, 279));

        [Fact]
        public void Cooldown_expires_exactly_at_180_days()
            => Assert.False(GraceCooldown.KindOnCooldown(Log(Row("a", GraceKinds.Pardon, 100)), "a", GraceKinds.Pardon, 280));

        [Fact]
        public void Other_clan_or_other_kind_are_not_blocked()
        {
            var log = Log(Row("a", GraceKinds.Pardon, 100));
            Assert.False(GraceCooldown.KindOnCooldown(log, "b", GraceKinds.Pardon, 101));
            Assert.False(GraceCooldown.KindOnCooldown(log, "a", GraceKinds.RewardGold, 101));
        }

        [Fact]
        public void Reward_gold_is_once_per_seven_days()
        {
            var log = Log(Row("a", GraceKinds.RewardGold, 100));
            Assert.True(GraceCooldown.RewardWeekFull(log, 106));
            Assert.False(GraceCooldown.RewardWeekFull(log, 107));
        }

        [Fact]
        public void Other_kinds_do_not_fill_the_gold_week()
            => Assert.False(GraceCooldown.RewardWeekFull(Log(Row("a", GraceKinds.Pardon, 100)), 101));

        [Fact]
        public void Null_rows_are_tolerated()
        {
            var log = new List<GraceRecord> { null, Row("a", GraceKinds.Pardon, 10) };
            Assert.Equal(1, GraceCooldown.CountSince(log, GraceKinds.Pardon, 11, GraceCooldown.SameTargetDays));
        }

        [Fact]
        public void Prune_drops_old_and_null_rows()
        {
            var log = new List<GraceRecord> { null, Row("a", GraceKinds.Pardon, 10), Row("b", GraceKinds.Pardon, 200) };
            GraceCooldown.Prune(log, 200);
            Assert.Single(log);
            Assert.Equal("b", log[0].ClanId);
        }

        [Fact]
        public void Item_relation_cap_matches_the_design()
            => Assert.Equal(5, GraceCooldown.ItemRelationCap);
    }

    /// <summary>
    /// **君恩的两个消费点**（案一 §五）：① 支持度 ×(1＋君恩×2%)（负则反向）；② 君恩 ≥2 的成员不随本派反对。
    /// </summary>
    public class RoyalFavorLayerTests
    {
        [Theory]
        [InlineData(0, 1.00f)]
        [InlineData(5, 1.10f)]
        [InlineData(-5, 0.90f)]
        [InlineData(10, 1.20f)]
        public void Support_multiplier_is_two_percent_per_favour(int favor, float expected)
            => Assert.Equal(expected, RoyalFavorLayer.SupportMultiplier(favor), 3);

        [Theory]
        [InlineData(2, true)]
        [InlineData(1, false)]
        [InlineData(0, false)]
        [InlineData(-3, false)]
        public void Exemption_starts_at_two(int favor, bool expected)
            => Assert.Equal(expected, RoyalFavorLayer.IsExempt(favor));

        [Fact]
        public void Exempt_member_stops_opposing_but_still_supports()
        {
            Assert.Equal(0, RoyalFavorLayer.StanceWithGrace(-1, 2, true));    // 反对 ＋ 享豁免 ⇒ 弃权
            Assert.Equal(-1, RoyalFavorLayer.StanceWithGrace(-1, 1, true));   // 君恩不够 ⇒ 照旧反对
            Assert.Equal(1, RoyalFavorLayer.StanceWithGrace(1, 9, false));    // 支持不受影响
            Assert.Equal(-1, RoyalFavorLayer.StanceWithGrace(-1, 9, false));  // 非"反对君主"的方向不受影响
        }
    }
}
