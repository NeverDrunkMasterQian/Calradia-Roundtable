using System;                      // Math（议和加权里的归一化钳位）
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using CalradiaRoundtable.Core;    // RoundtableEngine：议和封锁判定
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 3 外交层注入：让王国的议和 / 开战倾向与其圆桌会议决议一致。
    /// 目标方法经反射探针确认（1.5.2）：
    ///   DefaultDiplomacyModel.GetScoreOfDeclaringWar(IFaction, IFaction, Clan, TextObject&, bool)
    ///   DefaultDiplomacyModel.GetScoreOfDeclaringPeace(IFaction, IFaction, Clan, TextObject&, bool)
    ///   DefaultDiplomacyModel.GetDecisionMakingThreshold(IFaction)
    ///
    /// 重要变更：圆桌会议改由「战况变化」驱动后，MOD 不再下达任何宣战指令
    /// （原 RoundtableBehavior.TryEnforceResolutions 已删除）。
    /// 宣战与否完全交还玩家与原生外交，本层只做"加权"——
    /// 决议决定的是"这一仗打多狠、什么时候肯收手、要不要把别国拖进来"，而非"打不打"。
    /// 这正是"休战被推翻 / 反复自动宣战"一类问题的根治点：没有自动宣战，就没有可推翻的休战。
    /// 注：蓝图 §4.3 的 ClanAI/KingdomAI 在 1.5.2 不存在，真实接口是 DiplomacyModel。
    /// </summary>

    [HarmonyPatch(typeof(DefaultDiplomacyModel), "GetScoreOfDeclaringWar")]
    public static class DeclareWarScorePatch
    {
        static void Postfix(IFaction __0, IFaction __1, Clan __2, ref float __result)
        {
            try
            {
                var res = PatchHelpers.GetResolution(__0);
                if (res == null) return;

                // 建设 / 防御期：谁也不想多线作战，主动开新战的意愿一律压低
                if (PatchHelpers.IsRestrained(res.Level))
                {
                    __result -= 500f;
                    return;
                }

                // 决议矛头所指之国若已交战，交回原生逻辑（游戏不会对交战国再宣战，此处干预无意义）
                if (res.TargetKingdom != null && res.TargetKingdom.StringId == __1?.StringId) return;

                // 进攻性决议：按挡位强弱提升对第三方的开战倾向。
                // 大远征中的国家像个停不下来的强权，容易把别国拖下水；骚扰则只是小打小闹。
                // 国家行为规则（变更案 §5）：再按该国战略文化加权——西帝国更爱扩张、巴旦尼亚不爱开战。
                __result += 1000f * PatchHelpers.WarAppetite(res.Level)
                            * StrategicCultureFactory.WarAppetiteWeight(__0 as Kingdom);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(DefaultDiplomacyModel), "GetScoreOfDeclaringPeace")]
    public static class DeclarePeaceScorePatch
    {
        // ⚠️ `DefaultDiplomacyModel __instance` 必须写在签名里，Harmony 才会注入
        //（战事进展加权要用实例方法 `GetWarProgressScore`）。
        static void Postfix(DefaultDiplomacyModel __instance, IFaction __0, IFaction __1, ref float __result)
        {
            try
            {
                var res = PatchHelpers.GetResolution(__0);
                if (res == null) return;

                // 死战档（大远征）对矛头所指之国：绝对否决议和，而非"扣分"。
                // 扣分是相对的——原生议和意愿在惨败、厌战等情形下本身就可能高达数千，
                // 减固定值后仍可能是正值，议和照样被提出，等于没有真正接管。
                // 故直接改写为否决分：决议变更前绝不议和。
                // ⚠️⚠️ **2026-10-18 订正（反射实证，此前注释写反了）**：
                // 原版签名为
                //   `GetScoreOfDeclaringPeace(IFaction **factionDeclaresPeace**, IFaction **factionDeclaredPeace**, …)`
                // 即：**`__0` ＝ 宣布和平的一方（发起求和者）**，**`__1` ＝ 被宣布的一方（接受方）**。
                // 旧注释写的「`__0` 是被评估是否接受的一方」**是错的**（当年按猜测写的）。
                //
                // 语义后果（用户 2026-10-18 的核心诉求）：
                //   **大远征是单方面国策 —— "我不谈"，不是"你也别谈"**。
                //   故封锁只应作用于"**该大远征国自己宣布和平**"；别人向它求和时，
                //   它应当像任何国家一样**按战况评估是否接受**（打出 3:1 时就该肯谈）。
                //   双方**同时**大远征才构成真正的互锁 —— 那是设计里预想过的合法情况。
                //
                // ⚠️ **本轮只修注释、不动行为**：先加下面那行诊断日志，
                //    让玩家发起一次求和，从日志确认原版到底传什么，再据此改判据（不猜）。
                PatchHelpers.LogOncePerDay(
                    "peace_probe:" + ((__0 as Kingdom)?.StringId ?? "?"),
                    $"[议和诊断] __0(宣布和平)={(__0 as Kingdom)?.Name?.ToString() ?? "?"}"
                    + $"｜__1(被宣布)={(__1 as Kingdom)?.Name?.ToString() ?? "?"}"
                    + $"｜原分={__result:F0}"
                    + $"｜__0 决议={(PatchHelpers.GetResolution(__0) != null ? DraftGenerator.NameOf(PatchHelpers.GetResolution(__0).Level) : "无")}");

                if (RoundtableEngine.IsPeaceBlocked(__0 as Kingdom, __1))
                {
                    // **2026-10-06 性能批 A2**：议和评分会被反复评估 ⇒ 本行原先一天可刷几十行；
                    // 改"每国每日一行"（判据与清表逻辑在 `PatchHelpers.LogOncePerDay` ⇒ 有界、日切自动重置）。
                    PatchHelpers.LogOncePerDay(
                        "peace_veto:" + (__0 as Kingdom)?.StringId,
                        $"[议和否决] {(__0 as Kingdom)?.Name} 处于「{DraftGenerator.NameOf(res.Level)}」，"
                        + $"拒绝对 {(__1?.Name)?.ToString()} 议和（死战档，决议变更或战争结束后即解除）。");
                    __result = RoundtableEngine.PeaceVetoScore;
                    return;
                }

                // 国家行为规则（变更案 §5，只加权不强制）：议和倾向属国民性格，对**所有**战线生效；
                // 战争超过峰值天数后逐步提升（每天 +2），但**绝不强制停战**——
                // 只是让原生外交更倾向接受议和，最终仍由原生外交或玩家决定。
                int warDuration = res.StartDay > 0 ? RoundtableEngine.CurrentDay - res.StartDay : 0;
                __result += StrategicCultureFactory.PeaceWeight(__0 as Kingdom, warDuration);

                // MinFiefsToPeace：至少要攻下这么多城才肯谈，未达标则对议和做负修正（加权，不强制停战）
                __result += StrategicCultureFactory.MinFiefsPeacePenalty(__0 as Kingdom, __1 as Kingdom);

                // ══ **战事进展加权**（**2026-10-18 用户口径 + 实测**）══
                // 用户原话："**大远征是我方要和对方不死不休，但是如果对方求和，视情况是可以接受的**"
                // —— 那个"情况"就是**战况**。
                //
                // 实测（2026-10-18 日志）：原版**自己就有**战事进展（`GetWarProgressScore`，
                // 就是外交界面显示的那个数：你 659.9 : 它 300.0），**却不参与议和判断**；
                // 于是"被打掉 2/3 战果的一方照样嘴硬"（瓦兰迪亚综合分 -1,410,026，门槛 361,205）。
                //
                // 口径：**只看落差，且只抬"落后方"** —— 落后越多越愿和；领先方一分不加（它本就该不想和）。
                // ⚠️ 系数 `WarProgressPeaceScale` 按**百万级尺度**定（门槛实测 22~36 万），
                //    别再按"几百"的思路调 —— 那是本项目栽过的量纲坑。
                try
                {
                    var me = __0 as Kingdom;
                    var foe = __1 as Kingdom;
                    if (me != null && foe != null && __instance != null)
                    {
                        float mine = __instance.GetWarProgressScore(__0, __1, false).ResultNumber;
                        float theirs = __instance.GetWarProgressScore(__1, __0, false).ResultNumber;
                        float deficit = theirs - mine;
                        if (deficit > 0f)
                        {
                            float gain = deficit * RoundtableEngine.WarProgressPeaceScale;
                            __result += gain;
                            PatchHelpers.LogOncePerDay(
                                "wpp:" + me.StringId,
                                $"[议和加权] {me.Name} 战事进展落后 {deficit:F1}"
                                + $" ⇒ 议和评分 +{gain:F0}（系数 {RoundtableEngine.WarProgressPeaceScale}）");
                        }
                    }
                }
                catch { }

                // ══ **战争疲劳项**（**2026-10-18 用户口径**："战局系数和疲劳**各算一半**"）══
                // `WarFatigue` 此前**只有三个消费点**（立族门槛 / 领主军心 / 决议代价），
                // **议和评分一次都没用到** —— 用户："mod 的战争疲劳应该会影响求和才对啊"。
                // 现与战局项**等权**：战局落后 360 点 ≈ +180 万；疲劳满 100 也 ≈ +180 万
                // （`FatiguePeaceScale`）。归一化 `疲劳×0.6 + 民众厌战×0.4`。
                // ⚠️ 已知：疲劳每天只 +0.022（满 100 需 12.5 年）⇒ 短期贡献很小，属**速率问题**，
                //    用户尚未批改速率；本项先把语义接对（不擅自动全局速率）。
                try
                {
                    var me2 = __0 as Kingdom;
                    if (me2 != null)
                    {
                        var st = RoundtableEngine.GetState(me2);
                        if (st != null)
                        {
                            float f = Math.Max(0f, Math.Min(100f, st.WarFatigue)) / 100f;
                            float w = Math.Max(0f, Math.Min(100f, st.PublicWeariness)) / 100f;
                            float norm = f * 0.6f + w * 0.4f;
                            if (norm > 0f)
                            {
                                float gainF = norm * RoundtableEngine.FatiguePeaceScale;
                                __result += gainF;
                                PatchHelpers.LogOncePerDay(
                                    "fat:" + me2.StringId,
                                    $"[议和加权·疲劳] {me2.Name} 战争疲劳 {st.WarFatigue:F1} / 厌战 {st.PublicWeariness:F1}"
                                    + $" ⇒ 归一 {norm:F3} ⇒ 议和评分 +{gainF:F0}（与战局项等权，各半）");
                            }
                        }
                    }
                }
                catch { }

                float bias = DraftGenerator.PeaceBias(res.Level);
                if (bias == 0f) return;

                // 战争欲望的作用范围分两类，混为一谈会让多线战争无法收尾：
                //   · 建设 / 防御 —— 国家整体想收手，对**所有**敌国都更愿议和；
                //   · 骚扰 / 袭击 / 远征 —— 只针对决议矛头所指的那一场战争表态，
                //     其余战线一律交还原版，否则单是一条战线的死战决议会把王国钉死在所有战线上。
                if (PatchHelpers.IsRestrained(res.Level))
                    __result += bias;
                else if (res.TargetKingdom != null && res.TargetKingdom.StringId == __1?.StringId)
                    __result += bias;
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(DefaultDiplomacyModel), "GetDecisionMakingThreshold")]
    public static class DecisionThresholdPatch
    {
        static void Postfix(IFaction __0, ref float __result)
        {
            try
            {
                var res = PatchHelpers.GetResolution(__0);
                if (res != null && PatchHelpers.IsOffensive(res.Level))
                    // 挡位越高，决策阈值越低（越敢打、越易成形合力）；大远征降幅最大
                    __result *= (1f - 0.3f * PatchHelpers.MobilizationIntensity(res.Level));
            }
            catch { }
        }
    }
}
