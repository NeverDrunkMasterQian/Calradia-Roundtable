using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 观测行为：每日记录各王国的决议、交战状态与动员兵力，写入 council_observe.log，
    /// 并通过战事状态 diff 自动打出 [宣战]/[议和] 行（标记 [MOD目标]），
    /// 用于对比 MOD 是否真的驱动了对决议目标的主动宣战。
    /// 独立于 council_debug.log，避免和三角指数诊断混在一起。
    /// </summary>
    public class RoundtableObserver : CampaignBehaviorBase
    {
        private int _day = 0;
        // 上一次各王国交战集合（kingdom.StringId -> 敌国 StringId 集合），用于 diff 战事变化
        private Dictionary<string, HashSet<string>> _prevWars = new Dictionary<string, HashSet<string>>();

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
        }

        public override void SyncData(IDataStore dataStore) { }

        /// <summary>
        /// 2026-09-11 审核修正：整体加一层异常兜底。
        /// 本方法挂在 `CampaignEvents.DailyTickEvent` 上，且与 `RoundtableBehavior` 的每日 tick 相反，
        /// 此前**完全没有 try/catch**——任一处实体访问异常（实体灭亡、读档半态、跨版本）都会从
        /// 每日事件里抛出，波及同一事件链上的其他监听者，且观测日志当天断档、无从排查。
        /// </summary>
        private void OnDailyTick()
        {
            try { DailyTickCore(); }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError($"[观测] 每日 tick 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        private void DailyTickCore()
        {
            _day++;
            int year = CampaignTime.Now.GetYear;
            var playerKingdom = Clan.PlayerClan?.Kingdom;

            // 计算当前各王国交战集合（按 StringId）
            var curWars = new Dictionary<string, HashSet<string>>();
            foreach (var kingdom in Kingdom.All)
            {
                var set = new HashSet<string>();
                foreach (var o in Kingdom.All)
                    if (o != kingdom && kingdom.IsAtWarWith(o))
                        set.Add(o.StringId);
                curWars[kingdom.StringId] = set;
            }

            var sb = new StringBuilder();
            // 「会话第N天」：_day 是本次开局/读档以来的会话计数，不是战役天数；
            // 纪元天数才是 CampaignTime 的绝对日（÷84 天/年 ≈ 年号），两者并列以免再被误读。
            sb.AppendLine($"[观测] 会话第{_day}天 年{year}（纪元第{RoundtableEngine.CurrentDay}天）");

            // 第1天只建基线，避免把读档时的既有交战误报成「新宣战」
            if (_day > 1)
            {
                var byId = Kingdom.All.ToDictionary(k => k.StringId, k => k);
                foreach (var kv in curWars)
                {
                    string kId = kv.Key;
                    var prev = _prevWars.TryGetValue(kId, out var p) ? p : new HashSet<string>();
                    if (!byId.TryGetValue(kId, out var k)) continue;
                    var res = RoundtableEngine.GetState(k)?.CurrentResolution;

                    foreach (var eId in kv.Value.Except(prev))
                    {
                        if (!byId.TryGetValue(eId, out var e)) continue;
                        string tag = (k == playerKingdom && res?.TargetKingdom != null && res.TargetKingdom.StringId == eId)
                            ? " [MOD目标]" : "";
                        sb.AppendLine($"  [宣战] {k.Name} → {e.Name}{tag}");
                    }
                    foreach (var eId in prev.Except(kv.Value))
                    {
                        if (!byId.TryGetValue(eId, out var e)) continue;
                        string tag = (k == playerKingdom && res?.TargetKingdom != null && res.TargetKingdom.StringId == eId)
                            ? " [MOD目标]" : "";
                        sb.AppendLine($"  [议和] {k.Name} ↔ {e.Name}{tag}");
                    }
                }
            }
            _prevWars = curWars;

            // 每日快照（各王国决议 / 交战 / 兵力）
            foreach (var kingdom in Kingdom.All)
            {
                var state = RoundtableEngine.GetState(kingdom);
                var res = state?.CurrentResolution;

                var enemies = Kingdom.All
                    .Where(o => o != kingdom && kingdom.IsAtWarWith(o))
                    .Select(o => o.Name.ToString())
                    .ToList();
                int warCount = enemies.Count;

                int armyCount = kingdom.Armies?.Count ?? 0;
                int partyCount = 0;
                int troops = 0;
                if (kingdom.Armies != null)
                {
                    foreach (var army in kingdom.Armies)
                    {
                        if (army.Parties == null) continue;
                        partyCount += army.Parties.Count;
                        foreach (var p in army.Parties)
                            troops += p.Party.NumberOfHealthyMembers;
                    }
                }

                string resStr = res != null
                    ? $"{Describe(res.Level)}→{res.TargetKingdom?.Name}"
                    : "无";

                sb.Append($"  {kingdom.Name} | 决议 {resStr} | 交战 {warCount}[{string.Join(",", enemies)}]"
                          + $" | 军团 {armyCount}支/队 {partyCount}/兵 {troops}");

                if (kingdom == playerKingdom && res != null && res.TargetKingdom != null)
                {
                    bool atWarWithTarget = kingdom.IsAtWarWith(res.TargetKingdom);
                    sb.Append($" | [MOD] 对目标宣战={(atWarWithTarget ? "是" : "否")}");
                }
                sb.AppendLine();
            }

            RoundtableDiagnostics.LogObserve(sb.ToString());

            // ㊲ 配套探针（2026-09-21）：每日顺带看一眼世界状态里还有没有
            // 「队长为空」的领主队伍 / 军团 —— 那是百科英雄页崩溃
            // （原版 HeroHelper.GetLastSeenText 空引用）的**根因状态**。
            // 与上面的快照互相独立：只在缺口出现 / 消失时各留一行，不重复刷。
            NullLeaderProbe.DailyScan();
        }

        /// <summary>
        /// 档位显示名。2026-09-13 批次 2a：此前与 <see cref="DraftGenerator.NameOf"/> 各硬编码一份中文档位名
        /// （改一处漏一处，违反"单一数据源"）；现统一取 <see cref="Localizer"/> 的 `level_*` 键，本方法只做枚举→键映射。
        /// </summary>
        private static string Describe(MobilizationLevel l) => l switch
        {
            MobilizationLevel.Build => Localizer.Get("level_build"),
            MobilizationLevel.Defend => Localizer.Get("level_defend"),
            MobilizationLevel.Harass => Localizer.Get("level_harass"),
            MobilizationLevel.Raid => Localizer.Get("level_raid"),
            MobilizationLevel.Expedition => Localizer.Get("level_expedition"),
            MobilizationLevel.GreatExpedition => Localizer.Get("level_great_expedition"),
            _ => l.ToString()
        };
    }
}
