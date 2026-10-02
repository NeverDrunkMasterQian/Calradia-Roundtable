using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **赐婚屏**（**2026-10-03 第 4 批** ·《王恩与皇室赐婚》§六"两入口，一套引擎"）。
    ///
    /// 一屏装两档（用户"三跳以内"）：议事单（1）→ **本屏**（2）→ 确认（3）✅
    /// · `嫁女:<家Id>` —— 皇室嫁女（关系 +20、君恩 +2；门槛：与君主关系 ≥ 0）；
    /// · `撮合:<家A>|<家B>` —— 撮合两家族（两家 +15；君主与两家各 +5、各记君恩 +1；门槛：两家关系 ≥ −10）。
    ///
    /// 置灰行**仍可点**、点开给 `DisabledReason`（指北"指示性"：不静默）。
    /// 文案走 `Localizer.Pick(zh, en)` ⇒ 零新增键（`match_reason_*` 少数键随本批一起入库）。
    /// **不做**（草稿 §六 明列）：跨国婚姻、玩家自家成员婚姻。
    /// </summary>
    public static class RoyalMarriageUI
    {
        /// <summary>撮合候选对的显示上限（避免列表爆炸：只看"两家都有可婚成员"的组合）。</summary>
        private const int MaxBrokerRows = 6;

        public static void Show(Kingdom kingdom)
        {
            if (kingdom == null || !MatchmakingEngine.Enabled) return;

            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            // ① 皇室嫁女（每家一行）
            foreach (var clan in vassals)
            {
                bool ok = MatchmakingEngine.CanDowry(kingdom, clan, out var why);
                int rel = kingdom.RulingClan.GetRelationWithClan(clan);
                items.Add(new M2ChoiceItem(
                    "嫁女:" + clan.StringId,
                    Localizer.Pick("嫁女入 " + clan.Name, "Marry into " + clan.Name),
                    Localizer.Pick($"与君主关系 {rel}（门槛 ≥ {MatchmakingEngine.DowryMinRelation}）⇒ 关系 +{MatchmakingEngine.DowryRelationGain}、君恩 +{MatchmakingEngine.DowryRoyalFavor:F0}",
                                   $"Relation {rel} (needs >= {MatchmakingEngine.DowryMinRelation}) -> +{MatchmakingEngine.DowryRelationGain}, favour +{MatchmakingEngine.DowryRoyalFavor:F0}"),
                    ok, why,
                    Localizer.Pick("以皇室婚姻结好一家：关系与君恩即时结算；执行前复核双方仍未婚。",
                                   "Bind a house by royal marriage. Both sides are re-checked as unmarried right before applying.")));
            }

            // ② 撮合两家族（候选对）
            int pairs = 0;
            for (int i = 0; i < vassals.Count && pairs < MaxBrokerRows; i++)
            {
                for (int j = i + 1; j < vassals.Count && pairs < MaxBrokerRows; j++)
                {
                    var a = vassals[i];
                    var b = vassals[j];
                    bool ok = MatchmakingEngine.CanBroker(kingdom, a, b, out var why);
                    int rel = a.GetRelationWithClan(b);
                    if (!ok && rel < MatchmakingEngine.BrokerMinRelation - 20) continue;   // 太差的不铺屏

                    items.Add(new M2ChoiceItem(
                        "撮合:" + a.StringId + "|" + b.StringId,
                        Localizer.Pick($"撮合 {a.Name} × {b.Name}", $"Match {a.Name} x {b.Name}"),
                        Localizer.Pick($"两家关系 {rel}（门槛 ≥ {MatchmakingEngine.BrokerMinRelation}）⇒ 两家 +{MatchmakingEngine.BrokerRelationGain}；君主与两家各 +{MatchmakingEngine.BrokerRulerRelationGain}、各记君恩 +{MatchmakingEngine.BrokerRoyalFavor:F0}",
                                       $"Relation {rel} (needs >= {MatchmakingEngine.BrokerMinRelation}) -> both +{MatchmakingEngine.BrokerRelationGain}; ruler +{MatchmakingEngine.BrokerRulerRelationGain} with each, favour +{MatchmakingEngine.BrokerRoyalFavor:F0} each"),
                        ok, why,
                        Localizer.Pick("做媒之情：两家受惠、君主与两家都更近；派系敌对的缓解待机制七落地后接上。",
                                       "Broker a match: both houses gain, and so does your standing with them.")));
                    pairs++;
                }
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("赐婚", "Royal Marriage"),
                HeadLine = Localizer.Pick("皇室赐婚两档：嫁女（重恩）与撮合（做媒）—— 效果与门槛都写在右列。",
                                          "Royal marriage: dowry (great favour) and brokering (matchmaking)."),
                FootNote = Localizer.Pick("选中一行查看细节；置灰行点开有原因。ESC ＝ 不办。",
                                          "Pick a row for details; greyed rows explain why. ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("就这么办", "Arrange it"),
                LogTag = "[赐婚]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    Apply(kingdom, state, ids[0]);
                },
                OnCancel = () => { },
            });
        }

        private static void Apply(Kingdom kingdom, KingdomState state, string id)
        {
            if (string.IsNullOrEmpty(id)) return;

            if (id.StartsWith("嫁女:"))
            {
                var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == id.Substring(3));
                if (clan != null) MatchmakingEngine.Dowry(kingdom, state, clan);
                return;
            }

            if (id.StartsWith("撮合:"))
            {
                var parts = id.Substring(3).Split('|');
                if (parts.Length != 2) return;
                var a = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == parts[0]);
                var b = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == parts[1]);
                if (a != null && b != null) MatchmakingEngine.Broker(kingdom, state, a, b);
            }
        }
    }
}
