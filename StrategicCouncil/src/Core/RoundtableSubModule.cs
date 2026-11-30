using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.MountAndBlade;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.Core;
using HarmonyLib;
using CalradiaRoundtable.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.UI;
using System.IO;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// MOD 入口：加载时初始化 Harmony，游戏开始时注册 Campaign 行为。
    /// 设计依据：蓝图 §五 技术栈。
    /// </summary>
    public class RoundtableSubModule : MBSubModuleBase
    {
        private Harmony _harmony;

        protected override void OnSubModuleLoad()
        {
            try
            {
                Log("== OnSubModuleLoad 开始 ==");

                // **启动自报（2026-10-03 立）**：一行写明"**跑的是哪一份 DLL ＋ 构建时间**"——
                // 存在理由：曾出现"用户以为没部署、其实是被打开了旧构建的界面"的排查弯路；有这一行一眼可见。
                try
                {
                    string selfPath = "?";
                    try { selfPath = System.Reflection.Assembly.GetExecutingAssembly().Location; } catch { }
                    string builtAt = "?";
                    try { builtAt = System.IO.File.GetLastWriteTime(selfPath).ToString("yyyy-MM-dd HH:mm:ss"); } catch { }
                    Log($"[圆桌] 载入 DLL：{selfPath}｜构建时间 {builtAt}｜进程 {System.Diagnostics.Process.GetCurrentProcess().Id}");
                }
                catch (Exception exSelf) { Log($"[圆桌] 启动自报失败（不影响运行）：{exSelf.GetType().Name}: {exSelf.Message}"); }
                _harmony = new Harmony("CalradiaRoundtable");
                Log("Harmony 实例创建成功（0Harmony 已加载）");
                // Phase 3：AI 注入层。Patch 目标经反射探针确认（见 docs/项目报告 §4.3 修订）：
                //   DefaultMobilePartyAIModel.ShouldConsiderAttacking/Avoiding（派对层）
                //   DefaultDiplomacyModel.GetScoreOfDeclaringWar/Peace、GetDecisionMakingThreshold（外交层）
                //   DefaultPartySizeLimitModel.CalculateMobilePartyMemberSizeLimit（规模层）
                // 蓝图原列的 MobilePartyAI.DecideRecruitment / ClanAI.CalculateSupportForPolicy 在 1.5.2 不存在，
                // 真实扩展点是 Default*Model 的公开虚方法；PatchAll 自动发现并应用本程序集内全部 [HarmonyPatch]。
            HarmonyPatches.MarriageRecordPatch.Install(_harmony);
            // **v2.0 三批**：P-LEAD 目标为 private 方法，不能靠属性扫描 ⇒ 手动挂载。
            HarmonyPatches.V2LeaderSelectionPatch.Install(_harmony);
            _harmony.PatchAll();
                Log("Harmony PatchAll 成功：全部 Patch 已应用");
            }
            catch (Exception ex)
            {
                // 某个 Patch 目标方法签名与 1.5.2 不匹配 → 记录详情但不崩溃
                Log($"OnSubModuleLoad 异常（已跳过，不影响游戏启动）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                // **P1-10（2026-10-01 交叉审核）**：`PatchAll()` 在**首个**失败处抛异常，但**此前已成功的补丁仍在**。
                // 若直接逐个重挂，已成功的会被再挂一遍 ⇒ **效果翻倍**（本机 0Harmony 2.4.2 实验实证：
                // `postfixes` 1 → 2 且**不抛异常**），表现为外交/AI 权重被放大成平方。
                // 故**先按本 MOD 的 harmony id 全量摘除**，再逐个重挂 —— 保证重挂幂等。
                try
                {
                    _harmony.UnpatchAll(_harmony.Id);
                    Log("已按 harmony id 摘除本轮已挂补丁（避免重挂翻倍），改为逐个重挂");
                }
                catch (Exception exUn)
                {
                    Log($"UnpatchAll 失败（将直接逐个重挂，存在翻倍风险）：{exUn.Message}");
                }

                // 尝试逐个 Patch 以定位具体失败的 Patch
                try { TryPatchIndividually(); }
                catch (Exception ex2) { Log($"TryPatchIndividually 异常: {ex2.Message}"); }

            }
        }

        /// <summary>
        /// 全部模块加载完毕、主菜单出现之前调用一次。**这里是整条语言轨的关键时序点**：
        ///
        /// ① 先 <see cref="SettingsPersistence.Load"/>：把 MOD 自己存的语言**恢复到 MCM 下拉项**上。
        ///    必须在这里做——MCM 对本 MOD 根本不落盘，且遗留的 settings.txt 只写类型名、存不下下拉值，
        ///    而 OnGameStart 里的那次 Load 要等玩家进战役，主菜单阶段打开 MCM 面板时语言还是默认项。
        /// ② 再按恢复后的语言覆盖 `crt_*` 文本（见 <see cref="GameTextOverride"/>）。
        ///
        /// **MCM 每次打开面板都会重新解析文案**（反编译实证：`SettingsVM.RefreshValues` 取标题时
        /// 触发本 MOD 的 <see cref="GameTextOverride.Sync"/>，随后逐级刷新分组 / 条目 / 提示），
        /// 故改旋钮后**重开一次面板即可生效，无需重启**；第 ② 步只是保证"主菜单阶段首次打开"就对。
        /// 另：游戏 `ChangeLanguage` 会清空本地化表，覆盖器每次调用都自检并在被清空时补写
        /// （见 GameTextOverride），这正是"切英文面板仍中文"曾经的真因。
        /// 日志里三个值（存档 / MCM 下拉 / 最终语言）是排查语言问题的第一现场，勿删。
        /// </summary>
        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            try
            {
                SettingsPersistence.Load();
                var settings = RoundtableSettings.Instance;
                var dropdown = settings == null ? null : settings.ModLanguage;
                var english = Localizer.IsEnglish;
                GameTextOverride.Sync(english);
                Log($"语言轨同步：存档={SettingsPersistence.PeekModLanguage()} / MCM下拉={(dropdown == null ? "(未就绪)" : dropdown.SelectedValue)}"
                    + $" → 面板文案按（{(english ? "English" : "简体中文")}）覆盖");
            }
            catch (Exception ex)
            {
                // 面板文案同步失败只影响"面板语言"，绝不能拖累启动。
                Log($"语言轨同步失败（面板将跟随游戏语言，其余功能不受影响）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 逐个尝试 Patch，精确定位哪个目标方法签名不匹配。
        ///
        /// 清单由反射扫描本程序集内全部带 [HarmonyPatch] 的类型得出，而非手写死——
        /// 补丁会随功能迭代不断增加，靠手工维护清单迟早漏登记；
        /// TargetScorePatch 正因漏写进清单，PatchAll 失败后连重试机会都没有，
        /// 静默失效了整个 AI 目标引导功能。改为自动发现后，新增补丁无需再动这里。
        /// </summary>
        private void TryPatchIndividually()
        {
            Type[] patchTypes;
            try
            {
                patchTypes = Assembly.GetExecutingAssembly().GetTypes()
                    .Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Any())
                    .OrderBy(t => t.Name)
                    .ToArray();
                Log($"反射扫描到 {patchTypes.Length} 个 Patch 类，逐个重试");
            }
            catch (Exception ex)
            {
                Log($"扫描 Patch 类失败: {ex.GetType().Name}: {ex.Message}");
                return;
            }

            foreach (var t in patchTypes)
            {
                try { _harmony.CreateClassProcessor(t).Patch(); Log($"  OK   {t.Name}"); }
                catch (Exception ex) { Log($"  FAIL {t.Name}: {ex.Message}"); }
            }
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarter)
        {
            try
            {
                if (game.GameType is Campaign)
                {
                    var starter = (CampaignGameStarter)gameStarter;

                    // 语言：由 MCM 下拉项 RoundtableSettings.ModLanguage 单一控制，与游戏语言
                    // 完全脱钩（见 Localizer.IsEnglish）。这里**无需**任何语言初始化——
                    // 自绘输出在每次取值时实时读旋钮，改完立即生效。

                    // 组装根注入（2026-09-11 分层整理）：把表现层接到核心的 UI 端口上。
                    // 本类是全 MOD 唯一同时认识 Core 与 UI 的地方（组装根的正当职责）——
                    // 核心其余代码只通过 UiPort 发"请求展示"，不再认识任何具体弹窗类。
                    UiPort.Register(new UiPortHost());

                    // 每次新开或读档都重置内存状态缓存，避免上一次战局的状态残留到本次。
                    // 时序说明（P4）：本行为先 AddBehavior 注册、其 SyncData 才在之后执行，
                    // 因此此处清理不会抹掉读档恢复的数据——持久化状态正是由 SyncData 在本调用之后灌回的。
                    RoundtableEngine.ClearStates();
                    FiefAuctionEngine.Reset();   // 分封竞标的据点易主快照随战局重建
                    ArmyInfluenceLedger.Reset();  // 四批：军团实付账为运行期，换局/读档清空
                    WarMeritTracker.Reset();     // 战功账本同为内存态：读档后由新战斗重建（见其类注释）
                    StateManager.ResetCaches();   // 战局重建：交战计数 ＋ **敌国聚落缓存**（P1-4）
                    // **P3 §6.4（2026-10-01 交叉审核）**：**跨战局静态残留**一并清掉——上面清的是"引擎内存态"，
                    // 这里清"握在 UI/探针/待办上的静态"（旧局的 `Kingdom`/`Hero` 引用、界面挂起回调、诊断签名）。
                    // 读档与新开局都会走这里（与上面几行的语义一致：内存态随战局重建）；**幂等**，
                    // 任何一项失败只留痕。刻意**不含**"会议已弹过去重"（那条读档不清，见
                    // `RoundtableEngine.ResetPlayerCouncilShown` 的注释）。
                    RoundtableSessionReset.ForNewSession();
                    starter.AddBehavior(new RoundtableBehavior());
                    starter.AddBehavior(new RoundtableObserver());

                    // ⑧ 御前会议：注册对话选项，让玩家主动召集圆桌会议（见 RegisterConversationLines）
                    RegisterConversationLines(starter);

                    // 恢复持久化的设置（MCM 对本 MOD 自动写盘未生效，由 SettingsPersistence 接管）
                    SettingsPersistence.Load();

                    // 加载即留痕：确认 MOD 真的被游戏加载了
                    RoundtableDiagnostics.LogAndNotify(Localizer.Get("loaded"));
                    // 诊断：始终写入，确认 OnGameStart 确实触发（排除"行为未注册"的可能）
                    RoundtableDiagnostics.LogError($"[OnGameStart] 已触发，王国数={Kingdom.All.Count}");
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[OnGameStart] 异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>新开战役：清掉"本届界面已弹过"的进程内去重，保证开局那一届必定弹出。</summary>
        public override void OnNewGameCreated(Game game, object initializerObject)
        {
            base.OnNewGameCreated(game, initializerObject);
            try
            {
                if (game.GameType is Campaign) RoundtableEngine.ResetPlayerCouncilShown();
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[OnNewGameCreated] 异常：{ex.Message}");
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);

            // **P0-2 后半（2026-10-01 交叉审核）**：每帧入口是**最后一道防线** ⇒ 整段补**顶层兜底**。
            // 任何一处（含日后新增的 ProcessXxx）漏了护栏，也不至于冒泡进游戏主循环、
            // 中断该帧后续逻辑（含 `SettingsPersistence.Tick()`），且日志无痕。
            // ⚠️ 本 try 块内的既有代码**刻意保持原缩进**（最小 diff：这是兜底，不是重排）。
            try
            {


            // ⚠ 必须放在本 tick **所有** ProcessXxx 之前（2026-09-21）：推进 M2 界面的帧号。
            //   M2ChoiceScreen 的"同帧登记 → 下一帧挂层"判定依赖它；若排在后面，
            //   本帧的登记会被判成"已到下一帧"，时序修复失效。
            CalradiaRoundtable.UI.Gauntlet.M2ChoiceScreen.BeginFrame();
            CalradiaRoundtable.UI.Gauntlet.M2TextScreen.BeginFrame();

            // 圆桌会议第二阶段弹窗（点名具体目标）：本 tick 不受游戏暂停影响，
            // 因此问询暂停游戏时仍能正常触发。
            RoundtableUI.ProcessPendingInquiry();

            // 分封圆桌的挂起弹窗（出价 / 军功贷款），同样不受游戏暂停影响
            FiefAuctionUI.ProcessPending();

            // 玩家君主的分封决策界面（免费分封 / 拍卖 / 自己留下）
            FiefGrantUI.ProcessPending();

            // 封臣玩家参与的分封角逐会议（收买 / 让位 / 君主定夺）
            FiefContestUI.ProcessPending();

            // 补弹读档后被挂起的玩家圆桌会议（回到大地图即补上，最多延后，不丢失）
            RoundtableEngine.ProcessPendingPlayerCouncil();

            // ⑧ 御前会议：落地玩家在对话中主动召集的圆桌会议请求（延后到对话结束后执行）
            RoundtableEngine.ProcessPendingManualCouncil();

            // ⑨ 协防请求：落地玩家君主待裁决的协防请援界面（挂起下一帧，避免同帧被吞）
            DefenseRequestUI.ProcessPending();

            // 御前会议：先出示议事单（选议题），再落到对应功能——同样挂起下一帧
            PrivyCouncilUI.ProcessPending();

            // 家族会议（2026-09-21 · 《两级会议体系》）：**家事**议事单——与御前会议并列的独立一级，
            // 入口是"与自己家族成员对话"或"据点菜单"，同样挂起下一帧落地。
            ClanMeetingUI.ProcessPending();

            // 待批立族动议的审批流程（2026-09-21 · P3a）：由御前会议议事单的「待批动议」项触发，
            // 三级递进（选动议 → 批准/否决 → 指定封地），同样一帧只推进一级。
            ClanMotionUI.ProcessPending();

            // 城池分配（御前会议议题之一）：两级问询，先选城再选处置/申领
            FiefCouncilUI.ProcessPending();

            // 主动协防 / 催办分封（御前会议议题，仅君主可议）
            DefenseCouncilUI.ProcessPending();
            FiefExpediteUI.ProcessPending();

            // 议政体（御前会议议题，仅君主可议）：两级问询——选政体，再确认代价与不忠震荡
            GovernmentUI.ProcessPending();

            // 政治生态（御前会议议题，**不限君主**）：两级——一级看人脉全貌并选举措，
            // 二级选定家族执行（结盟 / 结派 / 解盟）
            PoliticalEcologyUI.ProcessPending();

            // 决议选择自绘界面：开屏与"交回后续流程"的交接都挂到下一帧执行
            //（交接会立刻驱动下一屏，与自绘屏同帧会互踩，见 M2CouncilSelectScreen.ProcessPendingHandoff）
            CalradiaRoundtable.UI.Gauntlet.M2CouncilSelectScreen.ProcessPending();
            CalradiaRoundtable.UI.Gauntlet.M2CouncilSelectScreen.ProcessPendingHandoff();

            // 通用选择界面（2026-09-12 全套 UI 重建）：议事单等"列几项让玩家挑"的界面都走它。
            // 开屏与"选中/取消后的交接"都挂到下一帧执行（交接往往会立刻开另一屏，同帧会互踩）。
            CalradiaRoundtable.UI.Gauntlet.M2ChoiceScreen.ProcessPending();
            CalradiaRoundtable.UI.Gauntlet.M2TextScreen.ProcessPending();
            CalradiaRoundtable.UI.Gauntlet.M2TextScreen.ProcessPendingHandoff();
            CalradiaRoundtable.UI.Gauntlet.M2ChoiceScreen.ProcessPendingHandoff();

            // 否决权 · 玩家侧"待表态"队列（**2026-10-04 批次四**）：一次只放一条自绘确认页（同意／婉拒，
            // 各写明后果）；宿主屏不可挂（战斗／对话／攻城结算／菜单）时**原地等**，不消耗请求；防同帧互踩。
            CalradiaRoundtable.UI.ConsentAsk.Tick();

            // **2026-11-01 用户口径**：玩家是君主时，不忠越线的「是否褫夺封地」不自动执行——
            // 队列在 Core（`TreasonDecisionQueue`），本行只驱动 UI 取队首弹「是/否」。
            CalradiaRoundtable.UI.TreasonAsk.Tick();

            // 设置变更即时落盘（覆盖 MCM 自动持久化未生效的情况）
            SettingsPersistence.Tick();
            }
            catch (Exception ex)
            {
                // 顶层兜底：只留痕，绝不再抛（再抛就等于没有兜底）
                RoundtableDiagnostics.LogError(
                    $"[每帧Tick] 顶层异常（已兜住，不影响游戏主循环）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
            }


        /// <summary>
        /// 注册对话选项：玩家与本国任意领主（家族领袖）交谈时，可「召开御前会议」，
        /// 主动重开圆桌会议（重新议事、随时改换战略）。对话结尾先 EndConversation，
        /// 实际开会延后到下一帧（由 RoundtableEngine.ProcessPendingManualCouncil 落地），
        /// 避开对话菜单与问询框同帧互相吞噬。
        /// </summary>
        private static void RegisterConversationLines(CampaignGameStarter starter)
        {
            // 引擎真实对话节点（2026-09-11 反射 **IL 的 ldstr 序列**实证，**修正上一轮的误判**）：
            //
            //   · `hero_main_options` —— **主菜单节点**，玩家可见选项的**唯一正确挂点**。
            //      `LordConversationsCampaignBehavior.AddHeroGeneralConversations` 的 ldstr 序列实证，
            //      原生选项**全部**挂在它下面（调用格式为四元组 `lineId | 节点 | 下一节点 | 文本`）：
            //        main_option_discussions_1 「I want to join your army.」
            //        main_option_discussions_3 「There is something I'd like to discuss.」({=lord_conversations_343})
            //        main_option_discussions_4 「I have a proposal that may spare us both unnecessary bloodshed.」
            //        main_option_questions_1   「I have a quick question.」
            //        hero_give_issue           「I heard you may need some help with a problem?」
            //        main_option_prisoner_interaction 「Can I talk to one of your prisoners?」
            //        clan_member_manage_troops / _inventory 「Let me inspect your troops / equipment.」
            //        player_is_leaving_neutral_or_friendly 「I must leave now.」({=9mBy0qNW})
            //      → 挂这里，本选项才与「有件事我想和你谈谈」「我现在得走了」**并列同框**。
            //
            //   · `lord_pretalk` —— **上一轮的错误挂点，已弃用**。它只是 NPC 台词 `hero_pretalk_2`
            //      「Is there anything else?」所在节点，且该台词的 `next` 就指向 `hero_main_options`；
            //      挂它 → 选项落在"谈完话收尾"那一段，与上述两条**不同框**（实测即用户所报现象：
            //      "被放在了对话结束这段上了"）。
            //
            //   · `lord_start`   —— 对话**入口**节点。曾实测"挂它后原生选项全部不见"，但 `AddPlayerLine`
            //      在语义上**不可能删除别人的选项**，该现象更可能是"本选项以 priority=200 排到首位后被
            //      当成了唯一项"。存疑未复核；本轮不动它，`hero_main_options` 已满足需求。
            //
            //   · `lord_talk`    —— **已证伪**：全 DLL 中只作为 `turn_companion_to_lord_talk*` 的子串出现，
            //      并非独立节点 token。`AddPlayerLine` 对不存在的 token 会**静默忽略**
            //      （不报错、不崩、无日志）——这正是 09-10 "静默回归"的真因。
            //
            // ⚠ 方法论（本轮踩的坑）：**字面量在字符串堆里相邻 ≠ 调用顺序**。本轮先按堆偏移相邻
            //   误判成 `main_option_discussions_2`，实际 IL 里是 `_3`。**只有把方法 IL 的 ldstr 操作数
            //   按序解出来，才能还原真实的 (id, node, next, text) 四元组。**
            // 2026-09-13 二次修正：文案改回 **Localizer 词典**，但**不再固化**。
            //
            // 关键约束：`AddPlayerLine` 收的是**字符串**，且 `CampaignGameStarter` **没有**移除
            // 对话行的 API（已反射确认），"改语言后重新注册"这条路走不通；若只注册一条并在此处
            // 取一次 Localizer，语言就被钉死在进游戏那一刻（用户实测过的老毛病）。
            //
            // 解法：**注册中/英两条行**，用互斥条件按 `Localizer.IsEnglish` 二选一显示——
            // 对话行的条件在**每次生成对话选项时**求值（不是启动时），故改旋钮后下次对话即为新语言，
            // 天生实时，不需要任何重注册机制。两条行 id 必须不同，否则会被当作同一条互相覆盖。
            AddPrivyLine(starter, "calradia_roundtable_privycouncil_zh", "hero_main_options",
                Localizer.GetIn(false, "privycouncil_option"), english: false);
            AddPrivyLine(starter, "calradia_roundtable_privycouncil_en", "hero_main_options",
                Localizer.GetIn(true, "privycouncil_option"), english: true);

            // 注：议题（战略决议 / 分配城市等）不在对话里选，
            // 而在御前会议开议后的「议事单」上挑选——见 PrivyCouncilUI。

            // ⑨ 家族会议（2026-09-21 · 《两级会议体系》§3.4 E）：与**自己家族成员**（领主 / 流浪者同伴）
            //    对话可召开**家事**会议。与御前会议**同一套机制**（中英双行 ＋ priority 200 ＋ 挂 hero_main_options），
            //    差别只在条件（对方是自家人）与出口（ClanMeetingUI）。
            AddClanMeetingLine(starter, "calradia_roundtable_clanmeeting_zh", "hero_main_options",
                Localizer.GetIn(false, "clan_meeting_dialog"), english: false);
            AddClanMeetingLine(starter, "calradia_roundtable_clanmeeting_en", "hero_main_options",
                Localizer.GetIn(true, "clan_meeting_dialog"), english: true);
        }

        /// <summary>
        /// 把「召开御前会议」注册到 `hero_main_options`（领主主菜单节点）上。
        /// 条件闭包里带 token 标记：进对话后若日志**没有** `token=hero_main_options` 行，
        /// 说明该节点未被求值（挂点不对），而非条件不满足——这是唯一的判定依据。
        ///
        /// **优先级必须高于 100（这里用 200）**：`ConversationManager.SortSentences` 用的是
        /// `OrderByDescending`（反射其 IL 实证），即**优先级越大排得越靠前**。原先用默认 100 与原生
        /// 选项同值，同值退化为"后加入的排最后"→ 本选项被挤到长列表**最底部**，玩家在对话界面里
        /// 根本看不到（实测就表现为"找不到召开选项，退出对话时反而弹出了议事单"——其实正是他点到了
        /// 最底下那一条）。用 200 排到**首位**：一眼可见，且不覆盖任何原生选项。
        /// </summary>
        /// <summary>
        /// 结束对话的 outputToken（**2026-09-21 实证** · 《代码规范》§十五）。
        ///
        /// 出处：`ConversationManager` 构造函数里预注册的 stateMap ——
        /// `start=0 / event_triggered=1 / member_chat=2 / prisoner_chat=3 / close_window=4`，
        /// 而 `IsConversationEnded() =&gt; ActiveToken == 4` ⇒ **`"close_window"` 就是"结束对话"这个 token**。
        ///
        /// **为什么必须用它，而不是在 consequence 里调 `EndConversation()`**：
        /// `ConversationManager.ProcessSentence` 的顺序是
        /// `UpdateCurrentSentenceText()` → **`RunConsequence()`（这里跑我们的回调）** → 之后**继续**读
        /// `_currentSentenceText` 与 `SpeakerAgent.Character`（配音/动画）。在 consequence 里结束对话会把
        /// 这两者**当场清空**，而 `ProcessSentence` 毫不知情地继续用 ⇒ **`NullReferenceException`**。
        /// 把它交给 `close_window`：`DoOptionContinue` 会在 `ProcessSentence` **返回之后**发现
        /// `IsConversationEnded()` 为真，才去调 `EndConversation()` —— **位置安全**。
        /// </summary>
        private const string CloseWindowToken = "close_window";

        private static void AddPrivyLine(CampaignGameStarter starter, string lineId, string token,
            string text, bool english)
        {
            // 语言条件放在**最前**：只有当前语言那一条会去跑 PrivyCouncilCondition，
            // 否则两条行都会调用它，诊断日志会在同一时刻重复打两遍。
            // ⚠ 第 3 参（outputToken）必须是 close_window，**不要**改回 token 自身（见 CloseWindowToken 说明）。
            starter.AddPlayerLine(
                lineId,
                token, CloseWindowToken, text,
                () => Localizer.IsEnglish == english && PrivyCouncilCondition(token),
                PrivyCouncilConsequence, 200);
        }

        /// <summary>
        /// 御前会议对话项的显示条件：按玩家身份区分该找谁议事。
        ///   · 统治者家族（君主）→ 本国**任意家族族长**皆可召见（君主召见诸卿）；
        ///     **2026-09-28 起新增一条**：**君主与"自家人"（族中领主 / 流浪者同伴）**对话也可召集；
        ///   · 封臣 → 只能觐见**统治者家族的族长**请其代为召集（封臣无权自行召集诸卿）。
        /// 除新加那条外，其余都要求：对方是家族族长，且与玩家同属一国。
        ///
        /// ⚠️⚠️ **2026-09-28（用户诉求）**：原话「再给玩家为君主时加一个**和开家族会议一样的**
        ///    御前会议接口，要不然每次开会都要**国王找族长**太麻烦了」——
        ///    旧条件下，君主**必须满世界去堵一位本国族长**才能开会；而"家族会议"的入口条件是
        ///    **自家人**（族中领主或同伴），**同伴天天跟在身边** ⇒ 现实中"最常用的那个"反而最难达到。
        ///    ⇒ 现按家族会议**逐字同规**放宽：**君主 × 自家人** ⇒ 显示并可直接召集。
        ///    **只在君主身份放宽**：封臣**照旧**只能觐见统治者家族的族长（《两级体系》口径不变）。
        ///
        /// **内含诊断日志（排查用）**：只要和本国任一家族族长（或君主与自家人）对话就会留一行。
        /// 若日志里**完全看不到**「[御前会议] 对话判定」行，说明是输入 token 没对上
        /// （选项压根没被构建），而非条件不满足。
        /// </summary>
        private static bool PrivyCouncilCondition(string token)
        {
            var partner = Hero.OneToOneConversationHero;
            var playerClan = Clan.PlayerClan;
            if (partner == null || partner == Hero.MainHero) return false;
            if (playerClan?.Kingdom == null) return false;
            if (partner.Clan == null) return false;

            bool isLeader = partner.Clan.Leader == partner;                  // 须是家族族长
            bool sameKingdom = partner.Clan.Kingdom == playerClan.Kingdom;   // 须同属本国
            bool playerRuler = playerClan == playerClan.Kingdom.RulingClan;  // 我方是君主？
            bool isRulerClan = partner.Clan == playerClan.Kingdom.RulingClan;// 对方是统治家族？

            // **自家人**（**2026-09-28 新增**）：与 `ClanMeetingCondition` **两个取数口分别判、
            // 不用 `Clan.Heroes`**（后者把同伴混进领主口径，见《立族稿》§4.3.1 A）。
            bool isOwnFamily = (playerClan.AliveLords != null && playerClan.AliveLords.Contains(partner))
                            || (playerClan.Companions != null && playerClan.Companions.Contains(partner));

            // ⚠️ 雇佣军基线（2026-09-21 · 《两级体系》§3.8）：雇佣军**不得进任何国事入口**。
            //    改走单一判据 IsPlayerProposer —— 它**关态与旧口径逐字等价**，故关态行为一行不变。
            bool proposer = RoundtableEngine.IsPlayerProposer(playerClan.Kingdom);

            bool viaLord = isLeader && sameKingdom && (playerRuler || isRulerClan);
            bool viaOwnFamily = playerRuler && isOwnFamily;    // 新入口（仅君主）
            bool ok = proposer && (viaLord || viaOwnFamily);

            // 只在"近失"情形下留痕，避免与无关 NPC 的对话把日志刷爆。
            // **务必带上 token 名**：这正是判定"哪个 token 真正生效"的唯一依据。
            // ⚠️ 2026-09-28：把**自家人那条**也纳入留痕范围（否则"君主对同伴不显示"时无从取证）。
            if ((isLeader && sameKingdom) || (playerRuler && isOwnFamily))
            {
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 对话判定(token={token})：对方={partner.Name}"
                    + $" 我方是君主={playerRuler} 对方是统治家族={isRulerClan}"
                    + $" 自家人={isOwnFamily}（族长路径={viaLord} 自家人路径={viaOwnFamily}）"
                    + $" → {(ok ? "显示" : "不显示")}");
            }
            return ok;
        }

        /// <summary>
        /// 离开野外遭遇的收尾动作（**2026-09-21 修复"野外开完御前会议掉进战斗确认界面"**）。
        ///
        /// **症状**：在大地图上野外与别家家主相遇 → 进对话 → 点本 MOD 的议事选项 →
        /// 对话结束后**弹出与该家主的遭遇 / 战斗确认界面**（原版 `encounter` 菜单：进攻 / 撤退…），
        /// 而且原版已经在 `PlayerEncounter.StartBattle()` 里把 MapEvent 建了出来。
        ///
        /// **根因（反编译 `TaleWorlds.CampaignSystem.dll` 实证）**——野外遇人走的是原版**遭遇菜单**
        /// `encounter_meeting`（`DefaultEncounterGameMenuModel.GetEncounterMenu`：对"没有 MapEvent 的
        /// 移动队伍"固定返回 `"encounter_meeting"`）。该菜单的 on_init（`EncounterGameMenuBehavior`）是：
        ///
        ///     if (PlayerEncounter.Current != null &amp;&amp; (… || PlayerEncounter.MeetingDone))
        ///     {
        ///         if (PlayerEncounter.LeaveEncounter) { PlayerEncounter.Finish(); SetMoveModeHold(); return; }
        ///         if (PlayerEncounter.Battle == null) PlayerEncounter.StartBattle();  // ← 成战
        ///         GameMenu.SwitchToMenu("encounter");                                 // ← 战斗确认界面
        ///     }
        ///     else PlayerEncounter.DoMeeting();                                       // ← 首次进入，开对话
        ///
        /// `MeetingDone` 由 `DoMeetingInternal()` 在**开对话之前**就置为 true，所以对话一结束，
        /// 这个菜单的 on_init **必然重跑**并落进"已经谈完了"那一支。此时决定"回大地图"还是"开战"的
        /// **唯一开关就是 `PlayerEncounter.LeaveEncounter`**。
        ///
        /// 原版把它交给"我现在得走了"那条线：`hero_main_options → hero_leave → close_window`，
        /// 节点 `hero_leave` 的 consequence 是 `conversation_lord_leave_on_consequence()`，
        /// 它在"野外"这一支（`EncounterSettlement == null &amp;&amp; Settlement.CurrentSettlement == null`）
        /// 里做的事就是 `PlayerEncounter.LeaveEncounter = true;`。
        /// 而本 MOD 的两条议事选项是 `hero_main_options → close_window` **直出**，
        /// 全程没有任何人置这个开关 ⇒ 保持 false ⇒ 被原版判成"谈完不走" ⇒ 开战 + 战斗确认界面。
        ///
        /// **修法**：在 consequence 里补上原版这一步。只置标志、**不自己收尾**——真正的
        /// `Finish() + SetMoveModeHold()` 交给原版 on_init 去做，因此行为与玩家点原生"我该走了"
        /// **逐字一致**，不引入任何新的屏栈操作。
        /// `PlayerEncounter.Current == null`（城里 / 据点内对话）时是**空操作**，故非野外场景零影响。
        /// </summary>
        private static void MarkLeavingEncounter()
        {
            if (PlayerEncounter.Current != null)
            {
                PlayerEncounter.LeaveEncounter = true;
            }
        }

        /// <summary>
        /// 「召开御前会议」对话选项的点击后果（**跑在对话回调里**）。
        ///
        /// **2026-09-21 加护栏**：本方法此前完全裸奔，而它的位置是最坏的——对话回调由游戏对话系统同步调用，
        /// 上面没有任何本 MOD 的 catch，异常会直接冒到对话系统 / 主循环。故障当次的表现是
        /// 「点了选项就没下文，`council_debug.log` 断在上一行『对话判定 … → 显示』」，事后无从取证。
        /// 现包 try/catch，异常必留痕（`LogError` 不受「详细日志」开关控制）。
        /// </summary>
        private static void PrivyCouncilConsequence()
        {
            try
            {
                var kingdom = Clan.PlayerClan?.Kingdom;
                // ⚠ **第一件事**就是登记"离开野外遭遇"（见 MarkLeavingEncounter）。
                //   放在 RequestManualCouncil 之前：即便后面那步抛异常，遭遇也能正常收尾，
                //   不会退化回"谈完不走 → 开战"。
                MarkLeavingEncounter();
                // ⚠ 这里**不再**调 EndConversation()（2026-09-21 两次崩溃的根因，见 CloseWindowToken 说明）：
                //   对话结束改由 outputToken="close_window" 承担 —— 由 ConversationManager 在
                //   ProcessSentence **返回之后**的安全位置执行。在此处结束会让 ProcessSentence
                //   紧接着访问已清空的 _currentSentenceText / SpeakerAgent ⇒ NullReferenceException。
                RoundtableEngine.RequestManualCouncil(kingdom);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 召集入口异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  家族会议入口（2026-09-21 · 《变更案-2026-09-21-两级会议体系》§3.4 E）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// 把「召开家族会议」注册到 `hero_main_options`（与御前会议**同一套机制、同一优先级口径**）。
        ///
        /// 为什么要有对话入口：家族会议是"**家事**"，**跟家里人谈**最自然。
        ///
        /// ⚠️ **2026-09-28 订正**：此处原先写"据点菜单那条是**兜底**（见 `RegisterClanMeetingMenuOptions`）"——
        ///    经全仓核对，**那个方法从来不存在**（只出现在这条注释里，属悬空引用／文档失真）。
        ///    事实是：家族会议**只有对话这一条入口**。若日后需要"据点菜单也能开"，
        ///    再照 `CampaignGameStarter.AddGameMenuOption` 正式补一条（届时需同时补
        ///    `Localizer` 的中英键，因为菜单项文案同对话行一样是**注册时取一次的字符串**）。
        /// </summary>
        private static void AddClanMeetingLine(CampaignGameStarter starter, string lineId, string token,
            string text, bool english)
        {
            // 语言条件放最前（同 AddPrivyLine）：只有当前语言那一条会去跑 ClanMeetingCondition，
            // 否则两条行都会调用它，诊断日志会在同一时刻重复打两遍。
            // ⚠ 第 3 参（outputToken）必须是 close_window（同 AddPrivyLine，见 CloseWindowToken 说明）
            starter.AddPlayerLine(
                lineId,
                token, CloseWindowToken, text,
                () => Localizer.IsEnglish == english && ClanMeetingCondition(),
                ClanMeetingConsequence, 200);
        }

        /// <summary>
        /// 家族会议对话项的显示条件：对方是**玩家自己家族**的人——家族领主（`AliveLords`）
        /// **或流浪者同伴**（`Companions`），且非玩家本人。
        ///
        /// ⚠️ **两个取数口分别判**，不用 `Clan.Heroes`（它把同伴混进领主口径，见《立族稿》§4.3.1 A）。
        /// ⚠️ 总开关关掉时**直接不显示**（口径 8：关态零新增——改动前没有这条对话项）。
        /// </summary>
        private static bool ClanMeetingCondition()
        {
            var partner = Hero.OneToOneConversationHero;
            if (partner == null || partner == Hero.MainHero) return false;

            var playerClan = Clan.PlayerClan;
            if (playerClan == null) return false;

            bool isLord = playerClan.AliveLords != null && playerClan.AliveLords.Contains(partner);
            bool isCompanion = playerClan.Companions != null && playerClan.Companions.Contains(partner);

            // 留痕（与 PrivyCouncilCondition 同规）：判断"选项没出现"到底是条件不满足、还是节点压根没被求值
            if (isLord || isCompanion)
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 对话判定(token=hero_main_options)：对方={partner.Name} "
                    + $"领主={isLord} 同伴={isCompanion} → 显示");
            }

            return isLord || isCompanion;
        }

        /// <summary>
        /// 家族会议对话项的点击后果——**跑在对话回调里**，故与 <see cref="PrivyCouncilConsequence"/> 同规加护栏。
        /// </summary>
        private static void ClanMeetingConsequence()
        {
            try
            {
                var kingdom = Clan.PlayerClan?.Kingdom;
                // ⚠ 同 PrivyCouncilConsequence：先登记"离开野外遭遇"（见 MarkLeavingEncounter，
                //   漏掉它则野外开完家族会议同样会掉进战斗确认界面）。
                MarkLeavingEncounter();
                // ⚠ 同 PrivyCouncilConsequence：**不在此处结束对话**，交给 outputToken="close_window"。
                UiPort.RequestClanMeeting(kingdom);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[家族会议] 召集入口异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void Log(string msg)
        {
            try
            {
                string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, RoundtableConstants.LogFileName),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}\n");
            }
            catch { /* 日志写入失败则静默 */ }
        }
    }
}
