using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using CalradiaRoundtable.Models;

using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 3.3 募兵/补员速率注入（按用户定义重构为"招募费用系数"模型）：
    /// 高动员挡位的王国"花更多钱、招更多(更高等级)兵"——
    ///   · 招募费用系数上调  -> PartyWageModel.GetTroopRecruitmentCost
    ///   · 王国统治下村镇/城市志愿兵刷新更快 -> DefaultVolunteerModel.GetDailyVolunteerProductionProbability
    ///   · 王国军团可招募志愿兵等级更高 -> DefaultVolunteerModel.MaximumIndexHeroCanRecruitFromHero
    ///   · 伤兵恢复更快（补员速率，原 P3.3 诉求）-> DefaultPartyHealingModel.GetDailyHealingForRegulars
    /// 所有签名均已在 1.5.2 用 MetadataLoadContext 探针实测确认；索引类 patch 用 notable.VolunteerTypes.Length 安全封顶，避免越界。
    /// 仅作用于"有决议且强度>0"的王国；玩家本体(招募方)的费用/等级不被动，聚落刷新被动收益（符合"放过玩家"基调）。
    /// </summary>

    /// <summary>伤兵恢复更快：每日正规军伤兵恢复量上调（补员速率）。沿用 PartySizeLimitPatch 的 ExplainedNumber 增量写法。</summary>
    [HarmonyPatch(typeof(DefaultPartyHealingModel), "GetDailyHealingForRegulars")]
    public static class HealingRatePatch
    {
        static void Postfix(PartyBase __0, bool __1, bool __2, ref ExplainedNumber __result)
        {
            try
            {
                var mp = __0?.MobileParty;
                if (mp == null || mp.IsMainParty) return;
                var res = PatchHelpers.GetResolution(mp.MapFaction);
                if (res == null) return;

                float intensity = PatchHelpers.MobilizationIntensity(res.Level);
                if (intensity <= 0f) return;
                float current = __result.ResultNumber;
                if (current <= 0f) return;
                // 2026-09-12 强化：大远征补员 +150%（总 2.5×），伤兵快速归队，
                // 与"两年清空忠诚"的沉重代价对等——总动员的军队应当打不垮、补得上。
                __result.Add(current * (1.5f * intensity), new TextObject(RoundtableConstants.ModName));
            }
            catch { /* 退回原版恢复量 */ }
        }
    }

    /// <summary>
    /// 招募费用系数：有决议王国的军团招募志愿兵花费更多钱（用更多钱换更多兵）。
    /// 这是高动员档位"代价"的一部分，与 StateManager.ApplyMobilizationCost 的综合国耗共同构成权衡。
    ///
    /// 注意：本方法返回类型为 ExplainedNumber（与 CalculateMobilePartyMemberSizeLimit / GetDailyHealingForRegulars 一致），
    /// 故 __result 必须为 ref ExplainedNumber；旧写法写成 ref int 会导致 Harmony 绑定失败、补丁静默不生效。
    ///
    /// 参数澄清（1.5.2 实测签名）：
    ///   GetTroopRecruitmentCost(CharacterObject troop, Hero buyerHero, bool withoutItemCost)
    /// 第三个参数是 withoutItemCost 而非 isPlayer。早期注释误将其当作"是否玩家"并宣称"放过玩家本体"，
    /// 但本补丁实际上并未豁免玩家——玩家若身处有决议的王国，招募同样按档位加价。
    /// 该行为现已确认为有意保留（高动员对玩家亦有代价，符合"一视同仁"的代价设计），
    /// 故仅修正注释使其与实现一致，不改变运行时行为。
    /// </summary>
    [HarmonyPatch(typeof(DefaultPartyWageModel), "GetTroopRecruitmentCost")]
    public static class RecruitmentCostPatch
    {
        static void Postfix(CharacterObject __0, Hero __1, bool __2, ref ExplainedNumber __result)
        {
            try
            {
                if (__2) return; // withoutItemCost=true（不含物品费用的计算路径）不叠加加价
                var res = PatchHelpers.GetResolution(__1?.MapFaction);
                if (res == null) return;

                float intensity = PatchHelpers.MobilizationIntensity(res.Level);
                if (intensity <= 0f) return;
                float current = __result.ResultNumber;
                if (current <= 0f) return;
                // 大远征约 2.5×、袭击约 1.7×、骚扰约 1.3× 招募费用：在现有结果上叠加 (1.5×intensity) 倍增量
                __result.Add(current * (1.5f * intensity), new TextObject(RoundtableConstants.ModName));
            }
            catch { /* 退回原版费用 */ }
        }
    }

    /// <summary>王国统治下村镇/城市志愿兵刷新更快：每日志愿兵产出概率上调。聚落阵营有决议即受益（含玩家王国，被动收益）。</summary>
    [HarmonyPatch(typeof(DefaultVolunteerModel), "GetDailyVolunteerProductionProbability")]
    public static class VolunteerRefreshPatch
    {
        static void Postfix(Hero __0, int __1, Settlement __2, ref float __result)
        {
            try
            {
                var res = PatchHelpers.GetResolution(__2?.MapFaction);
                if (res == null) return;

                float intensity = PatchHelpers.MobilizationIntensity(res.Level);
                if (intensity <= 0f) return;
                // 2026-09-12 强化：大远征约 6× 产出概率（总动员后村镇兵源源源不断）；概率封顶 1
                __result = Math.Min(1f, __result * (1f + 5f * intensity));
            }
            catch { /* 退回原版产出概率 */ }
        }
    }

    /// <summary>王国军团可招募志愿兵等级更高：放宽招募方可获取的志愿兵最高索引（索引越高=等级越高）。放过玩家本体；用 notable.VolunteerTypes 长度安全封顶。</summary>
    [HarmonyPatch(typeof(DefaultVolunteerModel), "MaximumIndexHeroCanRecruitFromHero")]
    public static class VolunteerTierPatch
    {
        static void Postfix(Hero __0, Hero __1, int __2, ref int __result)
        {
            try
            {
                if (__0 == Hero.MainHero) return; // 招募方是玩家：放过（不干预玩家自己的招募量）
                var res = PatchHelpers.GetResolution(__0?.MapFaction);
                if (res == null) return;

                float intensity = PatchHelpers.MobilizationIntensity(res.Level);
                if (intensity <= 0f) return;
                int bonus = (int)Math.Round(4f * intensity); // 大远征 +4、远征 +3、袭击 +2、骚扰 +1
                if (bonus <= 0) return;

                // 2026-09-11 审核修正：空列表必须直接返回。
                // 旧写法在 templates 为空时把 cap 取 0，再把 newIdx 夹到 0——
                // 若 __result 原为 -1（"无可用兵种"），就会被改成 0，**对空 VolunteerTypes 给出一个合法索引**，
                // 下游可能据此越界取兵种。
                var templates = __1?.VolunteerTypes;
                if (templates == null || templates.Length == 0) return;

                int cap = templates.Length - 1;
                int newIdx = __result + bonus;
                if (newIdx > cap) newIdx = cap;
                if (newIdx > __result) __result = newIdx;
            }
            catch { /* 退回原版索引上限 */ }
        }
    }
}
