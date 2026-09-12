using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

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
    ///
    /// ⚠ 2026-09-12 全套 UI 重建：展示层换成自绘 <see cref="M2ChoiceScreen"/>（两级列表）。
    /// 代价口径、不忠震荡算法、引擎调用一字未改；原生路径保留作兜底。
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

        /// <summary>第一级：列出四种政体，标注当前所属（现行政体不可选，点它只说明原因）。</summary>
        private static void ShowList(Kingdom kingdom)
        {
            var current = RoundtableEngine.GetGovernment(kingdom);
            string headLine = string.Format(Localizer.Get("gov_desc"),
                kingdom.Name, current.Name, ReformInfluenceCost, ReformGoldCost);

            if (M2Ui.Enabled)
            {
                var items = new List<M2ChoiceItem>();
                foreach (var p in GovernmentTypes.All)
                {
                    bool isCurrent = p.Type == current.Type;
                    items.Add(new M2ChoiceItem(
                        p.Type.ToString(),
                        $"{p.Name}（{p.NameEn}）" + (isCurrent ? " ← 现行" : ""),
                        isCurrent ? "现行政体" : "可改为",
                        !isCurrent,
                        isCurrent ? "这就是本国现行政体，无需改革。" : null,
                        p.Summary));
                }

                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("gov_title"),
                    HeadLine = headLine,
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("ui_choice_footnote"),
                    Items = items,
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("gov_confirm"),
                    CancelLabel = Localizer.Get("gov_cancel"),
                    LogTag = "[政体]",
                    OnConfirm = ids =>
                    {
                        try
                        {
                            if (!Enum.TryParse(ids[0], out GovernmentType target))
                            {
                                RoundtableDiagnostics.LogError($"[政体] 无法识别的政体标识：{ids[0]}");
                                Reset();
                                return;
                            }
                            Confirm(kingdom, target);
                            return;   // 交接到第二级，本层不复位
                        }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[政体] 选择异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        Reset();
                    },
                    OnCancel = Reset,
                });
                return;
            }

            var options = new List<InquiryElement>();
            foreach (var p in GovernmentTypes.All)
            {
                bool isCurrent = p.Type == current.Type;
                options.Add(new InquiryElement(p.Type, $"{p.Name}（{p.NameEn}）" + (isCurrent ? " ← 现行" : ""),
                    null, !isCurrent, p.Summary));
            }

            var data = new MultiSelectionInquiryData(
                Localizer.Get("gov_title"),
                headLine,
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
            string affordDetail = canAfford
                ? profile.Summary + " 改革会引发一轮不忠震荡（反对者尤甚）。"
                : $"付不起：需 {ReformInfluenceCost} 影响力与 {ReformGoldCost} 第纳尔。";

            if (M2Ui.Enabled)
            {
                M2ChoiceScreen.Request(new M2ChoiceRequest
                {
                    Title = Localizer.Get("gov_confirm_title"),
                    HeadLine = string.Format(Localizer.Get("gov_confirm_desc"), profile.Name, profile.Summary),
                    SubLine = Localizer.Get("ui_choice_hint_line"),
                    FootNote = Localizer.Get("ui_choice_footnote"),
                    Items = new List<M2ChoiceItem>
                    {
                        new M2ChoiceItem("ok",
                            string.Format(Localizer.Get("gov_apply"), profile.Name),
                            canAfford ? $"扣 {ReformInfluenceCost} 影响力 / {ReformGoldCost} 第纳尔" : "付不起",
                            canAfford, canAfford ? null : affordDetail, affordDetail),
                    },
                    MultiSelect = false,
                    PrimaryLabel = Localizer.Get("gov_apply_yes"),
                    CancelLabel = Localizer.Get("gov_cancel"),
                    LogTag = "[政体]",
                    OnConfirm = ids =>
                    {
                        try { Apply(kingdom, target); }
                        catch (Exception ex)
                        {
                            RoundtableDiagnostics.LogError($"[政体] 改革异常：{ex.GetType().Name}: {ex.Message}");
                        }
                        finally { Reset(); }
                    },
                    OnCancel = Reset,
                });
                return;
            }

            var options = new List<InquiryElement>
            {
                new InquiryElement("ok",
                    string.Format(Localizer.Get("gov_apply"), profile.Name),
                    null, canAfford, affordDetail),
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
