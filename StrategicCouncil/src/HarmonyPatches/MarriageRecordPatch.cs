using System;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Core;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **成婚事件钩子**（案一《王恩与皇室赐婚》§六 · **2026-10-03 补齐**）——
    /// 原生 `MarriageAction.Apply` 执行后：
    ///
    /// ① 这桩婚事是**本府作媒**（`MatchmakingEngine` 登记过这一对）⇒ 记 `[赐婚·成婚]` 并**销账**；
    /// ② 若成婚的一方是我们登记过的**准新娘/准新郎**、对象却不是登记的那位 ⇒ 说明被
    ///    原生 `MarriageOfferCampaignBehavior` **抢先**（草稿：求配 ≠ 抢亲，我们不抢，但要留痕 ——
    ///    否则玩家只会看到"怎么人没娶上"，查不出原因）⇒ 记 `[赐婚·抢先]`。
    ///
    /// 安全三条：(a) **只挂 Postfix**，绝不改写原方法体；(b) **签名不猜** —— 用 `object[] __args` 取参，
    /// 故 `Apply` 有几个重载都能挂（这也是"本机版本参数名无法核实"的对策）；(c) 全程 try/catch，
    /// 补丁故障绝不打断原生婚姻流程。开关关闭 ⇒ 直接返回（关态＝既有行为）。
    /// </summary>
    public static class MarriageRecordPatch
    {
        /// <summary>把钩子挂到 `MarriageAction` 的**全部** `Apply` 重载上（由 `RoundtableSubModule` 在启动时调用）。</summary>
        public static void Install(Harmony harmony)
        {
            if (harmony == null) return;
            try
            {
                var postfix = new HarmonyMethod(AccessTools.Method(typeof(MarriageRecordPatch), nameof(Postfix)));
                int hooked = 0;
                foreach (var m in AccessTools.GetDeclaredMethods(typeof(MarriageAction)).Where(x => x.Name == "Apply"))
                {
                    try { harmony.Patch(m, postfix: postfix); hooked++; }
                    catch (Exception ex) { RoundtableDiagnostics.LogError($"[赐婚] 成婚钩子挂载失败：{ex.Message}"); }
                }
                if (hooked == 0) RoundtableDiagnostics.LogError("[赐婚] 成婚钩子：未找到 MarriageAction.Apply 的任何重载");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[赐婚] 成婚钩子安装异常（不影响游戏）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        private static void Postfix(object[] __args)
        {
            try
            {
                if (!MatchmakingEngine.Enabled || __args == null) return;

                var heroes = __args.OfType<Hero>().Take(2).ToList();
                if (heroes.Count < 2) return;
                var a = heroes[0];
                var b = heroes[1];

                if (MatchmakingEngine.ConsumePlanned(a, b))
                {
                    RoundtableDiagnostics.LogError($"[赐婚·成婚] {a.Name} × {b.Name} 完婚（本府作媒）");
                }
                else if (MatchmakingEngine.IsPendingHero(a) || MatchmakingEngine.IsPendingHero(b))
                {
                    RoundtableDiagnostics.LogError(
                        $"[赐婚·抢先] {a.Name} × {b.Name} 完婚 —— 其中一方是本国登记过的准婚者（原生婚姻机制抢先，非本府作媒）");
                    MatchmakingEngine.ForgetPending(a);
                    MatchmakingEngine.ForgetPending(b);
                }
            }
            catch { }
        }
    }
}
