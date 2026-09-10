using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;   // DefaultTargetScoreCalculatingModel：真正带方法体的实现
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 4 决议落实：让 AI 在给敌据点打分时，对"决议矛头指向类型"的据点大幅加分，
    /// 从而真正优先进攻对应据点（村镇/城堡/城市/国家），而非平均分散。
    /// 钩子经反射探针确认（1.5.2）：GetTargetScoreForFaction 是所有 AI 攻城/劫掠目标选取的统一打分入口
    /// （被 AiMilitaryBehavior.CalculateMilitaryBehaviorForSettlement 调用）。
    ///
    /// 关键修正（曾长期静默失效）：必须打在 DefaultTargetScoreCalculatingModel 上，不能打抽象基类
    /// TargetScoreCalculatingModel。反射探针实测：
    ///   TargetScoreCalculatingModel.GetTargetScoreForFaction        → ABSTRACT, body=False（无 IL 体）
    ///   DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction → virtual,  body=True （可注入）
    /// 抽象方法没有方法体，Harmony 无处注入 IL，PatchAll 会抛 HarmonyException——
    /// 启动日志里那行 "Patching exception in method abstract virtual ..." 即由此而来，
    /// 且因本类当时未列入 TryPatchIndividually，连重试机会都没有，导致整个 AI 目标引导从未生效。
    ///
    /// 参数类型说明：missionType 为 Army.ArmyTypes（嵌套枚举，全名 TaleWorlds.CampaignSystem.Army+ArmyTypes），
    /// 此写法经探针确认无误，勿改成顶层 ArmyTypes（该类型不存在）。
    /// </summary>
    [HarmonyPatch(typeof(DefaultTargetScoreCalculatingModel), "GetTargetScoreForFaction")]
    public static class TargetScorePatch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement targetSettlement, Army.ArmyTypes missionType, MobileParty mobileParty, float ourStrength, ref float __result)
        {
            try
            {
                if (targetSettlement == null || mobileParty == null || __result <= 0f) return;
                float boost = RoundtableEngine.GetResolutionTargetBoost(mobileParty.MapFaction, targetSettlement, missionType);
                if (boost != 1f) __result *= boost;
            }
            catch { /* 异常则保持原版打分 */ }
        }
    }
}
