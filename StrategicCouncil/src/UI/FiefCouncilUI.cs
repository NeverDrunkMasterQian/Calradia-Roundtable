using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 御前会议 · 要求分配城市（2026-09-10）：与本国领主交谈时新增的一项议程。
    /// 按玩家身份自动切换两种模式：
    ///   · 玩家是君主 → **处置模式**：列出王室持有的城，拍板「维持王室持有 / 挂拍卖 / 分给某封臣」；
    ///   · 玩家是封臣 → **申领模式**：列出君主留下的城，付影响力向君主申领。
    ///
    /// 存在理由：分封本该是一次政治决策，但此前玩家只能被动等 3 天后自动召开的分封圆桌，
    /// 想处置或索要城池时无门可入，实操手感很差。这里把主动权交回玩家，且两种身份都照顾到。
    ///
    /// 沿用本 MOD 的"挂起下一帧再弹"范式，避开对话菜单与问询框同帧互相吞噬。
    /// 两级问询（先选城、再选处置方式）靠 _pendingSettlement 递进：第一级回调置位后，
    /// 下一帧由 ProcessPending 推进到第二级，避免在一帧内连弹两框。
    /// </summary>
    public static class FiefCouncilUI
    {
        /// <summary>封臣申领一次需付的影响力代价——张口要城不能免费。</summary>
        public const int ClaimInfluenceCost = 200;

        private static Kingdom _pendingKingdom;
        private static Settlement _pendingSettlement;
        private static bool _showing;

        /// <summary>由对话项调用：登记一次分城议程，下一帧弹出。</summary>
        public static void Request(Kingdom kingdom)
        {
            _pendingKingdom = kingdom;
            _pendingSettlement = null;
        }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动（不受游戏暂停影响）。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pendingKingdom == null) return;

            var kingdom = _pendingKingdom;
            _showing = true;
            try
            {
                if (_pendingSettlement == null) ShowSettlementPicker(kingdom);
                else ShowActionPicker(kingdom, _pendingSettlement);
            }
            catch (Exception ex)
            {
                // 弹窗构造/展示抛异常时必须复位，否则会永久卡住分城入口
                RoundtableDiagnostics.LogError($"[分封] 御前会议分城异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset()
        {
            _showing = false;
            _pendingKingdom = null;
            _pendingSettlement = null;
        }

        /// <summary>第一级：挑一座城。</summary>
        private static void ShowSettlementPicker(Kingdom kingdom)
        {
            var list = CandidateSettlements(kingdom);
            if (list.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("fief_council_none"));
                Reset();
                return;
            }

            bool playerRuler = RoundtableEngine.IsPlayerRuler(kingdom);
            var options = list.Select(s => new InquiryElement(
                    s, s.Name.ToString(), null, true,
                    $"评估价 {FiefAuctionEngine.EstimatePrice(s)}")
                ).ToList();

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_council_title"),
                playerRuler
                    ? Localizer.Get("fief_council_pick_ruler")
                    : Localizer.Get("fief_council_pick_vassal", ClaimInfluenceCost),
                options, true, 1, 1,
                Localizer.Get("fief_council_next"), Localizer.Get("fief_council_cancel"),
                (List<InquiryElement> sel) =>
                {
                    _showing = false;
                    if (sel != null && sel.Count > 0 && sel[0].Identifier is Settlement s)
                        _pendingSettlement = s;      // 置位，下一帧推进到第二级
                    else Reset();
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>第二级：对选中的城拍板（君主 / 封臣两套选项）。</summary>
        private static void ShowActionPicker(Kingdom kingdom, Settlement settlement)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            bool playerRuler = RoundtableEngine.IsPlayerRuler(kingdom);
            string sName = settlement.Name.ToString();

            var options = new List<InquiryElement>();

            if (playerRuler)
            {
                options.Add(new InquiryElement("keep", Localizer.Get("fief_council_keep"), null, true,
                    "维持王室持有、暂不分配；封臣日后可提出申领，由你定夺批不批。"));
                options.Add(new InquiryElement("auction", Localizer.Get("fief_council_auction"), null, true,
                    $"立即挂出拍卖，{FiefAuctionEngine.AuctionDurationDays} 天后价高者得。"));

                // 论功行赏的候选：领地尚不算多的封臣，按影响力排序，最多 8 个
                foreach (var clan in GrantCandidates(kingdom))
                {
                    options.Add(new InquiryElement(clan,
                        Localizer.Get("fief_council_grant_to", clan.Name.ToString()), null, true,
                        $"免费分给 {clan.Name}，不收第纳尔。"));
                }
            }
            else
            {
                options.Add(new InquiryElement("claim",
                    Localizer.Get("fief_council_claim", ClaimInfluenceCost), null, true,
                    $"付出 {ClaimInfluenceCost} 影响力向君主申领「{sName}」；获批与否看与君主的关系门槛，"
                    + "被驳回会加一分不忠。"));
            }

            options.Add(new InquiryElement("back", Localizer.Get("fief_council_back"), null, true,
                "返回重选一座城。"));

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_council_title"),
                $"「{sName}」（评估价 {FiefAuctionEngine.EstimatePrice(settlement)}）——你要如何处置？",
                options, true, 1, 1,
                Localizer.Get("fief_council_confirm"), Localizer.Get("fief_council_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        Apply(kingdom, state, settlement, sel);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[分封] 御前会议处置异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally
                    {
                        _showing = false;   // 无论成败都要放行，避免卡住入口
                    }
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        private static void Apply(Kingdom kingdom, KingdomState state, Settlement settlement,
            List<InquiryElement> sel)
        {
            if (sel == null || sel.Count == 0) { Reset(); return; }
            var id = sel[0].Identifier;

            // 选项标识有两类：Clan（直接指定受封家族）或字符串动作
            if (id is Clan clan)
            {
                FiefAuctionEngine.GrantSettlementTo(kingdom, state, settlement, clan, "御前会议论功行赏");
                Reset();
                return;
            }

            switch (id as string)
            {
                case "keep":
                    RoundtableDiagnostics.Notify(
                        $"[分封] 御前会议：「{settlement.Name}」维持王室持有，暂不分配。");
                    Reset();
                    return;

                case "auction":
                    FiefAuctionEngine.StartAuctionNow(kingdom, state, settlement);
                    Reset();
                    return;

                case "claim":
                    FiefAuctionEngine.TryPlayerClaim(kingdom, state, settlement, ClaimInfluenceCost);
                    Reset();
                    return;

                default:   // back：清掉选中项，下一帧回到第一级重选
                    _pendingSettlement = null;
                    return;
            }
        }

        /// <summary>可处置 / 可申领的城：统一取"统治家族名下"的城镇与城堡。</summary>
        private static List<Settlement> CandidateSettlements(Kingdom kingdom)
        {
            var ruler = kingdom?.RulingClan;
            if (ruler == null) return new List<Settlement>();

            return Settlement.All
                .Where(s => s != null && (s.IsTown || s.IsCastle) && s.OwnerClan == ruler)
                .OrderByDescending(s => FiefAuctionEngine.EstimatePrice(s))
                .ToList();
        }

        /// <summary>受封候选：本国封臣里领地尚不算多者，按影响力排序，最多 8 个（避免问询框过长）。</summary>
        private static List<Clan> GrantCandidates(Kingdom kingdom)
        {
            if (kingdom?.Clans == null) return new List<Clan>();
            return kingdom.Clans
                .Where(c => c?.Leader != null && c != kingdom.RulingClan && (c.Fiefs?.Count ?? 0) < 5)
                .OrderByDescending(c => c.Influence)
                .Take(8)
                .ToList();
        }
    }
}
