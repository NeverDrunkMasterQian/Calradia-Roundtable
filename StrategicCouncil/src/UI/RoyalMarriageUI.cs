using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **赐婚屏 · 三层操作流**（**2026-10-03 重构**；用户确认的操作逻辑图）。
    ///
    /// 议事单（1）→ **L1 主菜单**（嫁女 / 撮合）→ **L2 选对象**（嫁女＝目标家列表；撮合＝**候选配对**，一行＝一对）
    /// → **L3 最终条件确认** ⇒ 流程结束。
    ///
    /// **放空纪律**（用户 2026-10-03："没确定具体做什么就不做，放空"）：L1 的第 3 项**不放占位** ——
    /// 待定项（联姻缓解需先有"机制七 派系敌对"）定妥后再加。
    ///
    /// 文案一律 `Localizer.Pick(中, 英)` ⇒ 零新增键、双语同处一行、不会出现键名残留。
    /// </summary>
    public static class RoyalMarriageUI
    {
        private const string KindDowry = "dowry";
        private const string KindBroker = "broker";
        private const int MaxBrokerRows = 7;

        // ── L1 主菜单 ────────────────────────────────────────────────────────
        public static void Show(Kingdom kingdom)
        {
            if (kingdom == null || !MatchmakingEngine.Enabled) return;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(KindDowry,
                    Localizer.Pick("皇室嫁女", "Royal dowry"),
                    Localizer.Pick($"目标家关系 +{MatchmakingEngine.DowryRelationGain}、君恩 +{MatchmakingEngine.DowryRoyalFavor:F0}（门槛：与君主关系 ≥ {MatchmakingEngine.DowryMinRelation}）",
                                   $"Target +{MatchmakingEngine.DowryRelationGain} relation, favour +{MatchmakingEngine.DowryRoyalFavor:F0} (needs relation >= {MatchmakingEngine.DowryMinRelation})"),
                    true, null,
                    Localizer.Pick("从皇室嫁出一位女性成员：重恩，结好一家。",
                                   "Marry a royal bride into a house: a great favour.")),
                new M2ChoiceItem(KindBroker,
                    Localizer.Pick("撮合两家族", "Broker a match"),
                    Localizer.Pick($"两家 +{MatchmakingEngine.BrokerRelationGain}；君主与两家各 +{MatchmakingEngine.BrokerRulerRelationGain}、各记君恩 +{MatchmakingEngine.BrokerRoyalFavor:F0}（门槛：两家关系 ≥ {MatchmakingEngine.BrokerMinRelation}）",
                                   $"Both houses +{MatchmakingEngine.BrokerRelationGain}; ruler +{MatchmakingEngine.BrokerRulerRelationGain} and favour +{MatchmakingEngine.BrokerRoyalFavor:F0} with each (needs relation >= {MatchmakingEngine.BrokerMinRelation})"),
                    true, null,
                    Localizer.Pick("做媒之情：把两家缝在一起。", "Matchmaking: tie two houses together.")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("赐婚", "Royal Marriage"),
                HeadLine = Localizer.Pick("皇室赐婚 —— 先选一种方式。", "Royal marriage - pick a way first."),
                FootNote = Localizer.Pick("选中一行查看细节；ESC ＝ 不办。", "Pick a row for details; ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("进入", "Continue"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenTargets(kingdom, ids[0]); },
                OnCancel = () => { },
            });
        }

        // ── L2 选对象 ────────────────────────────────────────────────────────
        private static void OpenTargets(Kingdom kingdom, string kind)
        {
            var items = new List<M2ChoiceItem>();

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            if (kind == KindDowry)
            {
                foreach (var clan in vassals)
                {
                    int rel = kingdom.RulingClan.GetRelationWithClan(clan);
                    bool ok = MatchmakingEngine.CanDowry(kingdom, clan, out var why);
                    items.Add(new M2ChoiceItem("t:" + clan.StringId,
                        Localizer.Pick($"嫁女入 {clan.Name}", $"Marry into {clan.Name}"),
                        Localizer.Pick($"与君主关系 {rel}（门槛 ≥ {MatchmakingEngine.DowryMinRelation}）",
                                       $"Relation {rel} (needs >= {MatchmakingEngine.DowryMinRelation})"),
                        ok, why,
                        Localizer.Pick("选中后进最终确认（列出新娘与新郎）。",
                                       "Pick to reach the final confirmation (bride and groom).")));
                }
            }
            else
            {
                int pairs = 0;
                for (int i = 0; i < vassals.Count && pairs < MaxBrokerRows; i++)
                {
                    for (int j = i + 1; j < vassals.Count && pairs < MaxBrokerRows; j++)
                    {
                        var a = vassals[i];
                        var b = vassals[j];
                        int rel = a.GetRelationWithClan(b);
                        bool ok = MatchmakingEngine.CanBroker(kingdom, a, b, out var why);
                        if (!ok && rel < MatchmakingEngine.BrokerMinRelation) continue;   // 完全不达标的对不铺屏

                        items.Add(new M2ChoiceItem("p:" + a.StringId + "|" + b.StringId,
                            Localizer.Pick($"{a.Name} × {b.Name}", $"{a.Name} x {b.Name}"),
                            Localizer.Pick($"两家关系 {rel}（门槛 ≥ {MatchmakingEngine.BrokerMinRelation}）⇒ 两家 +{MatchmakingEngine.BrokerRelationGain}",
                                           $"Relation {rel} (needs >= {MatchmakingEngine.BrokerMinRelation}) -> both +{MatchmakingEngine.BrokerRelationGain}"),
                            ok, why,
                            Localizer.Pick("选中后进最终确认（列出新人）。", "Pick to reach the final confirmation.")));
                        pairs++;
                    }
                }
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick(kind == KindDowry ? "嫁女 · 选目标家" : "撮合 · 选两家",
                                       kind == KindDowry ? "Dowry - pick a house" : "Brokering - pick a pair"),
                HeadLine = Localizer.Pick("右列是关系与门槛；灰行点开有原因。",
                                          "The right column shows relation and threshold."),
                FootNote = Localizer.Pick("选中一行，进入最终确认。", "Pick a row; the next screen confirms."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenFinal(kingdom, kind, ids[0]); },
                OnCancel = () => { },
            });
        }

        // ── L3 最终条件确认 ──────────────────────────────────────────────────
        private static void OpenFinal(Kingdom kingdom, string kind, string pick)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            if (kind == KindDowry)
            {
                var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == pick.Substring(2));
                if (clan == null) return;
                var bride = MatchmakingEngine.FindEligible(kingdom.RulingClan, true);
                var groom = MatchmakingEngine.FindEligible(clan, null);
                bool ok = MatchmakingEngine.CanDowry(kingdom, clan, out var why);
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 嫁女", "Do it - dowry"),
                    Localizer.Pick($"关系 +{MatchmakingEngine.DowryRelationGain}、君恩 +{MatchmakingEngine.DowryRoyalFavor:F0}",
                                   $"Relation +{MatchmakingEngine.DowryRelationGain}, favour +{MatchmakingEngine.DowryRoyalFavor:F0}"),
                    ok, why,
                    Localizer.Pick($"{(bride == null ? "（无适龄女性）" : bride.Name.ToString())} 嫁给 {clan.Name} 的 {(groom == null ? "（无可婚成员）" : groom.Name.ToString())}",
                                   $"{(bride == null ? "(no eligible bride)" : bride.Name.ToString())} to {clan.Name}'s {(groom == null ? "(no eligible member)" : groom.Name.ToString())}")));
            }
            else
            {
                var parts = pick.Substring(2).Split('|');
                if (parts.Length != 2) return;
                var a = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == parts[0]);
                var b = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == parts[1]);
                if (a == null || b == null) return;
                var pa = MatchmakingEngine.FindEligible(a, null);
                var pb = MatchmakingEngine.FindEligible(b, null);
                bool ok = MatchmakingEngine.CanBroker(kingdom, a, b, out var why);
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 撮合", "Do it - broker"),
                    Localizer.Pick($"两家 +{MatchmakingEngine.BrokerRelationGain}；君主与两家各 +{MatchmakingEngine.BrokerRulerRelationGain}、各记君恩 +{MatchmakingEngine.BrokerRoyalFavor:F0}",
                                   $"Both +{MatchmakingEngine.BrokerRelationGain}; ruler +{MatchmakingEngine.BrokerRulerRelationGain} and favour +{MatchmakingEngine.BrokerRoyalFavor:F0} each"),
                    ok, why,
                    Localizer.Pick($"{a.Name} 的 {(pa == null ? "（无可婚成员）" : pa.Name.ToString())} × {b.Name} 的 {(pb == null ? "（无可婚成员）" : pb.Name.ToString())}",
                                   $"{a.Name}'s {(pa == null ? "(none)" : pa.Name.ToString())} x {b.Name}'s {(pb == null ? "(none)" : pb.Name.ToString())}")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("赐婚 · 最终确认", "Royal Marriage - confirm"),
                HeadLine = Localizer.Pick("双方与后果如下，选中即执行。", "Both sides and consequences; picking it applies it."),
                FootNote = Localizer.Pick("执行前会复核双方仍未婚；ESC ＝ 不办。",
                                          "Both sides are re-checked as unmarried right before applying. ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("就这样办", "Do it"),
                LogTag = "[赐婚]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0 || ids[0] != "go") return;
                    if (kind == KindDowry)
                    {
                        var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == pick.Substring(2));
                        if (clan != null) MatchmakingEngine.Dowry(kingdom, state, clan);
                    }
                    else
                    {
                        var parts = pick.Substring(2).Split('|');
                        if (parts.Length != 2) return;
                        var a = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == parts[0]);
                        var b = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == parts[1]);
                        if (a != null && b != null) MatchmakingEngine.Broker(kingdom, state, a, b);
                    }
                },
                OnCancel = () => { },
            });
        }
    }
}
