using System;
using System.Collections.Generic;                   // Dictionary / HashSet（族长唯一化用）
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;            // ChangeClanLeaderAction（族长唯一化）
using CalradiaRoundtable.Models;                    // ClanFoundationRecord

namespace CalradiaRoundtable.Core
{
    public static partial class ClanFoundationEngine
    {

        /// <summary>
        /// **例行报告的"每天每族只写一次"闸**（**2026-10-03 治日志噪音**）：`[族·唯一化] … 本日不动` 这类内容恒定、
        /// 只说明"今天没得动"的行，实测三天 **5844 行**（单小时最高 **1788 行**）⇒ 真问题会被淹掉。
        /// 计数只在内存（不落档）：读档后当天各再写一次，无碍。
        /// </summary>
        private static readonly Dictionary<string, int> StuckReportDay = new Dictionary<string, int>();
        // ══════════════════════════════════════════════════════════════════
        //  **族长唯一化**（**2026-09-28 · 用户口径订正**）
        //
        //  ⚠️ 订正说明：上一版我按"**族长已故 ⇒ 补一位新族长**"来治（用户评：
        //     「你直接复活 NPC 逻辑不符」）——**那是结果，不是病根**。
        //     用户原话：「这个问题是**同一个 NPC 是两个家族的族长**造成的，
        //     **把族长唯一化**才是正确的解决方式」。
        //
        //  病根（与三张百科截图完全吻合）：**立族迁移只改了英雄本人的 `Clan`，
        //     没有清掉原家族的 `_leader` 指针** ⇒ 一位英雄同时被两家当作族长 ✗。
        //     2026-09-25 的实例：`约戎`（`列奥尼帕得斯` 族长）被当"配偶"迁进新家族 `拉西律斯`，
        //     又因当时"取等级最高者当 husband"而**同时**成了新家族的族长 ⇒ **一人兼两家**。
        //     他 1105 年去世后，原版补位只作用在**他当时所属**的那一家，
        //     另一家（`列奥尼帕得斯`）就此**挂着已故外族族长** ⇒ 家族无主
        //     ⇒ 其城「波罗斯」**30 个游戏年无人管理**。
        //
        //  处置原则：**唯一化优先，补位只是后果**；**绝不复活任何人**（只改 `Clan.Leader` 指针）。
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 挑一位可以当家的**本族活人**（成年优先，其次等级降序）；已被派去别家的人（`taken`）不再入选。
        /// ⚠️ 只认 `IsAlive`——**绝不把已故英雄重新写回任何一家**。
        /// </summary>
        private static Hero PickSuccessor(Clan clan, HashSet<Hero> taken)
        {
            if (clan?.Heroes == null) return null;
            return clan.Heroes
                .Where(h => h != null && h.IsAlive && h.Clan == clan && !taken.Contains(h) && !h.IsChild)   // P3 §6.5：**必须成年**
                .OrderByDescending(h => h.IsChild ? 0 : 1)          // 等级降序（成年闸门已在上面 Where 内）
                .ThenByDescending(h => h.Level)
                .FirstOrDefault();
        }

        /// <summary>当前"正健康地领着自己家族"的人——他们不能再被派去第二家（唯一化的另一半）。</summary>
        private static HashSet<Hero> TakenHealthyLeaders()
        {
            var taken = new HashSet<Hero>();
            var all = Clan.All?.ToList();
            if (all == null) return taken;
            foreach (var c in all)
            {
                var l = c?.Leader;
                if (l != null && l.IsAlive && l.Clan == c) taken.Add(l);
            }
            return taken;
        }

        /// <summary>把"一人兼领多家"拆开：他保留**自己的家族**（已故/无归属 ⇒ 哪家都不留），其余各家改立本族活人。</summary>
        private static int EnsureLeaderUnique(Hero hero, List<Clan> clans, HashSet<Hero> taken,
            out int filled, out int stuck)
        {
            filled = 0;
            stuck = 0;
            if (hero == null || clans == null || clans.Count == 0) return 0;

            bool canKeep = hero.IsAlive && hero.Clan != null && clans.Contains(hero.Clan);
            var keepClan = canKeep ? hero.Clan : null;
            int detached = 0;

            foreach (var c in clans)
            {
                if (c == null || (keepClan != null && c == keepClan)) continue;
                // ⚠️ **非贵族家族（劫匪等）与空家族一律跳过**（**2026-10-05 读日志揪出**）：
                //   「劫匪」这类家族**本来就没有族长、也没有成员**，却每天被拉进"族长唯一化"流程 ⇒
                //   改立必抛 NullReferenceException（日志里 `[族·自愈] 异常（已吞）` 与
                //   `[族·唯一化] …成员 0` **一一配对、每小时十几条**）。它们不需要族长唯一化 ⇒ 跳过。
                if (c.IsBanditFaction) continue;
                if (c.Heroes == null || c.Heroes.Count == 0) continue;
                if (c.Leader != hero) continue;                        // 已被别处改过 ⇒ 幂等跳过

                var pick = PickSuccessor(c, taken);
                if (pick != null)
                {
                    ChangeClanLeaderAction.ApplyWithSelectedNewLeader(c, pick);
                    taken.Add(pick);
                    filled++;
                }
                else
                {
                    stuck++;
                }
                detached++;

                RoundtableDiagnostics.LogError(
                    $"[族·唯一化] 「{c.Name}」的族长 **{hero.Name}** 同时领 {clans.Count} 家"
                    + (canKeep
                        ? $"（他本人属「{keepClan.Name}」⇒ **他留在那一家**）"
                        : "（他已故 / 无归属 ⇒ **哪家都不留**）")
                    + $" ⇒ {(pick != null
                        ? $"改立 **{pick.Name}**（本族{(pick.IsChild ? "未成年" : "成年")}｜等级 {pick.Level}）"
                        : "**族内无活人可立**（保持现状、**不复活任何人**，留待原版或日后新成员）")}"
                    + $"｜成员 {c.Heroes?.Count ?? 0}");
            }
            return detached;
        }

        /// <summary>
        /// **族长唯一化（每日）**——一个英雄**只能是**一个家族的族长；顺带收拾"空 / 已故 / 外族"族长。
        ///
        /// 两遍：
        ///   ① **拆分双族长**：一人领多家 ⇒ 保留**他自己的家族**，其余各家改立本族活人；
        ///   ② **残余补位**：唯一化之后仍异常（`Leader == null` / 已故 / 不是本族人）的家族 ⇒ 改立本族活人。
        /// ⚠️ **不复活任何人**：只改指针，已故英雄哪家都不留；同一轮用 `taken` 保证新人不会被派去第二家。
        /// ⚠️ 覆盖**所有家族**（不止我们立的）：一人兼两家本身就是坏态，且是"家族莫名消失 / 原版崩溃"的上游。
        /// ⚠️ 与 <see cref="RescueHomelessFoundedClans"/> 的**顺序**：本方法必须**先**跑
        ///    （残壳先有主，下一步才谈得上归国）。
        /// </summary>
        public static void UniqueizeClanLeaders()
        {
            var all = Clan.All?.ToList();           // ⚠️ 先快照：改族长会触发事件，可能改动集合
            if (all == null || all.Count == 0) return;

            // 全貌：每个英雄当前被哪些家族当作族长
            var leadBy = new Dictionary<Hero, List<Clan>>();
            foreach (var c in all)
            {
                var l = c?.Leader;
                if (l == null) continue;
                if (!leadBy.TryGetValue(l, out var list)) { list = new List<Clan>(); leadBy[l] = list; }
                list.Add(c);
            }

            var taken = TakenHealthyLeaders();
            int dupFixed = 0, filled = 0, stuck = 0, failed = 0;

            // ── ① 唯一化：一人最多领一家 ──
            foreach (var kv in leadBy)
            {
                if (kv.Value.Count < 2) continue;               // 只领一家 ⇒ 无病
                dupFixed += EnsureLeaderUnique(kv.Key, kv.Value, taken, out int f, out int s);
                filled += f;
                stuck += s;
            }

            // ── ② 残余补位 ──
            foreach (var c in all)
            {
                if (c == null) continue;
                // ⚠️ **劫匪等非贵族家族一律跳过**（2026-12-07 读日志揪出，与 ① 段 EnsureLeaderUnique 同规）：
                //   它们本来就没有族长、也没有成员，`PickSuccessor` 恒为 null；若不跳过，每天都会在这里
                //   打印"本日不动"并继续往下调 `ApplyWithSelectedNewLeader(c, null)` ⇒ NRE。
                if (c.IsBanditFaction) continue;

                var l = c.Leader;
                if (l != null && l.IsAlive && l.Clan == c) continue;

                var pick = PickSuccessor(c, taken);
                if (pick == null)
                {
                    stuck++;
                    // ★ **每天每族只写一次**（**2026-10-03 治日志噪音**）：这条内容恒定（"族长异常但族内无活人可立 ⇒ 本日不动"），
                    //   实测三天写了 **5844 行**（单小时最高 **1788 行**）⇒ 真问题会被淹掉。改成**普通日志**（详略由"详细日志"开关定）
                    //   ＋ 同一天同一族只写一次；`stuck` 计数与"本日小结"照旧（小结每天一行，不会丢信息）。
                    if (!StuckReportDay.TryGetValue(c.StringId, out int lastStuckDay) || lastStuckDay != RoundtableEngine.CurrentDay)
                    {
                        StuckReportDay[c.StringId] = RoundtableEngine.CurrentDay;
                        RoundtableDiagnostics.Log(
                            $"[族·唯一化] 「{c.Name}」族长异常（{DescribeBadLeader(l)}），但**族内无活人可立**"
                            + $"（成员 {c.Heroes?.Count ?? 0}）⇒ 本日不动（**不复活任何人**）");
                    }
                    // ★ **无活人可立 ⇒ 本日不动，必须 continue**（2026-12-07 修）：
                    //   原代码漏了这一句，pick=null 仍往下调 `ApplyWithSelectedNewLeader(c, null)`，
                    //   原版抛 NRE → catch 里 `pick.Name` 再 NRE 冒出方法 → 冒泡成 `[族·自愈] 异常（已吞）`
                    //   ⇒ **整趟 ② 循环被打断**、后排家族整天不处理、`本日小结` 永不打印
                    //   （实证：61 次"劫匪本日不动" + 62 次 NRE，0 次小结）。
                    continue;
                }

                try
                {
                    ChangeClanLeaderAction.ApplyWithSelectedNewLeader(c, pick);
                    taken.Add(pick);
                    filled++;
                    RoundtableDiagnostics.LogError(
                        $"[族·唯一化] 「{c.Name}」族长异常（{DescribeBadLeader(l)}）⇒ 改立 **{pick.Name}**"
                        + $"（本族{(pick.IsChild ? "未成年" : "成年")}｜等级 {pick.Level}｜成员 {c.Heroes?.Count ?? 0}）");
                }
                catch (Exception ex)
                {
                    // ★ **一家失败不许拖垮整趟**（**2026-10-04 读日志揪出**）：原版改立内部会抛 NRE ——
                    //   实证：`[族·自愈] 异常（已吞）：NullReferenceException` 与"本日不动"**一一配对**（每小时数量完全相同），
                    //   且 `[族·唯一化] 本日小结` 在该窗口**一次都没出现** ⇒ **整趟被异常打断**，排在后面的家族整天没被处理 ✗。
                    //   这里**按家兜住**：记名留痕（谁、选了谁、原族长什么状态）＋ 继续下一家；下一轮日志即可直接点名。
                    failed++;
                    RoundtableDiagnostics.LogError(
                        $"[族·唯一化] 「{c.Name}」改立 **{pick?.Name?.ToString() ?? "(null)"}** 失败（已吞）：{ex.GetType().Name}: {ex.Message}"
                        + $"｜成员 {c.Heroes?.Count ?? 0}｜原族长 {DescribeBadLeader(l)}｜已跳过本家，继续下一家");
                }
            }

            if (dupFixed > 0 || filled > 0 || stuck > 0)
                RoundtableDiagnostics.LogError(
                    $"[族·唯一化] 本日小结：**双族长**拆 {dupFixed} 处｜改立族长 {filled} 家｜无活人可立 {stuck} 家｜改立失败 {failed} 家"
                    + "（口径：**一个英雄只能是一家的族长**；已故者哪家都不留，**绝不复活**）");
        }

        /// <summary>
        /// **立族侧护栏**（**2026-09-28**）：新族长**不得同时在别家当家**——
        /// 万一他还是别家的族长，当场把**那一家**改立本族活人（保留他作**自己家族**的族长）。
        /// ⚠️ 源头其实已被 2026-09-26 的三条硬判据堵住（涉及族长的家庭整户不可分）；
        ///    这里是**保险丝**：第三方 MOD / 老档残壳等其它路径仍可能造出"一人两家"。
        /// </summary>
        public static void EnsureLeaderUnique(Hero hero)
        {
            if (hero == null) return;
            try
            {
                var all = Clan.All?.ToList();
                if (all == null) return;
                var clans = all.Where(c => c != null && c.Leader == hero).ToList();
                if (clans.Count < 2) return;                    // 只领一家 ⇒ 无事
                EnsureLeaderUnique(hero, clans, TakenHealthyLeaders(), out _, out _);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[族·唯一化] 立族护栏异常（已吞）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>把"坏族长"描述成人话（供留痕）。</summary>
        private static string DescribeBadLeader(Hero l)
            => l == null ? "**空**"
             : !l.IsAlive ? $"**已故**（{l.Name}）"
             : $"**外族**（{l.Name} 属「{l.Clan?.Name?.ToString() ?? "?"}」）";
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
