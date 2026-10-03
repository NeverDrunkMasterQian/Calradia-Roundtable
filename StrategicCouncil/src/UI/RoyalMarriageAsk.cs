using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **AI 向玩家家族求配 ⇒ 弹确认框**（案一《王恩与皇室赐婚》§六 · **红线 8：不代玩家决策**）。
    ///
    /// 为什么单列一类而不并进"恩典·皇家私恩"（`GraceUI.ShowDowryTargets` / `ShowBrokerPairs`）：那些是**玩家自己发起**的入口，
    /// 本类是被动应答"**别人来问玩家**"，触发源也不同（每日 tick 排队）—— 分开更好守。
    /// 弹屏走项目自有的 `M2ChoiceScreen.Request`（它内部排队、次日帧处理）⇒ 在 tick 里调用是安全的。
    /// </summary>
    public static class RoyalMarriageAsk
    {
        public static void Ask(Kingdom kingdom, KingdomState state, Clan playerClan)
        {
            if (kingdom?.RulingClan == null || playerClan == null || !MatchmakingEngine.Enabled) return;

            var bride = MatchmakingEngine.FindEligible(kingdom.RulingClan, true);
            var groom = MatchmakingEngine.FindEligible(playerClan, null);
            bool feasible = bride != null && groom != null;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("yes",
                    Localizer.Pick("应允（结这门亲）", "Accept the match"),
                    Localizer.Pick($"关系 +{MatchmakingEngine.DowryRelationGain}、君恩 +{MatchmakingEngine.DowryRoyalFavor:F0}",
                                   $"Relation +{MatchmakingEngine.DowryRelationGain}, favour +{MatchmakingEngine.DowryRoyalFavor:F0}"),
                    feasible, feasible ? null : Localizer.Pick("对方暂无可婚人选", "No eligible match right now"), null),
                new M2ChoiceItem("no",
                    Localizer.Pick("婉拒", "Decline"),
                    Localizer.Pick($"关系 -{MatchWillingness.RefusalRelationPenalty}（面子）",
                                   $"Relation -{MatchWillingness.RefusalRelationPenalty}"),
                    true, null, null),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("求配", "Marriage proposal"),
                HeadLine = feasible
                    ? Localizer.Pick($"{kingdom.RulingClan.Name} 愿将 {bride.Name} 嫁入你的家族（{groom.Name}）",
                                     $"{kingdom.RulingClan.Name} offers {bride.Name} to your house ({groom.Name})")
                    : Localizer.Pick($"{kingdom.RulingClan.Name} 提出求配，但眼下没有可婚的人",
                                     $"{kingdom.RulingClan.Name} proposes a match, but nobody is eligible"),
                FootNote = Localizer.Pick("这是**求配**、不是抢亲：你不点头，婚事不办。",
                                          "This is a proposal, not a grab: nothing happens unless you accept."),
                Items = items,
                PrimaryLabel = Localizer.Pick("决定", "Decide"),
                LogTag = "[赐婚]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == "yes") MatchmakingEngine.Dowry(kingdom, state, playerClan);
                    else MatchmakingEngine.NotePlayerRefusal(kingdom, playerClan);
                },
                OnCancel = () => { },
            });
        }
    }
}
