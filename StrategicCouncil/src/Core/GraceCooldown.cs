using System.Collections.Generic;
using System.Linq;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>恩典的选项键（与 <see cref="GraceRecord.Kind"/> 同源，避免散落的字符串字面量）。</summary>
    public static class GraceKinds
    {
        public const string Pardon = "pardon";
        public const string RewardGold = "reward_gold";
        public const string RewardFief = "reward_fief";
        public const string RewardItem = "reward_item";
        public const string SeizeFine = "seize_fine";
        public const string SeizeFief = "seize_fief";
        public const string SeizeGear = "seize_gear";

        /// <summary>
        /// **赏赐组的"组前缀"**（＝三个具体键 `reward_gold / reward_fief / reward_item` 的公共前缀）。
        ///
        /// ⚠️ **它不是合法的 `GraceRecord.Kind` 值** —— 只是"指代三键一组"的记号：界面
        /// （`GraceUI.ShowTargets(kingdom, kind)`）用它展开成三行；"同对象同选项"冷却仍**按具体键逐一比较**。
        /// **2026-10-06 批 1b-3**：原先这是 `GraceUI` 里的一份私有常量（`KindReward`），与 `Seize` 那份同形散在两处；
        /// 现把**整个键空间**（7 个具体键 ＋ 2 个组前缀）收在本类 ⇒ "加一个恩典选项要改哪几处"有唯一答案。
        /// </summary>
        public const string RewardGroup = "reward";

        /// <summary>
        /// **褫夺组的"组前缀"**（＝三个具体键 `seize_fine / seize_fief / seize_gear` 的公共前缀）。
        /// ⚠️ 同上：**不是合法 `Kind` 值**，只是组记号（勿写进 `GraceRecord.Kind`）。
        /// </summary>
        public const string SeizeGroup = "seize";

        // ⚠️ **2026-10-06 字段闭合批（删项）**：原有两个"载体归属"分类函数
        //   `IsReward(kind)`／`IsSeize(kind)`（赏赐三键 / 褫夺三键）**全仓零调用点** ——
        //   周限与"同对象同选项"的判据实际按**具体键**（`GraceKinds.RewardGold` 等）直接比较，未走分类。
        //   留着会让"赦/赏/夺三档"看起来已经落地成结构，实际没有 ⇒ 删除（要分档时按枚举重做，见批 3 计划）。
    }

    /// <summary>
    /// **恩典频控**（案一《王恩与皇室赐婚》§四.3、§十三.3）—— **纯函数**，只吃流水表（可单测）。
    ///
    /// 三条纪律：① **同一对象 + 同一选项** 冷却 **180 天**；② **赏赐-资金 每周（7 天）≤1 次**（全王国计数，
    /// 不限对象）；③ **物品赏赐的关系增益单次封顶 +5**（防"搬空库存刷关系"，由 `GraceEngine` 执行时钳）。
    /// </summary>
    public static class GraceCooldown
    {
        /// <summary>同对象同选项的冷却窗口（天）。</summary>
        public const int SameTargetDays = 180;

        /// <summary>赏赐-资金的周期窗口（天，即"每周"）。</summary>
        public const int RewardPeriodDays = 7;

        /// <summary>周期内允许的赏赐-资金次数上限。</summary>
        public const int RewardPeriodMax = 1;

        /// <summary>物品赏赐：单次关系增益封顶（案一 §四表"封顶 +5"）。</summary>
        public const int ItemRelationCap = 5;

        /// <summary>同对象同选项是否在冷却内（`lastDay` 为 0／未记录 ⇒ 不在冷却）。</summary>
        public static bool KindOnCooldown(IEnumerable<GraceRecord> log, string clanId, string kind, int today)
            => log != null && log.Any(r => r != null && r.ClanId == clanId && r.Kind == kind
                                           && r.Day > 0 && today - r.Day < SameTargetDays);

        /// <summary>某选项在窗口内（不限对象）出现过几次。</summary>
        public static int CountSince(IEnumerable<GraceRecord> log, string kind, int today, int windowDays)
            => log == null
                ? 0
                : log.Count(r => r != null && r.Kind == kind && r.Day > 0 && today - r.Day < windowDays);

        /// <summary>赏赐-资金的周限是否已满（每周 ≤1）。</summary>
        public static bool RewardWeekFull(IEnumerable<GraceRecord> log, int today)
            => CountSince(log, GraceKinds.RewardGold, today, RewardPeriodDays) >= RewardPeriodMax;

        /// <summary>某对象是否在窗口内被"赏过任意载体"（AI 恩典频率控制用）。</summary>
        public static bool AnyGraceFor(IEnumerable<GraceRecord> log, string clanId, int today, int windowDays)
            => log != null && log.Any(r => r != null && r.ClanId == clanId && r.Day > 0 && today - r.Day < windowDays);

        /// <summary>窗口外的记录惰性清理（写盘前调用，保持流水表不膨胀）。</summary>
        public static void Prune(List<GraceRecord> log, int today, int keepDays = SameTargetDays)
        {
            if (log == null || log.Count == 0) return;
            log.RemoveAll(r => r == null || r.Day <= 0 || today - r.Day >= keepDays);
        }
    }
}
