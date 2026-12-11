using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **封地上限曲线**（2026-12-11 用户口径；变更案
    /// `docs/design/变更案-2026-12-11-封地上限曲线与立族联动.md`）。
    ///
    /// **人手模型**（用户原话）：新家族 2 级起步，1 支部队 ＋ 1 名总督，剩下自由；
    /// 定居点 N 需要 N 个人管，部队带队需要 `Tier − 1` 个人；**保兵力比多占地重要**。
    ///
    /// 公式（`L` = 存活成年领主数，不含子女/同伴）：
    ///   `SoftCap = max(1, L − (Tier − 1) − 1 + 政体修正)`
    ///   `HardCap = SoftCap + 1`
    ///   `R = L − (Tier − 1) − N`（自由人手；`R &lt; FreeHandsMin` ⇒ 管不过来）
    ///
    /// **软硬双轨**：
    ///   · 超过 `SoftCap`：竞拍底价 × `1.3^(N − SoftCap)`（越囤越贵）、望族分额外扣
    ///     （“封地吃可调用人力”的既有口径在 <see cref="ClanRankEngine.CallableCountOf"/>，本类不重复实现）；
    ///   · 达到 `HardCap`：拒绝**新增获得**（竞拍/受封/恩典）；战争攻占不硬拦（原版不可控），
    ///     本批不做“每日回收”，也**不追溯旧档已有**。
    ///
    /// **立族联动**：只有 <see cref="ExceedsNeed"/>（封地数 &gt; SoftCap）的家族才进立族候选
    /// （`ClanFoundationEngine.ShouldClanFoundAsSource`）——封地超限是 AI 分家的唯一动机。
    ///
    /// **零存档**：全部读 `Clan.AliveLords / Tier / Settlements` 与政体档案；纯函数、不落盘、日切无缓存。
    /// </summary>
    public static class FiefLimitPolicy
    {
        /// <summary>保留自由人手底线（用户 2026-12-11 拍板：1 个）。</summary>
        public const int FreeHandsMin = 1;

        /// <summary>硬顶宽度（用户 2026-12-11 拍板：+1，先窄一点、看情况放宽）。</summary>
        public const int HardCapWidth = 1;

        /// <summary>存活**成年**领主数（`AliveLords`；不含子女/同伴——与立族取人同口径）。</summary>
        public static int AdultLords(Clan clan)
        {
            if (clan?.AliveLords == null) return 0;
            int n = 0;
            foreach (var h in clan.AliveLords)
                if (h != null && h.IsAlive && !h.IsChild) n++;
            return n;
        }

        /// <summary>封地数（**城镇＋城堡**；村庄不算——与分封/望族同一口径）。</summary>
        public static int FiefCount(Clan clan)
            => clan?.Settlements == null ? 0
               : clan.Settlements.Count(s => s != null && (s.IsTown || s.IsCastle));

        /// <summary>部队带队需求 `Tier − 1`（2 级 1 支、6 级 5 支；无等级按 0）。</summary>
        public static int PartyDemand(Clan clan)
        {
            int tier = clan?.Tier ?? 0;
            return tier <= 0 ? 0 : tier - 1;
        }

        /// <summary>全大陆城镇+城堡总数（约 253；动态取，避免写死）。</summary>
        public static int TotalFiefs()
            => Settlement.All.Count(s => s != null && (s.IsTown || s.IsCastle));

        /// <summary>
        /// 全大陆**家族总数**（含玩家王室、含无地/新立族；**排除雇佣兵**——用户 2026-12-11 口径）。
        /// </summary>
        public static int CountAllClans()
        {
            int n = 0;
            foreach (var k in Kingdom.All)
            {
                if (k?.Clans == null) continue;
                foreach (var c in k.Clans)
                    if (c?.Leader != null && !RoundtableEngine.IsMercenaryClan(c)) n++;
            }
            return n;
        }

        // ══ **总量配额**（2026-12-11 用户二次拍板）════════════════════════════════
        // 用户经验：完整征服后约 **20 个家族**分 253 座 ⇒ 平均 12.65 座/家。
        // 旧人手公式（Tier 5~6 ⇒ 6~10）**低于**这个平均，等于限制扩张而非限制囤地。
        // ⇒ 改为"配额主导、人手只做下限"：
        //    Quota   = ceil(253 / max(N, 20))   // 终局锚点 20 家 ⇒ 13；早期 N 大 ⇒ 3~5
        //    SoftCap = max(3, Quota)            // 至少 3 座，防新族被卡死
        //    HardCap = SoftCap + 1
        // 人手公式（AdultLords - PartyDemand - FreeHandsMin）**不再参与上限**，只保留：
        //   · HasManpowerSurplus（立族动机，R ≥ 1）；
        //   · FreeHands（日志读数）。

        /// <summary>终局锚点：用户经验"完整征服后约 20 个家族"。</summary>
        public const int TerminalClanAnchor = 20;

        /// <summary>软上限下限（新族至少能管 3 座；人手公式退化为这个常量下限）。</summary>
        public const int MinSoftCap = 3;

        private static int _quotaDay = int.MinValue;
        private static int _quota = -1;

        /// <summary>
        /// **总量配额软上限**：`ceil(总据点 / max(N, 20))`，下限 3。
        /// 日切缓存（N 与据点总数一天内变化不大，且消费端在 UI 里高频调用）。
        /// </summary>
        public static int QuotaCap()
        {
            int today = RoundtableEngine.CurrentDay;
            if (today == _quotaDay && _quota > 0) return _quota;

            int total = TotalFiefs();
            int n = Math.Max(CountAllClans(), TerminalClanAnchor);
            int cap = (int)Math.Ceiling((double)total / n);
            _quota = Math.Max(MinSoftCap, cap);
            _quotaDay = today;
            return _quota;
        }

        /// <summary>软上限：配额主导 ＋ 政体修正（人手公式已降为 <see cref="MinSoftCap"/> 下限）。</summary>
        public static int SoftCap(Clan clan) => QuotaCap() + GovernmentBonus(clan);

        /// <summary>硬上限：达到后拒绝新增获得（竞拍/受封/恩典）。</summary>
        public static int HardCap(Clan clan) => SoftCap(clan) + HardCapWidth;

        /// <summary>当前封地是否已超软上限（立族联动：地多人少的动机）。</summary>
        public static bool ExceedsNeed(Clan clan) => FiefCount(clan) > SoftCap(clan);

        /// <summary>
        /// **人力是否有富余**（`R = L − (Tier−1) − N ≥ 1`）：分出一户（夫妻＋子女）后主家仍不欠人手。
        /// 这是与"封地超限"**互补**的立族动机（人多地少 ⇒ 分人开枝散叶）。
        /// ⚠️ 两者在公式上**互斥**：封地超限 ⇒ `R &lt; 1` ⇒ 本判据必为 false ⇒ 立族取 OR。
        /// </summary>
        public static bool HasManpowerSurplus(Clan clan) => FreeHands(clan) >= FreeHandsMin;

        /// <summary>当前封地是否已达硬上限。</summary>
        public static bool AtHardCap(Clan clan) => FiefCount(clan) >= HardCap(clan);

        /// <summary>自由人手（`L − (Tier−1) − N`；可为负，仅用于日志/界面读数）。</summary>
        public static int FreeHands(Clan clan) => AdultLords(clan) - PartyDemand(clan) - FiefCount(clan);

        /// <summary>竞拍资格：**未达硬上限**（软上限~硬顶之间仍可参拍，但成本按 <see cref="CostMultiplier"/> 递增）。</summary>
        public static bool CanBid(Clan clan) => clan != null && !AtHardCap(clan);

        /// <summary>受封/恩赐资格：未达硬上限。</summary>
        public static bool CanBeGranted(Clan clan) => clan != null && !AtHardCap(clan);

        /// <summary>超出软上限后的竞拍底价倍率（`1.3^超出`；未超 = 1）。</summary>
        public static float CostMultiplier(Clan clan)
        {
            int over = FiefCount(clan) - SoftCap(clan);
            return over <= 0 ? 1f : (float)Math.Pow(1.3, over);
        }

        /// <summary>政体修正（`GovernmentProfile.FiefCapBonus`；无国 ⇒ 0）。</summary>
        private static int GovernmentBonus(Clan clan)
        {
            var kingdom = clan?.Kingdom;
            return kingdom == null ? 0 : RoundtableEngine.GetGovernment(kingdom).FiefCapBonus;
        }
    }
}
