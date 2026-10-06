using System.Collections.Generic;
using CalradiaRoundtable.Core.Save;
using CalradiaRoundtable.Models;
using Xunit;

namespace CalradiaRoundtable.Tests
{
    /// <summary>
    /// **镜像直拷助手**（`SnapshotMirror`，**2026-10-06 批 2 第 1b 步**）的回归网。
    ///
    /// 为什么值得单测：它将来要接进**存档路径**（`BuildSnapshot` / `ApplySnapshot`）。那对方法漏一个字段
    /// **不报错**、只表现为"读档后静默失效"（P0-1/2/4 的成因），而游戏里极难复现 ⇒ 在这里用**纯内存对象**
    /// 把四条边界钉死：① 同名同型双向搬；② 列表空值兜底；③ 名字/类型对不上**一律不碰**；④ 搬运数可数。
    /// </summary>
    public class SnapshotMirrorTests
    {
        // ── 合成的一对类型：用来把"判据边界"测死（不依赖真实模型将来怎么改）──────────────
        private class FakeDto
        {
            public int A { get; set; }
            public string B { get; set; }
            public List<string> C { get; set; }
            public int OnlyInDto { get; set; }
            public int TypeClash { get; set; }        // 运行期那边是 float ⇒ 必须跳过
            public string NoSetter => "x";            // 只读 ⇒ 必须跳过（连碰都不碰）
        }

        private class FakeState
        {
            public int A { get; set; }
            public string B { get; set; }
            public List<string> C { get; set; }
            public float TypeClash { get; set; }
            public string OnlyInState { get; set; }
        }

        [Fact]
        public void 同名同型_双向直拷()
        {
            var state = new FakeState { A = 7, B = "hi", TypeClash = 1.5f, OnlyInState = "s" };
            var dto = new FakeDto { A = 0, B = null, OnlyInDto = 42, TypeClash = 99 };

            int moved = SnapshotMirror.CopyToDto(state, dto);

            Assert.Equal(7, dto.A);
            Assert.Equal("hi", dto.B);
            Assert.Equal(3, moved);                       // A ＋ B ＋ C（源 null ⇒ 搬成空表，见下条测试）
            Assert.Equal(42, dto.OnlyInDto);              // DTO 独有 ⇒ 不动
            Assert.Equal(99, dto.TypeClash);              // 同名异型 ⇒ 不动
        }

        [Fact]
        public void 读档方向_也按同名同型()
        {
            var dto = new FakeDto { A = 5, B = "back", C = new List<string> { "x" } };
            var state = new FakeState { A = 0, B = null, OnlyInState = "keep" };

            int moved = SnapshotMirror.CopyToState(dto, state);

            Assert.Equal(5, state.A);
            Assert.Equal("back", state.B);
            Assert.NotNull(state.C);
            Assert.Single(state.C);
            Assert.Equal("keep", state.OnlyInState);      // 运行期独有 ⇒ 不动
            Assert.Equal(3, moved);                       // A / B / C
        }

        [Fact]
        public void 列表空值_落空表而不是null()
        {
            var state = new FakeState { A = 1, C = null };
            var dto = new FakeDto { C = new List<string> { "stale" } };

            SnapshotMirror.CopyToDto(state, dto);

            Assert.NotNull(dto.C);
            Assert.Empty(dto.C);                          // 既不是 null，也不是旧的脏内容

            var dto2 = new FakeDto { C = null };
            var state2 = new FakeState { C = new List<string> { "stale" } };
            SnapshotMirror.CopyToState(dto2, state2);
            Assert.NotNull(state2.C);
            Assert.Empty(state2.C);
        }

        [Fact]
        public void 空对象_不炸且零搬运()
        {
            Assert.Equal(0, SnapshotMirror.CopyToDto(null, new FakeDto()));
            Assert.Equal(0, SnapshotMirror.CopyToDto(new FakeState(), null));
        }

        [Fact]
        public void 真实类型_同名同型的字段确实被搬()
        {
            // 用**真**模型跑一遍（不碰任何游戏对象）：只断言"某些确定同名同型的字段"搬到了
            var state = new KingdomState { WarFatigue = 3.25f, CouncilDay = 123 };
            var dto = new RoundtableSaveState();

            int moved = SnapshotMirror.CopyToDto(state, dto);

            Assert.True(moved > 0, "真实类型之间至少应搬动一个字段（同名同型的那批）");
            Assert.Equal(3.25f, dto.WarFatigue);
            Assert.Equal(123, dto.CouncilDay);
            Assert.NotNull(dto.ObedienceRecords);          // 列表兜底：空表而非 null
            Assert.Empty(dto.ObedienceRecords);
        }
    }
}
