using System;                                   // 2026-10-01：本文件原无 System（历史代码全写 System.Math）；
                                                // 本轮审核修复起用 `Exception`/`Math` 短名，故显式引入
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;   // ChangeClanInfluenceAction：动员损耗各家族影响力
using TaleWorlds.CampaignSystem.Settlements;
using CalradiaRoundtable.Models;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.HarmonyPatches;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 状态管理器：每日 Tick 轻量更新家族不忠值、私人冲动值、国家精神健康度，并在阈值越过时广播事件。
    /// 设计依据：蓝图 §4.2（状态管理器）、§3.3/§4.4（不忠值+叛国预警+私人行为事件）。
    /// 本 MOD 只广播，不演绎内战/剧情；下游 MOD 监听 RoundtableEvents 实现耦合。
    /// 仅作用于有王国状态（决议）的势力；统治家族自身不参与不忠/私兵评估。
    /// </summary>
    public static class StateManager
    {
        /// <summary>国家精神低于此值（0-100）开始产生负面政治效应。</summary>
        private const float LowSpiritThreshold = 50f;

        /// <summary>
        /// 叛国阈值：国家精神越低，封臣越容易铤而走险。
        /// `NationalSpirit` 此前**只计算与广播、不作用于任何判定**（等于白算），
        /// 这里让它真正进入政治：精神低落时阈值下浮，最低到基准的 60%。
        /// </summary>
        private static float TreasonThreshold(KingdomState state)
        {
            float baseValue = RoundtableSettings.Instance?.TreasonThreshold ?? 5f;

            // 政体（2026-09-11）：专制更严酷（−1，君主不容异心）、联邦最宽容（+3，成员本就离心自治，
            // 不轻易算作叛国）。下限钳到 1，避免 MCM 把基准调到 0 时政体修正叠加成负数。
            baseValue += RoundtableEngine.GetGovernment(DraftGenerator.FindKingdom(state?.KingdomId))
                .TreasonThresholdDelta;
            if (baseValue < 1f) baseValue = 1f;

            float spirit = state?.NationalSpirit ?? LowSpiritThreshold;
            if (spirit >= LowSpiritThreshold) return baseValue;
            return baseValue * (0.6f + 0.4f * (spirit / LowSpiritThreshold));
        }

        /// <summary>
        /// 国家精神对不忠**累积**的放大系数：精神每低于 50 一点就略增，最低翻倍。
        /// 只放大上升、不放大回落——否则精神低落时连安抚政策都会一起失效，无从挽回。
        /// </summary>
        private static float SpiritDisloyaltyFactor(KingdomState state)
        {
            float spirit = state?.NationalSpirit ?? LowSpiritThreshold;
            if (spirit >= LowSpiritThreshold) return 1f;
            return 1f + (LowSpiritThreshold - spirit) / LowSpiritThreshold;   // 1.0 ~ 2.0
        }
        // 私人冲动值达到此阈值触发私人行为（蓝图 §4.2），取值来自 MCM 设置（缺省 5）。
        private static float ImpulseThreshold => RoundtableSettings.Instance?.ImpulseThreshold ?? 5f;
        // 私兵行为触发后的冷却天数（游戏每日 Tick）：长期高冲动家族约每 20 天发作一次，避免事件刷屏
        private const int PrivateActionIntervalDays = 20;

        #region 动员代价（综合国耗：经济 + 民心 + 政治）

        // 设计要点（2026-09-23 改「档位跷跷板」，见 docs/archive/变更案-2026-09-23-档位跷跷板.md）：
        //   内政数值（繁荣 / 忠诚 / 治安 / 民兵 / 属村户数）与军事数值（军团规模 / 进攻性）互为跷跷板两端，
        //   **骚扰为中轴（刻度 0，全零）**，建设端内政最高、远征端军事最高，大远征在跷跷板之外。
        //   内政数值与上下限全部集中在 Core/StanceBalance（**唯一数据源**），本文件不再自带第二份。
        // 保留在此的只有"与档位强度线性缩放"的军事/财政侧：军费按家族等级累进、不忠见 MobilizationDisloyaltyPerDay。
        // 历史（备查）：2026-09-12 曾把内政侧单向强化到"忠诚约两年清空、繁荣一年 −5000"，
        //   后果是**骚扰/袭击档位下繁荣也必然下滑**（原生城镇日增上限只有 +6，−12 已超其两倍），
        //   与"低档位仍能发展经济"的设计意图直接冲突——这正是本次改跷跷板要解决的那条。

        /// <summary>每日军费基数（×档位强度×MCM 强度），再按家族等级累进。</summary>
        private const float GoldCostPerDayBase = 60f;
        /// <summary>军费按家族等级的累进系数。</summary>
        private const float GoldCostPerTier = 40f;
        /// <summary>每日封臣不忠增量（×档位强度）——高动员本身（征兵/征税）即令封臣不满，不限于交战中。</summary>
        private const float MobilizationDisloyaltyPerDay = 0.05f;

        /// <summary>MCM「动员代价强度」百分比（缺省 100）。0 即关闭代价。</summary>
        private static float CostScale
            => (RoundtableSettings.Instance?.MobilizationCostScale ?? 100) / 100f;

        /// <summary>每日家族影响力损耗基数（×动员强度×MCM 强度）。</summary>
        private const float InfluenceDrainPerDayBase = 0.6f;
        /// <summary>MCM「影响力损耗强度」百分比（缺省 100）。0 即关闭影响力损耗。</summary>
        private static float InfluenceScale
            => (RoundtableSettings.Instance?.InfluenceDrainScale ?? 100) / 100f;

        #endregion

        // 性能优化：敌国聚落列表按敌国缓存，避免每次私人行为都全量扫描 Settlement.All。
        private static readonly Dictionary<string, List<Settlement>> EnemySettlementCache =
            new Dictionary<string, List<Settlement>>();

        // 国民度：按王国缓存上次处于交战的国家数，用于侦测"新开战"以累积外交敌意（变更案 §四）
        private static readonly Dictionary<string, int> WarCountCache = new Dictionary<string, int>();

        public static void DailyUpdate(Kingdom kingdom)
        {
            if (kingdom == null) return;
            // MCM 开关：禁用后不再更新不忠/冲动/国家精神
            if (RoundtableSettings.Instance?.ModEnabled == false) return;
            try
            {
                var state = RoundtableEngine.GetOrCreateState(kingdom);
                var res = state.CurrentResolution;
                float intensity = PatchHelpers.MobilizationIntensity(res?.Level ?? MobilizationLevel.Build);
                bool offensive = res != null && PatchHelpers.IsOffensive(res.Level);
                Kingdom enemy = offensive ? res.TargetKingdom : null;
                bool atWar = enemy != null && enemy != kingdom && kingdom.IsAtWarWith(enemy);

                // 档位效果**不再看战争状态**（2026-09-23 变更案 §3.5「唯一档位 · 不叠加」）：
                // 跷跷板要求"效果持续到下次开会被更换为止"，故每日按**当前档位**无条件结算。
                // 战争状态只影响军事侧是否真有用武之地（军团规模 / 目标选择），不影响内政结算本身。
                // 注意：不忠 / 冲动仍看 atWar（是否与决议目标国交战），与档位结算语义分离。

                foreach (var clan in kingdom.Clans)
                {
                    if (clan == kingdom.RulingClan) continue; // 统治家族即国家本身，不参与不忠/私兵评估
                    if (clan.Leader == null) continue;
                    // **P1-5（2026-10-01 交叉审核）**：per-元素隔离保留，但**必须留痕**——
                    // §二 把"状态改了却静默吞掉"列为反例；且排查时连 clanId 都拿不到。
                    try { UpdateClanLoyalty(kingdom, clan, state, intensity, atWar); }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[不忠] {kingdom.Name} 的 {clan.Name} 结算异常（已隔离，不影响其余家族）："
                            + $"{ex.GetType().Name}: {ex.Message}");
                    }
                    try { UpdateClanImpulse(kingdom, clan, state, intensity, atWar, enemy); }
                    catch (Exception ex)
                    {
                        RoundtableDiagnostics.LogError(
                            $"[冲动] {kingdom.Name} 的 {clan.Name} 结算异常（已隔离）：{ex.GetType().Name}: {ex.Message}");
                    }

                }

                ApplyStanceEffects(kingdom, state);

                UpdateNationalFatigue(kingdom, state);

                UpdateNationalSpirit(kingdom, state);

                // 派系的聚散：关系紧密的家族抱团结派，成员散尽的派系自行消散
                RoundtableEngine.UpdateFactions(kingdom, state);

                // **国策异议名单**（**2026-10-04 · 变更案《国策与派系异议》#9**）：决议落定后**只报一次** ——
                // 只告知"谁表态不同意"（**派系级 / 家族级分开点名**），**不扣任何代价**（用户口径："大战略，只需要知道谁不同意"）。
                // ⚠️ 钩子放在每日块而非"落定瞬间"：玩家当君主时决议会被 `RoundtableUI.FinalizeResolution` 覆盖，
                //    落定瞬间拿到的可能是**暂定**决议；每日快照比对（档位:起始日）能保证报到的是**最终**那一版。
                DraftGenerator.ReportOpposition(kingdom, state);

                // 君主训示的日常维护（2026-09-13）：只调部队的攻守倾向、**不碰行军**——
                // 行军令日日重下就是日日打断部队手上的事，正是 09-12 刚修掉的那类毛病
                RoundtableEngine.UpdateDirectives(kingdom, state);

                // 私盟的缔结（2026-09-11）：不再只等"私人冲动"随机触发——
                // 关系够好的两家在和平期会主动结盟，联邦政体下门槛更低（结盟是其集结票数的主要手段）。
                RoundtableEngine.TryFormPacts(kingdom, state);

                // **2026-12-18 用户口径**：AI 君主王室封地超过"应该持有的数量"（配额软上限）⇒
                // 按"先弱小后强大"分给封臣；玩家君主不自动分（玩家自己拍板）。
                FiefAuctionEngine.DistributeExcessRoyalFiefs(kingdom, state);

                // 背盟破裂的每日检视（**2026-10-02 第 5 批** · 案二 §六）：负账 ≥2 或 关系恶化且盟龄够长 ⇒
                // AI 对称撕约（记污点、播报）—— 没有这条，污点机制就只打玩家（案二原话）。
                RoundtableEngine.TryBreakPacts(kingdom, state);

                // **人情账 · 每日清理收口**（**2026-10-06 全量审核 P0-3**）：三个 `FavorLedger.PruneExpired`
                // 自 2026-10-02 写出以来**零调用点**（原注释写"调用点在各账本读取侧、无独立每日 tick"），
                // 于是人情/背盟/君恩三本账**只增不减** —— 实机存档里已有 369 条账目，读档即全量反序列化。
                // 现改为**每日一次**在此收口（窗口 720 天；清完仍超上限再丢最旧，见 `PruneExpired`），
                // 并把"原设计的读取侧清理"这一沿革记在此处：读侧清理会在界面遍历中改集合，风险更高，故弃用。
                int pruned = FavorLedger.PruneExpired(state.PactFavors, RoundtableEngine.CurrentDay)
                           + FavorLedger.PruneExpired(state.PactBetrayals, RoundtableEngine.CurrentDay)
                           + FavorLedger.PruneExpired(state.RoyalFavors, RoundtableEngine.CurrentDay);
                if (pruned > 0)
                    RoundtableDiagnostics.Log(
                        $"[人情账] {kingdom.Name} 每日清理：清掉窗口外/超限记录 {pruned} 条"
                        + $"（窗口 {FavorLedger.FavorWindowDays} 天，单账上限 {FavorLedger.MaxRecordsPerLedger}）");

                MatchmakingEngine.TryAutoMatchmake(kingdom, state);
                MatchmakingEngine.TryAutoDowry(kingdom, state);   // 案一 §六 ＋ 用户 2026-10-03：AI 皇室嫁女（先老后小／约2年一次／30岁前必嫁／40以上不参与）
                // **政体大修 · 批二（专制块）**：专制 AI 君主的**皇室吸纳**（84 天一次；玩家当君主不代决；
                // 目标是玩家家族时交 `ConsentAsk` 问玩家 —— 跨家族施加不受"家族内部事务"那条豁免）。
                MatchmakingEngine.TryAutoIntake(kingdom, state);
                // **批三**：**君主退位判定**（四模式；0 ＝ 不可被逼退；成功 420 天／失败 90 天冷却；
                // 玩家是君主时弹确认页不代决；换君走原生 `ChangeRulingClanAction`）。
                AbdicationEngine.TryDaily(kingdom, state);

                // **政体大修 · 批二（寡头 · 步①）**：望族三席每日重算 ＋ 易席点名（非寡头 ⇒ 直接返回，零动静）。
                ClanRankEngine.NoteReshuffle(kingdom);
                // AI 君主对称做媒（2026-10-03 用户口径）：每国每 90 天至多 1 次；玩家所在的国不代决。


                // ⑨ 协防请求：封臣据点遭敌威胁时向君主请援（玩家君主弹 UI，AI 君主自动裁定）
                DefenseRequestEngine.UpdateDefenseRequests(kingdom, state);

                // **v2.0 一批（2026-11-30）**：周快照／主战线分配／进攻层散兵军令。
                // 总闸关 ⇒ 首行 return；关态既有行为逐字不变。
                V2CommandEngine.Tick(kingdom, state);
            }
            catch (System.Exception ex)
            {
                // **P2-6（2026-10-01 交叉审核）**：异常**必须走 LogError**（不受「详细日志」开关控制）——
                // 原先走 `Log`，而 `VerboseLogging` **默认 false** ⇒ 默认配置下这条异常**零痕迹**，
                // 表现为"某国每日状态莫名不更新"且无从排查。此处补 StackTrace（状态机异常需要栈）。
                RoundtableDiagnostics.LogError(
                    "[状态管理] DailyUpdate 异常：" + ex.GetType().Name + ": " + ex.Message
                    + "\n" + ex.StackTrace);
            }

        }

        private static ClanObedienceRecord GetOrCreateRecord(KingdomState state, Clan clan)
        {
            var rec = state.ObedienceRecords.FirstOrDefault(r => r.ClanId == clan.StringId);
            if (rec == null)
            {
                rec = new ClanObedienceRecord { ClanId = clan.StringId };
                state.ObedienceRecords.Add(rec);
            }
            return rec;
        }

        /// <summary>该家族当前不忠值（无记录视为 0）。只读查询，不产生副作用。</summary>
        public static float GetDisloyalty(KingdomState state, Clan clan)
        {
            if (state?.ObedienceRecords == null || clan == null) return 0f;
            var rec = state.ObedienceRecords.FirstOrDefault(r => r.ClanId == clan.StringId);
            return rec?.DisloyaltyScore ?? 0f;
        }

        /// <summary>
        /// 是否因不忠而**失去申领封地的资格**（门槛＝<see cref="DisloyaltyFiefThreshold"/>，与褫夺同源）。
        ///
        /// 失格者不是"永远没地"：君主仍可主动恩赐，但只能给"最低标准"的那份
        /// （见 <c>FiefAuctionEngine.GrantSettlementTo</c>）。判断口径只此一处，
        /// 申领三入口（御前会议 / 玩家申领 / AI 封臣申领）与分封候选全部读它。
        /// </summary>
        public static bool IsDisloyalToClaim(KingdomState state, Clan clan)
            => GetDisloyalty(state, clan) >= DisloyaltyFiefThreshold;

        /// <summary>
        /// 记一笔不忠（**全 MOD 唯一公开入口** · 2026-09-30 立）。
        ///
        /// 由来：原先只有 `FiefAuctionEngine` 里一份**私有**实现（按 clanId 建记录 ＋ 写一条违规明细）；
        /// 「停战复核 · 否决众议的代价」要给**主和派各家族**记离心，故把它上移为公开接口，
        /// 由 `FiefAuctionEngine` **委派**回来 —— **一份实现**，避免两处各写一套导致口径漂移（红线 3）。
        ///
        /// ⚠️ `reasonKey` 是 **Localizer 键**；`args` 须用 `ViolationEntry.Text/Key/Government` 包装
        ///    （数值经 `CultureInfo.InvariantCulture` 传入，否则存档里的数字会被本地化）。
        /// </summary>
        public static void AddDisloyalty(KingdomState state, string clanId, float amount,
            string reasonKey, params string[] args)
        {
            if (state == null || string.IsNullOrEmpty(clanId) || amount <= 0f) return;

            state.ObedienceRecords ??= new List<ClanObedienceRecord>();
            var rec = state.ObedienceRecords.FirstOrDefault(r => r.ClanId == clanId);
            if (rec == null)
            {
                rec = new ClanObedienceRecord { ClanId = clanId };
                state.ObedienceRecords.Add(rec);
            }

            float prev = rec.DisloyaltyScore;
            rec.DisloyaltyScore = System.Math.Min(10f, prev + amount);
            rec.Violations.Add(ViolationEntry.Create(reasonKey, amount, args));

            RoundtableDiagnostics.Log(
                $"[离心] {clanId} 不忠 {prev:F1} → {rec.DisloyaltyScore:F1}（{reasonKey}）");
        }

        /// <summary>
        /// 因**立功**而下调不忠（2026-09-16 新增）。
        ///
        /// 补的正是这个缺口：此前不忠只有两个下降通道——每日自然恢复 −0.01、被褫夺封地 −3（惩罚），
        /// **没有任何一条是为"立功"准备的**。于是公式里只剩"国家动员"这类**与个人无关**的量在推高不忠
        /// （大远征期 全体封臣 +0.05/天，净 +0.04/天，200 天必到 8），玩家连年参战也改不动分数，
        /// 只能眼看它爬到 8 被抄家。这就是"我全程参战却莫名其妙不忠"的死结——
        /// 不是判定错了，而是**"参战"这个行为在公式里根本没有位置**。
        ///
        /// 与 <c>FiefAuctionEngine.AddDisloyalty</c> 相对：那条记的是**过失**，这条记的是**功劳**；
        /// 两者都落进 <see cref="ClanObedienceRecord.Violations"/>，事后可追溯分数的来龙去脉。
        /// </summary>
        public static void ReduceDisloyalty(KingdomState state, Clan clan, float amount,
            string reasonKey, string settlementName)
        {
            if (state == null || clan == null || amount <= 0f) return;

            var rec = GetOrCreateRecord(state, clan);
            float prev = rec.DisloyaltyScore;
            if (prev <= 0f) return;                        // 本就清白，不必记流水

            float next = Clamp(prev - amount, 0f, 10f);
            rec.DisloyaltyScore = next;

            rec.Violations.Add(ViolationEntry.Create(
                reasonKey, amount, ViolationEntry.Text(settlementName ?? "")));

            RoundtableDiagnostics.Log(
                $"[战功] {clan.Kingdom?.Name} 的 {clan.Name} 于「{settlementName}」立功，"
                + $"不忠 {prev:F1} → {next:F1}");
        }

        /// <summary>
        /// **战功待偿满 5 年后的"转真实不忠"**（**2026-11-01**）：每族每季最多 **2.0**。
        ///
        /// 为什么必须在这里做闸：`FiefClaimLedger.Tick` 可能一次遇到同一家族的**多条**到期待偿
        /// （君主压了 10 块城）——若逐条全转，会一次 +10 不忠、直接叛国。这里用
        /// <see cref="ClanObedienceRecord.LastFiefClaimConvertDay"/> / <see cref="ClanObedienceRecord.FiefClaimConvertedInSeason"/>
        /// 做**跨据点共享**的季闸：转不完的留在待偿账上，下季继续。
        ///
        /// 返回**实际转入的不忠值**（0 = 本季额度已用完 / 无额度）。
        /// </summary>
        public static float ApplyMatureFiefClaim(KingdomState state, Clan clan, float amount, string settlementName)
        {
            if (state == null || clan == null || amount <= 0f) return 0f;

            var rec = GetOrCreateRecord(state, clan);
            int today = RoundtableEngine.CurrentDay;

            // 新的一季（或旧档首次）：重置本季已转额。
            if (rec.LastFiefClaimConvertDay < 0
                || today - rec.LastFiefClaimConvertDay >= FiefAuctionEngine.SeasonDays)
            {
                rec.LastFiefClaimConvertDay = today;
                rec.FiefClaimConvertedInSeason = 0f;
            }

            float cap = FiefClaimLedger.MatureConvertPerSeason - rec.FiefClaimConvertedInSeason;
            if (cap <= 0f) return 0f;

            float take = System.Math.Min(amount, cap);
            AddDisloyalty(state, clan.StringId, take, "violation_fief_hoarded",
                ViolationEntry.Text(settlementName ?? ""));
            rec.FiefClaimConvertedInSeason += take;
            return take;
        }

        /// <summary>
        /// 不忠值：与统治家族关系差、小家族、低阶、战争损耗 → 上升；和平与好关系 → 回落。
        /// 上穿 5 时广播 OnTreasonDetected（每次越过仅一次，避免重复预警）。
        /// </summary>
        private static void UpdateClanLoyalty(Kingdom kingdom, Clan clan, KingdomState state, float intensity, bool atWar)
        {
            var ruling = kingdom.RulingClan;
            if (ruling == null) return;

            var rec = GetOrCreateRecord(state, clan);

            int rel = clan.GetRelationWithClan(ruling);                 // [-100,100]
            float delta = (0f - rel) * 0.0006f;                          // 关系差→升；好→降
            if (clan.IsMinorFaction) delta += 0.01f;
            delta += System.Math.Max(0, 4 - clan.Tier) * 0.004f;         // 低阶更易不满
            // ── 国家层面的加压：与"你个人出没出力"无关的那一部分（2026-09-16 重构）──
            //
            // 高动员本身即令封臣不满（征兵、征税、军役），不限于交战中——
            // 此前仅由 atWar 触发，导致"决议已下但尚未开战"的空窗期毫无政治代价
            // 国家行为规则（变更案 §5）：不忠累积速率按战略文化缩放（如巴旦尼亚 0.8——封臣更能忍）
            // 政体（2026-09-11）：不忠累积速率 ÷ 政体系数——专制 ×1.15（高压政治，不满积累更快）、
            // 联邦 ×0.70（中央本就管不细，离心的日常表现不被记为不忠）。
            //
            // 之所以把它抽成独立一项再判断豁免：这两项先前是**无条件**加在每个人头上的
            // （战争期合计 +0.08/天），而个人项只有"与君主关系 / 小家族 / 低阶"。
            // 结果是**连年征战者与在家躺着的人在分数上完全一样**——玩家"我全程带军团，
            // 却越来越不忠"的死结正在这里：不是判定错了，而是他出的力**在公式里没有任何位置**。
            float nationalPressure = MobilizationDisloyaltyPerDay * intensity * CostScale
                                     * StrategicCultureFactory.Get(kingdom).DisloyaltyAccumulationRate
                                     * RoundtableEngine.GetGovernment(kingdom).DisloyaltyScale;
            if (atWar) nationalPressure += 0.03f * intensity;            // 高动员战争损耗加压

            // 近期参过战的人免缴这份"与己无关"的税：他已经在为这场战争流血了。
            // 只免**国家层面**——"与君主关系差""小家族""低阶"这些**个人**因素照算，
            // 否则就成了"打过仗就永远不会不忠"。窗口见 WarMeritTracker.LoyaltyCreditDays。
            if (WarMeritTracker.HasActiveLoyaltyCredit(clan)) nationalPressure = 0f;

            delta += nationalPressure;
            delta -= 0.01f;                                              // 自然恢复（和平/好关系时净回落）

            // 国家精神低落时封臣更易离心：只放大不忠的**上升**部分
            if (delta > 0f) delta *= SpiritDisloyaltyFactor(state);

            float prev = rec.DisloyaltyScore;
            float next = Clamp(prev + delta, 0f, 10f);
            rec.DisloyaltyScore = next;

            float threshold = TreasonThreshold(state);
            if (prev < threshold && next >= threshold)
            {
                rec.Violations.Add(ViolationEntry.Create(
                    "violation_disloyalty",
                    next,
                    ViolationEntry.Text(next.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)),
                    ViolationEntry.Text(rel.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    ViolationEntry.Key(atWar ? "violation_at_war" : "violation_at_peace")));
                RoundtableDiagnostics.Log($"[不忠] {kingdom.Name} 的 {clan.Name} 不忠值 {next:F1} → 叛国预警");
                RoundtableEvents.RaiseTreasonDetected(kingdom, clan, next);
            }

            // 抄没封地必须**独立于"越线瞬间"**判定（2026-09-11 审核修正）。
            // 旧实现把它放在上面那个 if 里：可越线那一刻分数刚过阈值，远达不到 ConfiscateThreshold(8)，
            // 而越线后条件不再成立 → **整条"剥夺封地"永远不会触发**（死代码）。
            // 现改为每次结算后检查：达 8 即剥夺一处封地，剥夺后分数回落 3，自然形成冷却。
            if (next >= DisloyaltyFiefThreshold) ApplyTreasonConsequence(kingdom, state, clan, rec);
        }

        /// <summary>
        /// 不忠越线值（0-10）：达到此值，家族**既被君主褫夺一处封地、也失去申领封地的资格**。
        ///
        /// 两个后果刻意共用同一门槛（2026-09-16 玩家反馈裁定）：会被抄家的家族，
        /// 本就不该还能张口要城——此前申领不看不忠，导致"申领获批 → 次日被褫夺 → 城回王室 →
        /// 再申领同一座 → 再被夺"的空转（实测 07:11 获批、07:12 就被抄走）。
        ///
        /// 申领侧一律走 <see cref="IsDisloyalToClaim"/>，褫夺侧见 <see cref="ApplyTreasonConsequence"/>；
        /// 改这里即两处同时生效，不要再各写一份 8。
        /// </summary>
        public const float DisloyaltyFiefThreshold = 8f;

        /// <summary>每次剥夺后不忠回落多少——既是惩罚，也避免一天抄一次家。</summary>
        private const float ConfiscateRelief = 3f;

        /// <summary>**玩家君主问过一次"是否褫夺"之后的冷却**（天）——防每日追问刷屏（2026-11-01）。</summary>
        public const int TreasonAskCooldownDays = 30;

        /// <summary>
        /// 不忠越线的后果：君主剥夺其**一处封地**、收归王室。
        ///
        /// **2026-11-01 用户口径（玩家君主不代决）**：
        ///   · 玩家是君主 ⇒ **不自动抄没**，只把（家族／封地／不忠值）登记进
        ///     <see cref="TreasonDecisionQueue"/>，由 `UI/TreasonAsk` 弹「是/否」；
        ///   · AI 君主 ⇒ 仍按原逻辑**自动**执行（保持 AI 世界的既有节奏）。
        ///   · 询问冷却 <see cref="TreasonAskCooldownDays"/> 天（按家族记在 `AiActionLedger`，随档），
        ///     玩家答"否"后不会第二天又被问；若 30 天后仍不忠 ≥ 8，会再问一次。
        ///
        /// 剥夺后不忠回落，既是"已受惩罚"，也天然形成冷却（否则会一天抄一次）。
        /// </summary>
        private static void ApplyTreasonConsequence(Kingdom kingdom, KingdomState state, Clan clan,
            ClanObedienceRecord rec)
        {
            if (state == null || clan == null || rec == null) return;
            if (rec.DisloyaltyScore < DisloyaltyFiefThreshold) return;
            if (kingdom?.RulingClan?.Leader == null || clan == kingdom.RulingClan) return;   // 君主不抄自己

            var fief = clan.Fiefs != null && clan.Fiefs.Count > 0 ? clan.Fiefs[0] : null;
            var settlement = fief?.Settlement;
            if (settlement == null) return;   // 无封地可抄：无从剥夺
            if (settlement.OwnerClan != clan) return;   // 归属已不一致（旧档 / 其它 MOD 改过）：先不抄，免得抄错

            // ⚠️ **玩家是君主 ⇒ 只挂起、不动手**（红线 8：不代玩家决定）。
            //    位置必须在 `ChangeOwnerOfSettlementAction` **之前**——一旦已经易主，再问就是"先斩后奏"。
            if (RoundtableEngine.IsPlayerRuler(kingdom))
            {
                int day = RoundtableEngine.CurrentDay;
                string action = AiActionLedger.TreasonAskPrefix + clan.StringId;
                if (!AiActionLedger.IsDue(state.AiActions, kingdom.StringId, action, day, TreasonAskCooldownDays))
                    return;   // 刚问过（或刚否过）⇒ 冷却内不再问
                // 队列自身也去重（同日多次结算 / 多条动议）——重复入队会让玩家被同一件事连问两次。
                TreasonDecisionQueue.Enqueue(kingdom, clan, settlement, rec.DisloyaltyScore, day);
                return;
            }

            ExecuteTreasonConfiscation(kingdom, state, clan, settlement);
        }

        /// <summary>
        /// **执行一次"不忠抄没"**（**2026-11-01** 从 <see cref="ApplyTreasonConsequence"/> 拆出）：
        /// 玩家批准（`UI/TreasonAsk` 的"是"）与 AI 君主自动路径**共用这一份**，避免两处各写一套口径。
        ///
        /// 只做四件事：易主 → 不忠回落 3 → 记一条 `violation_confiscate` → 留痕／播报。
        /// **不另扣关系与君恩**——这是"叛国后果"，不是君主主动的「褫夺·封地」恩典档（后者走 `GraceEngine`）。
        ///
        /// 执行前复核：`settlement.OwnerClan == clan`。玩家在屏上停留期间世界被暂停，理论上不会变；
        /// 但读档／其它 MOD 可能在别处改归属 ⇒ 不满足则**中止并留痕**，绝不"抄一块已经不是他的地"。
        /// </summary>
        public static bool ExecuteTreasonConfiscation(Kingdom kingdom, KingdomState state, Clan clan, Settlement settlement)
        {
            if (state == null || kingdom?.RulingClan?.Leader == null || clan == null || settlement == null) return false;
            if (clan == kingdom.RulingClan) return false;

            if (settlement.OwnerClan != clan)
            {
                RoundtableDiagnostics.LogError(
                    $"[叛国] 中止：封地「{settlement.Name}」已不属于 {clan.Name}"
                    + $"（现主 {settlement.OwnerClan?.Name?.ToString() ?? "无"}）⇒ 本次不抄没");
                return false;
            }

            try
            {
                ChangeOwnerOfSettlementAction.ApplyByDefault(kingdom.RulingClan.Leader, settlement);
            }
            catch (System.Exception ex)
            {
                RoundtableDiagnostics.LogError($"[叛国] 剥夺封地失败（{settlement.Name}）：{ex.GetType().Name}: {ex.Message}");
                return false;
            }

            var rec = GetOrCreateRecord(state, clan);
            rec.DisloyaltyScore = System.Math.Max(0f, rec.DisloyaltyScore - ConfiscateRelief);
            rec.Violations.Add(ViolationEntry.Create(
                "violation_confiscate",
                ConfiscateRelief,
                ViolationEntry.Text(settlement.Name?.ToString())));

            RoundtableDiagnostics.LogError(
                $"[叛国] {kingdom.Name} 的 {clan.Name} 不忠过甚，"
                + $"{kingdom.RulingClan.Name} 剥夺其「{settlement.Name}」收归王室"
                + $"（不忠 → {rec.DisloyaltyScore:F1}）");

            if (clan == Clan.PlayerClan)
                RoundtableDiagnostics.Notify(
                    Localizer.Get("notify_treason_confiscated", settlement.Name, kingdom.RulingClan.Name));
            return true;
        }

        /// <summary>
        /// **玩家批准褫夺**（`UI/TreasonAsk` 的"是"）：执行抄没并出队。
        /// ⚠️ 执行失败也出队——否则同一块"已经不属于他的地"会永远卡在队首、把后面的待裁全堵死。
        /// </summary>
        public static bool AcceptTreasonDecision(TreasonDecisionQueue.Decision decision)
        {
            if (decision == null) return false;
            if (decision.Kingdom == null || decision.Clan == null || decision.Settlement == null)
            {
                TreasonDecisionQueue.Remove(decision);
                RoundtableDiagnostics.LogError("[褫夺·裁决] 待裁条目已失效（对象为空）⇒ 出队作废");
                return false;
            }

            var state = RoundtableEngine.GetOrCreateState(decision.Kingdom);
            bool ok = ExecuteTreasonConfiscation(decision.Kingdom, state, decision.Clan, decision.Settlement);
            TreasonDecisionQueue.Remove(decision);

            if (!ok)
                RoundtableDiagnostics.LogError(
                    $"[褫夺·裁决] 玩家批准，但执行未成（局面已变）⇒ 本条作废："
                    + $"{decision.Clan?.Name}／「{decision.Settlement?.Name}」");
            else
                RoundtableDiagnostics.LogError(
                    $"[褫夺·裁决] 玩家批准：{decision.Clan?.Name} 的「{decision.Settlement?.Name}」收归王室"
                    + $"（不忠 {decision.Disloyalty:F1} → {GetDisloyalty(state, decision.Clan):F1}）");
            return ok;
        }

        /// <summary>
        /// **玩家否决褫夺**（`UI/TreasonAsk` 的"否"／ESC）：不动封地，记 <see cref="TreasonAskCooldownDays"/> 天冷却并出队。
        ///
        /// 冷却记在 `AiActionLedger`（随档），键按家族区分；否则次日结算又会把同一家重新问一遍。
        /// 不扣关系、不扣不忠——玩家只是选择"这次不抄"，不是惩罚该家族。
        /// </summary>
        public static void DeclineTreasonDecision(TreasonDecisionQueue.Decision decision)
        {
            if (decision == null) return;
            if (decision.Kingdom == null || decision.Clan == null)
            {
                TreasonDecisionQueue.Remove(decision);
                RoundtableDiagnostics.LogError("[褫夺·裁决] 待裁条目已失效（对象为空）⇒ 出队作废");
                return;
            }

            var state = RoundtableEngine.GetOrCreateState(decision.Kingdom);
            AiActionLedger.Note(state?.AiActions, decision.Kingdom?.StringId,
                AiActionLedger.TreasonAskPrefix + decision.Clan?.StringId, RoundtableEngine.CurrentDay);
            TreasonDecisionQueue.Remove(decision);

            RoundtableDiagnostics.LogError(
                $"[褫夺·裁决] 玩家否决：保留 {decision.Clan?.Name} 的「{decision.Settlement?.Name}」"
                + $"（不忠 {decision.Disloyalty:F1}）⇒ {TreasonAskCooldownDays} 天内不再就同一家族追问");
        }

        /// <summary>
        /// 私人冲动值：高动员 + 与统治家族关系紧张 + 交战数量 + 小家族 推高。
        /// 达阈值且冷却结束 → 触发私人行为（烧村/伏击/私盟）并广播 OnPrivateAction；随后进入冷却。
        /// </summary>
        private static void UpdateClanImpulse(Kingdom kingdom, Clan clan, KingdomState state, float intensity, bool atWar, Kingdom enemy)
        {
            var ruling = kingdom.RulingClan;
            if (ruling == null) return;

            var rec = GetOrCreateRecord(state, clan);

            int rel = clan.GetRelationWithClan(ruling);
            int wars = clan.FactionsAtWarWith?.Count ?? 0;

            float impulse = intensity * 3f
                          + System.Math.Max(0, 20 - rel) * 0.08f
                          + System.Math.Min(3, wars) * 0.4f;
            if (clan.IsMinorFaction) impulse += 0.8f;
            rec.PersonalImpulseValue = impulse;

            if (rec.PrivateActionCooldown > 0) rec.PrivateActionCooldown--;
            if (impulse >= ImpulseThreshold && rec.PrivateActionCooldown <= 0)
            {
                TriggerPrivateAction(kingdom, clan, atWar, enemy);
                rec.PrivateActionCooldown = PrivateActionIntervalDays;
            }
        }

        /// <summary>
        /// 私人行为触发：交战中 → 对敌国聚落烧村/伏击；和平 → 与同王国其他家族私盟。仅广播，演绎交由下游 MOD。</summary>
        private static void TriggerPrivateAction(Kingdom kingdom, Clan clan, bool atWar, Kingdom enemy)
        {
            PrivateActionType action;
            object target;

            if (atWar && enemy != null)
            {
                // 私人恩怨优先：先找与自己有仇的家族的地盘下手（蓝图 §4.2 的意图，
                // 此前 Hatreds/Rivalries 完全没接线，挑目标是随机的）
                var enemySettlement = GetEnemySettlement(enemy, clan);
                target = enemySettlement;
                // Village 是 SettlementComponent 子类（非 Settlement 子类），经 SettlementComponent 判定；
                // 村落优先判为烧村，否则（城镇/城堡）为伏击
                action = enemySettlement.SettlementComponent is Village ? PrivateActionType.BurnVillage : PrivateActionType.Ambush;
            }
            else
            {
                // **私盟排他**（**2026-09-26 用户裁决**：「一个家族同时和很多个家族有私盟也太怪了」）。
                // ⚠️ 旧实现 `FirstOrDefault(c => c != clan && c != RulingClan)` 是在**无序集合**上取第一个，
                //    等于随机抓一个对象，且**根本不看双方是否已有盟在身** ⇒ 同一家能攒下好几份盟约。
                //    现改为"**只挑双方都还有余量的人**"，判据与另两处创建点共用（`CanClanFormNewPact`）。
                var st = RoundtableEngine.GetOrCreateState(kingdom);

                if (!RoundtableEngine.CanClanFormNewPact(st, clan))
                {
                    RoundtableDiagnostics.Log(
                        $"[私人行为] {kingdom.Name} 的 {clan.Name} 想结私盟，但自己的盟约已达上限"
                        + $"（{RoundtableEngine.MaxPactsPerClan} 家）⇒ 本次不动作（私盟排他，2026-09-26）");
                    return;   // 本次私人行为作废；冷却仍由调用方照常设定 ⇒ 不会天天重试
                }

                var peer = kingdom.Clans.FirstOrDefault(c => c != clan && c != kingdom.RulingClan
                                                          && RoundtableEngine.CanClanFormNewPact(st, c));
                if (peer == null)
                {
                    RoundtableDiagnostics.Log(
                        $"[私人行为] {kingdom.Name} 的 {clan.Name} 想结私盟，但朝中已无还有余量的对象"
                        + $"（各家都满 {RoundtableEngine.MaxPactsPerClan} 家）⇒ 本次不动作");
                    return;
                }

                target = peer;
                action = PrivateActionType.PrivatePact;

                // 记下盟约：此前只广播事件、不留痕，于是"结了盟"对投票毫无影响。
                // 有记录后，盟友才会在裁定中互相背书（见 DraftGenerator.BuildClanSupport）。
                st.Pacts ??= new List<ClanPactRecord>();
                st.Pacts.Add(new ClanPactRecord
                {
                    ClanAId = clan.StringId,
                    ClanBId = peer.StringId,
                    StartDay = RoundtableEngine.CurrentDay,
                });
            }

            RoundtableDiagnostics.Log(
                $"[私人行为] {kingdom.Name} 的 {clan.Name} → {action}（目标 {TargetLabel(target)}）");

            // 烧村累积外交敌意（变更案 §四：外交敌意 "每次…烧村累积"）
            if (action == PrivateActionType.BurnVillage)
            {
                var fs = RoundtableEngine.GetOrCreateState(kingdom);
                fs.DiplomaticEnmity = Clamp(fs.DiplomaticEnmity + 2f, 0f, 100f);
            }

            RoundtableEvents.RaisePrivateAction(clan, action, target);
        }

        /// <summary>按敌国取一个所属聚落（缓存，避免每次都全量扫描 Settlement.All）。</summary>
        private static Settlement GetEnemySettlement(Kingdom enemy, Clan attacker = null)
        {
            if (enemy == null) return null;
            if (!EnemySettlementCache.TryGetValue(enemy.StringId, out var list))
            {
                list = Settlement.All.Where(s => s.OwnerClan?.Kingdom == enemy).ToList();
                EnemySettlementCache[enemy.StringId] = list;
            }

            // 先找仇家的地盘——公报私仇才是私人行为的味道；没有仇家再随便挑一个
            if (attacker != null)
            {
                var rivalTarget = list.FirstOrDefault(s => s.OwnerClan != null
                    && RoundtableEngine.AreRivals(attacker, s.OwnerClan));
                if (rivalTarget != null) return rivalTarget;
            }

            return list.FirstOrDefault();
        }

        private static string TargetLabel(object target)
        {
            if (target is Settlement s) return s.Name?.ToString() ?? "未知聚落";
            if (target is Clan c) return c.Name?.ToString() ?? "未知家族";
            return target?.ToString() ?? "无";
        }

        /// <summary>
        /// 档位效果（综合国耗 **＋ 内政红利**）：按**当前档位**逐日结算每块封地的
        /// 繁荣 / 忠诚 / 治安 / 民兵 / 属村户数，以及各家族的军费与影响力。
        ///
        /// 2026-09-23 改「档位跷跷板」（`docs/archive/变更案-2026-09-23-档位跷跷板.md`）：
        ///   · 内政数值（含**正增益**）与上下限全部取自 <see cref="StanceBalance"/>（唯一数据源）；
        ///   · **不再看战争状态**——跷跷板要求"效果持续到下次开会被更换为止"（变更案 §3.5）；
        ///   · 军事 / 财政侧（军费、影响力）仍按「档位强度」缩放，与既有行为完全一致。
        ///
        /// 实现要点（1.5.2 实测）：
        ///   · Kingdom.Fiefs 的元素本身就是 Town（含城市与城堡），可直接改 Loyalty/Security/Prosperity；
        ///   · 财政只能走 Hero.ChangeHeroGold —— Clan.Gold 与 Town.Gold 均为只读，直接写会编译不过；
        ///   · 内政侧**单侧限位**：增益不越软顶、损耗不穿下限（见 <see cref="StepToward"/>）。
        /// </summary>
        private static void ApplyStanceEffects(Kingdom kingdom, KingdomState state)
        {
            // ⚠️ **唯一档位**（变更案 §3.5）：本方法只读 state.CurrentResolution 这一处。
            //    禁止改成"遍历进行中的战争逐场结算"——那正是多政策叠加的来源
            //    （A 战定远征、B 战又定袭击 ⇒ 只能袭击生效，两档绝不相加）。
            var level = state?.CurrentResolution?.Level ?? MobilizationLevel.Build;

            float civicScale = CostScale;    // 内政侧：档位差异已写在表里，此处只吃 MCM 强度
            if (civicScale <= 0f) return;    // MCM「动员代价强度」归零＝本机制整体关闭（反证用）
            float scale = PatchHelpers.MobilizationIntensity(level) * civicScale;   // 军事/财政侧：沿用原口径

            // 内政侧：城镇与城堡的繁荣、忠诚、治安、民兵、属村户数（正增益带软顶）
            float sumProsperity = 0f, sumLoyalty = 0f, sumSecurity = 0f;
            int fiefCount = 0;
            if (kingdom.Fiefs != null)
            {
                foreach (var fief in kingdom.Fiefs)
                {
                    if (fief == null) continue;
                    try
                    {
                        ApplyFiefStance(fief, level, civicScale, state);
                        sumProsperity += fief.Prosperity;
                        sumLoyalty += fief.Loyalty;
                        sumSecurity += fief.Security;
                        fiefCount++;
                    }
                    catch (System.Exception ex)
                    {
                        // **P1-5（2026-10-01 交叉审核）**：改封地失败**必须留痕**（不可回退的外部状态被吞＝§二 反例）
                        RoundtableDiagnostics.LogError(
                            $"[档位] {kingdom.Name} 的「{fief.Name}」档位效果未落（已隔离，不影响其余封地）："
                            + $"{ex.GetType().Name}: {ex.Message}");
                    }
                }
            }

            // 埋点（变更案 §3.5 第 2 条）：**每王国每日一行**。
            // 万一出现"多档叠加"，本行会同时暴露两个档位；水位用于验收"建设档是否真的在涨"。
            if (fiefCount > 0)
            {
                RoundtableDiagnostics.Log(
                    $"[档位生效] {kingdom.Name} 档位={DraftGenerator.NameOf(level)}"
                    + $"（唯一来源 CurrentResolution；决议起算日 {state?.CurrentResolution?.StartDay ?? 0}）"
                    + $" 效果：忠诚 {StanceBalance.LoyaltyPerDay(level) * civicScale:+0.00;-0.00;0.00}"
                    + $"/治安 {StanceBalance.SecurityPerDay(level) * civicScale:+0.00;-0.00;0.00}"
                    + $"/繁荣 {StanceBalance.ProsperityPerDay(level) * civicScale:+0;-0;0}"
                    + $"/民兵 {StanceBalance.MilitiaPerDay(level) * civicScale:+0;-0;0}"
                    + $"/属村户数 {StanceBalance.HearthPerDay(level) * civicScale:+0;-0;0}"
                    + $" ｜ 均繁荣 {sumProsperity / fiefCount:F0} 均忠诚 {sumLoyalty / fiefCount:F0}"
                    + $" 均治安 {sumSecurity / fiefCount:F0}");
            }

            // 财政：各家族按等级累进军费。含统治家族——君主同样得为自己的决议掏钱
            foreach (var clan in kingdom.Clans)
            {
                var leader = clan?.Leader;
                if (leader == null) continue;
                try
                {
                    int cost = (int)(GoldCostPerDayBase * scale + GoldCostPerTier * scale * clan.Tier);
                    if (cost > 0) leader.ChangeHeroGold(-cost);
                    }
                    catch (Exception ex)
                    {
                    // **P1-5（2026-10-01 交叉审核）**：扣费失败**必须留痕**（原先连一行日志都没有 ⇒ 账面与状态静默不一致）
                    RoundtableDiagnostics.LogError(
                        $"[军费] {kingdom.Name} 的 {clan.Name} 扣费未落（已隔离，不影响其余家族）："
                        + $"{ex.GetType().Name}: {ex.Message}");
                    }

            }

            // 政治资本：高动员同时消耗各家族影响力（"影响力损耗强度"控制），
            // 让穷兵黩武也付出政治代价——与金币/民心代价并列，构成"打得起但打不久"的权衡
            if (InfluenceScale > 0f)
            {
                float drain = InfluenceDrainPerDayBase * scale * InfluenceScale;
                if (drain > 0f)
                {
                    foreach (var clan in kingdom.Clans)
                    {
                        if (clan == null) continue;
                        try { ChangeClanInfluenceAction.Apply(clan, -drain); }
                        catch (Exception ex)
                        {
                            // **P1-5（2026-10-01 交叉审核）**：扣影响力失败**必须留痕**（§二 反例形态）
                            RoundtableDiagnostics.LogError(
                                $"[影响力损耗] {kingdom.Name} 的 {clan.Name} 扣除未落（已隔离）："
                                + $"{ex.GetType().Name}: {ex.Message}");
                        }
                    }

                }
            }
        }

        /// <summary>
        /// 单块封地的档位效果：内政五项（繁荣 / 忠诚 / 治安 / 民兵 / 属村户数）。
        /// 数值一律取自 <see cref="StanceBalance"/>（唯一数据源），本方法只负责"怎么落"。
        /// </summary>
        private static void ApplyFiefStance(Town fief, MobilizationLevel level, float civicScale, KingdomState state)
        {
            bool castle = fief.IsCastle;

            // **政体大修 · 批二（联邦）**：**私盟的每日封地加成** —— 经济盟 ⇒ 繁荣、政治盟 ⇒ 忠诚
            //   （用户："增加了据点繁荣增速……硬数值要能对冲大远征的扣减"；"忠诚度增强 +2"）。
            //   其余政体这两项档案值为 0 ⇒ 与档位效果相加时**逐字同旧**；上下限仍走同一个 `StepToward`。
            RoundtableEngine.PactDailyFiefBonus(state, fief.OwnerClan, out float pactProsperity, out float pactLoyalty);

            fief.Loyalty = StepToward(fief.Loyalty, StanceBalance.LoyaltyPerDay(level) * civicScale + pactLoyalty,
                StanceBalance.LoyaltyFloor, StanceBalance.LoyaltySecurityCap);
            fief.Security = StepToward(fief.Security, StanceBalance.SecurityPerDay(level) * civicScale,
                StanceBalance.SecurityFloor, StanceBalance.LoyaltySecurityCap);
            fief.Prosperity = StepToward(fief.Prosperity, StanceBalance.ProsperityPerDay(level) * civicScale + pactProsperity,
                castle ? StanceBalance.CastleProsperityFloor : StanceBalance.TownProsperityFloor,
                castle ? StanceBalance.CastleProsperityCap : StanceBalance.TownProsperityCap);

            // 民兵（用户 2026-09-23 定：建设 +2 … 大远征 +10；不设人工上限，由原生退役项 2.5%/天 自平衡）。
            // ⚠️ Settlement.Militia 的 setter 会经 _readyMilitia 触发
            //    SpawnMilitiaParty() / TransferReadyMilitiasToMilitiaParty()（Settlement.cs:201-223），
            //    故只做**每据点每日一次的小增量**，绝不每帧写、绝不整额回写。
            // ⚠️ `Fief.Militia` 是**只读**转发（反编译实证 `Fief.cs:17`：`=> Owner.Settlement.Militia`），
            //    可写的是 `Settlement.Militia`；`BoundVillages` 同样在 Settlement 上（SettlementComponent.Settlement）。
            var settlement = fief.Settlement;
            if (settlement == null) return;

            float militiaDelta = StanceBalance.MilitiaPerDay(level) * civicScale;
            if (militiaDelta != 0f)
            {
                float nextMilitia = settlement.Militia + militiaDelta;
                settlement.Militia = nextMilitia < 0f ? 0f : nextMilitia;
            }

            // 属村户数：原生村庄 ≥600 户时只剩 +0.2/天，被劫掠过更是负增长 ——
            // 「建设」要救的正是这些村子（用户 2026-09-23 定：+3 / +2 / 0 / −1 / −2）。
            float hearthDelta = StanceBalance.HearthPerDay(level) * civicScale;
            if (hearthDelta == 0f) return;
            var villages = settlement.BoundVillages;
            if (villages == null) return;
            foreach (var village in villages)
            {
                if (village == null) continue;
                try
                {
                    village.Hearth = StepToward(village.Hearth, hearthDelta,
                        StanceBalance.HearthFloor, StanceBalance.HearthCap);
                    }
                    catch (Exception ex)
                    {
                    // **P1-5（2026-10-01 交叉审核）**：属村户数未落**必须留痕**（§二 反例形态）
                    RoundtableDiagnostics.LogError(
                        $"[属村] {village.Name} 户数未落（已隔离，不影响其余属村）："
                        + $"{ex.GetType().Name}: {ex.Message}");
                    }

            }
        }

        /// <summary>
        /// **单侧限位**步进：增益不越过软顶、损耗不击穿下限；已越过限位的既有值**不因本步被拉回**
        /// ——否则"建设"反而会削掉原生已长成的繁荣（那是反向 bug，不是钳位）。
        ///
        /// 软顶为什么必须有：原生模型挡不住我们——城镇繁荣 &gt;6000 只有 −1 的反向项，
        /// 而建设档 +6/天，不封顶会把全图城镇推到无限繁荣。
        /// </summary>
        private static float StepToward(float current, float delta, float floor, float ceiling)
        {
            if (delta == 0f) return current;
            if (delta > 0f)
            {
                if (current >= ceiling) return current;
                float up = current + delta;
                return up > ceiling ? ceiling : up;
            }
            if (current <= floor) return current;
            float down = current + delta;
            return down < floor ? floor : down;
        }

        /// <summary>
        /// 档位效果的**可读摘要**（界面悬浮提示 / 六档详情带 / 日志共用）。
        ///
        /// 2026-09-23 起改为**跷跷板口径**：正号＝增益、负号＝损耗，不再是"只有损耗"——
        /// 建设 / 防御档现在会提升繁荣、忠诚、治安、民兵与属村户数（见 <see cref="StanceBalance"/>）。
        /// 数值一律取自 <see cref="StanceBalance"/>（唯一数据源），此处只做格式化。
        /// </summary>
        public static string DescribeMobilizationCost(MobilizationLevel level)
        {
            float costScale = CostScale;
            if (costScale <= 0f) return Localizer.Get("mobcost_none_disabled");

            // 军事/财政侧仍按"档位强度"缩放（与既有行为一致：建设 0 / 骚扰 0.2 / … / 大远征 1.0）
            float militaryScale = PatchHelpers.MobilizationIntensity(level) * costScale;
            int gold = (int)(GoldCostPerDayBase * militaryScale);
            float infl = InfluenceDrainPerDayBase * militaryScale * InfluenceScale;

            return Localizer.Get("mobcost_daily",
                StanceBalance.LoyaltyPerDay(level) * costScale,
                StanceBalance.SecurityPerDay(level) * costScale,
                StanceBalance.ProsperityPerDay(level) * costScale,
                StanceBalance.MilitiaPerDay(level) * costScale,
                StanceBalance.HearthPerDay(level) * costScale,
                gold, infl, MobilizationDisloyaltyPerDay * militaryScale);
        }

        /// <summary>
        /// 国民度 / 战略疲劳（变更案 §四）：战争疲劳、外交敌意、财政透支、民众厌战四项每日累积与衰减。
        /// 全程轻量（只判自身王国状态，不遍历聚落）；累积速率由 MCM「国民度累积速度」整体缩放，自然衰减不受影响。
        /// 这些指标经 <see cref="RoundtableEngine.CalculateIdIndex"/> 等回灌三角指数，使"长期战争"产生真实政治代价
        /// （变更案 Fixed：AI 不再年年选骚扰——疲劳让高动员成为需要权衡的抉择）。
        /// </summary>
        private static void UpdateNationalFatigue(Kingdom kingdom, KingdomState state)
        {
            float rateScale = (RoundtableSettings.Instance?.NationalFatigueScale ?? 100) / 100f;

            bool atWar = Kingdom.All.Any(k => k != kingdom && kingdom.IsAtWarWith(k));
            var res = state.CurrentResolution;
            MobilizationLevel level = res?.Level ?? MobilizationLevel.Build;

            int warCount = atWar ? Kingdom.All.Count(k => k != kingdom && kingdom.IsAtWarWith(k)) : 0;

            // 外交敌意：侦测"新开战"（交战国数增加）→ 累加；不增则按日缓慢消退
            if (WarCountCache.TryGetValue(kingdom.StringId, out int prevWars) && warCount > prevWars)
            {
                float gain = 0.5f * (warCount - prevWars) * rateScale;
                state.DiplomaticEnmity = Clamp(state.DiplomaticEnmity + gain, 0f, 100f);
                RoundtableDiagnostics.Log($"[国民度] {kingdom.Name} 新开战 → 外交敌意 +{gain:F1}（现 {state.DiplomaticEnmity:F1}）");
            }
            WarCountCache[kingdom.StringId] = warCount;
            state.DiplomaticEnmity = Clamp(state.DiplomaticEnmity * 0.999f, 0f, 100f);

            if (!atWar)
            {
                // 战争疲劳（2026-09-12 新增恢复）：和平期按日偿还"体力债"——
                // 满值 100 约需 180 天（半年）清空，每日 −100/180 ≈ −0.556。
                // 采用线性而非"外交敌意 *0.999"的指数式：停战后以可预期节奏恢复，
                // 短期和平只能缓解、无法洗清长年征战的疲惫。
                // 与外交敌意一致：自然恢复不乘 NationalFatigueScale（MCM 只缩放累积、不缩放恢复）。
                state.WarFatigue = Clamp(state.WarFatigue - 100f / 180f, 0f, 100f);
                return;
            }

            // 战争疲劳：在战每日 +0.022（约每年 +2）；高烈度额外叠加。
            //
            // **2026-10-18 用户口径（战损比也计入）**：
            //   · 我方损失 : 对方损失 ≤ **1:3** ⇒ **不加权**（只按时间积累）；
            //   · = **3:1** ⇒ **疲劳积累极快**（倍率拉满 `FatigueCasualtyMultiplierCap`）；
            //   · 中间线性。只算**比例**，绝对值不参与（小国 3:1 与大国 3:1 同权）。
            // 动机：原实现"只看时间"（满 100 要 12.5 年）⇒ 打生打死看不见 ⇒ 死指标。
            float casualtyMult = WarFatigueMath.Multiplier(state);
            state.WarFatigue = Clamp(state.WarFatigue + 0.022f * rateScale * casualtyMult, 0f, 100f);
            if (level >= MobilizationLevel.Expedition)
                state.WarFatigue = Clamp(state.WarFatigue + 0.011f * rateScale, 0f, 100f);
            if (level == MobilizationLevel.GreatExpedition)
                state.WarFatigue = Clamp(state.WarFatigue + 0.022f * rateScale, 0f, 100f);

            // 财政透支：远征及以上且交战持续累积
            if (level >= MobilizationLevel.Expedition)
                state.FiscalOverdraft = Clamp(state.FiscalOverdraft + 0.005f * rateScale, 0f, 100f);

            // 民众厌战：战争越久越快（以决议成立日为战争起点近似）；
            // 国家精神低落时民众更熬不住——同一个 SpiritDisloyaltyFactor 在此作用于厌战
            int warDuration = res?.StartDay > 0 ? System.Math.Max(0, RoundtableEngine.CurrentDay - res.StartDay) : 0;
            state.PublicWeariness = Clamp(state.PublicWeariness
                + 0.001f * warDuration / 30f * rateScale * SpiritDisloyaltyFactor(state), 0f, 100f);
        }

        /// <summary>开局/读档时清空国民度的交战计数缓存，避免上一战局残留导致误判"新开战"。</summary>
        public static void ResetFatigueCache() => WarCountCache.Clear();

        /// <summary>
        /// **战局重建：清空全部内存缓存**（**P1-4 · 2026-10-01 交叉审核补**）。
        ///
        /// 原先只清 `WarCountCache`；而 `EnemySettlementCache`（键＝敌国 StringId，值＝**上一战局的 Settlement 引用**）
        /// **全仓没有任何清理点** ⇒ ① 同进程**第二局**首次私人行为必命中**陈旧对象**；
        /// ② 同局内该列表只建一次、敌国据点易主后**不更新** ⇒ "伏击/烧村"可能落在**我们自己的城**上。
        /// </summary>
        public static void ResetCaches()
        {
            ResetFatigueCache();
            EnemySettlementCache.Clear();
        }

        /// <summary>**据点易主 ⇒ 敌国聚落缓存失效**（同上）：缓存值会因易主而过期，事件驱动即时清掉（下帧重建）。</summary>
        public static void InvalidateEnemySettlementCache() => EnemySettlementCache.Clear();

        /// <summary>
        /// 国家精神健康度：三角指数（本我/自我/超我）的加权和，按移动平均平滑过渡，变化显著时广播 OnNationalSpiritChanged。
        /// </summary>
        /// <summary>
        /// 国家精神的**离差放大系数**（2026-09-10）：以 50 为中性把"健康 / 不健康"拉开。
        ///
        /// 用户反馈"国家精神实际游玩很中庸"——三角指数常年落在 60~70 的窄带，
        /// 加权后精神稳在 65 上下，**永远高于 LowSpiritThreshold(50)**，
        /// 于是"精神低落 → 叛国阈值下浮 / 封臣不忠累积放大"这一整套**从未真正启动过**。
        /// 放大离差后同样的指数会打出鲜明高低：65 → 80（昂扬），40 → 20（倾颓）。
        /// </summary>
        private const float SpiritSpreadFactor = 2f;

        /// <summary>
        /// 国家精神的目标值：三角指数按 0.3 / 0.3 / 0.4 加权后，以 50 为中性放大离差，再夹回 [0,100]。
        /// 抽出来是为了让 <see cref="EnsureNationalSpiritInitialized"/> 能复用同一口径（单一数据源）。
        /// </summary>
        private static float ComputeSpiritTarget(KingdomState state)
        {
            // 政体（2026-09-11）：**不同政体看重的维度不同**，故精神公式的三项权重随政体浮动。
            // 专制更看"自我"（实力即话语权）、共和更看"超我"（道统与共识）、
            // 联邦更看"本我"（领主之间的人情关系），寡头同样吃"自我"（钱与兵）。
            // 修正后重新归一化，保证三项之和仍为 1（否则精神量级会随政体漂移，无法横向比较）。
            var gov = RoundtableEngine.GetGovernment(DraftGenerator.FindKingdom(state?.KingdomId));
            float wId = 0.30f + gov.IdBonus;
            float wEgo = 0.30f + gov.EgoBonus;
            float wSuper = 0.40f + gov.SuperBonus;
            float wSum = wId + wEgo + wSuper;
            if (wSum <= 0f) { wId = 0.30f; wEgo = 0.30f; wSuper = 0.40f; wSum = 1f; }
            wId /= wSum; wEgo /= wSum; wSuper /= wSum;

            float raw = state.IdIndex * wId
                      + state.EgoIndex * wEgo
                      + state.SuperEgoIndex * wSuper;

            // 以 50 为中性放大离差：让健康与倾颓都能真正拉开差距
            float target = 50f + (raw - 50f) * SpiritSpreadFactor;
            if (target < 0f) return 0f;
            if (target > 100f) return 100f;
            return target;
        }

        /// <summary>
        /// 确保国家精神已初始化（2026-09-11）。
        ///
        /// 起因：`NationalSpirit` **不持久化**（`RoundtableSaveState` 未含该字段，理由见那里的注释），
        /// 于是**每次读档后它都是 0**，直到当日 `DailyUpdate` 才被算出真值。
        /// 而读档后的第一场圆桌会议恰恰发生在这之前，后果有二：
        ///   ① 诊断行显示"精神 0"，把"读档首帧"误读成"国家精神崩溃"（实测日志里反复出现）；
        ///   ② `ResolutionCost.DivergenceMultiplier` 在精神 0 时把"逆势加价"放大到 **2 倍**
        ///      （amplify = 1+(1−0)），使该场会议的提案代价凭空虚高。
        /// 故在**会议召开时**（三角指数已算好）立刻补一次初始化——不引入任何持久化改动，
        /// 也避免重蹈"给已注册存档类型加字段"的覆辙。
        /// </summary>
        public static void EnsureNationalSpiritInitialized(KingdomState state)
        {
            if (state == null || state.NationalSpiritInitialized) return;
            state.NationalSpirit = ComputeSpiritTarget(state);
            state.NationalSpiritInitialized = true;
        }

        private static void UpdateNationalSpirit(Kingdom kingdom, KingdomState state)
        {
            float target = ComputeSpiritTarget(state);

            // 平滑由 0.90/0.10 改 0.85/0.15：反应更快，精神才跟得上局势变化。
            // **仅"首次就位"不做平滑**（新战局 / 旧存档无此数据）：否则从 0 起步要二十余天才爬到
            // 应有水平，而这期间"精神低落"的全部后果（叛国阈值下浮、不忠放大、厌战加速）都在生效。
            // 此后（含读档恢复的值）一律按 0.85/0.15 平滑——**这条平滑正是精神"有记忆"的来源**，
            // 也是它必须持久化的理由（见 KingdomState.NationalSpiritInitialized）。
            float old = state.NationalSpirit;
            float next = state.NationalSpiritInitialized ? old * 0.85f + target * 0.15f : target;
            state.NationalSpirit = next;
            state.NationalSpiritInitialized = true;

            if (System.Math.Abs(next - old) > 0.25f)
            {
                RoundtableEvents.RaiseNationalSpiritChanged(kingdom, old, next);
            }
        }

        private static float Clamp(float v, float lo, float hi)
            => v < lo ? lo : (v > hi ? hi : v);
    }
}
