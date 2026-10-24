using System.Collections.Generic;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **立族"每族终身一次"的计数口径**（2026-10-25 用户口径：每个家族只允许一次立族）。
    ///
    /// 为什么单列一个文件：这条规则的三道口（提议 / 受理复检 / 执行）都建立在两个**账本查询**上——
    /// `ClanFoundationRegistry.CountFoundingsBySource`（已立过几次）与
    /// `ClanMotionRegistry.HasPendingFrom`（是否已有一条在路上）。
    /// 它们都是纯数据查询、不碰游戏对象，故可在游戏外直接跑（不像 `ClanFoundationEngine` 的其余部分要 DefaultTraits）。
    ///
    /// ⚠️ 两个仓库都是**全局静态状态**：每个用例都在 finally 里恢复原快照，避免污染同进程的其它用例。
    /// </summary>
    public class ClanFoundationLimitTests
    {
        [Fact]
        public void Max_foundings_per_source_clan_is_one()
        {
            // 口径本身（用户 2026-10-25："每个家族只允许一次立族"）——改它是一次玩法变更，必须显式。
            Assert.Equal(1, ClanFoundationEngine.MaxFoundingsPerSourceClan);
        }

        [Fact]
        public void Foundings_are_counted_per_source_clan_only()
        {
            var saved = ClanFoundationRegistry.Snapshot();
            try
            {
                ClanFoundationRegistry.ApplySnapshot(new List<ClanFoundationRecord>
                {
                    new ClanFoundationRecord { NewClanId = "c1", SourceClanId = "srcA" },
                    new ClanFoundationRecord { NewClanId = "c2", SourceClanId = "srcA" },
                    new ClanFoundationRecord { NewClanId = "c3", SourceClanId = "srcB" },
                    new ClanFoundationRecord { NewClanId = "c4", SourceClanId = "" },
                    null,
                });

                // 同一源家族立过几次就数几次（上限判据在引擎侧做 >= 比较）
                Assert.Equal(2, ClanFoundationRegistry.CountFoundingsBySource("srcA"));
                Assert.Equal(1, ClanFoundationRegistry.CountFoundingsBySource("srcB"));
                Assert.Equal(0, ClanFoundationRegistry.CountFoundingsBySource("srcC"));
                // 空 / null 一律 0（旧档里字段缺失 = 不计入，绝不误限）
                Assert.Equal(0, ClanFoundationRegistry.CountFoundingsBySource(""));
                Assert.Equal(0, ClanFoundationRegistry.CountFoundingsBySource(null));
            }
            finally
            {
                ClanFoundationRegistry.ApplySnapshot(saved);
            }
        }

        [Fact]
        public void Pending_motion_query_is_per_source_and_ignores_decided_ones()
        {
            var saved = ClanMotionRegistry.Snapshot();
            try
            {
                ClanMotionRegistry.ApplySnapshot(new List<ClanMotionRecord>
                {
                    new ClanMotionRecord { Id = "m1", SourceClanId = "srcA", Status = ClanMotionStatus.Pending },
                    new ClanMotionRecord { Id = "m2", SourceClanId = "srcB", Status = ClanMotionStatus.Approved },
                    new ClanMotionRecord { Id = "m3", SourceClanId = "srcB", Status = ClanMotionStatus.Rejected },
                    new ClanMotionRecord { Id = "m4", SourceClanId = "srcB", Status = ClanMotionStatus.Expired },
                    new ClanMotionRecord { Id = "m5", SourceClanId = "", Status = ClanMotionStatus.Pending },
                    null,
                });

                Assert.True(ClanMotionRegistry.HasPendingFrom("srcA"));
                // 已批 / 已否决 / 已过期都不占名额（族中可重新议论，§3.5 不设冷却）
                Assert.False(ClanMotionRegistry.HasPendingFrom("srcB"));
                Assert.False(ClanMotionRegistry.HasPendingFrom("srcC"));
                Assert.False(ClanMotionRegistry.HasPendingFrom(""));
                Assert.False(ClanMotionRegistry.HasPendingFrom(null));
            }
            finally
            {
                ClanMotionRegistry.ApplySnapshot(saved);
            }
        }
    }
}
