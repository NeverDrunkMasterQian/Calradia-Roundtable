using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Core.Settings;                     // RoundtableDiagnostics / RoundtableSettings

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **雇佣兵退盟 · 封地回收闸**（**2026-10-18 用户实测**，第二版）。
    ///
    /// **症状**：用户**主动让雇佣兵离开王国** ⇒ 该家族**带着城镇走**。
    ///
    /// **根因**：雇佣兵解除合同走的是**直接置 `Clan.Kingdom = null`** 的路径，
    /// **绕过**原版 `ChangeKingdomAction` 里"退盟 ⇒ 封地收归王国"的处理 ⇒ 领地原样带走。
    /// （这与上一批堵的分封漏洞是**两条独立路径**：那批管"怎么拿到城"，本批管"带着城走"。）
    ///
    /// ⚠️ **第一版做错了（本人 2026-10-18 自我纠正）**：第一版对所有 `LeaveKingdom` 一律收地。
    /// 用户指出：**原版允许家族/玩家离开时选择带走全部财产（含定居地）** ⇒ 一刀切会**误伤原版机制**。
    /// 现改为**只拦雇佣兵**，且由 `RoundtableSettings.MercenaryFiefRecover`（默认开）控制；
    /// **普通封臣退盟一律放行**（原版怎么走就怎么走）。
    ///
    /// **本版还多做一件事：留证据**。雇佣兵解约时 `IsUnderMercenaryService` 是否**已被置 false**
    /// （先置 flag 再退盟 / 反之）决定了本闸能不能认出来，属**未实证**的时序问题。
    /// 故 prefix 里**无条件记录**该字段的值与 detail ⇒ 玩家踢一次即可从日志读出现实，
    /// 再据此收紧判据（宁可先记录，不可盲猜）。
    ///
    /// ⚠️ 只收 **城镇/城堡**（村庄随城主走，不单收）；
    /// ⚠️ 不碰**统治家族**（君主退位/覆灭另有路径，见 `AbdicationEngine`）；
    /// ⚠️ 全程 try/catch：补丁失败**绝不阻断**游戏流程（宁可留着城，不可崩档）。
    /// </summary>
    [HarmonyPatch(typeof(ChangeKingdomAction), "ApplyInternal")]
    public static class MercenaryFiefGuardPatch
    {
        private static void Prefix(
            Clan clan, Kingdom newKingdom,
            ChangeKingdomAction.ChangeKingdomActionDetail detail)
        {
            try
            {
                // 只处理"**离开王国**"（改投别国/并入有接收方，原版自会处理归属）。
                if (newKingdom != null) return;
                if (detail != ChangeKingdomAction.ChangeKingdomActionDetail.LeaveKingdom
                    && detail != ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion
                    && detail != ChangeKingdomAction.ChangeKingdomActionDetail.LeaveByKingdomDestruction)
                    return;
                if (clan == null) return;

                bool merc = clan.IsUnderMercenaryService;
                int fiefsAll = clan.Fiefs?.Count ?? 0;

                // **无条件留证**（只记"有地的"或"雇佣兵"，避免刷屏）：
                // 这一行是后续收紧判据的唯一依据 —— 别删。
                if (merc || fiefsAll > 0)
                {
                    RoundtableDiagnostics.LogError(
                        $"[退盟取证] {clan.Name} 离开 {clan.Kingdom?.Name?.ToString() ?? "无国"}"
                        + $"｜detail={detail}｜IsUnderMercenaryService=**{merc}**｜封地 {fiefsAll} 处");
                }

                // **开关**（默认开）：关掉 ⇒ 完全交给原版（含"带走财产"的选项）。
                if (!(RoundtableSettings.Instance?.MercenaryFiefRecover ?? true)) return;

                // **只拦雇佣兵** —— 普通封臣退盟是原版机制（可带走财产/定居地），绝不干预。
                if (!merc) return;

                var old = clan.Kingdom;
                if (old == null || old.RulingClan == null || old.RulingClan.Leader == null) return;
                if (clan == old.RulingClan) return;   // 君主退位/覆灭另有路径
                if (fiefsAll == 0) return;

                // `Clan.Fiefs` 的元素是 `Town`（要 `.Settlement` 这层壳），且村庄不单收。
                var fiefs = clan.Fiefs
                    .Where(f => f != null && (f.IsTown || f.IsCastle) && f.Settlement != null)
                    .ToList();
                if (fiefs.Count == 0) return;

                foreach (var f in fiefs)
                {
                    try { ChangeOwnerOfSettlementAction.ApplyByDefault(old.RulingClan.Leader, f.Settlement); }
                    catch { /* 单座失败不影响其余，也不阻断退盟 */ }
                }

                RoundtableDiagnostics.LogError(
                    $"[封地回收] {clan.Name}（雇佣兵）离开 {old.Name} ⇒ 收回 {fiefs.Count} 处城镇/城堡给君主"
                    + "（雇佣兵不得领封地；普通封臣退盟不受影响）");
            }
            catch { }
        }
    }
}
