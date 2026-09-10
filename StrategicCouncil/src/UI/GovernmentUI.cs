using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 御前会议 · **议政体**（2026-09-11 政体更新）。
    ///
    /// 定位：政体是"这个国家怎么议事、怎么执行"的根本制度，**只有君主能改**——
    /// 封臣连提案权都是被制度给的，自然谈不上改制度（该议题在议事单里对封臣不显示）。
    ///
    /// 改革不是免费的：
    ///   · 一次性付**影响力 + 第纳尔**（改制度要压得住场面、也要喂饱人）；
    ///   · 并触发**一轮不忠震荡**——换制度必有人失势，反对者尤其不满。
    /// 这条代价是刻意的：否则玩家可以每次开会都换一次政体、把制度当调参面板。
    /// </summary>
    public static class GovernmentUI
    {
        /// <summary>改革需支付的影响力。</summary>
        public const int ReformInfluenceCost = 200;

        /// <summary>改革需支付的第纳尔。</summary>
        public const int ReformGoldCost = 50000;

        /// <summary>改革的不忠震荡：与统治家族关系为负的家族（失势者）额外多受多少。</summary>
        private const float ReformShockDisliked = 1.5f;

        /// <summary>改革的不忠震荡：其余家族的基础值（制度变动本身令人不安）。</summary>
        private const float ReformShockNeutral = 0.5f;

        private static Kingdom _pending;
        private static bool _showing;

        public static void Request(Kingdom kingdom) { _pending = kingdom; }

        /// <summary>由 RoundtableSubModule.OnApplicationTick 每帧驱动。</summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;
            var kingdom = _pending;
            _showing = true;
            try { ShowList(kingdom); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[政体] 界面异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset() { _showing = false; _pending = null; }

        /// <summary>第一级：列出四种政体，标注当前所属。</summary>
        private static void ShowList(Kingdom kingdom)
        {
            var current = RoundtableEngine.GetGovernment(kingdom);
            var options = new List<InquiryElement>();

            foreach (var p in GovernmentTypes.All)
            {
                bool isCurrent = p.Type == current.Type;
                options.Add(new InquiryElement(p.Type, $"{p.Name}（{p.NameEn}）" + (isCurrent ? " ← 现行" : ""),
                    null, !isCurrent, p.Summary));
            }

            var data = new MultiSelectionInquiryData(
                Localizer.Get("gov_title"),
                string.Format(Localizer.Get("gov_desc"),
                    kingdom.Name, current.Name, ReformInfluenceCost, ReformGoldCost),
                options, true, 1, 1,
                Localizer.Get("gov_confirm"), Localizer.Get("gov_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try
                    {
                        if (sel == null || sel.Count == 0 || !(sel[0].Identifier is GovernmentType target)) return;
                        Confirm(kingdom, target);
                        return;   // 交接到第二级，本层不复位
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[政体] 选择异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    Reset();
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>第二级：确认代价与后果（不忠震荡），确认后才真正切换。</summary>
        private static void Confirm(Kingdom kingdom, GovernmentType target)
        {
            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) { Reset(); return; }

            var profile = GovernmentTypes.ByType(target);
            bool canAfford = playerClan.Influence >= ReformInfluenceCost && playerClan.Gold >= ReformGoldCost;

            var options = new List<InquiryElement>
            {
                new InquiryElement("ok",
                    string.Format(Localizer.Get("gov_apply"), profile.Name),
                    null, canAfford,
                    canAfford
                        ? profile.Summary + " 改革会引发一轮不忠震荡（反对者尤甚）。"
                        : $"付不起：需 {ReformInfluenceCost} 影响力与 {ReformGoldCost} 第纳尔。"),
            };

            var data = new MultiSelectionInquiryData(
                Localizer.Get("gov_confirm_title"),
                string.Format(Localizer.Get("gov_confirm_desc"), profile.Name, profile.Summary),
                options, true, 1, 1,
                Localizer.Get("gov_apply_yes"), Localizer.Get("gov_cancel"),
                (List<InquiryElement> sel) =>
                {
                    try { Apply(kingdom, target); }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError($"[政体] 改革异常：{ex.GetType().Name}: {ex.Message}");
                    }
                    finally { Reset(); }
                },
                (List<InquiryElement> sel) => { Reset(); },
                "", false);

            MBInformationManager.ShowMultiSelectionInquiry(data, true, false);
        }

        /// <summary>
        /// 执行改革：扣代价 → 切换政体 → 记一轮不忠震荡。
        /// **政体是 `KingdomState.Government`（可空）**：改革后即为具体值，随存档持久化。
        /// </summary>
        public static void Apply(Kingdom kingdom, GovernmentType target)
        {
            if (kingdom == null) return;
            var playerClan = Clan.PlayerClan;
            if (playerClan?.Leader == null) return;

            if (playerClan.Influence < ReformInfluenceCost || playerClan.Gold < ReformGoldCost)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("gov_cannot_afford"));
                return;
            }

            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var before = RoundtableEngine.GetGovernment(kingdom).Name;
            var after = GovernmentTypes.ByType(target);

            playerClan.Leader.ChangeHeroGold(-ReformGoldCost);
            playerClan.Influence -= ReformInfluenceCost;

            state.Government = target;

            // 不忠震荡：换制度必有人失势
            state.ObedienceRecords ??= new List<ClanObedienceRecord>();
            foreach (var clan in kingdom.Clans)
            {
                if (clan?.Leader == null || clan == kingdom.RulingClan) continue;
                var rec = state.ObedienceRecords.FirstOrDefault(r => r.ClanId == clan.StringId);
                if (rec == null)
                {
                    rec = new ClanObedienceRecord { ClanId = clan.StringId };
                    state.ObedienceRecords.Add(rec);
                }
                int rel = kingdom.RulingClan != null ? clan.GetRelationWithClan(kingdom.RulingClan) : 0;
                float shock = rel < 0 ? ReformShockDisliked : ReformShockNeutral;
                rec.DisloyaltyScore = Math.Min(10f, rec.DisloyaltyScore + shock);
                rec.Violations.Add(new ViolationEntry
                {
                    Description = $"政体改革（{before} → {after.Name}）",
                    Severity = shock,
                });
            }

            RoundtableDiagnostics.Log(
                $"[政体] {kingdom.Name} 的政体由「{before}」改为「{after.Name}」"
                + $"（代价：影响力 {ReformInfluenceCost}、{ReformGoldCost} 第纳尔；引发一轮不忠震荡）");
            RoundtableDiagnostics.Notify(
                $"[政体] 本国政体已改为「{after.Name}」——下一场圆桌会议起按新制度议事。");
        }
    }
}
