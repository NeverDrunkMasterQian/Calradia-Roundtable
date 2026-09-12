using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 3.2 募兵/规模强度注入：按圆桌会议动员等级缩放领主野战部队的"队伍规模上限"。
    /// 上限抬高 → 领主 AI 自然募兵填满 → 动员越高的王国，在外作战的军团越大。
    /// 目标方法（1.5.2 实测签名，已从游戏 DLL 元数据确认）：
    ///   DefaultPartySizeLimitModel.CalculateMobilePartyMemberSizeLimit(MobileParty party, bool includeDescriptions = false) : ExplainedNumber
    /// 仅作用于移动中的领主部队（party != null 且非玩家本体），不动驻军、不缩放玩家。
    /// </summary>
    [HarmonyPatch(typeof(DefaultPartySizeLimitModel), "CalculateMobilePartyMemberSizeLimit")]
    public static class PartySizeLimitPatch
    {
        static void Postfix(MobileParty __0, bool __1, ref ExplainedNumber __result)
        {
            try
            {
                if (__0 == null || __0.IsMainParty) return; // 只影响野外部队，且放过玩家本体

                var res = PatchHelpers.GetResolution(__0.MapFaction);
                if (res == null) return;

                float factor = MobilizationFactor(res.Level);
                // 国家行为规则（变更案 §5）：军团规模再按战略文化加权（西帝国/斯特吉亚 1.5 倍、巴旦尼亚 1.3 倍）
                float cultureFactor = StrategicCultureFactory.Get(__0.MapFaction as Kingdom).ArmySizeMultiplier;
                float total = factor * cultureFactor;
                if (total == 1f) return;

                // ExplainedNumber 用绝对增量缩放：在现有结果上叠加 (total-1) 倍，即整体乘以 total
                float current = __result.ResultNumber;
                __result.Add(current * (total - 1f), new TextObject(RoundtableConstants.ModName));
            }
            catch { /* 任一异常退回原版上限 */ }
        }

        /// <summary>
        /// 动员等级 → 规模系数。建设/防御收缩、袭击+逐级放大，使"国家战略"体现在军团体量上。
        /// 2026-09-12 强化：大远征部队规模翻倍（2.0×），与其"两年清空忠诚、一年 -5000 繁荣"
        /// 的沉重国耗对等——总动员就是倾国之力、军团体量暴涨，否则没人肯付那个代价。
        /// </summary>
        private static float MobilizationFactor(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => 0.8f,
            MobilizationLevel.Defend => 0.9f,
            MobilizationLevel.Harass => 1.0f,
            MobilizationLevel.Raid => 1.30f,
            MobilizationLevel.Expedition => 1.60f,
            MobilizationLevel.GreatExpedition => 2.00f,
            _ => 1.0f
        };
    }
}
