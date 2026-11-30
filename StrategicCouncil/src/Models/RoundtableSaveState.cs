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
    ///
    /// ⚠️ **2026-10-06 批 4「硬切」**：本类编号**已按"域"重排**
    /// （1 标识｜2-5 国民度｜6-13 决议｜14 会期｜15-18 停战复核｜19-21 逼宫｜22-24 账本与记录），
    /// 并**删掉一个字段**（`AbdicationSucceeded` —— 结果已由 `AbdicationOutcome` 三态直说）。
    /// **编号重排与"换存 key"必须同批**（`RoundtableBehavior.SaveKey` → `..._states_v2`）：
    /// 编号就是字段在存档里的**身份**，重排后若还读旧 key 的数据，就是**静默错读**（比报错难查得多）。
    /// ⇒ 本版起**不兼容老档**（旧 key 的数据不被读入），对外口径见 `CHANGELOG` `[1.3.0]`。
    /// </summary>
    public class RoundtableSaveState
    {
        // ══ 一、标识（1）══════════════════════════════════════════════════════
        [SaveableProperty(1)] public string KingdomId { get; set; }

        // ══ 二、国民度（2-5；变更案 §四）════════════════════════════════════════
        [SaveableProperty(2)] public float WarFatigue { get; set; }
        [SaveableProperty(3)] public float DiplomaticEnmity { get; set; }
        [SaveableProperty(4)] public float FiscalOverdraft { get; set; }
        [SaveableProperty(5)] public float PublicWeariness { get; set; }

        // ══ 三、当前决议（6-13；变更案 §7.1）════════════════════════════════════
        [SaveableProperty(6)] public bool HasResolution { get; set; }
        [SaveableProperty(7)] public int ResolutionLevel { get; set; }          // (int)MobilizationLevel（读侧按 Enum.IsDefined 校验）
        [SaveableProperty(8)] public int ResolutionStartDay { get; set; }       // 大远征三年上限的计时起点（跨读档连续，否则上限形同虚设）
        [SaveableProperty(9)] public float ResolutionPassedScore { get; set; }
        [SaveableProperty(10)] public string TargetKingdomId { get; set; }
        /// <summary>点名目标（**单个**）：保留 —— 界面仍读它，且写档时同步写首个（与下面的列表并存）。</summary>
        [SaveableProperty(11)] public string TargetSettlementId { get; set; }
        /// <summary>点名目标（**多个**；2026-09-28 由"单个"扩为"多个"）：写档时写全部；读档时若本列表为空而单值非空 ⇒ 由单值回填。</summary>
        [SaveableProperty(12)] public List<string> TargetSettlementIds { get; set; } = new List<string>();
        /// <summary>
        /// 采用决议时"矛头是否已是敌国"（2026-09-30 起持久化）：它是"**战后重整会议**"
        /// （`RoundtableEngine.IsResolutionTargetLost`）的**前提**；不存 ⇒ 读档后变 false ⇒ 仗打完了却不议事。
        /// </summary>
        [SaveableProperty(13)] public bool ResolutionTargetWasEnemy { get; set; }

        // ══ 四、开会计时（14；变更案 §7.1 未列，但同理需要连续）════════════════════
        // 重开冷却与和平兜底间隔都以 CouncilDay 为计时起点；不持久化会让读档后
        // 「today - 0 >= 冷却」恒成立 ⇒ 一读档就立刻重开会（或立刻触发和平兜底会议）。
        [SaveableProperty(14)] public int CouncilDay { get; set; }

        // ══ 五、停战复核（15-18；2026-09-28 立、09-30 加固参与感）══════════════════
        // 前两项都必须持久化：不存 `PendingPeaceEnemyId` ⇒ 读档后玩家再也看不到那次问询（问题凭空消失）；
        // 不存 `PeaceDeclinedDay` ⇒ 读档后同一天反复弹同一个问题（否决形同没否决）。
        [SaveableProperty(15)] public string PendingPeaceEnemyId { get; set; }
        [SaveableProperty(16)] public int PeaceDeclinedDay { get; set; }
        /// <summary>举手日：给玩家封臣表态窗口的计时起点（不存 ⇒ 读档后窗口判据立刻成立，玩家再也拿不到表态机会）。</summary>
        [SaveableProperty(17)] public int PendingPeaceDay { get; set; }
        /// <summary>玩家游说表态："peace"／"war"／"none"／空（**运行期仍是字符串**；若要改枚举须再换一次 key）。</summary>
        [SaveableProperty(18)] public string PlayerPeaceLobby { get; set; }

        // ══ 六、逼宫/退位（19-21；P0-4 立 · 批 3 加三态 · 批 4 删布尔）════════════════
        /// <summary>逼宫的"**哪天**"（运行期以 -9999 ＝ 从未；**只看日期无意义 —— 结果看下一项**）。</summary>
        [SaveableProperty(19)] public int AbdicationDay { get; set; }
        /// <summary>
        /// **逼宫结果 · 三态**：`0 ＝ 从未`／`1 ＝ 失败`／`2 ＝ 成功`。
        /// 由来：原先"逼宫过没有、成没成"只能从 `AbdicationDay` 的 **-9999 哨兵** ＋ 一个 bool **推断**，
        /// 而哨兵与缺省值 0 **撞车**（零值二义，P0-4 时就为它写过 `!= 0` 守卫）。
        /// **批 4「硬切」后它是唯一的结果来源**（那个 bool 字段已删）：旧 key 的数据不再读入 ⇒
        /// 哨兵语义退役，`AbdicationDay` 退为普通 `int`（由镜像助手同名同型直拷）。
        /// </summary>
        [SaveableProperty(20)] public int AbdicationOutcome { get; set; }
        /// <summary>实力碾压**连续**天数（"逼宫要连续 30 天"那道闸）。</summary>
        [SaveableProperty(21)] public int DominanceDays { get; set; }

        // ══ 七、账本与记录（22-24）══════════════════════════════════════════════
        /// <summary>**战争目标账本**（2026-09-28 · 既定目标要跨会议保留，**停战才一次性清空**）：只含 string／List&lt;string&gt;／int，容器可枚举可注册。</summary>
        [SaveableProperty(22)] public List<WarObjective> WarObjectives { get; set; } = new List<WarObjective>();
        /// <summary>军功贷款（变更案 §2、§7.1）。</summary>
        [SaveableProperty(23)] public List<RoundtableLoanSnapshot> Loans { get; set; } = new List<RoundtableLoanSnapshot>();
        /// <summary>家族不忠记录（原设计即随存档，SaveDefiner 早已为其注册容器）。</summary>
        [SaveableProperty(24)] public List<ClanObedienceRecord> ObedienceRecords { get; set; } = new List<ClanObedienceRecord>();

        // ══ 八、待分封据点（25；**2026-10-06 用户口径 · 追加**）══════════════════════════════
        /// <summary>
        /// **尚未结算的待分封据点**（攻下当天由 `ScheduleFiefDistribution` 排期，城已收归王室）。
        ///
        /// 为什么必须有它：`KingdomState.ActiveAuctions` **刻意不进存档**（变更案 §7.1）⇒
        /// 读档后**排期丢失 ⇒ 分封圆桌再也不会开** ⇒ 那座城**事实上永久归了王室**。
        /// 本字段只带**跨会话必要**的几项（见 <see cref="PendingFiefSnapshot"/>），读档时**重建** active auction，
        /// 让分封流程从断点继续（**并校验"仍归王室"**，避免把已分封的城重新变成待分配）。
        ///
        /// ⚠️ 编号 **25 ＝ 追加**（本类重排后用到 24；旧 `_v1` 时代的 25 与此**无关**：换 key 后两套互不相干）。
        /// 旧 v2 档缺本字段 ⇒ 读回空表 ⇒ 行为与本字段不存在时**一致**（历史竞标照旧丢失）✓
        /// </summary>
        [SaveableProperty(25)] public List<PendingFiefSnapshot> PendingFiefs { get; set; } = new List<PendingFiefSnapshot>();

        // ══ 九、会议届数（26；**2026-10-07 用户反馈 · 追加**）══════════════════════════════════
        /// <summary>
        /// **该国累计开过多少届会**（用于界面"第 N 届"）。
        ///
        /// 为什么必须持久化：原先届数来自 `RoundtableEngine._councilSeq`（**静态内存**），换局/读档时
        /// 被 `ResetStatics` 归零 ⇒ 读档后**又从第 1 届数起**（用户实测："总共开了几届会的计数也是不对的"）。
        /// 届数**不参与任何判定**，纯粹是"让玩家看见历史"的显示量 —— 但正因为如此它更不能丢。
        ///
        /// ⚠️ 编号 **26 ＝ 追加**（本类用到 25）；旧存档缺本字段 ⇒ 读回 **0** ⇒ 效果与旧行为一致（从零起数）✓
        /// </summary>
        [SaveableProperty(26)] public int CouncilSeqTotal { get; set; }

        /// <summary>
        /// **上一次落定时的档位**（`(int)MobilizationLevel`，0 ＝ 无 / 已退出有期限档）。
        ///
        /// **2026-10-18 用户实测**：大远征的 252 天安全阀**永不到期** —— 因为 `CommitResolution`
        /// 每次都把 `StartDay` 刷成"本次召开日"，而战时会议频繁 ⇒ 倒计时不断归零。
        /// 存下"上次档位"才能在下次落定时判断"是否同档重议"（同档 ⇒ 计时连续）。
        /// 旧档缺此字段取默认 0 ⇒ 视为"非同档" ⇒ 重新计时（可接受的平滑行为）。
        /// </summary>
        [SaveableProperty(27)] public int PolicyTermLevel { get; set; }

        /// <summary>
        /// **该档位的计时起点**（与 `CurrentResolution.StartDay` 同步）。
        ///
        /// 为什么必须随档：若只在运行期记住，**反复读档即可无限续期**，252 天上限形同虚设
        /// （与 `ResolutionStartDay` 当年立此字段的理由一致）。
        /// </summary>
        [SaveableProperty(28)] public int PolicyTermStartDay { get; set; }

        /// <summary>
        /// **我方累计伤亡战力**（据点战 ＋ 野战都算）。
        ///
        /// **2026-10-18 用户口径**："让伤亡比例也计入，只算比例做加权 —— 我方 1 : 对方 3 不该加权，
        /// 3 : 1 则疲劳积累极快"。累计值用于算这个比例（见 `StateManager.WarFatigueCasualtyMultiplier`）。
        /// 旧档取默认 0 ⇒ 比例为 0 ⇒ 倍率 1（只有时间累积），平滑。
        /// </summary>
        [SaveableProperty(29)] public float SelfCasualtyStrength { get; set; }

        /// <summary>**敌方累计伤亡战力**（同上，与 29 号成对）。</summary>
        [SaveableProperty(30)] public float FoeCasualtyStrength { get; set; }

        /// <summary>
        /// **战功待偿账**（**2026-11-01**）：与 `KingdomState.FiefClaims` 同名同型，由 `SnapshotMirror` 自动往返。
        /// 号段 **31**（只追加）。
        /// </summary>
        [SaveableProperty(31)] public List<FiefClaimRecord> FiefClaims { get; set; } = new List<FiefClaimRecord>();

        // ══ v2.0「圣王在朝」一批（2026-11-30）════════════════════════════════════
        // 规格书原号 31–40；31 已被 FiefClaims 占用 ⇒ 整体顺延 32–41。
        // 本批实际使用 35/36/38/39；32–34、37、40–41 留给二/三批，**不预占空字段**。
        [SaveableProperty(35)] public List<OffensiveOrderState> OffensiveOrders { get; set; } = new List<OffensiveOrderState>();
        [SaveableProperty(36)] public List<ClanFrontAssignment> ClanFrontAssignments { get; set; } = new List<ClanFrontAssignment>();
        [SaveableProperty(38)] public List<WeeklyForceSnapshot> WeeklyForceSnapshots { get; set; } = new List<WeeklyForceSnapshot>();
        [SaveableProperty(39)] public List<FrontAllocationState> FrontAllocations { get; set; } = new List<FrontAllocationState>();

        // v2.0 二批（2026-12-01）：规格书原 33/40，因 31 已占用 ⇒ 实际 34/41。
        [SaveableProperty(34)] public List<DefenseRelayRecord> DefenseRelayCount { get; set; } = new List<DefenseRelayRecord>();
        [SaveableProperty(41)] public List<KingdomBiasRecord> KingdomBiasLedger { get; set; } = new List<KingdomBiasRecord>();

        // v2.0 三批（2026-12-01）：实际号 40；37 未落（P-MERIT 未过，不预占）。
        [SaveableProperty(40)] public List<ArmyLeaderSelectionRecord> ArmyLeaderSelection { get; set; } = new List<ArmyLeaderSelectionRecord>();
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
