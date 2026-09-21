using HarmonyLib;
using TaleWorlds.Localization;
using CalradiaRoundtable.Core;                                  // RoundtableDiagnostics（留痕）

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **命名链路空引用加固**（2026-09-21）。
    ///
    /// **症状**（实机）：立族时 **3 名定制 NPC 一名都造不出来**，且**百科英雄页一开就卡死**。
    ///
    /// **根因**（实机堆栈 + 反编译双重求证，链路如下）：
    ///   `HeroCreator.CreateSpecialHero`
    ///     → `HeroCreator.InitializeHeroFromSettings`：**先 `hero.Clan = clan`，后取名**
    ///     → `Hero.Clan` 的 setter 立刻 `clan.OnLordAdded(this)`（`Hero.cs:501`）
    ///       ⇒ **这个还没起过名的新英雄，此刻已经躺在 `clan.AliveLords` 里**
    ///     → 取名要走 `NameGenerator.GenerateHeroFirstName` → `SelectNameIndex`
    ///       → `NameGenerator.CalculateNameScore`：拿候选名跟 `hero.Clan.AliveLords` 逐个比对
    ///         `name.HasSameValue(item.Name)` / `name.HasSameValue(item.FirstName)`
    ///     → 而 `TextObject.HasSameValue` 的实现是 **`Value == to.Value`，对实参不做 null 保护**
    ///       ⇒ 该英雄此刻的 `Name` / `FirstName` 正是 `null` ⇒ **NRE**。
    ///
    ///   原版 `CalculateNameScore` 里**已经有** `if (item != null)`——**防了 `item`、没防 `item.Name`**，
    ///   缺口就在这里。而"新英雄带着空名先进了名册、再给自己起名"这个顺序是原版写死的，
    ///   所以**这不是我们调用姿势的问题，是原版这条冷门路径的潜在缺陷**
    ///   （只有 `CreateSpecialHero` 传了 `faction`、又要求"生成名字"的玩法才会踩到）。
    ///
    /// **为什么在 `TextObject.HasSameValue` 上修，而不是在 `CalculateNameScore` 上修**：
    ///   1. **语义完全正确**：**"没有名字"当然与任何名字都不相同**，返回 false 不是将就，是正解；
    ///   2. 空名英雄不参与重名惩罚，**正是原版本来的意图**（否则语义上等于把 `null` 当成一个具体名字去撞）；
    ///   3. 同一类炸点**不止一处**——`NameGenerator.GenerateClanName` 里的
    ///      `t.Name.HasSameValue(clanNameElement)` 是同样写法，一处加固一并兜住，
    ///      不必等它哪天再崩一次；
    ///   4. 不必反射 `NameGenerator` 的私有成员（`_nameCodeAndCount` / `CreateNameCode`），
    ///      也就没有"字段改名即静默失效"的脆弱性。
    ///
    /// **作用域与风险**：`TextObject` 是全局基础类，但本补丁**只在实参为 null 时接管**；
    /// 实参非 null 时原样放行原实现 ⇒ **对一切正常逻辑零影响**。
    /// 而"实参为 null"在原版下**必崩**，故不存在任何依赖该崩溃的代码路径。
    ///
    /// **与自愈的分工**：本补丁负责**不再产生**空名英雄（根治）；
    /// 已经产生的坏档由 `ClanFoundationEngine.HealBlankHeroNames()` 补名（止血）。
    /// </summary>
    [HarmonyPatch(typeof(TextObject), nameof(TextObject.HasSameValue))]
    public static class TextObjectNullGuardPatch
    {
        /// <summary>只在首次触发时留一条痕——本方法在热路径上，不能每次都写日志。</summary>
        private static bool _reported;

        /// <summary>
        /// 返回 false ＝ 跳过原实现，由本方法直接给出结果。
        /// 实参齐全时返回 true，交回原版 `Value == to.Value`。
        /// </summary>
        private static bool Prefix(TextObject __instance, TextObject to, ref bool __result)
        {
            if (to != null && __instance != null) return true;      // 常态：原样放行

            __result = false;                                       // null 与任何文本都"值不相同"

            if (!_reported)
            {
                _reported = true;
                try
                {
                    RoundtableDiagnostics.Log(
                        "[命名加固] 拦下一次 TextObject.HasSameValue 的空引用（原版此处必崩）："
                        + $"instance={((object)__instance == null ? "null" : "ok")}"
                        + $"｜arg={(to == null ? "null" : "ok")}"
                        + "。多半是「刚挂进家族、尚未起名」的新英雄被当作了取名参照系。");
                }
                catch { }
            }

            return false;
        }
    }
}
