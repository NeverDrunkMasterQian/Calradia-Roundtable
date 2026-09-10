using System;
using System.Linq;
using System.Reflection;
using TaleWorlds.MountAndBlade;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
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
                _harmony = new Harmony("CalradiaRoundtable");
                Log("Harmony 实例创建成功（0Harmony 已加载）");
                // Phase 3：AI 注入层。Patch 目标经反射探针确认（见 docs/项目报告 §4.3 修订）：
                //   DefaultMobilePartyAIModel.ShouldConsiderAttacking/Avoiding（派对层）
                //   DefaultDiplomacyModel.GetScoreOfDeclaringWar/Peace、GetDecisionMakingThreshold（外交层）
                //   DefaultPartySizeLimitModel.CalculateMobilePartyMemberSizeLimit（规模层）
                // 蓝图原列的 MobilePartyAI.DecideRecruitment / ClanAI.CalculateSupportForPolicy 在 1.5.2 不存在，
                // 真实扩展点是 Default*Model 的公开虚方法；PatchAll 自动发现并应用本程序集内全部 [HarmonyPatch]。
                _harmony.PatchAll();
                Log("Harmony PatchAll 成功：全部 Patch 已应用");
            }
            catch (Exception ex)
            {
                // 某个 Patch 目标方法签名与 1.5.2 不匹配 → 记录详情但不崩溃
                Log($"OnSubModuleLoad 异常（已跳过，不影响游戏启动）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                // 尝试逐个 Patch 以定位具体失败的 Patch
                try { TryPatchIndividually(); }
                catch (Exception ex2) { Log($"TryPatchIndividually 异常: {ex2.Message}"); }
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
                    // 组装根注入（2026-09-11 分层整理）：把表现层接到核心的 UI 端口上。
                    // 本类是全 MOD 唯一同时认识 Core 与 UI 的地方（组装根的正当职责）——
                    // 核心其余代码只通过 UiPort 发"请求展示"，不再认识任何具体弹窗类。
                    UiPort.Register(new UiPortHost());

                    // 每次新开或读档都重置内存状态缓存，避免上一次战局的状态残留到本次。
                    // 时序说明（P4）：本行为先 AddBehavior 注册、其 SyncData 才在之后执行，
                    // 因此此处清理不会抹掉读档恢复的数据——持久化状态正是由 SyncData 在本调用之后灌回的。
                    RoundtableEngine.ClearStates();
                    FiefAuctionEngine.Reset();   // 分封竞标的据点易主快照随战局重建
                    StateManager.ResetFatigueCache();   // 国民度的交战计数缓存随战局重建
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

            // 城池分配（御前会议议题之一）：两级问询，先选城再选处置/申领
            FiefCouncilUI.ProcessPending();

            // 主动协防 / 催办分封（御前会议议题，仅君主可议）
            DefenseCouncilUI.ProcessPending();
            FiefExpediteUI.ProcessPending();

            // 议政体（御前会议议题，仅君主可议）：两级问询——选政体，再确认代价与不忠震荡
            GovernmentUI.ProcessPending();

            // M1 连通性测试：自绘 Gauntlet 界面（验证 prefab/ScreenBase/ViewModel 链路，稳定后可删）
            CalradiaRoundtable.UI.Gauntlet.CouncilTestScreen.ProcessPending();

            // 设置变更即时落盘（覆盖 MCM 自动持久化未生效的情况）
            SettingsPersistence.Tick();
        }

        /// <summary>
        /// 注册对话选项：玩家与本国任意领主（家族领袖）交谈时，可「召开御前会议」，
        /// 主动重开圆桌会议（重新议事、随时改换战略）。对话结尾先 EndConversation，
        /// 实际开会延后到下一帧（由 RoundtableEngine.ProcessPendingManualCouncil 落地），
        /// 避开对话菜单与问询框同帧互相吞噬。
        /// </summary>
        private static void RegisterConversationLines(CampaignGameStarter starter)
        {
            // 只挂 **lord_talk**（领主对话的**常规主菜单**）：这样本选项与原生对话选项**并列显示**，
            // 而不是另起一屏把常规选项顶掉。
            //
            // 教训（2026-09-10）：此前为"让玩家找得到"而额外挂了 lord_start（对话**入口**节点），
            // 结果第一屏就只剩本选项、覆盖了常规对话。入口节点不该挂功能选项——
            // 真要追加入口，也应让输出 token 指回 lord_talk 且不影响原生分支。
            // 【2026-09-11 回归修复】原实现在此**只**挂 `lord_talk`，而实测证明它无效：
            //   · 与本国王族对话时，日志里 `[御前会议] 对话判定` **0 条** → 选项压根没被构建
            //     （`AddPlayerLine` 对**不存在的 token 静默忽略**：不报错、不崩、无日志）；
            //   · `lord_talk` 在游戏全部 XML 中**不存在**，DLL 里的命中全是 C# 方法名
            //     （`conversation_lord_talk_game_on_condition`），并非可用的对话节点 token。
            //
            // 00-09-10 那条"改为只挂 lord_talk、去掉 lord_start"的修复因此是**静默回归**——
            // 此前选项能出现，靠的一直是 `lord_start`；去掉它，功能就无声无息地消失了。
            //
            // 现改为**多 token 探针**：三个候选各挂一条、条件里带各自的 token 标记。
            // 跑一次看日志里哪条标记被打印，即可确定本版本真正的对话节点，随后只保留那一条。
            // 这是"用实测代替猜测"：对话节点 id 由引擎内部定义，无法从 XML/DLL 可靠推出。
            string text = Localizer.Get("privycouncil_option");
            AddPrivyProbe(starter, "lord_talk", text);
            AddPrivyProbe(starter, "lord_pretalk", text);
            AddPrivyProbe(starter, "lord_start", text);

            // 注：议题（战略决议 / 分配城市等）不在对话里选，
            // 而在御前会议开议后的「议事单」上挑选——见 PrivyCouncilUI。
        }

        /// <summary>
        /// 御前会议对话项的显示条件：按玩家身份区分该找谁议事。
        ///   · 统治者家族（君主）→ 本国**任意**家族族长皆可召见（君主召见诸卿）；
        ///   · 封臣 → 只能觐见**统治者家族的族长**请其代为召集（封臣无权自行召集诸卿）。
        /// 两者都要求：对方是家族族长，且与玩家同属一国。
        ///
        /// **内含诊断日志（排查用）**：只要和本国任一家族族长对话就会留一行。
        /// 若日志里**完全看不到**「[御前会议] 对话判定」行，说明是输入 token 没对上
        /// （选项压根没被构建），而非条件不满足——这正是本次"封臣找不到入口"的头号嫌疑。
        /// </summary>
        /// <summary>
        /// 把一个探针注册到指定对话 token 上。**仅用于定位真实节点**，找到后应删掉多余的。
        /// 每条探针的 id 不同、条件闭包里带自己的 token 名，便于从日志区分是谁被求值。
        /// </summary>
        private static void AddPrivyProbe(CampaignGameStarter starter, string token, string text)
        {
            starter.AddPlayerLine(
                "calradia_roundtable_privycouncil_" + token,
                token, token, text,
                () => PrivyCouncilCondition(token),
                PrivyCouncilConsequence, 200);
        }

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

            bool ok = isLeader && sameKingdom && (playerRuler || isRulerClan);

            // 只在本国族长这一"近失"情形下留痕，避免与无关 NPC 的对话把日志刷爆。
            // **务必带上 token 名**：这正是判定"哪个 token 真正生效"的唯一依据。
            if (isLeader && sameKingdom)
            {
                RoundtableDiagnostics.LogError(
                    $"[御前会议] 对话判定(token={token})：对方={partner.Name}"
                    + $" 我方是君主={playerRuler} 对方是统治家族={isRulerClan}"
                    + $" → {(ok ? "显示" : "不显示")}");
            }
            return ok;
        }

        private static void PrivyCouncilConsequence()
        {
            var kingdom = Clan.PlayerClan?.Kingdom;
            Campaign.Current?.ConversationManager?.EndConversation();
            RoundtableEngine.RequestManualCouncil(kingdom);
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
