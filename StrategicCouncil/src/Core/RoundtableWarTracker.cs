using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 战况追踪器：每日快照各王国的交战集合，通过 diff 得出「新开战线」与「结束战线」。
    ///
    /// 存在理由：圆桌会议的触发点从"定期会期"改为"战况变化"后，需要一份可靠的战况变化来源。
    /// 之所以用每日快照 diff 而非在 Kingdom.DeclareWar/MakePeace 上挂 Harmony Patch：
    /// 二者是 IFaction 的显式接口实现，Harmony 在 Kingdom 上按名字找不到对应方法
    /// （会报 "Patching exception in method null"，见 WarObservePatch 注释）。
    /// 每日 diff 已被 RoundtableObserver 长期验证可行，且天然把同一天内的多次宣战合并为一次事件，
    /// 顺带避免了"一天里连开数场圆桌会议"的刷屏。
    ///
    /// 代价是变化最多延迟一天才被感知——这恰恰符合"宣战后次日召开御前会议"的节奏，是可接受的。
    ///
    /// 按变更案 §7.1 的选择性持久化取舍，本快照不在持久化范围内。
    /// 因此读档后首次 diff 只建基线、不报变化：否则会把读档时既有的全部战线
    /// 误判成"新宣战"，导致一读档所有王国集体开会。
    /// </summary>
    public static class RoundtableWarTracker
    {
        // 上次快照：kingdom.StringId -> 敌国 StringId 集合
        private static Dictionary<string, HashSet<string>> _prev;

        /// <summary>清空快照（新开战局/读档时调用），避免跨战局把旧战况当成变化。</summary>
        public static void Reset() => _prev = null;

        /// <summary>
        /// 计算战况变化：
        /// <paramref name="opened"/> 新开战线（王国 -> 新增敌国列表）；
        /// <paramref name="ended"/> 结束战线（王国 -> 已停战敌国列表）。
        /// 首帧（无基线）时两者均为空，仅建立基线。
        /// </summary>
        public static void TakeDiff(
            out Dictionary<string, List<Kingdom>> opened,
            out Dictionary<string, List<Kingdom>> ended)
        {
            opened = new Dictionary<string, List<Kingdom>>();
            ended = new Dictionary<string, List<Kingdom>>();

            var current = Snapshot();

            if (_prev == null)
            {
                _prev = current;
                return;
            }

            // 按 StringId 反查 Kingdom 对象：快照只存 StringId，出参需要实体供决议选目标
            var byId = Kingdom.All.ToDictionary(k => k.StringId, k => k);

            foreach (var pair in current)
            {
                var prevSet = _prev.TryGetValue(pair.Key, out var p) ? p : EmptySet;
                if (!byId.TryGetValue(pair.Key, out var kingdom)) continue;

                foreach (var enemyId in pair.Value.Except(prevSet))
                {
                    if (byId.TryGetValue(enemyId, out var enemy))
                        Add(opened, pair.Key, kingdom, enemy);
                }

                foreach (var enemyId in prevSet.Except(pair.Value))
                {
                    if (byId.TryGetValue(enemyId, out var enemy))
                        Add(ended, pair.Key, kingdom, enemy);
                }
            }

            _prev = current;
        }

        /// <summary>当前各王国的交战集合快照（按 StringId）。</summary>
        public static Dictionary<string, HashSet<string>> Snapshot()
        {
            var snapshot = new Dictionary<string, HashSet<string>>();
            var all = Kingdom.All.ToList();

            foreach (var kingdom in all)
            {
                var set = new HashSet<string>();
                foreach (var other in all)
                {
                    if (other == kingdom) continue;
                    if (kingdom.IsAtWarWith(other)) set.Add(other.StringId);
                }
                snapshot[kingdom.StringId] = set;
            }

            return snapshot;
        }

        private static readonly HashSet<string> EmptySet = new HashSet<string>();

        private static void Add(
            Dictionary<string, List<Kingdom>> dict, string key, Kingdom kingdom, Kingdom enemy)
        {
            // 出参直接给 Kingdom 实体：决议需要它作为进攻方向，调用方无需再反查
            if (!dict.TryGetValue(key, out var list))
            {
                list = new List<Kingdom>();
                dict[key] = list;
            }
            if (!list.Contains(enemy)) list.Add(enemy);
        }
    }
}
