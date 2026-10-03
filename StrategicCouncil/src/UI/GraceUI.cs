using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **恩典三档的三个入口**（案一《王恩与皇室赐婚》§三 3×3 · **结构按用户 2026-10-03 口径重排**）。
    ///
    /// **一级（御前会议列表）恒为四项**：**赦免 ／ 恩典 ／ 褫夺 ／ 议程**（前三项由本类提供入口，
    /// 「议程」＝既有全部议程项下移为二级，见 `PrivyCouncilUI.ShowAgendaList`）。
    ///
    /// **每一项都是 L1-L2-L3 三页**（L1 ＝ 御前会议列表里选中它本身）：
    /// · **L2 ＝ 选对象**（封臣家族列表；右列＝该家在本档下的真实读数，灰行写明原因含频控）；
    /// · **L3 ＝ 选方式/内容**（**选中即执行**）；
    ///     - 赦免：单行「就这样办」（代价一览）；
    ///     - 恩典：**资金（自定额度，同屏数字输入）／封地（一座）／物品（库存选件）** —— 正好三行；
    ///     - 褫夺：**罚金（金库 25%）／封地（最值钱一座）／装备（最贵一件）** —— 正好三行。
    ///   ⚠️ 唯一例外：**物品**这一行点进去是"库存选件清单"（那是**数据列表**，不是又一层选项），选中即送。
    ///
    /// 数值与频控全在 `GraceEngine`（三档 × 三载体、180 天/对象/选项、赏金每周 ≤1、物品封顶 +5），
    /// 本类只负责"把账摆清楚「：每行都写清代价、后果与」为什么不能点"。
    /// </summary>
    public static class GraceUI
    {
        private const string KindPardon = "pardon";
        private const string KindReward = "reward";
        private const string KindSeize = "seize";

        // ══ 三个入口（御前会议一级四项之三）═════════════════════════════════
        public static void ShowPardon(Kingdom kingdom) => ShowTargets(kingdom, KindPardon);
        public static void ShowReward(Kingdom kingdom) => ShowTargets(kingdom, KindReward);
        public static void ShowSeize(Kingdom kingdom) => ShowTargets(kingdom, KindSeize);

        // ══ L2：选对象（三档共用）═════════════════════════════════════════
        private static void ShowTargets(Kingdom kingdom, string kind)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            foreach (var clan in kingdom.Clans.Where(c => c != null && c != kingdom.RulingClan && c.Leader != null))
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                int favor = GraceEngine.RoyalFavorOf(state, clan);
                string title, hint, why = null;
                bool ok;

                if (kind == KindPardon)
                {
                    title = Localizer.Pick($"赦免 · {clan.Name}", $"Pardon - {clan.Name}");
                    hint = Localizer.Pick($"不忠 {dis:F1}｜实付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {GraceEngine.PardonGoldCost(dis)} 金",
                                          $"Disloyalty {dis:F1} | costs {GraceEngine.PardonInfluenceCost} influence + {GraceEngine.PardonGoldCost(dis)} gold");
                    ok = GraceEngine.CanPardon(kingdom, state, clan, out why);
                    if (ok) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.Pardon); if (cd != null) { ok = false; why = cd; } }
                }
                else if (kind == KindReward)
                {
                    title = Localizer.Pick($"恩典 · {clan.Name}", $"Reward - {clan.Name}");
                    hint = Localizer.Pick($"关系 {kingdom.RulingClan.Leader?.GetRelation(clan.Leader) ?? 0}｜君恩 {favor}",
                                          $"Relation {kingdom.RulingClan.Leader?.GetRelation(clan.Leader) ?? 0} | favour {favor}");
                    ok = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out why);
                    if (ok) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.RewardGold); if (cd != null) { ok = false; why = cd; } }
                }
                else
                {
                    title = Localizer.Pick($"褫夺 · {clan.Name}", $"Seize - {clan.Name}");
                    int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
                    hint = Localizer.Pick($"不忠 {dis:F1}（罚 ≥{GraceEngine.FineMinDisloyalty:F0}／地 ≥{GraceEngine.SeizeMinDisloyalty:F0}／械 ≥{GraceEngine.GearMinDisloyalty:F0}）｜金库 {clan.Leader.Gold}｜封地 {fiefs}",
                                          $"Disloyalty {dis:F1} | gold {clan.Leader.Gold} | fiefs {fiefs}");
                    bool okFine = GraceEngine.CanSeizeFine(kingdom, state, clan, out why, out _);
                    bool okFief = GraceEngine.CanSeizeFief(kingdom, state, clan, out _, out _);
                    bool okGear = GraceEngine.CanSeizeGear(kingdom, state, clan, out _, out _);
                    ok = okFine || okFief || okGear;
                    why = ok ? null : why;
                }

                items.Add(new M2ChoiceItem("t:" + clan.StringId, title, hint, ok, why,
                    Localizer.Pick("选中后再选方式（选中即执行）。", "Pick a house, then pick the way (applies at once).")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == KindPardon ? Localizer.Pick("赦免 · 选对象", "Pardon - pick a house")
                      : kind == KindReward ? Localizer.Pick("恩典 · 选对象", "Reward - pick a house")
                                           : Localizer.Pick("褫夺 · 选对象", "Seize - pick a house"),
                HeadLine = Localizer.Pick("右列是该家的实际读数；灰行点开有原因（含频控）。",
                                          "Right column is the real figure; greyed rows explain why (cooldowns included)."),
                FootNote = Localizer.Pick("选中一家，进入「选方式」。", "Pick one house to choose the way."),
                Items = items,
                PrimaryLabel = Localizer.Pick("选方式", "Choose the way"),
                LogTag = kind == KindPardon ? "[赦免]" : kind == KindReward ? "[恩典]" : "[褫夺]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) ShowWays(kingdom, kind, ids[0].Length > 2 ? ids[0].Substring(2) : null); },
                OnCancel = () => { },
            });
        }

        // ══ L3：选方式/内容（**选中即执行**）═════════════════════════════════
        private static void ShowWays(Kingdom kingdom, string kind, string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return;
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var clan = kingdom.Clans.FirstOrDefault(c => c != null && c.StringId == clanId);
            if (clan == null) return;

            var items = new List<M2ChoiceItem>();

            if (kind == KindPardon)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                bool ok = GraceEngine.CanPardon(kingdom, state, clan, out var why);
                if (ok) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.Pardon); if (cd != null) { ok = false; why = cd; } }
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 赦免", "Do it - pardon"),
                    Localizer.Pick($"君主付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {GraceEngine.PardonGoldCost(dis)} 金｜关系 +{GraceEngine.PardonRelationGain}｜君恩 +1",
                                   $"Costs {GraceEngine.PardonInfluenceCost} influence + {GraceEngine.PardonGoldCost(dis)} gold | relation +{GraceEngine.PardonRelationGain} | favour +1"),
                    ok, why,
                    Localizer.Pick($"{clan.Name}：不忠 {dis:F1} → 0（记恨清零）", $"{clan.Name}: disloyalty {dis:F1} -> 0")));
            }
            else if (kind == KindReward)
            {
                // ① 资金：点进去是"数字输入"（同屏定额度）—— 1000~50000，关系 +1~+10
                bool okGold = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out var whyGold);
                if (okGold) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.RewardGold); if (cd != null) { okGold = false; whyGold = cd; } }
                items.Add(new M2ChoiceItem("gold",
                    Localizer.Pick($"资金（自定额度 {GraceEngine.RewardGoldMin}~{GraceEngine.RewardGoldMax}）", $"Gold (pick an amount {GraceEngine.RewardGoldMin}-{GraceEngine.RewardGoldMax})"),
                    Localizer.Pick($"关系 +1~+{GraceEngine.RewardGoldRelationCap}、君恩 +1（每周 ≤1 次）",
                                   $"Relation +1..+{GraceEngine.RewardGoldRelationCap}, favour +1 (once a week)"),
                    okGold, whyGold,
                    Localizer.Pick("点进去用数字键盘定额度，确认即执行。", "Opens a number pad; confirming applies it.")));

                // ② 封地：一座王室领直授（自动挑"最小的一座"：留好的给自己）
                bool okFief = GraceEngine.CanRewardFief(kingdom, clan, out var whyFief, out var fief);
                items.Add(new M2ChoiceItem("fief",
                    Localizer.Pick("封地（一座王室领）", "Fief (one crown holding)"),
                    okFief
                        ? Localizer.Pick($"将授「{fief.Name}」｜关系 +{GraceEngine.RewardFiefRelationGain}、君恩 +{GraceEngine.RewardFiefRoyalFavor}",
                                         $"Grant {fief.Name} | relation +{GraceEngine.RewardFiefRelationGain}, favour +{GraceEngine.RewardFiefRoyalFavor}")
                        : Localizer.Pick("（不可）", "(not available)"),
                    okFief, whyFief,
                    Localizer.Pick("原生划拨：该家从此有了长期收益。", "Native transfer: that house gains long-term income.")));

                // ③ 物品：库存选件（点进去是"选件清单"—— 数据列表，不是又一层选项）
                var stock = GraceEngine.RulerItems(kingdom, 1);
                // ⚠️ 2026-10-03 自捉：这里我原先写成了 `… == false` ⇒ **判据反了**（允许时反而置灰）。
                string whyItem = null;   // ⚠️ 先声明：短路时不进 `out` ⇒ 直接用 `var … out` 会 CS0165
                bool okItem = stock.Count > 0 && GraceEngine.CanRewardItem(kingdom, clan, stock[0], out whyItem);
                string itemWhy = okItem
                    ? null
                    : (string.IsNullOrEmpty(whyItem)
                        ? Localizer.Pick("君主库存不可用（需随行队伍与存货）", "Ruler inventory unavailable")
                        : whyItem);
                items.Add(new M2ChoiceItem("item",
                    Localizer.Pick("物品（库存选 1 件）", "Item (one from the ruler's stock)"),
                    stock.Count > 0
                        ? Localizer.Pick($"最高价一件：「{stock[0].Name}」（基价 {stock[0].Value}）⇒ 关系 +{GraceEngine.ItemRelation(stock[0].Value)}（封顶 +{GraceCooldown.ItemRelationCap}）",
                                         $"Top item: {stock[0].Name} (base {stock[0].Value}) -> relation +{GraceEngine.ItemRelation(stock[0].Value)} (cap +{GraceCooldown.ItemRelationCap})")
                        : Localizer.Pick("库存为空", "Stock empty"),
                    okItem, itemWhy,
                    Localizer.Pick("点进去按基价选件，选中即送。", "Opens the stock list; picking one sends it.")));
            }
            else
            {
                bool okFine = GraceEngine.CanSeizeFine(kingdom, state, clan, out var whyFine, out int amount);
                items.Add(new M2ChoiceItem("go:fine",
                    Localizer.Pick($"罚金（其金库 {GraceEngine.FineRatePercent}%）", $"Fine (their {GraceEngine.FineRatePercent}% treasury)"),
                    okFine
                        ? Localizer.Pick($"收 {amount} 第纳尔入君库｜关系 -{GraceEngine.FineRelationPenalty}、不忠 +{GraceEngine.FineDisloyaltyGain:F1}、君恩 -{GraceEngine.FineRoyalFavorMagnitude}",
                                         $"Take {amount} denars | relation -{GraceEngine.FineRelationPenalty}, disloyalty +{GraceEngine.FineDisloyaltyGain:F1}, favour -{GraceEngine.FineRoyalFavorMagnitude}")
                        : Localizer.Pick("（不可）", "(not available)"),
                    okFine, whyFine,
                    Localizer.Pick("罚金最轻：动了钱，也动了脸面。", "The lightest punishment: takes coin and face.")));

                bool okFief = GraceEngine.CanSeizeFief(kingdom, state, clan, out var whyFief, out var fief);
                items.Add(new M2ChoiceItem("go:fief",
                    Localizer.Pick("封地（收回最值钱一座）", "Fief (take their richest)"),
                    okFief
                        ? Localizer.Pick($"收回「{fief.Name}」归王室｜关系 -{GraceEngine.SeizeRelationPenalty}、不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}",
                                         $"Take {fief.Name} | relation -{GraceEngine.SeizeRelationPenalty}, disloyalty +{GraceEngine.SeizeDisloyaltyGain:F1}, favour -{GraceEngine.SeizeRoyalFavorMagnitude}")
                        : Localizer.Pick("（不可）", "(not available)"),
                    okFief, whyFief,
                    Localizer.Pick("夺地是最重的一刀：动摇家底，也会结死仇。", "Taking land cuts deepest.")));

                bool okGear = GraceEngine.CanSeizeGear(kingdom, state, clan, out var whyGear, out var gear);
                items.Add(new M2ChoiceItem("go:gear",
                    Localizer.Pick("装备（缴最贵一件）", "Gear (take their priciest)"),
                    okGear
                        ? Localizer.Pick($"缴「{gear.Name}」（基价 {gear.Value}）｜关系 -{GraceEngine.GearRelationPenalty}、不忠 +{GraceEngine.GearDisloyaltyGain:F1}、君恩 -{GraceEngine.GearRoyalFavorMagnitude}",
                                         $"Take {gear.Name} (base {gear.Value}) | relation -{GraceEngine.GearRelationPenalty}, disloyalty +{GraceEngine.GearDisloyaltyGain:F1}, favour -{GraceEngine.GearRoyalFavorMagnitude}")
                        : Localizer.Pick("（不可）", "(not available)"),
                    okGear, whyGear,
                    Localizer.Pick("缴械羞辱：不打不杀，但人人看得见。", "Disarm and shame: everyone sees.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == KindPardon ? Localizer.Pick("赦免 · 定方式", "Pardon - the way")
                      : kind == KindReward ? Localizer.Pick("恩典 · 定方式", "Reward - the way")
                                           : Localizer.Pick("褫夺 · 定方式", "Seize - the way"),
                HeadLine = Localizer.Pick($"{clan.Name} —— 选一种方式，**选中即执行**。",
                                          $"{clan.Name} - pick the way; picking applies it."),
                FootNote = Localizer.Pick("ESC ＝ 退出（不执行）。", "ESC = leave without applying."),
                Items = items,
                PrimaryLabel = Localizer.Pick("就这样办", "Do it"),
                LogTag = kind == KindPardon ? "[赦免]" : kind == KindReward ? "[恩典]" : "[褫夺]",
                OnConfirm = ids => ApplyWay(kingdom, state, kind, clan, ids),
                OnCancel = () => { },
            });
        }

        // ══ 资金的"自定额度"（数字输入，同屏提交）════════════════════════════
        private static void ShowGoldInput(Kingdom kingdom, KingdomState state, Clan clan)
        {
            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"恩典 · 资金给 {clan.Name}", $"Reward - gold to {clan.Name}"),
                Items = new List<M2ChoiceItem>(),
                LogTag = "[恩典]",
                NumberInput = new M2NumberInputSpec
                {
                    Min = GraceEngine.RewardGoldMin,
                    Max = GraceEngine.RewardGoldMax,
                    Initial = GraceEngine.RewardGoldTier,
                    UnitLabel = Localizer.Pick("第纳尔", "denars"),
                    StepSmall = 1000,
                    StepLarge = 5000,
                    Preview = v => Localizer.Pick(
                        $"关系 +{GraceEngine.RewardGoldRelation(v)}、君恩 +1｜君主付 {v} 第纳尔",
                        $"Relation +{GraceEngine.RewardGoldRelation(v)}, favour +1 | ruler pays {v}"),
                    OnConfirm = v =>
                    {
                        if (GraceEngine.RewardGold(kingdom, state, clan, v))
                        {
                            GraceEngine.NoteExecuted(state, clan, GraceKinds.RewardGold, v);
                            GraceEngine.Announce(Localizer.Pick($"[恩典] 赏 {clan.Name} {v} 第纳尔（关系 +{GraceEngine.RewardGoldRelation(v)}、君恩 +1）",
                                                                 $"[Grace] rewarded {clan.Name} with {v} denars"));
                        }
                    },
                },
                PrimaryLabel = Localizer.Pick("赏", "Reward"),
                OnCancel = () => { },
            });
        }

        // ══ 物品的"库存选件清单"（数据列表；选中即送）════════════════════════
        private static void ShowItemPicker(Kingdom kingdom, KingdomState state, Clan clan)
        {
            var items = new List<M2ChoiceItem>();
            foreach (var it in GraceEngine.RulerItems(kingdom, 12))
            {
                int gain = GraceEngine.ItemRelation(it.Value);
                bool ok = GraceEngine.CanRewardItem(kingdom, clan, it, out var why);
                items.Add(new M2ChoiceItem("send:" + it.StringId,
                    Localizer.Pick($"送「{it.Name}」", $"Send {it.Name}"),
                    Localizer.Pick($"基价 {it.Value} ⇒ 关系 +{gain}（封顶 +{GraceCooldown.ItemRelationCap}）、君恩 +{GraceEngine.RewardItemRoyalFavor}",
                                   $"Base {it.Value} -> relation +{gain} (cap +{GraceCooldown.ItemRelationCap}), favour +{GraceEngine.RewardItemRoyalFavor}"),
                    ok, why,
                    Localizer.Pick($"选中即送：物品移出君主库存 ⇒ {clan.Name} 族长。", $"Picking sends it to {clan.Name}'s leader.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"恩典 · 选件给 {clan.Name}", $"Reward - pick an item for {clan.Name}"),
                HeadLine = Localizer.Pick("按基价降序列出君主库存（最多 12 件）。", "Ruler's stock by base value (up to 12)."),
                Items = items,
                PrimaryLabel = Localizer.Pick("送出", "Send"),
                LogTag = "[恩典]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0 || !ids[0].StartsWith("send:")) return;
                    string id = ids[0].Substring(5);
                    var it = GraceEngine.RulerItems(kingdom, 24).FirstOrDefault(x => x.StringId == id);
                    if (it != null && GraceEngine.RewardItem(kingdom, state, clan, it))
                        GraceEngine.Announce(Localizer.Pick($"[恩典] 赐 {clan.Name}「{it.Name}」（君恩 +{GraceEngine.RewardItemRoyalFavor}）",
                                                           $"[Grace] gifted {it.Name} to {clan.Name}"));
                },
                OnCancel = () => { },
            });
        }

        // ══ L3 的落点（选中即执行）═══════════════════════════════════════════
        private static void ApplyWay(Kingdom kingdom, KingdomState state, string kind, Clan clan, List<string> ids)
        {
            if (ids == null || ids.Count == 0) return;
            string id = ids[0];

            if (kind == KindPardon)
            {
                if (id != "go" || !GraceEngine.Pardon(kingdom, state, clan)) return;
                GraceEngine.NoteExecuted(state, clan, GraceKinds.Pardon, 0);
                GraceEngine.Announce(Localizer.Pick($"[恩典] 赦免 {clan.Name}（不忠清零、关系 +{GraceEngine.PardonRelationGain}）",
                                                    $"[Grace] pardoned {clan.Name}"));
                return;
            }

            if (kind == KindReward)
            {
                if (id == "gold") { ShowGoldInput(kingdom, state, clan); return; }
                if (id == "item") { ShowItemPicker(kingdom, state, clan); return; }
                if (id == "fief" && GraceEngine.RewardFief(kingdom, state, clan))
                    GraceEngine.Announce(Localizer.Pick($"[恩典] 授 {clan.Name} 一座封地（关系 +{GraceEngine.RewardFiefRelationGain}、君恩 +{GraceEngine.RewardFiefRoyalFavor}）",
                                                       $"[Grace] granted a fief to {clan.Name}"));
                return;
            }

            if (id == "go:fine")
            {
                if (GraceEngine.SeizeFine(kingdom, state, clan))
                    GraceEngine.Announce(Localizer.Pick($"[褫夺] 罚 {clan.Name} 金库 {GraceEngine.FineRatePercent}%", $"[Seize] fined {clan.Name}"));
            }
            else if (id == "go:fief")
            {
                if (GraceEngine.SeizeFief(kingdom, state, clan))
                    GraceEngine.Announce(Localizer.Pick($"[褫夺] 夺 {clan.Name} 一座封地", $"[Seize] took a fief from {clan.Name}"));
            }
            else if (id == "go:gear")
            {
                if (GraceEngine.SeizeGear(kingdom, state, clan))
                    GraceEngine.Announce(Localizer.Pick($"[褫夺] 缴 {clan.Name} 族长装备", $"[Seize] disarmed {clan.Name}"));
            }
        }
    }
}
