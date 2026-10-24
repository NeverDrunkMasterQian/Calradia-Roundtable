using System;
using System.Collections.Generic;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 立族记录的**内存仓库**（2026-09-21 · P3b）——与 <see cref="ClanMotionRegistry"/> 同规：
    /// 把唯一那份状态单独放出来，让 <see cref="ClanFoundationEngine"/> 保住"纯逻辑、禁持状态"的红线。
    ///
    /// **用途**：
    ///   · **事后追溯**——出问题时能查"这个家族是怎么来的、带了谁、注入了谁、给了哪块地"；
    ///   · **验收读数**——§8.2 要查成立那一刻的 `Tier` / 成年成员数 / 封地归属，
    ///     而这些在成立之后会随世界演化（§4.5 注明 `AddRenown` 跨档会抬 Tier），故必须当场记下；
    ///   · **立族终身一次的计数源**（**2026-10-25 用户口径**）——`CountFoundingsBySource` 是
    ///     "每个家族只准立一次"判据的**唯一数据源**（`ClanFoundationEngine.HasReachedFoundLimit`）。
    ///
    /// ⚠️ **它不再只是账本**：上面第三条意味着**读档恢复失败会让上限失效**（老档被当成"没立过"）。
    ///    这是可接受的降级（不会坏档，只会在极端情况下多出一次立族），但改这里时必须知道它已参与判定。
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

        /// <summary>
        /// **某家族作为源家族已成功立族的次数**（**2026-10-25 用户口径**：每个家族只允许一次立族）。
        ///
        /// 口径：只看 `SourceClanId`（B 路径 = 玩家家族；A 路径 = 被分家的原家族），
        /// **不看 `NewClanId`**——那是"这一家是别人分出来的"，与"这家自己还能不能再分"无关。
        /// ⚠️ 旧档里的记录同样计入（字段自 2026-09-21 起就有）⇒ 上限**对老档追溯生效**。
        /// </summary>
        public static int CountFoundingsBySource(string sourceClanId)
        {
            if (string.IsNullOrEmpty(sourceClanId)) return 0;
            int n = 0;
            foreach (var r in Records)
                if (r != null && r.SourceClanId == sourceClanId) n++;
            return n;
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
