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
        // ── **人情经济账本**（2026-10-02 第 0 批地基；两案共用下层）─────────────────
        /// <summary>封臣↔封臣的**人情账**（案二 §三）。⚠️ **跟人走、不跟约走**：盟约解除**不清账**。</summary>
        [SaveableProperty(5)] public List<PactFavorRecord> PactFavors { get; set; } = new List<PactFavorRecord>();

        /// <summary>**背盟记录**（案二 §六）：盟期中主动撕毁、或负账累计破裂时记一笔；到期自然消散**不记**。</summary>
        [SaveableProperty(6)] public List<PactBetrayalRecord> PactBetrayals { get; set; } = new List<PactBetrayalRecord>();

        /// <summary>**君恩账**（案一 §三）：君主→封臣的恩/怨净流水（正 = 受恩，负 = 结怨）。</summary>
        [SaveableProperty(7)] public List<RoyalFavorRecord> RoyalFavors { get; set; } = new List<RoyalFavorRecord>();

        /// <summary>**恩典流水**（案一 §四.3 频控所需；**2026-10-03 新增**，号段 8）：逐次记录"谁·哪档·哪天"，
        /// 冷却（180 天/对象/选项）、周限（赏金每周 ≤1）、AI 恩典频控**全部从它推导**，不另存计数器。</summary>
        [SaveableProperty(8)] public List<GraceRecord> Graces { get; set; } = new List<GraceRecord>();
        [SaveableProperty(9)] public List<AiActionRecord> AiActions { get; set; } = new List<AiActionRecord>();   // AI 动作频控（2026-10-03 持久化）
    }
}
