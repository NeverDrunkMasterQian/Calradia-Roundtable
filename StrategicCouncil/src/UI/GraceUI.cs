using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **恩典屏**（**2026-10-03 第 3 批** ·《王恩与皇室赐婚》§四：入口＝议事单新增议题「恩典」，仅君主）。
    ///
    /// 设计口径（用户 2026-10-03："**尽量三跳内完成**"）：
    /// 议事单（1）→ **本屏**（2）→ 确认（3）—— 把草稿原写的"封臣列表 → 选家族 → 三选项"
    /// **压成一屏**：每行 = 一家 × 一个可执行档位，代价直接写在右列 `Hint`；
    /// 不满足前置的行**仍显示、仍可点**，点开在详情带给 `DisabledReason`（指北"指示性"要求：不静默）。
    ///
    /// 复用纪律（指北扩散期）：**不新造 prefab、不引入新色/新按钮/新分隔线** —— 只装配一次 `M2ChoiceRequest`。
    /// </summary>
    public static class GraceUI
    {
        /// <summary>打开恩典屏（呼叫方已确认是玩家君主）。</summary>
        public static void Show(Kingdom kingdom)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;

            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            foreach (var clan in vassals)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);

                // ① 赦免：不忠 > 0 才可用（否则置灰并说明"该家清白"）
                bool canPardon = GraceEngine.CanPardon(kingdom, state, clan, out var pardonWhy);
                items.Add(new M2ChoiceItem(
                    "pardon:" + clan.StringId,
                    Localizer.Get("grace_row_pardon", clan.Name),
                    Localizer.Get("grace_hint_pardon",
                        GraceEngine.PardonInfluenceCost, GraceEngine.PardonGoldCost(dis), GraceEngine.PardonRelationGain),
                    canPardon, pardonWhy,
                    Localizer.Get("grace_detail_pardon", clan.Name, dis)));

                // ② 赏金（固定档，值取在草稿 1000~50000 区间内）
                bool canReward = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldTier, out var rewardWhy);
                items.Add(new M2ChoiceItem(
                    "reward:" + clan.StringId,
                    Localizer.Get("grace_row_reward", clan.Name, GraceEngine.RewardGoldTier),
                    Localizer.Get("grace_hint_reward",
                        GraceEngine.RewardGoldTier, GraceEngine.RewardGoldRelation(GraceEngine.RewardGoldTier)),
                    canReward, rewardWhy,
                    Localizer.Get("grace_detail_reward", clan.Name, GraceEngine.RoyalFavorOf(state, clan))));

                // ③ 赏·封地 / 夺·封地：口径已在案（需原生划拨链路），**本版置灰**（下一版接）
                items.Add(new M2ChoiceItem(
                    "locked:fief:" + clan.StringId,
                    Localizer.Get("grace_row_fief", clan.Name),
                    Localizer.Get("grace_hint_fief_locked"),
                    false, Localizer.Get("grace_reason_next_version"), null));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("grace_title"),
                HeadLine = Localizer.Get("grace_head"),
                SubLine = Localizer.Get("grace_sub"),
                FootNote = Localizer.Get("grace_foot"),
                Items = items,
                PrimaryLabel = Localizer.Get("grace_confirm"),
                LogTag = "[恩典]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    Apply(kingdom, state, ids[0]);
                },
                OnCancel = () => { },
            });
        }

        /// <summary>把一行的 Id 落成动作（`pardon:<clanId>` / `reward:<clanId>`；`locked:` 前缀一律不动作）。</summary>
        private static void Apply(Kingdom kingdom, KingdomState state, string id)
        {
            if (string.IsNullOrEmpty(id) || id.StartsWith("locked:")) return;

            int sep = id.IndexOf(':');
            if (sep <= 0) return;
            string kind = id.Substring(0, sep);
            string clanId = id.Substring(sep + 1);
            var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == clanId);
            if (clan == null) return;

            if (kind == "pardon") GraceEngine.Pardon(kingdom, state, clan);
            else if (kind == "reward") GraceEngine.RewardGold(kingdom, state, clan, GraceEngine.RewardGoldTier);
        }
    }
}
