using System;
using System.Collections.Generic;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;                                          // GameTexts
using TaleWorlds.Localization;                                  // TextObject
using CalradiaRoundtable.Core;                                  // RoundtableDiagnostics（留痕）

namespace CalradiaRoundtable.HarmonyPatches
{
    /// <summary>
    /// **百科英雄页「最后出现位置」空引用加固**（2026-09-21）。
    ///
    /// **症状**（实机）：点百科、再点开某个英雄的链接 ⇒ 当次操作直接崩；
    ///   崩溃报告为 `TargetInvocationException`，内层堆栈唯一点名的原版方法就是
    ///   `Helpers.HeroHelper.GetLastSeenText(Hero)`（该类型在原版里的命名空间就是顶层 `Helpers`）。
    ///
    /// **根因**（2026-09-21 反编译逐行求证）：该方法在四条分支上**直接解引用"队伍/军团的队长"**，
    ///   却**只判了外层容器是否为 null**：
    ///     · `partyBase.MobileParty.Army.LeaderParty.LeaderHero.EncyclopediaLinkWithName` … 4 处
    ///     · `partyBase.LeaderHero.EncyclopediaLinkWithName`                               … 2 处
    ///   而这两个 `LeaderHero` 天生可空：`PartyBase.LeaderHero => MobileParty?.LeaderHero`、
    ///   `MobileParty.LeaderHero => PartyComponent?.Leader`，`Army.LeaderParty` 亦未保证其 `Leader` 非空。
    ///   ⇒ 任何一支 **"编制还在、队长为空"** 的队伍都会在这里 NRE；而这个状态**原版自己就会产生**：
    ///   队长阵亡且队中再无其他英雄时，处理链走 `MobileParty.RemovePartyLeader()`
    ///   → `PartyComponent.ChangePartyLeader(null)` → `LordPartyComponent._leader = null`，
    ///   队伍**先变成"无队长队伍"、稍后才被解散**——那个窗口就是炸点。
    ///
    /// **不是本 MOD 写坏的数据**（已逐条核对）：`IndependentizeClanLeader` 仅在 `leader != null` 时建队，
    ///   且 `CreateLordParty(..., owner: leader, ...)` 队长非空；全仓库无 `RemovePartyLeader` /
    ///   `ChangePartyLeader(null)` / `KillCharacterAction` 调用；⑮ 脱队走名册减员且**跳过 `party.LeaderHero == hero`**，
    ///   不可能把某支队伍的队长从名册里摘掉。
    ///
    /// **为什么补读取侧**：缺的是原版读取端的一层判空，不是某几条记录坏了——逐个修数据覆盖不全，
    ///   还会与引擎的临时状态打架（可能在引擎正要解散它时插一脚）。
    ///
    /// **作用域与风险**：① 先把原版全部前置判据原样复算（`IsDead` / `IsFugitive` / `!IsKnownToPlayer` /
    ///   `LastKnownClosestSettlement == null`），其中"最近聚落"用 `GetClosestSettlement` 做**只读投影**，
    ///   **刻意不调 `UpdateLastKnownClosestSettlement`** ⇒ 无副作用；② 只在确要解引用空队长时给兜底文本，
    ///   且兜底正是原版同级分支 `str_last_seen_encyclopedia_entry` ＋ 最近聚落；③ 其余一律 `return true`。
    ///   ⇒ 正常英雄页文案一个字符都不会变。
    ///
    /// **留痕（把"猜"变成"点名"）**：兜底时按 **英雄 × 缺口** 只记一条，写清缺口所在的原版文本键与
    ///   该英雄 / 队伍 / 军团 / 队长的身份；下次再出现，日志直接告知是哪个缺口、哪支队伍。
    /// </summary>
    [HarmonyPatch(typeof(Helpers.HeroHelper), nameof(Helpers.HeroHelper.GetLastSeenText))]
    public static class EncyclopediaLastSeenNullGuardPatch
    {
        /// <summary>已留痕的"英雄 × 缺口"组合——本方法在百科刷新热路径上，同一处不能反复写日志。</summary>
        private static readonly HashSet<string> _reported = new HashSet<string>();

        /// <summary>
        /// 返回 false ＝ 跳过原实现、由本方法给出结果；
        /// 返回 true ＝ 原版这条路径不会崩，交还原版执行（**绝大多数情况都是这一支**）。
        /// </summary>
        private static bool Prefix(Hero hero, ref TextObject __result)
        {
            try
            {
                // ——— 一、原版先行分支原样复算：任一条命中 ⇒ 原版不会走到解引用 ———
                if (hero == null || hero.IsDead || hero.IsFugitive) return true;
                if (!hero.IsKnownToPlayer) return true;

                // 原版此处会 UpdateLastKnownClosestSettlement(GetClosestSettlement(hero))。
                // 这里只做只读投影：投影为 null ⇒ 原版下一步就提前返回了，根本不会崩。
                Settlement projected = hero.LastKnownClosestSettlement;
                if (hero.IsActive || hero.IsPrisoner)
                    projected = Helpers.HeroHelper.GetClosestSettlement(hero);
                if (projected == null) return true;

                PartyBase partyBase = hero.PartyBelongedTo?.Party ?? hero.PartyBelongedToAsPrisoner;
                if (partyBase == null) return true;     // 原版走 str_last_seen_encyclopedia_entry，安全

                // ——— 二、只在"原版要解引用的那个队长为空"时接管 ———
                string hole = FindNullLeaderHole(hero, partyBase);
                if (hole == null) return true;

                TextObject fallback = BuildFallback(hero, projected);
                if (fallback == null) return true;      // 兜底文本都造不出来 ⇒ 至少不改动原版行为

                ReportOnce(hero, partyBase, hole);
                __result = fallback;
                return false;
            }
            catch
            {
                return true;                            // 加固自身出任何意外，一律退回原版
            }
        }

        /// <summary>
        /// 逐条对齐原版分支，找出"原版会解引用、而它恰好为空"的那个队长。
        /// 返回 null ＝ 原版这条路径不会崩，必须原样放行。
        /// 缺口名用**原版文本键**而非行号：行号随反编译版本漂移，文本键才是稳定判据。
        /// </summary>
        private static string FindNullLeaderHole(Hero hero, PartyBase partyBase)
        {
            // ——— 分支 A：在海上（原版 str_last_seen_encyclopedia_entry_at_sea*）———
            if (partyBase.IsMobile && partyBase.MobileParty.IsCurrentlyAtSea)
            {
                Army army = partyBase.MobileParty.Army;
                if (hero.IsPrisoner)
                {
                    if (army != null)
                        return IsArmyLeaderNull(army) ? "at_sea_in_army_as_prisoner｜ARMY_LEADER" : null;
                    return partyBase.LeaderHero == null ? "at_sea_as_prisoner｜PARTY_LEADER" : null;
                }
                if (army != null)
                    return IsArmyLeaderNull(army) ? "at_sea_in_army｜ARMY_LEADER" : null;
                return null;        // at_sea：只用最近聚落，安全
            }

            // ——— 分支 B：被俘（原版 str_last_seen_encyclopedia_entry_as_prisoner*）———
            if (hero.IsPrisoner)
            {
                if (partyBase.IsMobile)
                {
                    Army army = partyBase.MobileParty.Army;
                    if (army != null)
                        return IsArmyLeaderNull(army) ? "in_army_as_prisoner｜ARMY_LEADER" : null;
                    return partyBase.LeaderHero == null ? "as_prisoner｜PARTY_LEADER" : null;
                }
                return null;        // as_prisoner_in_settlement：关在聚落里，只用最近聚落，安全
            }

            // ——— 分支 C：常态（原版 str_last_seen_encyclopedia_entry_in_army / _entry）———
            if (partyBase.MobileParty == null)
                return "in_army｜partyBase.MobileParty（非移动 PartyBase 却落进军团分支：状态错位）";
            Army army2 = partyBase.MobileParty.Army;
            if (army2 != null)
                return IsArmyLeaderNull(army2) ? "in_army｜ARMY_LEADER" : null;
            return null;            // str_last_seen_encyclopedia_entry：只用最近聚落，安全
        }

        /// <summary>军团这一头是否"取不到军团长"——`Army.LeaderParty` 为空同样会让原版 NRE。</summary>
        private static bool IsArmyLeaderNull(Army army)
            => army == null || army.LeaderParty == null || army.LeaderParty.LeaderHero == null;

        /// <summary>
        /// 兜底文案：沿用**原版同级兜底分支**的模板 `str_last_seen_encyclopedia_entry`，
        /// 聚落填只读投影出来的那个值 —— 语义就是"最后在 XX 附近见过"。
        /// </summary>
        private static TextObject BuildFallback(Hero hero, Settlement settlement)
        {
            try
            {
                TextObject text = GameTexts.FindText("str_last_seen_encyclopedia_entry");
                if (text != null)
                {
                    // `EncyclopediaLinkWithName` 本身就是 TextObject（带超链接），原版也是直接塞进
                    // SETTLEMENT 的；取不到时才退回纯文本名，保证兜底文案里**不出现空串**。
                    TextObject link = null;
                    try { link = settlement.EncyclopediaLinkWithName; } catch { }

                    text.SetTextVariable("IS_IN_SETTLEMENT", (settlement == hero.CurrentSettlement) ? 1 : 0);
                    if (link != null && !string.IsNullOrEmpty(link.ToString()))
                        text.SetTextVariable("SETTLEMENT", link);
                    else
                        text.SetTextVariable("SETTLEMENT", settlement.Name?.ToString() ?? "");
                    return text;
                }
            }
            catch { }

            try { return GameTexts.FindText("str_never_seen_encyclopedia_entry"); } catch { }
            return null;
        }

        /// <summary>
        /// **留痕**：按"英雄 × 缺口"记一条，带齐定位所需的身份信息。
        /// 目的是把"哪个空引用"从推断变成**日志里点名**——下次同类崩溃不必再反编译。
        /// </summary>
        private static void ReportOnce(Hero hero, PartyBase partyBase, string hole)
        {
            string key = (hero.StringId ?? "?") + "|" + hole;
            lock (_reported)
            {
                if (_reported.Contains(key)) return;
                _reported.Add(key);
            }

            try
            {
                MobileParty mp = partyBase.MobileParty;
                Army army = mp?.Army;
                RoundtableDiagnostics.LogError(
                    "[百科加固] 拦下一次 HeroHelper.GetLastSeenText 的空引用（原版此处必崩）"
                    + $"｜缺口 {hole}"
                    + $"｜英雄 {hero.Name}（id={hero.StringId}，模板={hero.Template?.StringId ?? "null"}"
                    + $"，家族={hero.Clan?.StringId ?? "null"}）"
                    + $"｜已知悉 {hero.IsKnownToPlayer}｜被俘 {hero.IsPrisoner}｜活跃 {hero.IsActive}"
                    + $"｜驻地 {hero.StayingInSettlement?.StringId ?? "无"}"
                    + $"｜所在队伍 {DescribeParty(mp)}"
                    + $"｜军团长部队 {DescribeParty(army?.LeaderParty)}"
                    + $"｜最近聚落 {hero.LastKnownClosestSettlement?.StringId ?? "null"}");
            }
            catch { }
        }

        /// <summary>队伍速写：名字 / id / 队长 / 兵种来源 / 人数 / 是否在海上——足以判断是"哪一类无队长队伍"。</summary>
        private static string DescribeParty(MobileParty party)
        {
            if (party == null) return "null";
            try
            {
                return $"「{party.Name}」(id={party.StringId}"
                     + $"，队长={party.LeaderHero?.Name?.ToString() ?? "null"}"
                     + $"，领主={party.IsLordParty}/商队={party.IsCaravan}/匪徒={party.IsBandit}"
                     + $"/驻军={party.IsGarrison}/村民={party.IsVillager}"
                     + $"，人数={party.MemberRoster?.TotalManCount ?? 0}"
                     + $"，海上={party.IsCurrentlyAtSea})";
            }
            catch { return $"id={party.StringId}"; }
        }
    }
}
