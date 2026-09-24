using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
// 别名单引用：GameState 命名空间下也有 KingdomState，整段 using 会与 Models.KingdomState 撞名
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>三角指数——本我 / 自我 / 超我 的公式与全部子项。</summary>
    public static partial class RoundtableEngine
    {

        #region 本我指数（忠诚 / 关系场）

        /// <summary>
        /// 本我指数：各封臣家族族长与国王的个人关系均值，由 [-100,100] 归一化到 [0,100]。
        /// 关系越差，本我越躁动（私斗、叛离倾向的来源）。
        /// 排除统治家族自身——国王与自己的关系不参与均值。
        /// </summary>
        public static float CalculateIdIndex(Kingdom kingdom)
        {
            var king = kingdom.Leader;
            if (king == null) return 0f;

            float sum = 0f;
            int count = 0;
            foreach (var clan in kingdom.Clans)
            {
                if (clan == kingdom.RulingClan) continue;
                var leader = clan.Leader;
                if (leader == null || !leader.IsAlive) continue;

                sum += leader.GetRelation(king);
                count++;
            }
            if (count == 0) return 0f;

            float avgRelation = sum / count;
            float baseId = Clamp0To100((avgRelation - RelationMin) / (RelationMax - RelationMin) * 100f);
            // 国民度（战略疲劳，变更案 §四）：外交敌意侵蚀本我——领主们觉得"到处是敌人"
            // 战争疲劳（2026-09-12 接线）：长期战争拖垮领主军心、内部日益离心——此前只累积+存档、
            // 无任何消费点，是死指标；现作为本我的第二侵蚀项，让"长期战争"真正产生政治代价。
            // 分母 200：战争疲劳累积缓慢（约每年 +2~+4），故用比外交敌意（150）更温和的系数。
            var state = GetOrCreateState(kingdom);
            float enmity = state.DiplomaticEnmity;
            float fatigue = state.WarFatigue;
            return Clamp0To100(baseId * (1f - enmity / 150f) * (1f - fatigue / 200f));
        }

        #endregion

        #region 自我指数（经济 / 土地 / 利益场）

        /// <summary>
        /// 自我指数：国库充裕度 + 领地安全 + 扩张需求 的加权和（蓝图 §4.1 第一步）。
        /// </summary>
        public static float CalculateEgoIndex(Kingdom kingdom)
        {
            float treasury = CalculateEconomicMassScore(kingdom);
            float security = CalculateSecurityScore(kingdom);
            float expansion = CalculateExpansionPressure(kingdom);

            float baseEgo = treasury * TreasuryWeight
                           + security * SecurityWeight
                           + expansion * ExpansionWeight;
            // 国民度（战略疲劳）：财政透支侵蚀自我——国库被战争掏空
            float overdraft = GetOrCreateState(kingdom).FiscalOverdraft;
            return Clamp0To100(Clamp0To100(baseEgo) * (1f - overdraft / 120f));
        }

        /// <summary>
        /// 经济质量：线性饱和，各家族金币总和达到 EconomicMassReference 即满分。
        /// 说明：1.5.2 的 Kingdom 未直接暴露国库数值（KingdomBudgetWallet 的类型在 bin 中未能定位），
        /// 故用各家族 Clan.Gold 之和作为经济质量代理；后续确认国库 API 后可替换。
        /// </summary>
        private static float CalculateEconomicMassScore(Kingdom kingdom)
        {
            double total = 0;
            foreach (var clan in kingdom.Clans)
            {
                total += clan.Gold;
            }
            return Clamp0To100((float)(total / EconomicMassReference * 100f));
        }

        /// <summary>领地安全：所有城镇/城堡的治安均值（0-100）。</summary>
        private static float CalculateSecurityScore(Kingdom kingdom)
        {
            var fiefs = kingdom.Fiefs;
            if (fiefs == null || fiefs.Count == 0) return 0f;
            // 逐元素判空：封地集合里理论上不含 null，但读档半态下可能混入，
            // 一次 NRE 就会让整场会议的诊断行消失（2026-09-11 审核加固）。
            return Clamp0To100(fiefs.Sum(f => f?.Security ?? 0f) / fiefs.Count);
        }

        /// <summary>扩张需求：交战国越多，扩张/生存压力越大；达到 <see cref="WarsForFullPressure"/> 个敌国即满分。</summary>
        private static float CalculateExpansionPressure(Kingdom kingdom)
        {
            int wars = CountEnemyKingdoms(kingdom);
            return Clamp0To100(wars * (100f / WarsForFullPressure));
        }

        private static int CountEnemyKingdoms(Kingdom kingdom)
        {
            int count = 0;
            foreach (var other in Kingdom.All)
            {
                if (other == kingdom) continue;
                if (kingdom.IsAtWarWith(other)) count++;
            }
            return count;
        }

        #endregion

        #region 超我指数（天命 / 民众支持度）

        /// <summary>
        /// 超我指数：民众忠诚 + 文化统一度 + 治理均衡度 的加权和（蓝图 §4.1 第一步）。
        /// </summary>
        public static float CalculateSuperEgoIndex(Kingdom kingdom)
        {
            float loyalty = CalculateLoyaltyScore(kingdom);
            float culture = CalculateCultureUnityScore(kingdom);
            float governance = CalculateGovernanceScore(kingdom);

            float baseSuper = loyalty * LoyaltyWeight
                            + culture * CultureWeight
                            + governance * GovernanceWeight;
            // 国民度（战略疲劳）：民众厌战侵蚀超我——民众不再支持长期战争
            float weariness = GetOrCreateState(kingdom).PublicWeariness;
            return Clamp0To100(Clamp0To100(baseSuper) * (1f - weariness / 100f));
        }

        /// <summary>
        /// 民众忠诚：所有城镇/城堡的忠诚均值（0-100）。
        ///
        /// 2026-09-24 由 `private` 放开为 `public`：**大远征准入门槛**（<see cref="GreatExpeditionGate"/>）
        /// 要按同一个数判定——门槛与 `[圆桌会议]` 诊断行必须**同源**，
        /// 否则会出现"日志看着达标、门槛却拒了"这种没法对账的分裂。
        /// </summary>
        public static float CalculateLoyaltyScore(Kingdom kingdom)
        {
            var fiefs = kingdom.Fiefs;
            if (fiefs == null || fiefs.Count == 0) return 0f;
            // 同 CalculateSecurityScore：逐元素判空，避免读档半态下 NRE
            return Clamp0To100(fiefs.Sum(f => f?.Loyalty ?? 0f) / fiefs.Count);
        }

        /// <summary>
        /// 繁荣水位：所有城镇/城堡的**繁荣均值**（注意是**原生刻度**，不是 0-100 归一）。
        ///
        /// 为什么直接给原生刻度：原生在繁荣 &lt;1500 时才给住房加成（+1~+6），
        /// 故这个值本身就是"城市有没有被打空"的读数——大远征门槛的"国力尚在"判据用它。
        /// </summary>
        public static float AverageProsperity(Kingdom kingdom)
        {
            var fiefs = kingdom?.Fiefs;
            if (fiefs == null || fiefs.Count == 0) return 0f;
            return fiefs.Sum(f => f?.Prosperity ?? 0f) / fiefs.Count;
        }

        /// <summary>文化统一度：与统治家族文化一致的定居点占比。</summary>
        private static float CalculateCultureUnityScore(Kingdom kingdom)
        {
            var settlements = kingdom.Settlements;
            var rulingCulture = kingdom.RulingClan?.Culture;
            if (settlements == null || settlements.Count == 0 || rulingCulture == null) return 0f;

            int match = settlements.Count(s => s.Culture == rulingCulture);
            return Clamp0To100(match / (float)settlements.Count * 100f);
        }

        /// <summary>
        /// 治理均衡度：以家族影响力分布的均衡度近似"政策满意度"。
        /// 影响力越集中（一家独大），贵族越不满，治理得分越低。
        /// TODO(Phase 2): 若 dnSpy 确认 Clan 侧政策支持度相关 API 可用，改用真实政策支持度。
        /// </summary>
        private static float CalculateGovernanceScore(Kingdom kingdom)
        {
            var clans = kingdom.Clans?.Where(c => c.Influence > 0f).ToList();
            if (clans == null || clans.Count == 0) return 50f; // 无数据取中性值，避免极端决策

            float gini = CalculateGini(clans.Select(c => c.Influence).ToList());
            return Clamp0To100((1f - gini) * 100f);
        }

        /// <summary>基尼系数（归一化到 0-1）：0=完全平均，1=完全垄断。</summary>
        private static float CalculateGini(List<float> values)
        {
            int n = values.Count;
            if (n <= 1) return 0f;

            var sorted = values.OrderBy(v => v).ToList();
            float total = sorted.Sum();
            if (total <= 0f) return 0f;

            float weighted = 0f;
            for (int i = 0; i < n; i++)
            {
                weighted += (i + 1) * sorted[i]; // 1-indexed 秩
            }

            float gini = (2f * weighted) / (n * total) - (n + 1f) / n;
            float maxGini = (n - 1f) / n; // 完全垄断时的上界，用于归一化
            return maxGini > 0f ? Clamp0To1(gini / maxGini) : 0f;
        }

        #endregion
    }
}
