using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using CalradiaRoundtable.Core;                     // ClanFoundationRegistry / RoundtableDiagnostics

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **"我们建的族"观测探针**（2026-09-26 · 用户报"家族莫名被灭族"后加的取证装置）。
    ///
    /// **要回答的问题**：我们分家建出来的族，为什么会变成"无国 / 无首领 / 无封地"，最后被原版清掉？
    /// （用户怀疑：小家族**没有封地**时容易"**叛国改投别国**"，而这条路径本身就危险。）
    ///
    /// **纪律**：**只观测、不改行为**——所有探针都是"记录后原样放行"：不修改参数、不吞流程、不设 `__result`；
    /// 且**只对"我们账本里的族"记录**（<see cref="ClanFoundationRegistry"/>），其余家族的动静一概不记
    /// （几百个族天天记会刷屏，也会把真正要找的那几条埋掉）。全部探针自带 try/catch：记录失败绝不影响游戏。
    ///
    /// **四个观测点**（每个都带**调用栈**，用来指认"是谁干的"）：
    ///   1. `Clan.SetLeader` —— 首领被换 / 被置空（反编译实证：该字段全原版只有 4 个赋值点）；
    ///   2. `ChangeKingdomAction.ApplyInternal` —— 家族**进出王国**（退盟 / **改投别国** / 被并）；
    ///   3. `DestroyClanAction.ApplyInternal` —— **销毁家族**（全部重载都汇入它；`details` 直接给出理由：
    ///      `Default` / `RebellionFailure` / **`ClanLeaderDeath`**——"族长死亡且无人继位"就是最后这个）；
    ///   4. `Clan.DeactivateClan` —— 家族被判"已消灭"的**标记时刻**（先于销毁，能看到更早的因果）。
    /// 另加 **每日 diff**（<see cref="ObserveDaily"/>，由 `RoundtableBehavior.OnDailyTick` 调用）：
    /// 逐个比对"王国 / 族长 / 封地数 / 成员数 / Tier / 是否已消灭"，**只在变化时**记一条
    /// （首次见到只建基线不记）⇒ 一眼看出"**哪天开始变空**"。
    ///
    /// **怎么读日志**：`grep "\[族观测\]" council_debug.log`。
    ///   正常世界里应当**只有少量**"王国变更"（我们的族偶尔改投）——那是原版玩法，不是毛病；
    ///   要抓的是 **`⚠️ 家族销毁`** 与 **`⚠️ 被判消灭`** 这两条，以及它们紧邻的每日 diff。
    /// </summary>
    public static class FoundedClanObserver
    {
        private const string Tag = "[族观测]";

        /// <summary>每日 diff 的上一帧快照（**会话级内存态、不落盘**：只用于观测，读档重建即可）。</summary>
        private static readonly Dictionary<string, string> LastState = new Dictionary<string, string>();

        /// <summary>该家族是不是"我们建的族"（立族账本里有它）。</summary>
        internal static bool IsOurClan(Clan clan)
        {
            try
            {
                return clan != null
                    && !string.IsNullOrEmpty(clan.StringId)
                    && ClanFoundationRegistry.FindByClan(clan.StringId) != null;
            }
            catch { return false; }
        }

        /// <summary>一句话描述家族当前状态（王国 / 族长 / 封地 / 成员 / Tier / 消灭标记）。</summary>
        internal static string Describe(Clan clan)
        {
            if (clan == null) return "(clan=null)";
            try
            {
                return $"{clan.Name}（id={clan.StringId}）"
                     + $"｜王国={clan.Kingdom?.Name?.ToString() ?? "**无**"}"
                     + $"｜族长={clan.Leader?.Name?.ToString() ?? "**空**"}"
                     + $"｜封地={clan.Fiefs?.Count ?? 0}"
                     // ⚠️ 2026-09-27 措辞订正：此栏打的是 `Clan.AliveLords`（**活着的领主**），
                     //    不是"成年领主"——`成员` 走 `Clan.Heroes`（**含子女与同伴**）⇒ 旧标签会让人误读成
                     //    "这家族没有成年人"，实际含义是"**已无存活领主**（仅剩子女/同伴）"。
                     + $"｜成员={clan.Heroes?.Count ?? 0}（存活领主 {clan.AliveLords?.Count ?? 0}）"
                     + $"｜Tier={clan.Tier}｜已消灭={clan.IsEliminated}";
            }
            catch (Exception ex) { return $"(读家族状态出错: {ex.GetType().Name})"; }
        }

        /// <summary>取调用栈顶若干帧（指认"谁调用的"）。</summary>
        internal static string Stack(int frames = 6)
        {
            try
            {
                var st = new StackTrace(true);          // ⚠️ 本工程引用集里没有 `(int, bool)` 重载，只能取全栈后自己跳帧
                var names = new List<string>();
                for (int i = 2; i < st.FrameCount && names.Count < frames; i++)   // 跳掉 Stack() 与其直接调用者
                {
                    var m = st.GetFrame(i)?.GetMethod();
                    if (m == null) continue;
                    names.Add($"{m.DeclaringType?.Name}.{m.Name}");
                }
                return names.Count == 0 ? "(栈为空)" : string.Join(" ← ", names);
            }
            catch { return "(栈不可用)"; }
        }

        /// <summary>
        /// **每日状态 diff**（由 `RoundtableBehavior.OnDailyTick` 调用）——只在状态**发生变化**时记一条。
        /// 首次见到某个族只建立基线、不写日志（否则几百个族会在读档首帧刷出一整屏）。
        /// </summary>
        internal static void ObserveDaily()
        {
            try
            {
                foreach (var r in ClanFoundationRegistry.All)
                {
                    if (r == null || string.IsNullOrEmpty(r.NewClanId)) continue;

                    Clan clan = null;
                    try { clan = Clan.All?.FirstOrDefault(c => c != null && c.StringId == r.NewClanId); }
                    catch { }

                    string now;
                    if (clan == null)
                    {
                        now = "**已不在 Clan.All（已被销毁 / 从对象管理器移除）**";
                    }
                    else
                    {
                        try
                        {
                            now = $"王国={(clan.Kingdom?.StringId ?? "**无**")}"
                                + $"｜族长={(clan.Leader?.StringId ?? "**空**")}"
                                + $"｜封地={clan.Fiefs?.Count ?? 0}"
                                // 同上：`AliveLords` ＝ **存活领主**（2026-09-27 措辞订正）
                                + $"｜成员={clan.Heroes?.Count ?? 0}／存活领主 {clan.AliveLords?.Count ?? 0}"
                                + $"｜Tier={clan.Tier}｜消灭={clan.IsEliminated}";
                        }
                        catch (Exception ex) { now = $"（读状态异常 {ex.GetType().Name}）"; }
                    }

                    if (!LastState.TryGetValue(r.NewClanId, out var prev))
                    {
                        LastState[r.NewClanId] = now;      // 首帧只建基线
                        continue;
                    }
                    if (prev == now) continue;             // 无变化不记

                    LastState[r.NewClanId] = now;
                    RoundtableDiagnostics.LogError(
                        $"{Tag} 每日状态变化：**{clan?.Name?.ToString() ?? r.NewClanId}**"
                        + $"（id={r.NewClanId}，成立于第 {r.FoundedDay} 天，母家 {r.SourceClanId}）"
                        + $"｜**现在**：{now}"
                        + $"｜**上一帧**：{prev}");

                    // **自检告警（2026-10-02 立 · 鲁汉诺夫实证）**：新建家族若只剩**注入的那几名定制 NPC**，
                    // 说明随迁来的人**全走了** —— 典型成因是「**同源动议先后落地**，第二条把随迁者**再迁一次**」
                    // （实证 `council_debug.log`：01:12:32 鲁汉诺夫成立 ⇒ 01:14:28 苏拉托夫成立（同一个伊斯凡）
                    // ⇒ 01:20:30 鲁汉诺夫 成员=3）。受理段已加「落地复检」两道闸拦它；这里是**事后兜底** ——
                    // 再发生就当场出声，不必等玩家打开家族页才发现。
                    try
                    {
                        int members = clan?.Heroes?.Count ?? -1;
                        int injected = r.InjectedNpcIds?.Count ?? 0;
                        if (clan != null && injected > 0 && members == injected)
                        {
                            RoundtableDiagnostics.LogError(
                                $"{Tag} ⚠️ **只剩注入的定制 NPC**：{clan.Name}（id={r.NewClanId}）"
                                + $"成员={members} ＝ 注入 {injected} ⇒ **随迁来的人已全部离开**。"
                                + "典型成因：同源动议先后落地，后一条把随迁者再迁一次（2026-10-02 鲁汉诺夫实证）。"
                                + "受理段的「落地复检」已在拦；若仍出现，请把本条与相邻 `[立族·…]` 行一并留档。");
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"{Tag} 每日 diff 异常（已吞）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  四个探针（**只记录，不干预**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 1) **首领变更**：`Clan.SetLeader`。旧首领由 prefix 暂存、postfix 比对后记录。
        /// ⚠️ 该方法在读档反序列化时**每个家族都会走一次**，故必须"只对我们账本里的族"记录。
        /// </summary>
        [HarmonyPatch(typeof(Clan), nameof(Clan.SetLeader))]
        public static class SetLeaderProbe
        {
            private static Hero _oldLeader;

            /// <summary>
            /// **清理跨战局的探针静态**（P3 §6.4 · 2026-10-01 交叉审核；由
            /// <see cref="CalradiaRoundtable.Core.RoundtableSessionReset"/> 在换局/读档时调用）。
            /// `_oldLeader` 是 prefix 暂存的**上一次 `SetLeader` 的旧首领**，跨局后那是**已失效的 `Hero` 引用**
            /// ⇒ 清掉；它本就只在同一次 Prefix/Postfix 配对内有意义。
            /// </summary>
            public static void ResetSessionStatics() => _oldLeader = null;

            private static void Prefix(Clan __instance)
            {
                try { _oldLeader = __instance?.Leader; } catch { _oldLeader = null; }
            }

            private static void Postfix(Clan __instance, Hero leader)
            {
                try
                {
                    if (!IsOurClan(__instance)) return;
                    if (leader != null && ReferenceEquals(leader, _oldLeader)) return;   // 没变

                    RoundtableDiagnostics.LogError(
                        $"{Tag} **首领变更**：{Describe(__instance)}"
                        + $"｜旧=**{_oldLeader?.Name?.ToString() ?? "空"}** → 新=**{leader?.Name?.ToString() ?? "空"}**"
                        + $"｜调用栈 {Stack()}");
                }
                catch { }
            }
        }

        /// <summary>
        /// 2) **家族进出王国**：`ChangeKingdomAction.ApplyInternal`（prefix ⇒ 读到的是"变更前"的旧王国）。
        /// `detail` 会直接告诉我们是**退盟**（`LeaveKingdom`）、**改投别国**（`JoinKingdomByDefection`）、
        /// **并入**（`JoinKingdom`）还是**王国覆灭**（`LeaveByKingdomDestruction`）。
        /// </summary>
        [HarmonyPatch(typeof(ChangeKingdomAction), "ApplyInternal")]
        public static class ChangeKingdomProbe
        {
            private static void Prefix(Clan clan, Kingdom newKingdom,
                                       ChangeKingdomAction.ChangeKingdomActionDetail detail)
            {
                try
                {
                    if (!IsOurClan(clan)) return;
                    RoundtableDiagnostics.LogError(
                        $"{Tag} **王国变更**：{Describe(clan)}"
                        + $"｜detail=**{detail}**｜新王国={newKingdom?.Name?.ToString() ?? "**无（＝退盟）**"}"
                        + $"｜调用栈 {Stack()}");
                }
                catch { }
            }
        }

        /// <summary>
        /// 三个销毁入口共用的记录。**入口方法名本身就是理由**（比读 `DestroyClanActionDetails` 枚举更直白）：
        /// `Apply` ＝ 常规销毁；`ApplyByFailedRebellion` ＝ 叛乱失败；**`ApplyByClanLeaderDeath` ＝ 族长死亡**。
        /// </summary>
        /// <remarks>
        /// ⚠️ 为什么挂三个公开入口、而不是挂唯一的汇合点 `ApplyInternal`：
        /// 它的第二个参数 `DestroyClanAction.DestroyClanActionDetails` 是**不可访问（internal）的嵌套枚举**，
        /// MOD 程序集**无法在自己的签名里写出这个类型**（编译期 `CS0122`）。
        /// 而 `ApplyInternal` 是 **private**、只被本类的这三个公开入口调用（外加读档清理用的 `Apply`）
        /// ⇒ **挂这三个入口即可覆盖全部外部销毁路径**，且日志里直接带上"因为什么"。
        /// </remarks>
        private static void ReportDestroy(Clan clan, string reason)
        {
            try
            {
                if (!IsOurClan(clan)) return;
                string why = reason == "ApplyByClanLeaderDeath"
                    ? "（＝**族长死亡且无人继位**）"
                    : string.Empty;
                RoundtableDiagnostics.LogError(
                    $"{Tag} ⚠️ **家族销毁**：{Describe(clan)}"
                    + $"｜入口=**{reason}**{why}｜调用栈 {Stack(8)}");
            }
            catch { }
        }

        /// <summary>3a) 常规销毁（读档清理 / 脚本销毁也走它）。</summary>
        [HarmonyPatch(typeof(DestroyClanAction), nameof(DestroyClanAction.Apply))]
        public static class DestroyClanApplyProbe
        {
            private static void Prefix(Clan destroyedClan) => ReportDestroy(destroyedClan, "Apply");
        }

        /// <summary>3b) 叛乱失败被销毁。</summary>
        [HarmonyPatch(typeof(DestroyClanAction), nameof(DestroyClanAction.ApplyByFailedRebellion))]
        public static class DestroyClanRebellionProbe
        {
            private static void Prefix(Clan failedRebellionClan) => ReportDestroy(failedRebellionClan, "ApplyByFailedRebellion");
        }

        /// <summary>3c) **族长死亡被销毁**（"族长死了且没人继位"就是这条）。</summary>
        [HarmonyPatch(typeof(DestroyClanAction), nameof(DestroyClanAction.ApplyByClanLeaderDeath))]
        public static class DestroyClanLeaderDeathProbe
        {
            private static void Prefix(Clan destroyedClan) => ReportDestroy(destroyedClan, "ApplyByClanLeaderDeath");
        }

        /// <summary>4) **被判消灭**：`Clan.DeactivateClan`（internal；先于销毁，能看到更早的因果）。</summary>
        [HarmonyPatch(typeof(Clan), "DeactivateClan")]
        public static class DeactivateClanProbe
        {
            private static void Prefix(Clan __instance)
            {
                try
                {
                    if (!IsOurClan(__instance)) return;
                    RoundtableDiagnostics.LogError(
                        $"{Tag} ⚠️ **被判消灭（DeactivateClan）**：{Describe(__instance)}｜调用栈 {Stack(8)}");
                }
                catch { }
            }
        }
    }
}
