using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using CalradiaRoundtable.Core;                       // ClanFoundationRegistry / RoundtableDiagnostics / RoundtableEngine

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **我们立的家族 · 兜底保命**（**2026-09-27**）——不让原版"**独立家族 28 天生存期**"把它们清掉。
    ///
    /// **机制（IL token 反解 + 实机栈，双实证）**：
    ///   · 家族若 **无王国 ＋ 无据点**，原版 `FactionDiscontinuationCampaignBehavior` 会把它登记进
    ///     `_independentClans`（`AddIndependentClan` → `CampaignTime.DaysFromNow(...)`），
    ///     给 **28 天**（`SurvivalDurationForIndependentClanInDays = 28`，反射读值）找东家；
    ///   · 每日 `DailyTickClan`：`_independentClans[clan]` 若 `CampaignTime.IsPast` ⇒ `DiscontinueClan`
    ///     ⇒ `DestroyClanAction.Apply` ⇒ **整族消失**；
    ///   · `CanClanBeDiscontinued` 的 IL 引用：`IsBanditFaction / IsMinorFaction / IsRebelClan /
    ///     Kingdom / PlayerClan / Settlements` ⇒ 判据＝「**非土匪·非小派系·非叛军·非玩家家族 ＋ 无国 ＋ 无地**」
    ///     ⇒ **我们立的族全在射程内**（它们既不是小派系，也不是玩家家族）。
    ///   · 实机栈（`council_debug.log` 09-27 21:27:28，`巴努·亚塔什`）：
    ///     `DestroyClanAction.Apply ← FactionDiscontinuationCampaignBehavior.DailyTickClan ← …DailyTickClan`。
    ///
    /// **这条链解释了用户那句「莫名被灭族」**：不是原版无故灭族，也不是本 MOD 删的 —— 是
    /// **退盟（`Kingdom=null`）⇒ 变成独立家族 ⇒ 28 天没找到新东家 ⇒ 原版按设计清理**。
    /// ⇒ 本 MOD 的对策是**两层**：
    ///   ① **主动自救**：`ClanFoundationEngine.RescueHomelessFoundedClans()`（每日替它找东家，优先母家国）；
    ///   ② **兜底保命**：本补丁（找不到东家 / 族长已亡的"残壳"情形下**也不销毁**）。
    ///
    /// **为什么挂在 `DiscontinueClan` 上（而不是 `CanClanBeDiscontinued`）**：
    ///   `DailyTickClan` 的 IL 里**只出现** `_independentClans` / `IsPast` / `DiscontinueClan`
    ///   —— **它不调 `CanClanBeDiscontinued`** ⇒ 只拦判据方法**拦不住**这条链 ✗。
    ///   两个都挂：`DiscontinueClan` 是**真正止销毁**的那一刀；`CanClanBeDiscontinued` 是判据侧的同口径声明
    ///   （该方法若被别处用来问"这家能不能清"，答案也应一致）。
    ///
    /// **作用域与风险**：
    ///   · **只拦"我们立的"**（`ClanFoundationRegistry` 登记过的 `NewClanId`）——原版家族一律放行，
    ///     行为与不打补丁**逐字一致** ✓；
    ///   · 跳过的后果是"这家**多活一天**"（另有 `RescueHomelessFoundedClans` 每日尝试让它归国）
    ///     ⇒ **不会**产生"永久无主的僵尸家族"（无存活族长那种"残壳"另有自愈路径）；
    ///   · **不改任何数据、不写存档字段**：唯一状态是"日志节流"用的静态表（运行期内存 ✓）。
    ///
    /// **留痕（红线 4）**：写出家族名 / id / 封地数 / 成员数 / 存活领主数 / 无国状态，
    /// 并按**游戏日**节流（同一天只报一次，避免 `_independentClans` 每日重触发导致刷屏）。
    /// </summary>
    [HarmonyPatch(typeof(FactionDiscontinuationCampaignBehavior), "DiscontinueClan")]
    public static class FoundedClanDiscontinueGuardPatch
    {
        /// <summary>日志节流：clanId → 上次留痕的游戏日（运行期内存，不进存档）。</summary>
        private static readonly Dictionary<string, int> _lastLogDay = new Dictionary<string, int>();

        /// <summary>返回 false ＝ **不执行原版销毁**（我们立的家族保命）。</summary>
        /// <summary>**保命预算**：我们立的家族最多被"多活"这么多天，到期即放行原版（见 P1-13 说明）。</summary>
        private const int RescueBudgetDays = 60;

        private static bool Prefix(Clan clan)
        {
            // **P2-19（2026-10-01 交叉审核）**：整个 Prefix 包护栏——补丁内任何异常都会**逃逸进原版调用栈**
            // （那是 2026-09-26 崩溃的同一形态）。返回 `true` ＝ **放行原版**，是本补丁最保守的失败姿态
            //（最多"少救一次家族"，绝不把游戏带崩）。
            // ⚠️ 块内刻意保持原缩进（最小 diff：行为修复优先）。
            try
            {
            if (!IsOurs(clan)) return true;          // 原版家族 ⇒ 放行原版，行为不变


            // **P1-13（2026-10-01 交叉审核）**：原实现"一律 `return false`"**没有终止条件**——
            // 它连原体的 `_independentClans.Remove(clan)` 一起跳过 ⇒ 该族若持续"无国无地"就**每天重触发、
            // 永远不被清理**，与自救死角叠加会产出**永久僵尸家族**（与本类 doc 的断言相反）。
            // 现改为**显式预算**（两条件任一即放行，交回原版 GC）：
            //   ① 族内**已无存活领主** ⇒ 无可救；② 已多活满 `RescueBudgetDays` ⇒ 到期待遇结束。
            var rec = ClanFoundationRegistry.FindByClan(clan.StringId);
            int age = rec != null ? RoundtableEngine.CurrentDay - rec.FoundedDay : 0;
            int alive = clan.AliveLords?.Count ?? 0;

            if (alive == 0)
            {
                LogOnce(clan, $"**放行原版销毁**（族内已无存活领主，已多活 {age} 天）");
                return true;
            }
            if (age >= RescueBudgetDays)
            {
                LogOnce(clan, $"**放行原版销毁**（保命预算 {RescueBudgetDays} 天已到，已多活 {age} 天）");
                return true;
            }

            LogOnce(clan, $"**拦下原版销毁**（独立家族 28 天到期；保命第 {age}/{RescueBudgetDays} 天）");
            return false;                            // 保命：不销毁
            }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·保命] Prefix 顶层异常（已放行原版）：{ex.GetType().Name}: {ex.Message}");
                return true;
            }
            }



        internal static bool IsOurs(Clan clan)
            => clan?.StringId != null && ClanFoundationRegistry.FindByClan(clan.StringId) != null;

        internal static void LogOnce(Clan clan, string what)
        {
            try
            {
                int day = RoundtableEngine.CurrentDay;
                if (_lastLogDay.TryGetValue(clan.StringId, out int last) && last == day) return;
                _lastLogDay[clan.StringId] = day;

                RoundtableDiagnostics.LogError(
                    $"[立族·保命] {what}：「{clan.Name}」（{clan.StringId}）"
                    + $"｜王国={(clan.Kingdom?.Name?.ToString() ?? "**无**")}"
                    + $"｜封地 {clan.Fiefs?.Count ?? 0}｜成员 {clan.Heroes?.Count ?? 0}"
                    + $"｜存活领主 {clan.AliveLords?.Count ?? 0}"
                    + $"｜第 {day} 天"
                    + "｜对策：每日由 `RescueHomelessFoundedClans` 找东家（优先母家国）");
            }
            catch { /* 留痕失败绝不影响主流程 */ }
        }
    }

    /// <summary>
    /// **判据侧同口径**（同上机制的第二个挂点）：被问"这家能不能清"时，**我们立的**一律答"不能"。
    ///
    /// ⚠️ `DailyTickClan` **不调**本方法（见 <see cref="FoundedClanDiscontinueGuardPatch"/> 的说明），
    ///    所以它**不是**止销毁的那一刀；挂它是为了"判据与处置口径一致"——若原版别处（或日后版本）
    ///    用它来问我们立的家族，答案也应当是"不能清"。
    /// </summary>
    [HarmonyPatch(typeof(FactionDiscontinuationCampaignBehavior), "CanClanBeDiscontinued")]
    public static class FoundedClanDiscontinueJudgementPatch
    {
        /// <summary>返回 false ＝ **不执行原实现**（原实现返回 bool，`ref` 参数回写结果）。</summary>
        private static bool Prefix(Clan clan, ref bool __result)
        {
            // **P2-19（2026-10-01 交叉审核）**：同上，整个 Prefix 包护栏；异常时 `return true` ＝ 交还原实现。
            try
            {
            if (!FoundedClanDiscontinueGuardPatch.IsOurs(clan)) return true;

            FoundedClanDiscontinueGuardPatch.LogOnce(clan, "判据侧拦下（CanClanBeDiscontinued ⇒ false）");
            __result = false;
            return false;
            }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·保命] 判据侧 Prefix 顶层异常（已放行原实现）：{ex.GetType().Name}: {ex.Message}");
                return true;
            }
        }

    }
}
