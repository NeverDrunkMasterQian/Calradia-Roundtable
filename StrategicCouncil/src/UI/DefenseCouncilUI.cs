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
    /// 御前会议 · 议协防（2026-09-10）：君主**主动**为某座城调拨守备，
    /// 不必等敌军打到门口、由封臣张口求援才被动批驳。
    ///
    /// 后果与批准一次协防请求完全一致（地区民兵 + 被协防地区繁荣度代价），
    /// 差别只在**发起方**：这里是君主先手加强防务。
    /// 城若由封臣领有，仍向其索取影响力——受益者付费；王室自领则由王室自担。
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

            var options = list.Select(s =>
            {
                var owner = s.OwnerClan;
                string ownerName = owner?.Name?.ToString() ?? "?";
                bool crownOwned = owner != null && owner == kingdom.RulingClan;

                int myMilitia = DefenseRequestEngine.ClanMilitiaAvailable(Clan.PlayerClan, s);
                string hint = $"领有：{ownerName}；你可调动民兵 {myMilitia} 名"
                              + (crownOwned
                                  ? "（本家领地，代价由自家承担）"
                                  : $"；由 {ownerName} 按 1 民兵 = {DefenseRequestEngine.DenarsPerMilitia} 第纳尔 / "
                                    + $"{DefenseRequestEngine.InfluencePerMilitia} 影响力混合支付给你");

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
    }
}
