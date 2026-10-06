using System;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **派系之间的推导关系**（**2026-10-02 第 0 批地基**；案二 §十 机制七的实现处）。
    ///
    /// 案二原话：**三轴曼哈顿距离推导敌对，零新存档字段**——派级三轴（`ClanFaction.StancePol/StanceMil/StanceEco`，
    /// 每轴 −1/0/+1）已随档，故距离**运行期现算、不持久化**（读档可复现；符合"派生型状态重算不存"的既定取舍）。
    ///
    /// ⚠️ **本类是"派系距离"的唯一实现处**（案二 §十五）：协防（§四）、角逐规则链（§七）将来都调它，
    ///   **不得各写一份**（否则"敌对"在两处会有两种含义）。
    /// ⚠️ **派系敌对 ≠ 家族死对头**：前者是**阵营立场**（随立场漂移可翻转），后者是既有家族级判据
    ///   （`RoundtableEngine.AreRivals`，照旧不动）——两者在调用点各自成层，不合并。
    ///
    /// 缓存：案二说"缓存 3 日，对齐派系判定降频"。**本批不实现缓存**——距离是 3 次减法，
    /// 先实测再决定要不要缓存（避免过早优化把纯函数变成有状态的东西）。
    /// </summary>
    public static class FactionRelations
    {
        /// <summary>曼哈顿距离 ≥ 此值 ⇒ **敌对**（案二 §十：三轴各 −1/0/+1 ⇒ 距离域 0~6，4 = "两轴反向"起）。</summary>
        public const int HostileDistance = 4;

        /// <summary>曼哈顿距离 ≤ 此值 ⇒ **亲近**（第一版**仅显示**，无机制效果——案二 §十）。</summary>
        public const int CloseDistance = 1;

        /// <summary>三轴曼哈顿距离（0~6）。任一为 null ⇒ 返回 0（"无派系"不构成敌对，与案二"无盟无派"口径一致）。</summary>
        public static int Distance(ClanFaction a, ClanFaction b)
        {
            if (a == null || b == null) return 0;

            return Math.Abs(a.StancePol - b.StancePol)
                 + Math.Abs(a.StanceMil - b.StanceMil)
                 + Math.Abs(a.StanceEco - b.StanceEco);
        }

        /// <summary>是否敌对（距离 ≥ <see cref="HostileDistance"/>）。</summary>
        public static bool AreHostile(ClanFaction a, ClanFaction b)
            => a != null && b != null && Distance(a, b) >= HostileDistance;

        /// <summary>是否亲近（距离 ≤ <see cref="CloseDistance"/>；第一版仅用于显示）。</summary>
        // ── 3 日缓存（案二 §十 · 2026-10-03 补齐）────────────────────────────────
        // **用途受限：只给"显示"**。敌对判定（`AreHostile`）一律走实时 ——
        // 否则做媒和解改完立场，玩家要等 3 天才看见变化（本缓存到期才刷新）。
        private static System.Collections.Generic.Dictionary<string, int> _distCache;
        private static int _distCacheDay = -1;

        /// <summary>`Distance` 的 **3 日缓存版**（案二 §十 原话"缓存 3 日"；键含两端家族 ⇒ 无碰撞）。</summary>
        public static int DistanceCached(ClanFaction a, ClanFaction b)
        {
            if (a == null || b == null) return 0;
            string x = a.LeaderClanId ?? "?", y = b.LeaderClanId ?? "?";
            string key = string.CompareOrdinal(x, y) <= 0 ? x + "|" + y : y + "|" + x;
            int today = RoundtableEngine.CurrentDay;
            if (_distCache == null || today - _distCacheDay >= 3)
            {
                _distCache = new System.Collections.Generic.Dictionary<string, int>();
                _distCacheDay = today;
            }
            if (_distCache.TryGetValue(key, out int d)) return d;
            d = Distance(a, b);
            _distCache[key] = d;
            return d;
        }

        public static bool AreClose(ClanFaction a, ClanFaction b)
            => a != null && b != null && Distance(a, b) <= CloseDistance;

        /// <summary>
        /// 换局/读档复位（**2026-10-06 字段闭合批**：本缓存此前**不在会话重置里** ⇒ 旧局的派系距离会带进新局）。
        /// 缓存键是"两端**领袖家族 id**"：换局后这些 id 指向的派系已换人/换立场，清空与"日切"同效。
        /// </summary>
        public static void ResetSessionStatics()
        {
            _distCache = null;
            _distCacheDay = -1;
        }
    }
}
