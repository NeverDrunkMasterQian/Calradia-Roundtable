using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **清账（`FavorLedger.Settle`）** 的运行期测试 —— **2026-10-02 第 7 批**（角逐人情账：
    /// 欠人情者让位还账 ⇒ 抵一笔；否则记 +1）。
    ///
    /// `FavorLedger` 全程只跟列表打交道（不含 `Clan` / `Campaign`）⇒ 可离线穷举：
    /// 方向必须对得上、只销**一笔**、**窗口外的不销**、销不到要返回 false（调用方据此改记新账）。
    /// </summary>
    public class FavorSettleTests
    {
        private static List<PactFavorRecord> Ledger(params PactFavorRecord[] records)
            => new List<PactFavorRecord>(records);

        private static PactFavorRecord Favor(string creditor, string debtor, int day)
            => new PactFavorRecord { CreditorClanId = creditor, DebtorClanId = debtor, Amount = 1, Day = day };

        [Fact]
        public void Settle_removes_exactly_one_record_of_that_direction()
        {
            var ledger = Ledger(Favor("A", "B", 100), Favor("A", "B", 300), Favor("B", "A", 300));

            Assert.True(FavorLedger.Settle(ledger, "A", "B", 400));
            Assert.Equal(2, ledger.Count);                                   // 只销一笔
            Assert.Equal(1, FavorLedger.FavorBetween(ledger, "A", "B", 400));
            Assert.Equal(1, FavorLedger.FavorBetween(ledger, "B", "A", 400)); // 反方向纹丝不动
        }

        [Fact]
        public void Settle_returns_false_when_there_is_nothing_to_settle()
        {
            var ledger = Ledger(Favor("B", "A", 300));

            Assert.False(FavorLedger.Settle(ledger, "A", "B", 301));   // 方向不符 ⇒ 不销
            Assert.Equal(1, ledger.Count);
            Assert.False(FavorLedger.Settle(ledger, "C", "D", 301));   // 无此对 ⇒ 不销
            Assert.False(FavorLedger.Settle(null, "A", "B", 301));     // 空账本 ⇒ 不炸
        }

        [Fact]
        public void Settle_never_touches_records_outside_the_window()
        {
            var ledger = Ledger(Favor("A", "B", 1));                    // 极旧的一笔
            int today = 1 + FavorLedger.FavorWindowDays + 10;           // 已出窗

            Assert.False(FavorLedger.Settle(ledger, "A", "B", today));
            Assert.Equal(1, ledger.Count);                              // 出窗的不销（交给惰性清理）
        }

        [Fact]
        public void Settle_and_record_are_inverse_operations_for_the_same_direction()
        {
            var ledger = Ledger();

            Assert.True(FavorLedger.RecordFavor(ledger, "A", "B", 1, 500));   // A 帮了 B ⇒ B 欠 A
            Assert.Equal(1, FavorLedger.FavorBetween(ledger, "A", "B", 500));

            Assert.True(FavorLedger.Settle(ledger, "A", "B", 500));           // B 还了这笔 ⇒ 清账
            Assert.Equal(0, FavorLedger.FavorBetween(ledger, "A", "B", 500));
            Assert.Equal(0, ledger.Count);
        }
    }
}
