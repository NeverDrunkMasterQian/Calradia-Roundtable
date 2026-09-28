using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.Core.Settings;   // 决策模块开关（变更案 v1.3.0）

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 分封圆桌引擎（变更案 §2）：攻下城池后第 3 天召开分封竞标，各家族以第纳尔竞标城池归属；
    /// 战功前三但财力不足者可申请军功贷款；分封结果会反作用于封臣不忠值。
    ///
    /// 设计取舍（与本项目一贯原则一致）：
    ///   · **触发用每日 diff，不挂原生事件**——`ChangeOwnerOfSettlementAction` 相关的事件签名随版本变动，
    ///     而每日 diff 已被 `RoundtableWarTracker` 长期验证，且天然把同一天的多次易主合并。
    ///   · **状态刻意不进存档**（变更案 §7.1 选择性持久化）：读档后未结算的竞标会丢失，属已知取舍。
    ///   · **玩家缺席不会自动出价**：只弹一次出价界面，不代玩家决策。
    /// </summary>
    public static class FiefAuctionEngine
    {
        /// <summary>攻下城池后第几天召开分封圆桌。</summary>
        public const int AuctionDelayDays = 3;

        /// <summary>竞标持续天数。</summary>
        public const int AuctionDurationDays = 3;

        /// <summary>评估价 = 年收入 × 该倍数。</summary>
        public const int BasePriceYears = 3;

        /// <summary>军功贷款年利率。</summary>
        public const float LoanInterestRate = 0.05f;

        /// <summary>军功贷款期限（天，2 年）。</summary>
        public const int LoanTermDays = 168;

        /// <summary>每季（21 天）应还本金。</summary>
        public const int SeasonDays = 21;

        /// <summary>游戏历法一年 = 84 天（每季 21 天）。用于把"年利率"折算成实际利息。</summary>
        public const int GameDaysPerYear = 84;

        /// <summary>
        /// 参与竞标的封地上限：已达此数的家族"依惯例不参与本次竞标"。
        /// 2026-09-11 审核修正：此前该阈值 5 在 4 处各硬编码一份（引擎 / AuctionAI / 两个 UI），
        /// 改一处就会口径漂移——收敛为单一常量。
        /// </summary>
        public const int MaxFiefsForBid = 5;

        /// <summary>
        /// 战功第一在分封落定时的**额外**不忠回落（2026-09-16 新增）。
        /// 攻城参战时的 −1 已由 <see cref="WarMeritTracker"/> 给过，此处再加 −2，合计 −3
        /// （与玩家裁定的"参战 −1 / 攻城第一 −3"一致）。
        /// </summary>
        private const float MeritTopRelief = 2f;

        // 易主快照：settlementId -> 所属 MapFaction 的 StringId
        private static readonly Dictionary<string, string> OwnerSnapshot = new Dictionary<string, string>();

        /// <summary>一次易主事件。</summary>
        public struct CaptureEvent
        {
            public Settlement Settlement;
            public Kingdom NewOwner;
        }

        /// <summary>清空快照（开局/读档时调用，避免上一战局残留）。</summary>
        public static void Reset() => OwnerSnapshot.Clear();

        /// <summary>
        /// 每日 diff：找出今天换了阵营的据点（战利品归属方为新主）。
        /// 与 `RoundtableWarTracker.TakeDiff` 同一套思路，每日调用一次即可。
        /// </summary>
        public static void TakeDiff(List<CaptureEvent> captures)
        {
            var current = new Dictionary<string, Settlement>();
            foreach (var s in Settlement.All)
            {
                if (s?.MapFaction == null) continue;
                current[s.StringId] = s;
            }

            foreach (var kv in current)
            {
                string newFactionId = kv.Value.MapFaction.StringId;
                if (OwnerSnapshot.TryGetValue(kv.Key, out var prevId) && prevId != newFactionId)
                {
                    var newOwner = kv.Value.MapFaction as Kingdom;
                    if (newOwner != null)
                        captures.Add(new CaptureEvent { Settlement = kv.Value, NewOwner = newOwner });
                }
            }

            OwnerSnapshot.Clear();
            foreach (var kv in current) OwnerSnapshot[kv.Key] = kv.Value.MapFaction.StringId;
        }

        /// <summary>关系不够时，申领者的影响力需达到君主的该比例才获批。</summary>
        private const float GrantInfluenceRatio = 1.2f;

        /// <summary>君主决定"自己留下"后，至少持有这么多天才接受封臣申领。</summary>
        private const int VassalRequestDelayDays = 10;

        /// <summary>
        /// 排期一场分封（易主当天调用）：**先把城池硬性收归王室**，第 AuctionDelayDays 天再开圆桌决定处置方式。
        ///
        /// "先归国王"是 2026-09-08 定下的规矩：攻下的城一律先入王室，再由国王（或玩家君主）
        /// 决定是论功行赏、挂出去拍卖、还是自己留着。这样分封才是一次**政治决策**，
        /// 而不是原生随机分配完、MOD 再事后追认一次（实测中玩家看到的是"原生先分、MOD 6 天后再改一次"）。
        /// </summary>
        public static void ScheduleFiefDistribution(Kingdom kingdom, KingdomState state, Settlement settlement)
        {
            if (kingdom == null || state == null || settlement == null) return;

            // 只分封**封地**：城镇与城堡。
            // 村庄在 Bannerlord 里不是独立封地——它依附于所属城镇/城堡，原生分配也从不
            // 单独把村子封给某个家族。此前未做类型过滤，于是任何易主的村子都进入竞标，
            // 结果分出"村子领主"这种原生并不存在的形态（实测：评估价 750 的村子被拍得）。
            if (!settlement.IsTown && !settlement.IsCastle) return;

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
            if (state.ActiveAuctions.ContainsKey(settlement.StringId)) return;

            // 第一步：硬性归王室（已是王室所有则跳过，避免无谓的易主事件）
            var ruler = kingdom.RulingClan;
            if (ruler?.Leader != null && settlement.OwnerClan != ruler)
            {
                try { ChangeOwnerOfSettlementAction.ApplyByDefault(ruler.Leader, settlement); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log($"[分封] 收归王室失败（{settlement.Name}）：{ex.Message}");
                }
            }

            int price = EstimatePrice(settlement);
            bool byMerit = WarMeritTracker.RankByMerit(kingdom, settlement).Count > 0;
            var contributors = RankContributors(kingdom, settlement);
            int today = RoundtableEngine.CurrentDay;

            state.ActiveAuctions[settlement.StringId] = new FiefAuctionState
            {
                SettlementId = settlement.StringId,
                SettlementName = settlement.Name.ToString(),
                BasePrice = price,
                CurrentBid = 0,
                CurrentBidderClanId = null,
                GrantMode = FiefGrantMode.Undecided,
                AuctionStartDay = today + AuctionDelayDays,
                AuctionEndDay = today + AuctionDelayDays + AuctionDurationDays,
                TopContributorClanId = contributors.FirstOrDefault(),
                TopContributors = contributors,
            };

            RoundtableDiagnostics.Log(
                $"[分封] {kingdom.Name} 攻下「{settlement.Name}」，先收归王室（{ClanName(ruler?.StringId)}），"
                + $"{AuctionDelayDays} 天后召开分封圆桌（评估价 {price}，战功第一：{ClanName(contributors.FirstOrDefault())}，"
                + $"依据：{(byMerit ? "实战贡献" : "影响力·无战斗记录")}）");
        }

        /// <summary>
        /// 把尚未落槌的城池**每日钉回统治家族**（2026-09-10 补）。
        ///
        /// 存在理由：原版的「城池归属裁决」（封臣以影响力竞逐归属）是**异步的、晚于易主**的。
        /// 于是出现「MOD 刚把城收归王室、原版转头又把它判给某个封臣」——
        /// 玩家看到的便是"打下来的城还是落到了别的封臣手里"，本 MOD 的分封圆桌形同虚设。
        /// 既然立了"攻下的城一律先入王室、再由分封圆桌定夺"的规矩，
        /// 就要在落槌前把归属真正钉住：只要城的归属漂移出统治家族，每日把它拉回来。
        /// </summary>
        public static void ReassertCrownOwnership(Kingdom kingdom, KingdomState state)
        {
            if (kingdom?.RulingClan?.Leader == null || state?.ActiveAuctions == null) return;
            var ruler = kingdom.RulingClan;

            foreach (var auction in state.ActiveAuctions.Values)
            {
                if (auction == null || auction.Finalized) continue;

                var settlement = FindSettlement(auction.SettlementId);
                if (settlement == null || settlement.OwnerClan == ruler) continue;

                var driftedTo = settlement.OwnerClan;   // 须在易主前取，改完就变成统治家族了

                // ⚠️⚠️ **2026-09-28 豁免：立族授给新家族的那块地，圆桌不许抢回来**。
                //   实机证据（同日）：`芬·布拉查` 14:06:46 成立并拿到「雷索斯堡」，而该堡**本来还挂在
                //   待处置表里**（更早一次真实攻城的排期）⇒ 14:09:31 被本方法判为
                //   `被原版裁决分给 芬·布拉查，已拉回王室`、14:14:13 由 `森民` 以 320880 拍走
                //   ⇒ **成立 4 分钟后变成无地家族**（`[族观测]` 同日 14:10:49 `封地=0` 印证）。
                //   口径：该据点正是**当前归属家族成立时获授的那一块**（`ClanFoundationRecord.GrantedSettlementId`）
                //   ⇒ 视为**已落定**，既不拉回、也不再进圆桌。
                if (IsFoundingGrant(settlement, driftedTo))
                {
                    RoundtableDiagnostics.LogError(
                        $"[分封] 「{settlement.Name}」现属 {ClanName(driftedTo?.StringId)}——"
                        + "**那是我们立族授给该家族的地**（记录 `GrantedSettlementId` 一致）"
                        + "⇒ 圆桌**不拉回**、不重新分封（2026-09-28 豁免）");
                    continue;
                }

                try
                {
                    ChangeOwnerOfSettlementAction.ApplyByDefault(ruler.Leader, settlement);
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{settlement.Name}」被原版裁决分给 {ClanName(driftedTo?.StringId)}，"
                        + $"已拉回王室（{ruler.Name}）听候分封圆桌处置");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log($"[分封] 拉回王室失败（{settlement.Name}）：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 该据点是否是**我们立族授给"当前归属家族"的那一块**（供"圆桌不抢立族授地"的豁免用）。
        /// 两条件缺一不可：① `ClanFoundationRecord.GrantedSettlementId == settlement.StringId`；
        /// ② 该记录的新家族**就是当前归属者**（地被转手/被夺后不再豁免 ⇒ 回归正常处置）。
        /// </summary>
        private static bool IsFoundingGrant(Settlement settlement, Clan owner)
        {
            if (settlement?.StringId == null || owner?.StringId == null) return false;
            var rec = ClanFoundationRegistry.FindByClan(owner.StringId);
            return rec != null && !string.IsNullOrEmpty(rec.GrantedSettlementId)
                && rec.GrantedSettlementId == settlement.StringId;
        }

        /// <summary>
        /// **立族授地专用：把该据点从"待处置"表撤下**（**2026-09-28**）——**授地即落定**。
        ///
        /// 存在理由（实机实证）：立族把君主划出的那块地给新家族时，那块地**可能还挂在
        /// `state.ActiveAuctions` 里**（它先前是一次真实攻城的战果、圆桌尚未落槌）⇒ 若不管它，
        /// 每日 `ReassertCrownOwnership` 会把它**拉回王室**、随后由圆桌**拍给别家** ⇒
        /// 新家族**刚拿到地就变无地**（`芬·布拉查`：成立 14:06:46 → 14:10:49 `封地=0`）。
        ///
        /// ⚠️ 与 `GrantSettlementTo` 的"**落定即撤下**"（`if (auction.Finalized) Remove(...)`）同一口径，
        ///    区别只在于**立族授地不走圆桌那条路** ⇒ 由本方法显式撤下。
        /// ⚠️ 只撤"待处置"条目，**不改任何归属**（易主已由调用方 ⑭ 完成）。
        /// </summary>
        public static bool CancelPendingDistribution(Kingdom kingdom, Settlement settlement,
            Clan newOwner, string reason)
        {
            if (kingdom == null || settlement?.StringId == null) return false;

            var state = RoundtableEngine.GetOrCreateState(kingdom);
            if (state?.ActiveAuctions == null) return false;
            if (!state.ActiveAuctions.TryGetValue(settlement.StringId, out var pending)) return false;

            state.ActiveAuctions.Remove(settlement.StringId);
            RoundtableDiagnostics.LogError(
                $"[分封] 「{settlement.Name}」本已挂在**待处置表**（原定第 {pending.AuctionStartDay} 天开圆桌，"
                + $"当前出价 {pending.CurrentBid}）⇒ **因立族授地给 {newOwner?.Name} 而撤下**（{reason}）；"
                + "不撤的话每日 `ReassertCrownOwnership` 会把它拉回王室、再被圆桌拍给别家"
                + "（实机：芬·布拉查 成立 4 分钟后丢地）");
            return true;
        }

        /// <summary>
        /// 分封圆桌：决定这座城的处置方式（2026-09-08 重构，玩家君主由 UI 拍板、不进这里）。
        ///   · 荣誉/慷慨型君主（超我 ≥ 自我）→ **免费分封**给战功第一，论功行赏；
        ///   · 贪婪型君主（自我 > 超我）→ **拍卖**，价高者得；
        ///   · 极度自我（自我 ≥ 超我 × 1.4）→ **自己留下**，等封臣来申领。
        /// </summary>
        public static void DecideGrantMode(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null) return;
            if (auction.GrantDecided || auction.Finalized) return;

            // 直接读"慷慨/算计"特质，不用统一的性格权重：
            // 权重的超我是 Honor/Mercy/Generosity 三项平均、自我只有 Calculating 一项，
            // 量纲不对等会让"免费分封"永不触发（实测一次都没走过）。
            int preference = RoundtableEngine.RulerGrantPreference(kingdom.RulingClan);
            FiefGrantMode mode = preference > 0 ? FiefGrantMode.FreeGrant
                               : preference < 0 ? FiefGrantMode.KeepByRuler
                               : FiefGrantMode.Auction;

            ApplyGrantMode(kingdom, state, auction, mode, null);
        }

        /// <summary>落实施政方式（AI 决策与玩家 UI 共用同一出口，避免两处各写一份）。</summary>
        public static void ApplyGrantMode(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            FiefGrantMode mode, Clan grantTo)
        {
            if (auction == null) return;
            auction.GrantMode = mode;
            auction.GrantDecided = true;
            auction.GrantDecidedDay = RoundtableEngine.CurrentDay;

            switch (mode)
            {
                case FiefGrantMode.FreeGrant:
                    // 论功行赏：优先战功第一，**不忠者剔除出候选**（2026-09-16 裁定）——
                    // 战功第一若不忠则顺延给第二、第三……，不再出现"赏给一个明天就要被抄家的人"。
                    var beneficiary = grantTo ?? FirstLoyalCandidate(kingdom, state, auction);

                    // 唯一例外：君主**主动指定**了某个不忠者（UI 里点名的）。恩赐可以，但只能给最低标准，
                    // 否则"失格"就只是文字——照旧拿到好城、次日再被抄走（旧循环原样复活）。
                    if (beneficiary?.Leader != null && StateManager.IsDisloyalToClaim(state, beneficiary))
                    {
                        GrantLowestFiefTo(kingdom, state, auction, beneficiary, Localizer.Get("grant_reason_merit"));
                        break;
                    }

                    if (beneficiary?.Leader == null)
                    {
                        // 战功前列全是不忠者：无人堪赏，改由王室暂持（城绝不能静默悬空）
                        auction.GrantMode = FiefGrantMode.KeepByRuler;
                        RoundtableDiagnostics.Log(
                            $"[分封] 「{auction.SettlementName}」论功行赏无合格受赏者"
                            + "（战功前列均不忠越线），改由王室暂持");
                        break;
                    }

                    GrantFree(kingdom, state, auction, beneficiary);
                    break;

                case FiefGrantMode.Auction:
                    // 从决策当天重新起算竞标期，避免"排期日 + 3 天"在决策前就已过期
                    auction.AuctionEndDay = RoundtableEngine.CurrentDay + AuctionDurationDays;
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{auction.SettlementName}」挂出拍卖（评估价 {auction.BasePrice}），"
                        + $"{AuctionDurationDays} 天后落槌");
                    break;

                case FiefGrantMode.KeepByRuler:
                    RoundtableDiagnostics.Log(
                        $"[分封] {kingdom?.Name} 的 {kingdom?.RulingClan?.Name} 留下「{auction.SettlementName}」，暂不分配");
                    break;
            }
        }

        /// <summary>
        /// 御前会议「挂出去拍卖」：立即开启一场竞标（2026-09-10）。
        /// 与 ScheduleFiefDistribution 的差别：后者要等 AuctionDelayDays 天才开分封圆桌定处置方式；
        /// 这里玩家已在御前会议上拍板要拍卖，故 GrantDecided 直接置位，不再二次询问。
        /// </summary>
        public static void StartAuctionNow(Kingdom kingdom, KingdomState state, Settlement settlement)
        {
            if (kingdom == null || state == null || settlement == null) return;
            if (!settlement.IsTown && !settlement.IsCastle) return;

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
            if (state.ActiveAuctions.ContainsKey(settlement.StringId)) return;

            int today = RoundtableEngine.CurrentDay;
            var contributors = RankContributors(kingdom, settlement);

            state.ActiveAuctions[settlement.StringId] = new FiefAuctionState
            {
                SettlementId = settlement.StringId,
                SettlementName = settlement.Name.ToString(),
                BasePrice = EstimatePrice(settlement),
                CurrentBid = 0,
                CurrentBidderClanId = null,
                GrantMode = FiefGrantMode.Auction,
                GrantDecided = true,               // 已拍板，跳过分封圆桌的处置询问
                GrantDecidedDay = today,
                AuctionStartDay = today,
                AuctionEndDay = today + AuctionDurationDays,
                TopContributorClanId = contributors.FirstOrDefault(),
                TopContributors = contributors,
            };

            RoundtableDiagnostics.Log(
                $"[分封] 御前会议裁定：「{settlement.Name}」挂出拍卖"
                + $"（评估价 {EstimatePrice(settlement)}），{AuctionDurationDays} 天后落槌");
        }

        /// <summary>
        /// 御前会议「分给某封臣」：直接易主（2026-09-10）。
        /// 刻意复用 GrantFree，保住"易主后果与日志只有一处"的原则——
        /// 另写一遍就会出现两处口径不一的老毛病。
        /// </summary>
        public static void GrantSettlementTo(Kingdom kingdom, KingdomState state, Settlement settlement,
            Clan target, string reason)
        {
            if (kingdom == null || state == null || settlement == null || target?.Leader == null) return;

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();

            // 该城若正挂在待处置表里就沿用那条记录（后果口径一致），否则临时造一条载体
            if (!state.ActiveAuctions.TryGetValue(settlement.StringId, out var auction))
            {
                auction = new FiefAuctionState
                {
                    SettlementId = settlement.StringId,
                    SettlementName = settlement.Name.ToString(),
                    BasePrice = EstimatePrice(settlement),
                    GrantMode = FiefGrantMode.FreeGrant,
                    GrantDecided = true,
                    GrantDecidedDay = RoundtableEngine.CurrentDay,
                    AuctionStartDay = RoundtableEngine.CurrentDay,
                    AuctionEndDay = RoundtableEngine.CurrentDay,
                    TopContributorClanId = target.StringId,
                };
            }

            // 不忠越线者：君主恩赐是唯一的来地渠道，且只能拿"最低标准"（2026-09-16 裁定）。
            if (StateManager.IsDisloyalToClaim(state, target))
            {
                GrantLowestFiefTo(kingdom, state, auction, target, reason);
                return;
            }

            GrantFree(kingdom, state, auction, target, reason);

            // 落定即撤下，免得每日 tick 再拿它问一遍。
            // **仅在真正落定时撤下**：GrantFree 在易主失败时会提前 return（不置 Finalized），
            // 此时若照样撤下，这座城的归属就被静默丢弃、无人再接续（2026-09-11 审核修正）。
            if (auction.Finalized) state.ActiveAuctions.Remove(settlement.StringId);
            else RoundtableDiagnostics.Log($"[分封] 「{settlement.Name}」本次未落定（易主失败），保留待下次重试");
        }

        /// <summary>
        /// 论功行赏的受赏者：战功榜上第一个**未失申领资格**的家族（不忠者剔除，2026-09-16 裁定）。
        ///
        /// 战功第一若不忠则顺延给第二、第三……；全部不忠时返回 null，由调用方改判王室暂持。
        /// 这样就不会再出现"把城赏给一个明天就要被抄家的人"——旧循环的第一环正是它。
        /// </summary>
        private static Clan FirstLoyalCandidate(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (auction == null) return null;

            var order = new List<string>();
            if (!string.IsNullOrEmpty(auction.TopContributorClanId)) order.Add(auction.TopContributorClanId);
            if (auction.TopContributors != null) order.AddRange(auction.TopContributors);

            foreach (var id in order.Distinct())
            {
                var clan = FindClan(id);
                if (clan?.Leader == null || clan == kingdom?.RulingClan) continue;
                if (kingdom?.Clans != null && !kingdom.Clans.Contains(clan)) continue;

                if (StateManager.IsDisloyalToClaim(state, clan))
                {
                    RoundtableDiagnostics.Log($"[分封] {clan.Name} 不忠越线，论功行赏剔除，顺延下一位");
                    continue;
                }
                return clan;
            }
            return null;
        }

        /// <summary>
        /// **君主恩赐不忠者**的唯一通道（2026-09-16 裁定）：不忠者不能申领、也不进论功行赏候选，
        /// 只有君主主动分赐才拿得到地——而且只能是**王室名下评估价最低的一座**。
        ///
        /// 为什么不直接把君主点名的那座给他：不忠不该因为"君主心软"就换来好城，
        /// 否则"失格"纯属文字，旧循环（申领到手 → 次日被褫夺 → 城回王室 → 再申领）原样复活。
        ///
        /// 原城若被换掉，处置权交还王室（<see cref="FiefGrantMode.KeepByRuler"/>）：
        /// 既不悬空、也没把好城白送出去，日后仍可再处置或由他人申领。
        /// </summary>
        private static void GrantLowestFiefTo(Kingdom kingdom, KingdomState state, FiefAuctionState auction,
            Clan target, string reason)
        {
            var ruler = kingdom?.RulingClan;
            if (ruler?.Fiefs == null || target?.Leader == null) return;

            var lowest = ruler.Fiefs
                .Select(f => f?.Settlement)
                .Where(s => s != null && (s.IsTown || s.IsCastle))
                .OrderBy(s => EstimatePrice(s))
                .FirstOrDefault();

            if (lowest == null)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] {target.Name} 不忠越线，且王室名下已无地可赐——本次不予分封");
                if (target == Clan.PlayerClan)
                    RoundtableDiagnostics.Notify(Localizer.Get("fief_notify_grant_no_land_disloyal", ruler.Name));
                return;
            }

            var current = auction != null ? FindSettlement(auction.SettlementId) : null;

            // 君主点名的恰好就是最低那一座：直接落定，不必绕路
            if (current != null && current == lowest)
            {
                GrantFree(kingdom, state, auction, target, reason);
                if (auction.Finalized) state.ActiveAuctions?.Remove(lowest.StringId);
                return;
            }

            // 换城：原城交还王室暂持
            if (auction != null && current != null)
            {
                auction.GrantMode = FiefGrantMode.KeepByRuler;
                auction.GrantDecided = true;
                auction.GrantDecidedDay = RoundtableEngine.CurrentDay;
            }

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
            if (!state.ActiveAuctions.TryGetValue(lowest.StringId, out var carrier))
            {
                // 载体刻意不继承原城的战功榜：这次恩赐与战功无关，
                // 否则会顺手给原战功第一记一笔"未获城"的不忠，账就乱了。
                carrier = new FiefAuctionState
                {
                    SettlementId = lowest.StringId,
                    SettlementName = lowest.Name.ToString(),
                    BasePrice = EstimatePrice(lowest),
                    GrantMode = FiefGrantMode.FreeGrant,
                    GrantDecided = true,
                    GrantDecidedDay = RoundtableEngine.CurrentDay,
                    AuctionStartDay = RoundtableEngine.CurrentDay,
                    AuctionEndDay = RoundtableEngine.CurrentDay,
                    TopContributorClanId = target.StringId,
                };
                state.ActiveAuctions[lowest.StringId] = carrier;
            }

            GrantFree(kingdom, state, carrier, target, reason);
            if (carrier.Finalized) state.ActiveAuctions.Remove(lowest.StringId);

            string keptName = current?.Name.ToString() ?? auction?.SettlementName;
            RoundtableDiagnostics.Log(
                $"[分封] {target.Name} 不忠越线，本不得受封「{keptName}」；"
                + $"君主恩赐改为王室评估价最低的「{lowest.Name}」（评估价 {EstimatePrice(lowest)}）");

            if (target == Clan.PlayerClan)
                RoundtableDiagnostics.Notify(
                    Localizer.Get("fief_notify_grant_lowest_disloyal", ruler.Name, lowest.Name.ToString(), keptName));
        }

        /// <summary>
        /// 御前会议「封臣申领」：玩家主动索要一座王室持有的城（2026-09-10）。
        /// 审批口径与 AI 封臣**完全一致**（关系门槛 + 影响力），差别只在**申领要先付影响力代价**——
        /// 张口要城不能是免费的，否则封臣天天来敲门。
        /// </summary>
        public static bool TryPlayerClaim(Kingdom kingdom, KingdomState state, Settlement settlement,
            int influenceCost)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom?.RulingClan?.Leader == null || state == null
                || settlement == null || playerClan?.Leader == null) return false;

            // 不忠越线即先失申领资格，**必须在扣影响力之前拦**：
            // 否则玩家白付影响力还拿不到城——比直接拒绝更伤人（2026-09-16 裁定）。
            if (StateManager.IsDisloyalToClaim(state, playerClan))
            {
                float disloyalty = StateManager.GetDisloyalty(state, playerClan);
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家于御前会议申领「{settlement.Name}」被拒：不忠 {disloyalty:0.0}"
                    + $" ≥ {StateManager.DisloyaltyFiefThreshold:0.0}，已失申领资格（未扣影响力）");
                RoundtableDiagnostics.Notify(Localizer.Get("fief_notify_claim_blocked_disloyal",
                    disloyalty.ToString("0.0")));
                return false;
            }

            if (influenceCost > 0)
            {
                try
                {
                    ChangeClanInfluenceAction.Apply(playerClan,
                        -Math.Min(influenceCost, Math.Max(0f, playerClan.Influence)));
                }
                catch { /* 扣费失败不阻断申领判定 */ }
            }

            var ruler = kingdom.RulingClan;
            int rel = playerClan.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed || playerClan.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家于御前会议申领「{settlement.Name}」获批（与君主关系 {rel}，门槛 {needed}）");
                GrantSettlementTo(kingdom, state, settlement, playerClan, Localizer.Get("grant_reason_approved_claim"));
                return true;
            }

            AddDisloyalty(state, playerClan.StringId, 1f, "fief_reason_claim_rejected");
            RoundtableDiagnostics.Log(
                $"[分封] 玩家于御前会议申领「{settlement.Name}」被驳回（与君主关系 {rel}，需 {needed}）");
            RoundtableDiagnostics.Notify(
                Localizer.Get("fief_notify_claim_rejected", ruler.Name, settlement.Name, rel, needed));
            return false;
        }

        // ── 变更案 v1.4.0：分封角逐六段状态机 ────────────────────────────────────

        /// <summary>V2 角逐总天数：Bidding 2 天 / Reveal 1 / Backroom 2 / Present 1 / Decide 1。</summary>
        public const int V2AuctionDurationDays = 5;

        /// <summary>V2 阶段分界（相对锚点日的偏移）。</summary>
        private const int V2RevealDay = 2;
        private const int V2BackroomEndDay = 3;
        private const int V2PresentDay = 4;

        // ── 变更案 v1.4.0 §4.4：桌下交易（P2）──────────────────────────────────

        /// <summary>收买提价的最大轮数：买方首次出价被拒后，最多再提价这么多次。</summary>
        private const int MaxRaiseRounds = 2;

        /// <summary>每轮提价的倍数（§4.4 定的 1.5，逐轮相乘）。</summary>
        private const float RaiseStepRatio = 1.5f;

        /// <summary>
        /// 买方**压价开局**的比例：首次出价 ＝ 心理价位 × 该值，故必然被拒——
        /// 这正是"提价"这个自由变量的来源
        /// （§4.4 只写了"首次出价被拒时提价"，未写谁先拒、为何拒，此处取"买方开局压价"这一解）。
        /// </summary>
        private const float BribeOpenRatio = 0.5f;

        /// <summary>收买可动用的资金上限比例：可动用 ＝（资金 − 自己那笔出价）× 该值。</summary>
        private const float MaxBribeShareRatio = 0.8f;

        /// <summary>
        /// 「分封角逐重构」总开关（**单一来源**）。
        ///
        /// 各处一律读这里，不要再各自写一遍 `RoundtableSettings.Instance?.FiefAuctionV2Enabled == true`：
        /// 口径分散是这套双轨最容易出事的地方——改一处漏一处，行为就静默分叉了。
        /// </summary>
        public static bool V2Enabled => RoundtableSettings.Instance?.FiefAuctionV2Enabled == true;

        /// <summary>密封出价占家族资金的比例（MCM，默认一成）。</summary>
        public static float BidWealthRatio => (RoundtableSettings.Instance?.FiefBidWealthPercent ?? 10) / 100f;

        /// <summary>
        /// 参拍资格线（**绝对值 · 第纳尔**，MCM，默认 0＝不设线）。
        ///
        /// 为什么是绝对金额、而不是"资金的百分比"：出价本身就＝资金 × 一成，
        /// 若门槛也锚在资金上，判定会退化成常量比较（一成 ≥ X%），与家族贫富无关——
        /// 要么全体通过要么全体不通过，起不到"咬住穷家"的作用。
        ///
        /// 为什么不再锚 `BasePrice`（P1 曾用「评估价 × 50%」）：评估价只有 3,000 量级，
        /// 而家族资金在数十万量级，门槛 1,500 对谁都不构成门槛
        /// ⇒「贷款下沉」与「荣誉型弃权」两条路径**永不触发**（2026-09-16 量纲核算，见变更案 §9.2-a）。
        /// </summary>
        public static int BidMinGold => RoundtableSettings.Instance?.FiefBidMinGold ?? 0;

        /// <summary>
        /// 当前所处阶段（**纯函数 · 派生值**，变更案 v1.4.0）。
        ///
        /// 不把 Phase 存进 <see cref="FiefAuctionState"/> 的理由：该状态刻意不进存档，
        /// 而"阶段"完全能从"距锚点日的天数 + GrantMode"推出——存下来只会多一个
        /// 可能与天数不同步、进而卡死的字段。
        ///
        /// 锚点取 <c>max(AuctionStartDay, GrantDecidedDay)</c>：AI 君主在 AuctionStartDay 当天即拍板，
        /// 两者相等；玩家君主可能晚几天拍板，此时以拍板日起算，避免开局就被判定成 Reveal。
        ///
        /// 只有 **拍卖** 分支会走完整六段；免费分封 / 君主留下在 Propose 定完即分流，
        /// 本函数对它们一律返回 Propose（由各自既有分支处理）。
        /// </summary>
        public static FiefAuctionPhase PhaseOf(FiefAuctionState auction, int today)
        {
            if (auction == null || today < auction.AuctionStartDay) return FiefAuctionPhase.Scheduled;
            if (!auction.GrantDecided) return FiefAuctionPhase.Propose;
            if (auction.GrantMode != FiefGrantMode.Auction) return FiefAuctionPhase.Propose;

            int anchor = Math.Max(auction.AuctionStartDay, auction.GrantDecidedDay);
            int d = today - anchor;

            // 天数表（变更案 v1.4.0 §4.1，偏移均相对锚点 `d`）：
            //   d 0~1 密封｜2 公开｜3 桌下｜4 呈递｜≥5 落槌
            // 注意 §4.1 把桌下写作"2~3"：2 日已被 Reveal 占用，故桌下实际只落在 3 日。
            if (d >= V2AuctionDurationDays) return FiefAuctionPhase.Decide;
            if (d == V2PresentDay) return FiefAuctionPhase.Present;
            if (d == V2BackroomEndDay) return FiefAuctionPhase.Backroom;
            if (d == V2RevealDay) return FiefAuctionPhase.Reveal;
            return FiefAuctionPhase.Bidding;
        }

        /// <summary>
        /// V2 角逐的每日推进（变更案 v1.4.0）：按 <see cref="PhaseOf"/> 分派。
        ///
        /// **P0 阶段说明**：本方法目前把各阶段**原样委派给旧实现**
        /// （Bidding→RunBidding/NotifyFiefAuction、Decide→FinalizeAuction、非拍卖分支→既有逻辑），
        /// 故开关打开后的行为与旧版**等价**；P1~P4 会逐段替换为
        /// 密封出价 / 桌下交易 / 君主决断 / 城堡充数的正式实现。
        /// 开关关闭时本方法根本不会被调用（见 <c>RoundtableBehavior.TickFiefAuctionsForKingdom</c>）。
        /// </summary>
        public static void TickAuctionV2(Kingdom kingdom, KingdomState state, FiefAuctionState auction, int today)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            switch (PhaseOf(auction, today))
            {
                case FiefAuctionPhase.Scheduled:
                    return;

                case FiefAuctionPhase.Propose:
                    if (!auction.GrantDecided)
                    {
                        // 玩家君主：交给玩家拍板；AI 君主：按既有偏好直接裁定
                        if (RoundtableEngine.IsPlayerRuler(kingdom))
                            UiPort.RequestFiefGrant(kingdom, state, auction);
                        else
                            DecideGrantMode(kingdom, state, auction);
                        return;
                    }

                    // 已拍板：免费分封在 ApplyGrantMode 里即已落定，走到这里只剩"君主留下"的申领期
                    if (auction.GrantMode == FiefGrantMode.KeepByRuler
                        && !auction.RequestHandled && IsRequestOpen(auction))
                    {
                        // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8 第 4 处）：改走单一判据。
                        //    关态 IsPlayerProposer 与旧写法逐字等价 ⇒ 关态行为一行不变。
                        bool playerIsVassal = !RoundtableEngine.IsPlayerRuler(kingdom)
                                              && RoundtableEngine.IsPlayerProposer(kingdom);
                        if (playerIsVassal && !auction.PlayerRequestAsked)
                            UiPort.RequestFiefContest(kingdom, state, auction);
                        else
                            ResolveContest(kingdom, state, auction);
                    }
                    return;

                case FiefAuctionPhase.Bidding:
                    // P1：密封一轮——各家按「资金 × 10%」各写各的，一次收齐
                    if (!auction.BiddingDone)
                    {
                        AuctionAI.RunSealedBidding(kingdom, state, auction);
                        auction.BiddingDone = true;
                        if (!auction.PlayerNotified)
                            UiPort.NotifyFiefAuction(kingdom, state, auction);
                    }
                    return;

                case FiefAuctionPhase.Reveal:
                    // P1：把各家报价摊开写日志（只写一遍）
                    if (!auction.RevealLogged)
                    {
                        RevealBids(auction);
                        auction.RevealLogged = true;
                    }
                    return;

                case FiefAuctionPhase.Backroom:
                    // P2：桌下交易——双向收买 + 私盟让位 + 提价（§4.4）
                    if (!auction.BackroomDone)
                    {
                        // 玩家在场上 ⇒ 先把桌下这盘摆给玩家（§五 的玩家确认端口）；
                        // 玩家确认或放弃后回调 ResolveBackroomV2，再把 AI 之间的交易跑完。
                        if (PlayerInAuctionV2(auction) && !auction.PlayerRequestAsked)
                            UiPort.RequestFiefBackroom(kingdom, state, auction);
                        else
                            ResolveBackroomV2(kingdom, state, auction);
                    }
                    return;

                case FiefAuctionPhase.Present:
                    // 兜底：角逐会议若因故没弹出来（异常被吞），也不能把桌下这段漏掉——
                    // 否则被买走的领跑者照样会把城拿走，整段交易白做。
                    if (!auction.BackroomDone) ResolveBackroomV2(kingdom, state, auction);
                    // P3 填充：呈递方案（把剩余角逐者与得分摆给君主）
                    return;

                default:
                    // Decide：P0 沿用旧落槌（P3/P4 改为君主决断 + 付款入库 + 充数判定）
                    FinalizeAuction(kingdom, state, auction);
                    return;
            }
        }

        // ── 变更案 v1.4.0 · 密封出价 ────────────────────────────────────────────

        /// <summary>
        /// 密封出价：把某一家的报价写下来。
        ///
        /// 与旧 <c>PlaceBid</c> 的关键差别——**不做"必须高于当前最高价"的校验**：
        /// 各家在密封轮里各写各的，报价可以低于别人（甚至可以很低），
        /// 高低只在 Reveal 之后才见分晓。这正是"密封一轮"的全部含义，
        /// 也是旧版"后出者永远压过先出者"单线加价的解药。
        /// </summary>
        public static bool PlaceSealedBid(FiefAuctionState auction, Clan clan, int amount, bool fromLoan)
        {
            if (auction == null || clan == null || auction.Finalized || amount <= 0) return false;

            var contestant = EnsureContestant(auction, clan);
            contestant.BidAmount = amount;
            contestant.BidFromLoan = fromLoan;

            auction.BidHistory = auction.BidHistory ?? new List<FiefBidEntry>();
            auction.BidHistory.Add(new FiefBidEntry { ClanId = clan.StringId, BidAmount = amount });

            // CurrentBid 在 V2 里只作"当前最高有效出价"的展示与落槌依据；
            // **AI 不再读它**——故它不会像旧版那样把博弈牵回单线加价。
            if (amount > auction.CurrentBid)
            {
                auction.CurrentBid = amount;
                auction.CurrentBidderClanId = clan.StringId;
            }
            return true;
        }

        /// <summary>
        /// 取（或补建）某家族在本场角逐中的席位。
        /// V2 的**拍卖**路径此前并不使用 Contestants（只有"君主留下"的申领路径用），
        /// 故这里按需补建；旧数据里若已有同名席位则复用。
        /// </summary>
        private static FiefContestant EnsureContestant(FiefAuctionState auction, Clan clan)
        {
            auction.Contestants = auction.Contestants ?? new List<FiefContestant>();
            var found = auction.Contestants.FirstOrDefault(c => c.ClanId == clan.StringId);
            if (found == null)
            {
                found = new FiefContestant
                {
                    ClanId = clan.StringId,
                    Weight = clan.Influence,
                    // V2 走密封竞价路径、不经过 `StartContest`，故让位心理价位必须在这里补上——
                    // 少了这一句，桌下交易会因为"心理价位 ＝ 0"被 `TryBribeV2` 直接判死。
                    BuyoutPrice = BuyoutPriceOf(clan, auction),
                };
                auction.Contestants.Add(found);
            }
            // 复用到的旧席位可能建自 `StartContest`（那时还没有出价），心理价位照样要补齐，
            // 否则中途切换开关的存档会带着 0 价席位进桌下。
            if (found.BuyoutPrice <= 0) found.BuyoutPrice = BuyoutPriceOf(clan, auction);
            return found;
        }

        /// <summary>
        /// 公开出价（Reveal）：一次性把各家密封报价摊开写进日志，
        /// 附「诚意倍数 ＝ 出价 / 评估价」——这是君主最终打分的主项，得让人看得见。
        /// 只写一遍（由 <c>auction.RevealLogged</c> 守卫），避免每日重刷。
        /// </summary>
        public static void RevealBids(FiefAuctionState auction)
        {
            if (auction == null) return;

            var ordered = (auction.Contestants ?? new List<FiefContestant>())
                .Where(c => !c.Withdrawn && c.BidAmount > 0)
                .OrderByDescending(c => c.BidAmount)
                .ToList();

            if (ordered.Count == 0)
            {
                RoundtableDiagnostics.Log($"[分封·开价] 「{auction.SettlementName}」评估价 {auction.BasePrice}：无人出价（本场将退回战功第一）");
                return;
            }

            var parts = ordered.Select(c =>
            {
                var clan = FindClan(c.ClanId);
                string name = clan?.Name?.ToString() ?? c.ClanId;
                float ratio = auction.BasePrice > 0 ? (float)c.BidAmount / auction.BasePrice : 0f;
                return $"{name} {c.BidAmount}（诚意 {ratio:0.00}{(c.BidFromLoan ? "·贷款" : "")}）";
            });

            RoundtableDiagnostics.Log($"[分封·开价] 「{auction.SettlementName}」评估价 {auction.BasePrice}｜" + string.Join("｜", parts));
        }

        /// <summary>
        /// 御前会议「催办分封」：把某座城的归属流程**立刻推进一步**（2026-09-10）。
        /// 按当前所处阶段各自推进，省去玩家干等：
        ///   · 尚未定夺处置方式 → 现在就开分封圆桌（跳过 AuctionDelayDays 的等待）；
        ///   · 竞标中 → 提前落槌（把 AuctionEndDay 拉到今天）；
        ///   · 王室持有 → 未满申领期的先放行，再立刻受理申领 / 角逐。
        /// </summary>
        public static void Expedite(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom == null || state == null || auction == null || auction.Finalized) return;

            if (!auction.GrantDecided)
            {
                // 跳过等待，现在就定夺处置方式。
                // 玩家君主的分封圆桌界面由 FiefExpediteUI 先行接管——引擎层不依赖 UI，
                // 能走到这里说明是 AI 君主，按既有偏好直接裁定即可。
                DecideGrantMode(kingdom, state, auction);
                return;
            }

            if (auction.GrantMode == FiefGrantMode.Auction)
            {
                auction.AuctionEndDay = RoundtableEngine.CurrentDay;   // 提前落槌
                FinalizeAuction(kingdom, state, auction);
                return;
            }

            if (auction.GrantMode == FiefGrantMode.KeepByRuler)
            {
                // 未满持有期：把决策日往前挪，使其立刻进入"可接受申领"状态
                if (!IsRequestOpen(auction))
                    auction.GrantDecidedDay = RoundtableEngine.CurrentDay - VassalRequestDelayDays;

                if (!auction.RequestHandled) ResolveContest(kingdom, state, auction);
            }
        }

        /// <summary>免费分封：不收钱，直接易主给目标家族（论功行赏，或批准封臣申领）。</summary>
        /// <paramref name="reason"/> 仅用于给玩家的提示文案，说明这座城是"为什么"到手的。
        public static void GrantFree(Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan target,
            string reason = null)
        {
            if (auction == null || auction.Finalized) return;
            reason ??= Localizer.Get("grant_reason_merit");

            var settlement = FindSettlement(auction.SettlementId);
            if (target?.Leader == null || settlement == null) return;

            try { ChangeOwnerOfSettlementAction.ApplyByDefault(target.Leader, settlement); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.Log($"[分封] 易主失败（{settlement.Name} → {target.Name}）：{ex.Message}");
                return;
            }

            auction.CurrentBid = 0;
            auction.CurrentBidderClanId = target.StringId;
            auction.Finalized = true;

            ApplyFiefAuctionConsequences(kingdom, state, auction, target);

            RoundtableDiagnostics.Log(
                $"[分封] 「{auction.SettlementName}」由 {kingdom?.RulingClan?.Name} 免费分给 {target.Name}"
                + $"（战功第一：{ClanName(auction.TopContributorClanId)}）");

            // 城"莫名其妙多出来"最让人困惑，必须让玩家知道它为什么到手：
            // 是君主论功行赏，还是批准了自家家族的申领——两者都不是凭空冒出来的。
            if (target == Clan.PlayerClan)
            {
                RoundtableDiagnostics.Notify(
                    Localizer.Get("fief_notify_granted_player", kingdom?.RulingClan?.Name, auction.SettlementName, reason));
            }
        }

        /// <summary>
        /// 封臣申领（君主选择"自己留下"之后）：封臣按性格（自我主导＝更在意实利）提出申领，
        /// 由君主定夺——关系够好就给，关系一般则看影响力是否够分量。
        /// 只处理一次（RequestHandled），避免每日重复驳回把不忠刷爆。
        /// </summary>
        public static void ProcessVassalRequests(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan?.Leader == null || state == null || auction == null) return;
            if (auction.Finalized || auction.GrantMode != FiefGrantMode.KeepByRuler) return;

            // 君主既已决定留下，就该真留住一段时间再谈申领——
            // 否则"留下"当天就被申领走，这个分支等于不存在（实测 2 分钟就被拿走了）。
            if (RoundtableEngine.CurrentDay - auction.GrantDecidedDay < VassalRequestDelayDays) return;

            var ruler = kingdom.RulingClan;
            // 不忠越线者**不进申领候选**（2026-09-16 裁定）：他们会因同样的门槛被褫夺，
            // 让其申领只会"获批→次日抄走→再申领"空转。仍可由君主主动恩赐（见 GrantSettlementTo）。
            var wants = kingdom.Clans
                .Where(c => c?.Leader != null && c != ruler && WantsMoreLand(c))
                .ToList();
            var candidates = wants.Where(c => !StateManager.IsDisloyalToClaim(state, c)).ToList();
            if (candidates.Count == 0)
            {
                if (wants.Count > 0)
                    RoundtableDiagnostics.Log(
                        $"[分封] 「{auction.SettlementName}」无人可申领："
                        + $"{wants.Count} 家有意向者均已不忠越线");
                return;
            }

            // 申领排序：战功第一优先（论功行赏），其次才是影响力
            var applicant = candidates
                .OrderBy(c => c.StringId == auction.TopContributorClanId ? 0 : 1)
                .ThenByDescending(c => c.Influence)
                .FirstOrDefault();
            if (applicant == null) return;

            auction.RequestHandled = true;

            int rel = applicant.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed
                            || applicant.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] {applicant.Name} 申领「{auction.SettlementName}」获批"
                    + $"（与君主关系 {rel}，门槛 {needed}）");
                GrantFree(kingdom, state, auction, applicant, Localizer.Get("grant_reason_approved_claim"));
            }
            else
            {
                AddDisloyalty(state, applicant.StringId, 1f, "fief_reason_claim_rejected");
                RoundtableDiagnostics.Log(
                    $"[分封] {applicant.Name} 申领「{auction.SettlementName}」被驳回"
                    + $"（与君主关系 {rel}，门槛 {needed}）—— 君主暂不松手");
            }
        }

        /// <summary>荣誉型竞争者主动让位所需的关系（与领跑者）。</summary>
        private const int YieldRelation = 30;

        /// <summary>收买价相对城池评估价的比例（狡诈型愿为钱让位）。</summary>
        private const float BuyoutPriceRatio = 0.6f;

        /// <summary>角逐者人数上限：再多会议界面就翻不完了。</summary>
        private const int MaxContestants = 5;

        /// <summary>
        /// "荣誉型"的立场画像（变更案 v1.3.0）：重名节、轻算计。
        /// 超我 0.60 / 本我 0.25 / 自我 0.15，参数顺序同 IndexWeights.Normalize：(本我, 自我, 超我)。
        /// </summary>
        private static readonly IndexWeights HonorStance = IndexWeights.Normalize(0.25f, 0.15f, 0.60f);

        /// <summary>
        /// "荣誉型"的立场画像 · **五特质版**（变更案 v1.5.0）：重名节、轻算计。
        ///
        /// 与 3 维 <see cref="HonorStance"/> 的关键区别是**把超我三支拉开了**：
        ///   荣誉 0.30 &gt; 仁慈 0.20 &gt; 慷慨 0.10。3 维版只能说一句笼统的"超我 0.60"，
        ///   于是"重名节"和"滥好人"被判成同一种人——本变更要修的正是这一点。
        /// 参数顺序同 <see cref="TraitProfile.Normalize"/>：(勇武, 算计, 荣誉, 仁慈, 慷慨)。
        /// </summary>
        private static readonly TraitProfile HonorStanceTrait =
            TraitProfile.Normalize(0.25f, 0.15f, 0.30f, 0.20f, 0.10f);

        /// <summary>该家族是否"荣誉型"（超我主导）：不吃收买，但会给关系好的领跑者让位。</summary>
        public static bool IsHonorable(Clan clan)
        {
            if (clan == null) return false;

            // ── 五特质画像轨（变更案 v1.5.0，双轨并行 · 总开关）──────────────────────
            // 优先级最高：本开关开启时领主决策线整体走五维，不再看 v1.3.0 那个 3 维决策模块开关。
            // 判据与 3 维决策模块轨同构——只是点积换成 5 维、中性线换成 1/5。
            if (RoundtableSettings.Instance?.TraitProfileEnabled == true)
            {
                var profile = RoundtableEngine.GetClanTraitProfile(clan);
                float affinity = DecisionModule.Score(
                    profile.Spread(DraftGenerator.DecisionSpreadFactor), HonorStanceTrait);
                bool honorable = affinity > DecisionModule.TraitNeutralBase;

                // 埋点：写出契合度与**三维轨**的结论，供 `grep "决策·荣誉"` 统计
                // "本变更把多少家族的荣誉型判定改掉了"（变更案 §四·4.6）。
                var legacy = RoundtableEngine.GetClanTraitWeights(clan);
                RoundtableDiagnostics.LogTraitProfileSwitchOnce();
                RoundtableDiagnostics.Log(
                    $"[决策·荣誉] {clan.Name}性格{profile} 契合={affinity:F4}"
                    + $" → 五维轨={(honorable ? "荣誉型" : "非荣誉型")}"
                    + $"（三维轨={(legacy.Super > legacy.Ego ? "荣誉型" : "非荣誉型")}）");

                return honorable;
            }

            var traits = RoundtableEngine.GetClanTraitWeights(clan);

            // ── 决策模块轨（变更案 v1.3.0，双轨并行 · 实验轨）────────────────────────
            // 旧轨是一条裸比较 `Super > Ego`：与家族提案、国情倾向的口径不统一，
            //   也没有走决策侧的离差放大，所以"量纲补偿是否到位"会直接影响该判定的准头。
            // 新轨改用统一的决策模块：与"荣誉立场"的契合度高于中性线即为荣誉型，
            //   超我量纲由同一套 Spread 统一处理，不再各处各写一条裸比较。
            if (RoundtableSettings.Instance?.DecisionModuleEnabled == true)
            {
                float affinity = DecisionModule.Score(
                    traits.Spread(DraftGenerator.DecisionSpreadFactor), HonorStance);
                bool honorable = affinity > DecisionModule.NeutralBase;

                // 埋点（2026-09-15 补）：同协防——写出契合度与新旧轨各自的结论，
                // 供 `grep "决策·荣誉"` 统计"新轨把多少家族的荣誉型判定改掉了"。
                RoundtableDiagnostics.LogDecisionModuleSwitchOnce();
                RoundtableDiagnostics.Log(
                    $"[决策·荣誉] {clan.Name}性格{traits} 契合={affinity:F4}"
                    + $" → 新轨={(honorable ? "荣誉型" : "非荣誉型")}"
                    + $"（旧轨={(traits.Super > traits.Ego ? "荣誉型" : "非荣誉型")}）");

                return honorable;
            }

            // 旧轨：不改动
            return traits.Super > traits.Ego;
        }

        /// <summary>
        /// 可被收买的心理价位；返回 0 表示"给多少都不让"。
        ///   · 荣誉型（超我主导）不吃收买；
        ///   · 与买方有仇时也不让——私人恩怨高于利益。
        /// </summary>
        public static int BuyoutPriceOf(Clan clan, FiefAuctionState auction, Clan buyer = null)
        {
            if (IsHonorable(clan)) return 0;
            if (buyer != null && RoundtableEngine.AreRivals(clan, buyer)) return 0;
            return (int)((auction?.BasePrice ?? 0) * BuyoutPriceRatio);
        }

        /// <summary>
        /// 展开角逐：把所有想要这座城的封臣都列为竞争者——**利益是要争取的**，
        /// 玩家想要，其他封臣同样想要，只留一个申领者是不真实的。
        /// 竞争力 = 影响力 + 战功第一加成，据此排出领跑者。
        /// </summary>
        public static void StartContest(Kingdom kingdom, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || auction == null || auction.ContestStarted) return;

            // V2：密封轮已用 `EnsureContestant` 建好**带出价**的名单，此处若继续往下走会
            // `Contestants.Clear()` 重建、把已投的密封报价全部丢掉（角逐会议那条路也会调到这里）。
            // 判据取"是否已有出价"而非开关——这样中途切换开关的存档也安全。
            if (auction.Contestants != null && auction.Contestants.Any(c => c.BidAmount > 0)) return;

            auction.ContestStarted = true;
            auction.Contestants ??= new List<FiefContestant>();
            auction.Contestants.Clear();

            foreach (var clan in kingdom.Clans)
            {
                if (clan?.Leader == null || clan == kingdom.RulingClan) continue;
                if (!WantsMoreLand(clan)) continue;

                auction.Contestants.Add(new FiefContestant
                {
                    ClanId = clan.StringId,
                    Weight = clan.Influence + (clan.StringId == auction.TopContributorClanId ? 500f : 0f),
                    BuyoutPrice = BuyoutPriceOf(clan, auction),
                });
            }

            // **2026-09-28（用户口径）**：影响力排序本身没问题（**大家族优先拿地、小家族后置**），
            // **唯一需要真正优先的是"无地家族"** ⇒ 0 封地者**一律先占名单**，余额再按权重补齐。
            // （动机：新立族走**钱轨**时"只有钱、没有地"，影响力≈0 ⇒ 旧口径下连参选名单都进不去；
            //   本日另一处同口径的修复见 `FiefCouncilUI.GrantCandidates`（受封名单"无地者排最前"）。）
            var landlessIds = new HashSet<string>(kingdom.Clans
                .Where(c => c?.Leader != null && c != kingdom.RulingClan && (c.Fiefs?.Count ?? 0) == 0)
                .Select(c => c.StringId));

            auction.Contestants = auction.Contestants
                .OrderByDescending(c => landlessIds.Contains(c.ClanId))
                .ThenByDescending(c => c.Weight)
                .Take(MaxContestants)
                .ToList();
        }

        /// <summary>
        /// 角逐结算：**先做利益交换，再由君主定夺**。
        ///   · 狡诈型（自我主导）→ 给钱就退出；
        ///   · 荣誉型（超我主导）→ 不吃收买，但与领跑者关系够好会主动让位（人情）。
        /// 玩家的取舍在 `FiefContestUI` 里完成，这里只处理 AI 之间的交换。
        /// </summary>
        public static void ResolveContest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || state == null || auction == null) return;
            if (auction.Finalized) return;

            StartContest(kingdom, auction);

            var playerClan = Clan.PlayerClan;
            var contenders = auction.Contestants.Where(c => !c.Withdrawn).ToList();

            if (contenders.Count > 1)
            {
                var leaderClan = FindClan(contenders[0].ClanId);

                foreach (var c in contenders.Skip(1).ToList())
                {
                    if (c.ClanId == playerClan?.StringId) continue;   // 玩家由角逐会议决定
                    var clan = FindClan(c.ClanId);
                    if (clan?.Leader == null || leaderClan?.Leader == null) continue;

                    int rel = clan.Leader.GetRelation(leaderClan.Leader);

                    // 同派系：让自家人上位——集团利益优先于个人得失
                    if (RoundtableEngine.SameFaction(state, clan, leaderClan))
                    {
                        c.Withdrawn = true;
                        c.WithdrawReason = Localizer.Get("fief_withdraw_same_faction", leaderClan.Name);
                        RoundtableDiagnostics.Log(
                            $"[分封] {clan.Name} 与 {leaderClan.Name} 同属一派，"
                            + $"主动退出「{auction.SettlementName}」角逐");
                        continue;
                    }

                    // 关系够好：先讲人情（荣誉型尤其如此）
                    if (rel >= YieldRelation)
                    {
                        c.Withdrawn = true;
                        c.WithdrawReason = Localizer.Get("fief_withdraw_relation", leaderClan.Name, rel);
                        RoundtableDiagnostics.Log(
                            $"[分封] {clan.Name} 与 {leaderClan.Name} 关系甚好（{rel}），"
                            + $"主动退出「{auction.SettlementName}」角逐");
                        continue;
                    }

                    // 死对头：给多少钱都不让位（私人恩怨高于利益）
                    if (RoundtableEngine.AreRivals(clan, leaderClan)) continue;

                    // 狡诈、且领跑者付得起：收买
                    if (c.BuyoutPrice > 0 && CanAfford(leaderClan, c.BuyoutPrice))
                    {
                        leaderClan.Leader.ChangeHeroGold(-c.BuyoutPrice);
                        clan.Leader.ChangeHeroGold(c.BuyoutPrice);
                        c.Withdrawn = true;
                        c.WithdrawReason = Localizer.Get("fief_withdraw_buyout", leaderClan.Name, c.BuyoutPrice);
                        RoundtableDiagnostics.Log(
                            $"[分封] {leaderClan.Name} 以 {c.BuyoutPrice} 第纳尔收买 {clan.Name}，"
                            + $"后者退出「{auction.SettlementName}」角逐");
                    }
                }
            }

            GrantToBest(kingdom, state, auction);
        }

        // ── 变更案 v1.4.0 §4.4：桌下交易（P2 · 双向收买 + 私盟让位 + 提价）─────────

        /// <summary>
        /// 玩家（家族）是不是本场角逐的**在场角逐者**：有席位、未退出、且真的出过价。
        /// 桌上没出价＝没上桌，谈不上桌下让位——故与 <see cref="ResolveBackroomV2"/> 的在场口径一致。
        /// </summary>
        public static bool PlayerInAuctionV2(FiefAuctionState auction)
        {
            var playerClan = Clan.PlayerClan;
            if (auction?.Contestants == null || playerClan == null) return false;
            return auction.Contestants.Any(c => c.ClanId == playerClan.StringId
                                                && !c.Withdrawn && c.BidAmount > 0);
        }

        /// <summary>
        /// 桌下交易收口（变更案 v1.4.0 §4.4 · P2）：**双向收买 + 私盟让位 + 提价**。
        ///
        /// 与旧 <see cref="ResolveContest"/> 的差别（病灶 3 / 4 的药）：
        ///   · 排序口径由 `Weight`（影响力）换成 `BidAmount`（真金白银）——桌上出的价才是实力；
        ///   · 交易不再只由领跑者单向收买：**任一出价更高者都可向任一更低者出价**（外层＝让位者、
        ///     内层遍历所有比他高的人，故"第 3 名收买第 4 名"这类组合自然成立）；
        ///   · 新增「私盟让位」（`HasPact`）与「提价」自由变量（见 <see cref="TryBribeV2"/>）；
        ///   · **不落槌**——落槌归 Decide 段 <see cref="FinalizeAuction"/>，桌下只做交易。
        ///
        /// 幂等：进入即置 `BackroomDone`，故"每日 tick 直接跑完"与"先弹角逐会议、玩家回调"
        /// 两条路径都**恰好收口一次**。
        /// </summary>
        public static void ResolveBackroomV2(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan == null || state == null || auction == null) return;
            if (auction.Finalized || auction.BackroomDone) return;

            auction.BackroomDone = true;

            var playerClan = Clan.PlayerClan;

            // 只在**有出价的在场上**之间交易：没出价的人根本没上桌。
            var active = (auction.Contestants ?? new List<FiefContestant>())
                .Where(c => !c.Withdrawn && c.BidAmount > 0)
                .OrderByDescending(c => c.BidAmount)
                .ToList();
            if (active.Count < 2) return;

            for (int i = 1; i < active.Count; i++)
            {
                var seller = active[i];
                if (seller.Withdrawn) continue;

                var sellerClan = FindClan(seller.ClanId);
                if (sellerClan?.Leader == null) continue;

                // 玩家由角逐会议自己取舍（§九-4：Reveal 后不给追加出价，玩家在会议里已表态）
                if (sellerClan.StringId == playerClan?.StringId) continue;

                for (int j = 0; j < i; j++)
                {
                    var buyer = active[j];
                    if (buyer.Withdrawn) continue;

                    var buyerClan = FindClan(buyer.ClanId);
                    if (buyerClan?.Leader == null) continue;

                    // 玩家做买方时**绝不代他出钱**（与"不代玩家出价"同一原则）：玩家买谁，
                    // 只认角逐会议里他自己勾的那几笔（那些已在 OnConfirm 里执行过）。
                    // 少了这道守卫，引擎会替玩家掏钱买下他没点过的人——花的是玩家的钱。
                    if (buyerClan.StringId == playerClan?.StringId) continue;

                    // 命中即短路：同一个让位者只可能被"一家"买走
                    if (TryYieldingV2(state, auction, buyer, buyerClan, seller, sellerClan)) break;
                }
            }
        }

        /// <summary>
        /// 让某一对（买方出价更高）成交。规则表见 §4.4，按序短路：
        ///   同派系 → 免费让位｜私盟 → 免费让位｜死对头 → 不让｜荣誉型且关系够好 → 人情让位｜其余 → 收买。
        /// </summary>
        private static bool TryYieldingV2(KingdomState state, FiefAuctionState auction,
            FiefContestant buyer, Clan buyerClan, FiefContestant seller, Clan sellerClan)
        {
            // ① 同派系：集团利益优先于个人得失
            if (RoundtableEngine.SameFaction(state, sellerClan, buyerClan))
                return WithdrawV2(auction, seller, sellerClan,
                    Localizer.Get("fief_withdraw_same_faction", buyerClan.Name), $"与 {buyerClan.Name} 同属一派");

            // ② 私盟：一纸盟约换一次让位（§4.4 新增，修病灶 4 的私盟部分）
            if (RoundtableEngine.HasPact(state, sellerClan, buyerClan))
                return WithdrawV2(auction, seller, sellerClan,
                    Localizer.Get("fief_withdraw_pact", buyerClan.Name), $"与 {buyerClan.Name} 有私盟");

            // ③ 死对头：给多少钱都不让——私人恩怨高于利益
            if (RoundtableEngine.AreRivals(sellerClan, buyerClan)) return false;

            // ④ 荣誉型且与买方关系够好：先讲人情
            int rel = sellerClan.Leader.GetRelation(buyerClan.Leader);
            if (IsHonorable(sellerClan) && rel >= YieldRelation)
                return WithdrawV2(auction, seller, sellerClan,
                    Localizer.Get("fief_withdraw_relation", buyerClan.Name, rel),
                    $"与 {buyerClan.Name} 关系甚好（{rel}）");

            // ⑤ 其余（狡诈型）：给钱就退
            return TryBribeV2(auction, buyer, buyerClan, seller, sellerClan);
        }

        /// <summary>记一次让位并写日志（两个免费让位分支共用）。</summary>
        private static bool WithdrawV2(FiefAuctionState auction, FiefContestant c, Clan clan,
            string reason, string logWord)
        {
            c.Withdrawn = true;
            c.WithdrawReason = reason;
            RoundtableDiagnostics.Log(
                $"[分封·桌下] {clan.Name} {logWord}，退出「{auction.SettlementName}」角逐");
            return true;
        }

        /// <summary>
        /// 收买（§4.4，**提价自由变量所在**）：
        ///   开局**压价**（心理价位 × <see cref="BribeOpenRatio"/>，低于心理价位 ⇒ 必被拒），
        ///   其后每轮 × <see cref="RaiseStepRatio"/>，最多提价 <see cref="MaxRaiseRounds"/> 次；
        ///   全程受买方**自己的钱包**硬约束——可动用 ＝（资金 − 自己那笔出价）× <see cref="MaxBribeShareRatio"/>，
        ///   因为出价那笔钱是要交给君主的，不能挪去收买。
        ///
        /// 逐轮写日志（验收口径 5：`offer` 递增且每次 ≤ 可动用上限，可 grep 复核）。
        /// </summary>
        private static bool TryBribeV2(FiefAuctionState auction, FiefContestant buyer, Clan buyerClan,
            FiefContestant seller, Clan sellerClan)
        {
            int ask = seller.BuyoutPrice;   // 心理价位；0 ＝ 不可收买（荣誉型已在 ④ 分流，其余是死对头）
            if (ask <= 0) return false;

            // **经济轴立场兑现（④-1）**（**2026-09-27 派系立场体系** · 开关默认关）：
            //   **功绩派**（经济轴 −1）主张"**按战功分地**"⇒ **拒绝用钱买让位**——收买等于把分地规则卖了。
            //   这是"派系立场真的会挡你的路"的第一个落点（比抽象加成更容易被玩家感知）。
            if (RoundtableEngine.IsMeritStance(sellerClan))
            {
                RoundtableDiagnostics.Log(
                    $"[分封·桌下] {buyerClan.Name} 想收买 {sellerClan.Name}（心理价位 {ask}），"
                    + "但后者属**功绩派**（按战功分地）⇒ **拒绝收买**，谈崩");
                return false;
            }

            int budget = BribeBudgetV2(buyerClan, buyer);
            if (budget <= 0) return false;

            int offer = Math.Max(1, (int)(ask * BribeOpenRatio));
            for (int round = 0; round <= MaxRaiseRounds; round++)
            {
                if (round > 0) offer = Math.Max(1, (int)(offer * RaiseStepRatio));
                if (offer > budget) offer = budget;   // 钱包硬约束：出不起就到此为止

                if (offer >= ask)
                {
                    buyerClan.Leader.ChangeHeroGold(-offer);
                    sellerClan.Leader.ChangeHeroGold(offer);
                    seller.Withdrawn = true;
                    seller.YieldOffer = offer;
                    seller.WithdrawReason = Localizer.Get("fief_withdraw_buyout", buyerClan.Name, offer);
                    RoundtableDiagnostics.Log(
                        $"[分封·桌下] {buyerClan.Name} 提价至 {offer} 第纳尔收买 {sellerClan.Name}"
                        + $"（提价 {round} 轮，可动用上限 {budget}），后者退出「{auction.SettlementName}」角逐");
                    return true;
                }

                RoundtableDiagnostics.Log(
                    $"[分封·桌下] {buyerClan.Name} 向 {sellerClan.Name} 出价 {offer}"
                    + $"（心理价位 {ask}，可动用上限 {budget}）被拒"
                    + (round < MaxRaiseRounds ? "——提价再试" : "——谈崩，不再提价"));

                if (offer >= budget) break;   // 已顶到钱包上限，再提也无钱可付
            }
            return false;
        }

        /// <summary>
        /// 买方可动用的收买资金 ＝（家族资金 − 自己那笔出价）× <see cref="MaxBribeShareRatio"/>。
        /// 抽成独立函数是为了让"玩家侧看到的价格"与"AI 实际能出的钱"**同一口径**，
        /// 否则界面报得出的数、引擎付不出，玩家会觉得被骗。
        /// </summary>
        public static int BribeBudgetV2(Clan clan, FiefContestant buyer)
            => clan == null ? 0 : (int)Math.Max(0, (clan.Gold - (buyer?.BidAmount ?? 0)) * MaxBribeShareRatio);

        /// <summary>
        /// 玩家作为让位者时，买方（出价最高的非玩家角逐者）**经提价后愿付的最终让位费**；
        /// 0 ＝ 谈不成（对方付不出 / 玩家不可被收买 / 玩家没上桌）。
        ///
        /// 为什么给"最终价"而不是"首轮压价"：玩家侧一次勾选即成交、没有逐轮讨价还价的交互
        /// （§九-4：Reveal 后不给玩家追加出价机会），故须把引擎侧的提价过程折算成一个确定数字——
        /// 玩家看到的才是"点头就能拿到的钱"。口径与 AI 侧的 <see cref="TryBribeV2"/> 共用常量，
        /// 不会出现"界面一套、引擎另一套"。
        /// </summary>
        public static int PlayerYieldOfferV2(FiefAuctionState auction)
        {
            var playerClan = Clan.PlayerClan;
            if (auction == null || playerClan?.Leader == null) return 0;

            var mine = auction.Contestants?.FirstOrDefault(c => c.ClanId == playerClan.StringId);
            if (mine == null || mine.Withdrawn || mine.BidAmount <= 0) return 0;

            // 买方 ＝ 出价最高的在场上：桌上出的价高，才有资格在桌下买人
            var buyer = (auction.Contestants ?? new List<FiefContestant>())
                .Where(c => !c.Withdrawn && c.BidAmount > mine.BidAmount)
                .OrderByDescending(c => c.BidAmount)
                .FirstOrDefault();
            var buyerClan = buyer != null ? FindClan(buyer.ClanId) : null;
            if (buyerClan?.Leader == null) return 0;

            // 死对头：给多少钱都不让（与 AI 侧同一口径）
            if (RoundtableEngine.AreRivals(playerClan, buyerClan)) return 0;

            int ask = BuyoutPriceOf(playerClan, auction, buyerClan);
            if (ask <= 0) return 0;

            int budget = BribeBudgetV2(buyerClan, buyer);
            if (budget <= 0) return 0;

            int offer = Math.Max(1, (int)(ask * BribeOpenRatio));
            for (int round = 0; round <= MaxRaiseRounds; round++)
            {
                if (round > 0) offer = Math.Max(1, (int)(offer * RaiseStepRatio));
                if (offer > budget) offer = budget;
                if (offer >= ask) return offer;
                if (offer >= budget) return 0;
            }
            return 0;
        }

        /// <summary>
        /// 君主在剩下的竞争者里定夺：以竞争力（战功 + 影响力）为主，与自己的关系作加成。
        /// 无人竞争时退回战功第一（论功行赏），保证城不悬空。
        /// </summary>
        private static void GrantToBest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            var ruler = kingdom.RulingClan;
            // 不忠越线者不进候选（2026-09-16 裁定）：他们拿到的城次日就会被同一门槛褫夺，纯属白忙
            var remaining = auction.Contestants
                .Where(c => !c.Withdrawn)
                .Select(c => new { Contestant = c, Clan = FindClan(c.ClanId) })
                .Where(x => x.Clan?.Leader != null && !StateManager.IsDisloyalToClaim(state, x.Clan))
                .ToList();

            Clan winner = null;
            if (remaining.Count > 0)
            {
                var best = remaining
                    .OrderByDescending(x => x.Contestant.Weight
                        + (ruler?.Leader != null ? x.Clan.Leader.GetRelation(ruler.Leader) * 2f : 0f))
                    .First();
                winner = best.Clan;
            }

            // 兜底也走"忠诚候选"：否则不忠者照样能顺着这条后门把城拿走
            if (winner == null) winner = FirstLoyalCandidate(kingdom, state, auction);
            if (winner == null)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 「{auction.SettlementName}」无可受封者（角逐者均不忠越线），由王室暂持");
                return;
            }

            GrantFree(kingdom, state, auction, winner, Localizer.Get("grant_reason_contest_win"));
        }

        /// <summary>该城是否已进入"可接受封臣申领"的时点（君主留下满 VassalRequestDelayDays 天）。</summary>
        public static bool IsRequestOpen(FiefAuctionState auction)
            => auction != null && !auction.Finalized
               && auction.GrantMode == FiefGrantMode.KeepByRuler
               && RoundtableEngine.CurrentDay - auction.GrantDecidedDay >= VassalRequestDelayDays;

        /// <summary>玩家申领所需的关系门槛，供 UI 显示"还差多少"（与 AI 封臣同一口径）。</summary>
        public static int PlayerRequestRelationNeeded(Kingdom kingdom)
        {
            var ruler = kingdom?.RulingClan;
            if (ruler?.Leader == null) return 0;
            return RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
        }

        /// <summary>
        /// 玩家（作为封臣）主动申领一座被君主留下的城。
        /// 审批口径与 AI 封臣**完全一致**（关系门槛 + 影响力），差别只在结果要显式告知玩家——
        /// 城"莫名其妙到手/没到手"最让人困惑，理由必须讲清楚。
        /// </summary>
        public static void ProcessPlayerRequest(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (kingdom?.RulingClan?.Leader == null || state == null || auction == null) return;
            if (auction.Finalized || auction.GrantMode != FiefGrantMode.KeepByRuler) return;

            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) return;

            auction.RequestHandled = true;
            auction.PlayerRequestAsked = true;

            // 不忠越线：君主不再受理申领。先置 RequestHandled 再拒绝——
            // 否则每日 tick 会把同一条提示反复糊到玩家脸上。
            // 此处**不再加不忠**：资格都不给了，再记一笔只是把人往死里推。
            if (StateManager.IsDisloyalToClaim(state, playerClan))
            {
                float disloyalty = StateManager.GetDisloyalty(state, playerClan);
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」被拒：不忠 {disloyalty:0.0}"
                    + $" ≥ {StateManager.DisloyaltyFiefThreshold:0.0}，已失申领资格");
                RoundtableDiagnostics.Notify(Localizer.Get("fief_notify_claim_blocked_disloyal",
                    disloyalty.ToString("0.0")));
                return;
            }

            var ruler = kingdom.RulingClan;
            int rel = playerClan.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed
                            || playerClan.Influence >= ruler.Influence * GrantInfluenceRatio;

            if (approved)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」获批（与君主关系 {rel}，门槛 {needed}）");
                GrantFree(kingdom, state, auction, playerClan, Localizer.Get("grant_reason_approved_claim"));
            }
            else
            {
                AddDisloyalty(state, playerClan.StringId, 1f, "fief_reason_claim_rejected");
                RoundtableDiagnostics.Log(
                    $"[分封] 玩家申领「{auction.SettlementName}」被驳回（与君主关系 {rel}，门槛 {needed}）");
                RoundtableDiagnostics.Notify(
                    Localizer.Get("fief_notify_claim_rejected", ruler.Name, auction.SettlementName, rel, needed));
            }
        }

        /// <summary>
        /// 申领获批所需的关系门槛，按君主的慷慨度分档：慷慨者好说话（20）、中性 40、吝啬者难说话（60）。
        /// 此前固定为 10，而 Bannerlord 里封臣与君主的关系普遍为正——
        /// 实测 33/37/100 全部通过、驳回一次都没发生，"以国王意见为准"形同虚设。
        /// </summary>
        private static int RequiredRelation(int preference)
            => preference > 0 ? 20 : (preference < 0 ? 60 : 40);

        /// <summary>
        /// "重实利"的立场画像 · **五特质版**（变更案 v1.5.0）：算计高于其余四支。
        /// 对应 3 维轨里那条裸比较 `Ego &gt;= Super`（"自我主导"）的语义，但改由决策模块统一打分，
        /// 不再各处各写一条裸比较（代码规范 §五"决策走单一出口"）。
        /// </summary>
        private static readonly TraitProfile LandHungerStance =
            TraitProfile.Normalize(0.15f, 0.40f, 0.15f, 0.15f, 0.15f);

        /// <summary>
        /// 该家族是否想要更多领地：自我主导（重实利）且封地尚不算多。
        ///
        /// 3 维轨是一条**裸比较** `Ego &gt;= Super`——它既没有走决策模块，也没有施加决策侧的离差放大，
        /// 与族性诊断、家族提案的口径不统一（正是"同一条判定两处各写一遍"的漂移源，变更案 §二·2.3 L5）。
        /// 五维轨统一收拢到决策模块：与"重实利"立场的契合度高于中性线（1/5）即为想要。
        /// </summary>
        private static bool WantsMoreLand(Clan clan)
        {
            int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
            if (fiefs >= MaxFiefsForBid) return false;    // 已有大片领地：不再贪求

            if (RoundtableSettings.Instance?.TraitProfileEnabled == true)
            {
                var profile = RoundtableEngine.GetClanTraitProfile(clan);
                float affinity = DecisionModule.Score(
                    profile.Spread(DraftGenerator.DecisionSpreadFactor), LandHungerStance);
                bool wants = affinity > DecisionModule.TraitNeutralBase;

                var legacy = RoundtableEngine.GetClanTraitWeights(clan);
                RoundtableDiagnostics.LogTraitProfileSwitchOnce();
                RoundtableDiagnostics.Log(
                    $"[决策·参拍] {clan.Name}性格{profile} 契合={affinity:F4}"
                    + $" → 五维轨={(wants ? "参拍" : "不参拍")}"
                    + $"（三维轨={(legacy.Ego >= legacy.Super ? "参拍" : "不参拍")}）");

                return wants;
            }

            var traits = RoundtableEngine.GetClanTraitWeights(clan);
            return traits.Ego >= traits.Super;
        }

        /// <summary>
        /// 城池评估价 = 年收入 × 3。
        /// 年收入按据点类型粗估（城市 > 城堡 > 村镇）——未采用繁荣度等细粒度数值，
        /// 是因为它们挂在 Town 上且随版本变动；评估价只用于竞标锚点，精度不影响博弈。
        /// </summary>
        public static int EstimatePrice(Settlement settlement)
        {
            float yearlyIncome = settlement.IsTown ? 1000f : (settlement.IsCastle ? 600f : 250f);
            return (int)(yearlyIncome * BasePriceYears);
        }

        /// <summary>
        /// 战功排名（2026-09-16 改为**真实战功**）。
        ///
        /// 旧口径是「家族影响力排序」，注释里自认"真实战功需挂原生战斗事件统计（P2 后续可换）"。
        /// 后果是**"参战"这个行为在系统里根本不存在**：榜单只看 `Clan.Influence`，
        /// 影响力最高的君主永远是"战功第一"——实测日志里各国皆是
        /// （`战功第一：珀特洛斯`/`戴·梅罗克`/`科穆诺斯`，全是君主）。
        /// 玩家"带军团攻城"打生打死，论功行赏却永远轮不到他。
        ///
        /// 现优先取 <see cref="WarMeritTracker"/> 记下的**该城上一场据点战的真实贡献**；
        /// 只有查无战功时才回落到影响力——"外交移交 / 叛变 / 读档丢失"这些非战斗易主本就没有战功，
        /// 此时用影响力兜底，避免分封因榜单为空而卡死。
        /// </summary>
        public static List<string> RankContributors(Kingdom kingdom, Settlement settlement)
        {
            if (kingdom == null) return new List<string>();

            var byMerit = WarMeritTracker.RankByMerit(kingdom, settlement);
            if (byMerit.Count > 0) return byMerit;

            // 兜底：非战斗易主（无战功可查）→ 沿用影响力口径
            return kingdom.Clans
                .Where(c => c?.Leader != null)
                .OrderByDescending(c => c.Influence)
                .Take(5)
                .Select(c => c.StringId)
                .ToList();
        }

        /// <summary>是否负担得起（Clan.Gold 只读，扣款走 Hero.ChangeHeroGold）。</summary>
        public static bool CanAfford(Clan clan, int amount)
            => clan != null && clan.Gold >= amount;

        /// <summary>出价：必须高于当前价，且家族负担得起（不足请先申请军功贷款）。</summary>
        public static bool PlaceBid(FiefAuctionState auction, Clan clan, int amount)
        {
            if (auction == null || clan == null || auction.Finalized) return false;
            if (amount <= auction.CurrentBid) return false;
            if (!CanAfford(clan, amount)) return false;

            auction.CurrentBid = amount;
            auction.CurrentBidderClanId = clan.StringId;
            auction.BidHistory ??= new List<FiefBidEntry>();
            auction.BidHistory.Add(new FiefBidEntry
            {
                ClanId = clan.StringId,
                BidAmount = amount,
            });
            return true;
        }

        /// <summary>
        /// 申请军功贷款：钱记在族长身上（Clan.Gold 只读），并登记还款计划。
        /// </summary>
        public static bool ApplyFiefLoan(KingdomState state, Clan clan, FiefAuctionState auction, int loanAmount)
        {
            if (state == null || clan?.Leader == null || auction == null || loanAmount <= 0) return false;

            state.ActiveLoans ??= new List<FiefLoanRecord>();
            state.ActiveLoans.Add(new FiefLoanRecord
            {
                ClanId = clan.StringId,
                SettlementId = auction.SettlementId,
                LoanAmount = loanAmount,
                RepaidAmount = 0,
                StartDay = RoundtableEngine.CurrentDay,
                TermDays = LoanTermDays,
                InterestRate = LoanInterestRate,
            });

            clan.Leader.ChangeHeroGold(loanAmount);
            RoundtableDiagnostics.Log($"[分封] {clan.Name} 申请军功贷款 {loanAmount}（年利率 {LoanInterestRate:P0}）");
            return true;
        }

        /// <summary>
        /// 结算竞标：**先易主、成功后才扣款与结算后果**（事务顺序，2026-09-11 审核修正）。
        ///
        /// 旧实现在开头就置 `Finalized = true` 并先扣中标款，之后才尝试易主且失败仅记日志——
        /// 结果是**中标者付了钱、背上不忠后果，城却没易主**（状态不一致，且无人再接续）。
        /// 现在：易主是会失败的外部动作，排在第一位；失败则不落定、不扣款、不记后果，
        /// 让该城留在待处置表里由后续 tick 重试（**绝不出现"付了钱没得到城"**）。
        /// </summary>
        public static void FinalizeAuction(Kingdom kingdom, KingdomState state, FiefAuctionState auction)
        {
            if (auction == null || auction.Finalized) return;

            var winner = FindClan(auction.CurrentBidderClanId);
            // 无人出价：归战功第一（军功优先，避免城池悬空）
            if (winner == null) winner = FindClan(auction.TopContributorClanId);
            if (winner == null)
            {
                auction.Finalized = true;   // 无人可授：落定作废（否则每日重试无意义）
                RoundtableDiagnostics.Log($"[分封] 「{auction.SettlementName}」无人可授，处置作废");
                return;
            }

            var settlement = FindSettlement(auction.SettlementId);
            if (settlement == null || winner.Leader == null)
            {
                auction.Finalized = true;
                RoundtableDiagnostics.Log(
                    $"[分封] 「{auction.SettlementName}」无处可授（据点或得主已失效），处置作废");
                return;
            }

            // ① 易主（会失败的一步先做）
            try
            {
                ChangeOwnerOfSettlementAction.ApplyByDefault(winner.Leader, settlement);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 易主失败（{settlement.Name} → {winner.Name}）：{ex.Message}"
                    + "；不扣款、不记后果，留待后续重试");
                return;   // **不置 Finalized**：留在待处置表里重试，避免钱付了城没到手
            }

            // ② 易主已成事实，此时才扣款、落定、结算后果
            if (auction.CurrentBid > 0) winner.Leader.ChangeHeroGold(-auction.CurrentBid);
            auction.Finalized = true;
            ApplyFiefAuctionConsequences(kingdom, state, auction, winner);

            RoundtableDiagnostics.Log(
                $"[分封] 「{auction.SettlementName}」由 {winner.Name} 以 {auction.CurrentBid} 第纳尔拍得"
                + $"（评估价 {auction.BasePrice}，战功第一：{ClanName(auction.TopContributorClanId)}）");
        }

        /// <summary>
        /// 分封结果对不忠值的影响（变更案 §2.4，2026-09-16 修订）：
        ///   ① **立功降不忠**：战功第一额外 −2（参战时的 −1 已在 <see cref="WarMeritTracker"/> 给过，合计 −3）；
        ///   ② 战功第一未获城 +3；战功第二/三未获城 +1；未参战却拍得城池 +2。
        ///
        /// **2026-09-16 两处修正（玩家反馈"死亡循环"）**：
        ///   · **失格者不再叠加"未获城"**。不忠越线者已被排除在分封候选之外（见 `IsDisloyalToClaim` 的资格收口），
        ///     此时再记一笔"战功第一却未获城"，等于"因失格而落选、又因落选而加罪"——
        ///     与被褫夺封地的 −3 恰好抵消（−3 +3 = 净 0），分数被**永久锁死在门槛上**：
        ///     每轮抄家后立刻回弹，正是玩家实测的"一周被抄一次、永不脱身"。
        ///   · **君主不记**。他把城留下本就天经地义，此前会被自己的分封规则记一笔不忠。
        /// </summary>
        public static void ApplyFiefAuctionConsequences(
            Kingdom kingdom, KingdomState state, FiefAuctionState auction, Clan winner)
        {
            if (state == null || auction == null) return;
            string winnerId = winner?.StringId;
            string rulingId = kingdom?.RulingClan?.StringId;
            var top = auction.TopContributors ?? new List<string>();

            // ① 立功降不忠：战功第一再 −2。与"是否拿到城"无关——他确实出了力，就该被记这一笔。
            if (!string.IsNullOrEmpty(auction.TopContributorClanId))
            {
                var topClan = FindClan(auction.TopContributorClanId);
                if (topClan != null)
                    StateManager.ReduceDisloyalty(state, topClan, MeritTopRelief,
                        "violation_merit_top", auction.SettlementName);
            }

            // ② 未获城的不满——只对**仍有申领资格**的家族记，君主不记（见方法注释）
            if (CountsAsResentment(state, auction.TopContributorClanId, winnerId, rulingId))
                AddDisloyalty(state, auction.TopContributorClanId, 3f, "fief_reason_top_contributor");

            foreach (var id in top.Skip(1).Take(2))
                if (CountsAsResentment(state, id, winnerId, rulingId))
                    AddDisloyalty(state, id, 1f, "fief_reason_top_three");

            if (!string.IsNullOrEmpty(winnerId) && !top.Contains(winnerId) && winnerId != rulingId)
                AddDisloyalty(state, winnerId, 2f, "fief_reason_non_participant");
        }

        /// <summary>
        /// 该家族是否会因"没分到城"而记一笔不忠。
        ///
        /// 三个否：君主（留下天经地义）、得主（本就拿到了）、**已失格者**（不忠已越线，
        /// 这轮根本没资格进候选，再记一笔等于把分数锁死在门槛上永不回落——见调用处注释）。
        /// </summary>
        private static bool CountsAsResentment(KingdomState state, string clanId, string winnerId, string rulingId)
        {
            if (string.IsNullOrEmpty(clanId)) return false;
            if (clanId == winnerId || clanId == rulingId) return false;

            var clan = FindClan(clanId);
            if (clan == null) return false;
            return !StateManager.IsDisloyalToClaim(state, clan);
        }

        /// <summary>
        /// 记一笔不忠。
        /// **入参 `reasonKey` 是 Localizer 键**（2026-09-13 批次 2c 改造）：旧版传的是写死的中文，
        /// 存进 `ViolationEntry.Description` 后语言即被固化，玩家事后切换语言会新旧不一致；
        /// 现改为传键，渲染时才按当前语言取值。
        /// </summary>
        private static void AddDisloyalty(KingdomState state, string clanId, float amount, string reasonKey)
        {
            if (string.IsNullOrEmpty(clanId)) return;
            state.ObedienceRecords ??= new List<ClanObedienceRecord>();
            var rec = state.ObedienceRecords.FirstOrDefault(r => r.ClanId == clanId);
            if (rec == null)
            {
                rec = new ClanObedienceRecord { ClanId = clanId };
                state.ObedienceRecords.Add(rec);
            }
            rec.DisloyaltyScore = Math.Min(10f, rec.DisloyaltyScore + amount);
            rec.Violations.Add(ViolationEntry.Create(
                "violation_fief_grant", amount, ViolationEntry.Key(reasonKey)));
        }

        /// <summary>每季检查贷款还款：从族长扣钱，还不清则加重不忠。</summary>
        public static void TickLoanRepayments(Kingdom kingdom, KingdomState state)
        {
            if (state?.ActiveLoans == null || state.ActiveLoans.Count == 0) return;
            int today = RoundtableEngine.CurrentDay;

            foreach (var loan in state.ActiveLoans.ToList())
            {
                // 应还总额 = **本金 + 利息**（2026-09-11 审核修正）。
                // 旧实现只还本金：`InterestRate` 只被写入与持久化，**从不参与运算**，
                // 于是界面与日志明示的"年利率 5%"从未真正收取——广告了却不兑现。
                // 注意用**游戏历法**折算年数（每季 21 天、一年 84 天），
                // 否则按现实 365 天算会让 2 年期贷款的利息缩水到 1/4。
                int seasons = Math.Max(1, loan.TermDays / SeasonDays);
                int totalDue = loan.LoanAmount
                             + (int)Math.Ceiling(loan.LoanAmount * loan.InterestRate
                                                 * (loan.TermDays / (float)GameDaysPerYear));
                int outstanding = totalDue - loan.RepaidAmount;

                if (outstanding <= 0) { state.ActiveLoans.Remove(loan); continue; }
                if (today - loan.StartDay < SeasonDays) continue;

                var clan = FindClan(loan.ClanId);
                if (clan?.Leader == null) { state.ActiveLoans.Remove(loan); continue; }

                int due = Math.Min(outstanding, totalDue / seasons + 1);
                if (clan.Gold >= due)
                {
                    clan.Leader.ChangeHeroGold(-due);
                    loan.RepaidAmount += due;
                }
                else
                {
                    // 还不上：记不忠，留待下季再试（不强制清算，避免把家族直接逼反）
                    AddDisloyalty(state, loan.ClanId, 1f, "fief_reason_loan_overdue");
                }

                loan.StartDay = today;   // 下一季再检查

                if (totalDue - loan.RepaidAmount <= 0)
                {
                    state.ActiveLoans.Remove(loan);
                    RoundtableDiagnostics.Log(
                        $"[分封] {clan.Name} 已还清军功贷款（本金 {loan.LoanAmount} ＋ 利息 {totalDue - loan.LoanAmount}）");
                }
            }
        }

        private static Clan FindClan(string clanId)
            => string.IsNullOrEmpty(clanId) ? null : Clan.All.FirstOrDefault(c => c.StringId == clanId);

        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s.StringId == id);

        private static string ClanName(string clanId)
        {
            var c = FindClan(clanId);
            return c != null ? c.Name.ToString() : Localizer.Get("clan_name_unknown");
        }
    }
}
