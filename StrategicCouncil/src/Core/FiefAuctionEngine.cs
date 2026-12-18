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
    public static partial class FiefAuctionEngine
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

        // **2026-12-11 封地曲线**：原 `MaxFiefsForBid = 5`（参拍资格线）已废止，
        // 由 `Core/FiefLimitPolicy` 按"成年领主 − (Tier−1) − 自由人手 ＋ 政体修正"动态计算；
        // 竞拍/受封/恩典全部改读该策略，不再保留固定 5（避免新旧两套口径并存）。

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

            // **2026-11-01 战功待偿**：攻下当天按战功给参战家族挂账。
            // 必须放在 `ActiveAuctions` 早退**之前**：重复调用/读档重建时，排期可能已存在，
            // 但待偿账不能因此漏挂（`EnsureClaims` 自己按据点去重）。
            FiefClaimLedger.EnsureClaims(kingdom, state, settlement, RoundtableEngine.CurrentDay);

            state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
            if (state.ActiveAuctions.ContainsKey(settlement.StringId)) return;

            // 第一步：硬性归王室（已是王室所有则跳过，避免无谓的易主事件）
            var ruler = kingdom.RulingClan;
            if (ruler?.Leader != null && settlement.OwnerClan != ruler)
            {
                try { ChangeOwnerOfSettlementAction.ApplyByDefault(ruler.Leader, settlement); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[分封] 收归王室失败（{settlement.Name}）：{ex.GetType().Name}: {ex.Message}");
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

            foreach (var auction in state.ActiveAuctions.Values.ToList())
            {
                if (auction == null || auction.Finalized) continue;

                var settlement = FindSettlement(auction.SettlementId);
                if (settlement == null || settlement.OwnerClan == ruler) continue;

                var driftedTo = settlement.OwnerClan;   // 须在易主前取，改完就变成统治家族了

                // ⚠️⚠️ **2026-11-03 修复：外敌攻占 ≠ 本国内部漂移**。
                // 旧实现只判“owner != ruler”就拉回，于是敌国攻下/原版判给敌国封臣的城，
                // 会被本国过期的待处分封排期**硬抢回玩家王室**（实机：阿弥塔堤斯被西帝国的
                // 穆尼提德斯取得后，被 `ReassertCrownOwnership` 拉回布卢托斯）。
                // 现在只有“现主仍属本王国”才允许拉回；外敌/无主/叛军 ⇒ 本国排期与待偿同步作废。
                if (driftedTo == null || driftedTo.Kingdom != kingdom)
                {
                    state.ActiveAuctions.Remove(auction.SettlementId);
                    int voided = FiefClaimLedger.VoidClaims(state, settlement.StringId,
                        $"已属 {driftedTo?.Name?.ToString() ?? "无主"}"
                        + $"（{driftedTo?.Kingdom?.Name?.ToString() ?? "无国"}），非本国封地");
                    RoundtableDiagnostics.LogError(
                        $"[分封] 「{settlement.Name}」现属 {driftedTo?.Name?.ToString() ?? "无主"}"
                        + $"（{driftedTo?.Kingdom?.Name?.ToString() ?? "无国"}）⇒ **不拉回**；"
                        + $"本国待处分封排期作废，待偿作废 {voided} 条");
                    continue;
                }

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
                    RoundtableDiagnostics.LogError($"[分封] 拉回王室失败（{settlement.Name}）：{ex.GetType().Name}: {ex.Message}");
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

            // **2026-11-01 战功待偿**：立族授地绕开了分封圆桌，按"免费分封"结算待偿
            // （受赠者是新家族；未获地的参战家族与君主/新家族扣关系，不记不忠）。
            if (newOwner != null)
                FiefClaimLedger.SettleOnFreeGrant(kingdom, state, settlement, newOwner, "立族授地");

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

            // **2026-10-18 用户实测（"我是君主，就算要免费分，也得问我，为什么没问我就分配了"）**：
            // **玩家君主绝不自动拍板** —— 本方法是"定处置方式"的**唯一出口**
            // （`TickAuctionV2` 的 Propose 分支、`Expedite` 催办、以及后续任何新调用点都汇到这里），
            // 因此闸设在此处一处即可封死：改为**请求界面**（与 Propose 分支同一出口 `RequestFiefGrant`）。
            //
            // 原先只有 `TickAuctionV2`（`Auction.cs:95`）判了 `IsPlayerRuler`，
            // 而 `Expedite`（`Auction.cs:284`）**没判**，注释还写着"能走到这里说明是 AI 君主"——
            // 那是**假设**，不是事实 ⇒ 玩家一点"催办分封"，他的城就被自动分掉了。
            if (RoundtableEngine.IsPlayerRuler(kingdom))
            {
                RoundtableDiagnostics.Log(
                    $"[分封] 「{auction.SettlementName}」待定处置方式 ⇒ **玩家是君主，改由玩家拍板**（不自动裁定）");
                UiPort.RequestFiefGrant(kingdom, state, auction);
                return;
            }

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
                    // **2026-10-18 用户实测**：君主**点名给雇佣兵也不给**（第三道闸）——
                // 界面上的受封名单已不含雇佣兵，但 `grantTo` 可能来自旧存档/其他调用点。
                var beneficiary = grantTo != null && !RoundtableEngine.IsMercenaryClan(grantTo)
                    ? grantTo
                    : FirstLoyalCandidate(kingdom, state, auction);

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

            // **2026-12-11 封地曲线**：已达硬上限 ⇒ 拒绝新增（御前会议分封/恩典都走这里）。
            if (!FiefLimitPolicy.CanBeGranted(target))
            {
                RoundtableDiagnostics.LogError(
                    $"[封地·上限] {target.Name} 封地 {FiefLimitPolicy.FiefCount(target)} ≥ 硬上限 {FiefLimitPolicy.HardCap(target)}"
                    + $"（成年领主 {FiefLimitPolicy.AdultLords(target)}／部队需求 {FiefLimitPolicy.PartyDemand(target)}）"
                    + $" ⇒ 拒绝分封「{settlement.Name}」");
                if (target == Clan.PlayerClan)
                    RoundtableDiagnostics.Notify(Localizer.Pick(
                        $"{target.Name} 的封地已达上限（{FiefLimitPolicy.HardCap(target)} 处），无法再受封。",
                        $"{target.Name} has reached the fief cap ({FiefLimitPolicy.HardCap(target)}); no more fiefs can be granted."));
                return;
            }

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
                // **2026-10-18 用户实测（「奥曼法德堡」被免费分给雇佣兵）**：
                // 顺位候选**跳过雇佣兵**（战功榜已在源头过滤，此处是第二道闸）。
                if (RoundtableEngine.IsMercenaryClan(clan)) continue;

                if (StateManager.IsDisloyalToClaim(state, clan))
                {
                    RoundtableDiagnostics.Log($"[分封] {clan.Name} 不忠越线，论功行赏剔除，顺延下一位");
                    continue;
                }
                // **2026-12-18 修**：已达硬上限的家族不能受封（`GrantFree` 会拒绝）⇒ 顺延下一位，
                // 否则会出现"免费分封未落定 → 次日重试 → 永远失败"的 837 条死循环（实机日志证据）。
                if (!FiefLimitPolicy.CanBeGranted(clan))
                {
                    RoundtableDiagnostics.Log(
                        $"[分封] {clan.Name} 封地 {FiefLimitPolicy.FiefCount(clan)} ≥ 硬上限 {FiefLimitPolicy.HardCap(clan)}，论功行赏顺延下一位");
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

            // **P1-7（2026-10-01 交叉审核）**：判定必须读**扣费前**的影响力 —— 原先"先扣后判"，
            // 影响力刚好压在批准线上的玩家会因**支付本身**落选；而 AI 侧（本文件三处）读的是**未扣**余额 ⇒ 两套口径。
            float influenceBefore = Math.Max(0f, playerClan.Influence);

            if (influenceCost > 0)
            {
                try
                {
                    ChangeClanInfluenceAction.Apply(playerClan,
                        -Math.Min(influenceCost, Math.Max(0f, playerClan.Influence)));
                }
                catch (Exception ex)
                {
                    // **P1-5（2026-10-01 交叉审核）**：扣影响力失败**必须留痕**——
                    // §二 把"扣费失败 ⇒ 当作没扣"列为反例（不可回退的外部状态被吞后账面静默不一致）。
                    RoundtableDiagnostics.LogError(
                        $"[分封] 申领扣影响力失败（已吞，判定继续）：{ex.GetType().Name}: {ex.Message}");
                }
            }

            var ruler = kingdom.RulingClan;
            int rel = playerClan.Leader.GetRelation(ruler.Leader);
            int needed = RequiredRelation(RoundtableEngine.RulerGrantPreference(ruler));
            bool approved = rel >= needed || influenceBefore >= ruler.Influence * GrantInfluenceRatio;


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

    // ── **拍卖与角逐段**（v1.4.0 六段状态机及其后的密封/公开出价、加速、免费分封、封臣请求、//
    //    荣誉判定、买断价、桌下交易 §4.4 P2）已移入 `FiefAuctionEngine.Auction.cs`（2026-10-02 拆分）。
    }
}
