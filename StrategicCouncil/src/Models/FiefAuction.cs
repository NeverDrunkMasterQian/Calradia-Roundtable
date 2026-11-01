using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 家族派系（2026-09-09 新增）：若干家族因共同利益抱团成的政治集团。
    ///
    /// 与"两人私盟"的区别：派系有**领袖**与多个成员，是一个能在投票中集体背书、
    /// 在分封角逐中互相让位的集团——政治从此不只是家族之间的事。
    /// </summary>
    public class ClanFaction
    {
        /// <summary>派系领袖（派内影响力最高者）的家族 ID。</summary>
        [SaveableProperty(1)] public string LeaderClanId { get; set; }

        /// <summary>成员家族 ID（含领袖）。</summary>
        [SaveableProperty(2)] public List<string> MemberClanIds { get; set; } = new List<string>();

        /// <summary>结派的游戏内天数。</summary>
        [SaveableProperty(3)] public int StartDay { get; set; }

        /// <summary>君主训示（<see cref="FactionDirective"/> 的取值；0 = 无训示）。</summary>
        [SaveableProperty(4)] public int Directive { get; set; }

        /// <summary>训示下达的游戏内天数（用于判到期、算剩余天数）。</summary>
        [SaveableProperty(5)] public int DirectiveDay { get; set; }

        // ══ **三轴立场 ＋ 凝聚力**（**2026-09-27 派系立场体系** · 见 `docs/design/变更案-2026-09-27-派系立场体系.md`）══
        // 设计要点：派系不只是"关系俱乐部"，还要有**政治诉求**——三轴立场即该诉求的坐标；
        // 成员由"立场距离"聚拢（不再靠"和某个人关系好"），立场再**兑现**到决议 / 训示 / 角逐 / 协防 / 政体改革 / 立族。
        // ⚠️ 全部走 `SaveableProperty`：**老档读出即 0＝中庸**，不会凭空变成同立场集团（存档安全）。

        /// <summary>政治立场：**−1 集权 / 0 中庸 / +1 分权**（对应四政体的集权↔分权光谱）。</summary>
        [SaveableProperty(6)] public int StancePol { get; set; }

        /// <summary>军事立场：**−1 守成 / 0 中庸 / +1 主战**（六档动员 `建设…大远征` 是它的兑现落点）。</summary>
        [SaveableProperty(7)] public int StanceMil { get; set; }

        /// <summary>经济立场：**−1 功绩 / 0 中庸 / +1 出价**（"地该怎么分"的偏好；本 mod 无税制，不新造）。</summary>
        [SaveableProperty(8)] public int StanceEco { get; set; }

        /// <summary>**待裁决建议**（2026-10-03 成员建议流）：提出者家族 Id（空＝无）。</summary>
        [SaveableProperty(12)] public string PendingAdviceFromClanId { get; set; }

        /// <summary>建议内容（`FactionDirective` 的整数值）。</summary>
        [SaveableProperty(13)] public int PendingAdviceKind { get; set; }

        /// <summary>提出日（供过期清理/留痕）。</summary>
        [SaveableProperty(14)] public int PendingAdviceDay { get; set; }

        /// <summary>待裁决建议的**目标定居点 Id**（派系命令类建议用；空＝该建议无目标）。</summary>
        [SaveableProperty(15)] public string PendingAdviceTargetId { get; set; }

        /// <summary>
        /// **凝聚力 0~100**（纪律分级的唯一输入）：成员"投票与派系立场一致率"的平滑值。
        /// ≥70 该派可**强制纪律**、40~69 **半强制**、&lt;40 **自由**（见设计 §八）。
        /// </summary>
        [SaveableProperty(9)] public int Cohesion { get; set; }

        /// <summary>**从属度 0~100**：成员立场与派系立场的一致率（平滑），逐日喂给 <see cref="Cohesion"/>。</summary>
        [SaveableProperty(10)] public int Adherence { get; set; }

        /// <summary>
        /// **纪律方针 ＝ 凝聚力下限**（**2026-10-03 夜 · 用户六改**：派系控制页要能"进出派系纪律"）。
        /// 0 ＝ 各凭本心（不设下限）／40 ＝ 半强制（下限 `CohesionLoose`）／70 ＝ 强制（下限 `CohesionStrict`）。
        /// ⚠️ 玩家定的是**方针**而不是把 `Cohesion` 直接写死：该值是每日平滑量（`(旧×3＋从属度)/4`），
        ///    直接写值次日就被拉回去 ⇒ 只在下限处**托底**，"强制纪律"才维持得住。
        /// </summary>
        [SaveableProperty(11)] public int DisciplineFloor { get; set; }

        // ══ **派系主张异议**（**2026-10-04 · 变更案《国策与派系异议》#10** · 用户口径"三条全上"）══
        // 装的是"上次定位快照"与两个冷却日：异议过半时**被迫回退**要退回到哪儿、多久才能再动。

        /// <summary>上次定位快照（政治）：异议过半被迫回退时的目标值。</summary>
        [SaveableProperty(16)] public int PrevStancePol { get; set; }

        /// <summary>上次定位快照（军事）。</summary>
        [SaveableProperty(17)] public int PrevStanceMil { get; set; }

        /// <summary>上次定位快照（经济）。</summary>
        [SaveableProperty(18)] public int PrevStanceEco { get; set; }

        /// <summary>最近一次**定位调整**（或被迫回退）的游戏内天数：异议类动作的冷却锚点。</summary>
        [SaveableProperty(19)] public int LastReAlignDay { get; set; }

        /// <summary>最近一次**退派抗议**的游戏内天数（同一派 30 天至多一次）。</summary>
        [SaveableProperty(20)] public int LastProtestDay { get; set; }

        // ══ **异议罢免领袖**（**2026-10-04** · 用户口径："人头过半即可罢免；被罢免者 90 天后可再当选"）══

        /// <summary>最近一次**罢免领袖**的游戏内天数（同一派两次罢免的最短间隔＝`FactionRecallCooldownDays`）。</summary>
        [SaveableProperty(21)] public int LastRecallDay { get; set; }

        /// <summary>**被罢免者**的家族 Id（空＝无）：他在这段时间内**不参与重选**。</summary>
        [SaveableProperty(22)] public string DeposedLeaderClanId { get; set; }

        /// <summary>被罢免的当天（重选冷却起点，`FactionRecallReElectionCooldownDays` 天）。</summary>
        [SaveableProperty(23)] public int DeposedDay { get; set; }

        /// <summary>
        /// **上一次派系合并日**（**2026-11-01**）：同一派两次合并的最短间隔 `FactionMergeCooldownDays`(90) 天。
        /// 号段 **24** 只追加；旧档默认 0（第 90 天后才允许合并，天然避免开局立刻合并）。
        /// </summary>
        [SaveableProperty(24)] public int LastMergeDay { get; set; }
    }

    /// <summary>
    /// 君主对派系的训示（2026-09-13 新增）。
    ///
    /// 君主自己不结党（见 <c>RoundtableEngine.PlayerFactionActionBlockReason</c>），
    /// 但**可以过问**朝中已有的派系——这才是君主该有的体面：
    /// 他不必下场结党，却能在朝堂上给派系老大递句话。
    ///
    /// 递的话是「建议」不是「命令」，故首领可以不听（见 DirectiveObeyRelation）。
    /// </summary>
    public enum FactionDirective
    {
        /// <summary>无训示：派系按自己的性子行事。</summary>
        None = 0,

        /// <summary>主动出击：催其寻敌求战，多拉些军团打一打。</summary>
        Aggressive = 1,

        /// <summary>固守本土：令其把部队收回自家封地，先守好门户。</summary>
        Defensive = 2,
    }

    /// <summary>
    /// 家族之间的私盟记录（2026-09-09 新增）：谁与谁结盟、何时到期。
    /// 由私人行为的 PrivatePact 产生，供投票背书与角逐让位使用。
    /// </summary>
    /// <summary>
    /// **三类私盟**（2026-10-03 用户拍板）：军事/经济/政治**分开、不混为一谈**；**每家同时只能保有 1 份**；可解除但留污点。
    /// </summary>
    public static class PactKinds
    {
        public const int Military  = 0;   // 军事协定：协防优先 + 军团影响力 ×0.5
        public const int Economic  = 1;   // 经济协定：角逐桌下让位（免费）
        public const int Political = 2;   // 政治协定：提案支持度加成
    }


    public class ClanPactRecord
    {
        /// <summary>
        /// 私盟类别（2026-10-03 三类私盟）：0＝军事／1＝经济／2＝政治；旧档无此字段 ⇒ 默认 0＝军事。
        /// ⚠️ **2026-10-06 全量审核 P0-1**：本字段原先**裸放、无 `[SaveableProperty]`** ⇒
        /// **根本不进存档**，于是"三类私盟"一读档全部回落为军事（注释里写的"旧档默认军事"反而成了常态）。
        /// 现有编号 1~4，故按"只增不改号"取 **5**。
        /// </summary>
        [SaveableProperty(5)] public int Kind { get; set; } = PactKinds.Military;
        [SaveableProperty(1)] public string ClanAId { get; set; }
        [SaveableProperty(2)] public string ClanBId { get; set; }

        /// <summary>结盟的游戏内天数。</summary>
        [SaveableProperty(3)] public int StartDay { get; set; }

        /// <summary>盟约有效天数（过期后自动失效，避免陈旧盟约永久生效）。</summary>
        [SaveableProperty(4)] public int DurationDays { get; set; } = 60;

        /// <summary>
        /// **关系转负的起始日**（**2026-10-06 全量审核 P2-8**：把案二 §六"关系 &lt; 0 且**持续** ≥30 天"
        /// 从"近似"改成真实现）。0 ＝ 当前不为负（或尚未观察）。
        /// 维护点：`TryBreakPacts` 每日检视时更新（`rel &lt; 0` 且为 0 ⇒ 记今天；`rel ≥ 0` ⇒ 归零）；
        /// 判据见 `PactTaint.ShouldAiBreak(age, rel, debt, negativeDays)`。老档读出 0 ⇒ 当日起算（当天不会撕约）。
        /// </summary>
        [SaveableProperty(6)] public int NegativeSinceDay { get; set; }
    }

    /// <summary>
    /// 分封角逐中的一个竞争者（2026-09-09 新增）。
    ///
    /// 存在理由：**利益是要争取的**——一座城玩家想要，其他封臣同样想要。
    /// 于是角逐不止一人，竞争者之间会有收买与让位（利益交换），
    /// 最后由君主在剩下的人里定夺。只留"单个申领者"是不真实的。
    /// </summary>
    public class FiefContestant
    {
        public string ClanId { get; set; }

        /// <summary>竞争力 = 家族影响力 + 战功第一加成（越大越有希望拿到）。</summary>
        public float Weight { get; set; }

        /// <summary>是否已退出（被收买，或主动让位）。</summary>
        public bool Withdrawn { get; set; }

        /// <summary>退出原因，供角逐会议界面与日志展示——得让人知道城是怎么易主的。</summary>
        public string WithdrawReason { get; set; }

        /// <summary>可被收买的"心理价位"；荣誉型不吃这套，记为 0 表示不可收买。</summary>
        public int BuyoutPrice { get; set; }

        // ── 变更案 v1.4.0（密封出价 · 桌下交易）────────────────────────────────
        // 以下字段随 FiefAuctionState 一起**不进存档**（见 FiefAuctionState 类注释）。

        /// <summary>本家的密封出价（家族资金 × 10%）。各写各的，不再互相覆盖。</summary>
        public int BidAmount { get; set; }

        /// <summary>该出价是否动用了军功贷款（仅用于展示与日志）。</summary>
        public bool BidFromLoan { get; set; }

        // ⚠️ **2026-10-06 字段闭合批（删项）**：`YieldOffer`（"别人为我开出的最高让位费"）只有一处写入
        //   （`FiefAuctionEngine.Backroom.cs` 收买让位），**全仓零读取**；界面用的是引擎方法
        //   `PlayerYieldOfferV2(auction)` 现算 ⇒ 字段是历史遗留，删除（写入点同批移除）。
    }

    /// <summary>
    /// 分封角逐的阶段（变更案 v1.4.0）。
    ///
    /// **刻意不作为存档字段**：其取值完全由"距 AuctionStartDay 的天数 + GrantMode"推出
    /// （见 <c>FiefAuctionEngine.PhaseOf</c>），是**派生值**——
    /// 与 FiefAuctionState 不进存档的取舍一脉相承，也顺带消灭了"阶段没推进"这类卡死 bug。
    ///
    /// 只有**拍卖**分支会走完整六段；免费分封 / 君主留下两条路径在 Propose 定完即分流。
    /// </summary>
    public enum FiefAuctionPhase
    {
        /// <summary>已排期，未到分封圆桌日。</summary>
        Scheduled = 0,

        /// <summary>分封圆桌：君主定处置方式（免费 / 拍卖 / 留下）。</summary>
        Propose = 1,

        /// <summary>密封出价（一轮）：各家各写各的，互不覆盖。</summary>
        Bidding = 2,

        /// <summary>公开出价：把各家报价摊开（写日志、可展示）。</summary>
        Reveal = 3,

        /// <summary>桌下交易：双向收买 + 私盟让位 + 提价。</summary>
        Backroom = 4,

        /// <summary>呈递方案：把剩余角逐者与得分摆给君主。</summary>
        Present = 5,

        /// <summary>君主决断：定得主、付款、关系奖惩、充数判定。</summary>
        Decide = 6,
    }

    /// <summary>
    /// 分封处置方式（用户 2026-09-08 重构，取代原先"一律竞标"）：
    /// 城池攻下后**先硬性归国王**，再由国王（或玩家君主）决定如何处置。
    /// </summary>
    public enum FiefGrantMode
    {
        /// <summary>尚未决定：等 AuctionStartDay 到来时触发国王决策。</summary>
        Undecided = 0,
        /// <summary>免费分封：无偿指定给某家族（慷慨/荣誉型君主，论功行赏）。</summary>
        FreeGrant = 1,
        /// <summary>拍卖：由封臣以第纳尔竞标、价高者得（贪婪型君主）。</summary>
        Auction = 2,
        /// <summary>君主留下：不二次分配，城池归统治家族。</summary>
        KeepByRuler = 3,
    }

    /// <summary>
    /// 分封竞标状态（变更案 §2.1，2026-09-08 重构）：
    /// 攻下城池后先归国王，第 3 天召开分封圆桌决定处置方式——
    /// 免费分封（论功行赏）/ 拍卖（价高者得）/ 君主留下（等封臣申请）。
    ///
    /// 按变更案 §7.1 刻意**不进存档**：它描述的是"正在进行中的一件事"，且一旦落盘就要连带
    /// Dictionary&lt;string, FiefAuctionState&gt; 这类容器，又是一个可能漏注册、进而致读档死循环的雷区。
    /// 读档后未结算的竞标会丢失，属已知取舍——相比"读档卡死"，宁可丢一次竞标。
    /// </summary>
    public class FiefAuctionState
    {
        // ══ **本类只存"历史事实"，不存"阶段"**（**2026-10-07 批 1c 审阅结论**）═════════════════════
        // 起因：批 1c 曾把本类登记为"10 个 bool 待阶段化"的大改（据称波及 15 个文件）。
        // 实际审阅（2026-10-07）发现：**目标形态早已达成**，两类数据本就分得清清楚楚 ——
        //
        //   ① **阶段**（现在处于哪一步）＝ **派生值，不入本类**：由 `FiefAuctionEngine.Auction.PhaseOf()`
        //      按"距锚点日的天数 ＋ `GrantMode`"现算（枚举 `FiefAuctionPhase`：Scheduled / Propose /
        //      Bidding / Reveal / Backroom / Present / Decide）。**为什么不存**：本状态**刻意不进存档**
        //      （变更案 §7.1），而阶段又能完全从日数与处置方式推出 ⇒ 存下来只会多一个
        //      **可能与天数不同步、进而卡死**的字段。**要阶段就调 `PhaseOf`，别加字段。**
        //
        //   ② **一次性动作位**（下面这些 bool）＝ **必须存储的历史事实**："这件事**发生过**没有"
        //      （防每日重刷／防重复触发：`RevealLogged` 的注释就写着"只写一遍，避免每日重刷"）。
        //      它们与"阶段"**正交**——同一阶段里可能"已做过/未做过"，故**不能**用阶段枚举替代。
        //      判别口诀：**"现在在哪一步" ⇒ 派生；"这一步做过没有" ⇒ 存。**
        //
        // ⇒ 结论：本批**不改结构**（只补这段口径，防后来者重走一遍误判）。
        // ⚠️ 若日后真要动：先问"我加的是①还是②" —— 属于①就是冗余字段，属于②才该落字段。
        public string SettlementId { get; set; }
        public string SettlementName { get; set; }

        /// <summary>城池评估价（年收入 × 3）。</summary>
        public int BasePrice { get; set; }

        public int CurrentBid { get; set; }
        public string CurrentBidderClanId { get; set; }

        /// <summary>竞标开始日（游戏内天数）；未到即"已排期但未开始"。</summary>
        public int AuctionStartDay { get; set; }

        /// <summary>竞标结束日（开始后 3 天）。</summary>
        public int AuctionEndDay { get; set; }

        // ⚠️ **2026-10-06 字段闭合批（删项）**：`BidHistory`（旧出价流水）只写不读 ——
        // 密封出价口径（v1.4.0）落地后真源是 `Contestants[].BidAmount`；连同元素类 `FiefBidEntry` 一并删除。

        /// <summary>攻城战功第一名的家族（享有优先权）。</summary>
        public string TopContributorClanId { get; set; }

        /// <summary>战功前 5 名。</summary>
        public List<string> TopContributors { get; set; } = new List<string>();

        /// <summary>本次分封的处置方式（未定 / 免费分封 / 拍卖 / 君主留下）。</summary>
        public FiefGrantMode GrantMode { get; set; } = FiefGrantMode.Undecided;

        /// <summary>国王（或玩家君主）是否已就处置方式拍板——避免每日重复决策。</summary>
        public bool GrantDecided { get; set; }

        /// <summary>君主选择"自己留下"后，封臣申领是否已处理过一次（避免每日重复驳回刷不忠）。</summary>
        public bool RequestHandled { get; set; }

        /// <summary>君主拍板的游戏内天数：用于计算"留下"之后要过多久才接受封臣申领。</summary>
        public int GrantDecidedDay { get; set; }

        /// <summary>是否已问过玩家（封臣）要不要申领——避免同一座城反复弹窗打扰。</summary>
        public bool PlayerRequestAsked { get; set; }

        /// <summary>角逐者名单（一座城往往多人想要）。</summary>
        public List<FiefContestant> Contestants { get; set; } = new List<FiefContestant>();

        /// <summary>角逐是否已展开（收集竞争者 + 利益交换）。</summary>
        public bool ContestStarted { get; set; }

        /// <summary>是否已结算——防止每日 tick 重复结算。</summary>
        public bool Finalized { get; set; }

        /// <summary>是否已向玩家弹过出价界面——避免同一场竞标反复弹窗。</summary>
        public bool PlayerNotified { get; set; }

        // ── 变更案 v1.4.0：六段状态机的一次性动作守卫 ──────────────────────────
        // 阶段本身是**派生值**（见 FiefAuctionEngine.PhaseOf），不落盘；
        // 下面这些标志只负责"某个阶段的一次性动作是否已做过"，同样**不进存档**。

        /// <summary>密封出价是否已收集完毕（Bidding → Reveal 的门）。</summary>
        public bool BiddingDone { get; set; }

        /// <summary>出价是否已公开写日志（避免每日重写 Reveal 日志）。</summary>
        public bool RevealLogged { get; set; }

        // **2026-10-06 字段闭合批（删项）**：`ProposalBuilt`（"呈递方案是否已生成"）**连写入点都没有** ——
        // 全仓仅有声明本身（`search_content` 实证）⇒ 删除。Present 阶段的"只算一次"实际由
        // `PhaseOf` 派生阶段 ＋ `BackroomDone`/`Finalized` 等既有守卫表达。

        /// <summary>
        /// 桌下交易是否已收口（Backroom 的一次性动作守卫）。
        ///
        /// 与 `BiddingDone` 分开记：这一段既可能由每日 tick 直接跑完（玩家没参拍），
        /// 也可能先把角逐会议弹给玩家、等其回调再跑（见 `FiefAuctionEngine.ResolveBackroomV2`），
        /// 两条路径都必须**恰好收口一次**。
        /// </summary>
        public bool BackroomDone { get; set; }
    }

    // **2026-10-06 字段闭合批（删项）**：`FiefBidEntry`（一次出价记录）随 `FiefAuctionState.BidHistory` 一并删除 ——
    // 密封出价口径落地后，出价明细的唯一真源是 `FiefContestant.BidAmount`，这份平行副本没有任何读者。

    /// <summary>
    /// 军功贷款记录（变更案 §2.1）：战功前三但财力不足的家族可贷款参与竞标。
    /// 按季检查还款，逾期未还会加重不忠。
    /// </summary>
    public class FiefLoanRecord
    {
        public string ClanId { get; set; }
        public string SettlementId { get; set; }

        /// <summary>贷款总额。</summary>
        public int LoanAmount { get; set; }

        /// <summary>已还金额。</summary>
        public int RepaidAmount { get; set; }

        public int StartDay { get; set; }

        /// <summary>还款期限（天）。</summary>
        public int TermDays { get; set; }

        /// <summary>年利率。</summary>
        public float InterestRate { get; set; }

        // **2026-10-06 字段闭合批（删项）**：`Remaining => LoanAmount - RepaidAmount` 全仓零读取
        // （`RoundtableSaveState` 的镜像类也刻意不带它）⇒ 删除；要用时现算（`LoanAmount - RepaidAmount`），
        // 避免"派生属性被当成真源"。
    }
}
