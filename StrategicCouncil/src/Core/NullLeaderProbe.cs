using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **「队长为空」缺口探针**（2026-09-21，㊲ 百科英雄页崩溃的配套观测）。
    ///
    /// **存在理由**（用户口径）：㊲ 修的那个崩溃**不容易复现**——与其坐等复现，
    ///   不如**每天替玩家看一眼世界状态里那个缺口还在不在**。
    ///   探针与补丁是**互补而非替代**：
    ///     · ㊲ 的 Harmony 补丁 = **读取侧兜底**（真撞上也崩不了）；
    ///     · 本探针            = **写入侧观测**（没撞上也照样知道缺口存在）。
    ///
    /// **缺口是什么**：原版 `Helpers.HeroHelper.GetLastSeenText` 会解引用
    ///   `MobileParty.LeaderHero`（＝ `PartyComponent?.Leader`）与 `Army.LeaderParty`，
    ///   却**只判了外层容器是否为 null**。任何 **「编制还在、队长为空」** 的队伍 / 军团
    ///   在这里都会 NRE —— 而这个状态**原版自己就会产生**：队长阵亡且队中再无其他英雄时，
    ///   处理链走 `RemovePartyLeader()` → `ChangePartyLeader(null)`，
    ///   队伍**先变成"无队长队伍"、稍后才被解散**，那个窗口就是炸点。
    ///
    /// **本探针只读、零副作用**：只读属性，绝不调用任何 `Update*` / `Change*` 写口。
    ///   也**刻意不调 `GetLastSeenText` 做「试跑」**——那个方法内部会写
    ///   `UpdateLastKnownClosestSettlement`，每日替全体英雄刷一遍会**改变游戏语义**。
    ///
    /// **输出**：写 `council_observe.log`（走 `LogObserve`，**不受「详细日志」开关控制**，
    ///   发版默认档位下也看得见）。口径是**只在缺口集合变化时写**（出现 / 消失各一条），
    ///   避免每日重复刷同一行把观测日志淹掉。
    ///
    /// **扫三类**（逐一对应 `GetLastSeenText` 的三处解引用）：
    ///   ① 领主队伍 `LeaderHero == null`  → 常态 / 被俘分支的 `PARTY_LEADER` 缺口；
    ///   ② 军团 `LeaderParty == null || LeaderParty.LeaderHero == null` → `ARMY_LEADER` 缺口；
    ///   ③ 关押着英雄、而自身队长为空的队伍 → 囚犯分支的 `PARTY_LEADER` 缺口。
    /// </summary>
    public static class NullLeaderProbe
    {
        /// <summary>「探针已就位」只写一次（每次运行），用来确认探针真的在跑——避免"没输出"被误读成"没问题"。</summary>
        private static bool _armedLogged;

        /// <summary>上一次扫描是否发现缺口——用于在缺口消失时补一条「已消失」。</summary>
        private static bool _hadHoles;

        /// <summary>上一次缺口的稳定签名（有序拼接），用于抑制重复行。</summary>
        private static string _lastSignature = "";

        /// <summary>
        /// **清理跨战局的诊断静态**（P3 §6.4 · 2026-10-01 交叉审核；由
        /// <see cref="RoundtableSessionReset"/> 在换局/读档时调用）。
        /// `_lastSignature` / `_hadHoles` 是"抑制重复行 + 缺口消失时补一句"的**跨日记忆** ⇒
        /// 带进新局会让新局第一次扫描**被旧局签名压住**（表现为"新局的缺口一句都不报"）。
        /// </summary>
        public static void ResetSessionStatics()
        {
            _armedLogged = false;
            _hadHoles = false;
            _lastSignature = "";
        }

        /// <summary>
        /// 每日调用一次（挂在 <see cref="RoundtableObserver"/> 的每日 tick 末尾）。
        /// 自身吞掉一切异常——探针绝不能拖垮每日链。
        /// </summary>
        public static void DailyScan()
        {
            // **P2-7（2026-10-01 交叉审核）**：**加开关** —— 本探针每日遍历 `MobileParty.All`，对每支
            // "队长为空"的队伍还要 `CountPrisonerHeroes`（→ `GetTroopRoster()`，**原版返回新建列表**，
            // 驻军名册可达数百项）：中后期上千支队伍时，每日固定遍历与分配量**线性放大**（§十一 运行时机）。
            // 它的产出只进 `council_observe.log`（**纯诊断**）⇒ 与「详细日志」开关**同口径**：
            // 默认（`VerboseLogging=false`）**整段扫描直接不跑**（不是"跑了不打印"）；要排查
            // "百科英雄页崩溃"（本探针的用途）时，把 MCM 的「详细日志」打开即可。
            if (CalradiaRoundtable.Core.Settings.RoundtableSettings.Instance?.VerboseLogging != true) return;

            try { ScanCore(); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogObserve(
                    $"[缺口探针] 扫描异常（已吞，不影响每日链）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        private static void ScanCore()
        {
            if (!_armedLogged)
            {
                _armedLogged = true;
                RoundtableDiagnostics.LogObserve(
                    "[缺口探针] 已就位：每日扫描「队长为空」的领主队伍 / 军团 / 关押英雄的队伍。"
                    + "该状态是原版 HeroHelper.GetLastSeenText（点开英雄百科页的崩溃点）的解引用缺口，"
                    + "㊲ 已在读取侧兜底；本探针用于**确认缺口是否真实存在**，不依赖崩溃复现。"
                    + "口径：仅在缺口出现 / 消失时追加明细，无缺口不刷行。");
            }

            // ——— ① + ③：扫队伍 ———
            var lordParties = new List<MobileParty>();
            var prisonHolders = new List<MobileParty>();
            foreach (MobileParty party in MobileParty.All)
            {
                if (party == null || party.LeaderHero != null) continue;
                if (party.IsLordParty) lordParties.Add(party);
                else if (CountPrisonerHeroes(party) > 0) prisonHolders.Add(party);
            }

            // ——— ②：扫军团（走 Kingdom.All 取，与 RoundtableObserver 同一口径）———
            var armies = new List<Army>();
            foreach (Kingdom kingdom in Kingdom.All)
            {
                if (kingdom?.Armies == null) continue;
                foreach (Army army in kingdom.Armies)
                {
                    if (army == null) continue;
                    if (army.LeaderParty == null || army.LeaderParty.LeaderHero == null) armies.Add(army);
                }
            }

            string signature = BuildSignature(lordParties, armies, prisonHolders);
            if (signature.Length == 0)
            {
                if (_hadHoles)
                {
                    _hadHoles = false;
                    RoundtableDiagnostics.LogObserve(
                        "[缺口探针] 缺口已消失：当前世界无「队长为空」的领主队伍 / 军团 / 关押英雄的队伍。");
                }
                _lastSignature = "";
                return;
            }

            if (signature == _lastSignature) return;    // 缺口集合与上次逐项相同 ⇒ 不重复刷
            _lastSignature = signature;
            _hadHoles = true;
            RoundtableDiagnostics.LogObserve(BuildReport(lordParties, armies, prisonHolders));
        }

        /// <summary>队伍名册里关押的**英雄**数量（普通兵不算——普通兵不会触发原版那处解引用）。</summary>
        private static int CountPrisonerHeroes(MobileParty party)
        {
            var roster = party?.PrisonRoster;
            if (roster == null) return 0;
            int count = 0;
            // TroopRosterElement.Character 是**公有字段**（非属性），已用反射向原版程序集求证。
            foreach (var element in roster.GetTroopRoster())
                if (element.Character != null && element.Character.IsHero) count++;
            return count;
        }

        /// <summary>
        /// 缺口的稳定签名（有序）：集合内容不变则签名不变 ⇒ 每日不重复写。
        /// 刻意用 `StringId` 而非显示名——显示名会随语言 / 重名漂移。
        /// 注：`Army` 上**没有** `StringId`（已反射求证，基类就是 `System.Object`），
        /// 故军团用「王国 StringId + 军团长部队 StringId」定位。
        /// </summary>
        private static string BuildSignature(
            List<MobileParty> lordParties, List<Army> armies, List<MobileParty> prisonHolders)
        {
            var keys = new List<string>();
            foreach (var party in lordParties) keys.Add("LORD|" + (party.StringId ?? "?"));
            foreach (var party in prisonHolders) keys.Add("PRISON|" + (party.StringId ?? "?"));
            foreach (var army in armies)
                keys.Add("ARMY|" + (army.Kingdom?.StringId ?? "?") + "|" + (army.LeaderParty?.StringId ?? "?"));
            keys.Sort(StringComparer.Ordinal);
            return string.Join(";", keys);
        }

        /// <summary>明细行：把「哪一类缺口、缺在哪支队伍 / 军团、属于谁」一次写全，便于直接定位到具体实体。</summary>
        private static string BuildReport(
            List<MobileParty> lordParties, List<Army> armies, List<MobileParty> prisonHolders)
        {
            int total = lordParties.Count + armies.Count + prisonHolders.Count;
            var sb = new StringBuilder();
            sb.Append($"[缺口探针] 发现「队长为空」缺口 {total} 处"
                      + "（原版 GetLastSeenText 在此必崩；㊲ 已兜底，本行确认缺口真实存在）：");

            foreach (var party in lordParties)
                sb.AppendLine().Append("  · 领主队伍｜").Append(DescribeParty(party));

            foreach (var party in prisonHolders)
                sb.AppendLine().Append("  · 关押英雄的队伍｜").Append(DescribeParty(party))
                  .Append($"，关押英雄={CountPrisonerHeroes(party)}");

            foreach (var army in armies)
                sb.AppendLine().Append($"  · 军团「{army.Name}」"
                                       + $"｜王国={army.Kingdom?.Name?.ToString() ?? "无"}"
                                       + $"｜军团长部队={army.LeaderParty?.StringId ?? "null"}"
                                       + $"｜队数={army.Parties?.Count ?? 0}");

            return sb.ToString();
        }

        /// <summary>队伍速写：名字 / id / 归属 / 兵种来源 / 人数 / 是否在海上——足以判断是哪一类无队长队伍。</summary>
        private static string DescribeParty(MobileParty party)
        {
            try
            {
                return $"「{party.Name}」(id={party.StringId}"
                     + $"，队长={party.LeaderHero?.Name?.ToString() ?? "null"}"
                     + $"，家族={party.ActualClan?.StringId ?? "无"}"
                     + $"，领主={party.IsLordParty}/商队={party.IsCaravan}/匪徒={party.IsBandit}"
                     + $"/驻军={party.IsGarrison}/村民={party.IsVillager}"
                     + $"，人数={party.MemberRoster?.TotalManCount ?? 0}"
                     + $"，海上={party.IsCurrentlyAtSea}"
                     + $"，所属军团={party.Army?.Name?.ToString() ?? "无"})";
            }
            catch { return $"id={party.StringId}"; }
        }
    }
}
