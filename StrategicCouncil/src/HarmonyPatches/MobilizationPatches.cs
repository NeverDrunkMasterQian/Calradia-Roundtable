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

                // **政体大修 · 批二（联邦）**：**私盟的部队规模加成** —— 军事盟每份 +档案值（联邦 10%），
                //   政治盟取**一半**（用户："给家族部队一些部队上限增强，也不用太多"）。
                //   ⚠️ 其余政体档案值为 0 ⇒ 本段**整体不进**（先把"有没有加成"判掉，避免热路径开销）。
                var kingdom = __0.MapFaction as Kingdom;
                if (kingdom != null)
                {
                    var gov = RoundtableEngine.GetGovernment(kingdom);
                    if (gov.PactMilitarySizeBonus > 0f)
                    {
                        var clan = __0.ActualClan ?? __0.LeaderHero?.Clan;
                        if (clan != null)
                        {
                            var st = RoundtableEngine.GetOrCreateState(kingdom);
                            int mil = RoundtableEngine.PactKindCountOf(st, clan, PactKinds.Military);
                            int pol = RoundtableEngine.PactKindCountOf(st, clan, PactKinds.Political);
                            float pactBonus = mil * gov.PactMilitarySizeBonus + pol * gov.PactMilitarySizeBonus * 0.5f;
                            if (pactBonus > 0f) total *= 1f + pactBonus;
                        }
                    }
                }

                if (total == 1f) return;

                // ExplainedNumber 用绝对增量缩放：在现有结果上叠加 (total-1) 倍，即整体乘以 total
                float current = __result.ResultNumber;
                // **2026-10-06 性能批 A2**：标签改**单例**（`PatchHelpers.ExplanationSource`）——
                // 本方法在 UI 循环里被反复调用，原先每次命中都 `new TextObject(...)`。
                __result.Add(current * (total - 1f), PatchHelpers.ExplanationSource);
            }
            catch { /* 任一异常退回原版上限 */ }
        }

        /// <summary>
        /// 动员等级 → 规模系数（2026-09-23 **收拢到 <see cref="StanceBalance.ArmySizeFactor"/>**，
        /// 即"档位跷跷板"的军事侧；取值一字未改，纯搬移）。
        ///
        /// 建设/防御收缩、袭击以上逐级放大，使"国家战略"体现在军团体量上；
        /// 大远征 2.0× 与其沉重的内政代价对等——总动员就是倾国之力、军团体量暴涨。
        /// </summary>
        private static float MobilizationFactor(MobilizationLevel level) => StanceBalance.ArmySizeFactor(level);
    }
}
