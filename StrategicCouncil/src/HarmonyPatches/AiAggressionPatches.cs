using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 3 派对层注入：让王国领主的部队按圆桌会议决议行动。
    /// 目标方法经反射探针确认（1.5.2）：
    ///   DefaultMobilePartyAIModel.ShouldConsiderAttacking(MobileParty, MobileParty)
    ///   DefaultMobilePartyAIModel.ShouldConsiderAvoiding(MobileParty, MobileParty)
    /// 各挡位动员强度不同（PatchHelpers.MobilizationIntensity）：
    ///   · 大远征/远征/袭击：全力接战（考虑进攻且不回避），烈度随挡位递增；
    ///   · 骚扰：已列为开战档（PatchHelpers.IsOffensive 含骚扰），会向目标宣战；
    ///           但执行上保持低烈度——领主愿接战（烧村、杀商队、小摩擦），
    ///           却不强令不回避，保留规避强敌的本能；袭击及以上才是全面接战。
    /// </summary>

    [HarmonyPatch(typeof(DefaultMobilePartyAIModel), "ShouldConsiderAttacking")]
    public static class ShouldConsiderAttackingPatch
    {
        static void Postfix(MobileParty __0, MobileParty __1, ref bool __result)
        {
            try
            {
                if (__0 == null || __1 == null || __0.IsMainParty) return;

                // v2.0 三批：战术层开 ⇒ 旧“档位强制接战”让位，改由局部兵力比裁决。
                if (V2CommandSettings.Tactical)
                {
                    if (V2TacticalLayer.ShouldEngage(__0)) __result = true;
                    return;
                }

                var res = PatchHelpers.GetResolution(__0.MapFaction);
                if (res?.TargetKingdom == null) return;
                if (res.TargetKingdom.StringId != __1.MapFaction?.StringId) return;

                if (res.Level == MobilizationLevel.Harass)
                {
                    // 骚扰：开战档但保持低烈度；开战后领主愿接战（烧村/杀商队/小规模摩擦），由 AI 自行判断是否动手。
                    // 开战前（尚未正式宣战）不强制接战，避免宣战前的越界行为。
                    var self = __0.MapFaction as Kingdom;
                    var enemy = __1.MapFaction as Kingdom;
                    if (self != null && enemy != null && self.IsAtWarWith(enemy))
                        __result = true;
                }
                else if (PatchHelpers.IsOffensive(res.Level))
                {
                    // 袭击及以上：全力接战
                    __result = true;
                }
            }
            catch { /* 异常则保持原版判定 */ }
        }
    }

    [HarmonyPatch(typeof(DefaultMobilePartyAIModel), "ShouldConsiderAvoiding")]
    public static class ShouldConsiderAvoidingPatch
    {
        static void Postfix(MobileParty __0, MobileParty __1, ref bool __result)
        {
            try
            {
                if (__0 == null || __1 == null || __0.IsMainParty) return;

                // v2.0 三批：战术层开 ⇒ 只按局部兵力比决定是否规避。
                if (V2CommandSettings.Tactical)
                {
                    if (V2TacticalLayer.ShouldAvoid(__0)) __result = true;
                    return;
                }

                var res = PatchHelpers.GetResolution(__0.MapFaction);
                if (res?.TargetKingdom == null) return;
                if (res.TargetKingdom.StringId != __1.MapFaction?.StringId) return;

                if (res.Level == MobilizationLevel.Harass)
                {
                    // 骚扰：低烈度开战档，不强令不回避——领主保留规避强敌本能，不轻易硬刚大军
                }
                else if (PatchHelpers.IsOffensive(res.Level))
                {
                    // 袭击及以上：正面接战，不回避
                    __result = false;
                }
            }
            catch { }
        }
    }
}
