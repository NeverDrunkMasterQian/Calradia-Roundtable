using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **玩家君主「不忠越线 ⇒ 是否褫夺封地」的待裁队列**（**2026-11-01 用户口径**）。
    ///
    /// 背景：`StateManager.ApplyTreasonConsequence` 旧行为是**自动**把不忠 ≥ 8 的家族的一处封地
    /// 抄归王室。用户要求玩家当君主时**不代决**：弹「XX 家族不忠到 XX，是否褫夺封地」，
    /// 是 ⇒ 褫夺，否 ⇒ 取消。
    ///
    /// **为什么队列在 Core、弹屏在 UI**：项目红线 6（`Core/*` 不依赖弹窗类）。Core 只登记"待裁"，
    /// 由 `UI/TreasonAsk` 每帧取队首装配 `M2ChoiceRequest`（与 `ConsentAsk` 同构）。
    ///
    /// ⚠️ 纯内存态：读档会丢掉尚未裁决的条目（玩家没答就什么都没发生）；不忠值仍在，
    ///   下一日 `ApplyTreasonConsequence` 会重新入队，故不会永久丢失。
    /// </summary>
    public static class TreasonDecisionQueue
    {
        /// <summary>一条待裁的褫夺（对象引用，队列生命周期＝本局内存）。</summary>
        public sealed class Decision
        {
            public Kingdom Kingdom;

            public Clan Clan;

            public Settlement Settlement;

            /// <summary>入队时的不忠值（用于文案与事后追溯；真正执行时以当前记录为准再回落）。</summary>
            public float Disloyalty;

            public int Day;
        }

        private static readonly List<Decision> _pending = new List<Decision>();

        /// <summary>待裁列表（只读；UI 取队首）。</summary>
        public static IReadOnlyList<Decision> Pending => _pending;

        /// <summary>同一家族是否已在队列里（防每日 tick 重复入队）。</summary>
        public static bool Contains(Clan clan)
        {
            if (clan == null) return false;
            foreach (var d in _pending)
                if (d != null && d.Clan == clan) return true;
            return false;
        }

        /// <summary>入队（已存在同一家族 ⇒ 返回 false，不重复）。</summary>
        public static bool Enqueue(Kingdom kingdom, Clan clan, Settlement settlement, float disloyalty, int day)
        {
            if (kingdom == null || clan == null || settlement == null) return false;
            if (Contains(clan)) return false;

            _pending.Add(new Decision
            {
                Kingdom = kingdom,
                Clan = clan,
                Settlement = settlement,
                Disloyalty = disloyalty,
                Day = day,
            });

            RoundtableDiagnostics.LogError(
                $"[褫夺·待裁] {kingdom.Name}：{clan.Name} 不忠 {disloyalty:F1}"
                + $"（门槛 {StateManager.DisloyaltyFiefThreshold:F0}）"
                + $"｜封地「{settlement.Name}」⇒ 玩家是君主，已挂起等裁决（队列 {_pending.Count} 条）");
            return true;
        }

        /// <summary>移除一条（裁决完成／局面已变而作废）。</summary>
        public static void Remove(Decision decision)
        {
            if (decision != null) _pending.Remove(decision);
        }

        /// <summary>换局复位（见 `RoundtableSessionReset`）。</summary>
        public static void ResetSessionStatics() => _pending.Clear();
    }
}
