using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    public static partial class FiefAuctionEngine
    {
        // ══ **AI 君主超限自动分配**（2026-12-18 用户口径）══════════════════════════════
        // 用户："当AI君主持有的城市超过他应该持有的数量后，开始进行分配，分配逻辑是先补充弱小家族，然后是强大家族。"
        //
        // 规则：
        //   · 只对 **AI 君主**（`!IsPlayerRuler`）——玩家君主不自动分，由玩家拍板；
        //   · 上限 = `FiefLimitPolicy.SoftCap(ruler)`（配额制软上限 + 政体修正）；
        //   · 每日最多分 1 座（避免一天把王室的城全分光）；
        //   · 受封者：非统治家族、非雇佣兵、非玩家、未达硬上限、未因不忠失格；
        //   · 排序：封地数升序（无地/少地优先）→ 望族分升序（弱族优先）→ 等级升序
        //     ⇒ "先补充弱小家族，然后是强大家族"；
        //   · 选城：王室持有的城镇/城堡中评估价最低的一座（王室留好城）。

        private static readonly Dictionary<string, int> LastRoyalDistributeDay =
            new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>换局/读档清理（内存态，不进存档）。</summary>
        public static void ResetRoyalDistributeCache() => LastRoyalDistributeDay.Clear();

        public static void DistributeExcessRoyalFiefs(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            if (RoundtableEngine.IsPlayerRuler(kingdom)) return;

            var ruler = kingdom.RulingClan;
            if (ruler?.Leader == null) return;

            int cap = FiefLimitPolicy.SoftCap(ruler);
            if (FiefLimitPolicy.FiefCount(ruler) <= cap) return;

            int today = RoundtableEngine.CurrentDay;
            if (LastRoyalDistributeDay.TryGetValue(kingdom.StringId, out int last) && last == today) return;
            LastRoyalDistributeDay[kingdom.StringId] = today;

            // 选城：王室持有的城镇/城堡中评估价最低的一座（王室留好城）
            var settlement = ruler.Fiefs?
                .Select(f => f?.Settlement)
                .Where(s => s != null && (s.IsTown || s.IsCastle))
                .OrderBy(EstimatePrice)
                .FirstOrDefault();
            if (settlement == null) return;

            // 选人：先弱小后强大（无地/少地 → 望族分低 → 等级低），排除雇佣兵/玩家/不忠/已达硬上限
            var target = kingdom.Clans
                .Where(c => c != null && c != ruler && c.Leader != null
                    && c != Clan.PlayerClan
                    && !RoundtableEngine.IsMercenaryClan(c)
                    && FiefLimitPolicy.CanBeGranted(c)
                    && !StateManager.IsDisloyalToClaim(state, c))
                .OrderBy(c => FiefLimitPolicy.FiefCount(c))
                .ThenBy(c => ClanRankEngine.PowerScore(c))
                .ThenBy(c => c.Tier)
                .FirstOrDefault();
            if (target == null) return;

            RoundtableDiagnostics.LogError(
                $"[封地·超限分配] {kingdom.Name}：王室封地 {FiefLimitPolicy.FiefCount(ruler)} > 软上限 {cap}"
                + $" ⇒ 把「{settlement.Name}」分给 {target.Name}"
                + $"（封地 {FiefLimitPolicy.FiefCount(target)}｜望族分 {ClanRankEngine.PowerScore(target):F1}；先弱小后强大）");

            GrantSettlementTo(kingdom, state, settlement, target, Localizer.Pick(
                $"王室封地超限（{cap}），按先弱小后强大分配",
                $"Crown over fief cap ({cap}); distributed weakest-first"));
        }
    }
}
