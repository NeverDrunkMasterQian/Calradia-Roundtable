using System;
using System.Linq;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **编译后**的跷跷板数值表（2026-10-02 立）。
    ///
    /// 与 `tools/audit/audit-tables.ps1` 的 [A]~[E] 分工不同：那边读**源码文本**，这边读**编译产物** ——
    /// 文本检查抓不到的东西正在这一层：`switch` 漏档落进 `default`、枚举新增值没进表、
    /// 字面量被别处覆盖、以及"实现与自己的注释不一致"。
    ///
    /// 断言只写**方向与量级**（不写具体数字）⇒ 调参不会打倒测试，只有"表坏了"才红。
    /// 例外（如 `MilitiaPerDay(GreatExpedition) = +10`）刻意**不在**这里重复登记：
    /// 那是口径决策，登记在 `audit-tables.ps1` 的 `$exceptions` 里（单一数据源）。
    /// </summary>
    public class StanceBalanceTests
    {
        private static readonly MobilizationLevel[] Levels =
            (MobilizationLevel[])Enum.GetValues(typeof(MobilizationLevel));

        /// <summary>中轴档 = `Tick` 为 0 的那一档（不硬编码 Harass 这个名字）。</summary>
        private static MobilizationLevel Neutral => Levels.Single(l => StanceBalance.Tick(l) == 0);

        public static TheoryData<MobilizationLevel> AllLevels()
        {
            var data = new TheoryData<MobilizationLevel>();
            foreach (var l in Levels) data.Add(l);
            return data;
        }

        [Fact]
        public void Six_mobilisation_levels_exist()
        {
            Assert.Equal(6, Levels.Length);
        }

        [Fact]
        public void Tick_is_a_consecutive_ladder_from_minus2_to_plus3()
        {
            var ticks = Levels.Select(StanceBalance.Tick).OrderBy(t => t).ToArray();
            Assert.Equal(new[] { -2, -1, 0, 1, 2, 3 }, ticks);
        }

        [Theory]
        [MemberData(nameof(AllLevels))]
        public void Neutral_axis_is_flat_everywhere(MobilizationLevel level)
        {
            if (level != Neutral) return;   // 只在真正的中轴档上断言

            Assert.Equal(0f, StanceBalance.ProsperityPerDay(level));
            Assert.Equal(0f, StanceBalance.LoyaltyPerDay(level));
            Assert.Equal(0f, StanceBalance.SecurityPerDay(level));
            Assert.Equal(0f, StanceBalance.MilitiaPerDay(level));
            Assert.Equal(0f, StanceBalance.HearthPerDay(level));
            Assert.Equal(1f, StanceBalance.ArmySizeFactor(level));
        }

        [Theory]
        [MemberData(nameof(AllLevels))]
        public void Civic_levels_are_positive_civic_and_below_one_army_factor(MobilizationLevel level)
        {
            if (level == Neutral) return;

            bool civic = StanceBalance.IsCivicStance(level);
            Assert.Equal(StanceBalance.ProsperityPerDay(level) > 0f, civic);   // 定义自洽

            if (civic)
            {
                Assert.True(StanceBalance.ProsperityPerDay(level) > 0f);
                Assert.True(StanceBalance.LoyaltyPerDay(level) > 0f);
                Assert.True(StanceBalance.SecurityPerDay(level) > 0f);
                Assert.True(StanceBalance.ArmySizeFactor(level) < 1f, "civic 档必须削弱军队规模因子");
            }
            else
            {
                Assert.True(StanceBalance.ProsperityPerDay(level) < 0f);
                Assert.True(StanceBalance.ArmySizeFactor(level) > 1f, "military 档必须放大军队规模因子");
            }
        }

        [Theory]
        [MemberData(nameof(AllLevels))]
        public void Magnitudes_stay_in_their_sane_ranges(MobilizationLevel level)
        {
            Assert.InRange(Math.Abs(StanceBalance.ProsperityPerDay(level)), 0f, 100f);
            Assert.InRange(Math.Abs(StanceBalance.LoyaltyPerDay(level)), 0f, 100f);
            Assert.InRange(Math.Abs(StanceBalance.SecurityPerDay(level)), 0f, 100f);
            Assert.InRange(Math.Abs(StanceBalance.MilitiaPerDay(level)), 0f, 100f);
            Assert.InRange(Math.Abs(StanceBalance.HearthPerDay(level)), 0f, 100f);
            Assert.InRange(StanceBalance.ArmySizeFactor(level), 0.0001f, 3f);
            Assert.InRange(StanceBalance.Tick(level), -3, 3);
        }

        [Theory]
        [MemberData(nameof(AllLevels))]
        public void Weight_pair_is_complementary_and_in_unit_range(MobilizationLevel level)
        {
            float military = StanceBalance.MilitaryWeight(level);
            float civic = StanceBalance.CivicWeight(level);

            Assert.Equal(1f, military + civic, 3);   // 跷跷板两端互补
            Assert.InRange(military, 0f, 1f);
            Assert.InRange(civic, 0f, 1f);
        }

        /// <summary>
        /// ⚠️ **已知差距（2026-10-02 由本测试网发现，待用户裁定）**：
        ///
        /// `MilitaryWeight` 的实现是 `t = clamp(Tick, 0, 2); return t / 2f;` ⇒
        /// **Build(-2) / Defend(-1) / Harass(0) 三档全部得 0**，只有 Raid=0.5 / Expedition=1 / GreatExpedition=1。
        /// 而它自己的注释写的是「中轴 0.5，建设端 0，远征端 1」—— 按注释应当是与 `(Tick + 2) / 4f` 同构的**线性映射**
        /// （Build 0 / Defend 0.25 / Harass 0.5 / Raid 0.75 / Expedition 1 / GreatExpedition 1）。
        ///
        /// 为什么**不擅自改**：`MilitaryWeight` 是 **AI 判分**在用的量（注释指向变更案 §3），
        /// 改成线性映射会改变既有判分口径（属行为变更，不是修 bug 的静默动作）。
        /// 用户拍板后：改实现 ⇒ 把本用例的 Skip 去掉即成为验收判据；若确认现有口径才是想要的 ⇒
        /// 把这条用例删掉、改注释（注释与实现必须有一方让路）。
        /// </summary>
        [Fact(Skip = "已知差距：MilitaryWeight 用 tick/2，Build/Defend/Harass 三档塌成 0；文档说中轴 0.5。待用户裁定（改实现 or 改注释）")]
        public void Military_weight_follows_its_documented_mapping()
        {
            Assert.Equal(0.0f, StanceBalance.MilitaryWeight(MobilizationLevel.Build), 3);
            Assert.Equal(0.5f, StanceBalance.MilitaryWeight(Neutral), 3);
            Assert.Equal(1.0f, StanceBalance.MilitaryWeight(MobilizationLevel.GreatExpedition), 3);
            // 线性：建设端 0 → 中轴 0.5 → 远征端 1（逐档等距）
            var byTick = Levels.OrderBy(StanceBalance.Tick).Select(StanceBalance.MilitaryWeight).ToArray();
            for (int i = 1; i < byTick.Length; i++)
                Assert.True(byTick[i] >= byTick[i - 1], "MilitaryWeight 必须随 Tick 单调不减");
        }
    }
}
