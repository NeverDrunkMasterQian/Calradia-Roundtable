using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 选择性持久化的王国快照（变更案 §7.1，P4）。
    ///
    /// 刻意做成**只含值类型/字符串的扁平 DTO**，而不是把 KingdomState 整个丢给存档系统：
    /// KingdomState 混装了 List&lt;Kingdom&gt;、Dictionary&lt;string, FiefAuctionState&gt; 这类复杂成员，
    /// 一旦走对象图序列化，就会命中"容器缺容器定义 → 反序列化原地死循环"的老雷
    /// （v1.1.2「模组不匹配」弹窗后点"是"即卡死的元凶；非异常，try-catch 拦不住）。
    /// 扁平快照只带若干 float/int/string 与两个简单 List，所需容器定义可枚举、可注册，
    /// 于是把这一类风险从根上排除——这正是「选择性」三字的落点：
    /// 只持久化真正跨会话有意义的状态，且只用最不容易炸的方式持久化。
    ///
    /// 对象图引用（Kingdom / Settlement）一律降级为 StringId，读档时再解析：
    /// 存档里只放 ID，热拔插与跨版本都不会留下悬引用。
    /// </summary>
    public class RoundtableSaveState
    {
        [SaveableProperty(1)] public string KingdomId { get; set; }

        // —— 国民度（变更案 §四）——
        [SaveableProperty(2)] public float WarFatigue { get; set; }
        [SaveableProperty(3)] public float DiplomaticEnmity { get; set; }
        [SaveableProperty(4)] public float FiscalOverdraft { get; set; }
        [SaveableProperty(5)] public float PublicWeariness { get; set; }

        // —— 当前决议（变更案 §7.1）——
        [SaveableProperty(6)] public bool HasResolution { get; set; }
        [SaveableProperty(7)] public int ResolutionLevel { get; set; }       // (int)MobilizationLevel
        [SaveableProperty(8)] public string TargetKingdomId { get; set; }
        [SaveableProperty(9)] public string TargetSettlementId { get; set; }
        [SaveableProperty(10)] public int ResolutionStartDay { get; set; }    // 大远征三年上限的计时起点
        [SaveableProperty(11)] public float ResolutionPassedScore { get; set; }

        // —— 开会计时（变更案 §7.1 未列，但同理需要连续，否则计时基准丢失）——
        // 重开冷却与和平兜底间隔都以 CouncilDay 为计时起点；不持久化会让读档后
        // 「today - 0 >= 冷却」恒成立，导致一读档就立刻重开会（或立刻触发和平兜底会议）。
        [SaveableProperty(12)] public int CouncilDay { get; set; }

        // —— 军功贷款（变更案 §2、§7.1）——
        [SaveableProperty(13)] public List<RoundtableLoanSnapshot> Loans { get; set; } = new List<RoundtableLoanSnapshot>();

        // —— 家族不忠记录（原设计即随存档，SaveDefiner 早已为其注册容器）——
        [SaveableProperty(14)] public List<ClanObedienceRecord> ObedienceRecords { get; set; } = new List<ClanObedienceRecord>();

        // —— **战争目标账本**（**2026-09-28** · 用户口径：既定目标要跨会议保留，**停战才一次性清空**）——
        // 只含 string / List<string> / int ⇒ 容器可枚举、可注册；对象引用一律降级为 StringId。
        [SaveableProperty(15)] public List<WarObjective> WarObjectives { get; set; } = new List<WarObjective>();

        // —— 决议点名的目标（**2026-09-28 由"单个"扩为"多个"**）——
        // ⚠️ `TargetSettlementId`（单个）**保留不动**（老档读回要用它，且写档时同步写首个），
        //    新增本列表承载多选；读档时若列表为空而单值非空 ⇒ 由单值回填（老档平滑）。
        [SaveableProperty(16)] public List<string> TargetSettlementIds { get; set; } = new List<string>();

        // —— **停战复核**（**2026-09-28**）：目标全部搞定 ⇒ 开一次会问"要不要停战" ——
        // 两者都必须持久化：不存 `PendingPeaceEnemyId` ⇒ 读档后玩家再也看不到那次问询（问题凭空消失）；
        // 不存 `PeaceDeclinedDay` ⇒ 读档后同一天反复弹同一个问题（否决形同没否决）。
        [SaveableProperty(17)] public string PendingPeaceEnemyId { get; set; }
        [SaveableProperty(18)] public int PeaceDeclinedDay { get; set; }

        // —— **停战复核 · 参与感加固**（**2026-09-30** · 变更案《停战复核参与感》）——
        // 19＝举手日（给玩家封臣表态窗口的计时起点）；20＝玩家游说表态（"peace"/"war"/"none"/空）。
        // ⚠️ **只增不改号**（编号落盘后不可改）：18 号已被 `PeaceDeclinedDay` 占用，故从 19 起。
        //    老档读回取默认值（0 / null）⇒ 判据在 `CurrentDay - 0 >= 窗口` 下自然成立，不会卡住不决。
        [SaveableProperty(19)] public int PendingPeaceDay { get; set; }
        [SaveableProperty(20)] public string PlayerPeaceLobby { get; set; }

        // —— **当前决议"采用时矛头是否已是敌国"**（**2026-09-30** 起持久化）——
        // 由来（用户口径）：「和占多且君主停战 ⇒ 议会可以不开，但**议和之后的和平期政策决定会还是得有**」。
        // 该标记是"**战后重整会议**"（`RoundtableEngine.IsResolutionTargetLost`）的**前提**：
        // 原先**刻意不持久化**（怕动已注册类型），代价是——**读档后**它变回 false ⇒ 战后重开被推迟到
        // 一年一度的和平期常设会议，等于"仗打完了却不议事"。现按编号纪律追加（**只增不改号**）。
        [SaveableProperty(21)] public bool ResolutionTargetWasEnemy { get; set; }

        // —— **逼宫/退位状态三槽**（**2026-10-06 全量审核 P0-4**）——
        // 原先只在内存（`KingdomState.AbdicationDay/AbdicationSucceeded/DominanceDays`）⇒ **读档即复位**：
        // 冷却（成功 420 天／失败 90 天）与"实力碾压连续 30 天"都能靠反复读档刷穿 —— 与"逼宫要付代价"的设计直接冲突。
        // ⚠️ **零值二义**：`AbdicationDay` 的哨兵是 **-9999 ＝ 从未**，而老档读回缺省 **0**；
        //    故读档侧只在 `!= 0` 时覆盖（见 `RoundtableBehavior.ApplySnapshot`），保住 -9999 语义。
        //    （**2026-10-06 批 3 起**：新档的"结果"改用下面的 `AbdicationOutcome` 三态直说，
        //      本字段退为"只报哪天"；旧判据保留作**老档双读**路径。）
        [SaveableProperty(22)] public int AbdicationDay { get; set; }
        [SaveableProperty(23)] public bool AbdicationSucceeded { get; set; }
        [SaveableProperty(24)] public int DominanceDays { get; set; }

        /// <summary>
        /// **逼宫结果 · 三态**（**2026-10-06 批 3 新增 · 号段 25**）：`0 = 从未`／`1 = 失败`／`2 = 成功`。
        ///
        /// 为什么加它：原先"逼宫过没有、成没成"只能从 `AbdicationDay`（-9999 哨兵）＋ `AbdicationSucceeded`（bool）
        /// **推断**，而哨兵与缺省值 0 **撞车**（零值二义，P0-4 时就为它写过 `!= 0` 守卫）。
        /// 现在**结果由本字段直说**，`AbdicationDay` 只负责"哪天"。
        /// ⚠️ **老档没有本字段**（读回 0 ＝ 从未）⇒ 读档侧**必须**退回"旧双字段"判据，否则**老档的逼宫记录静默丢失**
        /// （冷却被当"从未"⇒ 可立即再逼宫）。
        /// 写出侧**三样都写**：旧两字段是给**老版本读新档**留的退路。
        /// </summary>
        [SaveableProperty(25)] public int AbdicationOutcome { get; set; }
    }

    /// <summary>
    /// 军功贷款的持久化快照（变更案 §2、§7.1）：字段与 <see cref="FiefLoanRecord"/> 一一对应，
    /// 但不附带 <c>Remaining</c> 计算属性——它是派生的，读档时由 LoanAmount-RepaidAmount 自然还原。
    /// </summary>
    public class RoundtableLoanSnapshot
    {
        [SaveableProperty(1)] public string ClanId { get; set; }
        [SaveableProperty(2)] public string SettlementId { get; set; }
        [SaveableProperty(3)] public int LoanAmount { get; set; }
        [SaveableProperty(4)] public int RepaidAmount { get; set; }
        [SaveableProperty(5)] public int StartDay { get; set; }
        [SaveableProperty(6)] public int TermDays { get; set; }
        [SaveableProperty(7)] public float InterestRate { get; set; }
    }
}
