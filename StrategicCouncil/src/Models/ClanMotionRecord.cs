using System.Collections.Generic;
using TaleWorlds.SaveSystem;

namespace CalradiaRoundtable.Models
{
    /// <summary>
    /// 「待批立族动议」扁平 DTO（2026-09-21 · P3a · 变更案《两级会议体系》§3.5 / §五）。
    ///
    /// 它承载**两级链的中间态**：
    ///   ① **家族会议**（家事）产出动议 —— 只记"**谁提的 / 要带走哪些人**"；
    ///   ② **御前会议**（国事）审批 —— 批准（并**由审批方指定封地**）或否决。
    ///
    /// **封地为什么分两处记**（§3.5 · **双轨制 2026-09-21 订正**）：
    ///   · <see cref="OfferedSettlementId"/> = **家主"提议"拆出的自家封地**（地轨的载体）——
    ///     它在**提议那一刻**就定了，属家族会议的内容；
    ///   · <see cref="GrantedSettlementId"/> = **审批方最终指定**给新家族的那块地——可能就等于
    ///     提议的那块（君主**准其拆**），也可能是**君主从自己封地里另挑**的（君主**不准拆** ⇒ 转钱轨）。
    ///
    /// ⚠️ **旧版把两者混成一处**（只有 `GrantedSettlementId`）⇒ 玩家为君主时，"家主想拿自家哪块地出来"
    /// 这条信息在两级之间**直接丢失**，君主界面上只剩"从朕的封地里选"一条路——即用户 2026-09-21
    /// 指出的那个断点。**两处必须分开**，否则双轨走不通。
    ///
    /// **双轨 = 主家代价二选一**：出地（<see cref="CostPaidInGold"/> = false，用 `OfferedSettlementId`）
    /// 或出钱（= true，付 `ClanFoundationEngine.SourceSupportGold`，封地由君主划）。
    ///
    /// **为什么必须扁平**（红线 · `RoundtableSaveDefiner` 头注释里那次的教训）：
    /// 成员只允许 `string` / `int`。挂 `Hero` / `Clan` 这类游戏对象进存档，读档时会绑定到
    /// **已失效的引用**；且容器定义稍缺就陷入**反序列化死循环（非异常，try-catch 拦不住）**。
    /// </summary>
    public class ClanMotionRecord
    {
        /// <summary>动议标识（`来源家族 StringId + 提案日 + 序号`；日志与界面共用同一份）。</summary>
        [SaveableProperty(1)] public string Id { get; set; } = "";

        /// <summary>**提出**动议的家族 StringId（玩家家族，或 AI 分家的**源**家族）。</summary>
        [SaveableProperty(2)] public string SourceClanId { get; set; } = "";

        /// <summary>提议者（玩家族长 / AI 家族领袖）的 Hero StringId。</summary>
        [SaveableProperty(3)] public string ProposerHeroId { get; set; } = "";

        /// <summary>
        /// **要迁入新家族**的成员 Hero StringId 列表。
        /// A 路径（AI 分家）= 一对夫妻及其同族子女；B 路径（玩家提议）= 玩家**指定**的同伴及其同族配偶子女。
        /// </summary>
        [SaveableProperty(4)] public List<string> MemberIds { get; set; } = new List<string>();

        /// <summary>提案日（`CampaignTime.Now.ToDays`，绝对纪元天）——界面据此标注"第 N 天提出"（§八 风险 4）。</summary>
        [SaveableProperty(5)] public int ProposedDay { get; set; }

        /// <summary>状态，取值见 <see cref="ClanMotionStatus"/>。**用 int 落盘**（扁平 DTO 不存枚举）。</summary>
        [SaveableProperty(6)] public int Status { get; set; } = ClanMotionStatus.Pending;

        /// <summary>裁决日（批准 / 否决那天）；0 = 尚未裁决。</summary>
        [SaveableProperty(7)] public int DecidedDay { get; set; }

        /// <summary>批准时**由审批方指定**的封地 StringId（未批准时为空串）。</summary>
        [SaveableProperty(8)] public string GrantedSettlementId { get; set; } = "";

        /// <summary>
        /// **家主提议拆出的自家封地** StringId（**双轨制 · 2026-09-21 新增**）——地轨的载体。
        ///
        /// 非空 ⇒ 家主愿意**从自家封地中拆这一块**给新家族（主家出地 ⇒ **不出钱**）；
        /// 空串 ⇒ 主家**封地不够**（拿不出一块）或家主意在钱轨 ⇒ 下退到"主家出钱、君主划地"。
        ///
        /// ⚠️ 这只是**家主的提议**，不是最终结果：审批方可以**否决拆分**（⇒ <see cref="CostPaidInGold"/> 转 true）。
        /// ⚠️ 执行前须**再校验该地仍属来源家族**（其间可能易主）——见 `ClanFoundationEngine.Found` ⓪。
        /// </summary>
        [SaveableProperty(9)] public string OfferedSettlementId { get; set; } = "";

        /// <summary>
        /// **审批定下的代价方式**（**双轨制 · 2026-09-21 新增**）：true = 主家**出钱**（封地由君主划）；
        /// false = 主家**出地**（即 <see cref="OfferedSettlementId"/> 那块）。
        ///
        /// ⚠️ 用 bool 落盘而**不是**从"地属于谁"反推：主家**就是君主家族**时（ruling clan 分家），
        /// 两边同源、判不出走的是哪条轨，会把钱轨误判成地轨而**漏收立族钱**。
        /// </summary>
        [SaveableProperty(10)] public bool CostPaidInGold { get; set; }

        /// <summary>是否仍待审——界面与判据共用，避免各处再写一遍 `Status == Pending`。</summary>
        public bool IsPending => Status == ClanMotionStatus.Pending;

        /// <summary>提案方是不是玩家自己的家族（界面据此区分"我提的"与"AI 提的"，供君主感知，§6.3 末条）。</summary>
        public bool IsFromPlayerClan =>
            !string.IsNullOrEmpty(SourceClanId)
            && SourceClanId == TaleWorlds.CampaignSystem.Clan.PlayerClan?.StringId;
    }

    /// <summary>
    /// 动议状态（**用 int 落盘**，见 <see cref="ClanMotionRecord"/> 头注释：扁平 DTO 不存枚举）。
    /// 编号**只追加、不改既有值**（改了会让旧档里的数字变成另一个状态）。
    /// </summary>
    public static class ClanMotionStatus
    {
        /// <summary>等待御前会议审批。</summary>
        public const int Pending = 0;

        /// <summary>已批准（P3a 到此为止，**真正建族由 P3b 的 `Found()` 执行**）。</summary>
        public const int Approved = 1;

        /// <summary>已否决 —— 动议作废，家族会议**可再次提出**（§3.5，不设冷却）。</summary>
        public const int Rejected = 2;

        /// <summary>
        /// **过期作废**（2026-09-25 订正 · 只追加，不改既有值）——超时无人裁决，或
        /// **历史积压一次性清理**（见 `ClanMotionRegistry.PurgeBacklog`）时落入此态。
        ///
        /// ⚠️ 与 <see cref="Rejected"/> **必须分开**：那一条的语义是"**君主不准**"，
        /// 这一条的语义是"**没人来得及裁 / 存量作废**"。混成一个值，日志与事后追溯就分不清
        /// "被否决"与"掉在缝里"——而这两者的责任方完全不同。
        /// </summary>
        public const int Expired = 3;
    }
}
