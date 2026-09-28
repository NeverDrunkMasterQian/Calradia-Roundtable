using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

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
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：展示层换成自绘 <see cref="M2ChoiceScreen"/>。
    /// 自绘路径下第二级的标识由"对象"改为**字符串**（`clan:<StringId>` 前缀承载家族选择），
    /// 其余分支与引擎调用一字未改；原生路径保留作兜底（MCM「新版自绘界面」关闭即回退）。
    /// </summary>
    public static class FiefCouncilUI
    {
        /// <summary>封臣申领一次需付的影响力代价——张口要城不能免费。</summary>
        public const int ClaimInfluenceCost = 200;

        /// <summary>第二级里"分给某家族"这一类的标识前缀（后面接 Clan.StringId）。</summary>
        private const string ClanPrefix = "clan:";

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
            string headLine = playerRuler
                ? Localizer.Get("fief_council_pick_ruler")
                : Localizer.Get("fief_council_pick_vassal", ClaimInfluenceCost);

            if (M2Ui.Enabled)
            {
                var items = list.Select(s =>
                {
                    int price = FiefAuctionEngine.EstimatePrice(s);
                    return new M2ChoiceItem(s.StringId, s.Name.ToString(),
                        string.Format(Localizer.Get("fief_council_price_hint"), price), true, null,
                        playerRuler
                            ? string.Format(Localizer.Get("fief_council_pick_detail_ruler"), s.Name, price)
                            : string.Format(Localizer.Get("fief_council_pick_detail_vassal"),
                                s.Name, price, ClaimInfluenceCost));
                }).ToList();

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("fief_council_title"),
                    HeadLine = headLine,
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("ui_choice_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("fief_council_next"),
                    CancelLabel = Localizer.Get("fief_council_cancel"),
                    LogTag = "[分封]",
                    OnConfirm = ids =>
                    {
                        // 只置位、不弹窗：第二级由下一帧的 ProcessPending 推进（一帧只弹一屏）
                        _showing = false;
                        var s = Settlement.All.FirstOrDefault(x => x.StringId == ids[0]);
                        if (s != null) _pendingSettlement = s;
                        else Reset();
                    },
                    OnCancel = Reset,
                });
                return;
            }

            var options = list.Select(s => new InquiryElement(
                    s, s.Name.ToString(), null, true,
                    string.Format(Localizer.Get("fief_council_price_hint"),
                        FiefAuctionEngine.EstimatePrice(s)))
                ).ToList();

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_council_title"),
                headLine,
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
            int price = FiefAuctionEngine.EstimatePrice(settlement);

            if (M2Ui.Enabled)
            {
                var items = new List<M2ChoiceItem>();

                if (playerRuler)
                {
                    items.Add(new M2ChoiceItem("keep", Localizer.Get("fief_council_keep"),
                        Localizer.Get("fief_council_keep_hint"), true, null,
                        Localizer.Get("fief_council_keep_detail")));
                    items.Add(new M2ChoiceItem("auction", Localizer.Get("fief_council_auction"),
                        string.Format(Localizer.Get("fief_grant_auction_hint"),
                            FiefAuctionEngine.AuctionDurationDays), true, null,
                        string.Format(Localizer.Get("fief_council_auction_detail"),
                            FiefAuctionEngine.AuctionDurationDays)));

                    // 论功行赏的候选：领地尚不算多的封臣，按影响力排序，最多 8 个
                    foreach (var clan in GrantCandidates(kingdom))
                    {
                        items.Add(new M2ChoiceItem(ClanPrefix + clan.StringId,
                            Localizer.Get("fief_council_grant_to", clan.Name.ToString()),
                            Localizer.Get("fief_council_free_grant"), true, null,
                            string.Format(Localizer.Get("fief_council_grant_detail"), clan.Name)));
                    }
                }
                else
                {
                    // 不忠越线＝申领资格已失（2026-09-16 裁定）：此处直接置灰，
                    // 别让玩家点了、白付影响力才在引擎里被驳回。
                    var claimer = Clan.PlayerClan;
                    float disloyalty = StateManager.GetDisloyalty(state, claimer);
                    bool canClaim = !StateManager.IsDisloyalToClaim(state, claimer);

                    items.Add(new M2ChoiceItem("claim",
                        Localizer.Get("fief_council_claim", ClaimInfluenceCost),
                        canClaim
                            ? string.Format(Localizer.Get("fief_council_claim_hint"), ClaimInfluenceCost)
                            : Localizer.Get("fief_council_claim_blocked_hint", disloyalty.ToString("0.0")),
                        canClaim, null,
                        canClaim
                            ? string.Format(Localizer.Get("fief_council_claim_detail"),
                                ClaimInfluenceCost, sName)
                            : Localizer.Get("fief_council_claim_blocked_detail",
                                disloyalty.ToString("0.0"),
                                StateManager.DisloyaltyFiefThreshold.ToString("0.0"))));
                }

                items.Add(new M2ChoiceItem("back", Localizer.Get("fief_council_back"),
                    Localizer.Get("fief_council_back_hint"), true, null,
                    Localizer.Get("fief_council_back_detail")));

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("fief_council_title"),
                    HeadLine = string.Format(Localizer.Get("fief_council_action_headline"), sName, price),
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("ui_choice_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("fief_council_confirm"),
                    CancelLabel = Localizer.Get("fief_council_cancel"),
                    LogTag = "[分封]",
                    OnConfirm = ids =>
                    {
                        try { Apply(kingdom, state, settlement, ids[0]); }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[分封] 御前会议处置异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        finally
                        {
                            _showing = false;   // 无论成败都要放行，避免卡住入口
                        }
                    },
                    OnCancel = Reset,
                });
                return;
            }

            var options = new List<InquiryElement>();

            if (playerRuler)
            {
                options.Add(new InquiryElement("keep", Localizer.Get("fief_council_keep"), null, true,
                    Localizer.Get("fief_council_keep_detail")));
                options.Add(new InquiryElement("auction", Localizer.Get("fief_council_auction"), null, true,
                    string.Format(Localizer.Get("fief_council_auction_detail"),
                        FiefAuctionEngine.AuctionDurationDays)));

                // 论功行赏的候选：领地尚不算多的封臣，按影响力排序，最多 8 个
                foreach (var clan in GrantCandidates(kingdom))
                {
                    options.Add(new InquiryElement(clan,
                        Localizer.Get("fief_council_grant_to", clan.Name.ToString()), null, true,
                        string.Format(Localizer.Get("fief_council_grant_detail"), clan.Name)));
                }
            }
            else
            {
                // 不忠越线＝申领资格已失（2026-09-16 裁定）：置灰并说明原因。
                // 与自绘路径同一口径——两条路径只差呈现方式，判断只此一句。
                var claimer = Clan.PlayerClan;
                float disloyalty = StateManager.GetDisloyalty(state, claimer);
                bool canClaim = !StateManager.IsDisloyalToClaim(state, claimer);

                options.Add(new InquiryElement("claim",
                    Localizer.Get("fief_council_claim", ClaimInfluenceCost), null, canClaim,
                    canClaim
                        ? string.Format(Localizer.Get("fief_council_claim_detail"),
                            ClaimInfluenceCost, sName)
                        : Localizer.Get("fief_council_claim_blocked_detail",
                            disloyalty.ToString("0.0"),
                            StateManager.DisloyaltyFiefThreshold.ToString("0.0"))));
            }

            options.Add(new InquiryElement("back", Localizer.Get("fief_council_back"), null, true,
                Localizer.Get("fief_council_back_detail")));

            var data = new MultiSelectionInquiryData(
                Localizer.Get("fief_council_title"),
                string.Format(Localizer.Get("fief_council_action_headline"), sName, price),
                options, true, 1, 1,
                Localizer.Get("fief_council_confirm"), Localizer.Get("fief_council_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel == null || sel.Count == 0) { Reset(); return; }
                        var id = sel[0].Identifier;
                        Apply(kingdom, state, settlement,
                            id is Clan clan ? ClanPrefix + clan.StringId : id as string);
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

        /// <summary>落定第二级的选择。标识有两类：`clan:` 前缀（指定受封家族）或字符串动作。</summary>
        private static void Apply(Kingdom kingdom, KingdomState state, Settlement settlement, string id)
        {
            if (string.IsNullOrEmpty(id)) { Reset(); return; }

            if (id.StartsWith(ClanPrefix, StringComparison.Ordinal))
            {
                var clan = Clan.All.FirstOrDefault(c => c.StringId == id.Substring(ClanPrefix.Length));
                if (clan != null)
                    FiefAuctionEngine.GrantSettlementTo(kingdom, state, settlement, clan,
                        Localizer.Get("fief_council_grant_source"));
                else
                    RoundtableDiagnostics.LogError($"[分封] 受封家族不存在：{id}");
                Reset();
                return;
            }

            switch (id)
            {
                case "keep":
                    RoundtableDiagnostics.Notify(
                        string.Format(Localizer.Get("fief_council_keep_done"), settlement.Name));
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

        /// <summary>
        /// 可处置 / 可申领的城：统一取"统治家族名下"的城镇与城堡。
        ///
        /// ⚠️ 2026-09-21 由 `private` 改为 **`public`**（《立族稿》§5.2「**只增**：抽出可划拨地块池
        /// 取数口供立族复用」）——**实现一字未改，只改可见性**。立族审批（`ClanMotionUI`）指定封地时
        /// 走的是同一个口径：审批方是君主 ⇒ 可划拨的就是**他名下**的城镇与城堡。
        /// </summary>
        public static List<Settlement> CandidateSettlements(Kingdom kingdom)
        {
            var ruler = kingdom?.RulingClan;
            if (ruler == null) return new List<Settlement>();

            return Settlement.All
                .Where(s => s != null && (s.IsTown || s.IsCastle) && s.OwnerClan == ruler)
                .OrderByDescending(s => FiefAuctionEngine.EstimatePrice(s))
                .ToList();
        }

        /// <summary>
        /// 受封候选：本国封臣里**领地尚不算多者**（`Fiefs.Count &lt;` <see cref="FiefAuctionEngine.MaxFiefsForBid"/>），
        /// **无地 / 少地者优先**，同级按影响力降序。
        ///
        /// ⚠️ **2026-09-27 修复**（用户实机反馈："**新立族家族在君主分配城市时没出现在列表里，第一页没有，第二页也没有**"）：
        ///    旧实现是 `OrderByDescending(Influence)` ＋ **`Take(8)`** —— 两个问题叠加：
        ///      · **`Take(8)` 是硬上限**，而分页页大小是 `M2ChoiceScreen.SlotsPerPage = 7` ⇒ 列表恒为"最多 2 页"，
        ///        第 9 名以后**根本不进列表**；
        ///      · 新立的家族**影响力≈0**，按影响力降序必然排在末尾 ⇒ **无论翻几页都看不到**。
        ///    **登记侧无问题**（已反解实证，故不是"没写联动"）：`Clan.Kingdom` setter → `SetKingdomInternal`
        ///      → `EnterKingdomInternal` → `Kingdom.AddClanInternal` → `Kingdom._clans.Add`，而 `Kingdom.Clans`
        ///      直接返回 `_clans` ⇒ 新家族**本来就在** `kingdom.Clans` 里；同口径的原版
        ///      `KingdomGiftFiefPopupVM.RefreshClanList` 遍历 `Kingdom.Clans`、只过滤
        ///      `FactionHelper.CanClanBeGrantedFief`（＝非雇佣兵、非玩家家族）⇒ **原版那个弹窗当时就能看到它**。
        /// ⇒ 现改为：**去掉硬上限**（分页已能承载任意长度），排序改为 **封地数升序 → 影响力降序** ——
        ///    正好落在本方法自己的口径"领地尚不算多者"上，**新家族（0 封地）排最前**，君主一眼就能分出去。
        /// </summary>
        private static List<Clan> GrantCandidates(Kingdom kingdom)
        {
            if (kingdom?.Clans == null) return new List<Clan>();
            return kingdom.Clans
                .Where(c => c?.Leader != null && c != kingdom.RulingClan
                            && (c.Fiefs?.Count ?? 0) < FiefAuctionEngine.MaxFiefsForBid)
                .OrderBy(c => c.Fiefs?.Count ?? 0)               // 无地/少地者优先（本方法口径）
                .ThenByDescending(c => c.Influence)              // 同级按影响力
                .ToList();
        }
    }
}
