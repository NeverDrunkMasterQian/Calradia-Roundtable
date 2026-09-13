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
    /// 御前会议 · 催办分封（2026-09-10）：把某座城的归属流程**立刻推进**，
    /// 不必再干等 AuctionDelayDays（开分封圆桌）、VassalRequestDelayDays（接受申领）或竞标期满。
    ///
    /// 存在理由：城的归属悬而未决时，玩家只能眼看日子一天天过去却无从插手，
    /// 而"催办"本就是君主在御前会议上最自然的一项权力。
    /// 具体推进到哪一步由 <see cref="FiefAuctionEngine.Expedite"/> 按当前阶段决定，此处只负责选城。
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：展示层换成自绘 <see cref="M2ChoiceScreen"/>；
    /// 原生路径保留作兜底（MCM「新版自绘界面」关闭即回退）。
    /// </summary>
    public static class FiefExpediteUI
    {
        private static Kingdom _pending;
        private static bool _showing;

        /// <summary>由议事单（PrivyCouncilUI）调用：登记并延后到下一帧弹出。</summary>
        public static void Request(Kingdom kingdom) => _pending = kingdom;

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;

            var kingdom = _pending;
            _showing = true;
            try
            {
                Show(kingdom);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[分封] 催办界面异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset()
        {
            _showing = false;
            _pending = null;
        }

        private static void Show(Kingdom kingdom)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var pending = (state.ActiveAuctions ?? new Dictionary<string, FiefAuctionState>())
                .Values.Where(a => a != null && !a.Finalized)
                .ToList();

            if (pending.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("privy_expedite_none"));
                Reset();
                return;
            }

            if (M2Ui.Enabled)
            {
                var items = pending.Select(a =>
                {
                    var s = Settlement.All.FirstOrDefault(x => x.StringId == a.SettlementId);
                    string name = s != null ? s.Name.ToString() : a.SettlementName;
                    return new M2ChoiceItem(a.SettlementId, name, StageText(a), true, null,
                        string.Format(Localizer.Get("privy_expedite_item_detail"),
                            a.BasePrice, StageText(a)));
                }).ToList();

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("privy_expedite_title"),
                    HeadLine = Localizer.Get("privy_expedite_desc"),
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("ui_choice_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("privy_expedite_confirm"),
                    CancelLabel = Localizer.Get("privy_agenda_cancel"),
                    LogTag = "[分封]",
                    OnConfirm = ids =>
                    {
                        try { Expedite(kingdom, state, ids[0]); }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[分封] 催办异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        finally { Reset(); }
                    },
                    OnCancel = Reset,
                });
                return;
            }

            var options = pending.Select(a =>
            {
                var s = Settlement.All.FirstOrDefault(x => x.StringId == a.SettlementId);
                string name = s != null ? s.Name.ToString() : a.SettlementName;
                return new InquiryElement(a, name, null, true,
                    string.Format(Localizer.Get("privy_expedite_item_hint"),
                        a.BasePrice, StageText(a)));
            }).ToList();

            var data = new MultiSelectionInquiryData(
                Localizer.Get("privy_expedite_title"),
                Localizer.Get("privy_expedite_desc"),
                options, true, 1, 1,
                Localizer.Get("privy_expedite_confirm"), Localizer.Get("privy_agenda_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel != null && sel.Count > 0 && sel[0].Identifier is FiefAuctionState a)
                            ExpediteByState(kingdom, state, a);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[分封] 催办异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally { Reset(); }
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>催办某城（自绘路径：按 SettlementId 找回状态对象）。</summary>
        private static void Expedite(Kingdom kingdom, KingdomState state, string settlementId)
        {
            var a = (state.ActiveAuctions ?? new Dictionary<string, FiefAuctionState>())
                .Values.FirstOrDefault(x => x != null && x.SettlementId == settlementId);
            if (a == null)
            {
                RoundtableDiagnostics.LogError($"[分封] 催办失败：找不到 {settlementId} 的分封记录（可能已落定）");
                return;
            }
            ExpediteByState(kingdom, state, a);
        }

        private static void ExpediteByState(Kingdom kingdom, KingdomState state, FiefAuctionState a)
        {
            // 尚未定夺处置方式且玩家是君主 → 直接开分封圆桌（引擎层不碰 UI，故在此接管）
            if (!a.GrantDecided && RoundtableEngine.IsPlayerRuler(kingdom))
                FiefGrantUI.TryShow(kingdom, state, a);
            else
                FiefAuctionEngine.Expedite(kingdom, state, a);
        }

        /// <summary>这座城当前卡在哪一步——先让看见，再谈催办。</summary>
        private static string StageText(FiefAuctionState a)
        {
            if (!a.GrantDecided) return Localizer.Get("privy_expedite_stage_undecided");
            if (a.GrantMode == FiefGrantMode.Auction) return Localizer.Get("privy_expedite_stage_auction");
            if (a.GrantMode == FiefGrantMode.KeepByRuler)
                return FiefAuctionEngine.IsRequestOpen(a)
                    ? Localizer.Get("privy_expedite_stage_keep_open")
                    : Localizer.Get("privy_expedite_stage_keep_closed");
            return Localizer.Get("privy_expedite_stage_pending");
        }
    }
}
