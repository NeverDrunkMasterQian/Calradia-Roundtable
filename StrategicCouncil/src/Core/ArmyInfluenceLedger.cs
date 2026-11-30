using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **v2.0.0 四批 · 军团影响力实付账**（2026-12-01）。
    ///
    /// 原生 `Army.OnAddPartyInternal` 在加入时：
    ///   `CalculatePartyInfluenceCost(leaderParty, party)` → `ChangeClanInfluenceAction.Apply(leaderClan, -cost)`。
    /// 即**实付方是军团长家族**（不是加入方），且扣费发生在计算结果之后。
    ///
    /// `ArmyPactCostPatch` 在计算结果处记录折后 `__result`；本账本再由
    /// `ArmyInfluenceApplyPatch` 在真正 Apply 后补上 `payerBefore→after`，做到应付/实付/余额三者可核。
    /// 运行期账本，不入存档；读档/换局清空（旧军团无实付记录时明确“不返还”，不伪造）。
    /// </summary>
    public sealed class ArmyInfluenceCharge
    {
        public string LeaderPartyId { get; set; }
        public string PartyId { get; set; }
        public string PayerClanId { get; set; }
        public int ListAmount { get; set; }
        public int Amount { get; set; }
        public int Day { get; set; }
        public bool Charged { get; set; }
    }

    public static class ArmyInfluenceLedger
    {
        private const int MaxRecords = 500;
        private static readonly List<ArmyInfluenceCharge> Charges = new List<ArmyInfluenceCharge>();

        public static void Reset() => Charges.Clear();

        /// <summary>在 `CalculatePartyInfluenceCost` 的 postfix/finally 调用；只记真实加入，不记 UI 预览。</summary>
        public static void RecordCharge(MobileParty leaderParty, MobileParty party, int listAmount, int actualAmount)
        {
            try
            {
                if (actualAmount <= 0 || !IsActualJoin(leaderParty, party)) return;
                var payer = leaderParty?.LeaderHero?.Clan;
                if (payer == null) return;

                Charges.RemoveAll(c => c != null
                    && c.LeaderPartyId == leaderParty.StringId
                    && c.PartyId == party.StringId);
                Charges.Add(new ArmyInfluenceCharge
                {
                    LeaderPartyId = leaderParty.StringId,
                    PartyId = party.StringId,
                    PayerClanId = payer.StringId,
                    ListAmount = listAmount,
                    Amount = actualAmount,
                    Day = RoundtableEngine.CurrentDay,
                });

                while (Charges.Count > MaxRecords) Charges.RemoveAt(0);
            }
            catch { /* 记账失败不影响原生扣费 */ }
        }

        /// <summary>`ChangeClanInfluenceAction.Apply` 后确认实扣；before/after 为真实余额。</summary>
        public static bool CompleteCharge(Clan payer, float delta, float before, float after)
        {
            try
            {
                if (payer == null || delta >= 0f) return false;
                int amount = (int)Math.Round(-delta);
                var c = Charges.LastOrDefault(x => x != null
                    && x.PayerClanId == payer.StringId
                    && x.Amount == amount
                    && !x.Charged);
                if (c == null) return false;

                c.Charged = true;
                RoundtableDiagnostics.LogError(
                    $"[V2·军团·实付] {payer.Name}: 应付 {c.ListAmount} / 实付 {c.Amount}"
                    + $"｜余额 {before:F1}→{after:F1}｜军团 {c.LeaderPartyId}");
                return true;
            }
            catch { return false; }
        }

        /// <summary>解散前取该军团的实际缴纳，按付款家族聚合；已记账但未实扣的条目不退。</summary>
        public static Dictionary<string, int> TakeRefundForArmy(Army army)
        {
            var result = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                var leaderId = army?.LeaderParty?.StringId;
                if (string.IsNullOrEmpty(leaderId)) return result;
                var partyIds = new HashSet<string>(
                    (army.Parties ?? new List<MobileParty>()).Where(p => p != null).Select(p => p.StringId),
                    StringComparer.Ordinal);

                var taken = Charges.Where(c => c != null
                    && c.Charged
                    && c.LeaderPartyId == leaderId
                    && partyIds.Contains(c.PartyId)).ToList();
                foreach (var c in taken)
                {
                    if (result.TryGetValue(c.PayerClanId, out int sum)) result[c.PayerClanId] = sum + c.Amount;
                    else result[c.PayerClanId] = c.Amount;
                    Charges.Remove(c);
                }
            }
            catch { }
            return result;
        }

        public static bool IsActualJoin(MobileParty leaderParty, MobileParty party)
        {
            try
            {
                return leaderParty?.Army != null
                    && party?.Army != null
                    && ReferenceEquals(leaderParty.Army, party.Army)
                    && ReferenceEquals(leaderParty.Army.LeaderParty, leaderParty);
            }
            catch { return false; }
        }
    }
}
