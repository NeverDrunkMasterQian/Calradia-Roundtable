using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 3 注入层共享辅助：从派对/阵营拿到其王国圆桌会议决议，并判断进攻性。
    /// 所有 Patch 都经此处取决议，且全程 try/catch 兜底——任一 API 异常都退回原版 AI，绝不拖崩游戏。
    /// </summary>
    internal static class PatchHelpers
    {
        /// <summary>
        /// ExplainedNumber 的"来源标签"**单一实例**（**2026-10-06 全量审核 · 性能批 A2**）：
        /// 原先每个补丁每次命中都 `new TextObject(ModName)` —— 这些方法（队伍规模、招募费用、伤兵恢复、刷新概率）
        /// 在 UI 循环与每日遍历里被反复调用，一个**常量标签**每次分配一次纯属浪费；标签只读，全局复用一个即可。
        /// </summary>
        internal static readonly TextObject ExplanationSource = new TextObject(RoundtableConstants.ModName);

        /// <summary>
        /// 取某阵营（须为王国）的当前战略决议；非王国、无决议、**或 MOD 总开关关闭**时返回 null。
        ///
        /// ⚠️ **2026-10-06 全量审核（登记项 5）**：这里现在是**全补丁唯一的开关快路径** ——
        /// `ModEnabled == false` 时返回 null ⇒ 所有"注数值"的补丁（AI 接战/回避、外交打分、决策阈值、
        /// 队伍规模、募兵与补员速率）**整体退回原版数值**；不再出现旧行为里那种
        /// "开关关了、每日行为停了，**补丁却仍在按旧决议改写 AI 与经济**"的割裂。
        /// 判定只放在这一处（单一数据源），各补丁体不再各写一份，避免漂移。
        /// 注意：**加固类**补丁（TextObject 判空、百科、家族退盟、布阵 Transpiler）**不经此处**、仍常开 ——
        /// 它们修的是原生 NRE，与 MOD 数值无关，关掉只会把原版崩溃放回来。
        /// </summary>
        internal static StrategicResolution GetResolution(IFaction faction)
        {
            if (RoundtableSettings.Instance?.ModEnabled == false) return null;   // 总开关：关 ⇒ 全补丁无效果
            var kingdom = faction as Kingdom;
            if (kingdom == null) return null;
            var state = RoundtableEngine.GetState(kingdom);
            return state?.CurrentResolution;
        }

        /// <summary>
        /// **每国每日只写一次**的日志节流（**2026-10-06 性能批 A2**）：用于"否决/拒绝"这类
        /// **随评估次数重复命中**的打印点（如议和否决：一天可命中几十次，把日志刷成噪声）。
        /// 判据 ＝ `(key, 当日)` 只放行一次；跨日自动清表（下表在日切时 `Clear()` ⇒ **严格有界**）。
        /// 仍走受控 `Log` ⇒ 关「详细日志」时一行不写（不引入新的"不受控出口"）。
        /// </summary>
        internal static void LogOncePerDay(string key, string message)
        {
            try
            {
                int day = RoundtableEngine.CurrentDay;
                if (_logDay != day) { _logDay = day; _loggedKeys.Clear(); }
                if (_loggedKeys.Contains(key)) return;
                _loggedKeys.Add(key);
                RoundtableDiagnostics.Log(message);
            }
            catch { /* 节流器自身绝不影响游戏 */ }
        }

        private static int _logDay = int.MinValue;
        private static readonly HashSet<string> _loggedKeys = new HashSet<string>();

        // 反射拿不到（目标方法缺失）时也留痕一次，避免"以为在跑、其实没挂上"的静默失效。

        /// <summary>
        /// 进攻性档位：骚扰(2)及以上为对外用兵档，建设(0)/防御(1)不主动出兵。
        ///
        /// 注意语义已随「圆桌会议改由战况驱动」而变化：档位回答的不再是"要不要打"，
        /// 而是"这一仗打多狠"——宣战与否由玩家与原生外交决定，MOD 不再代劳。
        /// </summary>
        internal static bool IsOffensive(MobilizationLevel level)
            => level >= MobilizationLevel.Harass;

        /// <summary>
        /// 各挡位的动员强度（拉军团 / 出兵烈度 / 国耗），0=不额外动员。
        /// 用于缩放决策阈值、封臣不满与每日综合国耗，使战争烈度随挡位递增：
        ///   大远征=1.0（总动员）＞远征=0.7＞袭击=0.45＞骚扰=0.2＞防御=0.15（守土也要出粮饷）＞建设=0。
        /// 防御之所以给一个很小的正值：守土同样要征兵、要付军饷，一点代价都没有会让"防御"成为无脑最优解。
        /// </summary>
        internal static float MobilizationIntensity(MobilizationLevel level)
            => level switch
            {
                MobilizationLevel.GreatExpedition => 1.0f,
                MobilizationLevel.Expedition => 0.7f,
                MobilizationLevel.Raid => 0.45f,
                MobilizationLevel.Harass => 0.2f,
                MobilizationLevel.Defend => 0.15f,
                _ => 0.0f,
            };

        /// <summary>
        /// 各挡位的「开战意愿」：对尚未交战的第三方动武的倾向（0=绝不扩大战争）。
        /// 战争欲望（议和倾向）见 DraftGenerator.PeaceBias——二者语义相对，同在那里维护以免口径漂移。
        ///
        /// 战况驱动后，宣战不再由 MOD 直接下达，本值只用于给原生外交"加权"——
        /// 高挡位国家更像个扩张中的強权（容易把别国拖进来），建设/防御期则谁也不想多线作战。
        /// 已交战的对象不适用（游戏不会再对交战国宣战），交回原生逻辑。
        /// </summary>
        internal static float WarAppetite(MobilizationLevel level)
            => level switch
            {
                MobilizationLevel.GreatExpedition => 1.0f,
                MobilizationLevel.Expedition => 0.8f,
                MobilizationLevel.Raid => 0.6f,
                MobilizationLevel.Harass => 0.35f,
                _ => 0f,   // 建设 / 防御：不主动开辟新战线
            };

        /// <summary>该挡位是否属于「不扩大战争」的克制期（建设/防御）。</summary>
        internal static bool IsRestrained(MobilizationLevel level)
            => level == MobilizationLevel.Build || level == MobilizationLevel.Defend;
    }
}
