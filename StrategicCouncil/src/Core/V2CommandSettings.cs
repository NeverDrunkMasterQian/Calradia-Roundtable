using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0 指挥重制的开关读口**（2026-11-30 一批）。
    ///
    /// 为什么集中在这里：所有 v2 行为都必须先过“总闸 → 层闸 → 子闸”三级，
    /// 若在各引擎里各写一份 `RoundtableSettings.Instance?.X == true`，一旦总闸漏判就会
    /// 出现“总闸关了但某个子闸还在跑”的孤岛状态（规格书 §十四 明令禁止）。
    /// 本类只读 MCM、不持状态、不写日志（日志由调用方按开关状态落）。
    /// </summary>
    internal static class V2CommandSettings
    {
        private static RoundtableSettings S => RoundtableSettings.Instance;

        public static bool Master => S?.V2CommandReworkEnabled == true;

        public static bool Defense => Master && S?.DomesticDefenseReworkEnabled == true;
        public static bool UnderSiegeOnly => Defense && S?.DefenseUnderSiegeOnly == true;
        public static bool ProviderAiFirst => Defense && S?.DefenseProviderAiFirst == true;

        public static bool Campaign => Master && S?.CampaignLayerReworkEnabled == true;
        public static bool WeeklySnapshot => Campaign && S?.WeeklyForceSnapshotEnabled == true;
        public static bool FrontAllocation => Campaign && S?.FrontAllocationEnabled == true;

        public static bool Strategic => Master && S?.V2StrategicDeliberationEnabled == true;

        /// <summary>二批：威胁台账 + 守土战令（含接力止损）。</summary>
        public static bool DefenseLedger => Defense && S?.DefenseLedgerEnabled == true;

        /// <summary>二批：王国×王国历史账（敌意/修正/大远征门槛）。</summary>
        public static bool HistoricalBias => Master && S?.V2HistoricalBiasEnabled == true;

        public static int GreatExpeditionHatredThreshold => S?.V2GreatExpeditionHatredThreshold ?? 80;

        /// <summary>三批：原生选将入口（P-LEAD 已过）。</summary>
        public static bool LeaderSelection => Master && S?.ArmyLeaderSelectionEnabled == true;

        /// <summary>三批：真军团创建/解散重拉（P-ARMY 已过）。</summary>
        public static bool ArmyLayer => Master && S?.ArmyCreationEnabled == true;

        /// <summary>三批：小时级战术层（P-TICK/P-SIEGE 已过）。</summary>
        public static bool Tactical => Master && S?.TacticalLayerEnabled == true;

        public static bool Offensive => Master && S?.OffensiveCommandReworkEnabled == true;
        public static bool OffensiveLayer => Offensive && S?.OffensiveLayerEnabled == true;
        public static bool OffensiveFrontOrders => OffensiveLayer && S?.OffensiveFrontOrdersEnabled == true;
        public static bool OffensiveMainForce => OffensiveLayer && S?.OffensiveMainForceEnabled == true;
    }
}
