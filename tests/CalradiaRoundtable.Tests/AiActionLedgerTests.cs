using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **AI 动作频控的持久化账**（2026-10-03 用户："这个需要持久化"）：
    /// 无记录 ⇒ 到期；未到期 ⇒ 拦；同 (国, 动作) 覆盖不新增行；国/动作互相隔离。
    /// </summary>
    public class AiActionLedgerTests
    {
        private static List<AiActionRecord> Rows(params AiActionRecord[] rows) => new List<AiActionRecord>(rows);

        [Fact]
        public void No_record_means_due()
            => Assert.True(AiActionLedger.IsDue(Rows(), "k1", AiActionLedger.Dowry, 100, 720));

        [Fact]
        public void Within_interval_is_not_due()
            => Assert.False(AiActionLedger.IsDue(
                Rows(new AiActionRecord { KingdomId = "k1", Action = AiActionLedger.Dowry, Day = 100 }), "k1", AiActionLedger.Dowry, 500, 720));

        [Fact]
        public void Exactly_at_interval_is_due()
            => Assert.True(AiActionLedger.IsDue(
                Rows(new AiActionRecord { KingdomId = "k1", Action = AiActionLedger.Dowry, Day = 100 }), "k1", AiActionLedger.Dowry, 820, 720));

        [Fact]
        public void Kingdom_and_action_are_isolated()
        {
            var rows = Rows(new AiActionRecord { KingdomId = "k1", Action = AiActionLedger.Dowry, Day = 100 });
            Assert.True(AiActionLedger.IsDue(rows, "k2", AiActionLedger.Dowry, 101, 720));       // 别国不受影响
            Assert.True(AiActionLedger.IsDue(rows, "k1", AiActionLedger.Matchmake, 101, 90));    // 别动作不受影响
        }

        [Fact]
        public void Note_overwrites_instead_of_appending()
        {
            var rows = Rows();
            AiActionLedger.Note(rows, "k1", AiActionLedger.Dowry, 100);
            AiActionLedger.Note(rows, "k1", AiActionLedger.Dowry, 900);
            Assert.Single(rows);
            Assert.Equal(900, AiActionLedger.LastDay(rows, "k1", AiActionLedger.Dowry));
        }

        [Fact]
        public void Last_day_is_minus_one_when_missing()
            => Assert.Equal(-1, AiActionLedger.LastDay(Rows(), "k1", AiActionLedger.Dowry));

        [Fact]
        public void Prune_drops_malformed_rows()
        {
            var rows = Rows(null, new AiActionRecord { KingdomId = "", Action = "x", Day = 1 },
                new AiActionRecord { KingdomId = "k1", Action = AiActionLedger.Matchmake, Day = 5 });
            AiActionLedger.Prune(rows);
            Assert.Single(rows);
            Assert.Equal("k1", rows[0].KingdomId);
        }

        [Fact]
        public void Null_list_is_tolerated()
        {
            Assert.True(AiActionLedger.IsDue(null, "k1", AiActionLedger.Dowry, 10, 720));
            AiActionLedger.Note(null, "k1", AiActionLedger.Dowry, 10);   // 不抛
        }
    }
}
