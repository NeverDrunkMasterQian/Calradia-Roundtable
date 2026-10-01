using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 战略动员等级：从内政到全面动员的递进阶梯，决定 AI 注入层（Phase 3）的目标选择与募兵强度。
    /// 蓝图 §3.2 定义了四级（骚扰/袭击/远征/大远征），但 §4.1 的草案倾向还含"建设/防御"，
    /// 故补全为六级并保持数值递增——数值递增便于 Phase 3 直接按等级强度调节 AI 激进度。
    /// </summary>
    public enum MobilizationLevel
    {
        Build = 0,          // 建设：内政发展，不出兵
        Defend = 1,         // 防御：守势
        Harass = 2,         // 骚扰
        Raid = 3,           // 袭击
        Expedition = 4,     // 远征
        GreatExpedition = 5 // 大远征
    }

    /// <summary>
    /// 战略决议对象：圆桌会议最终裁定结果，全年影响 AI 行为。
    /// 设计依据：蓝图 §3.2。
    /// </summary>
    public class StrategicResolution
    {
        public MobilizationLevel Level { get; set; }
        public Kingdom TargetKingdom { get; set; }

        /// <summary>
        /// 本决议生效的游戏内天数（CampaignTime.Now.ToDays）。仅用于「大远征」的三年上限计时：
        /// 达到上限即强制重开圆桌会议重新定夺，防止"目标唯一且打不死"时王国被永久钉死在战争状态。
        /// 0 表示尚未计时（非大远征或尚未初始化）。
        /// P4 起随「当前决议」一并持久化（见 RoundtableSaveState.ResolutionStartDay），
        /// 故三年上限跨读档连续——否则反复读档即可无限续期，这条上限形同虚设。
        /// </summary>
        public int StartDay { get; set; }

        /// <summary>
        /// 玩家点名的**目标列表**（**2026-09-28 由单个扩为多个** · 用户口径"单一多选"）。
        /// 空列表 ⇒ "只定矛头类型，具体打哪由 AI 按类型自选"（既有行为）。
        /// 注意：若玩家点名的据点不属于 <see cref="TargetKingdom"/>，则以点名据点所属国为准重设它，
        /// 避免"决议打 A 国、却宣战 B 国"的矛盾（宣战逻辑读的是 TargetKingdom）。
        /// ⚠️ **2026-10-01 订正（交叉审核 §6.1）**：此处原有**两段相邻 `/// <summary>`**（前一段写"**单个**点名目标"，
        ///   是旧字段时代的残留）⇒ 后人极易照前一段误判写入路径。现只留本段（列表语义）。
        /// </summary>
        public List<Settlement> TargetSettlements { get; set; } = new List<Settlement>();

        /// <summary>
        /// **兼容读取**：取点名的**第一个**目标（旧代码与本模型其余部分都按"单个目标"写就）。
        /// ⚠️ **只读**——写入一律走 <see cref="TargetSettlements"/>。
        /// </summary>
        public Settlement TargetSettlement
            => TargetSettlements != null ? TargetSettlements.FirstOrDefault(s => s != null) : null;

        /// <summary>
        /// **采用本决议时**，其矛头（<see cref="TargetKingdom"/>）是否已与我交战。
        ///
        /// 存在理由（2026-09-11）：需要区分两种"矛头指向非敌国"的情形——
        ///   · **战时决议**（本值 true）：为某条战线而定；战线一旦结束即"目标失效"，应当重开会重定方针；
        ///   · **和平期备战**（本值 false）：玩家在无战事时按备战方向点名一个尚未交战的国家
        ///     （见 <c>DraftGenerator.IsFeasible</c>）；它压根不为任何战线而定，不存在"失效"。
        /// 早先 <c>RoundtableEngine.IsResolutionTargetLost</c> 曾用"全境无战事一律 false"来粗判，
        /// 结果把**战后正当的重定方针**也一并掐掉了。改以本标记作判据后两者得以兼顾。
        ///
        /// ⚠️ **2026-10-01 订正（交叉审核 §6.1）**：本标记**已随档持久化**（`RoundtableSaveState` 的 `[SaveableProperty(21)]`）——
        ///   旧注释写的"刻意不持久化、读档后默认 false"**与实现相反**（`RoundtableBehavior` 已就地覆写结论，此文件漏改）。
        ///   持久化的意义：读档后仍能区分"战时决议"与"和平期备战"，战后正当的重定方针不会因读档被误判成"目标失效"。
        ///   （旧文担心的"加字段会让读档错位"已被 21 号字段的实际落地证伪：存档按 `SaveableProperty` 序号落盘。）
        public bool TargetWasEnemy { get; set; }

        public float PassedScore { get; set; }
        public Dictionary<string, float> ClanSupport { get; set; } = new Dictionary<string, float>();
    }
}
