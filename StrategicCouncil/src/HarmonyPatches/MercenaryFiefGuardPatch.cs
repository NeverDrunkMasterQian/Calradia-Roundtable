using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Core;                     // RoundtableDiagnostics（留痕）

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **退盟/雇佣兵解约 · 封地回收闸**（**2026-10-18 用户实测**）。
    ///
    /// **症状**：用户**主动让雇佣兵离开王国** ⇒ 该家族**带着城镇走**
    /// （原话："我主动让雇佣兵离开王国，是不是这个问题触发了什么开关"）。
    ///
    /// **根因**：雇佣兵解除合同走的是**直接置 `Clan.Kingdom = null`** 的路径，
    /// **绕过**原版 `ChangeKingdomAction` 里"退盟 ⇒ 封地收归王国"的处理
    /// ⇒ 他们离开时**领地原样带走**。这不是上一批堵的分封漏洞（那批堵的是"怎么拿到城"，
    /// 本批堵的是"**带着城走**"——两条路，各堵各的）。
    ///
    /// **对策**：在 `ChangeKingdomAction.ApplyInternal` 的 **prefix** 收地
    /// （此刻 `clan.Kingdom` **仍是旧国**，是唯一能拿到"地该还给谁"的时机），
    /// 之后放行 ⇒ 退盟完成时该家族已无地。
    ///
    /// **口径**与 2026-10-18 已定的"**雇佣兵不得领封地**"一致
    /// （`FiefAuctionEngine.WantsMoreLand` / `FiefCouncilUI.GrantCandidates` /
    /// `AuctionAI.RunSealedBidding` / `landlessIds` / `GraceEngine.CanRewardFief`）。
    ///
    /// ⚠️ 只收 **城镇/城堡**（村庄随城主走，不单收）；
    /// ⚠️ 不碰**统治家族**（君主退位/王国覆灭另有路径，见 `AbdicationEngine`）；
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

                if (clan == null || clan.Fiefs == null || clan.Fiefs.Count == 0) return;

                var old = clan.Kingdom;
                if (old == null || old.RulingClan == null || old.RulingClan.Leader == null) return;
                if (clan == old.RulingClan) return;   // 君主退位/覆灭另有路径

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
                    $"[封地回收] {clan.Name} 离开 {old.Name}（detail={detail}）⇒ 收回 {fiefs.Count} 处城镇/城堡给君主"
                    + "（雇佣兵不得领封地；原版该路径未做回收）");
            }
            catch { }
        }
    }
}
