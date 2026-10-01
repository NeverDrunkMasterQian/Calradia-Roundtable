using System.Linq;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using CalradiaRoundtable.Core;                                  // RoundtableDiagnostics（留痕）

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **家族退盟 · 空首领加固**（2026-09-26）。
    ///
    /// **症状**（实机 + ExceptionSentry 报告 `Crash_Report_20260926_120249.html`）：
    ///   大地图每日 tick 时 **`System.NullReferenceException` 直接打断游戏**，
    ///   09-25 15:40 起变频繁（09-25 15:40 / 16:13 / 16:31，09-26 10:18 / 11:43 / 12:02）。
    ///   **栈里没有一帧是本 MOD**：
    ///     `DiplomaticBartersBehavior.DailyTickClan`
    ///       → `ConsiderClanLeaveKingdom(clan)`            （原版判"这个家族该退盟了"）
    ///       → `LeaveKingdomAsClanBarterable.Apply()`
    ///       → `ChangeKingdomAction.ApplyInternal`
    ///       → `CampaignEventDispatcher.OnClanChangedKingdom`
    ///       → **`CharacterRelationCampaignBehavior.OnClanChangedKingdom`** ← 抛出点
    ///
    /// **根因**（反编译 `TaleWorlds.CampaignSystem.dll` 实证，两处叠加）：
    ///   ① 抛出点本身**对首领不做空值保护**：
    ///        ```
    ///        Hero leader = clan.Leader;
    ///        foreach (Clan clan2 in oldKingdom.Clans)
    ///            ChangeRelationAction.ApplyRelationChangeBetweenHeroes(leader, clan2.Leader, relationChange);
    ///        ```
    ///      而 `Clan.Leader => _leader`（**可为 null**）；
    ///   ② 被调方同样不防：`ChangeRelationAction.ApplyInternal` 第一行就是
    ///        `Campaign.Current.Models.DiplomacyModel.GetEffectiveRelationChange(originalHero, originalGainedRelationWith, …)`
    ///      ⇒ 只要 **`oldKingdom` 里任一家族没有首领**（或退盟家族自己没首领），这一刻**必崩**。
    ///      （不是 `oldKingdom` 为 null：`ApplyInternal` 第 37 行 `Kingdom kingdom = clan.Kingdom;` 先捕获旧王国、
    ///        第 161 行派发的正是它，且退盟判据 `clan.Kingdom != null` 已在 `DailyTickClan` 里把关。）
    ///   ⇒ 这是**原版自身**的硬伤，与本 MOD 的写法无关；但**本 MOD 把它踩响了**：
    ///      立族从 09-24 的 0 条涨到 09-25/09-26 的 1810/982 条（成立 + 中止行），
    ///      世界家族数暴增 ⇒ 每日"家族退盟"随机事件暴增 ⇒ 撞上这颗地雷的概率暴增。
    ///      旁证：同期日志里 673/470 条 `地轨失效：拟拆封地已不在主家手里（现属 X）`——
    ///      原生退盟会把该家族封地**收归王国君主**，这正是"家族在成批退盟"的指纹。
    ///
    /// **为什么在`OnClanChangedKingdom`上修，而不是"少建点族"绕开**：
    ///   1. **它是唯一能真正止崩的位置**——退盟是原版每日随机事件，只要世界里存在一个"无首领家族"，
    ///      它所在王国**每次**有家族退盟都会崩；读档重开也躲不掉（那颗残壳还在）；
    ///   2. **语义完全正确**：**没有首领，就无从"与之建立好感变化"**，跳过该配对是正解，
    ///      而不是将就——并且**其余配对照原版语义照做**（不是整个事件丢弃）；
    ///   3. 本仓已有同类先例（`TextObjectNullGuardPatch`：原版防了 `item`、没防 `item.Name`），
    ///      体例、风险论证方式与之一致；
    ///   4. 不动 <Version>、不写存档、无状态（只有一个"是否已解释过"的日志标记）。
    ///
    /// **作用域与风险**：本补丁**只在会崩的那一种情形接管**——
    ///   · 非"退盟"分支（原版立刻 return）⇒ 放行原版；
    ///   · 退盟家族与旧王国**全体都有首领**（绝大多数情形）⇒ **放行原版，行为与不加补丁完全一致**；
    ///   · 只有"存在空首领"时才接管：**照原版语义补做**（同样的 ±40/-20、同样的逐家族配对），
    ///     仅**跳过空首领的配对**并留痕。
    ///   ⇒ 不存在"改变正常游戏体验"的可能：正常世界里这三条分支的前两条命中率接近 100%。
    ///
    /// **取证线索**：留痕会写出**哪一家族没有首领**（名字 + id + 成员数），
    ///   便于日后判断这个残壳是原版遗留还是别处产生（本 MOD 的立族一定设族长：
    ///   `ClanFoundationEngine.Found()` ⑩ `newClan.SetLeader(migrated[0])` 无条件执行，随迁集为空会直接抛异常回滚）。
    /// </summary>
    [HarmonyPatch(typeof(CharacterRelationCampaignBehavior), "OnClanChangedKingdom")]
    public static class ClanChangedKingdomNullGuardPatch
    {
        /// <summary>长篇解释只写一次；本方法可能在一天里被触发多次，日志不能刷屏。</summary>
        private static bool _explained;

        /// <summary>
        /// 返回 false ＝ 跳过原实现（由本方法按原版语义补做）；
        /// 返回 true ＝ 原样交回原版（**常态路径，行为零变化**）。
        /// </summary>
        private static bool Prefix(Clan clan, Kingdom oldKingdom, Kingdom newKingdom,
                                   ChangeKingdomAction.ChangeKingdomActionDetail detail,
                                   bool showNotification)
        {
            // **P2-19（2026-10-01 交叉审核）**：整个 Prefix 包护栏——补丁内异常若逃逸进原版调用栈，
            // 形态与 2026-09-26 那次崩溃一致。`return true` ＝ 交还原版（最保守的失败姿态）。
            // ⚠️ 块内刻意保持原缩进（最小 diff：行为修复优先）。
            try
            {
            // ① 非退盟分支：原版第一件事就是 return ⇒ 交还原版，连分支判断都保持一致。
            if (detail != ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion
                && detail != ChangeKingdomAction.ChangeKingdomActionDetail.LeaveKingdom)
                return true;


            Hero leader = clan?.Leader;
            var clans = oldKingdom?.Clans;

            // ② 健康情形（正常世界里几乎总是这条）：全员有首领 ⇒ **原样放行**，绝不改行为。
            if (leader != null && clans != null && clans.All(c => c == null || c.Leader != null))
                return true;

            // ③ 病态情形（就是 2026-09-26 那次崩溃）：照原版语义补做，只跳过"空首领"的配对。
            int relationChange = (detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion)
                ? -40 : -20;
            int applied = 0, skipped = 0;
            string offender = "（退盟家族自己无首领）";

            try
            {
                if (leader != null && clans != null)
                {
                    foreach (var other in clans)
                    {
                        if (other == null) continue;
                        if (other.Leader == null)
                        {
                            skipped++;
                            offender = $"{other.Name}（id={other.StringId}，成员 {other.Heroes?.Count ?? 0} 人）";
                            continue;
                        }
                        ChangeRelationAction.ApplyRelationChangeBetweenHeroes(leader, other.Leader, relationChange);
                        applied++;
                    }
                }
            }
            catch (System.Exception ex)
            {
                // 兜底：加固本身绝不能再把游戏带崩（真出问题也只是"关系没变"，不影响退盟结果）。
                RoundtableDiagnostics.LogError(
                    $"[退盟加固] 补做关系变化时异常（已吞）：{ex.GetType().Name}: {ex.Message}");
                return false;
            }

            try
            {
                RoundtableDiagnostics.LogError(
                    $"[退盟加固] 拦下一次**原版必崩**的家族退盟（{oldKingdom?.Name?.ToString() ?? "旧王国=null"}）："
                    + $"退盟家族 {clan?.Name?.ToString() ?? "null"}｜关系变化 {relationChange}"
                    + $"｜已补做 {applied} 个配对｜**跳过 {skipped} 个「旧王国里没有首领的家族」**"
                    + $"｜首个残壳 = {offender}"
                    + "。⚠️ 这是原版 `OnClanChangedKingdom` 未做空值保护所致（详见本补丁 doc），"
                    + "本 MOD 只是把「家族退盟」事件的频次放大了两个数量级才让它暴露。");

                if (!_explained)
                {
                    _explained = true;
                    RoundtableDiagnostics.LogError(
                        "[退盟加固] 说明：该 NRE 的抛出点是原版 `CharacterRelationCampaignBehavior.OnClanChangedKingdom`，"
                        + "它对 `Clan.Leader` 与 `ChangeRelationAction.ApplyInternal` 都不做空值保护 ⇒ "
                        + "只要旧王国里存在一家「族长已死/被清除而家族仍在册」的残壳，**该王国每次有家族退盟都会崩**。"
                        + "本补丁只在该情形接管，正常情形（全员有首领）**原样放行、行为与不加补丁一致**。");
                }
            }
            catch { }

            return false;
            }
            catch (System.Exception ex)
            {
                // **P2-19**：Prefix 顶层兜底（见方法首注释）——放行原版，绝不把异常带进原版调用栈。
                RoundtableDiagnostics.LogError(
                    $"[退盟加固] Prefix 顶层异常（已放行原版）：{ex.GetType().Name}: {ex.Message}");
                return true;
            }
        }
    }
}
