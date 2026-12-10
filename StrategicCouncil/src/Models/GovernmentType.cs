using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;   // 政体分配自愈的留痕（Models → Core 的回引先例见 ClanObedienceRecord）

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 国家政体（2026-09-11 新增，重磅更新）。
    ///
    /// 与 <c>Core.StrategicCulture</c> **正交**：
    ///   · StrategicCulture 管"这个国家**能不能 / 偏好怎么打**"（可选档位、宣战倾向、矛头偏好）；
    ///   · GovernmentType 管"这个国家**怎么议事、怎么执行**"
    ///     （谁定基调、支持度怎么聚合、通过门槛、提案代价、不忠容忍、执行强度、指数权重）。
    ///
    /// 开局按王国固定；**玩家（君主）可通过御前会议改革**（见 UI/GovernmentUI）。
    /// </summary>
    public enum GovernmentType
    {
        /// <summary>专制：传统君臣。君主独断，令行禁止，但压不住不满。</summary>
        Autocracy = 0,

        /// <summary>寡头：军头 / 富商政治。大族影响力独大，惜战。</summary>
        Oligarchy = 1,

        /// <summary>共和：贵族元老院。一人一票，最稳也最不敢动。</summary>
        Senate = 2,

        /// <summary>联邦：城邦联邦。私盟/派系决定票数，中央最弱、成员自治。</summary>
        Federation = 3,
    }

    /// <summary>
    /// 某政体的全部修正值（**单一数据源**）。
    ///
    /// 约定：所有"乘子"默认 1.0、"加值"默认 0 —— 即中立值，保证未启用政体时行为与加入本系统前一致
    /// （代码规范 §六：新增机制不得改变既有行为，除非显式启用）。
    /// 参考量级见 `docs\core\蓝图.md` §4.6。
    /// </summary>
    public class GovernmentProfile
    {
        public GovernmentType Type { get; set; }
        public string Name { get; set; } = "";
        public string NameEn { get; set; } = "";

        /// <summary>一句话要点（中文），供会议正文与「议政体」界面显示。取用时经 Localizer.Pick 按语言二选一。</summary>
        public string Summary { get; set; } = "";

        /// <summary>
        /// 一句话要点（英文）。2026-09-13 批次 2a 补：此前只有中文，
        /// 英文版下会议头与「议政体」界面直接显示中文摘要，等于没翻。
        /// </summary>
        public string SummaryEn { get; set; } = "";

        // —— 决策层 ——

        /// <summary>提案者自持的支持度（默认 100）。专制更高（君主一言九鼎）。</summary>
        public float ProposerSupport { get; set; } = 100f;

        /// <summary>支持度聚合时对影响力取的幂次 α：&lt;1 削平大族（一人一票倾向），&gt;1 放大（大族独大）。</summary>
        public float InfluencePower { get; set; } = 1f;

        /// <summary>私盟（两人）支持度加成。</summary>
        public float PactBonus { get; set; } = 1.25f;

        /// <summary>同派支持度加成。</summary>
        public float FactionBonus { get; set; } = 1.3f;

        /// <summary>
        /// **派系罢免领袖的门槛乘子**（**2026-10-04 · 异议罢免领袖** · 用户口径"现在就把乘子放进政体档案，大修时统一调"）。
        ///
        /// 语义：罢免门槛＝**离心成员占非领袖成员的比例**（基数 **0.5** ＝人头过半）× 本乘子 ——
        ///   · 联邦 **0.8** ⇒ 过 40% 即可罢（成员自治，领袖本是协调者）；
        ///   · 共和 **1.0** ⇒ 基准（一人一票，过半数说话）；
        ///   · 寡头 **1.2** ⇒ 过 60% 才可罢（大族把持，动领袖要更大共识）；
        ///   · 专制 **1.5** ⇒ 过 75% 才可罢（不容异心，派内也不轻易换帅）。
        /// 默认 1.0（＝中立值）：未启用政体系统时行为与加入本机制前**逐字一致**（代码规范 §六）。
        /// </summary>
        public float FactionRecallThresholdScale { get; set; } = 1f;

        // ══ **政体大修 · 招牌层字段**（**2026-10-04 批一** · 见 `docs/design/变更案-2026-10-04-政体大修.md`）══
        // ⚠️ **批一只落字段：全默认中性、零读取点** ⇒ 行为与改动前**逐字一致**（代码规范 §六）。
        //    批二/批三接线时才赋四档取值；"一强一弱其余中性"由招牌字段与既有 18 维共同表达。

        /// <summary>**专制招牌 · 褫夺与君恩的闭环强度**（1.0＝中性）：赏（君恩）⇒ 被赏之族在投票/协防/派系中更配合；罚（褫夺）⇒ 震慑同派与私盟。**批二接线**。</summary>
        public float GraceClosureScale { get; set; } = 1f;

        // ⚠️ **2026-10-06 字段闭合批（删项登记）**：此处原有三个"**批二接线**"字段 ——
        //   `MarriageTierPenaltyScale`（寡头·门第乘子）／`FoundationVoteRequired`（共和·立族须表决）／
        //   `ReliefToNeighbors`（联邦·协防改向邻邦）。它们自 2026-10-04 落字段起**全仓零读取点**
        //   （`search_content` 实证仅剩声明本身），而《代码规范》§二十六 第 4 条把"定义了却没人调用"列为
        //   **比不定义更危险**的形状 ⇒ 本批**删除**。将来真要接线时按新变更案**重新加字段**，
        //   而不是留一个看起来已实现的空壳（同口径见 `docs/design/变更案-2026-10-06-底层字段闭合与镜像自动化.md` §四）。

        /// <summary>
        /// **君主退位模式**（**批三** · 2026-10-04 用户八条裁决）：
        /// **0 ＝ 不可被逼退**（基线／未启用政体；仅玩家主动退位，走原生 `AbdicateTheThrone`）／
        /// **1 ＝ 大族逼宫**（寡头：**实力碾压持续** —— 望族分 ≥ 皇室 ×`AbdicationDominanceRatio` 且连续
        /// `AbdicationDominanceDays` 天；**不读不满/君恩** —— 用户原话："皇室可以用皇恩来强行控制，反而没那个味了"）／
        /// **2 ＝ 表决**（共和：影响力加权过半）／
        /// **3 ＝ 邦联推举**（联邦：**不满家族 ≥ `AbdicationClanFraction`（1/4）** 即启动罢免流程，各邦 1 票）／
        /// **4 ＝ 极压政变**（专制：**阈值全档最高** —— 不忠 ≥8 ＋ 关系 ≤−50 ＋ 派系覆盖 ≥2/3 三重闸全过）。
        /// </summary>
        public int AbdicationMode { get; set; }

        /// <summary>**寡头逼宫 · 实力碾压倍数**：某族望族分 ≥ 皇室 ×本值 ⇒ 计一天（默认 1.5）。</summary>
        public float AbdicationDominanceRatio { get; set; } = 1.5f;

        /// <summary>**寡头逼宫 · 碾压需持续天数**（默认 30；"持续一段时间"）。</summary>
        public int AbdicationDominanceDays { get; set; } = 30;

        /// <summary>**共和 · 表决门槛**（影响力加权支持占比，默认 0.5 ＝ 过半）。</summary>
        public float AbdicationSupportFraction { get; set; } = 0.5f;

        /// <summary>**联邦 · 联署门槛**（不满家族占家族总数比例，默认 0.25 ＝ 1/4 即启动罢免流程）。</summary>
        public float AbdicationClanFraction { get; set; } = 0.25f;

        /// <summary>
        /// **专制招牌 · 皇室吸纳**（**批二**；默认 false ＝照旧）：true ⇒ 君主可把封臣家的未婚男女
        /// **吸进皇室**（男＝入赘／女＝外娶，**同一通道**）。**2026-10-04 用户裁决**：此机制
        /// **只存在于专制** —— 故它是**档案字段**而非"按枚举名写死"（单一数据源：换档即随档案走）。
        /// </summary>
        public bool RoyalIntakeEnabled { get; set; }

        /// <summary>
        /// **寡头招牌 · 三族共治**（**批二 · 步①**；默认 false ＝照旧）：
        /// true ⇒ 议事由**望族三席**主导（提案／表决／附议搁置／君恩两段锁）；
        /// 望族榜与可见性见 `Core/ClanRankEngine`（**2026-10-04 用户设计**：独有机制由"联姻织网"改为三族共治）。
        /// </summary>
        public bool ThreeClanRule { get; set; }

        /// <summary>
        /// **共和招牌 · 派系表决**（**批二**；默认 false ＝照旧）：true ⇒ 圆桌决议与立族动议**一律按派系票裁**
        /// （支持派系影响力之和 ＞ 反对派系；散户保留独立票；无派系／开关关 ⇒ 退回基线）；
        /// 立族门槛与"新族更强"同批落在这里的下面几个字段。见 `Core/RepublicRule`。
        /// </summary>
        public bool FactionVoteDecides { get; set; }

        // ── **共和 · 立族与新族参数**（默认＝**现行值** ⇒ 其余政体逐字同旧）────────────────

        /// <summary>立族**主家成本乘子**（共和 ×1.5：立族更难）。</summary>
        public float ClanFoundCostScale { get; set; } = 1f;

        /// <summary>立族**成立限速**（天）：同国距上次成立不足此天数 ⇒ AI 动议作废。现行 7；共和 10。</summary>
        public int ClanFoundRateLimitDays { get; set; } = 7;

        /// <summary>立族动议**时效**（天）：超期未裁 ⇒ 过期作废。现行 10；共和 14。</summary>
        /// <summary>**动议时效的唯一默认值**（**2026-10-06 字段闭合批**：原先此处写字面量 `10`、
        /// 而 `ClanFoundationEngine.Propose.cs` 又私藏一份 `const MotionExpiryDays = 10` 作回落 ⇒ **双源**：
        /// 共和档改成 14 之后，"回落值"仍停在 10，谁都不知道该信哪个。现收敛到本常量一处。</summary>
        public const int DefaultMotionExpiryDays = 10;

        public int MotionExpiryDays { get; set; } = DefaultMotionExpiryDays;

        /// <summary>入派关系门槛（与派系领袖关系 ≥ 此值）。现行 25；**共和 15**（更容易做大 —— "派系壮大"）。</summary>
        public int FactionJoinRelation { get; set; } = 25;

        /// <summary>
        /// 自动退派关系线（低于此值 ⇒ 退派）。现行 15；**共和 10**。
        /// ⚠️ **必须与 <see cref="FactionJoinRelation"/> 拉出滞回带**（否则入=出 ⇒ 每日反复进退抖动）——
        /// 共和下 15 入 / 10 出 ＝ 5 点带（用户"压到 15"的口径按此安全落地，见变更案登记）。
        /// </summary>
        public int FactionBreakRelation { get; set; } = 15;

        /// <summary>立族后**新家族等级**。现行 2（取原生 `CompanionToLordClanStartingTier`）；**共和 3**（"新族更强"）。</summary>
        public int NewClanTier { get; set; } = 2;

        /// <summary>
        /// 立族时**注入的定制 NPC 数**。**2026-10-31 起固定 4**（2 男 2 女，见 `ClanFoundationEngine.CustomNpcSlots`）。
        /// 政体仍可覆盖本值，但注入侧会按名额表长度封顶——多传不会多造。
        /// （旧口径：现行 3、共和 4。）
        /// </summary>
        public int InjectNpcCount { get; set; } = 4;

        // ── **联邦 · 私盟网络参数**（2026-10-04 政体大修 · 批二；**默认＝现行值** ⇒ 其余档逐字同旧）──

        /// <summary>每家私盟**总份数上限**。现行 2；**联邦 3**。</summary>
        public int MaxPactsPerClan { get; set; } = 2;

        /// <summary>**皇室**的私盟总上限（0 ＝ 与普通家族同）。**联邦 4** —— "皇室是最大的私盟头子"。</summary>
        public int MaxPactsPerRulingClan { get; set; }

        /// <summary>
        /// **同一类型**（轨）的私盟上限。**基准 1 ＝ 私盟按类型排他**（用户："有一份军事私盟不能再签订一份军事私盟"）。
        /// **联邦 2** —— "联邦体制下可以签订两份相同类型的私盟"（同类增强）。
        /// ⚠️ **登记**：这条基准规则**此前代码里没有**（只有"每家 ≤2 份"与"同一对唯一"）⇒ 本批**补上**，
        /// 属**有意的基线补齐**（用户口径），非回归。
        /// </summary>
        public int MaxPactsPerKind { get; set; } = 1;

        /// <summary>盟约家族加入军团时的**影响力折扣**（现行 0.5 ＝ `ArmyPactCostPatch.PactCostFactor`）。**联邦 0**（完全免费）。</summary>
        public float PactArmyCostFactor { get; set; } = 0.5f;

        /// <summary>**经济盟**：结盟双方**每块封地每日繁荣增量**（硬数值）。现行 0；**联邦 +20**（≈ 一张抵掉普通远征 −15 还剩 5；三张全抵大远征 −60）。</summary>
        public float PactProsperityPerDay { get; set; }

        /// <summary>**政治盟**：结盟双方每块封地**每日忠诚增量**。现行 0；**联邦 +0.2**（对齐繁荣 +20 的比例）。</summary>
        public float PactLoyaltyPerDay { get; set; }

        /// <summary>**政治盟**：**签约即时**忠诚（一次性，非每日）。现行 0；**联邦 +2**。</summary>
        public float PactLoyaltySigningBonus { get; set; }

        /// <summary>
        /// **军事盟**：**每份**给双方**部队规模**上限的加成（比例；0.10 ＝ +10%）。现行 0；**联邦 0.10**。
        /// **政治盟取它的一半**（用户口径："给家族部队一些部队上限增强，也不用太多"）。
        ///
        /// ⚠️ **登记（兜底，不静默降级）**：原计划的"家族部队**栏位** +1"**未落地** —— 扫描
        /// `TaleWorlds.CampaignSystem.dll` 只见 `AddPartyLimitPerkEffects`／`GetPartyLimitForTier`／`WarPartyLimit`
        /// 等 perk 效果名与 `DefaultPartySizeLimitModel`，**没有**可 patch 的"家族部队数"模型
        /// （`DefaultClanPartyLimitModel` 不存在）⇒ 按事先登记的**兜底**改为"部队**规模**"（复用现成的
        /// `PartySizeLimitPatch` 技术路线），并在 CHANGELOG／实测清单留痕。
        /// </summary>
        public float PactMilitarySizeBonus { get; set; }

        /// <summary>**联邦**：派系凝聚力**每日额外衰减**（0 ＝ 无；**联邦 1.0** —— 用户："派系会更难维持"）。</summary>
        public float FactionCohesionDecayPerDay { get; set; }

        /// <summary>联邦专属：**未与任何人结盟**的家族支持度 ×0.5（孤家寡人说服不了谁）。</summary>
        public bool UnalignedHalved { get; set; }

        /// <summary>决议通过所需支持度（默认 12）。</summary>
        public float PassThreshold { get; set; } = 12f;

        /// <summary>提案代价乘子（一次性代价，见 ResolutionCost）。</summary>
        public float ProposalCostScale { get; set; } = 1f;

        /// <summary>
        /// **否决停战众议的影响力代价乘子**（**2026-09-30** · 用户口径「代价要看政体来决定」）。
        ///
        /// 语义：君主**否决"主和的众议"**时，其家族须付的影响力代价 ＝ 基准 × 本乘子。
        /// ⚠️ 与 `ProposalCostScale`（**提案**代价）**刻意分开**：那是"提一件事多贵"，这是"**压下一件事**多贵"，
        ///    两者在不同政体下的高低顺序并不一致（如共和提案不贵，**否决却最贵**——一人一票下压票＝违宪）。
        /// ⚠️ 中立值 1.0 ⇒ 未启用政体时行为与"无本机制"一致（§六）。
        /// </summary>
        public float PeaceVetoCostScale { get; set; } = 1f;

        /// <summary>
        /// **否决停战众议造成的离心乘子**（同上）：被压下的**主和派**各家族 不忠 += 基准 × 本乘子。
        /// ⚠️ **不再乘** `DisloyaltyScale`：后者是不忠的**日常累积**速率，同一件事不该被缩放两次。
        /// </summary>
        public float PeaceVetoDisloyaltyScale { get; set; } = 1f;

        // —— 不忠 / 叛国 ——

        /// <summary>不忠值累积速率乘子。</summary>
        public float DisloyaltyScale { get; set; } = 1f;

        /// <summary>叛国阈值修正（加到 MCM 阈值上）：负数更严酷，正数更宽容。</summary>
        public int TreasonThresholdDelta { get; set; }

        // —— 执行层 ——

        /// <summary>决议对 AI 军队加成的乘子（中央越弱越低，联邦最低）。</summary>
        public float ArmyBoostScale { get; set; } = 1f;

        /// <summary>宣战倾向修正（加到 StrategicCulture.WarAppetiteMultiplier）。</summary>
        public float WarAppetiteDelta { get; set; }

        /// <summary>议和倾向修正（加到议和加权分）。</summary>
        public float PeaceScoreDelta { get; set; }

        // —— 三角指数权重修正 ——

        /// <summary>本我 / 自我 / 超我 的权重修正（会重新归一化，见 RoundtableEngine）。</summary>
        public float IdBonus { get; set; }
        public float EgoBonus { get; set; }
        public float SuperBonus { get; set; }

        // —— 封地上限（2026-12-11 封地曲线）——

        /// <summary>
        /// **封地上限修正**（加到 `FiefLimitPolicy.SoftCap` 的政体项）。
        /// 默认 0 ＝ 中立（未启用政体 ⇒ 与加入本系统前一致）；**专制 +1**（集权、总督任命效率高）、
        /// **联邦 +1**（地方自治）；寡头/共和 0（三席制衡 / 元老院保守）。
        /// </summary>
        public int FiefCapBonus { get; set; }
    }

    /// <summary>
    /// 政体表与查询（单一数据源）。四类政体的修正值集中在此，任何地方都不得另写一份。
    /// </summary>
    public static class GovernmentTypes
    {
        public static readonly GovernmentProfile Autocracy = new GovernmentProfile
        {
            Type = GovernmentType.Autocracy, Name = "专制", NameEn = "Autocracy",
            Summary = "君主一言九鼎：提案者自持更高、门槛最低、代价最便宜；但封臣不满累积更快，叛国也更严酷。",
            SummaryEn = "The ruler's word is law: the proposer's own backing is higher, the bar is lowest and the cost cheapest; but vassal resentment builds faster and treason is punished harder.",
            ProposerSupport = 130f,
            InfluencePower = 0.8f,
            PactBonus = 1.10f, FactionBonus = 1.15f,
            PassThreshold = 8f,
            ProposalCostScale = 0.85f,
            FactionRecallThresholdScale = 1.5f,   // 专制：过 75% 才可罢免本派领袖（不容异心）
            // 君权：否决众议最便宜（一言九鼎），**但压不住不满**（离心最重，与本档 Summary 一致）
            PeaceVetoCostScale = 0.6f, PeaceVetoDisloyaltyScale = 1.5f,
            DisloyaltyScale = 1.15f, TreasonThresholdDelta = -1,
            ArmyBoostScale = 1.15f, WarAppetiteDelta = 0.15f, PeaceScoreDelta = 0f,
            EgoBonus = 0.05f,
            // ── 招牌层（**2026-10-04 政体大修 · 批二**）──
            // 独有机制：**皇室吸纳**（赐婚反向＋外娶，同一通道；只此一档）；数值层：`GraceClosureScale` 1.5
            // ⇒ 君恩 2%→3%/点、派系豁免门槛 2→1（用户口径："只做数值调整不做机制调整"）。
            RoyalIntakeEnabled = true, GraceClosureScale = 1.5f,
            AbdicationMode = 4,   // 批三（用户#8）：**专制也可被逼宫，但阈值全档最高**（不忠 ≥8 ＋ 关系 ≤−50 ＋ 派系 ≥2/3 三重闸）
            FiefCapBonus = 1,     // 2026-12-11 封地曲线：集权、总督任命效率高 ⇒ 多管 1 处
        };

        public static readonly GovernmentProfile Oligarchy = new GovernmentProfile
        {
            Type = GovernmentType.Oligarchy, Name = "寡头", NameEn = "Oligarchy",
            Summary = "军头与富商共治：大族影响力被放大、门槛偏高、提案更贵；惜战，愿意谈判。",
            SummaryEn = "Warlords and rich merchants share power: the influence of great clans is magnified, the bar is higher and proposals cost more; it is reluctant to fight and willing to negotiate.",
            ProposerSupport = 120f,
            InfluencePower = 1.4f,
            // ── 招牌层（**2026-10-04 政体大修 · 批二 · 寡头 = 三族共治**）──
            // 独有机制：望族三席主导议事（榜与可见性见 `ClanRankEngine`）；联姻侧**回基线**（不做门第特调）。
            ThreeClanRule = true,
            PactBonus = 1.25f, FactionBonus = 1.30f,
            PassThreshold = 16f,
            ProposalCostScale = 1.15f,
            FactionRecallThresholdScale = 1.2f,   // 寡头：过 60% 才可罢免（大族把持）
            // 大族共治：否决要先压服大族 ⇒ 代价偏高
            PeaceVetoCostScale = 1.2f, PeaceVetoDisloyaltyScale = 1.0f,
            DisloyaltyScale = 0.90f, TreasonThresholdDelta = 1,
            ArmyBoostScale = 1.05f, WarAppetiteDelta = -0.15f, PeaceScoreDelta = 150f,
            EgoBonus = 0.10f,
            // 批三（用户#1）：寡头逼宫**不看不满**（"皇室可以用皇恩来强行控制，反而没那个味了"），
            // 只看**实力碾压持续**：望族分 ≥ 皇室 ×1.5 且连续 30 天 ⇒ 自然触发。
            AbdicationMode = 1,
        };

        public static readonly GovernmentProfile Senate = new GovernmentProfile
        {
            Type = GovernmentType.Senate, Name = "共和", NameEn = "Republic",
            Summary = "贵族共和：近乎一人一票，任何家族都能提案；门槛最高、最保守，执行也最拖沓。",
            SummaryEn = "A republic of nobles: nearly one clan, one vote, and any clan may propose; the bar is highest, it is the most conservative, and it executes most sluggishly.",
            ProposerSupport = 100f,
            InfluencePower = 0.3f,
            PactBonus = 1.15f, FactionBonus = 1.20f,
            FactionRecallThresholdScale = 1.0f,   // 共和：基准（过半数说话）
            PassThreshold = 20f,
            // ── 招牌层（**2026-10-04 政体大修 · 批二 · 共和 = 派系表决**）──
            // 用户口径（原话）："共和政治最出名的问题……是拉帮结派的派系斗争" ⇒ 表决**收敛为派系票**；
            // 「立族更难（门槛↑）、但立出来更强（Tier 3 ＋ 多一名注入 NPC）」；派系更容易做大（入派 15）；
            // 皇室**无特权**（不在派系 ⇒ 只剩散户票；当派系领袖 ⇒ 该派票归它 —— 涌现，不加显式规则）。
            FactionVoteDecides = true,
            ClanFoundCostScale = 1.5f,   // 立族主家成本 ×1.5
            ClanFoundRateLimitDays = 10, // 限速 7 → 10
            MotionExpiryDays = 14,       // 动议时效 10 → 14
            FactionJoinRelation = 15,    // 入派门槛 25 → 15（"压到 15"）
            FactionBreakRelation = 10,   // 退派线同步下调（15 → 10）⇒ **保留 5 点滞回带**（入=出会每日抖动）
            NewClanTier = 3,             // 新族 2 → 3（"新家族要比其他家族更强"）
            InjectNpcCount = 4,          // 注入 NPC：4（2026-10-31 起所有政体都固定 4 ＝ 2 男 2 女）
            AbdicationMode = 2,          // 批三：表决（影响力加权过半，与 ReformBlockReason 同尺）
            ProposalCostScale = 1.0f,
            // 一人一票：压票＝违宪 ⇒ 代价**最高**；但元老院讲体面，离心反而不烈
            PeaceVetoCostScale = 2.0f, PeaceVetoDisloyaltyScale = 0.8f,
            DisloyaltyScale = 0.80f, TreasonThresholdDelta = 2,
            ArmyBoostScale = 0.95f, WarAppetiteDelta = -0.25f, PeaceScoreDelta = 100f,
            SuperBonus = 0.08f,
        };

        public static readonly GovernmentProfile Federation = new GovernmentProfile
        {
            Type = GovernmentType.Federation, Name = "联邦", NameEn = "Federation",
            Summary = "城邦联邦：私盟与派系决定票数，未结盟者几乎说不上话；成员高度自治，中央号令最弱。",
            SummaryEn = "A federation of city-states: private pacts and factions decide the votes, and the unaligned have almost no say; members are largely self-governing and the center's writ is weakest.",
            ProposerSupport = 110f,
            InfluencePower = 1.0f,
            PactBonus = 1.40f, FactionBonus = 1.50f,
            FactionRecallThresholdScale = 0.8f,   // 联邦：过 40% 即可罢免（成员自治，领袖是协调者）
            UnalignedHalved = true,
            PassThreshold = 14f,
            ProposalCostScale = 0.90f,
            // 中央最弱：否决几乎压不住 ⇒ 代价高、离心也重
            PeaceVetoCostScale = 1.5f, PeaceVetoDisloyaltyScale = 1.2f,
            // **2026-10-04 政体大修 · 批二（联邦）**：**离心更强**（用户："互相之间的信任有限……离心力比其他政体更高"）
            //   ⇒ `DisloyaltyScale` 0.70 → **0.875**（×1.25）、叛国阈值 +3 → **0**（收回宽容）。
            //   ⚠️ 登记：读数仍低于专制（1.15），"比其他政体更高"按"**比现状/基线更高**"落地。
            DisloyaltyScale = 0.875f, TreasonThresholdDelta = 0,
            ArmyBoostScale = 0.85f, WarAppetiteDelta = 0f, PeaceScoreDelta = 0f,
            IdBonus = 0.10f,
            FiefCapBonus = 1,   // 2026-12-11 封地曲线：地方自治 ⇒ 多管 1 处
            // ── **联邦独家：私盟网络**（用户："联邦的游玩风味应该着落在私盟上"）──────────────
            MaxPactsPerClan = 3, MaxPactsPerRulingClan = 4,   // 每家 2→3；皇室 4（"最大的私盟头子"）
            MaxPactsPerKind = 2,                              // 同类可签两份（基准为 1 ＝ 排他）
            PactArmyCostFactor = 0f,                          // 军事盟：拉军团影响力**清零**
            PactProsperityPerDay = 20f,                       // 经济盟：+20/日/封地（三张全抵大远征 −60）
            PactLoyaltyPerDay = 0.2f, PactLoyaltySigningBonus = 2f,   // 政治盟：忠诚（每日 +0.2／签约即 +2）
            PactMilitarySizeBonus = 0.10f,                    // 军事盟：部队规模 +10%/份（政治盟取半 ⇒ +5%）
            FactionCohesionDecayPerDay = 1f,                  // "派系会更难维持"
            // 批三（用户#2）：**联邦退位最容易** —— 不满家族 ≥ **1/4** 即启动罢免流程（各邦 1 票）；
            // 这就是用户留的"**皇室地位更易受冲击**"的落地。
            AbdicationMode = 3, AbdicationClanFraction = 0.25f,
        };

        /// <summary>未配置的王国：一切"不修正"，保证与加入本系统前完全一致。</summary>
        public static readonly GovernmentProfile Neutral = new GovernmentProfile
        {
            Type = GovernmentType.Autocracy, Name = "无（未启用）", NameEn = "None",
            Summary = "未启用政体系统：一切修正取中立值。",
            SummaryEn = "The government system is disabled: all modifiers stay neutral.",
        };

        public static readonly List<GovernmentProfile> All =
            new List<GovernmentProfile> { Autocracy, Oligarchy, Senate, Federation };

        /// <summary>政体分配的自愈留痕：**每个王国每次运行只记一次**（`Of` 调用点很密，不去重会刷屏）。</summary>
        private static readonly System.Collections.Generic.HashSet<string> GovernmentLookupWarned =
            new System.Collections.Generic.HashSet<string>();

        /// <summary>
        /// **开局初始政体**（按 **王国 StringId** 查表）。
        ///
        /// ⚠️ **本表只管"开局／从未改革"这一段**（2026-10-05 用户提点后写明，**别当成"全游戏的政体"**）：
        /// 君主在御前会议**改革**后的政体存 `KingdomState.Government`（可空枚举，**随存档持久化**）；
        /// 全 MOD **唯一入口** `RoundtableEngine.GetGovernment` 的解析顺序是
        /// **① 改革值 → ② 本表 → ③ MCM 总开关关 ⇒ 中性**（见 `RoundtableEngine.Government.cs`）。
        /// ⇒ 对**改革过**的王国，本表**不再参与**该国的任何政体判定；改归属只影响**开局与未改革的存档**。
        ///
        /// 为什么不用文化（Culture）判定：**帝国三家共用同一文化**，按文化无法区分
        /// 北帝国（共和）/ 南帝国（专制）/ 西帝国（寡头）——只能按王国。
        /// 键与 <c>StrategicCultureFactory</c> 的表保持一致，便于对照维护。
        /// 本表另由 `tests/…/GovernmentAssignmentTests.cs` **钉死**（九键→四档 ＋ 旧错键反证）——改表写错会直接测试红。
        ///
        /// ⚠️ **键必须是原版 Kingdom.StringId**（**2026-10-04 实测订正**）：三个帝国是
        /// **`empire`（北） / `empire_s`（南） / `empire_w`（西）**，**不是** `empire_north` 那一写法（两次写错）。
        /// 写错的后果是**静默**的：该王国取不到档案 ⇒ 一律回落"无（未启用）"，界面与日志都只显示"无"，
        /// 玩家只会以为"开关没开"（本轮实测：北/南/西帝国全程显示"无（未启用）"，而 MCM 开关是开着的）。
        /// 判据：原版家族 id 形如 `clan_empire_south_3`（日志实证）⇒ **去掉 `clan_` 与末段序号即 kingdomId**，
        /// 与六个王国键（`vlandia`／`aserai`／`sturgia`／`khuzait`／`battania`／`nord`）同一套写法。
        /// </summary>
        private static readonly Dictionary<string, GovernmentProfile> FixedTable =
            new Dictionary<string, GovernmentProfile>
            {
                // ══ 帝国三家：同一文化、三种政体（对照核心）══════════════════════════
                // ⚠️ **键＝原版 Kingdom.StringId，且以日志为准（2026-10-05 二次订正）**：
                //   真实 id 是 **`empire`（北）／`empire_s`（南）／`empire_w`（西）** ——
                //   **不是** `empire_north/south/west`，也不是 `northern_empire` 那一族
                //   （两次都写错过：第一次界面显示"无（未启用）"，第二次靠"统治家族前缀"兜底才生效，
                //   日志里打出了 `[政体·分配] …id=empire_s…` 才看清真值）。键坑见 `代码规范.md` §十三·D。
                // ⚠️ **归属（2026-10-04 用户口径 · 按"统治者出身"）**：
                //   · 南帝国：拉盖亚＝前任皇帝遗孀 ⇒ 天然独断 ⇒ **专制**；
                //   · 西帝国：加里俄斯军头起家 ⇒ 军队与贵族听他的 ⇒ **寡头**；
                //   · 北帝国：元老院议事 ⇒ **共和**。
                ["empire_s"] = Autocracy,    // 南帝国：遗孀摄政，君主一言九鼎
                ["empire"] = Senate,         // 北帝国：元老院议事
                ["empire_w"] = Oligarchy,    // 西帝国：军头世家，大族共治

                // ══ 六国：**2026-10-05 用户逐国裁决**（依据＝王国页＋统治者页原文）══════════
                // 巴旦尼亚：卡拉多格虽是"无血统的养子军官"、门第受疑，但**名义上仍是至高王、也还能指挥封臣**
                //   ⇒ **专制**（此前误按"部族联盟"挂联邦；用户原话："好歹也还是名义上的至高王"）。
                ["battania"] = Autocracy,
                // 库赛特：**其他部族容忍蒙楚格只是因为他够强**（兀儿浑以铁腕缔造汗国、死后团结烟消云散）
                //   ⇒ **寡头**（强者说了算：望族分碾压皇室 30 天 ⇒ 大族逼宫，正接"够强就能取而代之"）。
                ["khuzait"] = Oligarchy,
                // 斯特吉亚：朗瓦德"坚信王公有权在一切领域号令波耶"、**对封臣的控制不错** ⇒ **专制**（维持）。
                ["sturgia"] = Autocracy,
                // 瓦兰迪亚：德泰尔"一辈子都在控制寡头"（弱王仲裁、男爵伯爵坐大、宗族互斗、王权扩张屡屡受阻）
                //   ⇒ **寡头**（此前挂专制；用户原话："德泰尔自己一辈子都在控制寡头，这个没错"）。
                ["vlandia"] = Oligarchy,
                // 阿塞莱：**非常松散的散装国家**，温吉德与国内家族关系不算好 ⇒ **联邦**（各邦自治＋私盟织网）。
                ["aserai"] = Federation,
                // 诺德：雅尔们"不甘愿成为王国"、新王国纽带脆弱 ⇒ **联邦**（维持）。
                ["nord"] = Federation,
            };

        /// <summary>取某王国的政体档案；未配置的王国返回 <see cref="Neutral"/>。</summary>
        public static GovernmentProfile Of(string kingdomId)
            => !string.IsNullOrEmpty(kingdomId) && FixedTable.TryGetValue(kingdomId, out var p) ? p : Neutral;

        /// <summary>
        /// 取该王国的政体档案（**带自愈与留痕**）：
        /// ① 先按 kingdomId 查表；② 未命中则按**统治家族 id 前缀**再查一次
        /// （`clan_empire_south_1` ⇒ `empire_south`，与表键同一套写法）；
        /// ③ 仍未命中 ⇒ 返回"未启用"，但**一定会留痕**（每王国每次运行只记一次）——
        /// **不许再出现"开关是开的、界面却写未启用"这种查不出来的故障**（红线：不静默）。
        /// </summary>
        public static GovernmentProfile Of(Kingdom kingdom)
        {
            if (kingdom == null) return Neutral;

            var byId = Of(kingdom.StringId);
            if (byId != Neutral) return byId;

            var prefix = ClanKeyOf(kingdom.RulingClan?.StringId);
            if (!string.IsNullOrEmpty(prefix) && prefix != kingdom.StringId)
            {
                var byClan = Of(prefix);
                if (byClan != Neutral)
                {
                    WarnOnce(kingdom,
                        $"[政体·分配] {kingdom.Name}（id={kingdom.StringId}）不在固定表内 ⇒ 改按**统治家族前缀** {prefix} 命中「{byClan.Name}」"
                        + "（请把正确键回填 `GovernmentTypes.FixedTable`，否则每局都要靠这条兜底）");
                    return byClan;
                }
            }

            // **2026-10-17 用户口径**：**不在固定表的王国（含玩家新建国）⇒ 默认「联邦」**。
            // 原先返回 `Neutral`（"无（未启用）"）⇒ 玩家新建国一上来**没有政体**（议事页显示"现行政体为无"），
            // 与"必须有政体"的设计不符（用户实机截图）。⇒ 新建国默认联邦（"松散联合"最贴近新立之国）；
            // 玩家仍可在议事页改制到专制／寡头／共和（付影响力与第纳尔）。
            WarnOnce(kingdom,
                $"[政体·分配] ⚠️ {kingdom.Name}（id={kingdom.StringId}，家族前缀 {prefix ?? "无"}）**不在固定表内**"
                + " ⇒ 按**默认政体「联邦」**处理（新建国默认联邦；要别的政体请在议事页改制，或回填 `GovernmentTypes.FixedTable`）。");
            return Federation;
        }

        /// <summary>家族 id → 王国键：<c>clan_empire_south_3</c> ⇒ <c>empire_south</c>；不匹配前缀返回 null。</summary>
        private static string ClanKeyOf(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return null;
            const string prefix = "clan_";
            if (!clanId.StartsWith(prefix, StringComparison.Ordinal)) return null;
            var rest = clanId.Substring(prefix.Length);
            int cut = rest.LastIndexOf('_');
            return cut > 0 ? rest.Substring(0, cut) : rest;
        }

        /// <summary>同一王国每次运行只留一次痕（<c>Of</c> 是热路径，不去重会刷屏）。</summary>
        private static void WarnOnce(Kingdom kingdom, string message)
        {
            string key = kingdom?.StringId ?? "?";
            if (GovernmentLookupWarned.Add(key)) RoundtableDiagnostics.LogError(message);
        }

        /// <summary>按枚举取档案（改革界面用）。</summary>
        public static GovernmentProfile ByType(GovernmentType type)
        {
            foreach (var p in All) if (p.Type == type) return p;
            return Neutral;
        }
    }
}
