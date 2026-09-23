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
    /// 御前会议 · 议协防（2026-09-10）：君主**主动**为某座城调拨守备，
    /// 不必等敌军打到门口、由封臣张口求援才被动批驳。
    ///
    /// 后果与批准一次协防请求完全一致（自出兵家族名下城池抽调民兵 + 请求方按 1 民兵 = 10 第纳尔付款；**不扣繁荣度**），
    /// 差别只在**发起方**：这里是君主先手加强防务。
    /// 城若由封臣领有，仍向其索取影响力——受益者付费；王室自领则由王室自担。
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：展示层由原生 `MultiSelectionInquiryData` 换成自绘
    /// <see cref="M2ChoiceScreen"/>（通用选择界面）。**据点过滤、代价口径、引擎调用一字未改**。
    /// 原生路径保留作兜底（MCM「新版自绘界面」关闭即回退）。
    /// </summary>
    public static class DefenseCouncilUI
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
                RoundtableDiagnostics.LogError($"[协防] 主动协防界面异常：{ex.GetType().Name}: {ex.Message}");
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
            var list = Settlement.All
                .Where(s => s != null && (s.IsTown || s.IsCastle) && s.MapFaction == kingdom)
                .OrderByDescending(s => s.IsTown ? 1 : 0)
                .ToList();

            if (list.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("privy_defense_none"));
                Reset();
                return;
            }

            if (M2Ui.Enabled)
            {
                var items = new List<M2ChoiceItem>();
                foreach (var s in list)
                    items.Add(BuildItem(kingdom, s));

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("privy_defense_title"),
                    HeadLine = Localizer.Get("privy_defense_desc"),
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("ui_choice_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("privy_defense_confirm"),
                    CancelLabel = Localizer.Get("privy_agenda_cancel"),
                    LogTag = "[协防]",
                    OnConfirm = ids =>
                    {
                        try
                        {
                            var s = Settlement.All.FirstOrDefault(x => x.StringId == ids[0]);
                            if (s != null)
                                DefenseRequestEngine.ProactiveReinforce(
                                    kingdom, RoundtableEngine.GetOrCreateState(kingdom), s);
                        }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[协防] 主动调拨异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        finally { Reset(); }
                    },
                    OnCancel = Reset,
                });
                return;
            }

            var options = list.Select(s =>
            {
                var owner = s.OwnerClan;
                string ownerName = owner?.Name?.ToString() ?? "?";
                bool crownOwned = owner != null && owner == kingdom.RulingClan;

                int myMilitia = DefenseRequestEngine.ClanMilitiaAvailable(Clan.PlayerClan, s);
                string hint = crownOwned
                    ? string.Format(Localizer.Get("privy_defense_own_detail"), ownerName, myMilitia)
                    : string.Format(Localizer.Get("privy_defense_pay_detail"), ownerName, myMilitia,
                        DefenseRequestEngine.DenarsPerMilitia, DefenseRequestEngine.InfluencePerMilitia);

                return new InquiryElement(s, s.Name.ToString(), null, true, hint);
            }).ToList();

            var data = new MultiSelectionInquiryData(
                Localizer.Get("privy_defense_title"),
                Localizer.Get("privy_defense_desc"),
                options, true, 1, 1,
                Localizer.Get("privy_defense_confirm"), Localizer.Get("privy_agenda_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel != null && sel.Count > 0 && sel[0].Identifier is Settlement s)
                            DefenseRequestEngine.ProactiveReinforce(
                                kingdom, RoundtableEngine.GetOrCreateState(kingdom), s);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[协防] 主动调拨异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally { Reset(); }
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>把一座据点装成自绘界面的一行：右列放短提示，长说明进详情带。</summary>
        private static M2ChoiceItem BuildItem(Kingdom kingdom, Settlement s)
        {
            var owner = s.OwnerClan;
            string ownerName = owner?.Name?.ToString() ?? "?";
            bool crownOwned = owner != null && owner == kingdom.RulingClan;
            int myMilitia = DefenseRequestEngine.ClanMilitiaAvailable(Clan.PlayerClan, s);

            string hint = string.Format(Localizer.Get("privy_defense_own_hint"), ownerName, myMilitia);
            string detail = crownOwned
                ? string.Format(Localizer.Get("privy_defense_own_detail"), ownerName, myMilitia)
                : string.Format(Localizer.Get("privy_defense_pay_detail"), ownerName, myMilitia,
                    DefenseRequestEngine.DenarsPerMilitia, DefenseRequestEngine.InfluencePerMilitia);

            return new M2ChoiceItem(s.StringId, s.Name.ToString(), hint, true, null, detail);
        }
    }
}
