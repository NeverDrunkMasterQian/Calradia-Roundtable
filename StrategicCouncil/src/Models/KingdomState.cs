using System.Collections.Generic;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 国家状态对象：圆桌会议与状态管理器的核心数据载体。
    /// 三角指数（本我/自我/超我）驱动全部战略决策，国家精神健康度为衍生值。
    /// 设计依据：蓝图 §3.1。
    /// </summary>
    public class KingdomState
    {
        public string KingdomId { get; set; }

        // 三角指数 (0-100)：本我=忠诚/关系场，自我=经济/土地/利益场，超我=天命/民众支持
        public float IdIndex { get; set; }
        public float EgoIndex { get; set; }
        public float SuperEgoIndex { get; set; }

        // 衍生值
        public float NationalSpirit { get; set; }
        public StrategicResolution CurrentResolution { get; set; }

        /// <summary>
        /// **本届会议的快照**（年份／第几届／会期名三项**合而为一**；**2026-10-06 批 1b-4**）。
        ///
        /// 原先这里摊着三个独立字段（`CouncilYear`／`CouncilTerm`／`CouncilTermLabel`），但它们
        /// **永远一起写、一起读**（唯一赋值点＝`RoundtableEngine.TriggerCouncil`）、且全是**纯显示** ⇒
        /// 拆开只会让"加一项显示就要改多处"。现只留这一个快照；下面三个**只读属性**是为历史调用点
        /// （`RoundtableEngine.Council` 的日志/通知/显示名 ×4、`UI/M2CouncilSelectScreen` ×1）保留的兼容读法，
        /// 值全来自本快照 ⇒ **存储只有一份，读取零改动**。
        /// ⚠️ **不落盘**（运行期）；判定用的那一个是 `CouncilDay`（进存档）。
        /// </summary>
        public CouncilSession Council { get; set; }

        /// <summary>召开年份（显示用；**派生自 <see cref="Council"/>**，无快照时为 0 —— 与旧字段默认值同）。</summary>
        public int CouncilYear => Council?.Year ?? 0;

        /// <summary>
        /// 第几届（显示用；**派生**）。⚠️ 它同时是"**同日去重**"的**伴随判据**
        /// （`CouncilDay == 今天` 且本届存在 ⇒ 不再重复召开），**不是**纯显示值 —— 旧注释写"不参与任何判定"，
        /// 已于 2026-10-06 订正（口径见 <see cref="CouncilSession"/>）。
        /// </summary>
        public int CouncilTerm => Council?.Seq ?? 0;

        /// <summary>
        /// **该国累计开过多少届会**（**2026-10-07 用户反馈修正**）。
        /// 运行期镜像，随存档走：`RoundtableSaveState.CouncilSeqTotal` ⇒ `[SaveableProperty(26)]`
        /// （`RoundtableBehavior` 的 Build/Apply 两处同步）。
        /// ⚠️ 替代原先的**静态** `RoundtableEngine._councilSeq` —— 那个读档后被 `ResetStatics` 归零，
        /// 表现为"读档后届数又从 1 开始"（用户实测反馈）。
        /// ⚠️ 只做显示，**不参与任何判定**（与旧注释同口径）。
        /// </summary>
        public int CouncilSeqTotal { get; set; }

        /// <summary>会期显示名（显示用；**派生**，无快照时为 null —— 与旧字段默认值同）。</summary>
        public string CouncilTermLabel => Council?.Label;

        /// <summary>本届会议的原因（新战线/目标失效/和平兜底/读档补齐）。</summary>
        public RoundtableReason RoundtableReason { get; set; }
        public List<ClanObedienceRecord> ObedienceRecords { get; set; } = new List<ClanObedienceRecord>();

        /// <summary>
        /// 本次会议所针对的战线（新开战线或刚结束的战线）——存**王国 StringId**而非 Kingdom 对象。
        /// 决议生成时优先从中挑选主攻方向——"因为跟北帝国开战才开会，矛头自然指向北帝国"，
        /// 而不是在全国范围内另挑一个最弱者。为空则退回常规的目标选择逻辑。
        ///
        /// 为什么存 ID 而不是对象引用（P4 消雷，务必保持）：
        /// 原实现是 List&lt;Kingdom&gt;，而 RoundtableSaveDefiner 从未注册 List&lt;Kingdom&gt; 的容器定义。
        /// 只要这个字段被卷进任何一次对象图序列化，读档反序列化就会因找不到容器定义而进入死循环
        /// （非异常，try-catch 无法拦截），表现为"模组不匹配"弹窗后点"是"即卡死（v1.1.2 元凶）。
        /// 降级为 string 后该风险从数据结构层面消失，日后即便 KingdomState 整体进存档也不会再炸。
        /// 本字段仍是短期运行期状态（会后即弃），不持久化。
        /// </summary>
        public List<string> PreferredTargetIds { get; set; } = new List<string>();

        /// <summary>
        /// 进行中的分封竞标（变更案 §2）：settlementId → 竞标状态。
        /// 运行期内存，不进存档。含"已排期但未开始"的条目（`AuctionStartDay` 在未来）。
        /// </summary>
        public Dictionary<string, FiefAuctionState> ActiveAuctions { get; set; }
            = new Dictionary<string, FiefAuctionState>();

        /// <summary>
        /// 本国的家族派系（2026-09-09 新增）：抱团的政治集团，
        /// 派内互相背书、在分封角逐中互相让位。
        /// </summary>
        public List<ClanFaction> Factions { get; set; } = new List<ClanFaction>();

        // ══ **批三 · 君主退位机制**（2026-10-04）状态槽 ══

        /// <summary>**上次君主更迭日**（成功或失败都记；-9999 ＝ 从未）—— 冷却判据（成功 420 天＝五年／失败 90 天）。</summary>
        public int AbdicationDay { get; set; } = -9999;

        /// <summary>**上次逼宫是否成功**（冷却时长按它分流：成功 420 天／失败 90 天）。</summary>
        public bool AbdicationSucceeded { get; set; }

        /// <summary>
        /// **寡头 · 实力碾压的连续天数计数**（用户#1："凌驾于皇室之上，并且**持续一段时间**"）：
        /// 当日满足"望族分 ≥ 皇室 ×`AbdicationDominanceRatio`"就 +1，不满足清零；
        /// 达到 `AbdicationDominanceDays`（30）⇒ 触发逼宫。
        /// </summary>
        public int DominanceDays { get; set; }

        /// <summary>
        /// **最后一次停战日**（**2026-10-06 全量审核 P2-10** · 案一 §四.4"战后赏功臣"的判据起点）；
        /// **运行期字段、刻意不进存档**（-9999 ＝ 本局还没停过战）：读档后清零的代价只是"这一次不再判为战后"，
        /// 而**不重复赏**由随档的 `AiActionLedger.RewardMerit` 把关（那才是防刷穿的那道闸）。
        /// 维护点：`RoundtableBehavior.OnDailyTick` 取战况 diff 时，`ended` 里的每国记当天。
        /// </summary>
        public int LastWarEndDay { get; set; } = -9999;

        /// <summary>
        /// **战争目标账本**（**2026-09-28** · 用户口径：「**保留每次开会的既定目标，
        /// 直到停战以后一次性清空——不论达成还是没达成**，以防多次宣战/被宣战造成的目标覆盖」）。
        ///
        /// 按**敌国**一组（`WarObjective`）；会议结论里的目标**并入**（只增不改），
        /// 与该敌**停战**时整条清掉（每日由 `RoundtableEngine.PruneWarObjectives` 收口）。
        /// 随存档持久化（`RoundtableSaveState.WarObjectives` ⇒ `[SaveableProperty(15)]`）。
        /// </summary>
        public List<WarObjective> WarObjectives { get; set; } = new List<WarObjective>();

        /// <summary>
        /// **待表决的停战对手**（**2026-09-28**）：既定目标"全部搞定"⇒ 开一次「**停战复核**」会议，
        /// 议题只有"要不要停战"。此处存的是**那一场会议的对手国 id**（空串＝没有待表决）。
        /// ⚠️ 玩家是君主 ⇒ 由界面问（`RoundtableUI`）；AI 王国 ⇒ 由 `WarObjectiveEngine` 票决收口。
        /// </summary>
        public string PendingPeaceEnemyId { get; set; }

        /// <summary>
        /// **玩家/AI 否决停战的游戏日**（**2026-09-28**）：同一批目标**不再天天问** ——
        /// 只有"目标被更新过"（`WarObjective.LastMergedDay` 更晚）才值得再复核一次。
        /// </summary>
        public int PeaceDeclinedDay { get; set; }

        /// <summary>
        /// **停战复核「举手」的那一天**（**2026-09-30**）：即 `PendingPeaceEnemyId` 被写入的游戏日。
        /// 用途：给**玩家（封臣）**一个**表态窗口**（`WarObjectiveEngine.PeaceLobbyDays` 天）——
        /// 玩家在这届「停战复核」会议上可游说主和/主战，窗口过后才由君主（AI）票决收口。
        /// 随存档持久化（`RoundtableSaveState.PendingPeaceDay`）。
        /// </summary>
        public int PendingPeaceDay { get; set; }

        /// <summary>
        /// **玩家（封臣）在停战复核上的游说表态**（**2026-09-30** · 用户口径：「让玩家有点参与感，
        /// 同时也可以视情况决定要不要战争扩大化」）。
        ///
        /// 取值：`"peace"`（主和）/ `"war"`（主战）/ `"none"`（已问过、不表态）/ 空（本役还没问过）。
        /// ⚠️ **本字段只影响计票权重，不构成决议**——决议权仍在君主（AI）手上（红线 8）。
        /// ⚠️ 必须持久化：否则读档后同一届复核会**反复弹**（且玩家的表态凭空消失）。
        /// </summary>
        public string PlayerPeaceLobby { get; set; }

        /// <summary>
        /// 协防请求（2026-09-09 新增，⑨）：封臣据点遭敌威胁时向君主请援。
        /// 运行期状态，不进存档（下次威胁出现会重新生成）。
        /// </summary>
        public List<DefenseRequest> DefenseRequests { get; set; } = new List<DefenseRequest>();

        /// <summary>
        /// 协防冷却表（2026-09-10 新增）：键＝「请求家族 | 据点 | 被请求家族」，值为**上次提请的纪元日**。
        ///
        /// 存在理由：用户反馈"整天就在那忙着批协防"——敌军团在境内反复游弋时，
        /// 同一家族会就同一地区反复向同一家求援，玩家被问询淹没。
        /// 故按「家族 × 地区 × 被请求家族」记冷却（天数见 DefenseRequestEngine.DefenseCooldownDays）。
        /// 同 DefenseRequests：纯运行期、不进存档（读档后冷却归零，至多多问一次，可接受）。
        /// </summary>
        public Dictionary<string, int> DefenseCooldowns { get; set; } = new Dictionary<string, int>();

        /// <summary>
        /// 家族之间的私盟（私人行为 PrivatePact 的产物）。
        /// 蓝图 §4.4 原本只广播事件、不留痕，于是盟约对政治毫无影响；
        /// 这里补上记录，让盟友能在投票中互相背书、在角逐中互相让位。
        /// </summary>
        public List<ClanPactRecord> Pacts { get; set; } = new List<ClanPactRecord>();
        // ══ **人情经济账本**（2026-10-02 第 0 批地基）══════════════════════════════
        // 运行期字段；**进存档的是 `KingdomSocialSnapshot` 的 5/6/7 号段**（social_v1 同容器、同 key），
        // 故这里**刻意不加 `[SaveableProperty]`** —— `KingdomState` 只作旧档消费式读取，
        // 不动它的字段布局（加字段会牵连既有存档，见 `RoundtableSaveDefiner` 头部说明）。
        public List<PactFavorRecord> PactFavors { get; set; } = new List<PactFavorRecord>();
        public List<PactBetrayalRecord> PactBetrayals { get; set; } = new List<PactBetrayalRecord>();
        public List<RoyalFavorRecord> RoyalFavors { get; set; } = new List<RoyalFavorRecord>();
        public List<GraceRecord> Graces { get; set; } = new List<GraceRecord>();   // 恩典流水（案一 §四.3 频控；2026-10-03 新增）
        public List<AiActionRecord> AiActions { get; set; } = new List<AiActionRecord>();   // AI 动作频控（持久化，号段 9）

        /// <summary>
        /// **战功待偿账**（**2026-11-01**）：攻下城时给参战家族挂的"血酬"，分配或满 5 年后结算。
        /// 与 `RoundtableSaveState.FiefClaims` **同名同型** ⇒ `SnapshotMirror` 自动搬运。
        /// ⚠️ 只存尚未结清的条目；结算/作废即移除（见 `FiefClaimLedger`）。
        /// </summary>
        public List<FiefClaimRecord> FiefClaims { get; set; } = new List<FiefClaimRecord>();

        // ══ v2.0「圣王在朝」一批（2026-11-30）════════════════════════════════════
        // 规格书原号 31–40；31 已被 FiefClaims 占用，按“只追加不改旧号”整体顺延到 32–41。
        // 本批实际落 35/36/38/39；32–34、37、40–41 保留给二/三批，届时再追加，不预占空字段。
        public List<OffensiveOrderState> OffensiveOrders { get; set; } = new List<OffensiveOrderState>();     // 35
        public List<ClanFrontAssignment> ClanFrontAssignments { get; set; } = new List<ClanFrontAssignment>(); // 36
        public List<WeeklyForceSnapshot> WeeklyForceSnapshots { get; set; } = new List<WeeklyForceSnapshot>(); // 38
        public List<FrontAllocationState> FrontAllocations { get; set; } = new List<FrontAllocationState>();   // 39

        // v2.0 二批（2026-12-01）：34 接力计数 / 41 历史账落盘；台账与战令运行期。
        public List<DefenseRelayRecord> DefenseRelayCount { get; set; } = new List<DefenseRelayRecord>();      // 34
        public List<KingdomBiasRecord> KingdomBiasLedger { get; set; } = new List<KingdomBiasRecord>();        // 41
        public List<ThreatLedgerEntry> ThreatLedger { get; set; } = new List<ThreatLedgerEntry>();
        public List<DefenseOrder> DefenseOrders { get; set; } = new List<DefenseOrder>();

        // v2.0 三批（2026-12-01）：40 军团长选拔/缓冲期排期；37 战功分摊未落（P-MERIT 未过）。
        public List<ArmyLeaderSelectionRecord> ArmyLeaderSelection { get; set; } = new List<ArmyLeaderSelectionRecord>(); // 40

        /// <summary>
        /// 进行中的军功贷款（变更案 §2）：战功家族财力不足时可贷款参与竞标，按季还款。
        /// </summary>
        public List<FiefLoanRecord> ActiveLoans { get; set; } = new List<FiefLoanRecord>();

        /// <summary>
        /// 国民度 / 战略疲劳指标（0-100，变更案 §四）：战争疲劳、外交敌意、财政透支、民众厌战。
        /// 自 P4 起随存档持久化（变更案 §7.1）——这是"战争要有长期代价"的前提：
        /// 读档就清零等于疲劳可以被反复读档洗掉，也就无所谓长期代价了。
        /// </summary>
        public float WarFatigue { get; set; }        // 战争疲劳度
        public float DiplomaticEnmity { get; set; }  // 外交敌意积累
        public float FiscalOverdraft { get; set; }   // 财政透支度
        public float PublicWeariness { get; set; }   // 民众厌战度


        /// <summary>
        /// 上次召开圆桌会议的游戏内天数（CampaignTime.Now.ToDays，P4 起随存档持久化）。
        /// 战况驱动后它是两项判定共同的计时起点：
        ///   · 目标失效后的重开冷却（避免决议目标一停战就天天重开）；
        ///   · 和平期兜底会议的间隔（长期无战事也要议事，否则 MOD 在和平期彻底静默）。
        /// </summary>
        public int CouncilDay { get; set; }

        /// <summary>
        /// **上一次落定时的档位**（`(int)MobilizationLevel`；0 ＝ 无 / 已退出有期限档）。
        /// 与 `PolicyTermStartDay` 配对，用来判断"**同档重议**" ⇒ 计时连续（见 `CommitResolution`）。
        /// 落盘：`RoundtableSaveState[27]`。
        /// </summary>
        public int PolicyTermLevel { get; set; }

        /// <summary>
        /// 该档位的**计时起点**（与 `CurrentResolution.StartDay` 同步）。落盘：`RoundtableSaveState[28]`。
        ///
        /// **2026-10-18 用户实测（大远征永不到期）**：没有它就只能每次落定都重置起点，
        /// 而战时会议频繁 ⇒ 252 天永远差一天。
        /// </summary>
        public int PolicyTermStartDay { get; set; }

        /// <summary>
        /// **我方累计伤亡战力**（据点战 ＋ 野战都算）。落盘：`RoundtableSaveState[29]`。
        ///
        /// **2026-10-18 用户口径**：战损比也计入疲劳 ——
        /// 我方损失 : 对方损失 ≤ 1:3 ⇒ 不加权；= 3:1 ⇒ 疲劳积累极快。
        /// 只有比例参与判定，**绝对值不参与**（小国打出 3:1 与大国的 3:1 同权）。
        /// </summary>
        public float SelfCasualtyStrength { get; set; }

        /// <summary>**敌方累计伤亡战力**。落盘：`RoundtableSaveState[30]`。</summary>
        public float FoeCasualtyStrength { get; set; }

        /// <summary>
        /// 玩家所在王国的圆桌会议界面「待补弹」标记（运行期内存，不进存档）。
        /// 存在理由：读档后首帧为避免打断玩家而静默重算，但重算时若无条件把界面丢弃，
        /// 玩家本应看到的圆桌会议就永远不会弹出。因此静默重算时挂起本标记，
        /// 等玩家回到大地图再补弹，最多延后，绝不丢失。
        /// </summary>
        public bool PlayerCouncilPending { get; set; }

        /// <summary>
        /// 本王国的当前决议是否由存档恢复而来（**运行期标记，不进存档**）。
        /// 存在理由：读档首帧为让 AI 决策依据就位，原本会静默重开一次会议并重新裁定决议；
        /// 但那会把刚恢复的决议直接覆盖掉，令选择性持久化形同虚设。
        /// 故由读档流程置位，首帧据此跳过该王国的静默重算（见 RoundtableBehavior.OnDailyTick）。
        /// </summary>
        public bool ResolutionRestored { get; set; }

        /// <summary>
        /// 国家精神是否已就位（**运行期标记，不进存档**）。
        ///
        /// 用于区分两种"精神 = 0"：①**读档恢复的真实 0**（国家真的到谷底了，不该被覆盖）；
        /// ②**尚未初始化的 0**（新战局 / 旧存档无此数据，应由 <c>EnsureNationalSpiritInitialized</c> 兜底算出）。
        /// 早先用 `NationalSpirit > 0f` 判"是否初始化"，会把真实的谷底值误判成未初始化并改掉。
        /// </summary>
        public bool NationalSpiritInitialized { get; set; }

        /// <summary>
        /// 本国**改革后**的政体；`null` 表示"未改革，按固定表"（见 `GovernmentTypes.FixedTable`）。
        /// 用可空枚举而非哨兵值，是为了让"没改革过"与"改革成专制"可区分——
        /// 专制既是初始值也可能是一次改革的**结果**，用哨兵会把两者混为一谈。
        /// 2026-09-11 政体重磅更新引入；随存档持久化（独立 key）。
        /// </summary>
        public GovernmentType? Government { get; set; }
    }
}
