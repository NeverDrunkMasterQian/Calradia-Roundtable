using System.Collections.Generic;
using System.Linq;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **AI 动作频控账**（**2026-10-03** · 用户："这个需要持久化"）—— **纯函数**，只吃 `List&lt;AiActionRecord&gt;`（可单测）。
    ///
    /// 语义：**同一 (国, 动作) 只留一行**，执行时把 `Day` 覆盖为当天；"到期没到期"由 `IsDue` 判定。
    /// 存在理由：旧实现是会话级静态字典 ⇒ **读档即可刷穿频控**（AI 嫁女本该 2 年一次，读档就能再来一次）。
    /// 表进存档后，**读档不再重置**。
    /// </summary>
    public static class AiActionLedger
    {
        /// <summary>动作键：**AI 皇室嫁女**（约 2 年一次）。</summary>
        public const string Dowry = "dowry";

        /// <summary>动作键：**AI 做媒**（90 天 ≤1 次；"向玩家家族求配"与它共用 ⇒ 合计仍是一国 90 天 ≤1 次）。</summary>
        public const string Matchmake = "matchmake";

        /// <summary>
        /// **封臣自动做媒**（**2026-11-01**）：与 <see cref="Matchmake"/> **分开计频**——
        /// 玩家君主也要替封臣办婚（30 天 ≤1 次），但不能因此把"AI 向玩家求配"的 90 天窗口刷掉。
        /// </summary>
        public const string MatchmakeVassal = "matchmake_vassal";
        /// <summary>否决权 · 私盟"问玩家"（2026-10-04 批次四；冷却 `ConsentAsk.AskCooldownDays`）。</summary>
        public const string PactAsk = "pactask";
        /// <summary>否决权 · 结派"问玩家"（入伙／合立共用一个冷却）。</summary>
        public const string FactionAsk = "factionask";
        /// <summary>政体大修 · **专制皇室吸纳**（84 天 ≤1 次 ＝ 一年一次；**玩家君主与 AI 君主共用同一个国级冷却**）。</summary>
        public const string RoyalIntake = "royalintake";

        /// <summary>**战后赏功臣**（**2026-10-06 全量审核 P2-10** · 案一 §四.4）：同一国两次"战后赏功"的最小间隔
        /// （窗口口径见 `GraceEngine.TryAutoGrace`：停战 ≤30 天内、军功榜首优先）。</summary>
        public const string RewardMerit = "reward_merit";

        /// <summary>
        /// **玩家君主「不忠越线 ⇒ 是否褫夺封地」的询问**（**2026-11-01**）。
        /// 键 = 本前缀 ＋ `Clan.StringId`（按家族记），冷却 `StateManager.TreasonAskCooldownDays` 天。
        /// ⚠️ 只用于"玩家答否／ESC"后的静默；答"是"不记冷却（抄没后不忠回落，天然形成冷却）。
        /// </summary>
        public const string TreasonAskPrefix = "treasonask_";

        /// <summary>取最后一次执行日；**无记录 ⇒ −1**（只用于日志/显示，判定请用 <see cref="IsDue"/>）。</summary>
        public static int LastDay(List<AiActionRecord> rows, string kingdomId, string action)
            => Row(rows, kingdomId, action)?.Day ?? -1;

        /// <summary>是否已过间隔（**无记录 ⇒ 视为到期** ⇒ 首个动作即刻可办）。</summary>
        public static bool IsDue(List<AiActionRecord> rows, string kingdomId, string action, int today, int intervalDays)
        {
            var row = Row(rows, kingdomId, action);
            return row == null || today - row.Day >= intervalDays;
        }

        /// <summary>记一次动作（同一 (国, 动作) **覆盖**，不新增行 ⇒ 表大小恒定 ≤ 国家数 × 2）。</summary>
        public static void Note(List<AiActionRecord> rows, string kingdomId, string action, int day)
        {
            if (rows == null || string.IsNullOrEmpty(kingdomId) || string.IsNullOrEmpty(action)) return;
            var row = Row(rows, kingdomId, action);
            if (row == null) rows.Add(new AiActionRecord { KingdomId = kingdomId, Action = action, Day = day });
            else row.Day = day;
        }

        /// <summary>清掉空行（读档自检/写盘前用；正常表不会有空行）。</summary>
        public static void Prune(List<AiActionRecord> rows)
        {
            if (rows == null || rows.Count == 0) return;
            rows.RemoveAll(r => r == null || string.IsNullOrEmpty(r.KingdomId) || string.IsNullOrEmpty(r.Action));
        }

        private static AiActionRecord Row(List<AiActionRecord> rows, string kingdomId, string action)
            => rows?.FirstOrDefault(r => r != null && r.KingdomId == kingdomId && r.Action == action);
    }
}
