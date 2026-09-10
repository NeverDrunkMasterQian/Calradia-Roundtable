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
    /// <summary>政体——全 MOD 取政体档案的**唯一入口**（GetGovernment）。</summary>
    public static partial class RoundtableEngine
    {

        /// <summary>
        /// 取某王国**当前**的政体档案（2026-09-11 政体重磅更新）。
        ///
        /// **唯一入口**：全 MOD 任何需要政体修正的地方都走这里，不得直接读 `GovernmentTypes.FixedTable`
        /// ——否则"改革后的政体"在那些地方会被无视，正是代码规范 §六禁止的口径漂移。
        ///
        /// 解析顺序：① 君主改革过 → 用改革值；② 否则 → 按王国固定表；③ MCM 总开关关闭 → 一律中性值。
        /// </summary>
        public static GovernmentProfile GetGovernment(Kingdom kingdom)
        {
            // 总开关：关闭时一切修正取中立，便于对比"有/无政体"的差异
            if (RoundtableSettings.Instance?.EnableGovernment == false) return GovernmentTypes.Neutral;
            if (kingdom == null) return GovernmentTypes.Neutral;

            var reformed = GetState(kingdom)?.Government;
            return reformed != null ? GovernmentTypes.ByType(reformed.Value) : GovernmentTypes.Of(kingdom);
        }
    }
}
