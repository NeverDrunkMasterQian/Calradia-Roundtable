using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;      // MapEvent：战功账本订阅据点战结算
using TaleWorlds.CampaignSystem.Settlements;   // Settlement：读档恢复决议时按 StringId 解析目标据点
using TaleWorlds.SaveSystem;                   // IDataStore：选择性持久化
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 主 Campaign 行为：监听每日 Tick，按「战况变化」驱动圆桌会议，并每日执行轻量状态更新。
    ///
    /// 触发模型的变更（本次重构的核心）：
    ///   旧模型按「定期会期」开会，并由 MOD 依据决议直接下达宣战（TryEnforceResolutions）。
    ///   这套做法带来一整类无法收尾的问题：决议每天被重新执行，玩家手动议和后又被次日
    ///   的"决议执行"重新宣战，休战形同无法确认；而负责去重的运行期状态在当时「存档纯洁」
    ///   的约束下又无法持久化，读档即失效（P4 起已改为选择性持久化，见代码规范 §八）。
    ///   新模型把开关交还给"宣战"这一事件本身：战况一变（宣战或被宣战）才开会，
    ///   会议只裁定"这一仗打多狠、打到什么程度才收手"，不再代玩家决定打不打。
    ///   于是自动宣战的代码连同它存在的问题一起消失——没有自动宣战，就没有可被推翻的休战。
    ///
    /// 触发优先级（每日每国至多召开一次）：
    ///   1. 新开战线（WarOpened）—— 最主要的场景，矛头指向新战线；
    ///   2. 决议目标已停战（TargetLost）—— 决议落空，冷却后重开重定方针；
    ///   3. 和平期兜底（Peacetime）—— 长期无战事也要定期议事，否则 MOD 在和平期彻底静默。
    /// </summary>
    public class RoundtableBehavior : CampaignBehaviorBase
    {
        /// <summary>
        /// 存档 key。刻意启用与旧版 "council_states" 不同的新名字：
        /// 旧 key 下可能残留着 List&lt;Kingdom&gt; 那颗雷的载体数据，任何对它的读取都可能触发卡死；
        /// 换名字即彻底切断与旧数据的关联，旧残留交由引擎自行忽略（见 RoundtableSaveDefiner 注释）。
        /// </summary>
        // ⚠️ **2026-10-06 批 4「硬切」**：`_v1` → `_v2`（**故意换 key**）。
        //    原因：本批给 `RoundtableSaveState` **重排了 `[SaveableProperty]` 编号**（按域分组）——
        //    编号就是字段在存档里的身份，重排后若仍读旧 key 的数据，会**静默错读**（比报错难查得多）。
        //    换 key ⇒ 旧数据**不被读入**（＝本版"不兼容老档"的落地方式），新数据写在新 key 下。
        //    ⚠️ **只有这一个 key 换**：`SpiritKey`／`SocialKey`／`ClanMotionKey`／`ClanFoundKey` 的类型布局
        //    **没动** ⇒ 保持原 key，**玩家的私盟/派系/账本/立族记录照旧保留**（硬切 ≠ 无谓多丢）。
        private const string SaveKey = "calradia_roundtable_states_v2";

        /// <summary>
        /// 国家精神的存档 key（2026-09-11 新增）。**刻意与 <see cref="SaveKey"/> 分开**：
        /// 精神是**累积型**状态（有平滑记忆 + 参与正反馈，见 ApplySpiritSnapshot），必须持久化；
        /// 但若把字段加进已注册的 `RoundtableSaveState`，就得换 key 并**一次性丢弃**玩家现有的
        /// 国民度/决议/贷款/不忠记录。改用一个新 key 存 `Dictionary&lt;string, float&gt;`
        /// （KingdomId → 精神）即可复用**已注册**的容器定义，旧存档零影响、不丢任何数据；
        /// 旧存档没有这个 key，读出来是空表，精神由 EnsureNationalSpiritInitialized 兜底算出。
        /// </summary>
        private const string SpiritKey = "calradia_roundtable_spirit_v1";

        /// <summary>
        /// **政治生态**的存档 key（2026-09-11 政体更新）：政体 + 私盟 + 派系。
        ///
        /// 自成一份的理由同 <see cref="SpiritKey"/>：不碰已注册的 `RoundtableSaveState`，
        /// 从而不必换 key、不丢旧存档数据。旧存档无此 key ⇒ 空表 ⇒ 政体走固定表、
        /// 私盟派系从零积累（可接受的退化）。
        /// </summary>
        private const string SocialKey = "calradia_roundtable_social_v1";

        /// <summary>
        /// **待批立族动议**的存档 key（2026-09-21 · P3a）。
        ///
        /// 自成一份的理由同 <see cref="SocialKey"/>：不碰已注册的 `RoundtableSaveState`，
        /// 从而不必换 key、不丢旧存档数据。旧存档无此 key ⇒ 空表 ⇒ 没有待批动议（正常起点）。
        /// </summary>
        private const string ClanMotionKey = "calradia_roundtable_clanmotion_v1";

        /// <summary>
        /// **立族记录**的存档 key（2026-09-21 · P3b · 《立族稿》§六）。
        ///
        /// 自成一份的理由同 <see cref="ClanMotionKey"/>：不碰已注册类型、不必换 key、旧存档零影响。
        /// ⚠️ 它**不参与任何判定**（只是事后追溯与验收读数的账本），故读档恢复失败也无害。
        /// </summary>
        private const string ClanFoundKey = "calradia_roundtable_clanfound_v1";

        /// <summary>
        /// **立族动议积压清理**的存档标记（2026-09-25 订正 · 老档迁移）。
        ///
        /// 自成一份的理由同 <see cref="ClanMotionKey"/>（不碰已注册类型、旧存档零影响）。
        /// **为什么需要一个布尔标记**：修复前 AI 侧"自批不执行"（`Found()` 全仓只有一个调用点），
        /// 动议只进不出、积到数百条（2026-09-25 实测 342 条）。存量若不清，修复后第一次会议会把
        /// 它们**集体批准并执行** ⇒ 一瞬间凭空冒出几百个家族。清理必须**只跑一次**——不能每次读档都清，
        /// 否则会把修复后**新提的正常动议**一并作废。
        /// 旧存档无此 key ⇒ false ⇒ **跑一次清理**（正是"存量"该有的行为）。
        /// </summary>
        private const string MotionPurgeKey = "calradia_roundtable_motionpurge_v1";

        private bool _firstTickAfterLoad = true;

        /// <summary>积压清理是否已做过（经 <see cref="MotionPurgeKey"/> 落盘；**只跑一次**）。</summary>
        private bool _motionPurgeDone;

        public override void RegisterEvents()
        {
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            // **v2.0 三批**：P-TICK 已证 HourlyTickEvent 为无参 IMbEvent；默认关时方法首行返回。
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);

            // 战功账本（2026-09-16）：据点战一结束就记功，并据此下调参战家族的不忠。
            //
            // 挂在这里而非 RoundtableObserver：记功会**直接改不忠值**（参战 −1），
            // 属于"状态变更"而不是"观测"，与 Observer 的只读职责分开——
            // 免得后人以为观察者不该写状态，把这个订阅挪走而悄悄掐断战功来源。
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, WarMeritTracker.OnMapEventEnded);
            // **战争目标 · 掠夺记账**（**2026-09-28**）：骚扰档的"搞定"＝预定村镇**全被掠夺**，
            // 而"被掠夺"是会随时间恢复的**状态** ⇒ 必须在事件里**记一次就留在账本**（每日轮询会漏）。
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, WarObjectiveEngine.OnMapEventEnded);
            // **战争目标 · 据点易主当刻判达成**（**2026-09-30** · 变更案《停战复核参与感》A 条）：
            // 每日收口太晚——原版停战可能在同一天抢先落地，届时账本先被清、复核永远不开
            // （第 26317 天实测）。挂易主事件 ⇒ 取城**当刻**就判一次达成、当刻举手开会。
            // ⚠️ 事件签名经反射核实：IMbEvent<Settlement, bool, Hero, Hero, Hero, ChangeOwnerOfSettlementDetail>。
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(
                this, WarObjectiveEngine.OnSettlementOwnerChanged);
        }

        /// <summary>
        /// 存档钩子——**选择性持久化**（变更案 §7.1，P4）。
        ///
        /// 自 P4 起放弃"存档完全纯洁"的旧原则：战争疲劳、当前决议这类状态若读档即清零，
        /// 变更案想要的"战争要有长期代价"就永远立不起来（读档洗掉疲劳即可白嫖一场持久战）。
        /// 于是改为挑关键状态持久化：
        ///   · 持久化：国民度四项、当前决议、开会计时、军功贷款、家族不忠记录；
        ///   · 不持久化：进行中的竞标 ActiveAuctions、战线偏好、短期游说状态、UI 状态。
        ///
        /// 落盘只经由扁平的 <see cref="RoundtableSaveState"/>，而非把 KingdomState 整个交给存档系统：
        /// 后者挂着 List&lt;Kingdom&gt; 等成员，容器定义稍有遗漏反序列化即死循环（v1.1.2 卡死的元凶，
        /// 非异常、try-catch 拦不住）。扁平 DTO 只含 float/int/string 与两个简单 List，
        /// 所需容器在 RoundtableSaveDefiner 里全量显式注册。
        ///
        /// 已知取舍：MOD 停用后，存档中的 calradia_roundtable_states_v1 无法再被反序列化——
        /// 这是放弃存档纯洁的固有代价。若需彻底拔模，请趁它还启用时另存一份干净存档。
        /// </summary>
        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    var snapshot = BuildSnapshot();
                    if (snapshot.Count > 0)
                    {
                        dataStore.SyncData(SaveKey, ref snapshot);

                        // 国家精神另存一个 key（理由见 SpiritKey 注释）
                        var spirit = new Dictionary<string, float>();
                        foreach (var pair in RoundtableEngine.States)
                        {
                            var st = pair.Value;
                            if (st == null || string.IsNullOrEmpty(st.KingdomId)) continue;
                            spirit[st.KingdomId] = st.NationalSpirit;
                        }
                        dataStore.SyncData(SpiritKey, ref spirit);

                        // 政治生态（政体 / 私盟 / 派系）：关系与改革都得跨会话保留
                        var social = BuildSocialSnapshot();
                        dataStore.SyncData(SocialKey, ref social);

                        // 刻意用 LogError（不受「详细日志」开关控制、始终写入）：
                        // 存档读写的成败是排查"读档后状态丢失"的第一手依据，不能因玩家没开详细日志而消失。
                        RoundtableDiagnostics.LogError($"[存档] 已持久化 {snapshot.Count} 个王国的关键状态");
                    }

                    // 待批立族动议（2026-09-21 · P3a）：**刻意放在"有王国状态才写"之外**——
                    // 动议的存亡不该取决于本国快照是否非空，否则会出现"动了议却不落盘"的静默丢失。
                    // 口径见《两级体系》§五末条：家族会议的决定下一次御前会议才被处理，
                    // 中间很可能经历存读档，故照常落盘（免得"存读档丢动议"被当成 bug）。
                    var motions = ClanMotionRegistry.Snapshot();
                    dataStore.SyncData(ClanMotionKey, ref motions);

                    // 立族记录（2026-09-21 · P3b）：只是账本（不参与判定），照常落盘以便事后追溯。
                    var foundations = ClanFoundationRegistry.Snapshot();
                    dataStore.SyncData(ClanFoundKey, ref foundations);

                    // 积压清理标记（2026-09-25 订正）：必须落盘，否则"只跑一次"约束在存读档后失效
                    // ⇒ 读档又会把**修复后新提的正常动议**清掉。见 MotionPurgeKey 注释。
                    dataStore.SyncData(MotionPurgeKey, ref _motionPurgeDone);
                }
                else
                {
                    var loaded = new List<RoundtableSaveState>();
                    dataStore.SyncData(SaveKey, ref loaded);
                    if (loaded != null && loaded.Count > 0)
                    {
                        int restored = ApplySnapshot(loaded);
                        RoundtableDiagnostics.LogError($"[存档] 已恢复 {restored} 个王国的关键状态");
                    }

                    // 国家精神（累积型）：与决议快照分开存。旧存档无此 key ⇒ 空表 ⇒ 由初始化兜底算出。
                    var spirit = new Dictionary<string, float>();
                    dataStore.SyncData(SpiritKey, ref spirit);
                    if (spirit != null && spirit.Count > 0) ApplySpiritSnapshot(spirit);

                    // 政治生态：旧存档无此 key ⇒ 空表 ⇒ 政体走固定表、私盟派系从零积累
                    var social = new List<KingdomSocialSnapshot>();
                    dataStore.SyncData(SocialKey, ref social);
                    if (social != null && social.Count > 0) ApplySocialSnapshot(social);

                    // 待批立族动议：旧存档无此 key ⇒ 空表 ⇒ 没有待批动议（正常起点）。
                    // **整体替换**而非增量合并——避免与旧档残留叠加出重复动议。
                    var motions = new List<ClanMotionRecord>();
                    dataStore.SyncData(ClanMotionKey, ref motions);
                    ClanMotionRegistry.ApplySnapshot(motions);
                    if (motions != null && motions.Count > 0)
                        RoundtableDiagnostics.LogError($"[存档] 已恢复 {motions.Count} 条立族动议");

                    // 立族记录：旧存档无此 key ⇒ 空表 ⇒ 只是没有历史账本，无碍
                    var foundations = new List<ClanFoundationRecord>();
                    dataStore.SyncData(ClanFoundKey, ref foundations);
                    ClanFoundationRegistry.ApplySnapshot(foundations);
                    if (foundations != null && foundations.Count > 0)
                        RoundtableDiagnostics.LogError($"[存档] 已恢复 {foundations.Count} 条立族记录");

                    // 积压清理标记（2026-09-25 订正）：**本体在"读档后首个 tick"执行**（那里才有可用的
                    // 战役时间），这里只把标记取回来。旧存档无此 key ⇒ false ⇒ 跑一次清理。见 MotionPurgeKey。
                    dataStore.SyncData(MotionPurgeKey, ref _motionPurgeDone);
                }
            }
            catch (Exception ex)
            {
                // 持久化的成败绝不能拖垮读档：最坏情况只是本会话从零开始重算一遍
                RoundtableDiagnostics.LogError($"[存档] SyncData 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 把内存中的王国状态拍成扁平快照——只拍 SyncData 注释所列应当持久化的那部分。
        /// 竞标 ActiveAuctions 刻意缺席（变更案 §7.1）：丢一次进行中的竞标，远好过读档卡死。
        /// </summary>
        private static List<RoundtableSaveState> BuildSnapshot()
        {
            var list = new List<RoundtableSaveState>();

            foreach (var pair in RoundtableEngine.States)
            {
                var state = pair.Value;
                if (state == null || string.IsNullOrEmpty(state.KingdomId)) continue;

                var snap = new RoundtableSaveState
                {
                    // **2026-10-06 批 2 · 摘手写（第一批）**：这里原先还有 7 行"同名同型"的手写搬运
                    // （`KingdomId`／`WarFatigue`／`DiplomaticEnmity`／`FiscalOverdraft`／`PublicWeariness`／
                    //  `CouncilDay`／`ObedienceRecords`）—— 已由构造后的 `SnapshotMirror.CopyToDto` **统一搬运**
                    // （同一判据、同一个值），故从初始化器里摘掉：**值不变，只是不再有两处写法**。
                    // ⚠️ `Loans` **不在**自动范围内（运行期叫 `ActiveLoans` ⇒ **改名映射必须手写**）⇒ 保留。
                    Loans = new List<RoundtableLoanSnapshot>(),
                };

                // **同名同型字段 · 自动搬运**（**2026-10-06 批 2**）：
                // "同名同型直拷"交给 `SnapshotMirror` 统一搬（`audit-mirror` 的 [J] 段，当前 13 个字段），
                // 省得"加一个字段要记得改两处、漏一处不报错"（P0-1/2/4 的成因）。
                // ⚠️ **不在自动范围的**：① `SnapshotMirror.NoMirror` 登记的两个"零值二义"字段
                //    （`AbdicationDay`／`AbdicationSucceeded`，见本方法后段的守卫生死）；
                //    ② 改名/展平映射（`Loans`、`StrategicResolution` 的 8 个扁平字段）—— 这些**继续手写**。
                // ⚠️ 摘手写分两批做（保证任何中间状态都正确）：**第一批＝本处初始化器 7 行**（已摘）；
                //    第二批＝本方法后段与 `ApplySnapshot` 里对应的若干 `snap.X = state.X` / `state.X = snap.X`。
                CalradiaRoundtable.Core.Save.SnapshotMirror.CopyToDto(state, snap);

                foreach (var loan in state.ActiveLoans ?? new List<FiefLoanRecord>())
                {
                    if (loan == null) continue;
                    snap.Loans.Add(new RoundtableLoanSnapshot
                    {
                        ClanId = loan.ClanId,
                        SettlementId = loan.SettlementId,
                        LoanAmount = loan.LoanAmount,
                        RepaidAmount = loan.RepaidAmount,
                        StartDay = loan.StartDay,
                        TermDays = loan.TermDays,
                        InterestRate = loan.InterestRate,
                    });
                }

                // **以下"同名同型"字段已交给本方法开头的 `SnapshotMirror.CopyToDto` ⇒ 不再手写**
                // （**2026-10-06 批 2 · 摘手写第二批**）：
                //   · **战争目标账本**（2026-09-28）`WarObjectives` —— 与决议无关的跨会议状态，
                //     "保留每次开会的既定目标，直到停战才一次性清空"；
                //   · **和平三槽** `PendingPeaceEnemyId`／`PeaceDeclinedDay`／`PendingPeaceDay`
                //     （2026-09-30 口径：不存窗口起点 ⇒ 读档后窗口判据立刻成立，玩家再也拿不到表态机会）；
                //   · **玩家游说表态** `PlayerPeaceLobby`；· **连续碾压天数** `DominanceDays`。
                //   ⇒ 它们的"随档"约束**没有变**，只是搬运方式从手写改为助手（值相同）。

                // **逼宫/退位状态**（**2026-10-06 全量审核 P0-4**）：冷却与"连续碾压天数"必须随档，
                // 否则读档即复位 ⇒ 反复读档可刷穿 420/90 天冷却与 30 天连续闸。
                // ⚠️ 前两槽**刻意保留手写**（`SnapshotMirror.NoMirror` 登记在案）：**零值二义** ——
                //    自动搬运会替它们做决定，而这里需要"只在非 0 时覆盖"的判断（读档侧）。
                snap.AbdicationDay = state.AbdicationDay;
                // **逼宫结果三态**（**2026-10-06 批 4「硬切」**）：**由结果直说**；`AbdicationDay`（"哪天"）
                // 已由助手按同名同型**自动搬**（它已移出 `NoMirror`），本处只写"结果"这一项。
                // 取值：0 ＝ 从未（运行时以 `AbdicationDay <= 0` 表达，含 -9999 哨兵与缺省 0）／1 ＝ 失败／2 ＝ 成功。
                // ⚠️ `AbdicationSucceeded` 这个 **DTO 字段已删除**（结果由本字段直说，不再需要布尔转述）；
                //    运行期的 `state.AbdicationSucceeded` 仍在（读档侧由 outcome 反推）。
                snap.AbdicationOutcome = state.AbdicationDay <= 0
                    ? 0
                    : (state.AbdicationSucceeded ? 2 : 1);

                var res = state.CurrentResolution;
                if (res != null)
                {
                    snap.HasResolution = true;
                    snap.ResolutionLevel = (int)res.Level;
                    snap.TargetKingdomId = res.TargetKingdom?.StringId;
                    snap.TargetSettlementId = res.TargetSettlement?.StringId;   // 兼容字段：写首个
                    snap.TargetSettlementIds = (res.TargetSettlements ?? new List<Settlement>())
                        .Where(s => s?.StringId != null).Select(s => s.StringId).ToList();
                    snap.ResolutionStartDay = res.StartDay;
            // **2026-10-18**：档位计时记忆（用于"同档重议不重置"）。放在 `if (res != null)` 内即可 ——
            // 无决议时这两项本就该是 0，由 `CommitResolution` 的"无期限档"分支负责清零。
            snap.PolicyTermLevel = state.PolicyTermLevel;
            snap.PolicyTermStartDay = state.PolicyTermStartDay;
            // **2026-10-18**：战损累计（供"战损比 → 疲劳倍率"）。属**累积型**状态，必须存
            //（重算不出来：战报不会留到读档后）。
            snap.SelfCasualtyStrength = state.SelfCasualtyStrength;
            snap.FoeCasualtyStrength = state.FoeCasualtyStrength;
                    snap.ResolutionPassedScore = res.PassedScore;
                    // **2026-09-30**：连"**采用时矛头是否已是敌国**"一起存（`TargetWasEnemy`）。
                    // 它是"**战后重整会议**"（`IsResolutionTargetLost`）的**前提**；不存 ⇒ 读档后变 false
                    // ⇒ 仗打完了却不议事，要等到一年一度的和平期常设会议才补——与用户口径
                    // 「议和以后的**和平期政策决定会还是得有**」直接冲突。旧档缺此字段取默认 false（平滑）。
                    snap.ResolutionTargetWasEnemy = res.TargetWasEnemy;
                }

                // **待分封据点**（**2026-10-06 用户口径**）：把 `ActiveAuctions` 里**尚未结算**的排期导出。
                // WHY：`ActiveAuctions` **刻意不进存档** ⇒ 读档后**排期丢失 ⇒ 分封圆桌再也不会开**
                // ⇒ 那座城**事实上永久归了王室**（用户实测："新攻下的据点读档后自动定给君主"）。
                // 只带跨会话必要的几项（见 `PendingFiefSnapshot`）；**已结算**（Finalized）的不必带 ——
                // 那说明归属已定，重建它反而会把已分封的城变回"待分配"。
                // **会议届数**（**2026-10-07**）：随国带出 —— 见 `RoundtableSaveState.CouncilSeqTotal`。
                snap.CouncilSeqTotal = state.CouncilSeqTotal;

                snap.PendingFiefs = new List<PendingFiefSnapshot>();
                foreach (var auctionPair in state.ActiveAuctions ?? new Dictionary<string, FiefAuctionState>())
                {
                    var a = auctionPair.Value;
                    if (a == null || a.Finalized || string.IsNullOrEmpty(a.SettlementId)) continue;
                    snap.PendingFiefs.Add(new PendingFiefSnapshot
                    {
                        SettlementId = a.SettlementId,
                        StartDay = a.AuctionStartDay,
                        EndDay = a.AuctionEndDay,
                        BasePrice = a.BasePrice,
                        GrantMode = (int)a.GrantMode,
                        GrantDecided = a.GrantDecided,
                        PlayerNotified = a.PlayerNotified,
                        TopContributorClanId = a.TopContributorClanId,
                        TopContributors = a.TopContributors != null ? new List<string>(a.TopContributors) : new List<string>(),
                    });
                }

                list.Add(snap);
            }

            return list;
        }

        /// <summary>
        /// 把读档得到的快照灌回内存状态。
        /// 引用凭据（Kingdom / Settlement）在此刻由 StringId 重新解析——SyncData 在 Kingdom 等
        /// 对象还原之后才被调用，故解析是可行的；解析不到的（王国已覆灭、据点已易主）置 null，
        /// 由下游判定的空值分支自然处理，不留悬空引用。
        /// </summary>
        private static int ApplySnapshot(List<RoundtableSaveState> loaded)
        {
            int n = 0;
            foreach (var snap in loaded)
            {
                if (snap == null || string.IsNullOrEmpty(snap.KingdomId)) continue;

                var kingdom = DraftGenerator.FindKingdom(snap.KingdomId);
                if (kingdom == null) continue;   // 王国已不存在：该快照无对象可依附，跳过

                var state = RoundtableEngine.GetOrCreateState(kingdom);
                n++;

                // **同名同型字段 · 自动搬运（读档方向）**（**2026-10-06 批 2**）：
                // 与 `BuildSnapshot` 里的 `CopyToDto` **成对**（同一套"同名同型"判据）。
                // **手写行已按批摘除**：第一批＝Build 初始化器 7 行；**第二批＝此处 6 行**
                // （`WarFatigue`／`DiplomaticEnmity`／`FiscalOverdraft`／`PublicWeariness`／`CouncilDay`／
                //  `ObedienceRecords`）＋ 下面的 `DominanceDays`；Build 侧对应的和平三槽与战争目标账本同理。
                // ⚠️ 两个"**零值二义**"字段（`AbdicationDay`／`AbdicationSucceeded`）**不在自动范围内**
                //    （见 `SnapshotMirror.NoMirror` 与下面那段 `if (snap.AbdicationDay != 0)` 守卫）——
                //    自动搬运**绝不能**替它们做决定：老档读回 **0** 会把 -9999 的"从未"哨兵冲掉，
                //    于是 420 天冷却被错算成早已过期（P0-4 修的就是这个洞）。
                CalradiaRoundtable.Core.Save.SnapshotMirror.CopyToState(snap, state);

                // **逼宫/退位状态**（P0-4 立；**2026-10-06 批 4「硬切」后只剩三态一条路**）：
                // 换 key 之后**不存在老档双读**（旧 key 的数据根本不会被读入）⇒ 只看 `AbdicationOutcome`：
                //   0 ＝ **从未**（`AbdicationDay` 无意义 ⇒ **`-9999` 哨兵语义随之退役**）／1 ＝ 失败／2 ＝ 成功。
                // ⚠️ `AbdicationDay`（"哪天"）已由上面的 `CopyToState` **按同名同型自动搬** —— 不再手写、
                //    也**不在 `NoMirror` 里**；本处只补一条**脏档兜底**：结果非零却拿不到日期 ⇒ 按"**今天**"起算
                //    （宁可冷却从今天开始，也不放行"立即再逼宫"）。
                state.AbdicationSucceeded = snap.AbdicationOutcome == 2;
                if (snap.AbdicationOutcome != 0 && snap.AbdicationDay <= 0)
                    state.AbdicationDay = RoundtableEngine.CurrentDay;

                // **待分封据点 · 重建排期**（**2026-10-06 用户口径**）：把存档里记着的"未分配"排期装回
                // `ActiveAuctions`，让分封圆桌**从断点继续**（否则读档后永不再开 ⇒ 城事实上永久归王室）。
                // **会议届数**（**2026-10-07**）：读回累计值 ⇒ 界面"第 N 届"跨读档连续。
                state.CouncilSeqTotal = snap.CouncilSeqTotal;

                state.ActiveAuctions ??= new Dictionary<string, FiefAuctionState>();
                foreach (var pending in snap.PendingFiefs ?? new List<PendingFiefSnapshot>())
                {
                    if (pending == null || string.IsNullOrEmpty(pending.SettlementId)) continue;
                    if (state.ActiveAuctions.ContainsKey(pending.SettlementId)) continue;   // 本局已有排期 ⇒ 不动

                    var fief = FindSettlement(pending.SettlementId);
                    if (fief == null || (!fief.IsTown && !fief.IsCastle)) continue;         // 据点没了/换了类型 ⇒ 丢
                    // ⚠️ **必须校验"仍归王室持有"**：若它已被分封、或易主别家 ⇒ 这条排期**已过期**；
                    //    重建它会把**已分封的城重新变成"待分配"**（那比"丢掉这条记录"糟得多）。
                    if (kingdom.RulingClan == null || fief.OwnerClan != kingdom.RulingClan) continue;

                    state.ActiveAuctions[pending.SettlementId] = new FiefAuctionState
                    {
                        SettlementId = pending.SettlementId,
                        SettlementName = fief.Name.ToString(),
                        BasePrice = pending.BasePrice,
                        GrantMode = (FiefGrantMode)pending.GrantMode,
                        GrantDecided = pending.GrantDecided,
                        PlayerNotified = pending.PlayerNotified,
                        AuctionStartDay = pending.StartDay,
                        AuctionEndDay = pending.EndDay,
                        TopContributorClanId = pending.TopContributorClanId,
                        TopContributors = pending.TopContributors != null
                            ? new List<string>(pending.TopContributors) : new List<string>(),
                    };
                }

                state.ActiveLoans = new List<FiefLoanRecord>();
                foreach (var loan in snap.Loans ?? new List<RoundtableLoanSnapshot>())
                {
                    if (loan == null) continue;
                    state.ActiveLoans.Add(new FiefLoanRecord
                    {
                        ClanId = loan.ClanId,
                        SettlementId = loan.SettlementId,
                        LoanAmount = loan.LoanAmount,
                        RepaidAmount = loan.RepaidAmount,
                        StartDay = loan.StartDay,
                        TermDays = loan.TermDays,
                        InterestRate = loan.InterestRate,
                    });
                }

                // **战争目标账本**（2026-09-28）／**停战复核**（2026-09-28）／**表态窗口与玩家游说**（2026-09-30）
                // 这三组"同名同型"字段**已由本方法开头的 `SnapshotMirror.CopyToState` 统一恢复**
                // （**2026-10-06 批 2 · 摘手写第二批**），故不再手写。
                // ⚠️ **口径没变，别把它们挪到那个 `continue` 之后**：它们必须在
                //    `if (!snap.HasResolution) continue;` **之前**恢复，否则"没决议但有账本"的情形会被
                //    跳过而丢账。助手在**循环体开头**调用 ⇒ 位置只会更靠前，该约束**保持成立**
                //    （这正是"先接线、后摘手写"这个顺序换来的保证）。

                if (!snap.HasResolution) continue;

                // 点名目标：新档读列表；**老档**只有单个 `TargetSettlementId` ⇒ 由它回填（平滑迁移）
                var restoredTargets = new List<Settlement>();
                foreach (var id in snap.TargetSettlementIds ?? new List<string>())
                {
                    var s = FindSettlement(id);
                    if (s != null) restoredTargets.Add(s);
                }
                if (restoredTargets.Count == 0)
                {
                    var legacy = FindSettlement(snap.TargetSettlementId);
                    if (legacy != null) restoredTargets.Add(legacy);
                }

                // **决议档位 · 校验**（**2026-10-06 批 3**）：存档里是裸 `int`（`[SaveableProperty(7)]`），
                // 原先 `(MobilizationLevel)` **裸强转** —— 脏值（或将来删除某档后老档残留）会产生**未定义枚举值**，
                // 于是后续所有 `level == X` 比较**一律为假** ⇒ 该王国"哪个档都不是"（症状诡异、极难查）。
                // 现用 `Enum.IsDefined` 校验；非法值落 **`Build`（0 ＝ 建设）**：六级里**最保守**的一档
                // （内政、不出兵 ⇒ 不会凭空产生战争消耗）。且**留痕** —— 静默修复比不修更危险。
                bool levelOk = Enum.IsDefined(typeof(MobilizationLevel), snap.ResolutionLevel);
                var level = levelOk ? (MobilizationLevel)snap.ResolutionLevel : MobilizationLevel.Build;
                if (!levelOk)
                    RoundtableDiagnostics.Log(
                        $"[读档] {kingdom.Name} 决议档位读数非法（{snap.ResolutionLevel}）⇒ 落最保守档「建设」");

                state.CurrentResolution = new StrategicResolution
                {
                    Level = level,
                    TargetKingdom = DraftGenerator.FindKingdom(snap.TargetKingdomId),
                    TargetSettlements = restoredTargets,
                    // **2026-09-30**：随档恢复（原先"刻意不存"的理由已被推翻，见 `RoundtableSaveState` 注释）
                    TargetWasEnemy = snap.ResolutionTargetWasEnemy,
                    // TargetWasEnemy（"采用时矛头是否已是敌国"）**刻意不持久化 → 2026-09-30 起改为持久化**：
                    // RoundtableSaveState 是已注册的存档类型，给它加字段可能让读档时字段错位
                    // （项目历史上踩过"类型定义不匹配→点'是'即卡死"）。故该标记仅存活于运行期：
                    // 读档后默认 false ⇒ 视为"备战"、不立刻触发战后重开；此时若确为战后退化情形，
                    // 会由既有的**和平期兜底会议**（RoundtableReason.Peacetime）自然重定方针，属可接受的延迟自愈。
                    // ⚠️ **2026-09-30 覆写上述结论**：那条"延迟自愈"被判**不可接受**——用户口径明确
                    //    「议和以后的**和平期政策决定会还是得有**」，而和平期兜底会议间隔约 **1 年**，
                    //    等于"仗打完了却不议事"。故本标记**改为随档**（`RoundtableSaveState` 21 号），
                    //    战后重整会议照常按 3 天冷却触发，不再因读档而消失。
                    StartDay = snap.ResolutionStartDay,
                    PassedScore = snap.ResolutionPassedScore,
                    // ClanSupport 是每次裁定的派生数据（谁支持谁反对），不持久化
                    ClanSupport = new Dictionary<string, float>(),
                };
                // **2026-10-18**：还原"档位计时记忆"（`PolicyTermLevel/StartDay`）。
                // 它们不属于 `CurrentResolution` 的字段 ⇒ 必须在对象初始化器之外单独还原；
                // 不还原的后果是"读档即重新计时"，252 天上限可被反复读档续期。
                state.PolicyTermLevel = snap.PolicyTermLevel;
                state.PolicyTermStartDay = snap.PolicyTermStartDay;
                state.SelfCasualtyStrength = snap.SelfCasualtyStrength;
                state.FoeCasualtyStrength = snap.FoeCasualtyStrength;

                // 标记已恢复：读档首帧据此跳过静默重算，否则恢复的决议会被立刻覆盖
                state.ResolutionRestored = true;
            }

            return n;
        }

        /// <summary>
        /// 恢复国家精神。
        ///
        /// **必须与三角指数区分对待**（2026-09-11 用户指出）：
        ///   · **三角指数（本我/自我/超我）** 是世界状态的函数（关系/金币/治安/交战/忠诚/文化/治理，
        ///     再被**已持久化的**国民度侵蚀）——读档时世界未变，**重算即等价**，持久化反而陈旧；
        ///   · **国家精神** 则**有平滑记忆**（`old×0.85 + target×0.15`）**且参与正反馈**
        ///     （精神低 → 厌战加速 → 超我↓ → 精神更低）。它是真正的**累积型**状态：
        ///     读档若归零，正反馈的"势头"被抹掉、颓势可被反复读档洗白，故**必须持久化**。
        ///
        /// 恢复后置 `NationalSpiritInitialized`，以免被 `EnsureNationalSpiritInitialized`
        /// 当成"未初始化"而覆盖——**包括真实的谷底值 0**（那是有意义的状态，不是缺省值）。
        /// </summary>
        private static void ApplySpiritSnapshot(Dictionary<string, float> spirit)
        {
            int n = 0;
            foreach (var pair in spirit)
            {
                var kingdom = DraftGenerator.FindKingdom(pair.Key);
                if (kingdom == null) continue;   // 王国已覆灭：无对象可依附
                var state = RoundtableEngine.GetOrCreateState(kingdom);
                state.NationalSpirit = pair.Value;
                state.NationalSpiritInitialized = true;
                n++;
            }
            RoundtableDiagnostics.LogError($"[存档] 已恢复 {n} 个王国的国家精神");
        }

        /// <summary>把各国的政体 / 私盟 / 派系拍成扁平快照（全部只含 string/int，无对象引用）。</summary>
        private static List<KingdomSocialSnapshot> BuildSocialSnapshot()
        {
            var list = new List<KingdomSocialSnapshot>();
            foreach (var pair in RoundtableEngine.States)
            {
                var st = pair.Value;
                if (st == null || string.IsNullOrEmpty(st.KingdomId)) continue;

                list.Add(new KingdomSocialSnapshot
                {
                    KingdomId = st.KingdomId,
                    // **政体**（**2026-10-06 批 3**）：显式写"**有没有**" ＋ 取值；
                    // `-1` 仍照写 —— 给**老版本读新档**留退路（老版本只认那个哨兵）。读侧的迁移判据见 `ApplySocialSnapshot`。
                    HasGovernment = st.Government.HasValue,
                    Government = st.Government.HasValue ? (int)st.Government.Value : -1,
                    Pacts = st.Pacts != null ? new List<ClanPactRecord>(st.Pacts) : new List<ClanPactRecord>(),
                    Factions = st.Factions != null ? new List<ClanFaction>(st.Factions) : new List<ClanFaction>(),
                    // 人情经济账本（2026-10-02 第 0 批）：与私盟/派系同容器、同 key（social_v1）
                    PactFavors = st.PactFavors != null ? new List<PactFavorRecord>(st.PactFavors) : new List<PactFavorRecord>(),
                    PactBetrayals = st.PactBetrayals != null ? new List<PactBetrayalRecord>(st.PactBetrayals) : new List<PactBetrayalRecord>(),
                    RoyalFavors = st.RoyalFavors != null ? new List<RoyalFavorRecord>(st.RoyalFavors) : new List<RoyalFavorRecord>(),
            Graces = st.Graces != null ? new List<GraceRecord>(st.Graces) : new List<GraceRecord>(),
            AiActions = st.AiActions != null ? new List<AiActionRecord>(st.AiActions) : new List<AiActionRecord>(),
                });
            }
            return list;
        }

        /// <summary>
        /// 恢复政治生态。
        ///
        /// 政体：**显式 `HasGovernment` ＋ 取值**（**2026-10-06 批 3 起**；此前用 **-1 哨兵**）——
        /// "没改革过"（按固定表）与"改革成专制（值 0）"必须可区分，而**哨兵把两者压进同一个 `int` 里**。
        /// 迁移判据（老档不丢政体）：见下方 `hasGovernment` 那几行注释。
        /// 私盟/派系的**对象引用（Clan）不持久化**，只存 StringId，读档时由 ID 重新解析，
        /// 避免实体灭亡/易主后留下悬引用。
        /// </summary>
        private static void ApplySocialSnapshot(List<KingdomSocialSnapshot> social)
        {
            int n = 0;
            int ledgerRecords = 0;
            foreach (var snap in social)
            {
                if (snap == null || string.IsNullOrEmpty(snap.KingdomId)) continue;
                var kingdom = DraftGenerator.FindKingdom(snap.KingdomId);
                if (kingdom == null) continue;   // 王国已覆灭：无对象可依附

                var state = RoundtableEngine.GetOrCreateState(kingdom);

                // **政体**（**2026-10-06 批 3**）：判据＝"**显式标记 或 值有效**"，三条理由缺一不可：
                //   ① **新档**：`HasGovernment` 说了算（"从未改革"与"改革成专制〔值 0〕"从此可区分）；
                //   ② **老档没有 `HasGovernment`**（读回默认 false），但它"有政体"的信息承载在 `Government >= 0` 里
                //      ⇒ 只看新字段会让**老档政体静默丢失**（这正是 `|| snap.Government >= 0` 的作用）；
                //   ③ 校验从写死的 `<= 3` 改成 **`Enum.IsDefined`**：原先那行在**新增一种政体时**（如 `= 4`）
                //      会把**新旧档一律读成"无政体"**（静默降级，且查不出原因）—— 这是本次顺带修掉的真隐患。
                bool hasGovernment = snap.HasGovernment || snap.Government >= 0;
                state.Government = hasGovernment && Enum.IsDefined(typeof(GovernmentType), snap.Government)
                    ? (GovernmentType)snap.Government
                    : (GovernmentType?)null;
                state.Pacts = snap.Pacts ?? new List<ClanPactRecord>();
            RoundtableEngine.NormalizePacts(state);   // 三类私盟迁移：每家只留最早一份＝军事协定
                state.Factions = snap.Factions ?? new List<ClanFaction>();
                // 人情经济账本（2026-10-02 第 0 批）
                state.PactFavors = snap.PactFavors ?? new List<PactFavorRecord>();
                state.PactBetrayals = snap.PactBetrayals ?? new List<PactBetrayalRecord>();
                state.RoyalFavors = snap.RoyalFavors ?? new List<RoyalFavorRecord>();
            state.Graces = snap.Graces ?? new List<GraceRecord>();
            state.AiActions = snap.AiActions != null ? new List<AiActionRecord>(snap.AiActions) : new List<AiActionRecord>();   // 读档不清频控（老档为空 ⇒ 首个动作即刻可办）
            // **2026-10-06 全量审核（登记项 3）**：`AiActionLedger.Prune` 此前**零调用点** ——
            // 它是"清掉空行"的收口（正常表不会有空行；老档/异常写坏的行会让 `IsDue` 恒真 ⇒ 频控失效）。
            // 现在**读档即清一次**（幂等、无副作用），与其他"读档自愈"同一节拍。
            AiActionLedger.Prune(state.AiActions);
                ledgerRecords += state.PactFavors.Count + state.PactBetrayals.Count + state.RoyalFavors.Count;

                // **启动/读档自检（2026-10-02 加固）**：一行写明"开关状态 ＋ 三个账本读回多少条"，
                // 让"读老档挂机 15 分钟"这种最小实测能**直接**得出结论（不必等事件发生）；
                // 用 LogError ⇒ 不受「详细日志」开关控制，永远可见。
                RoundtableDiagnostics.LogError(
                    $"[自检] 两案账本：人情 {state.PactFavors.Count} 条 / 背盟 {state.PactBetrayals.Count} 条 / 君恩 {state.RoyalFavors.Count} 条"
                    + $"｜私盟与派系深化={(RoundtableSettings.Instance?.PactFactionDepthEnabled == true ? "开" : "关")}"
                    + $"｜详细日志={(RoundtableSettings.Instance?.VerboseLogging == true ? "开" : "关")}"
                    + $"｜MOD={(RoundtableSettings.Instance?.ModEnabled == false ? "关" : "开")}");

                // **2026-10-03 补**：把**案一开关**与**两张新表**也写进自检（新增内容单列一行 ⇒ 上面那条"人情/背盟/君恩"的文案与判据不受影响）。
                RoundtableDiagnostics.LogError(
                    $"[自检] 案一新表：恩典流水 {(state.Graces?.Count ?? 0)} 条 / AI 动作频控 {(state.AiActions?.Count ?? 0)} 条"
                    + $"｜王恩与皇室赐婚={(RoundtableSettings.Instance?.RoyalFavorEnabled == true ? "开" : "关")}");
                n++;
            }
            RoundtableDiagnostics.LogError($"[存档] 已恢复 {n} 个王国的政治生态（政体/私盟/派系）");
            // 第 0 批：账本读回也要**可见**（否则"存了没存/读没读"只能靠猜；也满足 dead-save 门禁的"字段须有读写点"）
            RoundtableDiagnostics.LogError($"[存档] 已恢复 {ledgerRecords} 条人情/背盟/君恩账目");
        }

        /// <summary>按 StringId 取据点；据点不存在或 ID 无效时返回 null。</summary>
        private static Settlement FindSettlement(string id)
            => string.IsNullOrEmpty(id) ? null : Settlement.All.FirstOrDefault(s => s.StringId == id);

        /// <summary>v2.0 三批战术层（每小时一次；开关关 ⇒ 首行返回，零行为）。</summary>
        private void OnHourlyTick()
        {
            try { V2TacticalLayer.Tick(); }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[V2·战术] 小时 tick 异常：{ex.GetType().Name}: {ex.Message}");
            }
        }

        private void OnDailyTick()
        {
            try
            {
                // MCM 开关：禁用后本行为完全不工作
                if (RoundtableSettings.Instance?.ModEnabled == false) return;

                // 战况 diff —— 圆桌会议唯一的触发源（详见 RoundtableWarTracker 注释）
                RoundtableWarTracker.TakeDiff(out var opened, out var ended);
                LogWarChanges(opened, ended);

                // **v2.0 二批**：历史账吃同一份战况 diff（开关关则内部直接返回）。
                // 读档/开局首帧先清运行期易主/围城快照，避免把上一战局的状态误记成今日事件。
                if (_firstTickAfterLoad) V2HistoricalBias.Reset();
                V2HistoricalBias.ObserveDaily(opened, ended);

                // **2026-10-06 全量审核 P2-10**：把"停战"落成**可判据的时间点**（案一 §四.4"战后赏功臣"要用）。
                // 运行期字段（不落盘，见 `KingdomState.LastWarEndDay` 注释）；不重复赏由随档的 AiActionLedger 把关。
                if (ended != null)
                {
                    foreach (var pair in ended)
                    {
                        var k = DraftGenerator.FindKingdom(pair.Key);
                        if (k == null) continue;
                        var st = RoundtableEngine.GetOrCreateState(k);
                        if (st != null) st.LastWarEndDay = RoundtableEngine.CurrentDay;
                    }
                }

                // **我们建的族 · 每日观测 diff**（2026-09-26 新增）——追"家族莫名被灭族"的因果：
                // 只在"王国 / 族长 / 封地数 / 成员数"发生变化时记一条（首帧只建基线）。
                // 配套的四个"谁干的"探针见 `HarmonyPatches/FoundedClanObserverPatch.cs`。
                // ⚠️ 该方法自带 try/catch 自兜：观测失败绝不影响会议与立族。
                CalradiaRoundtable.HarmonyPatches.FoundedClanObserver.ObserveDaily();

                // 读档/开局首帧：只把各国决议静默补齐，不弹界面、不播报。
                // 关键——静默不等于作废：玩家本场会议的界面挂起为 PlayerCouncilPending，
                // 等玩家回到大地图后补弹（见 RoundtableEngine.ProcessPendingPlayerCouncil）。
                bool silent = _firstTickAfterLoad;
                int today = RoundtableEngine.CurrentDay;

                // 读档 / 开局首帧：**自愈历史空名实体**（2026-09-21）。
                // 修复前的版本在建族后会短暂处于"名字为 null"的状态，而取名自身又会因这个 null 抛 NRE
                // ⇒ 那类实体**永久停在空名上**，害得百科页面每次都崩
                //   （玩家观感："一开和新家族相关的页面就卡死"）。
                // 坏档**不会**因为新版本上线而自愈，故在此主动补名一次。
                //  · 家族空名 → 百科**家族页**崩（`ClanVM` 读 `clan.Name.ToString()`）；
                //  · 英雄空名 → 百科**英雄页**崩（`HeroVM.RefreshValues` 读 `Hero.Name.ToString()`），
                //    且它留在 `AliveLords` 里还会把后续取名一并带崩 ⇒ 必须两类都扫。
                // 两者都**只认我们自己造的**，不碰别人的。
                if (silent)
                {
                    ClanFoundationEngine.HealBlankClanNames();
                    ClanFoundationEngine.HealBlankHeroNames();
                    // 家族页/百科的"信息受限"自愈：老档里已立好的定制 NPC 也要补上"玩家已知悉"，
                    // 否则家族详情页永远只有名字、没有头像（㉜②）
                    ClanFoundationEngine.HealInjectedNpcKnowledge();

                    // 立族动议**积压一次性清理**（2026-09-25 订正 · 只跑一次，标记见 MotionPurgeKey）。
                    // ⚠️ 放在这里而不是 SyncData 里：清理要写"裁决日"，读档期取战役时间不安全
                    //    （此时 `CampaignTime` 未必已恢复完）；而本块正是既有的"读档后首个 tick"自愈位。
                    // ⚠️ 必须清**存量**：修复前 AI 侧"自批不执行"，存量积到数百条（实测 342 条），
                    //    不清则下次会议会集体批准并执行 ⇒ 一瞬间凭空冒出几百个家族。
                    if (!_motionPurgeDone)
                    {
                        bool playerHadMotion = ClanMotionRegistry.All.Any(
                            m => m != null && m.IsPending && m.IsFromPlayerClan);

                        ClanMotionRegistry.PurgeBacklog(RoundtableEngine.CurrentDay,
                            out int purgedPending, out int purgedApproved);
                        _motionPurgeDone = true;

                        if (purgedPending + purgedApproved > 0)
                            RoundtableDiagnostics.LogError(
                                $"[立族·积压清理] 一次性迁移完成：作废 {purgedPending + purgedApproved} 条历史动议"
                                + $"（待批 {purgedPending} / 已批准未执行 {purgedApproved}）"
                                + $"｜裁决日 {RoundtableEngine.CurrentDay}"
                                + "｜口径：修复前 AI 侧自批不执行（Found 无调用点），存量不清会在下次会议集体爆发");

                        if (playerHadMotion)
                            RoundtableDiagnostics.Notify(Localizer.Get("motion_purge_notice"));
                    }
                }

                // 分封圆桌（变更案 §2）：据点易主 diff → 排期竞标，并处理进行中的竞标与贷款还款
                TickFiefAuctions(silent);

                // **族长唯一化**（**2026-09-28 · 用户口径**）——必须排在"流离失所自救"**之前**：
                // 先把"一人兼两家 / 空 / 已故 / 外族"的族长整好，下一步才谈得上归国。
                // 由来（用户实机）：南帝国「波罗斯」30 个游戏年无人管理 —— 病根是**同一位英雄（约戎）
                // 同时被「列奥尼帕得斯」与「拉西律斯」当作族长**（立族迁移只改了他本人的 `Clan`、
                // 没清原家族的 `_leader` 指针），他 1105 年去世后另一家就永远挂着已故外族族长。
                // ⇒ 按用户口径「**把族长唯一化**」处置（**绝不复活已故者**）。详见 `UniqueizeClanLeaders` 的 doc。
                try { ClanFoundationEngine.UniqueizeClanLeaders(); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[族·自愈] 异常（已吞）：{ex.GetType().Name}: {ex.Message}");
                }

                // **我们立的家族 · 流离失所自救**（**2026-09-27**）——原版对"**无国＋无地**"的家族按
                // `FactionDiscontinuationCampaignBehavior` 给 **28 天**（反射读值 `SurvivalDurationForIndependentClanInDays = 28`）
                // 找东家，到期 `DiscontinueClan` ⇒ `DestroyClanAction.Apply` ⇒ **整族消失**（实机 3 家：
                // 速尼特 / 南浑特 / 巴努·亚塔什，栈已抓到）。本调用每天替它们找东家（优先母家国）；
                // 找不到时由 `FoundedClanDiscontinueGuardPatch` 兜底保命（**不再"莫名"消失**）。
                // ⚠️ 自带 try/catch 自兜：自救失败绝不影响会议与立族。
                try { ClanFoundationEngine.RescueHomelessFoundedClans(); }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·自救] 异常（已吞）：{ex.GetType().Name}: {ex.Message}");
                }

                foreach (var kingdom in Kingdom.All)
                {
                    // **P1-2 后半（2026-10-01 交叉审核）**：**逐国各自 try/catch** —— 原先逐国循环**共享外层一个 catch**，
                    // 任何一国抛异常都会**跳过其余王国**（且曾连带触发"复位语句在 try 内"的永久静默，见方法尾 `finally` 注释）。
                    // 与下方"立族受理"循环同规（每国隔离、逐条留痕）。
                    // ⚠️ 本块刻意保持原缩进（最小 diff：这是行为修复，缩进重整留待格式化批次）。
                    try
                    {
                    var state = RoundtableEngine.GetOrCreateState(kingdom);


                    if (silent)
                    {
                        // 读档/开局首帧：先**重算国情**（三角指数 + 精神）。
                        // 国情是"世界的函数"、不持久化，而决议已恢复的王国会跳过整场会议；
                        // 若不在此单独补算，其指数将恒为 0，连带精神被算成 0，
                        // 于是"精神低落"的全部后果被凭空触发（2026-09-11 修正）。
                        RoundtableEngine.RefreshNationalIndices(kingdom, state);

                        // P4 例外：决议已由存档恢复的王国不再重开会——既无必要（决议就在存档里），
                        // 又会把刚恢复的决议覆盖掉，选择性持久化形同虚设（见 ApplySnapshot 的 ResolutionRestored）。
                        // 未恢复的（新战局 / 存档中无决议）才静默补齐一次。
                        if (!state.ResolutionRestored)
                            RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.Reload, false, false);
                    }
                    else if (opened.TryGetValue(kingdom.StringId, out var newEnemies) && newEnemies.Count > 0)
                    {
                        // 新开战线：为这场战争召开战时会议。
                        // 把新战线交给会议作偏好——为哪场战争开的会，矛头就指向哪场战争，
                        // 而不是在全国范围内另挑一个最弱者（见 DraftGenerator.FindWeakestEnemy）。
                        // 存 ID 而非 Kingdom 对象：List<Kingdom> 没有容器定义，一旦被卷进对象图序列化，
                        // 读档反序列化即进入死循环（见 RoundtableSaveDefiner 注释与 v1.1.2 卡死教训）
                        state.PreferredTargetIds = newEnemies.Select(k => k?.StringId).Where(id => id != null).ToList();
                        RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.WarOpened, true, true);
                    }
                    else if (RoundtableEngine.IsResolutionTargetLost(kingdom, state)
                             && today - state.CouncilDay >= RoundtableEngine.TargetLostCooldownDays)
                    {
                        // 决议所指的目标已停战：决议落空（王国会一直挂着"大远征某国"直到冷却后重定）。
                        // 冷却不可省，否则停战后"目标失效"天天成立，会每天重开一次会议。
                        RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.TargetLost, true, true);
                    }
                    else if (RoundtableEngine.IsResolutionExpired(state))
                    {
                        // **决议到期复核**（**2026-09-28** 接入；**2026-10-06 用户拍板"删口径"** 后口径唯一）：
                        // **只有大远征有期限（现行 252 天）**，其余档 `ResolutionTermDays` 返回 0（无期限）——
                        // 它们的出口是**目标达成**（`WarObjectiveEngine`），不是时间。
                        // 原注释的"骚扰 42／袭击 84／远征 168"已作废（用户 2026-10-06 裁决：照现行为准）。
                        // 到期**不是停战**，而是"这一仗打到什么程度"的**定期复核** ⇒ 强制重开圆桌会议重定方针。
                        // （原先该位置只处理大远征 ⇒ 其余档位落定后永不复核，王国长期挂着旧档位的国耗。）
                        RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.TargetExpired, true, true);
                    }
                    // **2026-10-08**：判据补了"本国不在任何战争中"的前置 ⇒ 战时不会误走"承平"分支（见该方法注释）。
        else if (RoundtableEngine.IsPeacetimeCouncilDue(kingdom, state))
                    {
                        // 长期无战事：时间兜底的常设会议，只定决议方向（建设/防御/战备）。
                        // 它同样不自动宣战——宣战始终是玩家与原生外交的权责。
                        RoundtableEngine.TriggerCouncil(kingdom, RoundtableReason.Peacetime, true, true);
                    }

                    // **战争目标账本 · 每日收口**（2026-09-28）：与某敌国已不再交战 ⇒ 清空其目标
                    // （＝用户口径"**停战以后一次性清空，不论达成还是没达成**"的落地）。
                    RoundtableEngine.PruneWarObjectives(kingdom, state);

                    // **战争目标 · 停战复核**（**2026-09-28**）：既定目标"全部搞定"⇒ 举手开会
                    // （会期名「停战复核」）；AI 王国当场按**派系立场票决**收口，玩家君主那一支由界面问。
                    WarObjectiveEngine.TickPeaceQuestions(kingdom, state);

                    // 每日状态更新（轻量，蓝图 §4.2）——对所有王国每日执行，是否召开圆桌会议无关
                    StateManager.DailyUpdate(kingdom);

                    // **案一 §四要点4 / §十一③（2026-10-03）**：AI 君主的恩典 —— 画像分流、每国每 7 天 ≤1 次、逐条播报。
                    GraceEngine.TryAutoGrace(kingdom);
                    }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[每日Tick] {kingdom?.Name} 处理异常（已隔离，继续处理其余王国）："
                            + $"{ex.GetType().Name}: {ex.Message}");
                    }
                    }


                // 立族动议 · **受理**（2026-09-25 二次订正 · 用户裁决）：
                // 动议**提出后满 `MotionApprovalDelayDays` 天**即由 AI 君主裁决（批准 / 否决，并**当场建族**），
                // **不再等"御前会议窗口"**——实测会议节奏与动议完全脱节（和平期兜底会议 **84 天**；
                // 战时也只在"开新战线 / 目标失效 / 大远征到期"才开会）⇒ 封臣提的动议
                // **要么等过期、要么等几个月**。用户裁决：改为"提出后 3 天审批"。
                // ⚠️ **红线 7 的修订**（不是被无视）：**AI 提议**仍只在会议窗口产出
                //    （`RoundtableEngine.TriggerCouncil` → `ProduceAiMotions`），只有**受理**这一半挪到每日。
                // ⚠️ 玩家是君主时由 `ResolvePendingMotions` 内部跳过——审批权在玩家手上，AI 不代行。
                foreach (var kingdom in Kingdom.All)
                {
                    try
                    {
                        ClanFoundationEngine.ResolvePendingMotions(kingdom);
                    }
                    catch (Exception ex)
                    {
                        // 受理失败绝不能拖垮每日 tick（后面还有观测日志与其它王国要处理）
                        RoundtableDiagnostics.LogError(
                            $"[立族·受理] 异常（已忽略，不影响其余王国）：{ex.GetType().Name}: {ex.Message}");
                    }
                }

                }
                catch (Exception ex)
                {
                    // 任何异常都不应中断每日 tick（否则会连带阻断 RoundtableObserver 的观测日志与后续每日 tick）
                    RoundtableDiagnostics.LogError(
                        $"[每日Tick] 异常：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    // **P1-2（2026-10-01 交叉审核）**：复位**必须**在 `finally` —— 原先它是 `try` 的**收尾动作**，
                    // 一旦 try 内任何一处抛异常（该 try 覆盖逐国循环，共享一个 catch），`_firstTickAfterLoad`
                    // 就**永远是 true** ⇒ `silent` 恒真 ⇒ 触发链（WarOpened / TargetLost / TargetExpired / Peacetime）
                    // **全部短路** ⇒ MOD 从此"**安静地不再议事**"（且读档也不恢复）。这正是本节要根除的失效形态。
                    // ⚠️ 遗留（同条审核的另半）：逐国循环**尚未**改成"每国各自 try/catch"——那需要整体重排缩进，
                    //    风险高于收益，留在下一轮单独做（见 CHANGELOG 未闭环）。
                    _firstTickAfterLoad = false;
                }

        }

        /// <summary>
        /// 分封圆桌每日推进（变更案 §2）：
        ///   1. 据点易主 diff → 为攻下方排期竞标（`AuctionDelayDays` 天后开始）；
        ///   2. 已开始的竞标：每日让 AI 出价，并在开局时通知玩家参与；
        ///   3. 到期竞标：结算（扣款 + 易主 + 不忠后果）；
        ///   4. 每季检查军功贷款还款。
        ///
        /// **读档/开局首帧只重建快照，不排期也不结算**——否则会把历史易主当成今天的战果，
        /// 一读档就冒出一堆竞标。首帧直接返回，代价是丢掉未结算的竞标
        /// （变更案 §7.1 明列竞标不持久化，属刻意取舍而非缺陷）。
        /// </summary>
        private static void TickFiefAuctions(bool silent)
        {
            var captures = new List<FiefAuctionEngine.CaptureEvent>();
            FiefAuctionEngine.TakeDiff(captures);

            if (silent) return;

            foreach (var cap in captures)
            {
                try
                {
                    var ownerState = RoundtableEngine.GetOrCreateState(cap.NewOwner);
                    FiefAuctionEngine.ScheduleFiefDistribution(cap.NewOwner, ownerState, cap.Settlement);
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[分封] 排期异常：{ex.Message}");
                }
            }

            int today = RoundtableEngine.CurrentDay;

            foreach (var kingdom in Kingdom.All)
            {
                var state = RoundtableEngine.GetOrCreateState(kingdom);

                // 2026-09-11 审核修正：**按王国隔离异常**（见 TickFiefAuctionsForKingdom 注释）。
                try { TickFiefAuctionsForKingdom(kingdom, state, today); }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[分封] {kingdom?.Name} 每日分封处理异常：{ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 单个王国当日的分封推进（分封圆桌 / 拍卖 / 角逐 / 贷款）。
        ///
        /// 独立成法是为了让**每个王国各自兜底**：此前整段共用最外层那一个 try/catch，
        /// 任一国的一笔处理异常都会中断**其余所有王国**当日的分封
        /// （如 `ResolveContest` 直接 `ChangeHeroGold` 且无内部兜底）。
        ///
        /// 注：本方法体沿用原缩进层级，仅为减小改动面。
        /// </summary>
        private static void TickFiefAuctionsForKingdom(Kingdom kingdom, KingdomState state, int today)
        {
                // 分封圆桌落槌前，把城每日钉回统治家族——原版的归属裁决是异步的，
                // 会在 MOD 收归王室之后又把城判给别的封臣（见 FiefAuctionEngine.ReassertCrownOwnership）。
                FiefAuctionEngine.ReassertCrownOwnership(kingdom, state);

                if (state?.ActiveAuctions != null && state.ActiveAuctions.Count > 0)
                {
                    foreach (var auction in state.ActiveAuctions.Values.ToList())
                    {
                        if (auction.Finalized) continue;

                        // **2026-09-29 转正（统一）**：分封角逐只走 V2「六段状态机」——
                        // 原 v1.4.0 之前那套"每日本轮出价 → 到期货款结算 → 当场落槌"的旧状态机
                        // （含分封圆桌 decision、`KeepByRuler` 申领期、`AuctionAI.RunBidding` 每日出价、
                        //  `UiPort.NotifyFiefAuction`）已**整段删除**，开关 `V2Enabled` 一并移除。
                        // ⚠️ 保留的是 V2 真正复用的件：`DecideGrantMode` / `ApplyGrantMode` / `ResolveContest` /
                        //    `StartContest` / `Expedite` / `FinalizeAuction` / `GrantFree`（它们仍在 V2 路径里被调用）。
                        FiefAuctionEngine.TickAuctionV2(kingdom, state, auction, today);
                    }
                }

                // **2026-11-01 战功待偿**：外部易主 / 丢城作废 / 满 5 年按季转不忠。
                // 放在分封 tick 之后：当日刚成交的待偿已由 `FinalizeAuction` / `GrantFree` 结清，
                // 这里只处理"没走圆桌"的存量。
                FiefClaimLedger.Tick(kingdom, state);

                FiefAuctionEngine.TickLoanRepayments(kingdom, state);
        }

        /// <summary>
        /// 战况变化诊断：只在真的有战线开合时记一行，避免每日刷屏。
        /// 始终写入（LogError 不受「详细日志」开关控制）——排查"该开会却没开"时，
        /// 这是判断触发源是否正常工作的第一手依据。
        /// </summary>
        private static void LogWarChanges(
            Dictionary<string, List<Kingdom>> opened, Dictionary<string, List<Kingdom>> ended)
        {
            if (opened.Count == 0 && ended.Count == 0) return;

            var sb = new StringBuilder();
            // CurrentDay 是 CampaignTime 的绝对纪元天数（÷84 天/年 ≈ 年号），不是"战役已进行天数"，
            // 故带上年份一并打出，避免 91433 这种数字被误读成已玩了 250 年。
            sb.Append($"[战况] 年{CampaignTime.Now.GetYear} 纪元第{RoundtableEngine.CurrentDay}天");

            foreach (var pair in opened)
            {
                var names = string.Join("、", pair.Value.Select(k => k.Name?.ToString() ?? "?"));
                sb.Append($" | 新战线 {KingdomName(pair.Key)} → {names}");
            }

            foreach (var pair in ended)
            {
                var names = string.Join("、", pair.Value.Select(k => k.Name?.ToString() ?? "?"));
                sb.Append($" | 战事结束 {KingdomName(pair.Key)} ↔ {names}");
            }

            RoundtableDiagnostics.LogError(sb.ToString());
        }

        private static string KingdomName(string id)
        {
            var kingdom = Kingdom.All.FirstOrDefault(k => k.StringId == id);
            return kingdom?.Name?.ToString() ?? id;
        }
    }
}
