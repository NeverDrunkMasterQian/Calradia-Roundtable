using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// Phase 3 注入层共享辅助：从派对/阵营拿到其王国圆桌会议决议，并判断进攻性。
    /// 所有 Patch 都经此处取决议，且全程 try/catch 兜底——任一 API 异常都退回原版 AI，绝不拖崩游戏。
    /// </summary>
    internal static class PatchHelpers
    {
        /// <summary>取某阵营（须为王国）的当前战略决议；非王国或无决议返回 null。</summary>
        internal static StrategicResolution GetResolution(IFaction faction)
        {
            var kingdom = faction as Kingdom;
            if (kingdom == null) return null;
            var state = RoundtableEngine.GetState(kingdom);
            return state?.CurrentResolution;
        }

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
