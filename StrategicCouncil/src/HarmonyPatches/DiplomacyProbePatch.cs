using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using CalradiaRoundtable.Core;                 // RoundtableDiagnostics

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **议和判定 · 只读取证探针**（**2026-10-18 用户实测**，第一步"只取证不改行为"）。
    ///
    /// **要回答的问题**：玩家（阿斯加兰德）向瓦兰迪亚求和，"敌人未肯议和（缺乏支持）"，
    /// 诊断日志显示
    ///   · (你 → 瓦兰迪亚) = **+681,897**（你很想和）
    ///   · (瓦兰迪亚 → 你) = **−1,160,499**（它不肯）
    /// ⇒ **原版评分是百万级尺度**，而 MOD 的修正（`PeaceBias` +400、`PeaceWeight` 数百）
    ///   加起来不到 0.1%，**根本翻转不了结论**。
    ///
    /// **所以必须先量出三件事**（本文件只做这件事，一行行为都不改）：
    ///   ① `GetDecisionMakingThreshold` —— **决策门槛**（分数要高过多少才成立）；
    ///   ② `IsPeaceSuitable` —— 原版**终审**结论（我们改分数最终就落到它）；
    ///   ③ `GetWarProgressScore` —— 原版**自己算的战事进展**（图 2 那个 48 : 0），
    ///      说明"战况"原版本来就有，**不必自建伤亡统计**。
    ///
    /// 取证口径：`LogOncePerDay`（每国每日一行）⇒ 有界、不刷屏。
    /// </summary>
    internal static class PeaceProbe
    {
        internal static void Log(string key, string line)
        {
            try { PatchHelpers.LogOncePerDay(key, line); } catch { }
        }
    }

    /// <summary>① **决策门槛**：分数高过它才算"愿意"。单位与原版评分同尺。</summary>
    [HarmonyPatch(typeof(DefaultDiplomacyModel), "GetDecisionMakingThreshold")]
    public static class ThresholdProbe
    {
        private static void Postfix(IFaction __0, ref float __result)
        {
            try
            {
                var k = __0 as Kingdom;
                if (k == null) return;
                PeaceProbe.Log("thr:" + k.StringId,
                    $"[议和门槛] {k.Name} 的决策门槛 = **{__result:F0}**");
            }
            catch { }
        }
    }

    /// <summary>② **是否适合议和**（原版终审）：看它在我们改完分数之后给出什么结论。</summary>
    [HarmonyPatch(typeof(DefaultDiplomacyModel), "IsPeaceSuitable")]
    public static class PeaceSuitableProbe
    {
        private static void Postfix(IFaction __0, IFaction __1, ref bool __result)
        {
            try
            {
                var a = __0 as Kingdom;
                var b = __1 as Kingdom;
                if (a == null || b == null) return;
                PeaceProbe.Log("suit:" + a.StringId + ":" + b.StringId,
                    $"[议和终审] {a.Name} × {b.Name} ⇒ **{(__result ? "可谈" : "拒绝")}**");
            }
            catch { }
        }
    }

    /// <summary>
    /// ③ **战事进展**（原版自带）：`ExplainedNumber.ResultNumber` 就是界面上显示的进度。
    /// 这一项证明"战况"在原生模型里存在 —— 后续若要按战况加权，应当**复用它**而不是自建统计。
    /// </summary>
    [HarmonyPatch(typeof(DefaultDiplomacyModel), "GetWarProgressScore")]
    public static class WarProgressProbe
    {
        private static void Postfix(IFaction __0, IFaction __1, ref ExplainedNumber __result)
        {
            try
            {
                var a = __0 as Kingdom;
                var b = __1 as Kingdom;
                if (a == null || b == null) return;
                PeaceProbe.Log("prog:" + a.StringId + ":" + b.StringId,
                    $"[战事进展] {a.Name} 对 {b.Name} = **{__result.ResultNumber:F1}**（原生口径，界面显示同一个数）");
            }
            catch { }
        }
    }
}
