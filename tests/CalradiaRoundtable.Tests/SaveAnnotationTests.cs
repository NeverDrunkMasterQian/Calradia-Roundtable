using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **存档标注门禁（C# 侧）**（**2026-10-06 全量代码审核 P0-1/P0-2**）：
    /// 与 `tools\audit\audit-save.ps1` 的 [F]/[G] 同一判据 —— 脚本守命令行门禁，这里守 `dotnet test`。
    ///
    /// 为什么需要这两道：`ClanPactRecord.Kind` 与 `GraceRecord`/`AiActionRecord` 的**全部成员**
    /// 曾经一个 `[SaveableProperty]` 都没有，表现是"功能照跑、**读档即静默失效**"
    /// （存档系统只回条数、不回字段）——编译、当时的单测、当时的门禁**全都看不见**。
    /// 本组测试把"**进了存档的类，其每个公开实例成员都必须带标注**"钉死，新增字段忘了标注即红。
    /// </summary>
    public class SaveAnnotationTests
    {
        /// <summary>凡进存档的模型类（新增一个就在此登记一个；判据＝它被 `SyncData` 链引用）。</summary>
        private static readonly Type[] SaveableModels =
        {
            typeof(RoundtableSaveState), typeof(RoundtableLoanSnapshot),
            typeof(ClanObedienceRecord), typeof(ViolationEntry),
            typeof(KingdomSocialSnapshot), typeof(ClanPactRecord), typeof(ClanFaction),
            typeof(ClanMotionRecord), typeof(ClanFoundationRecord), typeof(WarObjective),
            typeof(PactFavorRecord), typeof(PactBetrayalRecord), typeof(RoyalFavorRecord),
            typeof(GraceRecord), typeof(AiActionRecord),
        };

        private static bool IsSaveable(MemberInfo m)
            => m.GetCustomAttributes(false).Any(a =>
                   a.GetType().Name == "SaveablePropertyAttribute" || a.GetType().Name == "SaveableFieldAttribute");

        [Fact]
        public void Every_saveable_model_member_is_annotated()
        {
            var missing = new List<string>();
            foreach (var t in SaveableModels)
            {
                foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance)
                                   .Where(f => !f.IsInitOnly && !f.IsLiteral))
                    if (!IsSaveable(f)) missing.Add($"{t.Name}.{f.Name}（字段）");

                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                   .Where(p => p.CanWrite))
                    if (!IsSaveable(p)) missing.Add($"{t.Name}.{p.Name}（属性）");
            }

            Assert.True(missing.Count == 0,
                "以下成员在存档类里却没有 [SaveableProperty]/[SaveableField] ⇒ 读档会静默丢字段：\n  "
                + string.Join("\n  ", missing));
        }

        [Fact]
        public void Each_saveable_model_has_at_least_one_annotated_member()
        {
            var empty = SaveableModels
                .Where(t => !t.GetFields(BindingFlags.Public | BindingFlags.Instance).Any(IsSaveable)
                            && !t.GetProperties(BindingFlags.Public | BindingFlags.Instance).Any(IsSaveable))
                .Select(t => t.Name).ToList();

            Assert.True(empty.Count == 0,
                "以下已注册/已使用的存档类**一个标注都没有** ⇒ 只存得下条数、字段全空：\n  "
                + string.Join("\n  ", empty));
        }

        [Fact]
        public void Pact_kind_is_persisted()
        {
            // P0-1 定点反证：类别必须进存档，否则"三类私盟"一读档就退化成军事
            Assert.True(IsSaveable(typeof(ClanPactRecord).GetProperty(nameof(ClanPactRecord.Kind))),
                "ClanPactRecord.Kind 必须带 [SaveableProperty]（2026-10-06 P0-1）");
        }

        [Fact]
        public void Cooldown_rows_are_persisted()
        {
            // P0-2 定点反证：两张频控表的关键字段必须进存档
            Assert.True(IsSaveable(typeof(GraceRecord).GetProperty(nameof(GraceRecord.Day))),
                "GraceRecord.Day 必须进存档（恩典冷却 180 天/周限的判据）");
            Assert.True(IsSaveable(typeof(AiActionRecord).GetProperty(nameof(AiActionRecord.Day))),
                "AiActionRecord.Day 必须进存档（AI 动作频控的判据）");
        }

        [Fact]
        public void Abdication_state_is_persisted()
        {
            // P0-4 定点反证：逼宫冷却与连续碾压天数必须随档，否则反复读档即可刷穿
            Assert.True(IsSaveable(typeof(RoundtableSaveState).GetProperty(nameof(RoundtableSaveState.AbdicationDay))),
                "RoundtableSaveState.AbdicationDay 必须进存档（成功 420 天／失败 90 天冷却）");
            Assert.True(IsSaveable(typeof(RoundtableSaveState).GetProperty(nameof(RoundtableSaveState.DominanceDays))),
                "RoundtableSaveState.DominanceDays 必须进存档（寡头连续碾压 30 天闸）");
        }
    }
}
