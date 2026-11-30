using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **v2.0.0 四批**：在原生影响力实际扣费后确认“实付/余额 before→after”。
    ///
    /// 目标方法经 shipped assembly 确认：`ChangeClanInfluenceAction.Apply(Clan, Single)` 为 public static。
    /// 只在 `ArmyInfluenceLedger` 有对应待确认记录时写日志；不改金额、不改扣费路径。
    /// </summary>
    [HarmonyPatch(typeof(ChangeClanInfluenceAction), "Apply")]
    public static class ArmyInfluenceApplyPatch
    {
        private static void Prefix(Clan clan, ref float __state)
        {
            try { __state = clan?.Influence ?? 0f; } catch { __state = 0f; }
        }

        private static void Postfix(Clan clan, float amount, float __state)
        {
            try
            {
                if (clan == null) return;
                ArmyInfluenceLedger.CompleteCharge(clan, amount, __state, clan.Influence);
            }
            catch { }
        }
    }
}
