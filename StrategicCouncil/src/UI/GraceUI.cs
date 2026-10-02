using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **恩典屏 · 四层操作流**（**2026-10-03 补齐载体**）—— 案一《王恩与皇室赐婚》§四／§七。
    ///
    /// 结构（案一 §〇 的 3×3：君主＝**恩典**／御前会议／训示·派系）：**恩典恒为三档**（赦／赏／夺），
    /// 每档的**载体也恒为三**（赏：资金／封地／物品；夺：罚金／封地／装备）——**选项每屏都是三个**。
    ///
    /// 层：L1 档 →（赦免跳过载体）→ L2 载体（三选项）→ L3 对象（数据列表）→ L4 最终确认 ⇒ 执行结束。
    /// 每层都写"为什么不能点"（不静默）；一切文案走 `Localizer.Pick`（零新增键）。
    /// 频控（180 天/对象/选项、赏金每周 ≤1、物品封顶 +5）在 L3 的灰行里显示原因。
    /// </summary>
    public static class GraceUI
    {
        private const string KPardon = "pardon";
        private const string KReward = "reward";
        private const string KSeize = "seize";

        private const string CGold = "gold";
        private const string CFief = "fief";
        private const string CItem = "item";
        private const string CFine = "fine";
        private const string CGear = "gear";

        /// <summary>资金赏额的三档（草稿区间 1000~50000 内的小／中／大 ⇒ 每屏恒三选项）。</summary>
        private static readonly int[] AmountTiers = { 1000, 10000, 50000 };

        // ── L1：三档（恒 3 项）───────────────────────────────────────────────
        public static void Show(Kingdom kingdom)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(KPardon,
                    Localizer.Pick("赦免", "Pardon"),
                    Localizer.Pick($"影响力 {GraceEngine.PardonInfluenceCost} ＋ 2000×不忠值 ⇒ 不忠清零、关系 +{GraceEngine.PardonRelationGain}、君恩 +1",
                                   $"{GraceEngine.PardonInfluenceCost} influence + 2000 per disloyalty -> cleared, relation +{GraceEngine.PardonRelationGain}, favour +1"),
                    true, null,
                    Localizer.Pick("以威赦罪（平）：先看谁在等你开恩，再逐家核价。",
                                   "Pardon (balance): see who awaits mercy, then price it per house.")),
                new M2ChoiceItem(KReward,
                    Localizer.Pick("赏赐", "Reward"),
                    Localizer.Pick("资金／封地／物品三载体 ⇒ 关系增益 ＋ 君恩（资金每周 ≤1）",
                                   "Gold / fief / item - relation gain plus royal favour (gold: once per week)"),
                    true, null,
                    Localizer.Pick("以恩结好（赏）：钱账两清、封地最重、物品表心意。",
                                   "Reward: gold is a clean deal, a fief is the heaviest gift, an item shows regard.")),
                new M2ChoiceItem(KSeize,
                    Localizer.Pick("褫夺", "Seize"),
                    Localizer.Pick("罚金（金库 25%）／封地／装备三载体 ⇒ 关系罚 ＋ 记恨（不忠 +） ＋ 君恩 −",
                                   "Fine (25% treasury) / fief / gear - relation penalty, grudge (disloyalty +), favour -"),
                    true, null,
                    Localizer.Pick("罚（夺）：罚要立得住、罚必留痕，被夺者会记恨。",
                                   "Seize (punish): punishment must be justified, and it leaves a grudge.")),
            };

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("恩典", "Royal Grace"),
                HeadLine = Localizer.Pick("君主之惠：赦（平）／赏／夺（罚）—— 先选一档。",
                                          "Royal grace: pardon / reward / seize - pick a kind first."),
                FootNote = Localizer.Pick("每档再选载体（三载体）与对象；ESC ＝ 不办。",
                                          "Then pick a carrier (three) and a house; ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("进入", "Continue"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) Route(kingdom, ids[0]); },
                OnCancel = () => { },
            });
        }

        private static void Route(Kingdom kingdom, string kind)
        {
            if (kind == KPardon) OpenTargets(kingdom, kind, null);
            else OpenCarriers(kingdom, kind);
        }

        // ── L2：载体（恒 3 项）──────────────────────────────────────────────
        private static void OpenCarriers(Kingdom kingdom, string kind)
        {
            var items = new List<M2ChoiceItem>();

            if (kind == KReward)
            {
                bool goldOk = kingdom.RulingClan?.Leader != null && kingdom.RulingClan.Leader.Gold >= GraceEngine.RewardGoldMin;
                items.Add(new M2ChoiceItem(CGold,
                    Localizer.Pick("资金", "Gold"),
                    Localizer.Pick($"{GraceEngine.RewardGoldMin}~{GraceEngine.RewardGoldMax} 第纳尔 ⇒ 关系 +1~+{GraceEngine.RewardGoldRelationCap}、君恩 +1（每周 ≤1）",
                                   $"{GraceEngine.RewardGoldMin}-{GraceEngine.RewardGoldMax} denars -> relation +1..+{GraceEngine.RewardGoldRelationCap}, favour +1 (once a week)"),
                    goldOk, goldOk ? null : Localizer.Pick("君库不足最小额度", "Treasury below the minimum"),
                    Localizer.Pick("从君库直拨族长 —— 钱账两清，不记人情。", "Pay the clan leader straight from the treasury.")));

                var fiefs = GraceEngine.RulerFiefs(kingdom);
                bool fiefOk = fiefs.Count >= GraceEngine.RewardFiefOwnMin && fiefs.Count - 1 >= GraceEngine.RewardFiefKeepMin;
                items.Add(new M2ChoiceItem(CFief,
                    Localizer.Pick("封地", "Fief"),
                    Localizer.Pick($"王室自有 {fiefs.Count} 座（需 ≥{GraceEngine.RewardFiefOwnMin}、赏后余 ≥{GraceEngine.RewardFiefKeepMin}）⇒ 关系 +{GraceEngine.RewardFiefRelationGain}、君恩 +{GraceEngine.RewardFiefRoyalFavor}",
                                   $"Crown holds {fiefs.Count} (needs >= {GraceEngine.RewardFiefOwnMin}, keep >= {GraceEngine.RewardFiefKeepMin}) -> relation +{GraceEngine.RewardFiefRelationGain}, favour +{GraceEngine.RewardFiefRoyalFavor}"),
                    fiefOk, fiefOk ? null : Localizer.Pick($"王室自有 {fiefs.Count} 座 ⇒ 够不上「≥{GraceEngine.RewardFiefOwnMin} 且赏出后余 ≥{GraceEngine.RewardFiefKeepMin}」",
                                                           $"Crown holds {fiefs.Count} - below the threshold"),
                    Localizer.Pick("直授一座王室领（原生划拨）：最重的一份恩。", "Grant one crown fief (native transfer): the heaviest gift.")));

                var stock = GraceEngine.RulerItems(kingdom, 1);
                bool itemOk = stock.Count > 0 && kingdom.RulingClan?.Leader?.PartyBelongedTo != null;
                items.Add(new M2ChoiceItem(CItem,
                    Localizer.Pick("物品", "Item"),
                    Localizer.Pick($"君主库存选 1 件 ⇒ 关系 +f(基价)（封顶 +{GraceCooldown.ItemRelationCap}）、君恩 +{GraceEngine.RewardItemRoyalFavor}",
                                   $"Pick one item from the ruler's inventory -> relation +f(value) (cap +{GraceCooldown.ItemRelationCap}), favour +{GraceEngine.RewardItemRoyalFavor}"),
                    itemOk, itemOk ? null : Localizer.Pick("君主库存不可用（需随行队伍与存货）", "Ruler inventory unavailable"),
                    Localizer.Pick("实物转交：送礼讲究，价值说了算。", "Hand over goods: the value speaks.")));
            }
            else
            {
                items.Add(new M2ChoiceItem(CFine,
                    Localizer.Pick("罚金", "Fine"),
                    Localizer.Pick($"不忠 ≥{GraceEngine.FineMinDisloyalty:F0} ⇒ 罚其金库 {GraceEngine.FineRatePercent}%｜关系 -{GraceEngine.FineRelationPenalty}、不忠 +{GraceEngine.FineDisloyaltyGain:F1}、君恩 -{GraceEngine.FineRoyalFavorMagnitude}",
                                   $"Disloyalty >= {GraceEngine.FineMinDisloyalty:F0}: take {GraceEngine.FineRatePercent}% of their treasury - relation -{GraceEngine.FineRelationPenalty}, disloyalty +{GraceEngine.FineDisloyaltyGain:F1}, favour -{GraceEngine.FineRoyalFavorMagnitude}"),
                    true, null,
                    Localizer.Pick("罚金最轻、最常用：动了钱，也动了脸面。", "The lightest punishment: takes coin and face.")));

                items.Add(new M2ChoiceItem(CFief,
                    Localizer.Pick("封地", "Fief"),
                    Localizer.Pick($"不忠 ≥{GraceEngine.SeizeMinDisloyalty:F0} ⇒ 收回最值钱的一座归王室｜关系 -{GraceEngine.SeizeRelationPenalty}、不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}",
                                   $"Disloyalty >= {GraceEngine.SeizeMinDisloyalty:F0}: take their richest fief - relation -{GraceEngine.SeizeRelationPenalty}, disloyalty +{GraceEngine.SeizeDisloyaltyGain:F1}, favour -{GraceEngine.SeizeRoyalFavorMagnitude}"),
                    true, null,
                    Localizer.Pick("夺地是最重的一刀：动摇家底，也会结死仇。", "Taking land cuts deepest and breeds feuds.")));

                items.Add(new M2ChoiceItem(CGear,
                    Localizer.Pick("装备", "Gear"),
                    Localizer.Pick($"不忠 ≥{GraceEngine.GearMinDisloyalty:F0} ⇒ 缴其最贵 1 件（羞辱档）｜关系 -{GraceEngine.GearRelationPenalty}、不忠 +{GraceEngine.GearDisloyaltyGain:F1}、君恩 -{GraceEngine.GearRoyalFavorMagnitude}",
                                   $"Disloyalty >= {GraceEngine.GearMinDisloyalty:F0}: confiscate their priciest gear (humiliation) - relation -{GraceEngine.GearRelationPenalty}, disloyalty +{GraceEngine.GearDisloyaltyGain:F1}, favour -{GraceEngine.GearRoyalFavorMagnitude}"),
                    true, null,
                    Localizer.Pick("缴械羞辱：不打不杀，但人人看得见。", "Disarm and shame: no blood, but everyone sees.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == KReward ? Localizer.Pick("赏赐 · 选载体", "Reward - pick a carrier")
                                        : Localizer.Pick("褫夺 · 选载体", "Seize - pick a carrier"),
                HeadLine = Localizer.Pick("三种载体（三选项），各自代价写在右列。",
                                          "Three carriers; each row shows its price."),
                FootNote = Localizer.Pick("选中载体后再选对象。", "Pick a carrier, then a house."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenTargets(kingdom, kind, ids[0]); },
                OnCancel = () => { },
            });
        }

        // ── L3：选对象（右列＝该家在该档下的真实读数）────────────────────────
        private static void OpenTargets(Kingdom kingdom, string kind, string carrier)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            var vassals = kingdom.Clans
                .Where(c => c != null && c != kingdom.RulingClan && c.Leader != null)
                .ToList();

            foreach (var clan in vassals)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                string title, hint, detail, why;
                bool ok;

                if (kind == KPardon)
                {
                    title = Localizer.Pick($"赦免 {clan.Name}", $"Pardon {clan.Name}");
                    hint = Localizer.Pick($"不忠 {dis:F1}｜君恩 {GraceEngine.RoyalFavorOf(state, clan)} ⇒ 付 {GraceEngine.PardonGoldCost(dis)} 金 ＋ {GraceEngine.PardonInfluenceCost} 影响力",
                                          $"Disloyalty {dis:F1} | favour {GraceEngine.RoyalFavorOf(state, clan)} -> {GraceEngine.PardonGoldCost(dis)} gold + {GraceEngine.PardonInfluenceCost} influence");
                    ok = GraceEngine.CanPardon(kingdom, state, clan, out why)
                         && (why = GraceEngine.CooldownReason(state, clan, GraceKinds.Pardon)) == null;
                    detail = Localizer.Pick("选中后进最终确认。", "Pick to reach the final confirmation.");
                }
                else if (kind == KReward && carrier == CGold)
                {
                    title = Localizer.Pick($"赏金 {clan.Name}", $"Gold to {clan.Name}");
                    hint = Localizer.Pick($"关系 {clan.Leader.GetRelation(kingdom.RulingClan.Leader)}｜君恩 {GraceEngine.RoyalFavorOf(state, clan)}",
                                          $"Relation {clan.Leader.GetRelation(kingdom.RulingClan.Leader)} | favour {GraceEngine.RoyalFavorOf(state, clan)}");
                    ok = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out why)
                         && (why = GraceEngine.CooldownReason(state, clan, GraceKinds.RewardGold)) == null;
                    detail = Localizer.Pick("选中后再选额度（三档）。", "Pick to choose the amount (three tiers).");
                }
                else if (kind == KReward && carrier == CFief)
                {
                    var picked = GraceEngine.CanRewardFief(kingdom, clan, out why, out var f) ? f : null;
                    title = Localizer.Pick($"赏地 {clan.Name}", $"Fief to {clan.Name}");
                    hint = picked != null
                        ? Localizer.Pick($"将授「{picked.Name}」⇒ 关系 +{GraceEngine.RewardFiefRelationGain}、君恩 +{GraceEngine.RewardFiefRoyalFavor}",
                                         $"Will grant {picked.Name} -> relation +{GraceEngine.RewardFiefRelationGain}, favour +{GraceEngine.RewardFiefRoyalFavor}")
                        : Localizer.Pick("（不可）", "(not available)");
                    ok = picked != null;
                    detail = Localizer.Pick("选中后进最终确认（拨哪座由王室自留口径定）。", "Pick to confirm (the fief is chosen by the crown's own rule).");
                }
                else if (kind == KReward && carrier == CItem)
                {
                    var first = GraceEngine.RulerItems(kingdom, 1).FirstOrDefault();
                    title = Localizer.Pick($"赐物 {clan.Name}", $"Item to {clan.Name}");
                    hint = first != null
                        ? Localizer.Pick($"库存最高价：「{first.Name}」（基价 {first.Value}）",
                                         $"Top item: {first.Name} (base value {first.Value})")
                        : Localizer.Pick("君主库存为空", "Ruler inventory empty");
                    ok = GraceEngine.CanRewardItem(kingdom, clan, first, out why);
                    detail = Localizer.Pick("选中后再选具体一件。", "Pick to choose the exact item.");
                }
                else if (kind == KSeize && carrier == CFine)
                {
                    bool can = GraceEngine.CanSeizeFine(kingdom, state, clan, out why, out int amount);
                    title = Localizer.Pick($"罚金 {clan.Name}", $"Fine {clan.Name}");
                    hint = Localizer.Pick($"不忠 {dis:F1}｜他家金库 {clan.Leader.Gold} ⇒ 罚 {amount}（{GraceEngine.FineRatePercent}%）",
                                          $"Disloyalty {dis:F1} | their gold {clan.Leader.Gold} -> fine {amount}");
                    ok = can;
                    detail = Localizer.Pick("选中后进最终确认。", "Pick to reach the final confirmation.");
                }
                else if (kind == KSeize && carrier == CFief)
                {
                    var picked = GraceEngine.CanSeizeFief(kingdom, state, clan, out why, out var f) ? f : null;
                    title = Localizer.Pick($"夺地 {clan.Name}", $"Take fief from {clan.Name}");
                    hint = picked != null
                        ? Localizer.Pick($"将收「{picked.Name}」（繁荣 {(picked.Town?.Prosperity ?? 0f):F0}）｜不忠 {dis:F1}",
                                         $"Will take {picked.Name} (prosperity {(picked.Town?.Prosperity ?? 0f):F0}) | disloyalty {dis:F1}")
                        : Localizer.Pick($"他家封地 0 座｜不忠 {dis:F1}", $"They hold no fief | disloyalty {dis:F1}");
                    ok = picked != null;
                    detail = Localizer.Pick("选中后进最终确认（收回最值钱的一座）。", "Pick to confirm (their richest fief is taken).");
                }
                else
                {
                    var picked = GraceEngine.CanSeizeGear(kingdom, state, clan, out why, out var g) ? g : null;
                    title = Localizer.Pick($"缴械 {clan.Name}", $"Disarm {clan.Name}");
                    hint = picked != null
                        ? Localizer.Pick($"将缴「{picked.Name}」（基价 {picked.Value}）｜不忠 {dis:F1}",
                                         $"Will take {picked.Name} (base value {picked.Value}) | disloyalty {dis:F1}")
                        : Localizer.Pick($"无可缴装备｜不忠 {dis:F1}", $"Nothing to confiscate | disloyalty {dis:F1}");
                    ok = picked != null;
                    detail = Localizer.Pick("选中后进最终确认（缴其最贵一件）。", "Pick to confirm (their priciest item).");
                }

                items.Add(new M2ChoiceItem("t:" + clan.StringId, title, hint, ok, why, detail));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == KPardon ? Localizer.Pick("赦免 · 选对象", "Pardon - pick a house")
                      : kind == KReward ? Localizer.Pick($"赏赐（{CarrierLabel(carrier)}）· 选对象", $"Reward ({CarrierLabel(carrier)}) - pick a house")
                                        : Localizer.Pick($"褫夺（{CarrierLabel(carrier)}）· 选对象", $"Seize ({CarrierLabel(carrier)}) - pick a house"),
                HeadLine = Localizer.Pick("右列是该家的实际读数；灰行点开有原因（含频控）。",
                                          "The right column is the real figure; greyed rows explain why (cooldowns included)."),
                FootNote = Localizer.Pick("选中一家，进入最终确认。", "Pick one house; the next screen confirms."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[恩典]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0) OpenFinal(kingdom, kind, carrier, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        private static string CarrierLabel(string carrier)
            => carrier == CGold ? Localizer.Pick("资金", "gold")
             : carrier == CFief ? Localizer.Pick("封地", "fief")
             : carrier == CItem ? Localizer.Pick("物品", "item")
             : carrier == CFine ? Localizer.Pick("罚金", "fine")
             : carrier == CGear ? Localizer.Pick("装备", "gear")
             : Localizer.Pick("资金", "gold");

        // ── L4：最终确认（资金＝三档额度；物品＝选件列表；其余＝单行"就这样办"）──
        private static void OpenFinal(Kingdom kingdom, string kind, string carrier, string clanId)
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
                    Localizer.Pick($"君主付 影响力 {GraceEngine.PardonInfluenceCost} ＋ {gold} 金", $"Ruler pays {GraceEngine.PardonInfluenceCost} influence + {gold} gold"),
                    GraceEngine.CanPardon(kingdom, state, clan, out var why) && (why = GraceEngine.CooldownReason(state, clan, GraceKinds.Pardon)) == null, why,
                    Localizer.Pick($"{clan.Name}：不忠 {dis:F1} → 0｜关系 +{GraceEngine.PardonRelationGain}｜君恩 +1",
                                   $"{clan.Name}: disloyalty {dis:F1} -> 0, relation +{GraceEngine.PardonRelationGain}, favour +1")));
            }
            else if (kind == KReward && carrier == CGold)
            {
                foreach (int amount in AmountTiers)
                {
                    int gain = GraceEngine.RewardGoldRelation(amount);
                    bool ok = GraceEngine.CanRewardGold(kingdom, clan, amount, out var why)
                              && (why = GraceEngine.CooldownReason(state, clan, GraceKinds.RewardGold)) == null;
                    items.Add(new M2ChoiceItem("go:" + amount,
                        Localizer.Pick($"赏 {amount}", $"Reward {amount}"),
                        Localizer.Pick($"君主付 {amount} ⇒ 关系 +{gain}、君恩 +1", $"Ruler pays {amount} -> relation +{gain}, favour +1"),
                        ok, why,
                        Localizer.Pick($"{clan.Name}：君恩累计 {GraceEngine.RoyalFavorOf(state, clan)}（窗口 720 天）",
                                       $"{clan.Name}: royal favour so far {GraceEngine.RoyalFavorOf(state, clan)}")));
                }
            }
            else if (kind == KReward && carrier == CItem)
            {
                foreach (var item in GraceEngine.RulerItems(kingdom, 12))
                {
                    int gain = GraceEngine.ItemRelation(item.Value);
                    bool ok = GraceEngine.CanRewardItem(kingdom, clan, item, out var why);
                    items.Add(new M2ChoiceItem("item:" + item.StringId,
                        Localizer.Pick($"赐「{item.Name}」", $"Give {item.Name}"),
                        Localizer.Pick($"基价 {item.Value} ⇒ 关系 +{gain}（封顶 +{GraceCooldown.ItemRelationCap}）、君恩 +{GraceEngine.RewardItemRoyalFavor}",
                                       $"Base value {item.Value} -> relation +{gain} (cap +{GraceCooldown.ItemRelationCap}), favour +{GraceEngine.RewardItemRoyalFavor}"),
                        ok, why,
                        Localizer.Pick($"选中即执行（物品移出君主库存 ⇒ {clan.Name} 族长）。",
                                       $"Picking applies it (item leaves the ruler's inventory).")));
                }
            }
            else if (kind == KReward && carrier == CFief)
            {
                bool can = GraceEngine.CanRewardFief(kingdom, clan, out var why, out var fief);
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 赏地", "Do it - grant a fief"),
                    can ? Localizer.Pick($"将「{fief.Name}」直授 {clan.Name}", $"Grant {fief.Name} to {clan.Name}") : Localizer.Pick("（不可）", "(not available)"),
                    can, why,
                    Localizer.Pick($"关系 +{GraceEngine.RewardFiefRelationGain}、君恩 +{GraceEngine.RewardFiefRoyalFavor}；该家长期收益（原生）",
                                   $"Relation +{GraceEngine.RewardFiefRelationGain}, favour +{GraceEngine.RewardFiefRoyalFavor}; long-term income (native)")));
            }
            else
            {
                items.Add(BuildSeizeRow(kingdom, state, clan, carrier));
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
                OnConfirm = ids => Apply(kingdom, state, kind, carrier, clan, ids),
                OnCancel = () => { },
            });
        }

        private static M2ChoiceItem BuildSeizeRow(Kingdom kingdom, KingdomState state, Clan clan, string carrier)
        {
            if (carrier == CFine)
            {
                bool can = GraceEngine.CanSeizeFine(kingdom, state, clan, out var why, out int amount);
                return new M2ChoiceItem("go",
                    Localizer.Pick($"就这样办 —— 罚 {amount}", $"Do it - fine {amount}"),
                    Localizer.Pick($"罚其金库 {GraceEngine.FineRatePercent}%｜关系 -{GraceEngine.FineRelationPenalty}、不忠 +{GraceEngine.FineDisloyaltyGain:F1}、君恩 -{GraceEngine.FineRoyalFavorMagnitude}",
                                   $"Take {GraceEngine.FineRatePercent}% of the treasury - relation -{GraceEngine.FineRelationPenalty}, disloyalty +{GraceEngine.FineDisloyaltyGain:F1}, favour -{GraceEngine.FineRoyalFavorMagnitude}"),
                    can, why,
                    Localizer.Pick($"{clan.Name}：不忠 {GraceEngine.DisloyaltyOf(state, clan):F1}｜他家金库 {clan.Leader.Gold}",
                                   $"{clan.Name}: disloyalty {GraceEngine.DisloyaltyOf(state, clan):F1}; their gold {clan.Leader.Gold}"));
            }
            if (carrier == CFief)
            {
                bool can = GraceEngine.CanSeizeFief(kingdom, state, clan, out var why, out var fief);
                return new M2ChoiceItem("go",
                    Localizer.Pick("就这样办 —— 夺地", "Do it - take a fief"),
                    can ? Localizer.Pick($"收回「{fief.Name}」归王室｜关系 -{GraceEngine.SeizeRelationPenalty}、不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}",
                                         $"Take {fief.Name} back to the crown - relation -{GraceEngine.SeizeRelationPenalty}, disloyalty +{GraceEngine.SeizeDisloyaltyGain:F1}, favour -{GraceEngine.SeizeRoyalFavorMagnitude}")
                        : Localizer.Pick("（不可）", "(not available)"),
                    can, why,
                    Localizer.Pick($"{clan.Name}：不忠 {GraceEngine.DisloyaltyOf(state, clan):F1}（门槛 ≥{GraceEngine.SeizeMinDisloyalty:F0}）",
                                   $"{clan.Name}: disloyalty {GraceEngine.DisloyaltyOf(state, clan):F1} (needs >= {GraceEngine.SeizeMinDisloyalty:F0})"));
            }

            bool ok = GraceEngine.CanSeizeGear(kingdom, state, clan, out var reason, out var gear);
            return new M2ChoiceItem("go",
                Localizer.Pick("就这样办 —— 缴械", "Do it - disarm"),
                ok ? Localizer.Pick($"缴「{gear.Name}」（基价 {gear.Value}）｜关系 -{GraceEngine.GearRelationPenalty}、不忠 +{GraceEngine.GearDisloyaltyGain:F1}、君恩 -{GraceEngine.GearRoyalFavorMagnitude}",
                                    $"Take {gear.Name} (value {gear.Value}) - relation -{GraceEngine.GearRelationPenalty}, disloyalty +{GraceEngine.GearDisloyaltyGain:F1}, favour -{GraceEngine.GearRoyalFavorMagnitude}")
                   : Localizer.Pick("（不可）", "(not available)"),
                ok, reason,
                Localizer.Pick($"{clan.Name}：不忠 {GraceEngine.DisloyaltyOf(state, clan):F1}（门槛 ≥{GraceEngine.GearMinDisloyalty:F0}）",
                               $"{clan.Name}: disloyalty {GraceEngine.DisloyaltyOf(state, clan):F1} (needs >= {GraceEngine.GearMinDisloyalty:F0})"));
        }

        // ── 执行（每次恩典：执行 → 留痕（旧路径）→ 播报）──────────────────────
        private static void Apply(Kingdom kingdom, KingdomState state, string kind, string carrier, Clan clan, List<string> ids)
        {
            if (ids == null || ids.Count == 0) return;
            string id = ids[0];
            string who = kingdom.RulingClan?.Leader?.Name?.ToString() ?? kingdom.Name?.ToString();

            if (kind == KPardon)
            {
                if (id != "go" || !GraceEngine.Pardon(kingdom, state, clan)) return;
                GraceEngine.NoteExecuted(state, clan, GraceKinds.Pardon, 0);
                GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 赦免 {clan.Name}（关系 +{GraceEngine.PardonRelationGain}、君恩 +1）",
                                                    $"[Royal grace] {who} pardons {clan.Name}"));
                return;
            }

            if (kind == KReward)
            {
                if (carrier == CGold && id.StartsWith("go:") && int.TryParse(id.Substring(3), out int amount))
                {
                    if (!GraceEngine.RewardGold(kingdom, state, clan, amount)) return;
                    GraceEngine.NoteExecuted(state, clan, GraceKinds.RewardGold, amount);
                    GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 赏 {clan.Name} {amount} 第纳尔（君恩 +1）",
                                                        $"[Royal grace] {who} rewards {clan.Name} {amount} denars"));
                }
                else if (carrier == CItem && id.StartsWith("item:"))
                {
                    string itemId = id.Substring(5);
                    var item = GraceEngine.RulerItems(kingdom, 24).FirstOrDefault(i => i.StringId == itemId);
                    if (item == null || !GraceEngine.RewardItem(kingdom, state, clan, item)) return;
                    GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 赐 {clan.Name}「{item.Name}」（君恩 +{GraceEngine.RewardItemRoyalFavor}）",
                                                        $"[Royal grace] {who} gifts {item.Name} to {clan.Name}"));
                }
                else if (carrier == CFief && id == "go")
                {
                    if (!GraceEngine.RewardFief(kingdom, state, clan)) return;
                    GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 授 {clan.Name} 一座封地（关系 +{GraceEngine.RewardFiefRelationGain}、君恩 +{GraceEngine.RewardFiefRoyalFavor}）",
                                                        $"[Royal grace] {who} grants a fief to {clan.Name}"));
                }
                return;
            }

            if (id != "go") return;
            if (carrier == CFine)
            {
                if (!GraceEngine.SeizeFine(kingdom, state, clan)) return;
                GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 罚 {clan.Name} 金库 {GraceEngine.FineRatePercent}%（不忠 +{GraceEngine.FineDisloyaltyGain:F1}、君恩 -{GraceEngine.FineRoyalFavorMagnitude}）",
                                                    $"[Royal grace] {who} fines {clan.Name}"));
            }
            else if (carrier == CFief)
            {
                if (!GraceEngine.SeizeFief(kingdom, state, clan)) return;
                GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 夺 {clan.Name} 一座封地（不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}）",
                                                    $"[Royal grace] {who} seizes a fief from {clan.Name}"));
            }
            else
            {
                if (!GraceEngine.SeizeGear(kingdom, state, clan)) return;
                GraceEngine.Announce(Localizer.Pick($"[王恩] {who} 缴 {clan.Name} 族长装备（不忠 +{GraceEngine.GearDisloyaltyGain:F1}、君恩 -{GraceEngine.GearRoyalFavorMagnitude}）",
                                                    $"[Royal grace] {who} disarms {clan.Name}"));
            }
        }
    }
}
