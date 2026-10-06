using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **人情经济账本 ＋ 派系距离**（2026-10-02 第 0 批地基）的运行期测试。
    ///
    /// 为什么这组测试**能在游戏外跑**（与 `ClanFoundationTests` 形成对照）：
    /// 第 0 批的代码被刻意写成**纯函数**（`today` 由调用方传入、不读 Campaign 环境、不碰静态字段），
    /// 所以它既能单测、也能被将来的机制层反复调用 —— 这正是"地基先做"的收益。
    ///
    /// 断言只写**结构口径**（窗口边界、方向、上限、距离域），不写机制数值（那是第 1~7 批的事）。
    /// </summary>
    public class FavorLedgerTests
    {
        [Fact]
        public void Window_boundary_is_inclusive_at_the_configured_days()
        {
            var ledger = new List<PactFavorRecord>();
            FavorLedger.RecordFavor(ledger, "A", "B", 1, 100);

            // 第 720 天仍有效，第 721 天过期（FavorLedger 头部写明的窗口语义）
            Assert.Equal(1, FavorLedger.FavorBetween(ledger, "A", "B", 100 + FavorLedger.FavorWindowDays));
            Assert.Equal(0, FavorLedger.FavorBetween(ledger, "A", "B", 100 + FavorLedger.FavorWindowDays + 1));
        }

        [Fact]
        public void Favor_is_directed_and_balance_is_net()
        {
            var ledger = new List<PactFavorRecord>();
            Assert.True(FavorLedger.RecordFavor(ledger, "A", "B", 2, 10));
            Assert.True(FavorLedger.RecordFavor(ledger, "B", "A", 1, 11));

            Assert.Equal(2, FavorLedger.FavorBetween(ledger, "A", "B", 11));   // A 借给 B 两笔
            Assert.Equal(1, FavorLedger.FavorBetween(ledger, "B", "A", 11));   // B 借给 A 一笔
            Assert.Equal(1, FavorLedger.FavorBalance(ledger, "A", 11));        // A 净被欠 1
            Assert.Equal(-1, FavorLedger.FavorBalance(ledger, "B", 11));
        }

        [Fact]
        public void Self_favor_is_rejected()
        {
            var ledger = new List<PactFavorRecord>();
            Assert.False(FavorLedger.RecordFavor(ledger, "A", "A", 1, 10));
            Assert.Empty(ledger);
        }

        [Fact]
        public void Expired_records_are_ignored_by_aggregates_and_pruned()
        {
            var ledger = new List<PactFavorRecord>();
            FavorLedger.RecordFavor(ledger, "A", "B", 5, 0);
            int today = FavorLedger.FavorWindowDays + 1;

            Assert.Equal(0, FavorLedger.FavorBetween(ledger, "A", "B", today));
            Assert.Equal(1, FavorLedger.PruneExpired(ledger, today));
            Assert.Empty(ledger);
        }

        [Fact]
        public void Prune_caps_the_ledger_size()
        {
            var ledger = new List<PactFavorRecord>();
            for (int i = 0; i < FavorLedger.MaxRecordsPerLedger + 50; i++)
                FavorLedger.RecordFavor(ledger, "A", "B", 1, 10);

            FavorLedger.PruneExpired(ledger, 10);
            Assert.True(ledger.Count <= FavorLedger.MaxRecordsPerLedger, "惰性清理必须给账本设上限（防无限增长）");
        }

        [Fact]
        public void Betrayal_count_respects_the_window()
        {
            var betrayals = new List<PactBetrayalRecord>();
            Assert.True(FavorLedger.RecordBetrayal(betrayals, "A", 50));
            Assert.True(FavorLedger.RecordBetrayal(betrayals, "A", 60));
            Assert.True(FavorLedger.RecordBetrayal(betrayals, "B", 60));

            Assert.Equal(2, FavorLedger.BetrayalCount(betrayals, "A", 60));
            Assert.Equal(1, FavorLedger.BetrayalCount(betrayals, "B", 60));
            // 窗口是"每条记录各自算"：要全部过期，得从**最后一条**（60）再往后 720+1 天
            Assert.Equal(0, FavorLedger.BetrayalCount(betrayals, "A", 60 + FavorLedger.FavorWindowDays + 1));
            Assert.Equal(1, FavorLedger.BetrayalCount(betrayals, "A", 50 + FavorLedger.FavorWindowDays + 1));   // 60 那条仍在窗内
        }

        [Fact]
        public void Royal_favor_is_signed_and_aggregated()
        {
            var favors = new List<RoyalFavorRecord>();
            Assert.True(FavorLedger.RecordRoyalFavor(favors, "A", +2, 10));   // 封地赏
            Assert.True(FavorLedger.RecordRoyalFavor(favors, "A", -1, 11));   // 罚金夺
            Assert.False(FavorLedger.RecordRoyalFavor(favors, "A", 0, 12));   // 0 不入账

            Assert.Equal(1, FavorLedger.RoyalFavorOf(favors, "A", 12));
            Assert.Equal(0, FavorLedger.RoyalFavorOf(favors, "B", 12));
            Assert.Equal(-1, FavorLedger.RoyalFavorOf(favors, "A", 10 + FavorLedger.FavorWindowDays + 1));  // +2 过期，-1 仍在窗内
            Assert.Equal(0, FavorLedger.RoyalFavorOf(favors, "A", 11 + FavorLedger.FavorWindowDays + 1));
        }
    }

    /// <summary>派系距离（案二 §十 机制七）：**推导不存储** —— 纯函数、穷举可验。</summary>
    public class FactionRelationsTests
    {
        private static ClanFaction Faction(int pol, int mil, int eco)
            => new ClanFaction { StancePol = pol, StanceMil = mil, StanceEco = eco };

        [Fact]
        public void Distance_is_the_three_axis_manhattan_distance()
        {
            Assert.Equal(0, FactionRelations.Distance(Faction(1, -1, 0), Faction(1, -1, 0)));
            Assert.Equal(1, FactionRelations.Distance(Faction(0, 0, 0), Faction(1, 0, 0)));
            Assert.Equal(6, FactionRelations.Distance(Faction(-1, -1, -1), Faction(1, 1, 1)));
        }

        [Fact]
        public void Distance_stays_within_zero_and_six_for_every_legal_stance()
        {
            var values = new[] { -1, 0, 1 };
            foreach (var a1 in values) foreach (var b1 in values) foreach (var c1 in values)
            foreach (var a2 in values) foreach (var b2 in values) foreach (var c2 in values)
            {
                int d = FactionRelations.Distance(Faction(a1, b1, c1), Faction(a2, b2, c2));
                Assert.InRange(d, 0, 6);
            }
        }

        [Fact]
        public void Hostile_and_close_thresholds_are_exact()
        {
            // 敌对：≥ HostileDistance（4）；亲近：≤ CloseDistance（1）
            Assert.True(FactionRelations.AreHostile(Faction(-1, -1, -1), Faction(1, 1, 0)));     // 距离 5
            Assert.True(FactionRelations.AreHostile(Faction(-1, 0, 0), Faction(1, 1, 1)));       // 距离 4
            Assert.False(FactionRelations.AreHostile(Faction(-1, 0, 0), Faction(1, 1, 0)));      // 距离 3

            Assert.True(FactionRelations.AreClose(Faction(0, 0, 0), Faction(1, 0, 0)));          // 距离 1
            Assert.True(FactionRelations.AreClose(Faction(0, 0, 0), Faction(0, 0, 0)));          // 距离 0
            Assert.False(FactionRelations.AreClose(Faction(0, 0, 0), Faction(1, 1, 0)));         // 距离 2
        }

        [Fact]
        public void Null_faction_is_neutral()
        {
            Assert.Equal(0, FactionRelations.Distance(null, Faction(1, 1, 1)));
            Assert.False(FactionRelations.AreHostile(null, Faction(1, 1, 1)));
            Assert.False(FactionRelations.AreClose(Faction(0, 0, 0), null));
        }

        [Fact]
        public void Thresholds_are_ordered()
        {
            Assert.True(FactionRelations.CloseDistance < FactionRelations.HostileDistance);
        }
    }
}
