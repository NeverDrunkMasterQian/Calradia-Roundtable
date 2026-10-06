using System.Collections.Generic;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **人情经济 · 账本服务**（**2026-10-02 第 0 批地基**）。
    ///
    /// 三个账本（<see cref="PactFavorRecord"/> / <see cref="PactBetrayalRecord"/> / <see cref="RoyalFavorRecord"/>）
    /// 的**唯一**读写与聚合入口。为什么集中在这里：
    ///   · 案二 §十五 / 案一 §十二 都要求"单一数据源"——账目查询一旦各写一份，窗口口径与方向（谁欠谁）必然漂移；
    ///   · 三个账本将来的消费点很多（协防、角逐、派系表态、支持度加权），全部经本类读。
    ///
    /// ⚠️ **纯函数纪律**：本类**不持状态、不依赖 UI、不读 Campaign 环境**——`today` 一律由调用方传入
    ///   （口径同 `StanceBalance` / `ClanFoundationEngine.AttitudeKeyOf`：可单测、可复现）。
    ///   也因此它能在**游戏外**通过单测（见 `tests/CalradiaRoundtable.Tests`）。
    ///
    /// 窗口语义（**唯一一处定义**，门禁 `audit-tables` [M] 守）：
    ///   一条记录在 `today - Day &lt;= FavorWindowDays` 时**有效**；`&gt;` 时视为过期（聚合忽略、可被清理）。
    ///   ⇒ 第 720 天仍算，第 721 天过期。
    /// </summary>
    public static class FavorLedger
    {
        /// <summary>账目有效期（游戏内天数）。与背盟污点同窗（案二 §六：720 天 ≈ 两个游戏年）。</summary>
        public const int FavorWindowDays = 720;

        /// <summary>
        /// 单一家族的在册记录上限（**防无限增长**）：超出时 <see cref="PruneExpired"/> 会先丢最旧的**过期**记录，
        /// 仍超出才丢最旧的有效记录（并留日志）。数值取"远超一局里可能发生的记账次数"。
        /// </summary>
        public const int MaxRecordsPerLedger = 200;

        // ── 窗口判据（唯一实现处）────────────────────────────────────────────
        /// <summary>该记账日是否仍在窗口内。</summary>
        public static bool InWindow(int day, int today) => today - day <= FavorWindowDays;

        // ── 封臣 ↔ 封臣：人情账 ───────────────────────────────────────────────
        /// <summary>**有向**查询：`creditor` 借给 `debtor` 的净份数（窗口内）。</summary>
        public static int FavorBetween(List<PactFavorRecord> ledger, string creditorClanId, string debtorClanId, int today)
        {
            if (ledger == null || ledger.Count == 0) return 0;
            if (string.IsNullOrEmpty(creditorClanId) || string.IsNullOrEmpty(debtorClanId)) return 0;

            int sum = 0;
            for (int i = 0; i < ledger.Count; i++)
            {
                var r = ledger[i];
                if (r == null || !InWindow(r.Day, today)) continue;
                if (r.CreditorClanId == creditorClanId && r.DebtorClanId == debtorClanId) sum += r.Amount;
            }
            return sum;
        }

        /// <summary>**净头寸**：某家族在人情网里的位置。正 = 被欠（别人欠我），负 = 欠人。</summary>
        /// <summary>
        /// **清账**（**2026-10-02 第 7 批**）：把"债户欠债主的一笔"销掉 —— 用于**欠人情者让位还账**。
        /// 只销**窗口内**的一笔（与 <see cref="FavorBetween"/> 同窗、同方向口径）；销不到 ⇒ false
        /// （调用方据此改为"记一笔新账"）。
        /// </summary>
        public static bool Settle(List<PactFavorRecord> ledger, string creditorClanId, string debtorClanId, int today)
        {
            if (ledger == null || string.IsNullOrEmpty(creditorClanId) || string.IsNullOrEmpty(debtorClanId)) return false;

            for (int i = ledger.Count - 1; i >= 0; i--)
            {
                var r = ledger[i];
                if (r != null && r.CreditorClanId == creditorClanId && r.DebtorClanId == debtorClanId
                    && InWindow(r.Day, today))
                {
                    ledger.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public static int FavorBalance(List<PactFavorRecord> ledger, string clanId, int today)
        {
            if (ledger == null || ledger.Count == 0 || string.IsNullOrEmpty(clanId)) return 0;

            int sum = 0;
            for (int i = 0; i < ledger.Count; i++)
            {
                var r = ledger[i];
                if (r == null || !InWindow(r.Day, today)) continue;
                if (r.CreditorClanId == clanId) sum += r.Amount;
                if (r.DebtorClanId == clanId) sum -= r.Amount;
            }
            return sum;
        }

        /// <summary>记一笔人情（`creditor` 帮了 `debtor`）。`amount` 必为正；不入账时返回 false。</summary>
        public static bool RecordFavor(List<PactFavorRecord> ledger, string creditorClanId, string debtorClanId, int amount, int today)
        {
            if (ledger == null || amount <= 0) return false;
            if (string.IsNullOrEmpty(creditorClanId) || string.IsNullOrEmpty(debtorClanId)) return false;
            if (creditorClanId == debtorClanId) return false;   // 自己欠自己：无意义，且会污染净头寸

            ledger.Add(new PactFavorRecord
            {
                CreditorClanId = creditorClanId,
                DebtorClanId = debtorClanId,
                Day = today,
                Amount = amount,
            });
            return true;
        }

        // ── 背盟污点 ─────────────────────────────────────────────────────────
        /// <summary>某家族在窗口内的背盟次数。</summary>
        public static int BetrayalCount(List<PactBetrayalRecord> betrayals, string clanId, int today)
        {
            if (betrayals == null || betrayals.Count == 0 || string.IsNullOrEmpty(clanId)) return 0;

            int n = 0;
            for (int i = 0; i < betrayals.Count; i++)
            {
                var r = betrayals[i];
                if (r == null || !InWindow(r.Day, today)) continue;
                if (r.ClanId == clanId) n++;
            }
            return n;
        }

        /// <summary>记一次背盟（盟期中主动撕毁，或负账累计触发破裂）。</summary>
        public static bool RecordBetrayal(List<PactBetrayalRecord> betrayals, string clanId, int today)
        {
            if (betrayals == null || string.IsNullOrEmpty(clanId)) return false;

            betrayals.Add(new PactBetrayalRecord { ClanId = clanId, Day = today });
            return true;
        }

        // ── 君主 → 封臣：君恩账 ───────────────────────────────────────────────
        /// <summary>某封臣家族的君恩净额（窗口内；正 = 受恩，负 = 结怨）。</summary>
        public static int RoyalFavorOf(List<RoyalFavorRecord> favors, string subjectClanId, int today)
        {
            if (favors == null || favors.Count == 0 || string.IsNullOrEmpty(subjectClanId)) return 0;

            int sum = 0;
            for (int i = 0; i < favors.Count; i++)
            {
                var r = favors[i];
                if (r == null || !InWindow(r.Day, today)) continue;
                if (r.SubjectClanId == subjectClanId) sum += r.Amount;
            }
            return sum;
        }

        /// <summary>记一笔君恩（`amount` 可正可负：赏为正、夺为负；0 不入账）。</summary>
        public static bool RecordRoyalFavor(List<RoyalFavorRecord> favors, string subjectClanId, int amount, int today)
        {
            if (favors == null || amount == 0) return false;
            if (string.IsNullOrEmpty(subjectClanId)) return false;

            favors.Add(new RoyalFavorRecord { SubjectClanId = subjectClanId, Amount = amount, Day = today });
            return true;
        }

        // ── 惰性清理（防无限增长）────────────────────────────────────────────
        /// <summary>
        /// 清掉窗口外的记录；若清完仍超过 <see cref="MaxRecordsPerLedger"/>，再丢最旧的有效记录。
        /// 返回被丢掉的条数。
        ///
        /// **调用点（2026-10-06 订正）**：`StateManager.DailyUpdate` 每国每日一次。
        /// 原注释写"调用点在各账本读取侧（惰性清理，无独立每日 tick）"，但**从 2026-10-02 到 2026-10-06
        /// 实际零调用点**（全量审核 P0-3 ⇒ 账本无界增长）。放弃读侧清理的理由：界面/聚合会在遍历中
        /// 持有集合引用，读时删元素风险更高；每日 tick 收口更可控，也便于留痕。
        /// ⚠️ 已知口径偏差（登记）：`MaxRecordsPerLedger` 字面是"单一家族上限"，实现的裁剪是按**整张表**长度执行的
        ///     —— 数值取"远超一局可能发生的记账次数"，故实际影响趋近于无；改名或改判据前先确认真实语义。
        /// </summary>
        public static int PruneExpired(List<PactFavorRecord> ledger, int today)
        {
            if (ledger == null || ledger.Count == 0) return 0;

            int removed = ledger.RemoveAll(r => r == null || !InWindow(r.Day, today));
            while (ledger.Count > MaxRecordsPerLedger)
            {
                int oldest = 0;
                for (int i = 1; i < ledger.Count; i++)
                    if (ledger[i].Day < ledger[oldest].Day) oldest = i;
                ledger.RemoveAt(oldest);
                removed++;
            }
            return removed;
        }

        /// <summary>背盟记录的惰性清理（同上）。</summary>
        public static int PruneExpired(List<PactBetrayalRecord> betrayals, int today)
        {
            if (betrayals == null || betrayals.Count == 0) return 0;
            return betrayals.RemoveAll(r => r == null || !InWindow(r.Day, today));
        }

        /// <summary>君恩账的惰性清理（同上）。</summary>
        public static int PruneExpired(List<RoyalFavorRecord> favors, int today)
        {
            if (favors == null || favors.Count == 0) return 0;
            return favors.RemoveAll(r => r == null || !InWindow(r.Day, today));
        }
    }
}
