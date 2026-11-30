using System;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 指挥层的纯函数**（2026-11-30 一批）：兵力比 → 档位、距离/等级 → 层/角色、
    /// 主次线份额。全部不碰游戏对象，可直接单测；调用方只负责取数与落账。
    /// </summary>
    public static class V2CommandMath
    {
        /// <summary>周快照间隔（天）。</summary>
        public const int SnapshotIntervalDays = 7;

        /// <summary>家族方向/层快照的重算间隔（天）。</summary>
        public const int AssignmentRefreshDays = 30;

        /// <summary>同一家族两次军令的最短间隔（天）。</summary>
        public const int OrderRefreshDays = 7;

        /// <summary>军令过期（天）：过期后允许重新判断，不至于把部队永远钉在旧令上。</summary>
        public const int OrderExpireDays = 30;

        /// <summary>最多同时处理的战线数（对齐既有 MaxAiTargets = 3）。</summary>
        public const int MaxFronts = 3;

        /// <summary>敌国级主战线兵力份额（60–70% 取中值 65%）。</summary>
        public const float MainShare = 0.65f;

        /// <summary>边境判定阈值：沿用 `StrategicCulture.AdjacencyDistance` 的 120。</summary>
        public const float AdjacencyDistance = 120f;

        /// <summary>“附近”近似阈值：无定居点拓扑图，按 2 倍邻接距离近似“跳 1 个定居点”。</summary>
        public const float NearDistance = 240f;

        /// <summary>敌意/历史账的硬边界（0–100）。</summary>
        public static float ClampHatred(float value)
        {
            if (value < 0f) return 0f;
            if (value > 100f) return 100f;
            return value;
        }

        /// <summary>换家接力上限：同一据点最多 3 家。</summary>
        public static bool CanRelay(int relayCount) => relayCount < 3;

        /// <summary>兵力比（我方 ÷ 敌方；敌方为 0 时按 2.0 封顶）。</summary>
        public static float Ratio(int ownTroops, int enemyTroops)
        {
            if (enemyTroops <= 0) return 2.0f;
            if (ownTroops <= 0) return 0f;
            return (float)ownTroops / enemyTroops;
        }

        /// <summary>兵力比 → 跷跷板内基础档（不产生大远征；大远征只由历史账触发）。</summary>
        public static MobilizationLevel LevelForRatio(float ratio)
        {
            if (ratio >= 2.0f) return MobilizationLevel.Expedition;
            if (ratio >= 1.3f) return MobilizationLevel.Raid;
            if (ratio >= 0.75f) return MobilizationLevel.Harass;
            return MobilizationLevel.Defend;   // ≤0.5 同防御；建设是和平期档，不进战时映射
        }

        /// <summary>档位内平移（性格/历史修正），钳在防御~远征之间。</summary>
        public static MobilizationLevel ShiftLevel(MobilizationLevel level, int delta)
        {
            int v = (int)level + delta;
            if (v < (int)MobilizationLevel.Defend) v = (int)MobilizationLevel.Defend;
            if (v > (int)MobilizationLevel.Expedition) v = (int)MobilizationLevel.Expedition;
            return (MobilizationLevel)v;
        }

        /// <summary>按最近封地距敌的距离定静态地理层（边境/附近/腹地）。</summary>
        public static V2ClanLayer LayerForDistance(float distance)
        {
            if (distance <= AdjacencyDistance) return V2ClanLayer.Frontier;
            if (distance <= NearDistance) return V2ClanLayer.Near;
            return V2ClanLayer.Rear;
        }

        /// <summary>
        /// 层 × 家族等级 → 角色：边境小族（Tier ≤2）当先锋；边境/附近的中大族（Tier ≥3）当主力；
        /// 其余（腹地、或附近的小族）当后备=守土。
        /// </summary>
        public static V2FrontRole RoleFor(V2ClanLayer layer, int tier)
        {
            if (layer == V2ClanLayer.Frontier && tier <= 2) return V2FrontRole.Forward;
            if (layer != V2ClanLayer.Rear && tier >= 3) return V2FrontRole.Main;
            return V2FrontRole.Reserve;
        }

        /// <summary>
        /// 主次线份额：单线 100%；多线主战线 65%，其余平分 35%。
        /// 返回长度 = <paramref name="frontCount"/>；不合法输入返回空表。
        /// </summary>
        public static float[] SplitShares(int frontCount)
        {
            if (frontCount <= 0) return Array.Empty<float>();
            if (frontCount > MaxFronts) frontCount = MaxFronts;
            if (frontCount == 1) return new[] { 1f };

            var shares = new float[frontCount];
            shares[0] = MainShare;
            float rest = (1f - MainShare) / (frontCount - 1);
            for (int i = 1; i < frontCount; i++) shares[i] = rest;
            return shares;
        }
    }
}
