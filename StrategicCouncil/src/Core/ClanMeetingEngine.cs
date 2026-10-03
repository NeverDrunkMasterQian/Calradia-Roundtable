using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.Core.Settings;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 家族会议（家事）的核心——**纯逻辑，禁持状态、禁依赖 UI**（与 <see cref="RoundtableEngine"/> 同规）。
    ///
    /// 定位（变更案-2026-09-21《两级会议体系》§3）：会议分两级——
    /// **御前会议管国事**（决议 / 封地 / 协防 / 政体），**家族会议管家事**（私盟派系 / 立族动议）。
    /// 本类是家族会议那一级的**议程装配 ＋ 成员表态 ＋ 族长决断出口**。
    ///
    /// **三条硬口径**（用户 2026-09-21 拍板，见 §3.4）：
    ///   1. **族长决断制**——不投票、不算支持度，族长点「通过 / 否决」即生效；
    ///   2. **成员表态仅展示**（＋ 日志留痕），**绝不参与结果**；
    ///   3. **参会者 ＝ 家族领主 ＋ 流浪者同伴**，两个取数口**分别取、分别标注**——
    ///      同伴在游戏内的定位本就是"好帮手、好战友"，让他们参与家事顺理成章，
    ///      且由此彻底消掉"家族人数为 0 开不了会"的边角情况。
    ///
    /// ⚠️ **不得用 `Clan.Heroes`**：`_heroesCache` 里 `OnCompanionAdded` 也会加人，
    /// 用它会把同伴与家族领主混成一个集合、丢掉"谁是领主、谁是同伴"的区分（见《立族稿》§4.3.1 A）。
    /// </summary>
    public static class ClanMeetingEngine
    {
        // ———— 议程标识（与 UI 的 M2ChoiceItem.Id 一一对应，单一数据源）————

        /// <summary>私盟与派系（**2026-09-21 自御前会议迁来**——它属"桌下的事"，见《两级体系》§3.3）。</summary>
        public const string AgendaPolitics = "politics";

        /// <summary>立族动议（**家事**；P3a 接动议链与御前审批，本批只到"议程可见 ＋ 族长决断"）。</summary>
        public const string AgendaFound = "found";
        public const string AgendaPact = "pact";   // 2026-10-03 三入口拆分：私盟独立成项


        // ———— 表态标签（UI 与日志共用，避免两处各写字面量）————

        public const string StanceAgree = "agree";
        public const string StanceHold = "hold";
        public const string StanceOppose = "oppose";

        // ⚠️ **2026-09-28 转正**：原总开关 `Enabled`（＝`RoundtableSettings.ClanFoundationEnabled`）**已删**。
        //   立族轨经实机验证通过 ⇒ **功能常开**，不再有"关态"这一路：
        //   · MCM 的「立族（实验）」项已移除（`RoundtableSettings` 属性 ＋ EN/CNs 两个 `crt_*` 键同步删除）；
        //   · 原"关态零新增"守卫（`ClanFoundationEngine` 5 处 ＋ 本文件 1 处 ＋ `RoundtableSubModule` 菜单条件）
        //     与两条旧路（`PrivyCouncilUI` 旧政治议程块、`RoundtableEngine.IsPlayerProposer` 旧口径）**一并删除**；
        //   · 保留本注释，是因为"这条轨曾经有开关"是读懂若干历史 CHANGELOG 段落的前提（别当它没存在过）。

        // ══════════════════════════════════════════════════════════════════
        //  参会者
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 一名参会者及其表态。
        /// ⚠️ **表态不参与结果**——族长决断制下它只是"给族长看的信息"（用户口径二）。
        /// </summary>
        public sealed class Attendee
        {
            /// <summary>英雄对象（造人 / 取画像 / 日志用）。</summary>
            public Hero Hero;

            /// <summary>true = 流浪者同伴；false = 家族领主。界面据此**分两栏**。</summary>
            public bool IsCompanion;

            /// <summary>等级（界面按此降序，重要的人排前面）。</summary>
            public int Level;

            /// <summary>倾向：<see cref="StanceAgree"/> / <see cref="StanceHold"/> / <see cref="StanceOppose"/>。</summary>
            public string Stance = StanceHold;

            /// <summary>展示用名字。</summary>
            public string Name => Hero?.Name?.ToString() ?? "?";
        }

        /// <summary>
        /// 取参会者名单——**家族领主与流浪者同伴分别取、不合并**（§3.4 A）。
        ///
        /// ⚠️ **族长（玩家本人）不在其中**：族长是**决断者**，不是"表态者"（用户口径二）。
        /// </summary>
        /// <param name="clan">家族（通常为 `Clan.PlayerClan`）；null 时回两个空表。</param>
        /// <param name="lords">家族领主（`AliveLords` 去掉族长本人）。</param>
        /// <param name="companions">流浪者同伴（`Companions`）。</param>
        public static void CollectAttendees(Clan clan, out List<Hero> lords, out List<Hero> companions)
        {
            lords = new List<Hero>();
            companions = new List<Hero>();
            if (clan == null) return;

            var leader = clan.Leader;

            // 家族领主：用 AliveLords（lord 口径），**不用 Heroes**（会把同伴混进来）
            foreach (var h in clan.AliveLords)
                if (h != null && h != leader) lords.Add(h);

            // 流浪者同伴：Companions 才是"玩家队伍里的同伴"口径，
            // **不要用 Hero.IsWanderer 去全世界捞**（那会把未招募的自由流浪者也捞进来，《立族稿》§4.3.1 B）
            foreach (var h in clan.Companions)
                if (h != null) companions.Add(h);
        }

        // ══════════════════════════════════════════════════════════════════
        //  表态
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 算一名参会者对某议题的倾向。
        ///
        /// 判据**复用本 MOD v1.5.0 的五特质画像**（<see cref="RoundtableEngine.GetHeroTraitProfile"/>）：
        /// 每个议题给一组"支持画像"与"反对画像"，用点积差与一个**宽带**比较——
        /// 正值够大 ⇒ 赞成，负值够大 ⇒ 反对，中间 ⇒ 保留。
        ///
        /// ⚠️ **本方法的输出绝不影响结果**（族长决断制）。它的用途只有两个：
        /// ① 界面展示（让族长知道家里怎么看）；② 日志留痕（红线 4：打印**真正算出的**倾向）。
        /// </summary>
        public static string ComputeStance(Hero hero, string agenda)
        {
            var profile = RoundtableEngine.GetHeroTraitProfile(hero);

            // 参数序与 TraitProfile.Normalize 一致：(勇武, 算计, 荣誉, 仁慈, 慷慨)
            TraitProfile like, dislike;
            switch (agenda)
            {
                case AgendaFound:
                    // 立族（分家）：重名节 / 慷慨者愿给族人开枝散叶的机会；重算计者怕削弱自家
                    like = TraitProfile.Normalize(0.15f, 0.10f, 0.35f, 0.20f, 0.20f);
                    dislike = TraitProfile.Normalize(0.20f, 0.50f, 0.10f, 0.10f, 0.10f);
                    break;

                case AgendaPolitics:
                default:
                    // 私盟：重算计者乐见"多一个盟友多一条路"；重名节者慎于盟誓
                    like = TraitProfile.Normalize(0.15f, 0.45f, 0.15f, 0.15f, 0.10f);
                    dislike = TraitProfile.Normalize(0.20f, 0.15f, 0.35f, 0.15f, 0.15f);
                    break;
            }

            // 中性线即 TraitProfile.Neutral（1/5）。点积差落在 0 附近时算"保留"。
            float score = profile.Dot(like) - profile.Dot(dislike);
            if (score > StanceBand) return StanceAgree;
            if (score < -StanceBand) return StanceOppose;
            return StanceHold;
        }

        /// <summary>
        /// 表态的"中立带宽"：点积差绝对值小于它即判"保留"。
        /// 取 0.03 —— 归一化画像与任何画像的点积都集中在 1/5 附近，差值本就很小；
        /// 带宽过小会让所有人都是赞成/反对（表态失去信息量），过大则人人都是"保留"。
        /// </summary>
        private const float StanceBand = 0.03f;

        /// <summary>一次算齐全部参会者的表态（界面与日志共用同一份结果，避免两处各算一遍）。</summary>
        public static List<Attendee> BuildAttendees(Clan clan, string agenda)
        {
            CollectAttendees(clan, out var lords, out var companions);

            var list = new List<Attendee>();
            foreach (var h in lords)
                list.Add(new Attendee { Hero = h, IsCompanion = false, Level = h.Level, Stance = ComputeStance(h, agenda) });
            foreach (var h in companions)
                list.Add(new Attendee { Hero = h, IsCompanion = true, Level = h.Level, Stance = ComputeStance(h, agenda) });

            return list.OrderByDescending(a => a.Level).ToList();
        }

        /// <summary>倾向标签 → 当前语言的短词（赞成 / 保留 / 反对）。</summary>
        public static string StanceLabel(string stance)
        {
            switch (stance)
            {
                case StanceAgree: return Localizer.Get("clan_stance_agree");
                case StanceOppose: return Localizer.Get("clan_stance_oppose");
                default: return Localizer.Get("clan_stance_hold");
            }
        }

        /// <summary>
        /// 某议题的表态汇总（**多行文本**，供界面详情带 ＋ 日志）。
        /// 领主与同伴**分两栏**呈现（§3.4 A 的界面要求）。
        /// </summary>
        public static string DescribeStances(Clan clan, string agenda)
        {
            var all = BuildAttendees(clan, agenda);
            var sb = new StringBuilder();

            var lords = all.Where(a => !a.IsCompanion).ToList();
            var comps = all.Where(a => a.IsCompanion).ToList();

            if (lords.Count > 0)
            {
                sb.AppendLine(Localizer.Get("clan_meeting_lords_header"));
                foreach (var a in lords)
                    sb.AppendLine("  " + Localizer.Get("clan_meeting_stance_row", a.Name, StanceLabel(a.Stance)));
            }

            if (comps.Count > 0)
            {
                sb.AppendLine(Localizer.Get("clan_meeting_companions_header"));
                foreach (var a in comps)
                    sb.AppendLine("  " + Localizer.Get("clan_meeting_stance_row", a.Name, StanceLabel(a.Stance)));
            }

            if (all.Count == 0)
                sb.AppendLine(Localizer.Get("clan_meeting_no_one"));

            sb.Append(Localizer.Get("clan_meeting_decree_note"));
            return sb.ToString();
        }

        /// <summary>
        /// 家族概况一行（等级 / 影响力 / 封地 / 领主数 / 同伴数）——
        /// 为什么要有：家族会议在"人少"时若只显示表态区会显得空，概况行让界面始终有内容（《两级体系》§八 风险 2）。
        /// </summary>
        public static string DescribeClanStatus(Clan clan)
        {
            if (clan == null) return "";

            int fiefs = clan.Fiefs?.Count() ?? 0;
            int lords = 0, comps = 0;
            CollectAttendees(clan, out var lordList, out var compList);
            lords = lordList.Count;
            comps = compList.Count;

            return Localizer.Get("clan_meeting_status", clan.Name, clan.Tier,
                (int)clan.Influence, fiefs, lords, comps);
        }

        /// <summary>
        /// 家族会议日志行（`[家族会议]` 段）——**常开**（2026-09-28 转正：原总开关已删）。
        /// 表态一律走 **`LogError`**（不受「详细日志」开关控制）：它是"族长为什么这么决断"的唯一事后依据。
        /// </summary>
        public static void LogMeeting(Clan clan, string agenda)
        {
            if (clan == null) return;

            var all = BuildAttendees(clan, agenda);
            string detail = all.Count == 0
                ? Localizer.Get("clan_meeting_no_one_short")
                : string.Join(" / ", all.Select(a =>
                    $"{a.Name}({(a.IsCompanion ? "伴" : "领")}·{StanceLabel(a.Stance)})"));

            RoundtableDiagnostics.LogError(
                $"[家族会议] {clan.Name}｜议程 {AgendaName(agenda)}｜参会 {all.Count} 人：{detail}");
        }

        /// <summary>议程标识 → 当前语言的议题名（日志与界面共用）。</summary>
        public static string AgendaName(string agenda)
        {
            switch (agenda)
            {
                case AgendaFound: return Localizer.Get("clan_agenda_found");
                case AgendaPolitics: return Localizer.Get("clan_agenda_politics");
                default: return agenda ?? "?";
            }
        }
    }
}
