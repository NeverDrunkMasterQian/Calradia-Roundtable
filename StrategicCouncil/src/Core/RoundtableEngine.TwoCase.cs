using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **两案（私盟与派系 / 王恩与赐婚）新增的引擎侧助手**（**2026-10-02 第 2 批**起）。
    ///
    /// 为什么另开一个 partial 文件：`RoundtableEngine` 早已是 `partial`（Council / ClanPolitics / Indices / Targeting / Government），
    /// 新机制的工具方法集中在这里**不动既有文件**，批与批之间互不干扰。
    /// </summary>
    public static partial class RoundtableEngine
    {
        /// <summary>
        /// **派系影响力**＝成员家族影响力之和（每家族下限 1）。
        ///
        /// 口径与政体改革的 `ReformBlockReason` **逐字相同** —— 那是"派系真的能挡住国策"的既有判据。
        /// **2026-10-02 用户拍板"收口"**：`ReformBlockReason` 已改为调用本方法，同一口径从此**只有一处实现**。
        /// </summary>
        public static float FactionInfluenceSum(ClanFaction f)
        {
            if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) return 0f;

            float w = 0f;
            foreach (var id in f.MemberClanIds)
            {
                var c = Clan.All.FirstOrDefault(x => x?.StringId == id);
                if (c != null) w += Math.Max(1f, c.Influence);
            }
            return w;
        }

        /// <summary>派系的显示名：取领袖家族名；解析不到时回落为 `派系#序号`（日志可读性优先）。</summary>
        public static string FactionLabel(ClanFaction f, int index)
        {
            var leader = f == null ? null : Clan.All.FirstOrDefault(x => x?.StringId == f.LeaderClanId);
            return leader?.Name?.ToString() ?? (f?.LeaderClanId ?? ("派系#" + index));
        }

        /// <summary>
        /// 把"派系层"翻译成纯计票函数的输入（`FactionVote.Tally`），并产出：
        /// · <paramref name="lines"/>：**逐派读数**（写日志用）`<派名> 支持/反对/弃权 影响力 X`；
        /// · <paramref name="opposingClanIds"/>：**投反对的派系之成员家族 id**（"照推的代价"按家族记账用）。
        /// </summary>
        public static FactionVote.Result TallyFactionVote(KingdomState state, int direction,
            out List<string> lines, out List<string> opposingClanIds)
        {
            lines = new List<string>();
            opposingClanIds = new List<string>();
            if (state?.Factions == null) return new FactionVote.Result();

            var stances = new List<int>();
            var weights = new List<float>();

            for (int i = 0; i < state.Factions.Count; i++)
            {
                var f = state.Factions[i];
                float w = FactionInfluenceSum(f);
                if (w <= 0f) continue;

                stances.Add(f.StancePol);
                weights.Add(w);

                int side = f.StancePol * direction;
                string stance = side > 0 ? "支持" : side < 0 ? "反对" : "弃权";
                lines.Add($"{FactionLabel(f, i + 1)} {stance} 影响力 {w:F0}");

                if (side < 0 && f.MemberClanIds != null) opposingClanIds.AddRange(f.MemberClanIds);
            }

            return FactionVote.Tally(stances.ToArray(), weights.ToArray(), direction);
        }
    }
}
