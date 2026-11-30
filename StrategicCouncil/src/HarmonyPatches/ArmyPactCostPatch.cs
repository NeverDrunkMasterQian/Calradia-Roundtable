using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.GameComponents;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// PACT ARMY SYNERGY (2026-10-03, batch 6 of the two-case pipeline).
    ///
    /// A clan that joins the army of its private-pact ally pays HALF the influence
    /// (draft: pact partners cost x0.5). That is the concrete payoff of a pact:
    /// allies actually fight together instead of just voting together.
    ///
    /// Signatures were read OFFLINE from the shipped assembly by reflection:
    ///   DefaultArmyManagementCalculationModel.CalculatePartyInfluenceCost(MobileParty armyLeaderParty, MobileParty party)
    ///
    /// Safety: (a) Postfix only, never rewrites the original body;
    ///         (b) returns immediately when the MCM switch is OFF, so the OFF state is legacy behaviour;
    ///         (c) everything is inside try/catch: a failure can never break army management.
    /// If this never fires in game, the runtime model is a different subclass -
    /// then patch the interface method ArmyManagementCalculationModel instead.
    /// </summary>
    [HarmonyPatch(typeof(DefaultArmyManagementCalculationModel), "CalculatePartyInfluenceCost")]
    public static class ArmyPactCostPatch
    {
        /// <summary>Pact partners pay this fraction of the influence cost (draft: x0.5).</summary>
        public const float PactCostFactor = 0.5f;

        // ⚠️ **2026-10-06 字段闭合批（清理点补齐）**：此处原有 `HashSet<string> LoggedPairs` 做"每对每天最多一条"，
        // 但键里带当天日期、**却从不删除** ⇒ 跨天累积、结构上无界（本补丁在 UI 循环里跑）。
        // 现改用**共享的每日节流器** `PatchHelpers.LogOncePerDay`（日切清表 ⇒ 有界），同时消掉这份私有去重表。

        [HarmonyPostfix]
        public static void Postfix(MobileParty armyLeaderParty, MobileParty party, ref int __result)
        {
            int listPrice = __result;
            try
            {
                if (__result <= 0) return;
                if (RoundtableSettings.Instance?.PactFactionDepthEnabled != true) return;
                // 总开关快路径（2026-10-06：所有"注数值"补丁都受 ModEnabled 管，判定口径见 `PatchHelpers.GetResolution`）
                if (RoundtableSettings.Instance?.ModEnabled == false) return;

                var a = armyLeaderParty?.LeaderHero?.Clan;
                var b = party?.LeaderHero?.Clan;
                if (a == null || b == null || a == b) return;

                var kingdom = a.Kingdom;
                if (kingdom == null || kingdom != b.Kingdom) return;

                var state = RoundtableEngine.GetOrCreateState(kingdom);
                if (state == null || !RoundtableEngine.HasPactOfKind(state, a, b, PactKinds.Military)) return;

                // **政体大修 · 批二（联邦）**：折扣率改读**政体档案**（默认 0.5 ＝现行；**联邦 0 ＝完全免费**）。
                float factor = RoundtableEngine.GetGovernment(a.Kingdom ?? b.Kingdom).PactArmyCostFactor;
                int reduced = factor <= 0f ? 0 : (int)(__result * factor);
                if (reduced < 0) reduced = 0;
                if (reduced > 0 && reduced < 1) reduced = 1;   // 非零折扣仍保底 1（防"四舍五入成免费"）
                if (reduced >= __result) return;

                PatchHelpers.LogOncePerDay(
                    "army_pact:" + (a.StringId ?? "") + "|" + (b.StringId ?? ""),
                    $"[军团协同] {b.Name} 加入盟友 {a.Name} 的军团 ⇒ 影响力 {__result} → {reduced}（盟约 x{PactCostFactor}）");
                __result = reduced;
                }
                catch { }
                finally
                {
                // 实付账：listPrice=折前，__result=折后；只在真实加入时入账（UI 预览不算）。
                ArmyInfluenceLedger.RecordCharge(armyLeaderParty, party, listPrice, __result);
                }
                }
                }
                }
