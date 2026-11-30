using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **v2.0 三批 · P-LEAD 落地**：改写原生
    /// `HeroSpawnCampaignBehavior.GetBestAvailableCommander(Clan)` 的返回值。
    ///
    /// 探针证据（1.5.7 shipped assembly）：该方法是 **private Hero (Clan clan)**，
    /// 由 `ConsiderSpawningLordParties` 调用；原方法内部用 `GetHeroPartyCommandScore` 选人。
    /// 本补丁只换选人结果，不改“是否建队/带多少兵”。玩家家族直接放行。
    /// </summary>
    public static class V2LeaderSelectionPatch
    {
        public static void Install(Harmony harmony)
        {
            try
            {
                var type = AccessTools.TypeByName(
                    "TaleWorlds.CampaignSystem.CampaignBehaviors.HeroSpawnCampaignBehavior");
                var target = type == null ? null : AccessTools.Method(type, "GetBestAvailableCommander",
                    new[] { typeof(Clan) });
                if (target == null)
                {
                    RoundtableDiagnostics.LogError("[V2·人事] P-LEAD 目标方法未找到 ⇒ 选将补丁跳过");
                    return;
                }

                harmony.Patch(target,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(V2LeaderSelectionPatch), nameof(Prefix))));
                RoundtableDiagnostics.LogError(
                    "[V2·人事] P-LEAD 补丁已挂：" + (target.DeclaringType?.FullName ?? "?") + "." + target.Name);
            }
            catch (Exception ex)
            {
                // 探针已过；挂载失败只记录，不影响游戏。
                RoundtableDiagnostics.LogError(
                    $"[V2·人事] P-LEAD 补丁挂载失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        private static bool Prefix(Clan clan, ref Hero __result)
        {
            try
            {
                if (!V2CommandSettings.LeaderSelection) return true;
                if (clan == null || clan == Clan.PlayerClan) return true;   // 玩家家族豁免

                var pick = V2LeaderSelection.SelectForClan(clan);
                if (pick == null) return true;

                __result = pick;
                return false;
            }
            catch { return true; }
        }
    }
}
