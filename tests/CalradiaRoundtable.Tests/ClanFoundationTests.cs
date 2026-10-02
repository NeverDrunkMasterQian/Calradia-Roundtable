using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CalradiaRoundtable.Core;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **立族核心**的编译后检查（2026-10-02 立）。
    ///
    /// ⚠️ **本类里的"数值表"用例一律 Skip**，原因（2026-10-02 实测取证）：
    /// `ClanFoundationEngine` 的静态初始化器会读 `DefaultTraits.Valor` 等，
    /// 而 `DefaultTraits` / `DefaultSkills` 这些**只有游戏进程初始化后才非 null** ——
    /// 在游戏外的测试进程里 `.cctor` 直接抛 `NullReferenceException`（堆栈可见
    /// `TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultTraits.get_Valor()`），
    /// 于是**整个类型都不可用**（连 `CombatTable` 的调用都会以 TypeInitializationException 收场）。
    ///
    /// 那批口径由 `tools/audit/audit-tables.ps1` 的 **[F]~[J]** 在**源码层**守（同一份口径的静态面）；
    /// 这里保留 Skip 用例当"占位 + 判据"：若将来做了游戏内测试宿主（或改成不依赖 DefaultTraits 的写法），
    /// 去掉 Skip 即可直接用。
    ///
    /// **能跑的**：`AttitudeKeyOf`（不碰静态字段 ⇒ `beforefieldinit` 语义下不需要跑 `.cctor`）。
    /// </summary>
    public class ClanFoundationTests
    {
        private static readonly Type Engine = typeof(ClanFoundationEngine);
        private static readonly Type CombatProfileType = Engine.GetNestedType("CombatProfile", BindingFlags.NonPublic);
        private static readonly Type CivilProfileType = Engine.GetNestedType("CivilProfile", BindingFlags.NonPublic);

        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
        private const string NeedsGameContext =
            "需要游戏进程上下文：ClanFoundationEngine 的静态初始化器读 DefaultTraits/DefaultSkills，游戏外必抛 NRE（源码层同口径见 audit-tables [F]~[J]）";

        private static int EngineConst(string name)
        {
            var f = Engine.GetField(name, PrivateStatic);
            Assert.True(f != null, $"私有常量 {name} 不存在（改名了？）");
            return (int)f.GetValue(null);
        }

        private static IDictionary Table(string method, Type enumType, string enumName)
        {
            var mi = Engine.GetMethod(method, PrivateStatic);
            Assert.True(mi != null, $"私有方法 {method} 不存在（改名了？）");
            var arg = Enum.Parse(enumType, enumName);
            return (IDictionary)mi.Invoke(null, new object[] { arg });
        }

        private static int Sum(IDictionary table)
        {
            int sum = 0;
            foreach (DictionaryEntry e in table) sum += (int)e.Value;
            return sum;
        }

        [Fact(Skip = NeedsGameContext)]
        public void Combat_table_has_eight_skills_per_profile_and_matches_its_budget()
        {
            int budget = EngineConst("CombatBudget");
            Assert.True(budget > 0);

            foreach (var name in Enum.GetNames(CombatProfileType))
            {
                var t = Table("CombatTable", CombatProfileType, name);
                Assert.Equal(8, t.Count);
                Assert.Equal(budget, Sum(t));
                foreach (DictionaryEntry e in t) Assert.True((int)e.Value > 0, $"{name}: 技能点数必须为正");
            }
        }

        [Fact(Skip = NeedsGameContext)]
        public void Civil_table_has_ten_skills_per_profile_and_matches_its_budget()
        {
            int budget = EngineConst("CivilBudget");
            Assert.True(budget > 0);

            foreach (var name in Enum.GetNames(CivilProfileType))
            {
                var t = Table("CivilTable", CivilProfileType, name);
                Assert.Equal(10, t.Count);
                Assert.Equal(budget, Sum(t));
                foreach (DictionaryEntry e in t) Assert.True((int)e.Value > 0, $"{name}: 技能点数必须为正");
            }
        }

        [Fact(Skip = NeedsGameContext)]
        public void The_two_skill_tables_are_disjoint_and_cover_the_vanilla_eighteen()
        {
            var combat = new HashSet<object>();
            var civil = new HashSet<object>();

            foreach (var name in Enum.GetNames(CombatProfileType))
                foreach (DictionaryEntry e in Table("CombatTable", CombatProfileType, name))
                    combat.Add(e.Key);
            foreach (var name in Enum.GetNames(CivilProfileType))
                foreach (DictionaryEntry e in Table("CivilTable", CivilProfileType, name))
                    civil.Add(e.Key);

            var both = combat.Intersect(civil).ToList();
            Assert.True(both.Count == 0, "同一技能出现在两张表里：" + string.Join(", ", both.Select(o => o.ToString())));

            var union = new HashSet<object>(combat);
            union.UnionWith(civil);
            Assert.Equal(18, union.Count);   // 原版 18 项技能的全覆盖
        }

        [Fact(Skip = NeedsGameContext)]
        public void Trait_pool_is_three_positive_plus_two_negative()
        {
            var field = Engine.GetField("FounderTraitPool", PrivateStatic);
            Assert.True(field != null, "FounderTraitPool 不存在（改名了？）");

            var pool = ((Array)field.GetValue(null)).Cast<object>().ToList();
            int positives = EngineConst("FounderPositiveTraitCount");
            int magnitude = EngineConst("FounderTraitMagnitude");

            Assert.Equal(3, positives);                                   // 口径：三正两负
            Assert.Equal(positives + 2, pool.Count);                      // 池 = 正 + 负
            Assert.True(magnitude >= 1);
            Assert.Equal(pool.Count, pool.Where(x => x != null).Distinct().Count());
        }

        [Theory]
        [InlineData(-100, "attitude_hate")]
        [InlineData(-50, "attitude_hate")]
        [InlineData(-49, "attitude_hostile")]
        [InlineData(-15, "attitude_hostile")]
        [InlineData(-14, "attitude_neutral")]
        [InlineData(14, "attitude_neutral")]
        [InlineData(15, "attitude_friendly")]
        [InlineData(49, "attitude_friendly")]
        [InlineData(50, "attitude_warm")]
        [InlineData(1000, "attitude_warm")]
        public void Attitude_key_boundaries_are_exact(int relation, string expected)
        {
            // 边界即"玩家的可见档位口径"：-50 / -15 / 15 / 50 —— 改动它会改玩家的反馈，必须显式
            Assert.Equal(expected, ClanFoundationEngine.AttitudeKeyOf(relation));
        }

        [Fact]
        public void Attitude_keys_are_never_empty()
        {
            for (int r = -200; r <= 200; r += 5)
                Assert.False(string.IsNullOrEmpty(ClanFoundationEngine.AttitudeKeyOf(r)));
        }
    }
}
