using System;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;                    // ClanFoundationRecord

namespace CalradiaRoundtable.Core
{
    public static partial class ClanFoundationEngine
    {
        /// <summary>
        /// **我们立的家族 · 流离失所自救**（**2026-09-27**）——原版"独立家族 28 天"的**正面解法**。
        ///
        /// **原版机制（IL token 反解 ＋ 实测，见 `FoundedClanDiscontinueGuardPatch` 的 doc）**：
        ///   家族一旦 **无王国 ＋ 无据点** ⇒ 被登记为 `independent clan`（独立家族）⇒ 原版给
        ///   `SurvivalDurationForIndependentClanInDays = **28 天**` 找东家 ⇒ 到期 `DiscontinueClan`
        ///   ⇒ `DestroyClanAction.Apply` ⇒ **整族消失**（实机 3 家：`速尼特` / `南浑特` / `巴努·亚塔什`）。
        ///
        /// 本方法就是"**在 28 天里替它找东家**"这一层（每日执行一次），与
        /// <c>FoundedClanDiscontinueGuardPatch</c>（找不到也不销毁的兜底）成对；
        /// 判据侧见 <c>FoundedClanDiscontinueJudgementPatch</c>。
        ///
        /// **取值优先级（纯读，确定性，全部留痕）**：
        ///   ① **母家国**——记录里的 `SourceClanId`（分家时的主家）**当前**所在王国 ⇒ 语义最顺（回家）；
        ///   ② 否则 **同文化**（立族本就"族性跟家主走"）＋ **未与母家国交战** ＋ 与族长关系最好的王国。
        ///
        /// ⚠️ **用 `Clan.Kingdom` 公开 setter 入国**：与立族 ⑥ 同一写法（`public setter` 自带
        ///    `AddClanInternal` / 领地与部队登记 / 旗色刷新 / `LastFactionChangeTime` 全套副作用）。
        /// ⚠️ **只动我们自己的**（`ClanFoundationRegistry` 登记过的 id）——不替原版家族做政治决定。
        /// ⚠️ **无存活族长时不入国**：那是"残壳"（`Clan.Leader` 可能指向已死英雄），
        ///    带着它入国会撞原版 `OnClanChangedKingdom` 的空首领 NRE（见 `ClanChangedKingdomNullGuardPatch`）
        ///    ⇒ 只留痕、等继承人成年，期间由兜底补丁保命。
        /// ⚠️ **入国后重新启用退盟保护期**（同 ⑥.5 口径）：否则可能出现"刚回家又走"的来回。
        /// </summary>
        public static void RescueHomelessFoundedClans()
        {
            var records = ClanFoundationRegistry.All;
            if (records == null || records.Count == 0) return;

            int rescued = 0, blocked = 0;
            foreach (var rec in records)
            {
                if (rec == null || string.IsNullOrEmpty(rec.NewClanId)) continue;

                var clan = Clan.All.FirstOrDefault(c => c?.StringId == rec.NewClanId);
                if (clan == null || clan.Kingdom != null) continue;      // 已不存在 / 有国 ⇒ 不在射程内

                // 无存活族长 ⇒ 不入国（"残壳"），只留痕；等继承人成年后由次日重试
                if (clan.Leader == null || !clan.Leader.IsAlive)
                {
                    blocked++;
                    RoundtableDiagnostics.LogError(
                        $"[立族·自救] 「{clan.Name}」无王国、且**无存活族长**（残壳）"
                        + $"｜封地 {clan.Fiefs?.Count ?? 0}｜成员 {clan.Heroes?.Count ?? 0}"
                        + " ⇒ 本日不入国（避免原版空首领 NRE），由兜底护栏阻止 28 天清理");
                    continue;
                }

                var target = PickRescueKingdom(clan, rec, out string why);
                if (target == null)
                {
                    blocked++;
                    RoundtableDiagnostics.LogError(
                        $"[立族·自救] 「{clan.Name}」无王国，**找不到可投靠的王国**（{why}）"
                        + $"｜封地 {clan.Fiefs?.Count ?? 0}｜成员 {clan.Heroes?.Count ?? 0}"
                        + " ⇒ 本日不动，由兜底护栏保命（原版倒计时仍在走）");
                    continue;
                }

                clan.Kingdom = target;
                // 归国即续保护期（同 ⑥.5）：防止"刚回国又被原版判退盟"的来回
                clan.ShouldStayInKingdomUntil = CampaignTime.DaysFromNow(LeaveProtectionDays);
                rescued++;

                RoundtableDiagnostics.LogError(
                    $"[立族·自救] 「{clan.Name}」**回流**：无国 ⇒ 加入 {target.Name}"
                    + $"（{why}｜族长 {clan.Leader.Name}｜封地 {clan.Fiefs?.Count ?? 0}"
                    + $"｜退盟保护至第 {(int)clan.ShouldStayInKingdomUntil.ToDays} 天）");
            }

            if (rescued > 0 || blocked > 0)
                RoundtableDiagnostics.LogError(
                    $"[立族·自救] 本日小结：回流 {rescued} 家｜无国待救 {blocked} 家"
                    + $"（无国总数 {records.Count(r => r != null && !string.IsNullOrEmpty(r.NewClanId)
                        && Clan.All.FirstOrDefault(c => c?.StringId == r.NewClanId)?.Kingdom == null)}）");
        }

        /// <summary>
        /// 选一个可投靠的王国（**纯读，不改任何数据**）；无合适者返回 null 并带出原因（供留痕）。
        ///
        /// ⚠️ 候选必须 `Leader != null` 且 `RulingClan != null` —— 无主的王国接不了人，
        ///    而且入国流程会读它们（空首领是原版已知地雷）。
        /// ⚠️ **不与母家国交战**：否则等于让分出去的族人去打自己原来的家。
        /// </summary>
        private static Kingdom PickRescueKingdom(Clan clan, ClanFoundationRecord rec, out string why)
        {
            var home = !string.IsNullOrEmpty(rec?.SourceClanId)
                ? Clan.All.FirstOrDefault(c => c?.StringId == rec.SourceClanId)
                : null;
            var homeKingdom = home?.Kingdom;

            // ① 母家国（已亡/无主则跳过）
            if (homeKingdom != null && homeKingdom.Leader != null && homeKingdom.RulingClan != null)
            {
                why = $"母家国（母家 {home.Name} 现属 {homeKingdom.Name}）";
                return homeKingdom;
            }

            // ② 同文化 ＋ 未与母家国交战 ＋ 与族长关系最好
            Kingdom best = null;
            int bestRel = int.MinValue;
            string blockedReason = home == null ? "母家已不存在" : "母家已无国";
            if (Kingdom.All != null)
            {
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k == homeKingdom || k.Leader == null || k.RulingClan == null) continue;
                    if (clan.Culture != k.Culture) continue;
                    if (homeKingdom != null && k.IsAtWarWith(homeKingdom)) continue;

                    int rel = int.MinValue;
                    if (k.Clans != null)
                        foreach (var c in k.Clans)
                            if (c != null)
                            {
                                int r = clan.GetRelationWithClan(c);
                                if (r > rel) rel = r;
                            }
                    if (rel == int.MinValue) continue;

                    if (best == null || rel > bestRel) { best = k; bestRel = rel; }
                }
            }

            if (best == null)
            {
                why = $"{blockedReason}；同文化王国中亦无可投靠者（须有主、且未与母家交战）";
                return null;
            }

            why = $"同文化 {best.Culture?.Name?.ToString() ?? "?"}、与族长关系最好（{bestRel}）";
            return best;
        }
    }
}
