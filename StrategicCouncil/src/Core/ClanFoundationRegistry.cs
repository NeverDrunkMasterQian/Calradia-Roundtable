using System;
using System.Collections.Generic;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 立族记录的**内存仓库**（2026-09-21 · P3b）——与 <see cref="ClanMotionRegistry"/> 同规：
    /// 把唯一那份状态单独放出来，让 <see cref="ClanFoundationEngine"/> 保住"纯逻辑、禁持状态"的红线。
    ///
    /// **用途只有两个**：
    ///   · **事后追溯**——出问题时能查"这个家族是怎么来的、带了谁、注入了谁、给了哪块地"；
    ///   · **验收读数**——§8.2 要查成立那一刻的 `Tier` / 成年成员数 / 封地归属，
    ///     而这些在成立之后会随世界演化（§4.5 注明 `AddRenown` 跨档会抬 Tier），故必须当场记下。
    ///
    /// **不参与任何判定**：没有任何逻辑读它来做决定（它只是账本）。故读档恢复失败也无害——
    /// 与动议（会驱动审批界面）的性质**完全不同**。
    /// </summary>
    public static class ClanFoundationRegistry
    {
        private static readonly List<ClanFoundationRecord> Records = new List<ClanFoundationRecord>();

        /// <summary>全部记录（只读视图）。</summary>
        public static IReadOnlyList<ClanFoundationRecord> All => Records;

        /// <summary>记一笔（<see cref="ClanFoundationEngine.Found"/> 走完装配序列后调用）。</summary>
        public static void Add(ClanFoundationRecord record)
        {
            if (record != null) Records.Add(record);
        }

        /// <summary>按新家族 `StringId` 查记录（追溯用）。</summary>
        public static ClanFoundationRecord FindByClan(string clanId)
        {
            if (string.IsNullOrEmpty(clanId)) return null;
            foreach (var r in Records)
                if (r != null && r.NewClanId == clanId) return r;
            return null;
        }

        /// <summary>落盘出口（唯一）。</summary>
        public static List<ClanFoundationRecord> Snapshot() => new List<ClanFoundationRecord>(Records);

        /// <summary>读档出口（唯一）——**整体替换**，不做增量合并。</summary>
        public static void ApplySnapshot(List<ClanFoundationRecord> list)
        {
            Records.Clear();
            if (list != null)
                foreach (var r in list)
                    if (r != null) Records.Add(r);
        }

        /// <summary>清空（战役重开用）。</summary>
        public static void Clear() => Records.Clear();
    }
}
