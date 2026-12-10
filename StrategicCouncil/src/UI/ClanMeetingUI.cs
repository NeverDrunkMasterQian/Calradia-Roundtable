using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;   // Settlement（双轨·家主点地）
using TaleWorlds.Core;          // MBInformationManager
using TaleWorlds.Library;       // InquiryElement / MultiSelectionInquiryData
using CalradiaRoundtable.Core;
using CalradiaRoundtable.UI.Gauntlet;

namespace CalradiaRoundtable.UI
{
    /// <summary>
    /// 家族会议（家事）· 议事单（2026-09-21 立 · 变更案《两级会议体系》§3.4）。
    ///
    /// 定位：**家事在家族内定**——私盟派系、立族动议等"桌下的事"从御前会议搬到这里，
    /// **族长决断**（不投票），成员表态**仅展示**。
    ///
    /// 与 <see cref="PrivyCouncilUI"/> 的关系：**同一个展示层范式**（都装进 <see cref="M2ChoiceScreen"/>），
    /// 差别只在**议事内容**与**决断方式**——不是两套界面代码，而是同一套控件的两份数据装配。
    ///
    /// 沿用本 MOD 的"登记 → 下一帧落地"范式（`_showing` 递进），避开对话菜单与问询框同帧互吞。
    /// </summary>
    public static class ClanMeetingUI
    {
        /// <summary>
        /// 「不拆地、改出钱」这个选项的**哨兵 Id**（**双轨制 · 2026-09-21**）——
        /// 家主自有封地够多、地轨可走时，仍留一条"主动改走钱轨"的路（双轨是**二择一**，不是强制）。
        /// ⚠️ 用 `__` 前后缀开头的串，与 `Settlement.StringId` 的格式不会撞车。
        /// </summary>
        private const string PayGoldChoiceId = "__pay_gold__";

        private static Kingdom _pending;
        private static bool _showing;

        /// <summary>是否已因"当前不在可挂屏"而挂起并留过一次痕（防刷屏）。</summary>
        private static bool _waitingForMapScreen;

        /// <summary>由入口（对话项）调用：登记一次家族会议，下一帧出示议事单。</summary>
        public static void Request(Kingdom kingdom)
        {
            _pending = kingdom;
            _waitingForMapScreen = false;
        }

        /// <summary>
        /// 由 RoundtableSubModule.OnApplicationTick 每帧驱动。
        ///
        /// ⚠ **2026-09-21 新增"等大地图"闸门**：家族会议的入口是"跟队伍里的同伴 / 族人说话"，
        /// 这在**据点菜单**里最常发生；而那种对话结束之后，顶层屏回到的是**据点菜单屏**而不是大地图，
        /// 直接挂层会被 <see cref="M2LayerHost"/> 的"只在地图屏上挂"检查拒绝 —— 表现为"点了没反应"。
        /// 故此处**保持挂起**，等玩家出城、TopScreen 变回地图屏时自动开议（只留一次痕，不刷屏）。
        /// </summary>
        public static void ProcessPending()
        {
            if (_showing || _pending == null) return;

            if (!M2LayerHost.CanOpenNow())
            {
                // 非可挂屏（**据点菜单**等）⇒ **保持挂起**，等玩家出城、TopScreen 变回可挂屏时自动开议。
                //
                // ⚠ **绝不代为退屏**（2026-09-21 二次订正 · **血泪教训**）：上一版在"家族界面"上会调
                //   `ScreenManager.PopScreen()` 替玩家退出那一层，**实测导致画面卡在加载态**——
                //   拆屏会连带激活下一层（地图屏），而此刻地图屏刚被激活、**尚未稳住**，
                //   紧接着往它挂层就定格住了。
                //   现改为**根本不动屏**：家族界面本身已列入可挂屏（见 `M2LayerHost.IsAllowedHost`），
                //   界面直接叠上去即可——不切屏、不悬空，玩家关掉界面后仍留在家族界面。
                //   据点菜单仍**只等不代退**：那是玩家自己的操作上下文，替他关掉就是打断。
                if (!_waitingForMapScreen)
                {
                    _waitingForMapScreen = true;
                    RoundtableDiagnostics.LogError(
                        "[家族会议] 当前不在可挂屏（多半是在据点菜单里发起的）：已挂起，回到大地图后自动开议");
                    // **2026-09-30 加固（用户口径「先做加固吧」）**：挂起期此前**只有日志**，玩家反复点却不知道为何没反应 ⇒ 补一条可见提示
                    RoundtableDiagnostics.Notify(Localizer.Get("notify_council_pending"));
                }
                return;
            }

            _waitingForMapScreen = false;

            var kingdom = _pending;
            try
            {
                // **P0-1（2026-10-01 交叉审核）**：被拒（屏已开/已有挂起/无选项）时不置 `_showing`，
                // 否则本入口在**本次存档内永久打不开**（无回调可复位）。
                int accepted = M2ChoiceScreen.AcceptedCount;
                ShowAgenda(kingdom);
                if (M2ChoiceScreen.AcceptedCount == accepted)
                {
                    RoundtableDiagnostics.LogError("[家族会议] 议事单未受理 ⇒ 本次请求丢弃，入口保持可用");
                    Reset();
                    return;
                }
                _showing = true;
            }
            catch (Exception ex)
            {
                // 与其余自绘屏同规：弹窗构造抛异常必须复位，否则该入口会被永久卡住
                RoundtableDiagnostics.LogError($"[家族会议] 议事单异常：{ex.GetType().Name}: {ex.Message}");
                Reset();
            }
        }

        private static void Reset()
        {
            _showing = false;
            _pending = null;
            _waitingForMapScreen = false;
        }

        private static void ShowAgenda(Kingdom kingdom)
        {
            var clan = Clan.PlayerClan;
            if (clan == null)
            {
                Reset();
                return;
            }

            var items = BuildAgenda(clan);
            if (items.Count == 0)
            {
                // 空单必须在这里拦掉：M2ChoiceScreen 会拒绝没有选项的请求，
                // 而此刻 _showing 仍为 true —— 不复位这个入口就再也开不了。
                RoundtableDiagnostics.LogError("[家族会议] 无可议议程，界面未开");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_meeting_none"));
                Reset();
                return;
            }

            string headLine = ClanMeetingEngine.DescribeClanStatus(clan);

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("clan_meeting_title"),
                HeadLine = headLine,
                SubLine = Localizer.Get("clan_meeting_hint"),
                FootNote = Localizer.Get("clan_meeting_footnote"),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("clan_meeting_confirm"),
                CancelLabel = Localizer.Get("clan_meeting_cancel"),
                LogTag = "[家族会议]",
                OnConfirm = ids =>
                {
                    Reset();
                    if (ids != null && ids.Count > 0) Route(kingdom, ids[0]);
                },
                OnCancel = Reset,
            });
            return;
        }

        /// <summary>
        /// 家族会议议程——**只有家事**。
        ///
        /// 现两项：**私盟与派系**（2026-09-21 自御前会议迁来，见《两级体系》§3.3）、**立族动议**。
        /// 每项的 `Detail` 塞该议题的**成员表态汇总**（领主 / 同伴分栏）——这样"表态"就借着
        /// `M2ChoiceScreen` 的详情带展示出来，不需要新控件。
        /// </summary>
        private static List<M2ChoiceItem> BuildAgenda(Clan clan)
        {
            var items = new List<M2ChoiceItem>();

        // ① 私盟（家事，2026-10-03 由"私盟与派系"拆出）——只看与办私盟，动作行不再与派系混在一起
        // **2026-10-07 用户**：右列说明**下移**到左下角详情框；原详情里的**家族成员表态**
        // （`DescribeStances`）**已删**（用户："原文本框的内容是家族成员对条目的意见，现在没用了"）。
        items.Add(new M2ChoiceItem(
            ClanMeetingEngine.AgendaPact,
            Localizer.Get("clan_agenda_pact"),
            "",   // 右列清空（说明已在左下角）
            true, null,
            Localizer.Get("clan_agenda_pact_hint") + "\n"
            + Localizer.Get("clan_agenda_pact_detail")));

        // ② 派系（家事）——看派系全貌；训示或建议
        items.Add(new M2ChoiceItem(
            ClanMeetingEngine.AgendaPolitics,
            Localizer.Get("clan_agenda_faction"),
            "",
            true, null,
            Localizer.Get("clan_agenda_faction_hint") + "\n"
            + Localizer.Get("clan_agenda_faction_detail")));
        // ③ 立族动议（家事）——P3a 接"选人 ＋ 御前审批"，本批只到"可见 ＋ 族长决断"
        // **2026-10-25 用户口径**：每个家族只允许一次立族 ⇒ 已达上限（或已有待批动议）时**置灰并写明原因**，
        // 不静默消失、也不让玩家点进去才被拒（`M2ChoiceItem.Enabled=false` 的既有语义正是"点了只显示原因"）。
        string foundBlock = ClanFoundationEngine.HasReachedFoundLimit(clan)
            ? Localizer.Get("clan_found_clan_limit")
            : ClanFoundationEngine.HasPendingFoundMotion(clan)
                ? Localizer.Get("clan_found_motion_pending")
                : !FiefLimitPolicy.ExceedsNeed(clan) && !FiefLimitPolicy.HasManpowerSurplus(clan)
                    ? Localizer.Pick(
                        $"无立族压力（自由人手 {FiefLimitPolicy.FreeHands(clan)}，封地 {FiefLimitPolicy.FiefCount(clan)}/{FiefLimitPolicy.SoftCap(clan)}）——无需分家",
                        $"No founding pressure (free hands {FiefLimitPolicy.FreeHands(clan)}, fiefs {FiefLimitPolicy.FiefCount(clan)}/{FiefLimitPolicy.SoftCap(clan)}) - no need to split")
                    : null;
        items.Add(new M2ChoiceItem(
            ClanMeetingEngine.AgendaFound,
            Localizer.Get("clan_agenda_found"),
            "",
            foundBlock == null, foundBlock,
            Localizer.Get("clan_agenda_found_hint") + "\n"
            + Localizer.Get("clan_agenda_found_detail")));

            return items;
        }

        /// <summary>按所选的**家事**议程跳到对应功能。</summary>
        private static void Route(Kingdom kingdom, string agenda)
        {
            switch (agenda)
            {
case ClanMeetingEngine.AgendaPact:
                // 私盟页（2026-10-03 三入口拆分：私盟 / 派系 / 立族各自独立）
                ClanMeetingEngine.LogMeeting(Clan.PlayerClan, agenda);
                // **2026-10-07**：带入口身份 —— 一级标题应为**家族会议**（用户：从家族会议进的私盟页不该写"御前会议"）。
            PoliticalEcologyUI.RequestAs(kingdom, 0, "家族会议", "私盟");
                return;

                
                case ClanMeetingEngine.AgendaPolitics:
                    // 私盟 / 派系 / 人脉：**复用既有界面，只换入口**（该方法与类一字未动）
                    ClanMeetingEngine.LogMeeting(Clan.PlayerClan, agenda);
                    PoliticalEcologyUI.RequestAs(kingdom, 1, "家族会议", "派系");   // 派系页（带入口身份）
                    return;

                case ClanMeetingEngine.AgendaFound:
                    // P3a（2026-09-21）：接上**动议链的第一级**——选人 ＋ 产出动议。
                    // 第二级（御前审批）在 PrivyCouncilUI 的 motion 项；真正建族在 P3b。
                    RouteFound(kingdom);
                    return;

                default:
                    return;
            }
        }

        /// <summary>
        /// **该人是否会作为"户主"（新族长）被展开**——与 `ClanFoundationEngine.BuildMigrateSetForChosen`
        /// 的归一规则**同源**：已婚女性（配偶同族、成年、不是族长）⇒ 丈夫当家；其余本人当家。
        /// ⚠️ 界面只用它写说明，**不参与取人**（取人仍以 Core 为准，避免两处口径漂移）。
        /// </summary>
        private static bool IsHouseholdHead(Hero h, Clan clan)
        {
            if (h == null || clan == null) return false;
            if (h == clan.Leader || h.IsChild) return false;
            if (h.Spouse == clan.Leader) return false;
            if (h.IsFemale && h.Spouse != null && h.Spouse.Clan == clan
                && h.Spouse != clan.Leader && !h.Spouse.IsChild) return false;
            return true;
        }

        /// <summary>
        /// 立族选人屏的一行（**2026-10-31 扩池**）：身份（同伴/族人）＋ 等级 ＋ **户主说明**。
        /// 户主说明不可省：选中已婚女性时新族长是她的丈夫，玩家必须在点之前知道这件事。
        /// </summary>
        private static M2ChoiceItem BuildFoundMemberItem(Hero h, Clan clan, string kind)
        {
            bool asHead = IsHouseholdHead(h, clan);
            string detail = (asHead
                    ? ""
                    : Localizer.Pick("（已婚女性：其丈夫将出任新族长）", " (married woman: her husband will lead the new clan)"))
                + Localizer.Pick("本人及其同族配偶与子女一并随迁。",
                                 "She/he and any same-clan spouse and children move together.");
            return new M2ChoiceItem(
                h.StringId,
                h.Name?.ToString() ?? "?",
                Localizer.Pick($"{kind} · 等级 {h.Level}", $"{kind} · Lv {h.Level}"),
                true, null, detail);
        }

        /// <summary>
        /// 立族动议 · **第一级**（家事）：族长选人 → 产出 <see cref="ClanMotionRecord"/>。
        ///
        /// 流程（《立族稿》§4.1 调用链）：
        ///   ① **查动议资格**——沿用 <see cref="RoundtableEngine.IsPlayerProposer"/>：
        ///      **雇佣军服务期内不可提**（立族必须入国，而雇佣军的 `Clan.Kingdom` 只是临时归属，
        ///      **走不通国事那一级**，§3.5 末段）。⚠️ 此限**只管立族动议**，不影响家族会议本身。
        ///   ② **选人**——本路径是"玩家提议"，来源为 `Clan.PlayerClan.Companions`
        ///      **＋ `AliveLords` 里的成年族人**（**2026-10-31 扩池**：用户要求能选自己的儿子女儿；
        ///      仍**不**用 `Hero.IsWanderer` 全世界捞，那会把未招募的自由流浪者也算进来，§4.3.1 B）。
        ///   ③ **产出动议**——随迁集合经 <see cref="ClanFoundationEngine.BuildMigrateSetForChosen"/>
        ///      展开（按户归一：选中已婚女性时丈夫当户主；本人 ＋ 同族配偶子女随迁）。
        ///
        /// ⚠️ 本方法**不建族、不改任何游戏对象**（红线 8）——真正建族等御前会议批准后由 P3b 执行。
        /// </summary>
        private static void RouteFound(Kingdom kingdom)
        {
            var clan = Clan.PlayerClan;
            if (clan == null) { Reset(); return; }

            // ⓪ **每族终身一次**（**2026-10-25 用户口径**）——与 AI 侧 `ShouldClanFoundAsSource` 同一把尺。
            //   ⚠️ 这里仍要拦一次（议事单置灰只是展示层）：入口可能从旧界面 / 挂起请求进来。
            if (ClanFoundationEngine.HasReachedFoundLimit(clan))
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族动议被拒：{clan.Name} 已经立过一次族"
                    + $"（每族终身上限 {ClanFoundationEngine.MaxFoundingsPerSourceClan} 次）");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_clan_limit"));
                return;
            }
            if (ClanFoundationEngine.HasPendingFoundMotion(clan))
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族动议被拒：{clan.Name} 已有一条待批的立族动议（同源不重复提）");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_motion_pending"));
                return;
            }

            // ① 动议资格：雇佣军 / 未入国者不可提（立族必须入国）
            if (!RoundtableEngine.IsPlayerProposer(kingdom))
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族动议被拒：{clan.Name} 无动议资格"
                    + "（雇佣军服务期内不可提立族动议；立族须先入国）");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_no_qualify"));
                return;
            }

            // ② **人力/封地压力之一才算够格**（**2026-12-11 封地曲线 · 用户口径**）：
            //    人力富余（R ≥ 1，分人）或封地超限（N > SoftCap，分地）——两者互斥，故取 OR。
            if (!FiefLimitPolicy.ExceedsNeed(clan) && !FiefLimitPolicy.HasManpowerSurplus(clan))
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族动议被拒：{clan.Name} 自由人手 {FiefLimitPolicy.FreeHands(clan)}（需 ≥1）"
                    + $" 且封地 {FiefLimitPolicy.FiefCount(clan)} ≤ 软上限 {FiefLimitPolicy.SoftCap(clan)} ⇒ 无立族压力");
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    $"本家族自由人手 {FiefLimitPolicy.FreeHands(clan)}（未富余），封地 {FiefLimitPolicy.FiefCount(clan)} 处也未超上限 {FiefLimitPolicy.SoftCap(clan)}——无需分家。",
                    $"Your clan has {FiefLimitPolicy.FreeHands(clan)} free hands (no surplus) and {FiefLimitPolicy.FiefCount(clan)} fiefs within the cap ({FiefLimitPolicy.SoftCap(clan)}) - no need to split."));
                return;
            }

            // ② 取人：**流浪者同伴 ＋ 本族族人**（**2026-10-31 扩池**，用户："可选人物里要有自己的儿子女儿"）
            var companions = new List<Hero>();
            foreach (var h in clan.Companions)
                if (h != null) companions.Add(h);

            // 族人：家族领主（`AliveLords`）去掉族长本人 / 未成年 / 族长的配偶（整户不可分，2026-09-26 口径）。
            // ⚠️ 仍**不用 `Clan.Heroes`**——它把同伴混进领主口径（《立族稿》§4.3.1 A 的实证明示）。
            var kin = new List<Hero>();
            foreach (var h in clan.AliveLords)
            {
                if (h == null || h == clan.Leader || h.IsChild) continue;
                if (h.Spouse == clan.Leader) continue;
                kin.Add(h);
            }

            if (companions.Count == 0 && kin.Count == 0)
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族动议被拒：{clan.Name} 既没有可指派的同伴，也没有可外放的成年族人");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_no_companion"));
                return;
            }

            // ③ 选人界面（多选）：两栏标注身份、各自等级降序。
            //    ⚠️ 选中的是**已婚女性**时，**其丈夫出任新族长**（Core 的 `BuildMigrateSetForChosen` 归一），
            //       故这一屏必须写清"谁会被视为户主"，否则玩家会以为选中的本人当家。
            var items = new List<M2ChoiceItem>();
            foreach (var h in companions.OrderByDescending(h => h.Level))
                items.Add(BuildFoundMemberItem(h, clan, Localizer.Pick("同伴", "companion")));
            foreach (var h in kin.OrderByDescending(h => h.Level))
                items.Add(BuildFoundMemberItem(h, clan, Localizer.Pick("族人", "kin")));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("clan_found_pick_title"),
                HeadLine = Localizer.Get("clan_found_pick_head"),
                SubLine = Localizer.Get("clan_found_pick_sub"),
                FootNote = Localizer.Get("clan_found_pick_footnote", ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)),
                Items = items,
                MultiSelect = true,          // 指定 N 名（N ≥ 1）
                PrimaryLabel = Localizer.Get("clan_found_pick_confirm"),
                CancelLabel = Localizer.Get("clan_meeting_cancel"),
                LogTag = "[家族会议]",
                OnConfirm = ids => RouteFoundFief(clan, ids),
                OnCancel = Reset,
            });
            return;
        }

        /// <summary>
        /// 立族动议 · **第一级的第二步：定代价轨（双轨制 · 2026-09-21）**。
        ///
        /// 用户口径：**家主提动议时先看是否符合分封地**（自家城镇 / 城堡够不够），
        /// **封地不够就下退到给钱**。故此处：
        ///   · 自家封地 ≥ <see cref="ClanFoundationEngine.SourceOfferFiefMinFiefs"/> ⇒ 出「点地」屏，
        ///     由家主**点名拆自家哪一块**，该意向随动议一路带上御前会议
        ///     （⇒ 这正是旧版**丢掉**、君主**收不到**的那条信息）；
        ///   · 不够 ⇒ **不弹屏、直接下退钱轨**，产出不带地的动议。
        ///
        /// ⚠️ 本方法只产出**动议**，**不拆任何地**（红线 8）——准不准拆由君主的第二级选择定
        /// （<see cref="ClanMotionUI"/>），真正易主在 `ClanFoundationEngine.Found()` ⓪ + ⑭。
        /// </summary>
        private static void RouteFoundFief(Clan clan, List<string> chosenIds)
        {
            if (clan == null || chosenIds == null || chosenIds.Count == 0)
            {
                Reset();
                RoundtableDiagnostics.LogError("[家族会议] 立族动议未产出：没有指定任何同伴");
                return;
            }

            var own = ClanFoundationEngine.SourceOwnFiefs(clan);
            if (own.Count < ClanFoundationEngine.SourceOfferFiefMinFiefs)
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族·代价轨：{clan.Name} 自有封地 {own.Count} 块"
                    + $"（＜ {ClanFoundationEngine.SourceOfferFiefMinFiefs} 块的拆分门槛，§4.9 C-1 拆分后须留一块）"
                    + $"⇒ **封地不够，下退到给钱**（主家出 {ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)} 立族钱）");
                CreateFoundMotion(clan, chosenIds, "");
                return;
            }

            ShowFoundFiefPicker(clan, chosenIds, own);
        }

        /// <summary>
        /// **家主点地**（地轨入口）——把自己名下的城镇 / 城堡列出来，让家主点名**要拆哪一块**。
        ///
        /// ⚠️ 候选池就是 <see cref="ClanFoundationEngine.SourceOwnFiefs"/>（**稳定排序**，只含城镇 / 城堡，
        /// 且已按"拆完须留一块"过滤是不可能在提案期做的——**门槛留给御前**，因为批不批还不一定）。
        /// 末项固定给一条"不拆地、改出钱"，让双轨真正是**二择一**。
        /// </summary>
        private static void ShowFoundFiefPicker(Clan clan, List<string> chosenIds, List<Settlement> own)
        {
            var items = own.Select(s => new M2ChoiceItem(
                s.StringId,
                s.Name?.ToString() ?? "?",
                Localizer.Get("clan_found_fief_row_hint"),
                true, null,
                Localizer.Get("clan_found_fief_row_detail", s.Name?.ToString() ?? "?"))).ToList();

            items.Add(new M2ChoiceItem(
                PayGoldChoiceId,
                Localizer.Get("clan_found_pay_gold"),
                Localizer.Get("clan_found_pay_gold_hint", ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)),
                true, null,
                Localizer.Get("clan_found_pay_gold_detail", ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom))));

            M2ChoiceScreen.Request(new M2ChoiceRequest
            {
                Title = Localizer.Get("clan_found_fief_pick_title"),
                HeadLine = Localizer.Get("clan_found_fief_pick_head", ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)),
                SubLine = Localizer.Get("clan_found_fief_pick_sub"),
                FootNote = Localizer.Get("clan_found_fief_pick_footnote", ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)),
                Items = items,
                MultiSelect = false,
                PrimaryLabel = Localizer.Get("clan_found_fief_pick_confirm"),
                CancelLabel = Localizer.Get("clan_meeting_cancel"),
                LogTag = "[家族会议]",
                OnConfirm = ids =>
                {
                    string id = ids != null && ids.Count > 0 ? ids[0] : null;
                    CreateFoundMotion(clan, chosenIds, id == PayGoldChoiceId ? "" : id);
                },
                OnCancel = Reset,
            });
            return;
        }

        /// <summary>
        /// 由选人 ＋ **代价轨**结果**产出立族动议**（两级链第一级的出口）。
        /// 走 `LogError` 留痕：动议是"国事那一级"的全部依据，事后必须能查"谁提的、带谁走、**走哪条轨**"（红线 4）。
        /// </summary>
        /// <param name="offeredSettlementId">
        /// **家主提议拆出的自家封地**（地轨载体）——空串表示**钱轨**（无地可拆或家主主动改走钱轨）。
        /// 这个值会**随动议一起**上御前会议，让君主看得见"家主想拿哪块地出来"
        /// （旧版的断点正是这条信息没传上去）。
        /// </param>
        private static void CreateFoundMotion(Clan clan, List<string> chosenIds, string offeredSettlementId)
        {
            Reset();

            if (clan == null || chosenIds == null || chosenIds.Count == 0)
            {
                RoundtableDiagnostics.LogError("[家族会议] 立族动议未产出：没有指定任何同伴");
                return;
            }

            // **回认池必须与选人屏同源**（2026-10-31 扩池）：同伴 ＋ 本族族人。
            // ⚠️ 若只在 `Companions` 里回认，界面上选中的子女会被**静默丢掉**（"选了却没迁走"）。
            var pool = new List<Hero>();
            foreach (var h in clan.Companions)
                if (h != null) pool.Add(h);
            foreach (var h in clan.AliveLords)
            {
                if (h == null || h == clan.Leader || h.IsChild) continue;
                if (h.Spouse == clan.Leader) continue;
                pool.Add(h);
            }

            var chosen = new List<Hero>();
            foreach (var h in pool)
                if (h != null && chosenIds.Contains(h.StringId)) chosen.Add(h);

            if (chosen.Count == 0)
            {
                RoundtableDiagnostics.LogError("[家族会议] 立族动议未产出：指定的人已不在队伍或家族中");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_no_companion"));
                return;
            }

            // **按户归一 ＋ 去重**（2026-10-31）：选中已婚女性 ⇒ 丈夫当户主；夫妻都点 ⇒ 只展开一次。
            // 返回集合首位 = 新族长（`Found` 的 `members[0]`）。
            var members = ClanFoundationEngine.BuildMigrateSetForChosen(chosen, clan);
            if (members.Count == 0)
            {
                RoundtableDiagnostics.LogError(
                    "[家族会议] 立族动议未产出：随迁集合为空（选中者或其户主是族长／未成年）");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_no_companion"));
                return;
            }

            // ⚠️ **2026-09-26 用户裁决**：「分家以后源家族**至少要保留一个完整家庭**，如果不能满足的话
            //    **不能提起动议**」。A 路径（AI 分家）的同一判据在 `ClanFoundationEngine.PickCouple` 里
            //    （取人时就卡死）；**B 路径（玩家指派同伴）走的是另一条取人函数**，故在这里单独把关——
            //    否则玩家可以用"指定同伴"绕开这条下限，把自家掏成残壳。
            //    ⚠️ 触发条件必须是"**本来有、迁完就没了**"（`before ≥ 1 && after < 1`），**不是** `after < 1`：
            //    玩家自家若**本来就没有完整家庭**（孤身一人 ＋ 只有同伴），B 路径**不该**因此被禁——
            //    那不是在掏空源家族，而"禁止孤身贵族立族"会把本功能直接堵死。
            //    A 路径（`PickCouple`）不需要这一层：候选本身必是同族夫妻 ⇒ `before` 天然 ≥ 1。
            int familiesBefore = ClanFoundationEngine.CountIntactFamilies(clan);
            int familiesAfter = ClanFoundationEngine.CountIntactFamilies(clan, members);
            if (familiesBefore >= 1 && familiesAfter < 1)
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 立族动议未产出：**分家后源家族将不剩一个完整家庭**"
                    + $"（{clan.Name}｜完整家庭 {familiesBefore} → {familiesAfter}"
                    + $"｜随迁 {members.Count} 人：{string.Join(",", members.Select(m => m.Name?.ToString()))}）");
                RoundtableDiagnostics.Notify(Localizer.Get("clan_found_no_family"));
                return;
            }

            int day = (int)CampaignTime.Now.ToDays;

            var motion = ClanMotionRegistry.Create(clan, clan.Leader, members, day, offeredSettlementId);
            if (motion == null)
            {
                RoundtableDiagnostics.LogError("[家族会议] 立族动议未产出：随迁集合为空");
                return;
            }

            // 表态留痕（与其余议程同规：打印**真正算出的**倾向）
            ClanMeetingEngine.LogMeeting(clan, ClanMeetingEngine.AgendaFound);

            bool fiefTrack = !string.IsNullOrEmpty(offeredSettlementId);
            var offered = fiefTrack
                ? Settlement.All.FirstOrDefault(s => s != null && s.StringId == offeredSettlementId)
                : null;
            string offeredName = offered?.Name?.ToString() ?? (offeredSettlementId ?? "");

            // ⚠️ **受理排期**（2026-09-25 二次订正 · 用户反馈"提了动议、等了三天没反应"）：
            //    受理已与御前会议**解耦** ⇒ **必须当场告诉玩家"何时给答复"**，否则
            //    "提了没人管"的观感会以另一种形式回来。玩家是君主时仍由他自己在御前会议裁决。
            string acceptance = clan.Kingdom == null
                ? "未入国 ⇒ 暂无君主可裁"
                : RoundtableEngine.IsPlayerRuler(clan.Kingdom)
                    ? "玩家是君主 ⇒ 待他在御前会议裁决"
                    : $"AI 君主受理：满 {ClanFoundationEngine.MotionApprovalDelayDays} 天"
                      + $"（第 {day + ClanFoundationEngine.MotionApprovalDelayDays} 天）即裁";

            RoundtableDiagnostics.LogError(
                $"[家族会议] 动议已产出：{motion.Id}｜来源 {clan.Name}｜提议者 {clan.Leader?.Name}"
                + $"｜新族长 {members[0].Name}（户主口径：选中已婚女性时由其丈夫出任）"
                + $"｜随迁 {members.Count} 人：{string.Join(",", members.Select(m => m.Name?.ToString()))}"
                + (fiefTrack
                    ? $"｜代价轨 **地轨**（家主拟拆自家封地「{offeredName}」，待君主准拆）"
                    : $"｜代价轨 **钱轨**（主家出 {ClanFoundationEngine.SourceSupportGoldFor(Clan.PlayerClan?.Kingdom)} 立族钱，封地请君主划）")
                + $"｜提案日 {day}｜{acceptance}");

            string schedule = clan.Kingdom == null
                ? Localizer.Get("motion_schedule_no_kingdom")
                : RoundtableEngine.IsPlayerRuler(clan.Kingdom)
                    ? Localizer.Get("motion_schedule_ruler")
                    : Localizer.Get("motion_schedule_ai",
                        ClanFoundationEngine.MotionApprovalDelayDays,
                        day + ClanFoundationEngine.MotionApprovalDelayDays);

            RoundtableDiagnostics.Notify(fiefTrack
                ? Localizer.Get("clan_found_motion_created_fief", members.Count, offeredName, schedule)
                : Localizer.Get("clan_found_motion_created_gold",
                    members.Count, ClanFoundationEngine.SourceSupportGold, schedule));
        }
    }
}
