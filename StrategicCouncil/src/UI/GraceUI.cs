using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **恩典屏 · 三层操作流**（**2026-10-03 修正**：恢复 3×3 结构）
    ///
    /// **结构依据**：《王恩与皇室赐婚》§三 的 **3×3** —— 君主线三功能（恩典／御前会议／训示·派系），
    /// 而**恩典本身恒为三选项**（§三 表行 1：赦免＝平 ／ 赏赐＝赏 ／ 褫夺＝罚）。
    /// **一级菜单永远这三项**（2026-10-03 我一度把褫夺删掉是误读：**档位**在案里是定好的，
    /// 未定的只是**载体实现**（封地划拨链路 / 库存选件屏）—— 两者不是一回事）。
    ///
    /// 三层（议事单 → L1 → L2 → L3 ⇒ 执行结束）：
    /// · **L1**：赦免／赏赐／褫夺（恒 3 项，永远可点）；
    /// · **L2**：选对象（封臣家族列表，右列＝该家在该档下的真实读数）；
    /// · **L3**：最终条件确认 —— 赦免＝单行"就这样办"；赏赐／褫夺＝**三档额度**（1000／10000／50000）。
    ///
    /// **放空纪律**（用户 2026-10-03）：口径未定的**载体**（封地／物品）本版不出现、不占位；
    /// 已定的三档全在。文案一律 `Localizer.Pick(中, 英)` ⇒ 零新增键。
    /// </summary>
    public static class GraceUI
    {
        private const string KPardon = "pardon";
        private const string KReward = "reward";
        private const string KSeize = "seize";

        /// <summary>L3 的**三档额度**（草稿区间 1000~50000 内的小／中／大 ⇒ 每屏恒三选项）。</summary>
        private static readonly int[] AmountTiers = { 1000, 10000, 50000 };

        // ── L1：三档（恒 3 项）───────────────────────────────────────────────
        public static void Show(Kingdom kingdom)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(KPardon,
                    Localizer.Pick("赦免", "Pardon"),
                    Localizer.Pick($"影响力 {GraceEngine.PardonInfluenceCost} ＋ 2000×不忠值 ⇒ 不忠清零、关系 +{GraceEngine.PardonRelationGain}",
                                   $"{GraceEngine.PardonInfluenceCost} influence + 2000 per disloyalty -> cleared, relation +{GraceEngine.PardonRelationGain}"),
                    true, null,
                    Localizer.Pick("以威赦罪（平）：先看谁在等你开恩，再逐家核价。",
                                   "Pardon (balance): see who awaits mercy, then price it per house.")),
                new M2ChoiceItem(KReward,
                    Localizer.Pick("赏赐", "Reward"),
                    Localizer.Pick($"资金 {GraceEngine.RewardGoldMin}~{GraceEngine.RewardGoldMax} ⇒ 关系 +1~+{GraceEngine.RewardGoldRelationCap}、君恩 +1",
                                   $"Gold {GraceEngine.RewardGoldMin}-{GraceEngine.RewardGoldMax} -> relation +1..+{GraceEngine.RewardGoldRelationCap}, favour +1"),
                    true, null,
                    Localizer.Pick("以恩结好（赏）：从君库直拨族长 —— 钱账两清，不记人情。",
                                   "Reward: pay straight from the treasury to a clan leader.")),
                new M2ChoiceItem(KSeize,
                    Localizer.Pick("褫夺", "Seize"),
                    Localizer.Pick($"不忠 ≥ {GraceEngine.SeizeMinDisloyalty:F0} 才可动 ⇒ 关系 -{GraceEngine.SeizeRelationPenalty}、不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}",
                                   $"Needs disloyalty >= {GraceEngine.SeizeMinDisloyalty:F0}: relation -{GraceEngine.SeizeRelationPenalty}, disloyalty +{GraceEngine.SeizeDisloyaltyGain:F1}, favour -{GraceEngine.SeizeRoyalFavorMagnitude}"),
                    true, null,
                    Localizer.Pick("罚（夺）：收回资金归王室 —— 罚必留痕，被夺者会记恨。",
                                   "Seize (punish): take gold back to the crown. Punishment leaves a mark.")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("恩典", "Royal Grace"),
                HeadLine = Localizer.Pick("君主之惠：赦（平）／赏／夺（罚）—— 先选一档。",
                                          "Royal grace: pardon / reward / seize - pick one first."),
                FootNote = Localizer.Pick("选中一档查看细节；ESC ＝ 不办。",
                                          "Pick a kind for details; ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("进入", "Continue"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenTargets(kingdom, ids[0]); },
                OnCancel = () => { },
            });
        }

        // ── L2：选对象（右列＝该家在该档下的真实读数）────────────────────────
        private static void OpenTargets(Kingdom kingdom, string kind)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            foreach (var clan in vassals)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                string title;
                string hint;
                bool ok;
                string why;
                string detail;

                if (kind == KPardon)
                {
                    title = Localizer.Pick($"赦免 {clan.Name}", $"Pardon {clan.Name}");
                    hint = Localizer.Pick($"不忠 {dis:F1} ⇒ 付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {GraceEngine.PardonGoldCost(dis)} 金",
                                          $"Disloyalty {dis:F1} -> {GraceEngine.PardonInfluenceCost} influence + {GraceEngine.PardonGoldCost(dis)} gold");
                    ok = GraceEngine.CanPardon(kingdom, state, clan, out why);
                    detail = Localizer.Pick("选中后再进最终确认。", "Pick to reach the final confirmation.");
                }
                else if (kind == KReward)
                {
                    title = Localizer.Pick($"赏赐 {clan.Name}", $"Reward {clan.Name}");
                    hint = Localizer.Pick($"君恩累计 {GraceEngine.RoyalFavorOf(state, clan)}（窗口 720 天）",
                                          $"Royal favour so far: {GraceEngine.RoyalFavorOf(state, clan)}");
                    ok = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out why);
                    detail = Localizer.Pick("选中后再进最终确认并选额度。", "Pick to choose the amount next.");
                }
                else
                {
                    title = Localizer.Pick($"褫夺 {clan.Name}", $"Seize from {clan.Name}");
                    hint = Localizer.Pick($"不忠 {dis:F1}（门槛 ≥ {GraceEngine.SeizeMinDisloyalty:F0}）｜他家资金 {clan.Leader.Gold}",
                                          $"Disloyalty {dis:F1} (needs >= {GraceEngine.SeizeMinDisloyalty:F0}); their gold {clan.Leader.Gold}");
                    ok = GraceEngine.CanSeizeGold(kingdom, state, clan, GraceEngine.SeizeGoldTiers[0], out why);
                    detail = Localizer.Pick("罚要立得住：不忠不够则灰。选中后再选额度。",
                                            "Punishment needs grounds: grey if disloyalty is too low.");
                }

                items.Add(new M2ChoiceItem("t:" + clan.StringId, title, hint, ok, why, detail));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == KPardon ? Localizer.Pick("赦免 · 选对象", "Pardon - pick a house")
                      : kind == KReward ? Localizer.Pick("赏赐 · 选对象", "Reward - pick a house")
                                        : Localizer.Pick("褫夺 · 选对象", "Seize - pick a house"),
                HeadLine = Localizer.Pick("右列是该家在当前档位下的实际读数；灰行点开有原因。",
                                          "The right column is the real figure for that house; greyed rows explain why."),
                FootNote = Localizer.Pick("选中一家，进入最终确认。", "Pick one house; the next screen confirms."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenFinal(kingdom, kind, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        // ── L3：最终条件确认（赦免＝单行；赏／夺＝三档额度，选中即执行）────────
        private static void OpenFinal(Kingdom kingdom, string kind, string clanId)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == clanId);
            if (clan == null) return;

            var items = new List<M2ChoiceItem>();

            if (kind == KPardon)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                int gold = GraceEngine.PardonGoldCost(dis);
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 赦免", "Do it - pardon"),
                    Localizer.Pick($"君主付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {gold} 金",
                                   $"Ruler pays {GraceEngine.PardonInfluenceCost} influence + {gold} gold"),
                    GraceEngine.CanPardon(kingdom, state, clan, out var why), why,
                    Localizer.Pick($"{clan.Name}：不忠 {dis:F1} → 0｜关系 +{GraceEngine.PardonRelationGain}｜君恩 +1",
                                   $"{clan.Name}: disloyalty {dis:F1} -> 0, relation +{GraceEngine.PardonRelationGain}, favour +1")));
            }
            else if (kind == KReward)
            {
                foreach (int amount in AmountTiers)
                {
                    int gain = GraceEngine.RewardGoldRelation(amount);
                    bool ok = GraceEngine.CanRewardGold(kingdom, clan, amount, out var why);
                    items.Add(new M2ChoiceItem("go:" + amount,
                        Localizer.Pick($"赏 {amount}", $"Reward {amount}"),
                        Localizer.Pick($"君主付 {amount} ⇒ 关系 +{gain}、君恩 +1",
                                       $"Ruler pays {amount} -> relation +{gain}, favour +1"),
                        ok, why,
                        Localizer.Pick($"{clan.Name}：君恩累计 {GraceEngine.RoyalFavorOf(state, clan)}（窗口 720 天）",
                                       $"{clan.Name}: royal favour so far {GraceEngine.RoyalFavorOf(state, clan)}")));
                }
            }
            else
            {
                foreach (int amount in GraceEngine.SeizeGoldTiers)
                {
                    bool ok = GraceEngine.CanSeizeGold(kingdom, state, clan, amount, out var why);
                    items.Add(new M2ChoiceItem("go:" + amount,
                        Localizer.Pick($"褫夺 {amount}", $"Seize {amount}"),
                        Localizer.Pick($"关系 -{GraceEngine.SeizeRelationPenalty}、不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}",
                                       $"Relation -{GraceEngine.SeizeRelationPenalty}, disloyalty +{GraceEngine.SeizeDisloyaltyGain:F1}, favour -{GraceEngine.SeizeRoyalFavorMagnitude}"),
                        ok, why,
                        Localizer.Pick($"{clan.Name}：不忠 {GraceEngine.DisloyaltyOf(state, clan):F1}｜他家资金 {clan.Leader.Gold}",
                                       $"{clan.Name}: disloyalty {GraceEngine.DisloyaltyOf(state, clan):F1}; their gold {clan.Leader.Gold}")));
                }
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == KPardon ? Localizer.Pick("赦免 · 最终确认", "Pardon - confirm")
                      : kind == KReward ? Localizer.Pick("赏赐 · 最终确认", "Reward - confirm")
                                        : Localizer.Pick("褫夺 · 最终确认", "Seize - confirm"),
                HeadLine = Localizer.Pick($"{clan.Name} —— 代价与后果如下，选中即执行。",
                                          $"{clan.Name} - the cost and consequences; picking one applies it."),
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

            if (kind == KPardon)
            {
                if (id == "go") GraceEngine.Pardon(kingdom, state, clan);
                return;
            }

            if (!id.StartsWith("go:") || !int.TryParse(id.Substring(3), out int amount)) return;

            if (kind == KReward) GraceEngine.RewardGold(kingdom, state, clan, amount);
            else if (kind == KSeize) GraceEngine.SeizeGold(kingdom, state, clan, amount);
        }
    }
}
