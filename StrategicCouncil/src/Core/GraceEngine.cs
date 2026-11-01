using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Models;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **恩典（赦 · 赏 · 夺）**（**2026-10-03 第 3 批** ·《王恩与皇室赐婚》§四 机制一）。
    ///
    /// 它解决的问题（草稿 §二）："**有威无恩**" —— 君主工具箱全是硬的（训示/褫夺/震慑），
    /// 唯一的"恩"是低频分封；君臣之间**没有恩典账**（私盟/派系对君主全锁）。
    ///
    /// 口径纪律：
    /// · 数值**全部取自草稿 §四**（无一处自创）；赏金关系收益用**线性**把草稿端点 [1000, 50000] 映到 [+1, +10]；
    /// · **不忠变动走 `StateManager` 的公开入口**（赦免＝`ReduceDisloyalty` 清零并留流水）；
    /// · 君恩账走 `FavorLedger.RecordRoyalFavor` / `RoyalFavorOf`（窗口 720 天，与第一案人情账**同构不同表**）；
    /// · **开关关闭 ⇒ 议事单不出现该项、动作直接返回 false**（关态逐字同旧）。
    /// </summary>
    public static class GraceEngine
    {
        // ── 数值（草稿 §四 原值）──────────────────────────────────────────────
        /// <summary>赦免影响力代价（草稿：150）。</summary>
        public const int PardonInfluenceCost = 150;

        /// <summary>赦免第纳尔代价：**每 1 点不忠 2000**（草稿原式）。</summary>
        public const int PardonGoldPerDisloyalty = 2000;

        /// <summary>赦免的关系收益（草稿：+10）。</summary>
        public const int PardonRelationGain = 10;

        /// <summary>赏金下限（草稿：自选 1000~50000；本屏先给固定档，档值落在此区间内）。</summary>
        public const int RewardGoldMin = 1000;

        /// <summary>赏金上限（同上）。</summary>
        public const int RewardGoldMax = 50000;

        /// <summary>赏金关系收益封顶（草稿：+10）。</summary>
        public const int RewardGoldRelationCap = 10;

        /// <summary>本屏给出的赏金档（都在草稿区间内；要更细的额度改成数字键盘即可）。</summary>
        public const int RewardGoldTier = 10000;

        /// <summary>赦免 / 赏金的君恩记账额度（草稿：各 +1）。</summary>
        public const float RoyalFavorPerGrace = 1f;

        /// <summary>`ReduceDisloyalty` 的流水键（本地化键名见 `Localizer`）。</summary>
        public const string PardonReasonKey = "violation_royal_pardon";

        /// <summary>开关是否允许恩典（关闭 ⇒ 入口不出现、动作不执行）。</summary>
        public static bool Enabled => Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true
            || Settings.RoundtableSettings.Instance?.RoyalFavorEnabled == true;   // 案一独立开关（2026-10-03）

        /// <summary>某封臣当前不忠值（读 `state.ObedienceRecords`；无记录 ⇒ 0）。</summary>
        public static float DisloyaltyOf(KingdomState state, Clan clan)
        {
            if (state?.ObedienceRecords == null || clan == null) return 0f;
            var rec = state.ObedienceRecords.FirstOrDefault(r => r != null && r.ClanId == clan.StringId);
            return rec?.DisloyaltyScore ?? 0f;
        }

        /// <summary>赦免的金币代价（草稿原式：2000 × 不忠值）。</summary>
        public static int PardonGoldCost(float disloyalty) => (int)Math.Ceiling(Math.Max(0f, disloyalty) * PardonGoldPerDisloyalty);

        /// <summary>
        /// 赏金的关系收益：**线性**映射 [1000, 50000] → [+1, +10]（端点取自草稿，中段线性 —— 不自创曲线）。
        /// </summary>
        public static int RewardGoldRelation(int amount)
        {
            if (amount <= RewardGoldMin) return 1;
            if (amount >= RewardGoldMax) return RewardGoldRelationCap;
            int span = RewardGoldMax - RewardGoldMin;
            return 1 + (int)Math.Round((amount - RewardGoldMin) * (RewardGoldRelationCap - 1) / (double)span);
        }

        /// <summary>君恩（君主对某封臣的恩典账，窗口 720 天）。</summary>
        public static int RoyalFavorOf(KingdomState state, Clan clan)
            => state == null || clan == null ? 0 : FavorLedger.RoyalFavorOf(state.RoyalFavors, clan.StringId, RoundtableEngine.CurrentDay);

        // ── 可行性与执行 ────────────────────────────────────────────────────

        /// <summary>能否赦免：开关开 ＋ 不忠 &gt; 0 ＋ 君主付得起（影响力与第纳尔）。</summary>
        public static bool CanPardon(Kingdom kingdom, KingdomState state, Clan clan, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || clan == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (clan == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }

            float dis = DisloyaltyOf(state, clan);
            if (dis <= 0f) { reason = Localizer.Get("grace_reason_clean"); return false; }

            int gold = PardonGoldCost(dis);
            if (kingdom.RulingClan.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }
            if (kingdom.RulingClan.Influence < PardonInfluenceCost)
            { reason = Localizer.Get("grace_reason_influence", PardonInfluenceCost, (int)kingdom.RulingClan.Influence); return false; }
            if (kingdom.RulingClan.Leader.Gold < gold)
            { reason = Localizer.Get("grace_reason_gold", gold, kingdom.RulingClan.Leader.Gold); return false; }
            return true;
        }

        /// <summary>能否赏金：开关开 ＋ 君主付得起 ＋ 不是统治家族自己。</summary>
        public static bool CanRewardGold(Kingdom kingdom, Clan clan, int amount, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan == null || clan == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (clan == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (kingdom.RulingClan.Leader == null || clan.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }
            if (kingdom.RulingClan.Leader.Gold < amount)
            { reason = Localizer.Get("grace_reason_gold", amount, kingdom.RulingClan.Leader.Gold); return false; }
            return true;
        }

        /// <summary>**赦免**：付影响力 ＋ 第纳尔 ⇒ 不忠清零（`ReduceDisloyalty` 留流水）＋ 关系 +10 ＋ 君恩 +1。</summary>
        public static bool Pardon(Kingdom kingdom, KingdomState state, Clan clan)
        {
            if (!CanPardon(kingdom, state, clan, out _)) return false;

            float dis = DisloyaltyOf(state, clan);
            int gold = PardonGoldCost(dis);
            var ruling = kingdom.RulingClan;

            ruling.Influence -= PardonInfluenceCost;
            ruling.Leader.ChangeHeroGold(-gold);

            // 唯一公开入口：一次减掉当前全部不忠 ⇒ 清零，并留下"谁赦了谁"的流水
            StateManager.ReduceDisloyalty(state, clan, dis, PardonReasonKey, null);

            ChangeRelationSafe(ruling.Leader, clan.Leader, PardonRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, clan.StringId, (int)RoyalFavorPerGrace, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[恩典] {ruling.Name} **赦免** {clan.Name}：不忠 {dis:F1} → 0"
                + $"｜代价 影响力 {PardonInfluenceCost}、{gold} 第纳尔｜关系 +{PardonRelationGain}｜君恩 +{RoyalFavorPerGrace:F0}");
            return true;
        }

        /// <summary>**赏金**：君主金库 → 族长；关系按金额线性上涨（封顶 +10）；君恩 +1。</summary>
        public static bool RewardGold(Kingdom kingdom, KingdomState state, Clan clan, int amount)
        {
            if (!CanRewardGold(kingdom, clan, amount, out _)) return false;

            var ruling = kingdom.RulingClan;
            int gain = RewardGoldRelation(amount);

            ruling.Leader.ChangeHeroGold(-amount);
            clan.Leader.ChangeHeroGold(amount);

            ChangeRelationSafe(ruling.Leader, clan.Leader, gain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, clan.StringId, (int)RoyalFavorPerGrace, RoundtableEngine.CurrentDay);

            RoundtableDiagnostics.LogError(
                $"[恩典] {ruling.Name} **赏赐** {clan.Name} {amount} 第纳尔"
                + $"｜关系 +{gain}（封顶 +{RewardGoldRelationCap}）｜君恩 +{RoyalFavorPerGrace:F0}"
                + $"｜该家君恩累计 {RoyalFavorOf(state, clan)}");
            return true;
        }

        // ══ **褫夺（罚）· 三载体 ＋ 赏赐的两件载体**（**2026-10-03 补齐**）══════════════════════
        // 数值**逐字取自案一 §四 表格**。⚠️ 更正：旧版"褫夺·资金 自选 1000~50000"是我早先自造的
        // （案里的"夺"只有三档：**罚金＝金库 25%** ／ **封地＝一座** ／ **装备＝最贵 1 件**），已删除。
        // 频控（同对象同选项 180 天；赏金每周 ≤1）、流水记账（`GraceRecord` 号段 8）、播报（§九）同步落地。

        /// <summary>`AddDisloyalty` 的流水键（案一 §四表原样）。</summary>
        public const string SeizeReasonKey = "violation_royal_forfeiture";

        // ── 褫夺-罚金（不忠 ≥3；罚其金库 25%；关系 −10；不忠 +1；君恩 −1）──
        public const float FineMinDisloyalty = 3f;
        public const int FineRatePercent = 25;
        public const int FineRelationPenalty = 10;
        public const float FineDisloyaltyGain = 1f;
        public const int FineRoyalFavorMagnitude = 1;

        // ── 褫夺-封地（不忠 ≥5；收回一座归王室；关系 −20；不忠 +3；君恩 −2）──
        public const float SeizeMinDisloyalty = 5f;
        public const int SeizeRelationPenalty = 20;
        public const float SeizeDisloyaltyGain = 3f;
        public const int SeizeRoyalFavorMagnitude = 2;

        // ── 褫夺-装备（不忠 ≥3；没收族长最贵装备 1 件；关系 −8；不忠 +1；君恩 −1）──
        public const float GearMinDisloyalty = 3f;
        public const int GearRelationPenalty = 8;
        public const float GearDisloyaltyGain = 1f;
        public const int GearRoyalFavorMagnitude = 1;

        // ── 赏赐-封地（王室自有 ≥3 且赏出后仍余 ≥2；一座；关系 +20；君恩 +2）──
        public const int RewardFiefOwnMin = 3;
        public const int RewardFiefKeepMin = 2;
        public const int RewardFiefRelationGain = 20;
        public const int RewardFiefRoyalFavor = 2;

        // ── 赏赐-物品（玩家库存选件；关系 +f(基价) 封顶 +5；君恩 +1）──
        public const int RewardItemRoyalFavor = 1;
        public const int ItemValuePerRelation = 2000;

        // ── 频控（§四.3）：180 天／对象／选项；赏金每周 ≤1；物品封顶 +5 ────────────────

        /// <summary>频控与前置的统一原因出口（UI 与 AI 共用；**null ＝ 可办**）。</summary>
        public static string CooldownReason(KingdomState state, Clan clan, string kind)
        {
            if (!Enabled) return Localizer.Get("grace_reason_disabled");
            int today = RoundtableEngine.CurrentDay;
            var log = state?.Graces;
            if (GraceCooldown.KindOnCooldown(log, clan?.StringId, kind, today))
                return Localizer.Pick($"此人对这一档 180 天内刚受过恩（同对象同选项只办一次）",
                                      $"Same option on the same house is on cooldown (180 days)");
            if (kind == GraceKinds.RewardGold && GraceCooldown.RewardWeekFull(log, today))
                return Localizer.Pick("赏金每周只办一次（本周已用）", "Gold reward is once per week (already used)");
            return null;
        }

        /// <summary>执行留痕（一次恩典 = 一条；频控与 AI 频率都从它推导）。UI 与 AI 的**唯一记账入口**。</summary>
        public static void NoteExecuted(KingdomState state, Clan clan, string kind, int amount)
        {
            if (state == null || clan == null) return;
            state.Graces ??= new List<GraceRecord>();
            int today = RoundtableEngine.CurrentDay;
            GraceCooldown.Prune(state.Graces, today);
            state.Graces.Add(new GraceRecord { ClanId = clan.StringId, Kind = kind, Day = today, Amount = amount });
        }

        /// <summary>**本王国播报**（案一 §九）：一次恩典／赐婚一条，写明对象、档位、代价、账目。</summary>
        public static void Announce(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            RoundtableDiagnostics.Notify(message);
        }

        /// <summary>王室"自有城镇/城堡"（按繁荣度升序 ⇒ 优先赏出最小的那座：留好的给自己）。</summary>
        public static List<Settlement> RulerFiefs(Kingdom kingdom)
            => kingdom?.RulingClan?.Fiefs?
                   .Where(s => s != null && (s.IsTown || s.IsCastle) && s.Settlement != null)   // ⚠️ 元素是 Town，要 .Settlement 这层壳（口径同 ClanFoundationEngine.Propose.cs:239）
                   .OrderBy(s => s.Prosperity)
                   .Select(s => s.Settlement).ToList()
               ?? new List<Settlement>();

        // ── 赏赐-封地 ───────────────────────────────────────────────────────
        public static bool CanRewardFief(Kingdom kingdom, Clan target, out string reason, out Settlement picked)
        {
            reason = null; picked = null;
            if (!Enabled || kingdom?.RulingClan?.Leader == null || target == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (target == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (target.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }
            // **2026-10-18 用户实测（"雇佣军家族莫名其妙有了一座城"）**：雇佣兵**不受赏地** ——
            // 与分封链同一口径（`FiefAuctionEngine.WantsMoreLand` / `FiefCouncilUI.GrantCandidates`）。
            // 恩典是**君主直授**的旁路，若不堵，同样会把城塞给雇佣兵。
            if (RoundtableEngine.IsMercenaryClan(target))
            {
                reason = Localizer.Pick("雇佣兵不领封地", "Mercenaries cannot hold fiefs");
                return false;
            }

            var mine = RulerFiefs(kingdom);
            if (mine.Count < RewardFiefOwnMin)
            {
                reason = Localizer.Pick($"王室自有城镇/城堡只有 {mine.Count} 座 < {RewardFiefOwnMin} ⇒ 不够赏",
                                        $"The crown holds only {mine.Count} towns/castles (needs >= {RewardFiefOwnMin})");
                return false;
            }
            if (mine.Count - 1 < RewardFiefKeepMin)
            {
                reason = Localizer.Pick($"赏出后只剩 {mine.Count - 1} 座 < {RewardFiefKeepMin} ⇒ 王室家底须留住",
                                        $"Only {mine.Count - 1} would remain (needs >= {RewardFiefKeepMin})");
                return false;
            }
            picked = mine[0];
            return true;
        }

        /// <summary>**赏赐·封地**：一座王室领直授该家 ⇒ 关系 +20、君恩 +2（原生划拨，仓内 5 处同款用法）。</summary>
        public static bool RewardFief(Kingdom kingdom, KingdomState state, Clan target)
        {
            if (!CanRewardFief(kingdom, target, out _, out var fief)) return false;
            var ruler = kingdom.RulingClan.Leader;

            ChangeOwnerOfSettlementAction.ApplyByDefault(target.Leader, fief);
            ChangeRelationSafe(ruler, target.Leader, RewardFiefRelationGain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, target.StringId, RewardFiefRoyalFavor, RoundtableEngine.CurrentDay);
            NoteExecuted(state, target, GraceKinds.RewardFief, 0);

            RoundtableDiagnostics.LogError(
                $"[恩典] {kingdom.RulingClan.Name} **赏赐·封地** {target.Name}：「{fief.Name}」直授｜关系 +{RewardFiefRelationGain}｜君恩 +{RewardFiefRoyalFavor}");
            return true;
        }

        // ── 赏赐-物品 ───────────────────────────────────────────────────────
        /// <summary>君主库存里按基价降序的前 N 件（选件屏的数据源）。</summary>
        public static List<ItemObject> RulerItems(Kingdom kingdom, int max = 12)
        {
            var roster = kingdom?.RulingClan?.Leader?.PartyBelongedTo?.ItemRoster;
            if (roster == null) return new List<ItemObject>();
            return roster.Where(e => e.Amount > 0 && e.EquipmentElement.Item != null)
                         .Select(e => e.EquipmentElement.Item)
                         .Distinct()
                         .OrderByDescending(i => i.Value)
                         .Take(max).ToList();
        }

        /// <summary>物品价值 ⇒ 关系增益：每 `ItemValuePerRelation` 基价 +1，**单次封顶 +5**（案一 §四表）。</summary>
        public static int ItemRelation(int value)
            => Math.Min(GraceCooldown.ItemRelationCap, Math.Max(1, value / ItemValuePerRelation));

        public static bool CanRewardItem(Kingdom kingdom, Clan target, ItemObject item, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan?.Leader == null || target == null || item == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (target == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (target.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }
            if (target.Leader.PartyBelongedTo == null) { reason = Localizer.Pick("他家族长没有随行队伍 ⇒ 收不到实物", "That leader has no party to receive goods"); return false; }
            if (kingdom.RulingClan.Leader.PartyBelongedTo?.ItemRoster == null) { reason = Localizer.Pick("君主库存不可用（需随行队伍）", "Ruler inventory unavailable (needs a party)"); return false; }
            return true;
        }

        /// <summary>**赏赐·物品**：库存转移 1 件 ⇒ 关系 +f(基价)（封顶 +5）、君恩 +1。</summary>
        public static bool RewardItem(Kingdom kingdom, KingdomState state, Clan target, ItemObject item)
        {
            if (!CanRewardItem(kingdom, target, item, out _)) return false;

            kingdom.RulingClan.Leader.PartyBelongedTo.ItemRoster.AddToCounts(item, -1);
            target.Leader.PartyBelongedTo.ItemRoster.AddToCounts(item, 1);

            int gain = ItemRelation(item.Value);
            ChangeRelationSafe(kingdom.RulingClan.Leader, target.Leader, gain);
            FavorLedger.RecordRoyalFavor(state.RoyalFavors, target.StringId, RewardItemRoyalFavor, RoundtableEngine.CurrentDay);
            NoteExecuted(state, target, GraceKinds.RewardItem, item.Value);

            RoundtableDiagnostics.LogError(
                $"[恩典] {kingdom.RulingClan.Name} **赏赐·物品** {target.Name}：「{item.Name}」（基价 {item.Value}）⇒ 关系 +{gain}（封顶 +{GraceCooldown.ItemRelationCap}）｜君恩 +{RewardItemRoyalFavor}");
            return true;
        }

        // ── 褫夺的公共落账（资金转移 ＋ 关系 ＋ 记恨 ＋ 君恩 ＋ 流水 ＋ 日志）────────
        private static void ApplySeize(Kingdom kingdom, KingdomState state, Clan clan, int goldTaken,
            int relationPenalty, float disloyaltyGain, int favorMagnitude, string kind, string label)
        {
            var ruling = kingdom.RulingClan;
            if (goldTaken > 0 && clan.Leader != null)
            {
                clan.Leader.ChangeHeroGold(-goldTaken);
                ruling.Leader.ChangeHeroGold(goldTaken);
            }
            if (relationPenalty != 0) ChangeRelationSafe(ruling.Leader, clan.Leader, -relationPenalty);
            StateManager.AddDisloyalty(state, clan.StringId, disloyaltyGain, SeizeReasonKey);

            bool booked = FavorLedger.RecordRoyalFavor(state.RoyalFavors, clan.StringId, -favorMagnitude, RoundtableEngine.CurrentDay);
            NoteExecuted(state, clan, kind, goldTaken);

            RoundtableDiagnostics.LogError(
                $"[恩典] {ruling.Name} **褫夺·{label}** {clan.Name}"
                + (goldTaken > 0 ? $" {goldTaken} 第纳尔" : "")
                + $"｜关系 -{relationPenalty}｜不忠 +{disloyaltyGain:F1}（记恨）｜君恩 -{favorMagnitude}"
                + (booked ? "" : "（账本拒收负值 ⇒ 君恩变动未入账，已留痕）"));
        }

        private static bool SeizePrecondition(Kingdom kingdom, KingdomState state, Clan clan, float minDisloyalty,
            string kind, out string reason)
        {
            reason = null;
            if (!Enabled || kingdom?.RulingClan?.Leader == null || clan == null) { reason = Localizer.Get("grace_reason_disabled"); return false; }
            if (clan == kingdom.RulingClan) { reason = Localizer.Get("grace_reason_ruling"); return false; }
            if (clan.Leader == null) { reason = Localizer.Get("grace_reason_no_leader"); return false; }

            float dis = DisloyaltyOf(state, clan);
            if (dis < minDisloyalty)
            {
                reason = Localizer.Pick($"不忠 {dis:F1} < {minDisloyalty:F0}：罚要立得住，先看他是否已离心",
                                        $"Disloyalty {dis:F1} < {minDisloyalty:F0}: not enough to justify a seizure");
                return false;
            }
            var cd = CooldownReason(state, clan, kind);
            if (cd != null) { reason = cd; return false; }
            return true;
        }

        // ── 褫夺-罚金 ───────────────────────────────────────────────────────
        public static bool CanSeizeFine(Kingdom kingdom, KingdomState state, Clan clan, out string reason, out int amount)
        {
            amount = 0;
            if (!SeizePrecondition(kingdom, state, clan, FineMinDisloyalty, GraceKinds.SeizeFine, out reason)) return false;
            amount = Math.Max(1, clan.Leader.Gold * FineRatePercent / 100);
            if (amount <= 0) { reason = Localizer.Pick("他家金库已空 ⇒ 罚不出东西", "Their treasury is empty"); return false; }
            return true;
        }

        public static bool SeizeFine(Kingdom kingdom, KingdomState state, Clan clan)
        {
            if (!CanSeizeFine(kingdom, state, clan, out _, out int amount)) return false;
            ApplySeize(kingdom, state, clan, amount, FineRelationPenalty, FineDisloyaltyGain,
                FineRoyalFavorMagnitude, GraceKinds.SeizeFine, $"罚金（金库 {FineRatePercent}%）");
            return true;
        }

        // ── 褫夺-封地 ───────────────────────────────────────────────────────
        public static bool CanSeizeFief(Kingdom kingdom, KingdomState state, Clan clan, out string reason, out Settlement picked)
        {
            picked = null;
            if (!SeizePrecondition(kingdom, state, clan, SeizeMinDisloyalty, GraceKinds.SeizeFief, out reason)) return false;

            picked = clan.Fiefs?.Where(s => s != null && (s.IsTown || s.IsCastle) && s.Settlement != null)
                           .OrderByDescending(s => s.Prosperity)
                           .Select(s => s.Settlement).FirstOrDefault();
            if (picked == null) { reason = Localizer.Pick("他家没有城镇/城堡可收", "That house holds no town or castle"); return false; }
            return true;
        }

        /// <summary>**褫夺·封地**：收回其最值钱的一座归王室（惩罚性质，故取繁荣度最高者）。</summary>
        public static bool SeizeFief(Kingdom kingdom, KingdomState state, Clan clan)
        {
            if (!CanSeizeFief(kingdom, state, clan, out _, out var fief)) return false;
            ChangeOwnerOfSettlementAction.ApplyByDefault(kingdom.RulingClan.Leader, fief);
            ApplySeize(kingdom, state, clan, 0, SeizeRelationPenalty, SeizeDisloyaltyGain,
                SeizeRoyalFavorMagnitude, GraceKinds.SeizeFief, $"封地（{fief.Name}）");
            return true;
        }

        // ── 褫夺-装备 ───────────────────────────────────────────────────────
        /// <summary>遍历战斗套装槽位（0..`NumEquipmentSetSlots`−1；**禁用 Enum.GetValues** —— 会混入 None/哨兵值）。</summary>
        /// <summary>该家族长**身上装备的件数**（战斗套装槽位里非空者）—— 褫夺·选对象页要读的三个数之一。</summary>
        public static int WornGearCount(Clan clan)
        {
            var eq = clan?.Leader?.BattleEquipment;
            if (eq == null) return 0;
            int n = 0;
            for (int i = 0; i < (int)EquipmentIndex.NumEquipmentSetSlots; i++)
                if (eq[i].Item != null) n++;
            return n;
        }

        public static ItemObject MostExpensiveWorn(Clan clan)
        {
            var eq = clan?.Leader?.BattleEquipment;
            if (eq == null) return null;
            ItemObject best = null;
            for (int i = 0; i < (int)EquipmentIndex.NumEquipmentSetSlots; i++)
            {
                var it = eq[i].Item;
                if (it != null && (best == null || it.Value > best.Value)) best = it;
            }
            return best;
        }

        public static bool CanSeizeGear(Kingdom kingdom, KingdomState state, Clan clan, out string reason, out ItemObject picked)
        {
            picked = null;
            if (!SeizePrecondition(kingdom, state, clan, GearMinDisloyalty, GraceKinds.SeizeGear, out reason)) return false;
            picked = MostExpensiveWorn(clan);
            if (picked == null) { reason = Localizer.Pick("他家族长身上没有装备可缴", "Their leader wears nothing to confiscate"); return false; }
            if (kingdom.RulingClan.Leader.PartyBelongedTo?.ItemRoster == null)
            {
                reason = Localizer.Pick("君主库存不可用 ⇒ 缴来的装备无处安放", "Ruler inventory unavailable to hold confiscated gear");
                return false;
            }
            return true;
        }

        /// <summary>**褫夺·装备**（羞辱档）：缴其最贵 1 件入君主库存、清空该槽 ⇒ 关系 −8、不忠 +1。</summary>
        public static bool SeizeGear(Kingdom kingdom, KingdomState state, Clan clan)
        {
            if (!CanSeizeGear(kingdom, state, clan, out _, out var item)) return false;

            var eq = clan.Leader.BattleEquipment;
            for (int i = 0; i < (int)EquipmentIndex.NumEquipmentSetSlots; i++)
            {
                if (eq[i].Item == item) { eq[i] = default(EquipmentElement); break; }
            }
            kingdom.RulingClan.Leader.PartyBelongedTo.ItemRoster.AddToCounts(item, 1);

            ApplySeize(kingdom, state, clan, 0, GearRelationPenalty, GearDisloyaltyGain,
                GearRoyalFavorMagnitude, GraceKinds.SeizeGear, $"装备（{item.Name}）");
            return true;
        }

        // ── AI 君主的恩典（案一 §四要点4 / §十一③）────────────────────────────
        /// <summary>
        /// 画像分流 ＋ **每国每 7 天 ≤1 次** ＋ 逐条播报（§九）。
        /// 分流口径（案只说"按画像分流"，档位由我拍、已登记 CHANGELOG）：
        /// **勇武＋算计 明显占优 ⇒ 罚**（夺·罚金，动最能闹的）／**荣誉＋仁慈 明显占优 ⇒ 赦**（救不忠最深的）／**均衡 ⇒ 赏**（拉拢影响力最高者）。
        /// </summary>
        public static void TryAutoGrace(Kingdom kingdom)
        {
            if (!Enabled || kingdom?.RulingClan?.Leader == null) return;

            // ══ **玩家是君主 ⇒ AI 不得代行恩典/褫夺**（**2026-11-01 用户实测**）════════════════
            // 症状：玩家收到「阿斯嘉兰德发生了一次褫夺」，但本人没做过任何操作。
            // 日志实证（15:45:17）：`[恩典] 布卢托斯 **褫夺·罚金（金库 25%）** 弗罗林 374443 第纳尔`
            //   ＋ `[王恩] …（AI·褫夺·罚金）` —— **布卢托斯 正是玩家家族**（`[立族·关系] …对玩家家族（布卢托斯）`），
            //   即 AI 拿**玩家的君权**去罚了玩家的封臣（弗罗林是玩家分出去的支族）。
            // 根因：本方法旧实现只判 `Enabled`，而 `RoundtableBehavior.OnDailyTick` 对**所有王国**每日调用它
            //   ⇒ 玩家君主这一支也被 AI 画像分流（罚/赦/赏）接管。这正是"玩家的褫夺被 AI 代办"。
            // 口径同源：`ResolvePendingMotions` 第 59 行「玩家是君主 ⇒ 审批权在玩家手上，AI 不代行」；
            //   御前会议入口 `GraceUI` 才是玩家行使恩典/褫夺的地方。
            // ⚠️ 这不豁免"玩家作为封臣被 AI 君主处罚"（案一 §四.5 的既有口径，另一条线，未改）。
            if (RoundtableEngine.IsPlayerRuler(kingdom)) return;

            var state = RoundtableEngine.GetOrCreateState(kingdom);
            if (state == null) return;

            int today = RoundtableEngine.CurrentDay;
            state.Graces ??= new List<GraceRecord>();
            if (state.Graces.Any(r => r != null && r.Day > 0 && today - r.Day < 7)) return;   // 每国每周 ≤1

            var ruler = kingdom.RulingClan.Leader;
            float harsh = ruler.GetTraitLevel(DefaultTraits.Valor) + ruler.GetTraitLevel(DefaultTraits.Calculating);
            float soft = ruler.GetTraitLevel(DefaultTraits.Honor) + ruler.GetTraitLevel(DefaultTraits.Mercy);

            var vassals = kingdom.Clans.Where(x => x != null && x != kingdom.RulingClan && x.Leader != null).ToList();
            if (vassals.Count == 0) return;

            if (harsh - soft > FactionVote.RulerTierBand)
            {
                var t = vassals.Where(x => DisloyaltyOf(state, x) >= FineMinDisloyalty)
                               .OrderByDescending(x => DisloyaltyOf(state, x)).FirstOrDefault();
                if (t != null && SeizeFine(kingdom, state, t))
                {
                    Announce(Localizer.Pick($"[王恩] {kingdom.Name}：{ruler.Name} 罚 {t.Name} 金库（AI·褫夺·罚金）",
                                            $"[Royal grace] {kingdom.Name}: {ruler.Name} fines {t.Name} (AI)"));
                    // **2026-10-06 全量审核 P2-11（案一 §四.5 红线 8）**：目标若是**玩家家族**，额外走一次
                    // **游戏内强提示**（既有播报机制，不新造专用通道）——"**不豁免玩家**"与"**玩家看得见**"
                    // 这两件事必须同时成立；旧实现只发一条普通 `Announce`，玩家在自己被褫夺时很可能错过。
                    if (t == Clan.PlayerClan)
                        RoundtableDiagnostics.StrongNotify(Localizer.Pick(
                            $"[王恩] {kingdom.Name}：{ruler.Name} **褫夺了你家金库**（不忠值过高）",
                            $"[Royal grace] {kingdom.Name}: {ruler.Name} seizes your clan's treasury"));
                }
            }
            else if (soft - harsh > FactionVote.RulerTierBand)
            {
                var t = vassals.Where(x => DisloyaltyOf(state, x) > 0f)
                               .OrderByDescending(x => DisloyaltyOf(state, x)).FirstOrDefault();
                if (t != null && CooldownReason(state, t, GraceKinds.Pardon) == null && Pardon(kingdom, state, t))
                {
                    NoteExecuted(state, t, GraceKinds.Pardon, 0);
                    Announce(Localizer.Pick($"[王恩] {kingdom.Name}：{ruler.Name} 赦 {t.Name}（AI·赦免）",
                                            $"[Royal grace] {kingdom.Name}: {ruler.Name} pardons {t.Name} (AI)"));
                }
            }
            else
            {
                // **2026-10-06 全量审核 P2-10（案一 §四.4）**：**战后赏功臣** —— 旧实现只按"影响力最高"赏，
                // 与案文"战后赏功臣（资金档）"不符。现规则：**停战 ≤30 天内**且这一国本次"战后赏功"还没用过
                // （`AiActionLedger.RewardMerit`，**随档** ⇒ 读档不刷穿）⇒ 优先赏**军功榜首**；
                // 其余情形**沿用旧口径**（影响力最高、再按君恩）——关态／非战后期逐字同旧。
                const int WarEndWindowDays = 30;      // "战后"窗口（案一文没给天数 ⇒ 本条由实现拍板，已登记）
                const int WarEndCooldownDays = 720;   // 同一国两次"战后赏功"的最小间隔（≈两个游戏年）
                var ids = WarMeritTracker.RankMeritClans(kingdom);
                Clan meritTop = null;
                if (state.LastWarEndDay > 0 && today - state.LastWarEndDay <= WarEndWindowDays
                    && ids != null && ids.Count > 0
                    && AiActionLedger.IsDue(state.AiActions, kingdom.StringId, AiActionLedger.RewardMerit, today, WarEndCooldownDays))
                {
                    meritTop = vassals.FirstOrDefault(c => c.StringId == ids[0]);   // 榜首可能是皇室/已离国 ⇒ 取不到就退回旧口径
                }

                var t = meritTop ?? vassals.OrderByDescending(x => x.Influence)
                                           .ThenBy(x => RoyalFavorOf(state, x)).FirstOrDefault();
                int amount = RewardGoldTier;
                if (t != null && CooldownReason(state, t, GraceKinds.RewardGold) == null && RewardGold(kingdom, state, t, amount))
                {
                    NoteExecuted(state, t, GraceKinds.RewardGold, amount);
                    if (meritTop != null)
                        AiActionLedger.Note(state.AiActions, kingdom.StringId, AiActionLedger.RewardMerit, today);
                    Announce(meritTop != null
                        ? Localizer.Pick($"[王恩] {kingdom.Name}：{ruler.Name} 赏**功臣** {t.Name} {amount} 第纳尔（AI·战后赏功）",
                                         $"[Royal grace] {kingdom.Name}: {ruler.Name} rewards war-hero {t.Name} {amount} denars (AI)")
                        : Localizer.Pick($"[王恩] {kingdom.Name}：{ruler.Name} 赏 {t.Name} {amount} 第纳尔（AI·赏赐）",
                                         $"[Royal grace] {kingdom.Name}: {ruler.Name} rewards {t.Name} {amount} denars (AI)"));
                }
            }
        }

        // ── 关系变更的统一容错入口（既有，未改）──────────────────────────────
        /// <summary>关系变更统一走原生流程并容错（与玩家撕约处同一做法：失败不影响恩典本身）。</summary>
        private static void ChangeRelationSafe(Hero a, Hero b, int delta)
        {
            if (a == null || b == null || a == b) return;
            try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a, b, delta); }
            catch { /* 关系调整失败不影响恩典结算 */ }
        }
    }
}
