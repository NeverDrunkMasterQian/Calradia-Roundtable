using System;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 事件广播层：本 MOD 只广播，不处理下游（内战/审判/剧情）。
    /// 其他 MOD 监听这些事件实现解耦。设计依据：蓝图 §4.4、§7。
    /// </summary>
    public static class RoundtableEvents
    {
        // 叛国预警（不忠值 >= 5）
        public static event Action<Kingdom, Clan, float> OnTreasonDetected;

        // 国家精神变化（月度广播）
        public static event Action<Kingdom, float, float> OnNationalSpiritChanged;

        // 圆桌会议决议通过
        public static event Action<Kingdom, StrategicResolution> OnResolutionPassed;

        // 私人行为触发（烧村/伏击/私盟等）
        public static event Action<Clan, PrivateActionType, object> OnPrivateAction;

        internal static void RaiseTreasonDetected(Kingdom k, Clan c, float score)
            => OnTreasonDetected?.Invoke(k, c, score);

        internal static void RaiseNationalSpiritChanged(Kingdom k, float oldV, float newV)
            => OnNationalSpiritChanged?.Invoke(k, oldV, newV);

        internal static void RaiseResolutionPassed(Kingdom k, StrategicResolution r)
            => OnResolutionPassed?.Invoke(k, r);

        internal static void RaisePrivateAction(Clan c, PrivateActionType t, object target)
            => OnPrivateAction?.Invoke(c, t, target);
    }
}
