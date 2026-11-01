using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **战功待偿账**（**2026-11-01 用户口径** · 详见 `docs/design/变更案-2026-11-01-战功待偿与封地取得.md`）。
    ///
    /// 一句话：攻下城 → 按战功给参战家族挂"待偿"；拍卖成交 ⇒ 抽战功分红清账；免费分封 ⇒ 扣关系清账；
    /// 君主保留满 5 年 ⇒ 按季转真实不忠（每族每季 ≤2.0）；城丢/家族离国 ⇒ 作废。
    ///
    /// **为什么需要它**：旧规则把"未参战却拍得城池"记 +2 不忠——
    /// 买家付了钱、拿了地、又背不忠，而卖地的王室不记；这与"有钱-买地-更有钱"的循环正面冲突。
    /// 待偿账把"取得方式"显式化：钱买（分红）与血换（分封）各有其清偿路径，**都不再直接加不忠**。
    ///
    /// ⚠️ 待偿**不是不忠**：它是隐性政治债，不进 `ClanObedienceRecord.DisloyaltyScore`；
    ///    只有"君主保留满 5 年且未清偿"才转成真实不忠。
    /// ⚠️ 只存未结清条目；结算/作废即从 `state.FiefClaims` 移除。
    /// </summary>
    public static class FiefClaimLedger
    {
        // ══════════════════════════════════════════════════════════════════
        //  参数（单一数据源，改这里即改全链；UI 文案也读这些常量）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>每块城的待偿总额（不随参战家族数量膨胀）。</summary>
        public const float ClaimPoolPerFief = 3f;

        /// <summary>一场攻城最多给多少家挂待偿（避免几十家各分一点，账目失去可读性）。</summary>
        public const int MaxClaimantsPerFief = 8;

        /// <summary>拍卖成交价中作"战功分红"的比例。</summary>
        public const float AuctionDividendRate = 0.20f;

        /// <summary>免费分封时，未获地者与**君主**的关系罚上限（按待偿份额缩放）。</summary>
        public const float FreeGrantRulerRelationMax = 6f;

        /// <summary>免费分封时，未获地者与**受封者**的关系罚上限。</summary>
        public const float FreeGrantRecipientRelationMax = 3f;

        /// <summary>君主保留多少年 ⇒ 开始把待偿转真实不忠（游戏年 84 天）。</summary>
        public const int HoldYears = 5;

        /// <summary>5 年折成天数（420）。</summary>
        public const int HoldDays = HoldYears * FiefAuctionEngine.GameDaysPerYear;

        /// <summary>到期后**每族每季**最多转多少不忠（防 10 块城同时到期一次爆表）。</summary>
        public const float MatureConvertPerSeason = 2f;

        // ══════════════════════════════════════════════════════════════════
        //  挂账
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **攻下城时挂账**（由 `FiefAuctionEngine.ScheduleFiefDistribution` 调用）。
        /// 同一据点已有待偿 ⇒ 不重复挂（重复攻下要先 `VoidClaims` 旧账，见 `Tick` 的作废分支）。
        /// 查无战功（外交移交/叛变/读档丢失）⇒ 不挂账，只留一行日志。
        /// </summary>
        public static void EnsureClaims(Kingdom kingdom, KingdomState state, Settlement settlement, int today)
        {
            if (kingdom == null || state == null || settlement?.StringId == null) return;

            state.FiefClaims ??= new List<FiefClaimRecord>();
            if (state.FiefClaims.Any(c => c != null && c.SettlementId == settlement.StringId)) return;

            var shares = WarMeritTracker.GetSiegeClaimShares(kingdom, settlement, ClaimPoolPerFief);
            if (shares == null || shares.Count == 0)
            {
                RoundtableDiagnostics.Log(
                    $"[战功·待偿] {kingdom.Name}：「{settlement.Name}」无攻城战功记录"
                    + " ⇒ 不挂待偿（非战斗易主没有\"参战家族\"）");
                return;
            }

            foreach (var share in shares)
            {
                if (string.IsNullOrEmpty(share.ClanId) || share.Weight <= 0f) continue;
                var clan = FindClan(share.ClanId);
                state.FiefClaims.Add(new FiefClaimRecord
                {
                    SettlementId = settlement.StringId,
                    SettlementName = settlement.Name?.ToString() ?? settlement.StringId,
                    ClanId = share.ClanId,
                    ClanName = clan?.Name?.ToString() ?? share.ClanId,
                    Weight = share.Weight,
                    CapturedDay = today,
                });
            }

            float total = shares.Sum(s => s.Weight);
            string detail = string.Join(" / ", shares.Select(s =>
                $"{FindClan(s.ClanId)?.Name?.ToString() ?? s.ClanId} {s.Weight:F1}"));
            RoundtableDiagnostics.LogError(
                $"[战功·待偿] {kingdom.Name}：「{settlement.Name}」参战 {shares.Count} 家"
                + $" ⇒ 待偿合计 {total:F1}（{detail}）；"
                + $"5 年内分配则按方式结算，超 {HoldYears} 年留王室则按季转不忠");
        }

        // ══════════════════════════════════════════════════════════════════
        //  结算
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **拍卖成交**：从成交价抽 <see cref="AuctionDividendRate"/> 作分红，按待偿权重分给参战家族。
        /// 钱从赢家已支付的全额里出（不凭空印钱）；分红后待偿清零，**不记不忠**。
        /// 成交价 ≤0（无人出价顺位授予）⇒ 按免费分封结算。
        /// </summary>
        public static void SettleOnAuction(Kingdom kingdom, KingdomState state, Settlement settlement,
            Clan winner, int price)
        {
            var claims = PendingForSettlement(state, settlement?.StringId);
            if (claims.Count == 0) return;

            if (price <= 0)
            {
                SettleOnFreeGrant(kingdom, state, settlement, winner, "拍卖无人出价");
                return;
            }

            int pool = (int)Math.Round(price * AuctionDividendRate);
            if (pool <= 0)
            {
                SettleOnFreeGrant(kingdom, state, settlement, winner, "分红池为 0");
                return;
            }

            var weights = claims.Select(c => c.Weight).ToList();
            var shares = FiefClaimMath.SplitPool(pool, weights);
            int paid = 0;
            var lines = new List<string>();
            for (int i = 0; i < claims.Count; i++)
            {
                var claim = claims[i];
                int amount = shares[i];
                var clan = FindClan(claim.ClanId);
                if (clan?.Leader == null || clan.Kingdom != kingdom)
                {
                    lines.Add($"{claim.ClanName}（家族已不在/已离国，{amount} 未发）");
                    continue;
                }

                try
                {
                    clan.Leader.ChangeHeroGold(amount);
                    paid += amount;
                    lines.Add($"{clan.Name} +{amount}");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[战功·分红] {clan.Name} 发放失败：{ex.GetType().Name}: {ex.Message}");
                }
            }

            ClearClaims(state, settlement.StringId);
            RoundtableDiagnostics.LogError(
                $"[战功·分红] 「{settlement.Name}」成交 {price}（{winner?.Name?.ToString() ?? "?"}）"
                + $" ⇒ 分红池 {pool}，实发 {paid}：{string.Join(" / ", lines)}"
                + "｜待偿清零（不记不忠）");
        }

        /// <summary>
        /// **免费分封**：无分红；未获地的参战家族与君主/受封者扣关系（按待偿份额缩放）。
        /// 受封者本人若是参战家族 ⇒ 它的待偿直接清零、**不扣自己关系**。
        /// 分封后待偿清零，**不记不忠**。
        /// </summary>
        public static void SettleOnFreeGrant(Kingdom kingdom, KingdomState state, Settlement settlement,
            Clan recipient, string why)
        {
            var claims = PendingForSettlement(state, settlement?.StringId);
            if (claims.Count == 0) return;

            var ruler = kingdom?.RulingClan;
            if (ruler?.Leader == null)
            {
                ClearClaims(state, settlement.StringId);
                RoundtableDiagnostics.LogError(
                    $"[战功·未偿] 「{settlement?.Name}」无君主可记关系 ⇒ 待偿直接清零（{why}）");
                return;
            }

            // 受赠者就是君主 ⇒ 等同于"君主保留"：不按免费分封结算，留给 5 年计时。
            if (recipient != null && recipient == ruler) return;

            float total = claims.Sum(c => c.Weight);
            if (total <= 0f)
            {
                ClearClaims(state, settlement.StringId);
                return;
            }

            var lines = new List<string>();
            foreach (var claim in claims)
            {
                if (claim == null) continue;

                // 受封者本人：拿到了地，待偿清零，不罚自己。
                if (recipient != null && claim.ClanId == recipient.StringId)
                {
                    lines.Add($"{claim.ClanName}（受封者本人，不罚）");
                    continue;
                }

                var clan = FindClan(claim.ClanId);
                if (clan?.Leader == null || clan.Kingdom != kingdom)
                {
                    lines.Add($"{claim.ClanName}（家族已不在/已离国，不罚）");
                    continue;
                }

                float share = claim.Weight / total;
                int rulerPenalty = FiefClaimMath.RelationPenalty(FreeGrantRulerRelationMax, share);
                int recipientPenalty = FiefClaimMath.RelationPenalty(
                    FreeGrantRecipientRelationMax, share, atLeastOne: false);

                if (ruler.Leader != clan.Leader && rulerPenalty > 0)
                    TryChangeRelation(ruler.Leader, clan.Leader, -rulerPenalty, clan.Name.ToString());

                if (recipient?.Leader != null && recipient != clan && recipientPenalty > 0)
                    TryChangeRelation(recipient.Leader, clan.Leader, -recipientPenalty, clan.Name.ToString());

                lines.Add($"{clan.Name} 与君主 -{rulerPenalty}"
                    + (recipient != null ? $"、与受封者 -{recipientPenalty}" : ""));
            }

            ClearClaims(state, settlement.StringId);
            RoundtableDiagnostics.LogError(
                $"[战功·未偿] 「{settlement?.Name}」免费分给 {recipient?.Name?.ToString() ?? "?"}（{why}）"
                + $" ⇒ {string.Join(" / ", lines)}｜待偿清零（不记不忠）");
        }

        /// <summary>待偿作废（城丢/据点不存在/家族离国/重复攻下）。</summary>
        public static int VoidClaims(KingdomState state, string settlementId, string why)
        {
            if (state?.FiefClaims == null || string.IsNullOrEmpty(settlementId)) return 0;
            int n = state.FiefClaims.RemoveAll(c => c != null && c.SettlementId == settlementId);
            if (n > 0)
                RoundtableDiagnostics.LogError(
                    $"[战功·作废] 据点 {settlementId} 的 {n} 条待偿作废（{why}）");
            return n;
        }

        // ══════════════════════════════════════════════════════════════════
        //  每日 tick：外部易主 / 丢城 / 5 年到期
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **每日结算**（由 `RoundtableBehavior.TickFiefAuctionsForKingdom` 调用）：
        ///   · 据点不存在 / 已丢 / 已无主 ⇒ 作废；
        ///   · 据点已被非王室家族持有（绕开圆桌的易主）⇒ 按免费分封扣关系；
        ///   · 仍在王室手里且满 5 年 ⇒ 按季转不忠（每族每季 ≤2.0）。
        /// </summary>
        public static void Tick(Kingdom kingdom, KingdomState state)
        {
            if (kingdom?.RulingClan?.Leader == null
                || state?.FiefClaims == null || state.FiefClaims.Count == 0) return;

            int today = RoundtableEngine.CurrentDay;
            var ruler = kingdom.RulingClan;

            foreach (var group in state.FiefClaims
                         .Where(c => c != null)
                         .GroupBy(c => c.SettlementId)
                         .ToList())
            {
                if (string.IsNullOrEmpty(group.Key))
                {
                    state.FiefClaims.RemoveAll(c => c != null && string.IsNullOrEmpty(c.SettlementId));
                    continue;
                }

                var settlement = FindSettlement(group.Key);
                if (settlement == null)
                {
                    VoidClaims(state, group.Key, "据点已不存在");
                    continue;
                }

                var owner = settlement.OwnerClan;
                if (owner == null || owner.Kingdom != kingdom)
                {
                    VoidClaims(state, group.Key, "已丢城 / 已无主");
                    continue;
                }

                // 绕开圆桌的易主（原生裁决 / 其它入口）：按免费分封结算，避免待偿永久悬空。
                if (owner != ruler)
                {
                    SettleOnFreeGrant(kingdom, state, settlement, owner, "非圆桌易主");
                    continue;
                }

                foreach (var claim in group.OrderBy(c => c.CapturedDay).ToList())
                {
                    if (claim == null) continue;
                    if (today - claim.CapturedDay < HoldDays) continue;

                    var clan = FindClan(claim.ClanId);
                    if (clan?.Leader == null || clan.Kingdom != kingdom)
                    {
                        state.FiefClaims.Remove(claim);
                        RoundtableDiagnostics.LogError(
                            $"[战功·作废] 「{claim.SettlementName}」的 {claim.ClanName} 已离国/无族长 ⇒ 待偿作废");
                        continue;
                    }

                    float take = StateManager.ApplyMatureFiefClaim(
                        state, clan, claim.Weight, claim.SettlementName);
                    if (take <= 0f) continue;   // 本季额度已满：余账留到下季

                    claim.Weight -= take;
                    if (claim.Weight <= 0.01f) state.FiefClaims.Remove(claim);

                    RoundtableDiagnostics.LogError(
                        $"[战功·逾期] 「{claim.SettlementName}」留王室满 {HoldYears} 年"
                        + $" ⇒ {clan.Name} 不忠 +{take:F1}（本季累计已计入；余账 {Math.Max(0f, claim.Weight):F1} 留到下季）");
                }
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  读数 / 辅助
        // ══════════════════════════════════════════════════════════════════

        /// <summary>某据点的未结待偿（只读快照）。</summary>
        public static List<FiefClaimRecord> PendingForSettlement(KingdomState state, string settlementId)
        {
            if (state?.FiefClaims == null || string.IsNullOrEmpty(settlementId))
                return new List<FiefClaimRecord>();
            return state.FiefClaims
                .Where(c => c != null && c.SettlementId == settlementId)
                .ToList();
        }

        /// <summary>某据点的未结待偿家数（UI 用）。</summary>
        public static int PendingCount(KingdomState state, string settlementId)
            => PendingForSettlement(state, settlementId).Count;

        /// <summary>某据点的未结待偿权重合计（UI 用；正常为 3.0）。</summary>
        public static float PendingWeight(KingdomState state, string settlementId)
            => PendingForSettlement(state, settlementId).Sum(c => c.Weight);

        /// <summary>分封/拍卖页的"待偿"说明行（无待偿时也给出明确说明，避免留白）。</summary>
        public static string PendingLine(KingdomState state, string settlementId)
        {
            int count = PendingCount(state, settlementId);
            return count > 0
                ? Localizer.Get("fief_claim_pending_line", count, PendingWeight(state, settlementId))
                : Localizer.Get("fief_claim_none_line");
        }

        /// <summary>拍卖页的"战功分红"说明行（比例读常量，改一处即两处同步）。</summary>
        public static string DividendLine()
            => Localizer.Get("fief_claim_dividend_line",
                (AuctionDividendRate * 100f).ToString("0") + "%");

        /// <summary>免费分封页的"无分红 + 关系罚"说明行（数值读常量）。</summary>
        public static string FreeGrantLine()
            => Localizer.Get("fief_claim_free_grant_line",
                (int)FreeGrantRulerRelationMax, (int)FreeGrantRecipientRelationMax);

        private static void ClearClaims(KingdomState state, string settlementId)
        {
            if (state?.FiefClaims == null || string.IsNullOrEmpty(settlementId)) return;
            state.FiefClaims.RemoveAll(c => c != null && c.SettlementId == settlementId);
        }

        private static void TryChangeRelation(Hero a, Hero b, int delta, string clanName)
        {
            if (a == null || b == null || a == b || delta == 0) return;
            try
            {
                ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a, b, delta);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[战功·未偿] 关系变更失败（{clanName}）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        private static Clan FindClan(string clanId)
            => string.IsNullOrEmpty(clanId) ? null : Clan.All?.FirstOrDefault(c => c?.StringId == clanId);

        private static Settlement FindSettlement(string settlementId)
            => string.IsNullOrEmpty(settlementId)
                ? null
                : Settlement.All?.FirstOrDefault(s => s?.StringId == settlementId);
    }
}
