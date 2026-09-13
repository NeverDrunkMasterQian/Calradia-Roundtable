using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 王国政治生态的存档快照（2026-09-11 政体更新引入）：**政体 + 私盟 + 派系**。
    ///
    /// **为什么另开一个 key，而不是塞进 `RoundtableSaveState`**：
    /// 后者是**已注册的存档类型**，给它加字段按项目惯例须换 key，而换 key 会**一次性丢弃**
    /// 玩家旧存档里的国民度/决议/贷款/不忠。改用"新 key + 新类型"——旧存档根本不含这些类型，
    /// 因此**零风险、零数据损失**（与"国家精神"用独立 key 的做法一脉相承）。
    ///
    /// **为什么必须持久化**（此前 `Pacts`/`Factions` 是运行期、读档即清零，这正是
    /// "私盟看着没落地"的真因）：私盟与派系是**关系长期积累的产物**，
    /// 一读档就清零等于永远攒不出政治集团；政体改革更是玩家的主动决策，不该被读档抹掉。
    /// </summary>
    public class KingdomSocialSnapshot
    {
        [SaveableProperty(1)] public string KingdomId { get; set; }

        /// <summary>改革后的政体；**-1 表示"未改革"**（此时按王国固定表取，见 GovernmentTypes.FixedTable）。</summary>
        [SaveableProperty(2)] public int Government { get; set; } = -1;

        /// <summary>本国私盟记录（含到期日，过期自动失效）。</summary>
        [SaveableProperty(3)] public List<ClanPactRecord> Pacts { get; set; } = new List<ClanPactRecord>();

        /// <summary>本国派系（领袖 + 成员）。</summary>
        [SaveableProperty(4)] public List<ClanFaction> Factions { get; set; } = new List<ClanFaction>();
    }
}
