using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// **恩典入口**（案一《王恩与皇室赐婚》§三 3×3 · 结构按用户 2026-10-03 口径）。
    ///
    /// **一级（御前会议列表）恒为四项**：**赦免 ／ 恩典 ／ 褫夺 ／ 议程**（前三项由本类提供入口；
    /// 「议程」＝既有全部议程项下移为二级，见 `PrivyCouncilUI.ShowAgendaList`）。
    ///
    /// **恩典 ＝ 皇家私恩**（用户："结婚相关的应该放在恩典 —— 这是皇家私人行为，又不是要开会过的事情"）：
    /// L2 **四行**：**赏赐（资金／封地／物品）／嫁女／撮合（四步向导）／媒官推荐（批量）**；
    /// 专制再加一行「吸纳」。各自进 L3 ＝ 选对象（或选配对）⇒ **选中即执行**。
    /// **媒官推荐**（**2026-11-01**）是默认批量路径；**撮合四步向导**保留给"我就要指定某一对"。
    ///
    /// 数值与频控全在 `GraceEngine` / `MatchmakingEngine`（三档 × 三载体、180 天/对象/选项、赏金每周 ≤1、物品封顶 +5）；
    /// 本类只负责"把账摆清楚"：右列尽量短（用户口径：说明别罗嗦），灰行写明"为什么不能点"。
    /// </summary>
    public static class GraceUI
    {
        // ── **内部选择 ID 常量**（**2026-10-07 批 1c**）────────────────────────────────────
        // 本屏四项（赏赐/嫁女/撮合/吸纳）此前在**两处**各写一遍裸串：items 首参 与 回传比较（ids[0] == …）
        // ⇒ 改一处漏一处＝**点了没反应且不报错**（正是本文件类顶那段同名多义登记所记的坑）。现同源。
        // ⚠️ 这些 ID **不落盘**（纯界面回传值）；与存档键（如 AiActionLedger.Dowry）**同值不同域** ⇒ 刻意不共用。
        private const string IdGive = "give";
        private const string IdDowry = "dowry";
        private const string IdBroker = "broker";
        private const string IdRecommend = "recommend";
        private const string IdIntake = "intake";

        // ── **本界面的"选择 ID"**（`M2ChoiceScreen` 的 `ids[0]` 回传用：**不落盘、不进日志**）──
        // 取值见下方各处字面量（`give` / `dowry` / `broker` / `intake`）。
        // ⚠️ **同名多义登记（2026-10-06 批 1b-3）**：其中 `"dowry"` 与**存档键** `AiActionLedger.Dowry`
        //    **同值不同域** —— 界面 ID 改了只影响本文件；存档键改了会让老档读回错位。
        //    ⇒ **刻意不共用常量**（共用会把两个域绑死，将来改一边会静默带动另一边）。
        // 恩典**键**（7 个具体键 ＋ 2 个组前缀）的唯一来源是 `GraceKinds` —— 本文件**不再**自带一份。
        // 已删的三个私有常量：**赦免键的重复定义**（值与 `GraceKinds.Pardon` 相同），以及两个**组前缀**
        // （"reward" 与 "seize"：本非合法 `Kind` 值 ⇒ 已归位为 `GraceKinds.RewardGroup` / `GraceKinds.SeizeGroup`）。
        // ⚠️ **操作教训（2026-10-06）**：本次用"裸标识符"做全局替换清理旧名，**连这段注释自己也被换掉**
        //    （注释里写着旧名 ⇒ 被替换 ⇒ 变成自我指涉的乱码：代码没错、注释坏了）。规矩见《代码规范》§二十八第 5 条。

        // ══ 三个入口（御前会议一级四项之三）═════════════════════════════════
        public static void ShowPardon(Kingdom kingdom) => ShowTargets(kingdom, GraceKinds.Pardon);
        public static void ShowSeize(Kingdom kingdom) => ShowTargets(kingdom, GraceKinds.SeizeGroup);

        // ══ 恩典（皇家私恩）：L2 恒三行 ═══════════════════════════════════
        public static void ShowReward(Kingdom kingdom)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;

            var bride = MatchmakingEngine.RoyalBridesByAge(kingdom.RulingClan).FirstOrDefault();
            bool hasMatch = MatchmakingEngine.Enabled;
            var fiefs = GraceEngine.RulerFiefs(kingdom);
            bool canGive = (kingdom.RulingClan?.Leader != null && kingdom.RulingClan.Leader.Gold >= GraceEngine.RewardGoldMin)
                           || fiefs.Count >= GraceEngine.RewardFiefOwnMin
                           || GraceEngine.RulerItems(kingdom, 1).Count > 0;

            var items = new List<M2ChoiceItem>
            {
                new M2ChoiceItem(IdGive,
                    Localizer.Pick("赏赐", "Give"),
                    Localizer.Pick("赏赐封臣", "Reward a vassal"),
                    canGive, canGive ? null : Localizer.Pick("君库不足、无可授封地、库存也空", "Nothing to give right now"),
                    Localizer.Pick("资金／封地／物品，三样任选。", "Gold / fief / item.")),

                new M2ChoiceItem(IdDowry,
                    Localizer.Pick("嫁女", "Dowry"),
                    Localizer.Pick("皇室女嫁给封臣", "Marry a royal bride to a vassal"),
                    hasMatch && bride != null,
                    hasMatch ? (bride != null ? null : Localizer.Pick("无适龄未婚的皇室女性", "No eligible royal bride")) : Localizer.Pick("赐婚功能关着", "Marriage feature is off"),
                    bride == null
                        ? Localizer.Pick("皇室眼下没有适龄未婚的女性", "No eligible royal bride right now")
                        : (MatchmakingEngine.IsLeaderOfHisClan(bride)
                            ? Localizer.Pick($"当娶（招赘）：{bride.Name}（{bride.Age:F0} 岁）—— 她是族长，男方入皇室。", $"Uxorilocal: {bride.Name} ({bride.Age:F0}) leads her clan - the groom joins her house.")
                            : Localizer.Pick($"当嫁：{bride.Name}（{bride.Age:F0} 岁）—— 先老后小。", $"Marrying off {bride.Name} ({bride.Age:F0}) - eldest first."))),

                new M2ChoiceItem(IdBroker,
                    Localizer.Pick("撮合", "Broker"),
                    Localizer.Pick("为两家封臣做媒", "Match two vassal houses"),
                    hasMatch, hasMatch ? null : Localizer.Pick("赐婚功能关着", "Marriage feature is off"),
                    Localizer.Pick("四步：选 A 家 → 选其人 → 选 B 家 → 选其人 ⇒ 选定即撮合。",
                                   "Four steps: house A, person, house B, person - applies at once.")),

                new M2ChoiceItem(IdRecommend,
                    Localizer.Pick("媒官推荐", "Matchmaker picks"),
                    Localizer.Pick("可批量撮合的现成配对", "Ready pairs, broker several"),
                    hasMatch, hasMatch ? null : Localizer.Pick("赐婚功能关着", "Marriage feature is off"),
                    Localizer.Pick("列出当前可办的具体配对（带门第/民族/关系/年龄/催婚评分），可多选一次撮合；只含封臣，不含你自家。",
                                   "Ready pairs with scores; multi-select to broker at once. Vassals only, not your own house.")),
            };

            // **政体大修 · 批二（2026-10-04）**：**专制专属**第四行 —— **皇室吸纳**
            //   （一级「御前会议」恒四项**不动**，这里只是「恩典」多一行；非专制不出现）。
            if (MatchmakingEngine.IntakeEnabled(kingdom))
            {
                var st = RoundtableEngine.GetOrCreateState(kingdom);
                int cdLeft = MatchmakingEngine.IntakeCooldownLeft(kingdom, st);
                bool anyTarget = kingdom.Clans != null && kingdom.Clans.Any(c =>
                    c != null && c != kingdom.RulingClan &&
                    (MatchmakingEngine.CanIntake(kingdom, c, MatchmakingEngine.IntakeDirection.AbsorbMale, out _)
                     || MatchmakingEngine.CanIntake(kingdom, c, MatchmakingEngine.IntakeDirection.AbsorbFemale, out _)));
                bool canIntake = cdLeft == 0 && anyTarget;
                items.Add(new M2ChoiceItem(IdIntake,
                    Localizer.Pick("吸纳", "Intake"),
                    Localizer.Pick("收封臣家的人进皇室", "Bring a vassal's kin into the royal house"),
                    canIntake,
                    canIntake ? null
                              : cdLeft > 0
                                  ? Localizer.Pick($"一年一次：冷却还剩 {cdLeft} 天", $"Once a year: {cdLeft} days left")
                                  : Localizer.Pick("眼下无人可纳（门第 ≥2／关系 ≥0／双方都有人可婚）", "No eligible house right now"),
                    Localizer.Pick($"三步：选方向（入赘／外娶）→ 选家 → 选人 ⇒ 选定即办；被婉拒则关系 −{MatchmakingEngine.IntakeRefusalRelationPenalty}、他家不忠 +{MatchmakingEngine.IntakeRefusalDisloyaltyGain:F0}。",
                                   $"Three steps: direction, house, person; a refusal costs -{MatchmakingEngine.IntakeRefusalRelationPenalty} and +{MatchmakingEngine.IntakeRefusalDisloyaltyGain:F0} disloyalty.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 恩典 · 皇家私恩", "Royal Grace - private favour"),
                HeadLine = Localizer.Pick("赐与婚，都是君主的私事，不必过会。",
                                          "Gifts and marriage belong to the ruler alone."),
                FootNote = Localizer.Pick("各项各走三步；ESC ＝ 不办。", "Each takes three steps; ESC = do nothing."),
                Items = items,
                PrimaryLabel = Localizer.Pick("进入", "Continue"),
                LogTag = "[恩典]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == IdGive) ShowTargets(kingdom, GraceKinds.RewardGroup);
                    else if (ids[0] == IdDowry) ShowDowryBride(kingdom);
                    else if (ids[0] == IdBroker) ShowBrokerClanA(kingdom);
                    else if (ids[0] == IdRecommend) ShowBrokerRecommendations(kingdom);
                    else if (ids[0] == IdIntake) ShowIntakeDirection(kingdom);
                },
                OnCancel = () => { },
            });
        }

        // ══ L2：选对象（赦免／赏赐／褫夺共用）═══════════════════════════════
        // ══ 御前会议 · 恩典 · 吸纳（**专制专属** · 2026-10-04 政体大修批二）：三步向导 ══════════════
        // 口径见 `MatchmakingEngine.Intake`（数值与判据**只有一份**，本处只做界面与转交）。

        /// <summary>**吸纳 ①：选方向** —— 入赘（他家男丁进皇室）／外娶（他家女子进皇室），同一通道两个方向。</summary>
        private static void ShowIntakeDirection(Kingdom kingdom)
        {
            if (!MatchmakingEngine.IntakeEnabled(kingdom)) return;
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            int cdLeft = MatchmakingEngine.IntakeCooldownLeft(kingdom, state);

            var items = new List<M2ChoiceItem>();
            foreach (var dir in new[] { MatchmakingEngine.IntakeDirection.AbsorbMale, MatchmakingEngine.IntakeDirection.AbsorbFemale })
            {
                int n = kingdom.Clans?.Count(c => c != null && c != kingdom.RulingClan
                                                  && MatchmakingEngine.CanIntake(kingdom, c, dir, out _)) ?? 0;
                bool ok = n > 0 && cdLeft == 0;
                bool male = dir == MatchmakingEngine.IntakeDirection.AbsorbMale;
                items.Add(new M2ChoiceItem(
                    male ? "d:m" : "d:f",
                    male ? Localizer.Pick("入赘", "Absorb a man") : Localizer.Pick("外娶", "Absorb a woman"),
                    male ? Localizer.Pick($"他家男丁进皇室（娶皇室女）｜可选 {n} 家", $"Their man joins the royal house | {n} houses")
                         : Localizer.Pick($"他家女子进皇室（嫁皇室男）｜可选 {n} 家", $"Their woman joins the royal house | {n} houses"),
                    ok,
                    ok ? null
                       : cdLeft > 0 ? Localizer.Pick($"一年一次：冷却还剩 {cdLeft} 天", $"Once a year: {cdLeft} days left")
                                    : Localizer.Pick("眼下无人可纳（门第 ≥2／关系 ≥0／双方都有人可婚）", "No eligible house right now"),
                    Localizer.Pick("先定方向，再选家、选人。", "Direction, then house, then person.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 恩典吸纳 · 选方向", "Intake - step 1: direction"),
                HeadLine = Localizer.Pick(
                    $"成事：他家关系 +{MatchmakingEngine.IntakeRelationGain}、君恩 +{MatchmakingEngine.IntakeRoyalFavor:F0}（高于嫁女）；被婉拒：关系 −{MatchmakingEngine.IntakeRefusalRelationPenalty}、他家不忠 +{MatchmakingEngine.IntakeRefusalDisloyaltyGain:F0}。",
                    "Accept: relation +30, favour +3. Refusal: relation -30, disloyalty +2."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[吸纳]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    if (ids[0] == "d:m") ShowIntakeClan(kingdom, MatchmakingEngine.IntakeDirection.AbsorbMale);
                    else if (ids[0] == "d:f") ShowIntakeClan(kingdom, MatchmakingEngine.IntakeDirection.AbsorbFemale);
                },
                OnCancel = () => { },
            });
        }

        /// <summary>**吸纳 ②：选家**（不合闸的行置灰并写明原因）。</summary>
        private static void ShowIntakeClan(Kingdom kingdom, MatchmakingEngine.IntakeDirection dir)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var royal = MatchmakingEngine.RoyalForIntake(kingdom, dir);
            var items = new List<M2ChoiceItem>();

            foreach (var clan in kingdom.Clans.Where(c => c != null && c != kingdom.RulingClan && !RoundtableEngine.IsMercenaryClan(c)))
            {
                bool ok = MatchmakingEngine.CanIntake(kingdom, clan, dir, out string reason);
                int favor = GraceEngine.RoyalFavorOf(state, clan);
                int rel = kingdom.RulingClan.GetRelationWithClan(clan);
                items.Add(new M2ChoiceItem(
                    "c:" + clan.StringId,
                    clan.Name.ToString(),
                    Localizer.Pick($"门第 {clan.Tier}｜关系 {rel}｜君恩 {favor}", $"Tier {clan.Tier} | relation {rel} | favour {favor}"),
                    ok, ok ? null : reason,
                    Localizer.Pick("选中它再选人。", "Then pick the person.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典吸纳 · 选家（{MatchmakingEngine.IntakeDirectionName(dir)}）",
                                       $"Intake - step 2: house ({MatchmakingEngine.IntakeDirectionName(dir)})"),
                HeadLine = Localizer.Pick(
                    $"皇室这一侧：{(royal == null ? "无人可婚" : royal.Name.ToString())}｜门第 ≥{MatchmakingEngine.IntakeMinTier}、关系 ≥{MatchmakingEngine.IntakeMinRelation} 才可选。",
                    $"Royal side: {(royal == null ? "none" : royal.Name.ToString())}"),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[吸纳]",
                OnConfirm = ids =>
                {
                    if (ids != null && ids.Count > 0 && ids[0].StartsWith("c:"))
                        ShowIntakePerson(kingdom, dir, ids[0].Substring(2));
                },
                OnCancel = () => { },
            });
        }

        /// <summary>**吸纳 ③：选人**（写明意愿：&lt;0 会婉拒 —— 关系 −30、他家不忠 +2；选定即办）。</summary>
        private static void ShowIntakePerson(Kingdom kingdom, MatchmakingEngine.IntakeDirection dir, string clanId)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var clan = FindClan(kingdom, clanId);
            var royal = MatchmakingEngine.RoyalForIntake(kingdom, dir);
            if (clan == null || royal == null) return;

            var items = new List<M2ChoiceItem>();
            foreach (var person in MatchmakingEngine.IntakeCandidates(clan, dir))
            {
                bool willing = MatchmakingEngine.WouldAccept(kingdom, clan, royal, person, out int will);

                // **2026-10-25**：与嫁女同规 —— 原版硬条件（在军团中／战斗中／已订婚…）先置灰。
                // 吸纳是"把人迁进皇室"，皇室那一侧与对方那一侧都要过同一把尺。
                string block = MatchmakingEngine.MarriageBlockReasonKey(person)
                               ?? MatchmakingEngine.MarriageBlockReasonKey(royal);

                items.Add(new M2ChoiceItem(
                    "i:" + person.StringId,
                    Localizer.Pick($"{person.Name}（{person.Age:F0} 岁）", $"{person.Name} ({person.Age:F0})"),
                    Localizer.Pick($"意愿 {will}", $"Willingness {will}"),
                    block == null, MarriageBlockText(block),
                    willing
                        ? Localizer.Pick($"入皇室，与 {royal.Name} 成婚｜选定即办", $"Joins the royal house, marries {royal.Name}")
                        : Localizer.Pick($"意愿 {will} < 0 ⇒ **会婉拒**：关系 −{MatchmakingEngine.IntakeRefusalRelationPenalty}、他家不忠 +{MatchmakingEngine.IntakeRefusalDisloyaltyGain:F0}",
                                         $"Willingness {will} < 0 - would decline: relation -{MatchmakingEngine.IntakeRefusalRelationPenalty}, disloyalty +{MatchmakingEngine.IntakeRefusalDisloyaltyGain:F0}")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典吸纳 · 选 {clan.Name} 的人", $"Intake - step 3: a person of {clan.Name}"),
                HeadLine = Localizer.Pick($"选定即办：{royal.Name} 与所选之人成婚，对方入皇室。", $"Picking applies it at once."),
                Items = items,
                PrimaryLabel = Localizer.Pick("吸纳", "Intake"),
                LogTag = "[吸纳]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0 || !ids[0].StartsWith("i:")) return;
                    var person = clan.Heroes?.FirstOrDefault(h => h != null && h.StringId == ids[0].Substring(2));
                    if (person == null) return;

                    if (!MatchmakingEngine.WouldAccept(kingdom, clan, royal, person, out int will))
                    {
                        MatchmakingEngine.NoteRefusal(kingdom, state, clan, $"意愿 {will} < 0 ⇒ {clan.Name}");
                        GraceEngine.Announce(Localizer.Pick(
                            $"[吸纳] {clan.Name} 婉拒（意愿 {will} < 0）：关系 −{MatchmakingEngine.IntakeRefusalRelationPenalty}、不忠 +{MatchmakingEngine.IntakeRefusalDisloyaltyGain:F0}",
                            $"[Intake] {clan.Name} declined"));
                        return;
                    }

                    if (MatchmakingEngine.ApplyIntake(kingdom, state, clan, royal, person))
                        GraceEngine.Announce(Localizer.Pick(
                            $"[吸纳] {clan.Name} 的 {person.Name} 入皇室（{MatchmakingEngine.IntakeDirectionName(dir)}，与 {royal.Name} 成婚）｜关系 +{MatchmakingEngine.IntakeRelationGain}、君恩 +{MatchmakingEngine.IntakeRoyalFavor:F0}",
                            $"[Intake] {person.Name} of {clan.Name} joined the royal house"));
                },
                OnCancel = () => { },
            });
        }

        private static void ShowTargets(Kingdom kingdom, string kind)
        {
            if (kingdom == null || !GraceEngine.Enabled) return;
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var items = new List<M2ChoiceItem>();

            foreach (var clan in kingdom.Clans.Where(c => c != null && c != kingdom.RulingClan && c.Leader != null && !RoundtableEngine.IsMercenaryClan(c)))
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                int favor = GraceEngine.RoyalFavorOf(state, clan);
                string title, hint, why = null;
                bool ok;

                if (kind == GraceKinds.Pardon)
                {
                    title = Localizer.Pick($"御前会议 · 赦免 · {clan.Name}", $"Pardon - {clan.Name}");
                    hint = Localizer.Pick($"不忠 {dis:F1}｜君恩 {favor}", $"Disloyalty {dis:F1} | favour {favor}");
                    ok = GraceEngine.CanPardon(kingdom, state, clan, out why);
                    if (ok) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.Pardon); if (cd != null) { ok = false; why = cd; } }
                }
                else if (kind == GraceKinds.RewardGroup)
                {
                    title = Localizer.Pick($"御前会议 · 恩典 · {clan.Name}", $"Reward - {clan.Name}");
                    hint = Localizer.Pick($"关系 {kingdom.RulingClan.Leader?.GetRelation(clan.Leader) ?? 0}｜君恩 {favor}",
                                          $"Relation {kingdom.RulingClan.Leader?.GetRelation(clan.Leader) ?? 0} | favour {favor}");
                    ok = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out why);
                    if (ok) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.RewardGold); if (cd != null) { ok = false; why = cd; } }
                }
                else
                {
                    int fiefs = clan.Fiefs != null ? clan.Fiefs.Count : 0;
                    title = Localizer.Pick($"御前会议 · 褫夺 · {clan.Name}", $"Seize - {clan.Name}");
                    // **用户口径（2026-10-03）**：只要三个数 —— 家族资金、家族封地、家族装备。
                    hint = Localizer.Pick($"资金 {clan.Leader.Gold}｜封地 {fiefs}｜装备 {GraceEngine.WornGearCount(clan)}",
                                          $"Gold {clan.Leader.Gold} | fiefs {fiefs} | gear {GraceEngine.WornGearCount(clan)}");
                    bool okFine = GraceEngine.CanSeizeFine(kingdom, state, clan, out why, out _);
                    bool okFief = GraceEngine.CanSeizeFief(kingdom, state, clan, out _, out _);
                    bool okGear = GraceEngine.CanSeizeGear(kingdom, state, clan, out _, out _);
                    ok = okFine || okFief || okGear;
                    why = ok ? null : why;
                }

                items.Add(new M2ChoiceItem("t:" + clan.StringId, title, hint, ok, why,
                    Localizer.Pick("选中后再选方式，选中即执行。", "Pick a house, then the way.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == GraceKinds.Pardon ? Localizer.Pick("御前会议 · 赦免 · 选对象", "Pardon - pick a house")
                      : kind == GraceKinds.RewardGroup ? Localizer.Pick("御前会议 · 恩典 · 选对象", "Reward - pick a house")
                                           : Localizer.Pick("御前会议 · 褫夺 · 选对象", "Seize - pick a house"),
                HeadLine = Localizer.Pick("选一家。", "Pick one house."),
                FootNote = Localizer.Pick("灰行写明原因（含频控）；ESC ＝ 退出。", "Greyed rows explain why; ESC = leave."),
                Items = items,
                PrimaryLabel = Localizer.Pick("选方式", "Choose the way"),
                LogTag = kind == GraceKinds.Pardon ? "[赦免]" : kind == GraceKinds.RewardGroup ? "[恩典]" : "[褫夺]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0 && ids[0].Length > 2) ShowWays(kingdom, kind, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        // ══ L3：选方式（选中即执行）═══════════════════════════════════════
        private static void ShowWays(Kingdom kingdom, string kind, string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return;
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var clan = FindClan(kingdom, clanId);
            if (clan == null) return;

            var items = new List<M2ChoiceItem>();

            if (kind == GraceKinds.Pardon)
            {
                float dis = GraceEngine.DisloyaltyOf(state, clan);
                bool ok = GraceEngine.CanPardon(kingdom, state, clan, out var why);
                if (ok) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.Pardon); if (cd != null) { ok = false; why = cd; } }
                items.Add(new M2ChoiceItem("go",
                    Localizer.Pick("就这样办", "Do it"),
                    Localizer.Pick($"影响力 {GraceEngine.PardonInfluenceCost} ＋ {GraceEngine.PardonGoldCost(dis)} 金｜不忠 {dis:F1} → 0",
                                   $"{GraceEngine.PardonInfluenceCost} influence + {GraceEngine.PardonGoldCost(dis)} gold | disloyalty {dis:F1} -> 0"),
                    ok, why,
                    Localizer.Pick("赦：不忠清零、关系 +10、君恩 +1。", "Pardon: clears disloyalty, relation +10, favour +1.")));
            }
            else if (kind == GraceKinds.RewardGroup)
            {
                bool okGold = GraceEngine.CanRewardGold(kingdom, clan, GraceEngine.RewardGoldMin, out var whyGold);
                if (okGold) { var cd = GraceEngine.CooldownReason(state, clan, GraceKinds.RewardGold); if (cd != null) { okGold = false; whyGold = cd; } }
                items.Add(new M2ChoiceItem("gold",
                    Localizer.Pick("资金", "Gold"),
                    Localizer.Pick($"自定额度 {GraceEngine.RewardGoldMin}~{GraceEngine.RewardGoldMax}", $"Pick an amount {GraceEngine.RewardGoldMin}-{GraceEngine.RewardGoldMax}"),
                    okGold, whyGold,
                    Localizer.Pick("数字键盘定额度，确认即执行（每周 ≤1 次）。", "Number pad; applies on confirm.")));

                bool okFief = GraceEngine.CanRewardFief(kingdom, clan, out var whyFief, out var fief);
                items.Add(new M2ChoiceItem("fief",
                    Localizer.Pick("封地", "Fief"),
                    okFief ? Localizer.Pick($"授「{fief.Name}」", $"Grant {fief.Name}") : Localizer.Pick("（不可）", "(not available)"),
                    okFief, whyFief,
                    Localizer.Pick("一座王室领直授：关系 +20、君恩 +2。", "One crown holding: relation +20, favour +2.")));

                var stock = GraceEngine.RulerItems(kingdom, 1);
                string whyItem = null;
                bool okItem = stock.Count > 0 && GraceEngine.CanRewardItem(kingdom, clan, stock[0], out whyItem);
                items.Add(new M2ChoiceItem("item",
                    Localizer.Pick("物品", "Item"),
                    stock.Count > 0
                        ? Localizer.Pick($"库存最高价：「{stock[0].Name}」（基价 {stock[0].Value}）",
                                         $"Top item: {stock[0].Name} (base {stock[0].Value})")
                        : Localizer.Pick("库存为空", "Stock empty"),
                    okItem,
                    okItem ? null : (string.IsNullOrEmpty(whyItem) ? Localizer.Pick("君主库存不可用", "Ruler inventory unavailable") : whyItem),
                    Localizer.Pick("按基价选件，选中即送。", "Pick an item; it is sent at once.")));
            }
            else
            {
                bool okFine = GraceEngine.CanSeizeFine(kingdom, state, clan, out var whyFine, out int amount);
                items.Add(new M2ChoiceItem("go:fine",
                    Localizer.Pick("罚金", "Fine"),
                    okFine ? Localizer.Pick($"收 {amount}（金库 {GraceEngine.FineRatePercent}%）", $"Take {amount}") : Localizer.Pick("（不可）", "(not available)"),
                    okFine, whyFine,
                    Localizer.Pick($"关系 -{GraceEngine.FineRelationPenalty}、不忠 +{GraceEngine.FineDisloyaltyGain:F1}、君恩 -{GraceEngine.FineRoyalFavorMagnitude}",
                                   $"Relation -{GraceEngine.FineRelationPenalty}, disloyalty +{GraceEngine.FineDisloyaltyGain:F1}")));

                bool okFief = GraceEngine.CanSeizeFief(kingdom, state, clan, out var whyFief, out var fief);
                items.Add(new M2ChoiceItem("go:fief",
                    Localizer.Pick("封地", "Fief"),
                    okFief ? Localizer.Pick($"收回「{fief.Name}」", $"Take {fief.Name}") : Localizer.Pick("（不可）", "(not available)"),
                    okFief, whyFief,
                    Localizer.Pick($"最值钱一座归王室：关系 -{GraceEngine.SeizeRelationPenalty}、不忠 +{GraceEngine.SeizeDisloyaltyGain:F1}、君恩 -{GraceEngine.SeizeRoyalFavorMagnitude}",
                                   $"Their richest fief: relation -{GraceEngine.SeizeRelationPenalty}, disloyalty +{GraceEngine.SeizeDisloyaltyGain:F1}")));

                bool okGear = GraceEngine.CanSeizeGear(kingdom, state, clan, out var whyGear, out var gear);
                items.Add(new M2ChoiceItem("go:gear",
                    Localizer.Pick("装备", "Gear"),
                    okGear ? Localizer.Pick($"缴「{gear.Name}」（基价 {gear.Value}）", $"Take {gear.Name}") : Localizer.Pick("（不可）", "(not available)"),
                    okGear, whyGear,
                    Localizer.Pick($"最贵一件入君库：关系 -{GraceEngine.GearRelationPenalty}、不忠 +{GraceEngine.GearDisloyaltyGain:F1}、君恩 -{GraceEngine.GearRoyalFavorMagnitude}",
                                   $"Their priciest item: relation -{GraceEngine.GearRelationPenalty}, disloyalty +{GraceEngine.GearDisloyaltyGain:F1}")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = kind == GraceKinds.Pardon ? Localizer.Pick("御前会议 · 赦免 · 选方式", "Pardon - the way")
                      : kind == GraceKinds.RewardGroup ? Localizer.Pick("御前会议 · 恩典 · 选方式", "Reward - the way")
                                           : Localizer.Pick("御前会议 · 褫夺 · 选方式", "Seize - the way"),
                HeadLine = Localizer.Pick("选一种方式，选中即执行。", "Pick the way; it applies at once."),
                FootNote = Localizer.Pick("ESC ＝ 退出（不执行）。", "ESC = leave without applying."),
                Items = items,
                PrimaryLabel = Localizer.Pick("就这样办", "Do it"),
                LogTag = kind == GraceKinds.Pardon ? "[赦免]" : kind == GraceKinds.RewardGroup ? "[恩典]" : "[褫夺]",
                OnConfirm = ids => ApplyWay(kingdom, state, kind, clan, ids),
                OnCancel = () => { },
            });
        }

        // ══ 资金的"自定额度"（数字输入，同屏提交）════════════════════════════
        private static void ShowGoldInput(Kingdom kingdom, KingdomState state, Clan clan)
        {
            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典 · 资金给 {clan.Name}", $"Reward - gold to {clan.Name}"),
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
                    Localizer.Pick($"基价 {it.Value} ⇒ 关系 +{gain}", $"Base {it.Value} -> relation +{gain}"),
                    ok, why,
                    Localizer.Pick($"选中即送：物品移出君主库存 ⇒ {clan.Name} 族长。", $"Picking sends it to {clan.Name}'s leader.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典 · 选件给 {clan.Name}", $"Reward - pick an item for {clan.Name}"),
                HeadLine = Localizer.Pick("按基价降序列出君主库存（最多 12 件）。", "Ruler stock by base value (up to 12)."),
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

            if (kind == GraceKinds.Pardon)
            {
                if (id != "go" || !GraceEngine.Pardon(kingdom, state, clan)) return;
                GraceEngine.NoteExecuted(state, clan, GraceKinds.Pardon, 0);
                GraceEngine.Announce(Localizer.Pick($"[恩典] 赦免 {clan.Name}（不忠清零、关系 +{GraceEngine.PardonRelationGain}）",
                                                    $"[Grace] pardoned {clan.Name}"));
                return;
            }

            if (kind == GraceKinds.RewardGroup)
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

        // ══ 嫁女：三步向导（① 选皇室女 → ② 选 B 家 → ③ 选 B 家男丁 ⇒ **选定即嫁**）══════════
        // **2026-10-03 用户口径**："嫁女的逻辑也复用撮合的逻辑，先选 A，后选 B"；
        // 并且**方向是皇室女加入对方家**（方向由 `MatchmakingEngine.Marry` 按性别归位 ⇒ 不依赖调用方传参顺序）。

        /// <summary>**嫁女 ①：选 A —— 皇室女**（按年龄降序 ⇒ 先老后小）。</summary>
        private static void ShowDowryBride(Kingdom kingdom)
        {
            var items = new List<M2ChoiceItem>();
            foreach (var h in MatchmakingEngine.RoyalBridesByAge(kingdom.RulingClan))
            {
                // **2026-10-25**：把原版硬条件（在军团中／战斗中／已订婚…）在**选人这一步**就说清；
                // 旧版全部可点，选完才被原生拒绝 ⇒ 玩家只看到"没成功"。
                string block = MatchmakingEngine.MarriageBlockReasonKey(h);
                items.Add(new M2ChoiceItem("ab:" + h.StringId,
                    Localizer.Pick($"{h.Name}（{h.Age:F0} 岁）", $"{h.Name} ({h.Age:F0})"),
                    Localizer.Pick("皇室女", "royal bride"),
                    block == null, MarriageBlockText(block),
                    Localizer.Pick(
                        (h.IsWanderer ? "（流浪者：入户后会转为家族成员）" : "")
                        + (MatchmakingEngine.IsLeaderOfHisClan(h) ? "（族长：不外嫁，男方入她家）" : "")
                        + "先老后小：最年长的排在最前。",
                        (h.IsWanderer ? "(wanderer: becomes a clan member after the wedding) " : "")
                        + (MatchmakingEngine.IsLeaderOfHisClan(h) ? "(clan leader: the groom joins her house) " : "")
                        + "Eldest first.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 恩典嫁女 · 选皇室女", "Dowry - step 1: the bride"),
                HeadLine = Localizer.Pick("第一步：选一位皇室女（A）。", "Step 1: pick a royal bride (A)."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0 && ids[0].Length > 3) ShowDowryClan(kingdom, ids[0].Substring(3)); },
                OnCancel = () => { },
            });
        }

        /// <summary>**嫁女 ②：选 B 家**（排除统治家族；右列＝两家关系与可婚男丁数）。</summary>
        private static void ShowDowryClan(Kingdom kingdom, string brideId)
        {
            var bride = kingdom.RulingClan?.Heroes?.FirstOrDefault(h => h != null && h.StringId == brideId);
            if (bride == null) return;

            var items = new List<M2ChoiceItem>();
            foreach (var clan in kingdom.Clans.Where(c => c != null && c != kingdom.RulingClan && c.Leader != null && !RoundtableEngine.IsMercenaryClan(c)))
            {
                int n = clan.Heroes == null ? 0
                    : clan.Heroes.Count(h => h != null && !h.IsFemale && MatchmakingEngine.StillEligible(h)
                                             && MatchmakingEngine.MarriageBlockReasonKey(h) == null);
                string why = null;   // ⚠️ 先声明：短路时不进 out（用 `out var` 会 CS0165）
                bool ok = n > 0 && MatchmakingEngine.CanDowry(kingdom, clan, out why);
                items.Add(new M2ChoiceItem("b:" + clan.StringId,
                    Localizer.Pick(clan.Name.ToString(), clan.Name.ToString()),
                    Localizer.Pick($"两家关系 {kingdom.RulingClan.GetRelationWithClan(clan)}｜可婚 {n} 人",
                                   $"Relation {kingdom.RulingClan.GetRelationWithClan(clan)} | {n} eligible"),
                    ok, ok ? null : why,
                    Localizer.Pick($"当嫁：{bride.Name}（{bride.Age:F0} 岁）", $"Marrying off {bride.Name} ({bride.Age:F0})")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 恩典嫁女 · 选乙家", "Dowry - step 2: house B"),
                HeadLine = Localizer.Pick($"第二步：给 {bride.Name} 选亲家（B 家）。", $"Step 2: pick house B for {bride.Name}."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0 && ids[0].Length > 2) ShowDowryGroom(kingdom, brideId, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        /// <summary>**嫁女 ③：选 B 家男丁 ⇒ 选定即嫁**（意愿不过的行置灰并写明"会婉拒、关系 −2"）。</summary>
        private static void ShowDowryGroom(Kingdom kingdom, string brideId, string clanId)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var bride = kingdom.RulingClan?.Heroes?.FirstOrDefault(h => h != null && h.StringId == brideId);
            var clan = FindClan(kingdom, clanId);
            if (bride == null || clan == null || clan.Heroes == null) return;

            var items = new List<M2ChoiceItem>();
            foreach (var groom in clan.Heroes.Where(h => h != null && !h.IsFemale && MatchmakingEngine.StillEligible(h)))
            {
                int will = MatchWillingness.Score(kingdom.RulingClan.Leader.GetRelation(clan.Leader),
                    bride.Age, groom.Age, kingdom.RulingClan.Tier, clan.Tier, 0);
                bool willOk = MatchWillingness.IsWilling(will);
                // **2026-10-24**：族长参与规则（男族长外娶／女族长招赘／双方都是族长不办）——
                // 置灰判据与 `Marry` 同源，避免"选了却点了没反应"。
                bool pairOk = MatchmakingEngine.CanPairByLeaderRule(bride, groom);
                // **2026-10-25**：第三步同样按原版硬条件置灰（与 `Marry` 的预筛同源）——
                // 典型拦路者＝"在军团中"：不解散军团，原生 `MarriageAction` 一定静默拒绝。
                string brideBlock = MatchmakingEngine.MarriageBlockReasonKey(bride);
                string groomBlock = MatchmakingEngine.MarriageBlockReasonKey(groom);
                bool ok = willOk && pairOk && brideBlock == null && groomBlock == null;
                string why = brideBlock != null
                    ? Localizer.Pick($"新娘：{MarriageBlockText(brideBlock)}", $"Bride: {MarriageBlockText(brideBlock)}")
                    : groomBlock != null
                        ? MarriageBlockText(groomBlock)
                        : !pairOk
                            ? Localizer.Pick("双方都是族长 ⇒ 无人可迁，不能配", "Both lead clans - nobody can move")
                            : (willOk ? null : Localizer.Pick($"意愿 {will} < 0 ⇒ 会婉拒（关系 -{MatchWillingness.RefusalRelationPenalty}）",
                                                               $"Willingness {will} < 0 - would decline"));
                string dir = MatchmakingEngine.IsLeaderOfHisClan(groom)
                    ? Localizer.Pick($"{groom.Name} 是族长 · 外娶：{bride.Name} 入 {clan.Name}",
                                     $"{groom.Name} leads his clan - {bride.Name} joins {clan.Name}")
                    : (MatchmakingEngine.IsLeaderOfHisClan(bride)
                        ? Localizer.Pick($"{bride.Name} 是族长 · 招赘：{groom.Name} 入 {kingdom.RulingClan.Name}",
                                         $"{bride.Name} leads her clan - {groom.Name} joins {kingdom.RulingClan.Name}")
                        : Localizer.Pick($"{bride.Name} 嫁入 {clan.Name}｜选定即嫁", $"{bride.Name} into {clan.Name} | picking applies it"));
                items.Add(new M2ChoiceItem("bg:" + groom.StringId,
                    Localizer.Pick($"{groom.Name}（{groom.Age:F0} 岁）", $"{groom.Name} ({groom.Age:F0})"),
                    Localizer.Pick($"意愿 {will}", $"Willingness {will}"),
                    ok, why, dir));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典嫁女 · 选 {clan.Name} 的人", $"Dowry - step 3: a person of {clan.Name}"),
                HeadLine = Localizer.Pick($"第三步：给 {bride.Name} 选配偶，选定即嫁。", $"Step 3: pick the partner for {bride.Name}."),
                Items = items,
                PrimaryLabel = Localizer.Pick("嫁女", "Dowry"),
                LogTag = "[赐婚]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0 || !ids[0].StartsWith("bg:")) return;
                    var groom = clan.Heroes.FirstOrDefault(h => h != null && h.StringId == ids[0].Substring(3));
                    if (groom == null) return;
                    if (MatchmakingEngine.DowryWithHeroes(kingdom, state, clan, bride, groom))
                        GraceEngine.Announce(Localizer.Pick($"[赐婚] {kingdom.RulingClan.Name} 的 {bride.Name} 嫁入 {clan.Name}（关系 +{MatchmakingEngine.DowryRelationGain}、君恩 +{MatchmakingEngine.DowryRoyalFavor:F0}）",
                                                            $"[Marriage] {bride.Name} married into {clan.Name}"));
                },
                OnCancel = () => { },
            });
        }

        /// <summary>
        /// **媒官推荐（批量）**（**2026-11-01 用户口径**）：列出当前可办的具体配对（带评分），
        /// 多选一次撮合；只含封臣，不含玩家自家（自家仍走嫁女/求配确认）。
        ///
        /// 与四步向导的分工：本屏是"默认路径"（一次看全部候选、批量办）；四步向导保留给"我就要指定某一对"。
        /// 40 岁以上、>15 岁年龄差不进推荐（自动门槛）；手动仍可指定，见四步向导的警告。
        /// </summary>
        private static void ShowBrokerRecommendations(Kingdom kingdom)
        {
            var pairs = MatchmakingEngine.BuildRecommendedPairs(kingdom, 8);
            if (pairs.Count == 0)
            {
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    "当前没有可办的配对（年龄/意愿/军团/关系/族长规则至少一项不过）。",
                    "No ready pair right now (age, willingness, army, relation, or leader rule blocks all)."));
                return;
            }

            var items = new List<M2ChoiceItem>();
            foreach (var p in pairs)
            {
                string title = Localizer.Pick(
                    $"{p.HA.Name}（{p.HA.Age:F0} 岁） × {p.HB.Name}（{p.HB.Age:F0} 岁）",
                    $"{p.HA.Name} ({p.HA.Age:F0}) x {p.HB.Name} ({p.HB.Age:F0})");
                string hint = Localizer.Pick($"{p.A.Name} × {p.B.Name}", $"{p.A.Name} x {p.B.Name}");
                string cultureText = p.CultureScore.ToString("+#;-#;0");
                string detail = Localizer.Pick(
                    $"门第 {p.DoorScore}｜民族 {cultureText}｜关系 {p.RelationScore}（{p.Relation}）"
                    + $"｜年龄 {p.AgeScore}｜催婚 {p.UrgeScore}｜总分 {p.TotalScore}",
                    $"Door {p.DoorScore} | culture {cultureText} | relation {p.RelationScore} ({p.Relation})"
                    + $" | age {p.AgeScore} | urge {p.UrgeScore} | total {p.TotalScore}");
                items.Add(new M2ChoiceItem(p.PairId, title, hint, true, null, detail));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 媒官推荐", "Matchmaker picks"),
                HeadLine = Localizer.Pick(
                    "勾选要办的配对，一次撮合；只含封臣，不含你自家。40 岁以上与 >15 岁年龄差不进本表。",
                    "Tick the pairs to broker at once; vassals only, not your own house. Women 40+ and age gaps >15 are excluded."),
                Items = items,
                MultiSelect = true,
                PrimaryLabel = Localizer.Pick("撮合所选", "Broker selected"),
                LogTag = "[赐婚]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0) return;
                    var state = RoundtableEngine.GetOrCreateState(kingdom);
                    int ok = 0;
                    foreach (var id in ids)
                    {
                        var p = pairs.FirstOrDefault(x => x.PairId == id);
                        if (p == null) continue;
                        if (MatchmakingEngine.BrokerWithHeroes(kingdom, state, p.A, p.HA, p.B, p.HB)) ok++;
                    }

                    if (ok <= 0)
                    {
                        RoundtableDiagnostics.Notify(Localizer.Pick(
                            "所选配对已失效（人已婚/入军团/意愿变了），本次未成。",
                            "The selected pairs are no longer valid (married, in an army, or willingness changed)."));
                        return;
                    }

                    GraceEngine.Announce(Localizer.Pick(
                        $"[赐婚] 媒官一次撮合 {ok} 桩（每桩两家关系 +{MatchmakingEngine.BrokerRelationGain}、君恩 +{MatchmakingEngine.BrokerRoyalFavor:F0}）",
                        $"[Marriage] The matchmaker brokered {ok} pair(s) at once (+{MatchmakingEngine.BrokerRelationGain} relation, +{MatchmakingEngine.BrokerRoyalFavor:F0} favour each)."));
                },
                OnCancel = () => { },
            });
        }

        // ══ 撮合 · 四步向导（选 A 家 → A 人 → B 家 → B 人 ⇒ 选定即撮合）════════
        private static void ShowBrokerClanA(Kingdom kingdom)
        {
            var items = new List<M2ChoiceItem>();
            foreach (var clan in kingdom.Clans.Where(c => c != null && c != kingdom.RulingClan && c.Leader != null && !RoundtableEngine.IsMercenaryClan(c)))
            {
                int n = EligibleMembers(clan).Count;
                items.Add(new M2ChoiceItem("a:" + clan.StringId,
                    Localizer.Pick(clan.Name.ToString(), clan.Name.ToString()),
                    Localizer.Pick($"可婚 {n} 人", $"{n} eligible"),
                    n > 0, n > 0 ? null : Localizer.Pick("他家没有可婚成员", "No eligible member"),
                    Localizer.Pick("先定 A 家，再定其人。", "Pick house A, then the person.")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 恩典撮合 · 选甲家", "Broker - step 1: house A"),
                HeadLine = Localizer.Pick("第一步：选 A 家。", "Step 1: pick house A."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0 && ids[0].Length > 2) ShowBrokerHeroA(kingdom, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        private static void ShowBrokerHeroA(Kingdom kingdom, string aId)
        {
            var a = FindClan(kingdom, aId);
            if (a == null) return;

            var items = new List<M2ChoiceItem>();
            foreach (var h in EligibleMembers(a))
            {
                bool isLeader = MatchmakingEngine.IsLeaderOfHisClan(h);
                items.Add(new M2ChoiceItem("ah:" + h.StringId,
                    Localizer.Pick($"{h.Name}（{h.Age:F0} 岁）", $"{h.Name} ({h.Age:F0})"),
                    Localizer.Pick((h.IsFemale ? "女" : "男") + (isLeader ? " · 族长" : ""),
                                   (h.IsFemale ? "female" : "male") + (isLeader ? " · leader" : "")),
                    true, null,
                    Localizer.Pick($"A 家：{a.Name}" + (isLeader ? (h.IsFemale ? "（招赘：男方入她家）" : "（外娶：女方入他家）") : ""),
                                   $"House A: {a.Name}" + (isLeader ? (h.IsFemale ? " (uxorilocal)" : " (bride joins him)") : ""))));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典撮合 · 选 {a.Name} 的人", $"Broker - step 2: a person of {a.Name}"),
                HeadLine = Localizer.Pick($"第二步：选 {a.Name} 的可婚成员。", $"Step 2: pick a person from {a.Name}."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0 && ids[0].Length > 3) ShowBrokerClanB(kingdom, aId, ids[0].Substring(3)); },
                OnCancel = () => { },
            });
        }

        private static void ShowBrokerClanB(Kingdom kingdom, string aId, string paId)
        {
            var a = FindClan(kingdom, aId);
            var pa = a?.Heroes?.FirstOrDefault(h => h != null && h.StringId == paId);
            if (a == null || pa == null) return;

            var items = new List<M2ChoiceItem>();
            foreach (var b in kingdom.Clans.Where(c => c != null && c != kingdom.RulingClan && c != a && c.Leader != null))
            {
                int n = EligibleMembers(b).Count;
                string why = null;
                bool ok = n > 0 && MatchmakingEngine.CanBroker(kingdom, a, b, out why);
                items.Add(new M2ChoiceItem("b:" + b.StringId,
                    Localizer.Pick(b.Name.ToString(), b.Name.ToString()),
                    Localizer.Pick($"两家关系 {a.GetRelationWithClan(b)}｜可婚 {n} 人",
                                   $"Relation {a.GetRelationWithClan(b)} | {n} eligible"),
                    ok, ok ? null : why,
                    Localizer.Pick($"A 家已定：{a.Name} 的 {pa.Name}", $"House A: {pa.Name} of {a.Name}")));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick("御前会议 · 恩典撮合 · 选乙家", "Broker - step 3: house B"),
                HeadLine = Localizer.Pick($"第三步：给 {pa.Name} 选亲家（B 家）。", $"Step 3: pick house B for {pa.Name}."),
                Items = items,
                PrimaryLabel = Localizer.Pick("下一步", "Next"),
                LogTag = "[赐婚]",
                OnConfirm = ids => { if (ids != null && ids.Count > 0 && ids[0].Length > 2) ShowBrokerHeroB(kingdom, aId, paId, ids[0].Substring(2)); },
                OnCancel = () => { },
            });
        }

        /// <summary>**撮合 ④：选 B 家人物 ⇒ 选定即撮合**（意愿不过的行置灰并写明）。</summary>
        private static void ShowBrokerHeroB(Kingdom kingdom, string aId, string paId, string bId)
        {
            var state = RoundtableEngine.GetOrCreateState(kingdom);
            var a = FindClan(kingdom, aId);
            var b = FindClan(kingdom, bId);
            var pa = a?.Heroes?.FirstOrDefault(h => h != null && h.StringId == paId);
            if (a == null || b == null || pa == null) return;

            int rel = a.GetRelationWithClan(b);
            var items = new List<M2ChoiceItem>();
            foreach (var pb in EligibleMembers(b))
            {
                int willA = MatchWillingness.Score(rel, pa.Age, pb.Age, a.Tier, b.Tier,
                    kingdom.RulingClan.Leader.GetRelation(a.Leader));
                int willB = MatchWillingness.Score(rel, pa.Age, pb.Age, a.Tier, b.Tier,
                    kingdom.RulingClan.Leader.GetRelation(b.Leader));
                bool willOk = MatchWillingness.IsWilling(willA) && MatchWillingness.IsWilling(willB);
                // **2026-10-24**：族长参与规则与 `Marry` 同源（男族长外娶／女族长招赘／双方都是族长不办）。
                bool pairOk = MatchmakingEngine.CanPairByLeaderRule(pa, pb);
                bool ok = willOk && pairOk;
                string why = !pairOk
                    ? Localizer.Pick("双方都是族长 ⇒ 无人可迁，不能配", "Both lead clans - nobody can move")
                    : (willOk ? null : Localizer.Pick($"意愿 {Math.Min(willA, willB)} < 0 ⇒ 会婉拒（关系 -{MatchWillingness.RefusalRelationPenalty}）",
                                                       $"Willingness {Math.Min(willA, willB)} < 0 - would decline"));
                Hero brideSide = pa.IsFemale ? pa : pb;
                Hero groomSide = pa.IsFemale ? pb : pa;
                Clan pairDest = MatchmakingEngine.ResolveDestClan(brideSide, groomSide);
                Hero pairLeaving = (pairDest != null && brideSide.Clan == pairDest) ? groomSide : brideSide;
                string dir = pairDest == null
                    ? Localizer.Pick("无法确定归宗方向", "No receiving house")
                    : Localizer.Pick($"{a.Name} 的 {pa.Name} × {b.Name} 的 {pb.Name}｜{pairLeaving.Name} 入 {pairDest.Name}",
                                     $"{pa.Name} x {pb.Name} | {pairLeaving.Name} joins {pairDest.Name}");

                // **2026-11-01**：手动仍允许 40 岁以上 / >15 岁年龄差（用户口径“手动就行”），
                // 但必须把“自动媒官不排”的原因写在行内，避免玩家以为批量推荐漏了人。
                if (brideSide != null && brideSide.IsFemale && brideSide.Age >= MatchPriority.AutoMaxFemaleAge)
                    dir += Localizer.Pick("｜⚠️ 女方 ≥40：自动媒官不排，手动可办（无生育窗口）",
                                           " | ! woman 40+: not auto-matched, but manual is allowed (no fertility window)");
                else if (Math.Abs(pa.Age - pb.Age) > MatchPriority.AutoMaxAgeGap)
                    dir += Localizer.Pick($"｜⚠️ 年龄差 >{MatchPriority.AutoMaxAgeGap}：自动媒官不排，手动可办",
                                           $" | ! age gap >{MatchPriority.AutoMaxAgeGap}: not auto-matched, but manual is allowed");

                items.Add(new M2ChoiceItem("bh:" + pb.StringId,
                    Localizer.Pick($"{pb.Name}（{pb.Age:F0} 岁）", $"{pb.Name} ({pb.Age:F0})"),
                    Localizer.Pick($"意愿 {willA}／{willB}", $"Willingness {willA}/{willB}"),
                    ok, why, dir));
            }

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Pick($"御前会议 · 恩典撮合 · 选 {b.Name} 的人", $"Broker - step 4: a person of {b.Name}"),
                HeadLine = Localizer.Pick($"第四步：给 {pa.Name} 选配偶，选定即撮合。", $"Step 4: pick the partner for {pa.Name}."),
                Items = items,
                PrimaryLabel = Localizer.Pick("撮合", "Broker"),
                LogTag = "[赐婚]",
                OnConfirm = ids =>
                {
                    if (ids == null || ids.Count == 0 || !ids[0].StartsWith("bh:")) return;
                    var pb = b.Heroes?.FirstOrDefault(h => h != null && h.StringId == ids[0].Substring(3));
                    if (pb == null) return;
                    if (MatchmakingEngine.BrokerWithHeroes(kingdom, state, a, pa, b, pb))
                        GraceEngine.Announce(Localizer.Pick($"[赐婚] 君主撮合 {a.Name} 的 {pa.Name} × {b.Name} 的 {pb.Name}",
                                                            $"[Marriage] brokered {pa.Name} x {pb.Name}"));
                },
                OnCancel = () => { },
            });
        }

        // ══ 小工具 ════════════════════════════════════════════════════════
        private static List<Hero> EligibleMembers(Clan clan)
            => clan?.Heroes == null
                ? new List<Hero>()
                : clan.Heroes.Where(h => MatchmakingEngine.StillEligible(h)
                                         && MatchmakingEngine.MarriageBlockReasonKey(h) == null).ToList();

        /// <summary>
        /// **婚配硬条件的中英映射**（键来自 `MatchmakingEngine.MarriageBlockReasonKey`）。
        /// **2026-10-25**：原版 `<see cref="TaleWorlds.CampaignSystem.GameComponents.DefaultMarriageModel.IsSuitableForMarriage"/>`
        /// 的硬条件里有 **"不在军团中"** —— 玩家率军时，队伍里的家人/封臣一概不可婚，且原生 `Apply` 静默拒绝。
        /// 旧界面不提示，玩家只会看到"点了没反应/没成功"。
        /// </summary>
        private static string MarriageBlockText(string key)
        {
            switch (key)
            {
                case null: return null;
                case "missing": return Localizer.Pick("人不在", "missing");
                case "dead": return Localizer.Pick("已故", "dead");
                case "inactive": return Localizer.Pick("不在场", "not active");
                case "married": return Localizer.Pick("已婚", "already married");
                case "minor_faction": return Localizer.Pick("小派系成员不能婚", "minor-faction hero");
                case "notable": return Localizer.Pick("名流不能婚", "notable");
                case "template": return Localizer.Pick("模板人物", "template");
                case "prisoner": return Localizer.Pick("被囚中", "prisoner");
                case "battle": return Localizer.Pick("在战斗中", "in battle");
                case "army": return Localizer.Pick("在军团中（先解散军团再办）", "in an army (disband first)");
                case "engaged": return Localizer.Pick("已订婚", "engaged");
                case "too_young": return Localizer.Pick($"未成年（<{MatchmakingEngine.AdultAge:F0} 岁）", $"under {MatchmakingEngine.AdultAge:F0}");
                case "no_clan": return Localizer.Pick("无家族", "no clan");
                case "clan_banned": return Localizer.Pick("家族不可婚（匪帮/叛军/已灭亡）", "clan cannot marry");
                case "occupation": return Localizer.Pick("非领主职业不能婚", "not a lord");
                default: return Localizer.Pick("此刻不可婚", "cannot marry now");
            }
        }

        private static Clan FindClan(Kingdom kingdom, string clanId)
            => string.IsNullOrEmpty(clanId) ? null : kingdom?.Clans?.FirstOrDefault(c => c != null && c.StringId == clanId);
    }
}
