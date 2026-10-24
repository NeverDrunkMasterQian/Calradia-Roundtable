using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 立族动议的**内存仓库**（2026-09-21 · P3a）。
    ///
    /// **为什么单独一个类**：变更案把"动议产出与查询"写在 <see cref="ClanMeetingEngine"/> 名下，
    /// 但那个类的红线是"**纯逻辑、禁持状态**"。持状态与纯逻辑混在一起，会让"这个函数有没有副作用"
    /// 变得无法一眼判断——故把**唯一的那份状态**单独放这里，让引擎类保持无状态。
    /// （落位属"文档未指定、按现有架构合理归位"，与 `RoundtableEngine` / `StateManager` 同为状态持有者。）
    ///
    /// **生命周期与存档**（《两级体系》§五）：
    ///   · 本仓库是**运行期**的单一副本，随存档经 `RoundtableBehavior.SyncData` 的
    ///     `calradia_roundtable_clanmotion_v1` 往返（读写出口只有 <see cref="Snapshot"/> / <see cref="ApplySnapshot"/>）；
    ///   · ⚠️ **待批动议不必跨存档长存**：家族会议的决定在**下一次御前会议**就该被处理；
    ///     但存档时若仍有未批动议**照常落盘**，免得"存读档丢动议"被当成 bug（§五末条）。
    /// </summary>
    public static class ClanMotionRegistry
    {
        /// <summary>全部动议（含已裁决的历史记录——界面只筛待批，历史留作事后追溯）。</summary>
        private static readonly List<ClanMotionRecord> Motions = new List<ClanMotionRecord>();

        /// <summary>同一天内多次产出时的自增序号，保证 <see cref="ClanMotionRecord.Id"/> 唯一。</summary>
        private static int _seq;

        /// <summary>全部动议（只读视图，供界面与日志遍历）。</summary>
        public static IReadOnlyList<ClanMotionRecord> All => Motions;

        /// <summary>
        /// **某王国的待批动议**——御前会议「待批动议」项与审批界面的唯一取数口。
        ///
        /// 口径：动议挂在**来源家族当前的王国**下。故玩家（封臣）提的动议会出现在本国君主的御前会议上，
        /// AI 家族提的动议也出现在其所属王国的御前会议上 ⇒ **玩家是君主时能感知 AI 动议**（§6.3 末条的验收点）。
        /// ⚠️ 若来源家族**已不在任何王国**（玩家未入国、或该国已亡），动议照旧留存但**无处可批**——
        /// 这是有意的：它仍能在家族会议里被重新议论，不该被静默丢弃。
        /// </summary>
        public static List<ClanMotionRecord> PendingFor(Kingdom kingdom)
        {
            var list = new List<ClanMotionRecord>();
            if (kingdom == null) return list;

            foreach (var m in Motions)
            {
                if (m == null || !m.IsPending) continue;
                var c = ResolveClan(m.SourceClanId);
                if (c != null && c.Kingdom == kingdom) list.Add(m);
            }
            return list;
        }

        /// <summary>是否该王国**一条待批动议都没有**（御前会议据此决定不显示 `motion` 项，§八 风险 3）。</summary>
        public static bool HasPending(Kingdom kingdom) => PendingFor(kingdom).Count > 0;

        /// <summary>
        /// **某家族是否已有一条待批的立族动议**（**2026-10-25 用户口径**：每个家族只允许一次立族）。
        ///
        /// 用途：提议侧不再为**已经有一条在路上的**家族重复产出动议——否则两条同源动议会在
        /// 落地时互相掏空（2026-10-02 实机事故的成因），且第二条在执行时必然撞上限、白占一次裁决名额。
        /// ⚠️ 只算 `Pending`：被否决 / 超时作废的动议**不占名额**（族中可重新议论，§3.5 不设冷却）。
        /// </summary>
        public static bool HasPendingFrom(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return false;
            foreach (var m in Motions)
                if (m != null && m.IsPending && m.SourceClanId == clanId) return true;
            return false;
        }

        /// <summary>按 id 取动议（界面回传的标识 → 记录）。</summary>
        public static ClanMotionRecord Find(string motionId)
        {
            if (string.IsNullOrEmpty(motionId)) return null;
            foreach (var m in Motions)
                if (m != null && m.Id == motionId) return m;
            return null;
        }

        /// <summary>
        /// **产出一条动议**（家族会议 · 族长决断的出口）。
        ///
        /// ⚠️ 这里**不建族、不改任何游戏对象**（红线 8「只加权不代行」）——动议只是"议题上路"，
        /// 真正建族由 P3b 的 `ClanFoundationEngine.Found()` 在**御前会议批准之后**执行。
        /// </summary>
        /// <param name="source">提出动议的家族（玩家家族 / AI 源家族）。</param>
        /// <param name="proposer">提议者（族长 / AI 领袖）。</param>
        /// <param name="members">已定好的**随迁成员**（取人逻辑见 <see cref="ClanFoundationEngine.BuildMigrateSet"/>）。</param>
        /// <param name="day">提案日（绝对纪元天）。</param>
        /// <param name="offeredSettlementId">
        /// **家主提议拆出的自家封地** StringId（**双轨制 · 2026-09-21**）——空串 = 不带地（⇒ 钱轨）。
        /// ⚠️ 由家族会议（或 AI 提议逻辑）**在提议那一刻**定下，审批方可以否决（见 <see cref="Decide"/>）。
        /// </param>
        /// <summary>Id 是否已被占用（**2026-10-06 审核 · 登记项 1**：`_seq` 不随档 ⇒ 靠"生成即去重"保唯一）。</summary>
        private static bool IdTaken(string id)
        {
            for (int i = 0; i < Motions.Count; i++)
                if (Motions[i] != null && Motions[i].Id == id) return true;
            return false;
        }

        public static ClanMotionRecord Create(
            Clan source, Hero proposer, List<Hero> members, int day, string offeredSettlementId = "")
        {
            if (source == null || members == null || members.Count == 0) return null;

            // **2026-10-06 全量审核（登记项 1）**：`_seq` 是内存态、**不随档** ⇒ 读档后同日再提动议**可能撞 Id**
            // （`Find` 取首个 ⇒ 会牵出错对象）。旧实现只靠 `++_seq`。现在**撞了就继续自增** ⇒
            // Id 唯一由"唯一出口 ＋ 生成即去重"保证，**不需要新增存档字段**（号段不动）。
            string id;
            do { id = $"{source.StringId}_{day}_{++_seq}"; } while (IdTaken(id));

            var rec = new ClanMotionRecord
            {
                Id = id,
                SourceClanId = source.StringId ?? "",
                ProposerHeroId = proposer?.StringId ?? "",
                ProposedDay = day,
                Status = ClanMotionStatus.Pending,
                OfferedSettlementId = offeredSettlementId ?? "",
                // 提议时的**默认代价方式**：带了地就是地轨，没带地就是钱轨（审批方可改，见 Decide）
                CostPaidInGold = string.IsNullOrEmpty(offeredSettlementId),
            };
            foreach (var h in members)
                if (h?.StringId != null) rec.MemberIds.Add(h.StringId);

            if (rec.MemberIds.Count == 0) return null;

            Motions.Add(rec);
            return rec;
        }

        /// <summary>
        /// **裁决一条动议**（御前会议 · 君主批准 / 否决）。
        /// ⚠️ 与 <see cref="Create"/> 同样**不建族**——`approved` 只把状态推到"已批准待执行"，
        /// P3b 接入后由此处（或紧随其后）触发 `Found()`。
        /// </summary>
        /// <param name="motion">目标动议。</param>
        /// <param name="approved">true = 批准；false = 否决（作废，家族会议可再提，不设冷却）。</param>
        /// <param name="settlementId">批准时**由审批方指定**的封地 StringId（否决时忽略）。</param>
        /// <param name="day">裁决日。</param>
        /// <param name="costPaidInGold">
        /// **审批定下的代价方式**（**双轨制 · 2026-09-21**）：true = 主家出钱（封地由君主划）；
        /// false = 主家出地（即动议里的 `OfferedSettlementId`）。否决时该值无意义。
        /// </param>
        public static void Decide(
            ClanMotionRecord motion, bool approved, string settlementId, int day, bool costPaidInGold = false)
        {
            if (motion == null || !motion.IsPending) return;

            motion.Status = approved ? ClanMotionStatus.Approved : ClanMotionStatus.Rejected;
            motion.DecidedDay = day;
            motion.GrantedSettlementId = approved ? (settlementId ?? "") : "";
            motion.CostPaidInGold = approved && costPaidInGold;
        }

        /// <summary>
        /// **标记过期作废**（2026-09-25 订正）——动议提出后超过时效仍无人裁决。
        ///
        /// ⚠️ 与 <see cref="Decide"/>（否决）**语义不同、必须分开记**：那一条是"**君主不准**"，
        /// 这一条是"**没人裁**"。写成一个值，日后追溯就分不清是该找君主还是该找流程。
        /// </summary>
        public static void Expire(ClanMotionRecord motion, int day)
        {
            if (motion == null || !motion.IsPending) return;
            motion.Status = ClanMotionStatus.Expired;
            motion.DecidedDay = day;
            motion.GrantedSettlementId = "";
            motion.CostPaidInGold = false;
        }

        /// <summary>
        /// **执行失败后回到"待批"**（2026-09-25 订正）——批文已下、但建族**没建成**
        /// （`Found` 中止或抛异常）。
        ///
        /// ⚠️ **为什么不留在"已批准"**：那会变成一条**谁都不会再看的死批文**——`PendingFor` 只筛待批，
        /// 于是君主与玩家都以为"批了却没动静"，且**永不重试**。
        /// 回到待批 ⇒ 下次会议**重试**，并**受时效约束**（超期仍会被作废），不会无限重试。
        /// </summary>
        public static void Revert(ClanMotionRecord motion)
        {
            if (motion == null) return;
            motion.Status = ClanMotionStatus.Pending;
            motion.DecidedDay = 0;
            motion.GrantedSettlementId = "";
            motion.CostPaidInGold = false;
        }

        /// <summary>
        /// **一次性积压清理**（2026-09-25 订正 · 老档迁移）——把**所有非终态动议**
        /// （`Pending` ＋ 已批准但**从未执行**）标为 <see cref="ClanMotionStatus.Expired"/>。
        ///
        /// ⚠️ **为什么必须做**：修复前 AI 侧"自批不执行"（`Found()` 全仓只有一个调用点），
        /// 动议只进不出、积到数百条（2026-09-25 实测 342 条）。存量若不清，修复后第一次会议
        /// 会把它们**集体批准并执行** ⇒ 一瞬间凭空冒出几百个家族。
        ///
        /// ⚠️ **只清存量、不拦新增**：调用方须以存档标记保证**只跑一次**
        /// （见 `RoundtableBehavior` 的 `calradia_roundtable_motionpurge_v1`）；否则每次读档
        /// 都会把修复后**新提的正常动议**一并作废。
        ///
        /// ⚠️ 已真正执行过的立族记录不受影响：那一份在 <see cref="ClanFoundationRegistry"/>（账本）。
        /// </summary>
        /// <param name="day">清理日（裁决日）。</param>
        /// <param name="pending">清掉的**待批**条数。</param>
        /// <param name="approved">清掉的**已批准未执行**条数。</param>
        public static void PurgeBacklog(int day, out int pending, out int approved)
        {
            pending = 0;
            approved = 0;

            foreach (var m in Motions)
            {
                if (m == null) continue;
                if (m.IsPending) pending++;
                else if (m.Status == ClanMotionStatus.Approved) approved++;
                else continue;   // 已否决 / 已过期：不重复计数

                m.Status = ClanMotionStatus.Expired;
                m.DecidedDay = day;
                m.GrantedSettlementId = "";
                m.CostPaidInGold = false;
            }
        }

        /// <summary>落盘出口（唯一）——`RoundtableBehavior.SyncData` 写存档时取这一份。</summary>
        public static List<ClanMotionRecord> Snapshot() => new List<ClanMotionRecord>(Motions);

        /// <summary>读档出口（唯一）——**整体替换**，不做增量合并（避免与旧档残留叠加成重复动议）。</summary>
        public static void ApplySnapshot(List<ClanMotionRecord> list)
        {
            Motions.Clear();
            if (list != null)
                foreach (var m in list)
                    if (m != null) Motions.Add(m);
        }

        /// <summary>清空（战役重开 / 读档前复位用）。</summary>
        public static void Clear()
        {
            Motions.Clear();
            _seq = 0;
        }

        /// <summary>
        /// 跨王国按 StringId 找家族（**动议 → 对象**的唯一解析口，界面与判据共用）。
        /// 先查各国（常规路径），再退到全库——**未入国的玩家家族**也必须有解，
        /// 否则"未入国时提的动议"会查不出归属而被界面当成不存在。
        /// </summary>
        public static Clan ResolveClan(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return null;

            foreach (var k in Kingdom.All)
                foreach (var c in k.Clans)
                    if (c != null && c.StringId == clanId) return c;

            foreach (var c in Clan.All)
                if (c != null && c.StringId == clanId) return c;

            return null;
        }

        /// <summary>
        /// 按 StringId 找英雄（界面把动议里的 `MemberIds` / `ProposerHeroId` 还原成名字用）。
        ///
        /// ⚠️ 遍历的是<b>存活英雄</b>表：动议里的成员若已阵亡 / 老死，这里会解析不到——
        /// 界面须容忍"查不到就是查不到"，**不得因此隐藏整条动议**（动议本身仍有效，届时应由
        /// 下游按"人已不在"处理，而不是让君主看不见它）。
        /// </summary>
        public static Hero ResolveHero(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            foreach (var h in Hero.AllAliveHeroes)
                if (h != null && h.StringId == heroId) return h;
            return null;
        }
    }
}
