using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **恩典屏 · 三层操作流**（**2026-10-03 重构**；用户确认的操作逻辑图）。
    ///
    /// 议事单（1）→ **L1 主菜单**（恒为已定妥的档位，永远可点）→ **L2 选对象**（右列＝该档下的**真实代价**）
    /// → **L3 最终条件确认**（赦免＝单行"就这样办"；赏赐＝额度档位，选中即执行）⇒ **流程结束**。
    ///
    /// 三条贯穿规则（用户 2026-10-03 拍板）：
    /// ① **一屏一层、每屏少项**（L1/L2 结构稳定；对象列表按 7 行一页）；
    /// ② **不静默**：不可选项仍在、仍可点，点开在详情带写原因；
    /// ③ **代价分层出现**：L1 写规则、L2 写"对这个人做这件事的实际值"、L3 写最终汇总。
    ///
    /// **放空纪律**（用户 2026-10-03："没确定具体做什么就不做，放空"）：
    /// **褫夺**（罚）与 **赏·封地／赏·物品** 的口径未定妥 ⇒ **本版不出现**（不占位、不置灰），定妥再加。
    ///
    /// 文案一律 `Localizer.Pick(中, 英)` ⇒ 零新增键、双语同处一行、不会出现键名残留。
    /// </summary>
    public static class GraceUI
    {
        private const string KindPardon = "pardon";
        private const string KindReward = "reward";

        /// <summary>赏赐额度档（全部落在草稿 §四 的 1000~50000 区间内）。</summary>
        private static readonly int[] RewardTiers = { 1000, 5000, 10000, 20000, 50000 };

        // ── L1 主菜单 ────────────────────────────────────────────────────────
        public static void Show(Kingdom kingdom)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(KindPardon,
                    Localizer.Pick("赦免", "Pardon"),
                    Localizer.Pick($"影响力 {GraceEngine.PardonInfluenceCost} ＋ 2000×不忠值 ⇒ 不忠清零、关系 +{GraceEngine.PardonRelationGain}",
                                   $"{GraceEngine.PardonInfluenceCost} influence + 2000 per disloyalty -> cleared, relation +{GraceEngine.PardonRelationGain}"),
                    true, null,
                    Localizer.Pick("以威赦罪：先看谁在等你开恩，再逐家核价。",
                                   "Pardon: see who is waiting for mercy, then price it per house.")),
                new M2ChoiceItem(KindReward,
                    Localizer.Pick("赏赐", "Reward"),
                    Localizer.Pick($"资金 {GraceEngine.RewardGoldMin}~{GraceEngine.RewardGoldMax} ⇒ 关系 +1~+{GraceEngine.RewardGoldRelationCap}、君恩 +1",
                                   $"Gold {GraceEngine.RewardGoldMin}-{GraceEngine.RewardGoldMax} -> relation +1..+{GraceEngine.RewardGoldRelationCap}, favour +1"),
                    true, null,
                    Localizer.Pick("以恩结好：从君库直拨族长（钱账两清，不记人情）。",
                                   "Reward: pay straight from the treasury to a clan leader.")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("恩典", "Royal Grace"),
                HeadLine = Localizer.Pick("君主之惠，可施亦可夺 —— 先选一档。",
                                          "Royal grace: give it - then pick whom."),
                FootNote = Localizer.Pick("选中一档查看细节；ESC ＝ 不办。",
                                          "Pick a kind for details; ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("进入", "Continue"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenTargets(kingdom, ids[0]); },
                OnCancel = () => { },
            });
        }

        // ── L2 选对象（右列＝该档下的真实代价）───────────────────────────────
        private static void OpenTargets(Kingdom kingdom, string kind)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            foreach (var clan in vassals)
            {
                if (kind == KindPardon)
                {
                    float dis = GraceEngine.DisloyaltyOf(state, clan);
                    bool ok = GraceEngine.CanPardon(kingdom, state, clan, out var why);
                    items.Add(new M2ChoiceItem("t:" + clan.StringId,
                        Localizer.Pick($"赦免 {clan.Name}", $"Pardon {clan.Name}"),
                        Localizer.Pick($"不忠 {dis:F1} ⇒ 付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {GraceEngine.PardonGoldCost(dis)} 金",
                                       $"Disloyalty {dis:F1} -> {GraceEngine.PardonInfluenceCost} influence + {GraceEngine.PardonGoldCost(dis)} gold"),
                        ok, why,
                        Localizer.Pick("选中后再进最终确认。", "Pick this to reach the final confirmation.")));
                }
                else
                {
                    bool ok = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out var why);
                    items.Add(new M2ChoiceItem("t:" + clan.StringId,
                        Localizer.Pick($"赏赐 {clan.Name}", $"Reward {clan.Name}"),
                        Localizer.Pick($"君恩累计 {GraceEngine.RoyalFavorOf(state, clan)}（窗口 720 天）",
                                       $"Royal favour so far: {GraceEngine.RoyalFavorOf(state, clan)}"),
                        ok, why,
                        Localizer.Pick("选中后再进最终确认并选额度。", "Pick this to choose the amount next.")));
                }
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick(kind == KindPardon ? "赦免 · 选对象" : "赏赐 · 选对象",
                                       kind == KindPardon ? "Pardon - pick a house" : "Reward - pick a house"),
                HeadLine = Localizer.Pick("右列是该家在当前档位下的实际代价；灰行点开有原因。",
                                          "The right column is the real cost for that house."),
                FootNote = Localizer.Pick("选中一家，进入最终确认。", "Pick one house; the next screen confirms."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenFinal(kingdom, kind, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        // ── L3 最终条件确认（选中即执行）─────────────────────────────────────
        private static void OpenFinal(Kingdom kingdom, string kind, string clanId)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == clanId);
            if (clan == null) return;

            var items = new List<M2ChoiceItem>();

            if (kind == KindPardon)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                int gold = GraceEngine.PardonGoldCost(dis);
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 赦免", "Do it - pardon"),
                    Localizer.Pick($"君主付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {gold} 金", $"Ruler pays {GraceEngine.PardonInfluenceCost} influence + {gold} gold"),
                    GraceEngine.CanPardon(kingdom, state, clan, out var why), why,
                    Localizer.Pick($"{clan.Name}：不忠 {dis:F1} → 0｜关系 +{GraceEngine.PardonRelationGain}｜君恩 +1",
                                   $"{clan.Name}: disloyalty {dis:F1} -> 0, relation +{GraceEngine.PardonRelationGain}, favour +1")));
            }
            else
            {
                foreach (int amount in RewardTiers)
                {
                    int gain = GraceEngine.RewardGoldRelation(amount);
                    bool ok = GraceEngine.CanRewardGold(kingdom, clan, amount, out var why);
                    items.Add(new M2ChoiceItem("go:" + amount,
                        Localizer.Pick($"赏 {amount}", $"Reward {amount}"),
                        Localizer.Pick($"君主付 {amount} ⇒ 关系 +{gain}、君恩 +1", $"Ruler pays {amount} -> relation +{gain}, favour +1"),
                        ok, why,
                        Localizer.Pick($"{clan.Name}：君恩累计 {GraceEngine.RoyalFavorOf(state, clan)}（窗口 720 天）",
                                       $"{clan.Name}: royal favour so far {GraceEngine.RoyalFavorOf(state, clan)}")));
                }
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick(kind == KindPardon ? "赦免 · 最终确认" : "赏赐 · 最终确认",
                                       kind == KindPardon ? "Pardon - confirm" : "Reward - confirm"),
                HeadLine = Localizer.Pick($"{clan.Name} —— 金额与后果如下，选中即执行。",
                                          $"{clan.Name} - the amount and consequences; picking one applies it."),
                FootNote = Localizer.Pick("ESC ＝ 回到上一步（不执行）。", "ESC = back out without applying."),
                Items = items,
                PrimaryLabel = Localizer.Pick("就这样办", "Do it"),
                LogTag = "[恩典]",
                OnConfirm = ids => Apply(kingdom, state, kind, clan, ids),
                OnCancel = () => { },
            });
        }

        private static void Apply(Kingdom kingdom, KingdomState state, string kind, Clan clan, List<string> ids)
        {
            if (ids == null || ids.Count == 0) return;
            string id = ids[0];

            if (kind == KindPardon)
            {
                if (id == "go") GraceEngine.Pardon(kingdom, state, clan);
                return;
            }

            if (id.StartsWith("go:") && int.TryParse(id.Substring(3), out int amount))
                GraceEngine.RewardGold(kingdom, state, clan, amount);
        }
    }
}
