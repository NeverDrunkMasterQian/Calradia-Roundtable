using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **AI 向玩家家族求配 ⇒ 弹自绘确认页**（案一《王恩与皇室赐婚》§六 · **红线 8：不代玩家决策**）。
    ///
    /// 为什么单列一类而不并进"恩典·皇家私恩"（`GraceUI.ShowDowryTargets` / `ShowBrokerPairs`）：那些是**玩家自己发起**的入口，
    /// 本类是被动应答"**别人来问玩家**"，触发源也不同（每日 tick 排队）—— 分开更好守。
    ///
    /// **2026-10-04 · 否决权批次四**：本入口改走统一"待表态"闸口 `ConsentAsk` ——
    /// 一是**并进队列**（原先直接 `M2ChoiceScreen.Request`：屏被别的入口占用时会被**静默拒收** ⇒ 求配白丢），
    /// 二是**双等待**（战斗／对话／菜单等宿主不可挂时**原地等**，不消耗请求）；文案与落账**保持原文**
    /// （婉拒 = `MatchmakingEngine.NotePlayerRefusal`，关系 −{MatchWillingness.RefusalRelationPenalty}）。
    /// </summary>
    public static class RoyalMarriageAsk
    {
        public static void Ask(Kingdom kingdom, KingdomState state, Clan playerClan, Hero royal, Hero spouse)
        {
            if (kingdom?.RulingClan == null || playerClan == null || !MatchmakingEngine.Enabled) return;

            if (royal == null || spouse == null || royal.IsFemale == spouse.IsFemale) return;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem("yes",
                    Localizer.Pick("应允", "Accept"),
                    Localizer.Pick($"皇室 {royal.Name}（{(royal.IsFemale ? "女" : "男")}）入你家，与 {spouse.Name} 成婚",
                                   $"Royal {royal.Name} joins your house and marries {spouse.Name}"),
                    true, null,
                    Localizer.Pick($"+关系 {MatchmakingEngine.DowryRelationGain}｜君恩 +{MatchmakingEngine.DowryRoyalFavor:F0}（成婚后**加入你的家族**）",
                                   $"+relation {MatchmakingEngine.DowryRelationGain}, favour +{MatchmakingEngine.DowryRoyalFavor:F0}")),
                new M2ChoiceItem("no",
                    Localizer.Pick("婉拒", "Decline"),
                    Localizer.Pick($"驳皇室的面子：关系 −{MatchWillingness.RefusalRelationPenalty}",
                                   $"Face cost: relation -{MatchWillingness.RefusalRelationPenalty}"),
                    true, null, null),
            };

            // ★ **批次四**：交统一闸口 ⇒ 入队（一次只放一条）；婉拒走**同一条落账路径**（`NotePlayerRefusal`）。
            ConsentAsk.Enqueue(new ConsentAsk.Ask
            {
                Kind = ConsentEngine.RequestKind.Marriage,
                From = kingdom.RulingClan,
                To = playerClan,
                Title = Localizer.Pick("皇室赐婚 · 求配（须你应允）", "Royal match - your consent"),
                HeadLine = Localizer.Pick($"{kingdom.Name} 君主想把皇室 {royal.Name}（{(royal.IsFemale ? "女" : "男")}）配给你家的 {spouse.Name}。",
                                          $"The ruler offers royal {royal.Name} to your {spouse.Name}."),
                FootNote = Localizer.Pick("求配 ≠ 抢亲：应允才办；婉拒只掉面子，不结仇。", "Consent required; declining only costs face."),
                CustomItems = items,
                PrimaryLabel = Localizer.Pick("答复", "Answer"),
                RefuseRelation = MatchWillingness.RefusalRelationPenalty,
                OnAccept = () => MatchmakingEngine.RoyalJoinClan(kingdom, state, playerClan, royal, spouse),
                OnRefuse = () => MatchmakingEngine.NotePlayerRefusal(kingdom, playerClan),
                LogTag = "[赐婚]",
            });
        }
    }
}
