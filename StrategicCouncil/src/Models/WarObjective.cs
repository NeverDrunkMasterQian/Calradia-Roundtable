using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// **一场战争里"已定的目标"**（**2026-09-28 · 用户口径**）。
    ///
    /// 用户原话：「**单一多选，但是要保留每次开会的既定目标，直到停战以后一次性清空——
    /// 不论达成还是没达成**，以防多次宣战/被宣战造成的目标覆盖」。
    ///
    /// ⇒ 所以目标**不能挂在 `StrategicResolution` 上**：那份决议每次开会都会被重新生成/覆盖 ✗。
    ///    目标要按**敌国**单独记一份（`EnemyKingdomId` ＋ 目标据点 id 列表），
    ///    会议反复开、仗反复打都**只增不改**（并入，不覆盖），与该敌**停战**时**整条一次性清掉**。
    ///
    /// ⚠️ 只存 `StringId`（与 `RoundtableSaveState` 同一既定口径）：存档里**不留对象引用**，
    ///    热拔插与跨版本都不会留下悬引用。
    /// ⚠️ 类里只有 `string` / `List&lt;string&gt;` / `int` ⇒ 所需容器定义可枚举、可注册，
    ///    不会命中"容器缺定义 ⇒ 读档原地死循环"那类老雷（见 `RoundtableSaveState` 的说明）。
    /// </summary>
    public class WarObjective
    {
        /// <summary>本组目标针对的敌国 `StringId`（"单一多选"里的那个**单一**矛头）。</summary>
        [SaveableProperty(1)] public string EnemyKingdomId { get; set; }

        /// <summary>既定目标据点（村镇 / 城堡 / 城市，按档位的矛头类型）——**只增不改**，停战才清。</summary>
        [SaveableProperty(2)] public List<string> TargetSettlementIds { get; set; } = new List<string>();

        /// <summary>本组目标**首次**确立的游戏日（仅用于日志与界面显示）。</summary>
        [SaveableProperty(3)] public int AgreedDay { get; set; }

        /// <summary>
        /// **已被我国掠夺**的目标村镇 id（**2026-09-28**）——**骚扰档的达成依据**。
        /// ⚠️ 村镇在原版**不可占领**（只能掠夺），而"被掠夺"只是个会恢复的**状态**
        ///    （`Village.VillageStates.Looted`）⇒ 必须**记在账本里**才不会漏（见 `WarObjectiveEngine.OnMapEventEnded`）。
        /// </summary>
        [SaveableProperty(4)] public List<string> RaidedSettlementIds { get; set; } = new List<string>();

        /// <summary>
        /// 本组目标**最近一次并入新目标**的游戏日（**2026-09-28 新增**）。
        /// 用途：某次停战复核被**否决**后，只有"目标被更新过"才值得再复核一次
        /// （见 `WarObjectiveEngine.TickPeaceQuestions` 与 `KingdomState.PeaceDeclinedDay`）。
        /// </summary>
        [SaveableProperty(5)] public int LastMergedDay { get; set; }
    }
}
