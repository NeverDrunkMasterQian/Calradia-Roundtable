using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;      // ChangeRelationAction：撕毁盟约时降族长关系
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Party;        // MobileParty / AiBehavior：君主训示要落到部队上
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **RoundtableEngine · 家族政治组 —— 派系与私盟**（`TryFormPacts` / `UpdateFactions` / 私盟查询与限额；
    /// **2026-10-02 纯搬移** · 评价报告 §五 第 3 件「顶千行类」）。
    ///
    /// 搬移原则：**逻辑与注释一字不改、公共 API 与调用点零改动**；本类早已是 `partial`。
    /// 归组依据：作者原文件的 `#region` 分界（见段内标记）。
    /// </summary>
    public static partial class RoundtableEngine
    {
        /// <summary>
        /// 和平期**主动缔结私盟**（2026-09-11 政体更新，用户点名"私盟功能没落地，和联邦一起做"）。
        ///
        /// 此前私盟**只**由 `StateManager.TriggerPrivateAction` 在"冲动值越线"时随机产生：
        /// 玩家既感知不到、也攒不起来（且不持久化，读档即清零）——这正是"没落地"的实情。
        /// 现在补上主动路径：**关系够好的两家在和平期会自行结盟**；
        /// **联邦政体下门槛更低**（城邦联邦靠人脉集结票数，盟友/同派加成也最高，见 GovernmentProfile）。
        ///
        /// 交战期不结新盟——国家在打仗，政治重心不在此。
        /// 玩家家族被卷入时会收到一行通知，让玩家**感知到**人脉在生长。
        /// </summary>
        public static void TryFormPacts(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            // **2026-12-18 用户口径**：战争时期太长了，几乎没有完全和平的窗口期 ⇒ 战时也允许拉帮结派（结新盟）。
            // 原 `if (StrategicCulture.IsKingdomAtWar(kingdom)) return;` 已移除。
            state.Pacts ??= new List<ClanPactRecord>();
            int skippedByCap = 0;   // 本日因"任一方盟约已满"而跳过的组数（循环后一次性留痕，避免 n² 行刷屏）
            int skippedByKind = 0;  // 本日因"三轨皆满"而跳过的组数（2026-10-05；同类排他纳入 AI 选轨后新增）
            // **2026-10-06 性能批 A1**：背盟污点两处原先**逐对打印**（n² 循环内）⇒ 改计数，收口进本日小结
            //   （治的是 2026-10-03 同一类噪音：单条内容恒定却按对数刷行）。
            int skippedByTaint = 0;  // 本日因"污点门槛抬高"而跳过的组数
            int refusedByHonor = 0;  // 本日因"名节之士拒签背信者"而跳过的组数

            var gov = GetGovernment(kingdom);
            int threshold = gov.Type == GovernmentType.Federation
                ? ProactivePactRelation - 15
                : ProactivePactRelation;

            var clans = kingdom.Clans.Where(c => c?.Leader != null).ToList();
            for (int i = 0; i < clans.Count; i++)
            {
                for (int j = i + 1; j < clans.Count; j++)
                {
                    var a = clans[i];
                    var b = clans[j];
                    if (a == b || HasPact(state, a, b)) continue;

                    // **私盟排他**（**2026-09-26 用户裁决**）：任一方**已达 MaxPactsPerClan 家**就跳过这一对。
                    // 旧实现没有这条 ⇒ 关系够好的家族会一路结下去，出现"**一家同时和好几家有私盟**"的怪相
                    // （用户原话："也太怪了"）。判据与玩家路径、AI 私人行为**共用同一方法**（单一数据源）。
                    if (!CanClanFormNewPact(state, a) || !CanClanFormNewPact(state, b))
                    {
                        skippedByCap++;
                        continue;
                    }

                    int rel = a.GetRelationWithClan(b);
                    if (rel < threshold) continue;
                    // ══ **背盟污点门槛（2026-10-02 第 5 批 · 案二 §六；三处同源之一：AI 候选闸门）** ══
                    // 任一方背盟污点在身 ⇒ 关系门槛 **+15**（没污点的那一侧要更多关系才肯与背信者共盟）；
                    // 若另一方**荣誉主导**（名节之士）且对方有污点 ⇒ **直接拒签**。
                    // 与玩家侧（`PlayerPactBlockReason`，界面禁批 ＋ 执行前拦截）用同一批纯函数 ⇒ 三处口径不漂移。
                    if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled == true)
                    {
                        int taintA = TaintOf(state, a);
                        int taintB = TaintOf(state, b);
                        if (taintA > 0 || taintB > 0)
                        {
                            int needRel = threshold + Math.Max(
                                PactTaint.ThresholdBonusFor(taintA), PactTaint.ThresholdBonusFor(taintB));
                            if (rel < needRel)
                            {
                                skippedByTaint++;   // **2026-10-06 性能批 A1**：逐对打印 ⇒ 改计数（收口进本日小结）
                                continue;
                            }

                            var pa = GetClanTraitProfile(a);
                            var pb = GetClanTraitProfile(b);
                            bool honorRefuse =
                                (taintB > 0 && PactTaint.IsHonorDominant(pa.Valor, pa.Calculating, pa.Honor, pa.Mercy, pa.Generosity))
                                || (taintA > 0 && PactTaint.IsHonorDominant(pb.Valor, pb.Calculating, pb.Honor, pb.Mercy, pb.Generosity));
                            if (honorRefuse)
                            {
                                refusedByHonor++;   // 同上：改计数
                                continue;
                            }
                        }
                    }

                    // ★ **否决权（2026-10-04 · 批次四）**：私盟是**两家的约定** —— 涉及玩家家族时**先问玩家**
                    //   （自绘确认页：同意／婉拒，各写明后果）；婉拒走**与 AI 同一条路径**（同表同留痕）。
                    //   玩家不应答 ⇒ 本日不结；冷却期内不再追问（防每日刷屏）。
                    // **AI 选轨**（2026-10-05；同日改为"处境 → 性格"两级筛）：缔结前先定"结的是哪一类私盟"
                    //   （需求定首选、性格定意愿），并把判据原文（`kindWhy`）带进询问与落账。
                    int kind = PickPactKind(kingdom, state, a, b, out string kindWhy);
                    if (kind < 0) { skippedByKind++; continue; }   // 三轨皆满/脾性不合 ⇒ 本对不结

                    if (a == Clan.PlayerClan || b == Clan.PlayerClan)
                    {
                        var askFrom = a == Clan.PlayerClan ? b : a;
                        int askKind = kind;
                        UI.ConsentAsk.AskPact(kingdom, state, askFrom, Clan.PlayerClan, askKind, kindWhy,
                                              () => ApplyPlayerPact(kingdom, state, a, b, rel, askKind, kindWhy));
                        continue;
                    }

                    FormPactRow(kingdom, state, a, b, rel, kind, kindWhy);
                }
            }

            // **私盟排他**（2026-09-26）：本日因"任一方满员"而未结的**组数**——一次性留痕（红线 4：读数可验）。
            if (skippedByCap > 0)
                RoundtableDiagnostics.Log(
                    $"[私盟] {kingdom.Name}：{skippedByCap} 组家族因**盟约已达上限**"
                    + $"本日未结盟（基准每 {MaxPactsPerClan} 份／同类 {MaxPactsPerKind} 份；**联邦 3 份／同类 2 份、皇室 4 份**）");
            if (skippedByKind > 0)
                RoundtableDiagnostics.Log(
                    $"[私盟] {kingdom.Name}：{skippedByKind} 组家族因**无共同可结之轨**本日未结盟"
                    + "（三轨皆满员，或处境所需之轨**两家脾性谈不拢** —— 判据见 `PickPactKind`；"
                    + "按类型排他：基准 1 份/轨，联邦 2 份/轨，与玩家侧同一判据）");
            // **2026-10-06 性能批 A1**：污点两类的本日小结（原先逐对打印 ⇒ n² 行；现在一天一行、内容不减）。
            if (skippedByTaint > 0 || refusedByHonor > 0)
                RoundtableDiagnostics.Log(
                    $"[背盟] {kingdom.Name}：本日因污点门槛跳过 {skippedByTaint} 组、"
                    + $"名节之士拒签 {refusedByHonor} 组（门槛 +{PactTaint.ThresholdBonus}；"
                    + "判据：任一方有污点 ⇒ 关系门槛抬高，另一侧荣誉主导则直接拒签 —— 案二 §六）");
        }

        /// <summary>
        /// 私盟落表 ＋ 留痕 ＋ 播报（**唯一落点**：AI-AI 即时结 与 "玩家应允"回调**共用** ⇒ 数值不会两套）。
        /// </summary>
        private static void FormPactRow(Kingdom kingdom, KingdomState state, Clan a, Clan b, int rel, int kind, string why)
        {
            // **同类余量 · 终态复核**（2026-10-05）：等玩家答复期间局面会变（别家先签走了同类额度）⇒ 落表前再核一次，
            // 与 `CanSignPact`／`PickPactKind` 同一判据（按类型排他：基准 1 份/轨、联邦 2 份/轨）。
            if (!PactKindHasRoom(state, a, kind) || !PactKindHasRoom(state, b, kind))
            {
                RoundtableDiagnostics.Log(
                    $"[私盟] {a.Name}×{b.Name}：**{PactKindName(kind)} 同类已达上限** ⇒ 本次不落表（按类型排他）");
                return;
            }

            state.Pacts.Add(new ClanPactRecord
            {
                ClanAId = a.StringId,
                ClanBId = b.StringId,
                StartDay = CurrentDay,
                DurationDays = ProactivePactDurationDays,
                Kind = kind,      // **必写**（2026-10-05）：原先不写 ⇒ 一律吃默认值＝军事，"三类私盟"对 AI 形同不存在
            });
            RoundtableDiagnostics.Log(
                $"[私盟] {a.Name} 与 {b.Name} 缔结**{PactKindName(kind)}**（关系 {rel}｜{PactKindEffectLine(kingdom, kind)}"
                + (string.IsNullOrEmpty(why) ? "" : $"｜{why}") + "）");

            if (a == Clan.PlayerClan || b == Clan.PlayerClan)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_player",
                    a == Clan.PlayerClan ? b.Name : a.Name));
            }
            else if (kingdom == Clan.PlayerClan?.Kingdom)
            {
                // 2026-09-13（用户反馈"NPC 拉了私盟也看不出来"）：朝中结盟不该只有日志知道。
                // 盟约到期后可再结，故同一对家族约每 90 天再提示一次——这个频率是可接受的，
                // 换来的是玩家对本国人脉变化的持续感知（否则只能靠翻详细日志）。
                RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_realm", a.Name, b.Name));
            }
        }

        /// <summary>
        /// 玩家**应允**之后落账：先复核"现在还结得成吗"（等答复期间局面会变），再走**同一落点**。
        /// </summary>
        private static void ApplyPlayerPact(Kingdom kingdom, KingdomState state, Clan a, Clan b, int rel, int kind, string why)
        {
            if (a == null || b == null || state == null) return;
            if (HasPact(state, a, b) || !CanClanFormNewPact(state, a) || !CanClanFormNewPact(state, b))
            {
                RoundtableDiagnostics.LogError(
                    $"[否决·私盟] 你应允了，但局面已变（已有盟约／盟约已满）⇒ 本次不落账：{a.Name} × {b.Name}");
                return;
            }
            FormPactRow(kingdom, state, a, b, rel, kind, why);
        }

        /// <summary>
        /// **AI 选轨**（**2026-10-05**；同日按用户口径**改为"处境 → 性格"两级筛**）——
        /// 用户原话："**结党营私都是和平时期干的活**"（`TryFormPacts` 本就只在和平期跑 ⇒ 旧版
        /// "本国在战 ⇒ 军事"是**不可达分支**，已删）；"**先筛选是不是有这个需求，再根据性格去筛选
        /// 容易和己方结所需盟约的家族**"。
        ///
        /// **① 处境定需求**（先筛"有没有这个需求"）：两家**实力都低于全国均值**（望族分）⇒ **军事**（弱势求庇护）；
        ///   否则**同派系**或两家**都在全国前三** ⇒ **政治**（议会求势）；其余 ⇒ **经济**（图实惠：角逐让位与繁荣）。
        /// **② 性格定意愿**（再筛"这家愿不愿意结"）：候选轨须**两家都谈得拢**（`ConsentEngine.PactKindWilling`，
        ///   与 `Ask` 的 fit 同一份点积口径）；首选谈不拢**或该轨已满**（基准 1 份/轨、联邦 2 份/轨）⇒ 按需求次序
        ///   退到下一轨；**三轨都不成 ⇒ 返回 -1**（本对不结）。
        /// <paramref name="why"/> 回传判据原文（进求盟页与落表留痕，读数可验）。
        ///
        /// ⚠️ **未做的判据（登记）**：用户选项里的"**旁边有强邻** ⇒ 求庇护"**暂未实现** —— 本仓没有现成、廉价的
        /// "邻接威胁"读数（需地理邻接＋外邦实力两张表组合）；先以"两家实力都低于全国均值"代表"弱势求庇护"这一动机。
        /// </summary>
        public static int PickPactKind(Kingdom kingdom, KingdomState state, Clan a, Clan b, out string why)
        {
            why = null;
            try
            {
                // ── ① 处境（B）：先看"有没有这个需求" ⇒ 定首选轨 ──
                var clans = kingdom?.Clans?.Where(c => c?.Leader != null).ToList();
                float avg = (clans == null || clans.Count == 0) ? 0f : clans.Average(ClanRankEngine.PowerScore);
                bool bothWeak = avg > 0f
                    && ClanRankEngine.PowerScore(a) < avg && ClanRankEngine.PowerScore(b) < avg;

                var fa = FactionOf(state, a);
                bool sameFaction = fa != null && fa == FactionOf(state, b);
                bool bothTop3 = ClanRankEngine.RankOf(kingdom, a) <= ClanRankEngine.Seats
                             && ClanRankEngine.RankOf(kingdom, b) <= ClanRankEngine.Seats;

                string need;
                int[] order;
                if (bothWeak)
                {
                    need = "两家实力都低于全国均值 ⇒ 弱势求庇护";
                    order = NeedOrderWeak;
                }
                else if (sameFaction || bothTop3)
                {
                    need = sameFaction ? "同派系 ⇒ 议会求势" : "两家都在前三 ⇒ 议会求势";
                    order = NeedOrderPolitical;
                }
                else
                {
                    need = "寻常人家 ⇒ 图实惠（角逐让位与繁荣）";
                    order = NeedOrderDefault;
                }

                // ── ② 性格（A）：两家都"谈得拢"才算数（画像点积 ≥ 中性；与 `Ask` 同源）──
                var pa = GetClanTraitProfile(a);
                var pb = GetClanTraitProfile(b);
                bool anyRoom = false;
                foreach (int k in order)
                {
                    // **2026-10-09 用户口径**：**雇佣兵不得签"经济"盟约**（军事与政治可谈）——
                    // 经济盟约给的是"角逐让位与繁荣"，那是**入国贵族**的家底事，雇佣兵不该分这一杯。
                    if (k == PactKinds.Economic
                        && (RoundtableEngine.IsMercenaryClan(a) || RoundtableEngine.IsMercenaryClan(b))) continue;

                    if (!PactKindHasRoom(state, a, k) || !PactKindHasRoom(state, b, k)) continue;
                    anyRoom = true;
                    if (!ConsentEngine.PactKindWilling(pa, k) || !ConsentEngine.PactKindWilling(pb, k)) continue;
                    why = $"需求：{need}｜性格：两家都谈得拢（{PactKindName(k)}）";
                    return k;
                }

                why = anyRoom
                    ? $"需求：{need} ⇒ 但候选轨两家脾性谈不拢 ⇒ 本对不结"
                    : $"需求：{need} ⇒ 但三轨皆满员 ⇒ 本对不结";
                return -1;
            }
            catch
            {
                why = "判定异常 ⇒ 按军事处理（落表前仍有同类终态复核）";
                return PactKinds.Military;
            }
        }

        // ══════════════════════════════════════════════════════════════════
        //  **候选顺序的唯一来源**（**2026-10-06 重构批 1b-2**）
        //
        //  原状＝三张写死的表（`NeedOrderWeak/Political/Default`）＋ 三个赋值点；但实证它们其实是
        //  **同一份基准次序 ＋ 一个不同的"首选轨"**（逐项可推）：
        //    · 弱势求庇护（首选军事）＝ Mil + {Eco, Pol} ✓ 与旧 `NeedOrderWeak` 逐项相同
        //    · 议会求势（首选政治）＝ Pol + {Eco, Mil} ✓ 与旧 `NeedOrderPolitical` 逐项相同
        //    · 图实惠（首选经济）  ＝ Eco + {Pol, Mil} ✓ 与旧 `NeedOrderDefault` 逐项相同
        //  ⇒ 现只留**一份基准次序**，首选轨由"需求"决定、其余按基准补位（`PreferFirst`）。
        //     加一条轨道只需登记进基准表**一处**（原先要改三处；漏改不报错，只会静默少一条候选轨）。
        // ⚠️ **声明顺序即静态字段初始化顺序**：`PactKindBaseOrder` 必须留在这三个 `NeedOrder*` **之上**，
        //    否则 `PreferFirst` 读到 null ⇒ 类型初始化异常（MOD 直接加载失败，且报错指向别处，极难查）。
        //    同理 `PactKindTable` 必须在 `MetaOf` 之前（见下方效果表）。
        // ══════════════════════════════════════════════════════════════════

        /// <summary>基准次序（"图实惠"那一档的原样；也是另两档的补位次序）。</summary>
        private static readonly int[] PactKindBaseOrder = { PactKinds.Economic, PactKinds.Political, PactKinds.Military };

        /// <summary>「首选轨在前，其余按基准次序补位」；静态只读，避免 n² 循环里反复分配数组。</summary>
        private static int[] PreferFirst(int firstKind)
        {
            var list = new List<int>(PactKindBaseOrder.Length) { firstKind };
            foreach (int k in PactKindBaseOrder)
                if (k != firstKind) list.Add(k);
            return list.ToArray();
        }

        // 三个需求场景（**名字沿用历史调用点**，括号内＝旧表名与"首选轨"）：
        private static readonly int[] NeedOrderWeak = PreferFirst(PactKinds.Military);        // 弱势求庇护（旧 NeedOrderWeak：军事优先）
        private static readonly int[] NeedOrderPolitical = PreferFirst(PactKinds.Political);   // 议会求势（旧 NeedOrderPolitical：政治优先）
        private static readonly int[] NeedOrderDefault = PreferFirst(PactKinds.Economic);      // 寻常人家（旧 NeedOrderDefault：经济优先）

        /// <summary>
        /// **该家在某轨还有余量吗**（按类型排他的正向判据；**三处创建点共用** ——
        /// AI 主动选轨／落表复核／玩家界面与执行前拦截，2026-10-05 补）。
        /// </summary>
        public static bool PactKindHasRoom(KingdomState state, Clan clan, int kind)
            => clan != null && PactKindCountOf(state, clan, kind) < PactKindCapOf(clan);

        // ══════════════════════════════════════════════════════════════════
        //  **私盟三轨的元数据单一来源**（**2026-10-06 重构批 1b-2**）
        //
        //  原状：一条轨道的信息散在**两处 switch** —— 显示名（`PactKindName` 的三元表达式）与
        //  效果文案（`PactKindEffectLine` 的三元链）；顺序表另有一份（见上）。加一轨要改三处。
        //  ⇒ 现"**一轨一行**"：`PactKindTable` 同时持有"显示名键"与"效果文案生成器"，
        //     `PactKindName` / `PactKindEffectLine` **保留原签名**（调用点零改动）改为查表。
        // ⚠️ **只增不改号**：`Kind` 值即存档契约（`ClanPactRecord.Kind` 已落盘）。
        // ⚠️ 数值仍一律读**政体档案**（联邦增强在此生效，其余档为 0/基准 ⇒ 文案自动跟着变），
        //    故效果文案做成 `Func<GovernmentProfile, string>` 且**不缓存** —— 政体可变（改制／读档后不同）。
        // ══════════════════════════════════════════════════════════════════

        /// <summary>一条轨道（私盟类型）的全部元数据：显示名键 ＋ 效果文案生成器。</summary>
        private sealed class PactKindMeta
        {
            public int Kind;
            public string NameKey;
            public Func<GovernmentProfile, string> EffectLine;
        }

        private static readonly PactKindMeta[] PactKindTable =
        {
            new PactKindMeta
            {
                Kind = PactKinds.Military,
                NameKey = "pact_kind_military",
                EffectLine = gov => Localizer.Pick(
                    $"军事：拉军团时影响力 ×{gov.PactArmyCostFactor:0.##}（联邦为 0＝免费）"
                    + (gov.PactMilitarySizeBonus > 0f ? $"、双方部队规模 +{gov.PactMilitarySizeBonus:P0}/份" : ""),
                    $"Military: army influence x{gov.PactArmyCostFactor:0.##}"),
            },
            new PactKindMeta
            {
                Kind = PactKinds.Economic,
                NameKey = "pact_kind_economic",
                EffectLine = gov => Localizer.Pick(
                    "经济：角逐桌上倾向让位"
                    + (gov.PactProsperityPerDay > 0f ? $"、双方封地繁荣 +{gov.PactProsperityPerDay:F0}/日/份" : ""),
                    "Economic: yields in auctions"),
            },
            new PactKindMeta
            {
                Kind = PactKinds.Political,
                NameKey = "pact_kind_political",
                EffectLine = gov => Localizer.Pick(
                    "政治：议会上互相背书、提高提案支持度"
                    + (gov.PactLoyaltyPerDay > 0f ? $"、封地忠诚 +{gov.PactLoyaltyPerDay:F1}/日/份（签约即 +{gov.PactLoyaltySigningBonus:F0}）" : ""),
                    "Political: mutual backing in council"),
            },
        };

        /// <summary>
        /// 按 `Kind` 查轨道元数据；**未知值 ⇒ 落"政治"**（与原三元链的 `else` 分支**逐字一致**，勿改成"军事"：
        /// 老档脏值与"尚未登记的新轨"都走这里，改口径会让界面显示与实际效果错位）。
        /// </summary>
        private static PactKindMeta MetaOf(int kind)
        {
            var hit = Array.Find(PactKindTable, m => m.Kind == kind);
            if (hit != null) return hit;
            return Array.Find(PactKindTable, m => m.Kind == PactKinds.Political) ?? PactKindTable[0];
        }

        /// <summary>
        /// **该轨给什么**（**单一数据源**：界面（求盟确认页／私盟现状页）与日志共用这一份，
        /// 数值一律读**政体档案**（联邦的增强就在这里生效，其余档为 0/基准 ⇒ 文案自动跟着变）。
        /// </summary>
        public static string PactKindEffectLine(Kingdom kingdom, int kind)
            => MetaOf(kind).EffectLine(RoundtableEngine.GetGovernment(kingdom));

        /// <summary>
        /// 每日检视派系：关系紧密的家族抱团成派；成员散尽的派系自动消散。
        ///
        /// 派系让政治从"一个个家族"升级为"一个个集团"——
        /// 投票与分封角逐都因此带上集团博弈的味道（见 DraftGenerator / FiefAuctionEngine）。
        /// </summary>
        public static void UpdateFactions(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state == null) return;
            state.Factions ??= new List<ClanFaction>();

            // **治抖动 ①：判定频率降为 3 日一次**（**2026-09-27**）。
            // 实证（全量日志）：加入 4408 / 退出 4052（净增仅 356）⇒ 成员**天天进出**，派系连"是谁的派"都不固定。
            // 每日判定 + "擦线关系" ⇒ 一个人今天够、明天不够，于是日日翻面；改 3 日一次后，单次波动不足以引发进出。
            // ⚠️ 用绝对天数取模 ⇒ **不新增存档字段**、读档后行为可复现（同 §4.11 限速那条口径）。
            if (CurrentDay % FactionUpdateIntervalDays != 0) return;

            // 成员不足 2 人的派系名存实亡：先清掉，避免空壳派系永久占位
            state.Factions.RemoveAll(f => f == null || f.MemberClanIds == null || f.MemberClanIds.Count < 2);

            // 派系瓦解：领袖失势或成员与领袖关系恶化 → 成员退出；退出后不足 2 人 → 解散。
            // 让"结派"有始有终，而不是一旦结成便永久占位（政治集团本就聚散无常）。
            foreach (var faction in state.Factions.ToList())
            {
                var leader = Clan.All.FirstOrDefault(c => c.StringId == faction.LeaderClanId);
                if (leader == null)
                {
                    // 领袖已亡/覆灭：刷新领袖，无人可领则解散
                    string oldLeaderId = faction.LeaderClanId;
                    string oldLeaderName = ClanNameOf(oldLeaderId);
                    RefreshFactionLeader(faction);
                    leader = Clan.All.FirstOrDefault(c => c.StringId == faction.LeaderClanId);
                    if (leader == null)
                    {
                        state.Factions.Remove(faction);
                        RoundtableDiagnostics.Log($"[派系] 以 {oldLeaderName} 为首的派系因领袖覆灭而解散");
                        // 显示侧（**2026-09-27**）：**解散必须播报**——此前只写日志，
                        // 玩家在游戏里完全看不到"朝中少了一派"（"派系存在感差"的显示侧原因之一）。
                        if (kingdom == Clan.PlayerClan?.Kingdom)
                            RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_dissolve",
                                oldLeaderName, Localizer.Get("faction_gone_leader")));
                        continue;
                    }
                    // **首领更替**同样要播报（此前只有"有人加入并当选"时才顺带说一句）
                    if (faction.LeaderClanId != oldLeaderId)
                    {
                        RoundtableDiagnostics.Log(
                            $"[派系] 以 {oldLeaderName} 为首的派系改由 {leader.Name} 领头（原首领已亡）");
                        if (kingdom == Clan.PlayerClan?.Kingdom)
                            RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_new_leader",
                                oldLeaderName, leader.Name));
                    }
                }

                // 成员退出：**与领袖反目**（关系）或**与派系立场背离**（立场，开关开时）
                foreach (var id in faction.MemberClanIds.ToList())
                {
                    if (id == faction.LeaderClanId) continue;
                    var m = Clan.All.FirstOrDefault(c => c.StringId == id);
                    if (m == null)
                    {
                        faction.MemberClanIds.Remove(id);
                        continue;
                    }

                    bool relationBreak = m.GetRelationWithClan(leader) < FactionBreakRelationFor(kingdom);
                    // **立场背离**（拍板 3）：进需距离 ≤1、出需 ≥ `FactionStanceExitDistance`(4) ⇒ 中间区**不动**（滞回，治抖动）
                    int stanceDist = StanceDistanceToFaction(faction, m);
                    bool stanceBreak = stanceDist >= FactionStanceExitDistance;

                    // ★ **退派抗议**（**2026-10-04 · 变更案《国策与派系异议》#10②** · 用户口径"三条全上"）：
                    // 离心带（2~3）**不再只有"忍着"** —— 成员可**当面抗议**：退出 ＋ 对领袖关系 −5 ＋ 留痕播报。
                    // 与"自动退派"分开：自动退派在 ≥4 或反目时发生（无额外关系代价）；抗议是**主动表态**（更早、有代价）。
                    // AI 裁决：`GetClanTraitProfile` 的**荣誉/仁慈主导 ⇒ 更愿当面抗议**（体面与原则），算计主导 ⇒ 忍着（留着名分）。
                    if (!relationBreak && !stanceBreak
                        && stanceDist >= FactionStanceDisagree
                        && CurrentDay - faction.LastProtestDay >= FactionDissentCooldownDays
                        && ProtestWanted(m))
                    {
                        faction.MemberClanIds.Remove(id);
                        faction.LastProtestDay = CurrentDay;
                        if (leader?.Leader != null && m.Leader != null)
                        {
                            try
                            {
                                TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                                    m.Leader, leader.Leader, -FactionProtestRelationPenalty);
                            }
                            catch (System.Exception ex)
                            {
                                RoundtableDiagnostics.LogError($"[派系·异议] 关系变更失败：{ex.GetType().Name}");
                            }
                        }
                        RoundtableDiagnostics.LogError(
                            $"[派系·异议] {m.Name} **退派抗议**：与本派主张距离 {stanceDist} ≥ {FactionStanceDisagree}"
                            + $"｜与领袖 {leader?.Name} 关系 −{FactionProtestRelationPenalty}（当面表态，非默默走人）");
                        if (kingdom == Clan.PlayerClan?.Kingdom)
                            RoundtableDiagnostics.Notify(Localizer.Pick(
                                $"[派系异议] {m.Name} 退派抗议：不认同本派主张（距离 {stanceDist}）｜与领袖关系 −{FactionProtestRelationPenalty}",
                                $"[Faction dissent] {m.Name} protests and leaves (stance gap {stanceDist}); relation -{FactionProtestRelationPenalty}"));
                        continue;
                    }

                    if (!relationBreak && !stanceBreak) continue;

                    faction.MemberClanIds.Remove(id);

                    // 红线 4 ＋ 显示侧（2026-09-27）：**退出必须写明理由并播报**——
                    // 此前只有"详细日志"级的一行，玩家在游戏里根本看不到派系在变（"存在感差"的显示侧原因之一）。
                    // ⚠️ 2026-09-27：把**真正算出的距离**打进日志（红线 4）——只写"立场不合"四个字，事后无法核对。
                    string why = Localizer.Get(stanceBreak ? "faction_leave_stance" : "faction_leave_relation");
                    RoundtableDiagnostics.Log(
                        $"[派系] {m.Name} 退出以 {leader.Name} 为首的派系"
                        + $"（{(stanceBreak ? $"立场不合，距离 {stanceDist} ≥ {FactionStanceExitDistance}" : "关系恶化")}）");
                    if (kingdom == Clan.PlayerClan?.Kingdom)
                        RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_leave",
                            m.Name, leader.Name, why));
                }

                if (faction.MemberClanIds.Count < 2)
                {
                    string goneLeader = ClanNameOf(faction.LeaderClanId);
                    state.Factions.Remove(faction);
                    RoundtableDiagnostics.Log(
                        $"[派系] 以 {goneLeader} 为首的派系因内部分裂而解散");
                    // 显示侧（**2026-09-27**）：解散播报（此前只写日志）
                    if (kingdom == Clan.PlayerClan?.Kingdom)
                        RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_dissolve",
                            goneLeader, Localizer.Get("faction_gone_split")));
                }
            }

            foreach (var clan in kingdom.Clans)
            {
                if (clan?.Leader == null || clan == kingdom.RulingClan) continue;   // 君主不结派
                if (HasFaction(state, clan)) continue;

                // 其一：加入一个已有派系（派内须有人与自己关系够好、派系未满，且自己与该派领袖未反目）
                // ⚠ 必须补上"与领袖的关系"这一条：上面的退出规则看的是"与领袖"的关系，
                // 若加入只挑"与任一成员"的关系，就会出现"与领袖反目(<FactionBreakRelation)却与其他成员
                // 交好(>=FactionRelation)"的家族——当天退出、当天又被同一个派系吸回去，日日空转刷屏
                // （2026-09-13 修复；日志里同族对同一领袖反复"退出→加入"数百次即此）。
                var faction = state.Factions.FirstOrDefault(f =>
                {
                    if (f.MemberClanIds.Count >= MaxFactionSize) return false;
                    var fLeader = Clan.All.FirstOrDefault(c => c.StringId == f.LeaderClanId);
                    if (fLeader == null) return false;

                    // **治抖动 ②：入口与出口同一把尺**（**2026-09-27**）。
                    // ⚠️ 旧口径是"**与任一成员** ≥ `FactionRelation`(40)" —— 由"与成员 A 的关系"进来、
                    //    却由"与**领袖**的关系"（< 15）被清出去 ⇒ 一进一出立刻发生，这就是抖动的根因。
                    //    现改为"**只看与领袖的关系** ≥ `FactionJoinRelation`(25)"，与退出线 15 之间留出**滞回带**。
                    if (clan.GetRelationWithClan(fLeader) < FactionJoinRelationFor(kingdom)) return false;

                    // **立场优先**（拍板 3，开关默认关）：立场距离 ≤1 才进（进 ≤1 / 出 ≥ `FactionStanceExitDistance`(4) ⇒ 滞回）。
                    if (StanceDistanceToFaction(f, clan) > 1) return false;
                    return true;
                });

                // ★ **否决权（2026-10-04 · 批次四）**：把**玩家家族**拉进派系 ＝ 改变玩家处境 ⇒ 先问玩家。
                if (faction != null && clan == Clan.PlayerClan)
                {
                    var fLeaderAsk = Clan.All.FirstOrDefault(c => c.StringId == faction.LeaderClanId);
                    UI.ConsentAsk.AskFactionJoin(kingdom, state, fLeaderAsk, clan,
                                                 () => ApplyPlayerJoin(kingdom, state, faction, clan));
                    continue;
                }

                if (faction != null)
                {
                    JoinFactionNow(kingdom, state, faction, clan);
                    continue;
                }

                // 其二：与另一个同样无派的家族结为新派
                // ⚠️ **2026-09-27 修复"派级抖动"**：本条必须与入派**同一把尺**（`FactionPairRelation` 25），
                //    且开关开时**立场必须同心（距离 = 0）** —— 否则"**按关系建、按立场清**"，建一个被清一个
                //    （实机：新建 52/h ≈ 解散 51/h）。理由与依据见 `FactionPairRelation` 注释与设计 §六。
                var partner = kingdom.Clans.FirstOrDefault(c =>
                    c?.Leader != null && c != clan && c != kingdom.RulingClan
                    && !HasFaction(state, c)
                    && clan.GetRelationWithClan(c) >= FactionPairRelation
                    && StanceDistance(ClanStanceOf(clan), ClanStanceOf(c)) == 0);

                if (partner == null) continue;

                // ★ **否决权（批次四）**：**与玩家家族合立新派** 同样改变玩家处境 ⇒ 先问玩家。
                if (clan == Clan.PlayerClan || partner == Clan.PlayerClan)
                {
                    var aiSide = clan == Clan.PlayerClan ? partner : clan;
                    UI.ConsentAsk.AskFactionForm(kingdom, state, aiSide, Clan.PlayerClan,
                                                 () => FormFactionPair(kingdom, state, clan, partner));
                    continue;
                }

                FormFactionPair(kingdom, state, clan, partner);
            }

            // **立场刷新**（**2026-09-27 派系立场体系**）：成员变动之后重算各派三轴立场。
            // ⚠️ 开关关着时该函数**第一行就返回**（不推导、不写日志）⇒ 关态零新增。
            RefreshFactionStances(kingdom, state);

            // ★ **立场趋同的两派 ⇒ 合并**（**2026-11-01 用户口径**）：
            //   旧实现只有"入派 / 立派 / 退派 / 解散"，**没有"两派合并"** ⇒ 撒余特与季希诺夫
            //   先同派、后因立场距离 2 退派抗议、再各自漂移回同一立场，却永久并存（用户实测截图）。
            //   判据：立场距离 0 ＋ 领袖关系 ≥ `FactionJoinRelation`(25) ＋ 合并后 ≤ `MaxFactionSize`(4)
            //        ＋ 两派各自不在 90 天合并冷却内；**玩家所在派系不自动合并**（改变玩家处境需先问）。
            int mergedFactions = MergeFactions(kingdom, state);
            if (mergedFactions > 0)
                RefreshFactionStances(kingdom, state);   // 吸收成员后重算立场/凝聚力（并留最终读数）

            // ★ **异议过半 ⇒ 定位被迫回退**（**2026-10-04 · 变更案《国策与派系异议》#10③** · 用户口径"三条全上"）：
            // 非领袖成员中"离心"（距离 ≥ `FactionStanceDisagree`）者**过半** ⇒ 领袖的主张在派内已无多数支持 ⇒
            //   ① 三标签**回退到上一次定位快照**（`ReAlignFaction` 每次调整前写入 `PrevStance*`）；
            //   ② **纪律下限清零**（托底解除 ⇒ 凝聚力按实际从属度回落 —— 这就是领袖"受罚"的具体形态）；
            //   ③ 30 天内不再触发（`LastReAlignDay` 兼作冷却锚点，防"回退 → 领袖立刻改回 → 再回退"的死循环）。
            // 口径：**不额外扣领袖影响力**（见变更案 §三 备注）。
            foreach (var f in state.Factions.ToList())
            {
                if (f?.MemberClanIds == null) continue;

                var dissent = DissentMembers(f, out int nonLeaderCount);
                if (nonLeaderCount <= 0 || dissent.Count == 0) continue;
                if (dissent.Count * 2 <= nonLeaderCount) continue;                          // 未过半
                if (CurrentDay - f.LastReAlignDay < FactionDissentCooldownDays) continue;    // 冷却中

                f.StancePol = f.PrevStancePol;
                f.StanceMil = f.PrevStanceMil;
                f.StanceEco = f.PrevStanceEco;
                f.DisciplineFloor = 0;
                f.LastReAlignDay = CurrentDay;

                var leadF = Clan.All.FirstOrDefault(c => c != null && c.StringId == f.LeaderClanId);
                RoundtableDiagnostics.LogError(
                    $"[派系·异议] 以 {leadF?.Name} 为首的派系**异议过半**（{dissent.Count}/{nonLeaderCount} 家，离心线 {FactionStanceDisagree}）"
                    + $"⇒ 定位被迫回退到 政治{f.StancePol}/军事{f.StanceMil}/经济{f.StanceEco}｜纪律下限清零（离心压不住）");
                if (kingdom == Clan.PlayerClan?.Kingdom)
                    RoundtableDiagnostics.Notify(Localizer.Pick(
                        $"[派系异议] {leadF?.Name} 的派系异议过半（{dissent.Count}/{nonLeaderCount}）⇒ 定位被迫回退、纪律失效",
                        $"[Faction dissent] {leadF?.Name}: majority dissent - stance rolled back, discipline void"));
            }

            // ★ **异议罢免领袖**（**2026-10-04** · 用户口径"人头过半即可罢免；被罢免者 90 天后可再当选"）：
            //   与上面的"定位回退"是**两件事** —— 回退管**主张**（改三标签）、罢免管**人**（换领袖）；
            //   同一批异议可能只触发其中一件，也可能同日都触发（门槛都基于 `DissentMembers` 同一把尺）。
            foreach (var f in state.Factions.ToList())
                TryRecallFactionLeader(kingdom, state, f);
        }

        /// <summary>
        /// **异议罢免领袖**（**2026-10-04** · 用户口径："**人头过半**即可罢免；被罢免者 **90 天**后可再当选"）。
        ///
        /// 判据：离心成员（`DissentMembers`：非领袖、与本派主张距离 ≥ `FactionStanceDisagree`）占**非领袖成员**的比例
        /// **超过** `FactionRecallThresholdRatio`（0.5 × 政体乘子：联邦 0.8／共和 1.0／寡头 1.2／专制 1.5）。
        /// 频率：同派 **90 天**至多一次；被罢免者 **90 天内不参与重选**。
        /// </summary>
        private static void TryRecallFactionLeader(Kingdom kingdom, KingdomState state, ClanFaction f)
        {
            if (f?.MemberClanIds == null) return;
            if (CurrentDay - f.LastRecallDay < FactionRecallCooldownDays) return;

            var dissent = DissentMembers(f, out int nonLeaderCount);
            if (nonLeaderCount <= 0 || dissent.Count == 0) return;
            if (dissent.Count <= nonLeaderCount * FactionRecallThresholdRatio(state)) return;   // 未过门槛

            ExecuteRecall(kingdom, state, f, dissent.Count, nonLeaderCount);
        }

        /// <summary>
        /// 罢免**落账**（**唯一落点**：AI 自动检视 与 玩家"发起罢免"共用 ⇒ 换人规则、后果与留痕不会两套）。
        /// 新领袖＝影响力最高且**不在重选冷却**者；被罢免者对新领袖关系 −`FactionRecallRelationPenalty`。
        /// </summary>
        private static bool ExecuteRecall(Kingdom kingdom, KingdomState state, ClanFaction f, int dissentCount, int nonLeaderCount)
        {
            if (f?.MemberClanIds == null || f.MemberClanIds.Count < 2) return false;

            var oldLeader = Clan.All.FirstOrDefault(c => c != null && c.StringId == f.LeaderClanId);
            Clan best = null;
            foreach (var id in f.MemberClanIds)
            {
                if (id == f.LeaderClanId) continue;                        // 被罢免者本轮不参与
                var m = Clan.All.FirstOrDefault(c => c != null && c.StringId == id);
                if (m?.Leader == null) continue;
                // **2026-10-09 用户口径**：**雇佣兵不可当派系领袖**（可被吸纳，但不掌印）⇒ 不入改选候选。
                if (RoundtableEngine.IsMercenaryClan(m)) continue;
                if (best == null || m.Influence > best.Influence) best = m;
            }
            if (best == null) return false;                                // 只剩领袖一人 ⇒ 无从换人（该派本就会解散）

            f.DeposedLeaderClanId = f.LeaderClanId;
            f.DeposedDay = CurrentDay;
            f.LastRecallDay = CurrentDay;
            f.LeaderClanId = best.StringId;

            if (oldLeader?.Leader != null && best.Leader != null)
            {
                try
                {
                    TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(
                        oldLeader.Leader, best.Leader, -FactionRecallRelationPenalty);
                }
                catch (System.Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[派系·罢免] 关系变更失败：{ex.GetType().Name}");
                }
            }

            RoundtableDiagnostics.LogError(
                $"[派系·罢免] 以 {oldLeader?.Name} 为首的派系**罢免领袖**"
                + $"（离心 {dissentCount}/{nonLeaderCount} 家 ＞ 门槛 {FactionRecallThresholdRatio(state):P0}）"
                + $"⇒ 新领袖 {best.Name}｜被罢免者 {FactionRecallReElectionCooldownDays} 天内不参与重选｜同派 {FactionRecallCooldownDays} 天冷却");
            if (kingdom == Clan.PlayerClan?.Kingdom)
                RoundtableDiagnostics.Notify(Localizer.Pick(
                    $"[派系罢免] {oldLeader?.Name} 被本派罢免 ⇒ 新领袖 {best.Name}（离心 {dissentCount}/{nonLeaderCount}）",
                    $"[Faction recall] {oldLeader?.Name} was recalled; {best.Name} leads now ({dissentCount}/{nonLeaderCount})"));
            return true;
        }

        /// <summary>
        /// 退派抗议的 **AI 裁决**（性格函数，与 `ConsentEngine` 同源画像 `GetClanTraitProfile`）：
        /// **荣誉或仁慈主导** ⇒ 愿意**当面抗议**（体面与原则）；算计主导 ⇒ 忍着（留着名分，等别人先动）；
        /// 并列/无主导 ⇒ 不抗议（求稳，避免天天有人退派把派系拆散）。
        /// </summary>
        private static bool ProtestWanted(Clan m)
        {
            var p = GetClanTraitProfile(m);
            bool honor = p.Honor > p.Valor && p.Honor > p.Calculating && p.Honor > p.Mercy && p.Honor > p.Generosity;
            bool mercy = p.Mercy > p.Valor && p.Mercy > p.Calculating && p.Mercy > p.Honor && p.Mercy > p.Generosity;
            return honor || mercy;
        }

        /// <summary>
        /// **入派**落账（**唯一落点**：AI-AI 即时加入 与 "玩家应允"回调**共用**）。
        /// </summary>
        private static void JoinFactionNow(Kingdom kingdom, KingdomState state, ClanFaction faction, Clan clan)
        {
            // 先记下旧首领：RefreshFactionLeader 会把影响力最高者选为首领，
            // 若加入者本人当选，旧写法就会打出「X 加入以 X 为首的派系」这种自指怪话。
            string leaderBefore = ClanNameOf(faction.LeaderClanId);
            // 红线 4（**2026-09-27 补**）：**入派也要写理由**（设计 §九："进/出/立/散都写明理由"）。
            // ⚠️ 必须在 `Add` **之前**算：加入者若影响力最高会被选为新首领，那时再算就成了"与自己比关系"（恒 0）。
            var leaderBeforeClan = Clan.All.FirstOrDefault(c => c.StringId == faction.LeaderClanId);
            int joinRel = leaderBeforeClan != null ? clan.GetRelationWithClan(leaderBeforeClan) : 0;
            faction.MemberClanIds.Add(clan.StringId);
            RefreshFactionLeader(faction);
            bool becameLeader = faction.LeaderClanId == clan.StringId;
            // 2026-09-29 转正：入派理由**一律**带上立场距离（原"关态只写关系"的分支已删）
            string joinWhy = $"（与首领关系 {joinRel} ≥ {FactionJoinRelationFor(kingdom)}"
                             + $"｜立场距离 {StanceDistanceToFaction(faction, clan)} ≤ 1）";
            RoundtableDiagnostics.Log(becameLeader
                ? $"[派系] {clan.Name} 加入以 {leaderBefore} 为首的派系，并凭影响力成为新首领{joinWhy}"
                : $"[派系] {clan.Name} 加入以 {leaderBefore} 为首的派系{joinWhy}");
            if (kingdom == Clan.PlayerClan?.Kingdom)
                RoundtableDiagnostics.Notify(Localizer.Get(becameLeader
                    ? "notify_faction_join_new_leader"
                    : "notify_faction_join", clan.Name, leaderBefore));
        }

        /// <summary>玩家**应允入伙**之后落账：先复核（派系还在？你家还没入派？），再走**同一落点**。</summary>
        private static void ApplyPlayerJoin(Kingdom kingdom, KingdomState state, ClanFaction faction, Clan clan)
        {
            if (faction == null || clan == null || state == null) return;
            if (state.Factions == null || !state.Factions.Contains(faction) || HasFaction(state, clan))
            {
                RoundtableDiagnostics.LogError(
                    $"[否决·结派] 你应允了，但局面已变（派系已散／你家已入派）⇒ 本次不落账：{clan.Name}");
                return;
            }
            JoinFactionNow(kingdom, state, faction, clan);
        }

        /// <summary>
        /// **合立新派**落账（**唯一落点**：AI-AI 即时立 与 "玩家应允"回调共用 ⇒ 领袖判定与留痕不会两套）。
        /// 领袖＝两家影响力更高者（实力即话语权）。
        /// </summary>
        private static void FormFactionPair(Kingdom kingdom, KingdomState state, Clan clan, Clan partner)
        {
            if (clan == null || partner == null || state == null) return;
            if (HasFaction(state, clan) || HasFaction(state, partner))
            {
                RoundtableDiagnostics.LogError(
                    $"[否决·结派] 合立核查未过（一方已入派）⇒ 不落账：{clan.Name} × {partner.Name}");
                return;
            }

            // **2026-10-09 用户口径**：**雇佣兵不可当派系领袖** —— 其一为雇佣兵则另一方领头；
            // **两者皆雇佣兵 ⇒ 不许结派**（谁都不该掌印 ⇒ 本对不结，留痕说明）。
            if (RoundtableEngine.IsMercenaryClan(clan) && RoundtableEngine.IsMercenaryClan(partner))
            {
                RoundtableDiagnostics.LogError(
                    $"[否决·结派] 双方均为雇佣兵 ⇒ 不落账（雇佣兵可被吸纳，但不得立派掌印）：{clan.Name} × {partner.Name}");
                return;
            }
            var leader = RoundtableEngine.IsMercenaryClan(clan) ? partner
                       : RoundtableEngine.IsMercenaryClan(partner) ? clan
                       : (clan.Influence >= partner.Influence ? clan : partner);
            var other = leader == clan ? partner : clan;
            state.Factions.Add(new ClanFaction
            {
                LeaderClanId = leader.StringId,
                MemberClanIds = new List<string> { leader.StringId, other.StringId },
                StartDay = CurrentDay,
            });
            // 红线 4（**2026-09-27 补**）：**立派也要写理由**（设计 §九"进/出/立/散都写明理由"）。
            int pairRel = leader.GetRelationWithClan(other);
            RoundtableDiagnostics.Log(
                $"[派系] {leader.Name} 与 {other.Name} 结为新派系"
                + $"（关系 {pairRel} ≥ {FactionPairRelation}｜立场距离 0，同心）");
            if (kingdom == Clan.PlayerClan?.Kingdom)
                RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_realm_new",
                    leader.Name, other.Name));
        }

        /// <summary>
        /// **两派合并**（**2026-11-01 用户口径**）：立场距离 0、领袖关系 ≥25、合并后 ≤ `MaxFactionSize`(4)
        /// 且两派都不在 90 天合并冷却内 ⇒ 小派并入大派；同规模按领袖影响力定接收方，合并后按影响力重选领袖。
        ///
        /// **为什么需要**：旧实现只有入派 / 立派 / 退派 / 解散，**没有"两派合并"** ⇒
        /// 撒余特与季希诺夫先同派 → 因立场距离 2 退派抗议 → 各自漂移回 `集权·中庸·中庸` → 两派永久并立
        /// （用户截图实证）。缺的不是判据，而是最后这条收口。
        ///
        /// **玩家所在派系不自动合并**：合并会改变玩家的派系归属与领袖，必须先问玩家；
        /// 本批只收拾 AI 之间的碎片化，玩家派系保持原样。
        /// </summary>
        private static int MergeFactions(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.Factions == null || state.Factions.Count < 2) return 0;

            var playerFaction = FactionOf(state, Clan.PlayerClan);
            int merged = 0;
            bool again = true;

            while (again)
            {
                again = false;
                var list = state.Factions
                    .Where(f => f?.MemberClanIds != null && f.MemberClanIds.Count > 0)
                    .ToList();

                for (int i = 0; i < list.Count && !again; i++)
                {
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        var a = list[i];
                        var b = list[j];
                        if (a == null || b == null) continue;
                        if (a == playerFaction || b == playerFaction) continue;   // 不代玩家合并
                        if (a.MemberClanIds.Count + b.MemberClanIds.Count > MaxFactionSize) continue;
                        if (CurrentDay - a.LastMergeDay < FactionMergeCooldownDays) continue;
                        if (CurrentDay - b.LastMergeDay < FactionMergeCooldownDays) continue;
                        if (StanceDistance(FactionStanceOf(a), FactionStanceOf(b)) != 0) continue;

                        var la = Clan.All.FirstOrDefault(c => c?.StringId == a.LeaderClanId);
                        var lb = Clan.All.FirstOrDefault(c => c?.StringId == b.LeaderClanId);
                        if (la?.Leader == null || lb?.Leader == null || la == lb) continue;
                        if (RoundtableEngine.IsMercenaryClan(la) || RoundtableEngine.IsMercenaryClan(lb)) continue;

                        int relation = la.GetRelationWithClan(lb);
                        if (relation < FactionJoinRelation) continue;

                        // 小派并入大派；同规模看领袖影响力（接收方保留自己的派系记录，少搬一次状态）。
                        ClanFaction host, absorbed;
                        if (a.MemberClanIds.Count > b.MemberClanIds.Count) { host = a; absorbed = b; }
                        else if (b.MemberClanIds.Count > a.MemberClanIds.Count) { host = b; absorbed = a; }
                        else if (la.Influence >= lb.Influence) { host = a; absorbed = b; }
                        else { host = b; absorbed = a; }

                        int aCount = a.MemberClanIds.Count;
                        int bCount = b.MemberClanIds.Count;
                        string aLeader = la.Name?.ToString() ?? "?";
                        string bLeader = lb.Name?.ToString() ?? "?";
                        string hostLeaderBefore = host == a ? aLeader : bLeader;

                        foreach (var id in absorbed.MemberClanIds)
                            if (!string.IsNullOrEmpty(id) && !host.MemberClanIds.Contains(id))
                                host.MemberClanIds.Add(id);

                        state.Factions.Remove(absorbed);
                        host.LastMergeDay = CurrentDay;
                        RefreshFactionLeader(host);

                        var newLeader = Clan.All.FirstOrDefault(c => c?.StringId == host.LeaderClanId);
                        RoundtableDiagnostics.LogError(
                            $"[派系·合并] {kingdom.Name}：{aLeader} 派（{aCount} 家）与 {bLeader} 派（{bCount} 家）"
                            + $"立场距离 0、领袖关系 {relation} ≥ {FactionJoinRelation}"
                            + $" ⇒ 由 {hostLeaderBefore} 派接收，合为 {host.MemberClanIds.Count} 家"
                            + $"（新领袖 {newLeader?.Name?.ToString() ?? "?"}；同派 {FactionMergeCooldownDays} 天内不再合并）");

                        merged++;
                        again = true;
                        break;
                    }
                }
            }

            return merged;
        }

        /// <summary>派系领袖取派内影响力最高者——实力即话语权。</summary>
        private static void RefreshFactionLeader(ClanFaction faction)
        {
            if (faction?.MemberClanIds == null) return;
            string bestId = faction.LeaderClanId;
            float best = -1f;
            foreach (var id in faction.MemberClanIds)
            {
                var c = Clan.All.FirstOrDefault(x => x.StringId == id);
                if (c == null || c.Influence <= best) continue;
                // **2026-10-09 用户口径**：雇佣兵不可当派系领袖 ⇒ 重选（成员变动/吸纳后重排）不计入候选。
                if (RoundtableEngine.IsMercenaryClan(c)) continue;
                // ★ **被罢免者重选冷却**（**2026-10-04 · 异议罢免领袖**）：冷却期内**不参与重选** ——
                //   否则"影响力最高者当选"这条规则会让刚被罢免的领袖在下次成员变动时**原样复辟**
                //   （用户口径：**90 天后**才可再当选）。到期后本判据自然放行，无需清理字段。
                if (IsUnderRecallCooldown(faction, c)) continue;
                best = c.Influence;
                bestId = c.StringId;
            }
            faction.LeaderClanId = bestId;
        }

        private static string ClanNameOf(string clanId)
        {
            var c = Clan.All.FirstOrDefault(x => x.StringId == clanId);
            return c != null ? c.Name.ToString() : Localizer.Get("clan_name_unknown");
        }

        // ══ **私盟计数的每日缓存**（**2026-10-06 全量审核 · 性能批 B1**）══════════════════
        // `HasPact` / `PactCountOf` / `PactKindCountOf` 在 `TryFormPacts` 的 **n² 循环**里被反复调用
        // （每对至少 3 次；过门槛的对经 `PickPactKind` 再加最多 6 次），每次都是 **O(P) 全表扫**；
        // 联邦档下 `PartySizeLimitPatch` 还会在 UI 循环里按队伍读它。这里把"一次遍历算全表"的结果缓存起来。
        // **失效判据**：① **日切**（`CurrentDay` 变）② **`state.Pacts.Count` 变**
        // （本项目所有落账／撕约／旧君清零／读档归一都走 add/remove ⇒ Count 必变）
        // ③ 显式 `InvalidatePactCaches()`（换局/读档）。
        // ⚠️ 已知边界（登记）：若将来出现"**不改变条数的原地改写**"（如只改某条的 `Kind`），缓存不会失效 ——
        //    真出现那种路径时，请在改写处调用 `InvalidatePactCaches()`。
        private sealed class PactCountCache
        {
            public int Day = int.MinValue;              // 计算时的当日
            public int Count = -1;                      // 计算时的 pacts.Count
            public readonly Dictionary<string, int> Total = new Dictionary<string, int>();    // clanId → 有效份数
            public readonly Dictionary<string, int> ByKind = new Dictionary<string, int>();   // clanId#kind → 份数
            public readonly HashSet<string> Pairs = new HashSet<string>();                    // "idA|idB"（字典序）→ 有盟
            public readonly HashSet<string> PairKinds = new HashSet<string>();                // "idA|idB#kind" → 该对**该轨**有盟
        }

        private static readonly Dictionary<string, PactCountCache> _pactCountCaches = new Dictionary<string, PactCountCache>();

        /// <summary>取/建该国私盟计数缓存；任一失效判据不成立 ⇒ 重建（见上方注释）。</summary>
        private static PactCountCache PactCache(KingdomState state)
        {
            if (state?.Pacts == null && state == null) return null;
            string key = string.IsNullOrEmpty(state.KingdomId) ? "?" : state.KingdomId;
            int today = CurrentDay;
            int count = state.Pacts?.Count ?? 0;

            if (_pactCountCaches.TryGetValue(key, out var cached)
                && cached.Day == today && cached.Count == count) return cached;

            var c = new PactCountCache { Day = today, Count = count };
            if (state.Pacts != null)
            {
                foreach (var p in state.Pacts)
                {
                    // 只算**有效期内**的（判据与 `HasPact`／`ActivePacts` 同源）
                    if (!PactIsActive(p, today)) continue;
                    Bump(c.Total, p.ClanAId);
                    Bump(c.Total, p.ClanBId);
                    Bump(c.ByKind, p.ClanAId + "#" + p.Kind);
                    Bump(c.ByKind, p.ClanBId + "#" + p.Kind);
                    c.Pairs.Add(PairKey(p.ClanAId, p.ClanBId));
                    c.PairKinds.Add(PairKey(p.ClanAId, p.ClanBId) + "#" + p.Kind);
                }
            }
            _pactCountCaches[key] = c;
            return c;
        }

        private static void Bump(Dictionary<string, int> d, string k)
        {
            if (string.IsNullOrEmpty(k)) return;
            d.TryGetValue(k, out int v);
            d[k] = v + 1;
        }

        private static string PairKey(string a, string b)
            => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

        /// <summary>换局/读档时清空计数缓存（避免旧局数据带进本局）。</summary>
        public static void InvalidatePactCaches() => _pactCountCaches.Clear();

        /// <summary>两族之间是否有**仍在有效期内**的私盟（走每日缓存，判据不变）。</summary>
        public static bool HasPact(KingdomState state, Clan a, Clan b)
        {
            if (state?.Pacts == null || a == null || b == null || a == b) return false;
            var c = PactCache(state);
            return c != null && c.Pairs.Contains(PairKey(a.StringId, b.StringId));
        }
        /// <summary>**按类查询**（三类私盟）；kind 取 `PactKinds`。</summary>

        public static bool HasPactOfKind(KingdomState state, Clan a, Clan b, int kind)
        {
            if (state?.Pacts == null || a == null || b == null || a == b) return false;
            // **2026-10-06 性能批 B1**：改走每日缓存（本方法在联邦档会被 `ArmyPactCostPatch` 按 UI 循环读）
            var c = PactCache(state);
            return c != null && c.PairKinds.Contains(PairKey(a.StringId, b.StringId) + "#" + kind);
        }



        /// <summary>该家**唯一那份**私盟（每家限 1 份；无则 null）。</summary>

        public static ClanPactRecord PactOfClan(KingdomState state, Clan clan)

        {

            if (state?.Pacts == null || clan == null) return null;

            int today = CurrentDay;

            return state.Pacts.FirstOrDefault(p => PactIsActive(p, today)

                && (p.ClanAId == clan.StringId || p.ClanBId == clan.StringId));

        }



        /// <summary>解除冷却（天）：以最近一次**背信**起算（复用污点表 ⇒ 零新存储）。</summary>

        public const int PactBreakCooldownDays = 90;



        /// <summary>解除的关系代价（本版拍 −25，登记可改）。</summary>

        public const int PactBreakRelationPenalty = 25;



        /// <summary>UI 选定的待签类别（三类私盟）；默认军事。</summary>

        public static int PendingPactKind = PactKinds.Military;



        /// <summary>双方"背信冷却解除日"的**较晚者**。</summary>

        public static int PactBreakReadyDay(KingdomState state, Clan a, Clan b)

        {

            if (state?.PactBetrayals == null) return 0;

            int latest = 0;

            foreach (var r in state.PactBetrayals)

                if (r != null && (r.ClanId == a?.StringId || r.ClanId == b?.StringId) && r.Day > latest) latest = r.Day;

            return latest <= 0 ? 0 : latest + PactBreakCooldownDays;

        }



        /// <summary>**能否缔结**（唯一校验入口；UI 灰行直接用它）：开关／同族／任一方已满 1 份／同对已有／背信未冷。</summary>

        /// <summary>该家**在有效期内的私盟份数**（口径：每家最多 `MaxPactsPerClan` 份；同一对家族之间只有一份）。</summary>
        public static int PactCountOfClan(KingdomState state, Clan clan)
        {
            if (state?.Pacts == null || clan == null) return 0;
            int today = CurrentDay;
            return state.Pacts.Count(p => PactIsActive(p, today)
                && (p.ClanAId == clan.StringId || p.ClanBId == clan.StringId));
        }

        public static bool CanSignPact(KingdomState state, Clan a, Clan b, int kind, out string reason)

        {

            reason = null;

            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true) { reason = Localizer.Get("pact_reason_disabled"); return false; }

            if (state == null || a == null || b == null || a == b) { reason = Localizer.Get("pact_reason_badpair"); return false; }

            int today = CurrentDay;

            if (HasPact(state, a, b)) { reason = Localizer.Get("pact_reason_exists"); return false; }

            if (PactCountOfClan(state, a) >= PactCapOf(a)) { reason = Localizer.Get("pact_reason_full", a.Name.ToString()); return false; }

            if (PactCountOfClan(state, b) >= PactCapOf(b)) { reason = Localizer.Get("pact_reason_full", b.Name.ToString()); return false; }

            // **按类型排他**（**2026-10-04 政体大修 · 批二**）：基准 1 份/类型；**联邦 2 份/类型**
            // —— 用户口径："有一份军事私盟不能再签订一份军事私盟"（联邦："可以签订两份相同类型的私盟"）。
            if (PactKindCountOf(state, a, kind) >= PactKindCapOf(a)) { reason = Localizer.Get("pact_reason_same_kind", a.Name.ToString(), PactKindName(kind)); return false; }

            if (PactKindCountOf(state, b, kind) >= PactKindCapOf(b)) { reason = Localizer.Get("pact_reason_same_kind", b.Name.ToString(), PactKindName(kind)); return false; }

            int ready = PactBreakReadyDay(state, a, b);

            if (ready > today) { reason = Localizer.Get("pact_reason_cool", ready - today); return false; }

            return true;

        }



        /// <summary>
        /// 类别名（本地化）。**2026-10-06 批 1b-2**：改为读 `PactKindTable` 的 `NameKey`
        /// ⇒ 显示名与效果文案**在同一行登记**（原先各写一份 switch，加一轨要改两处）。
        /// </summary>
        public static string PactKindName(int kind) => Localizer.Get(MetaOf(kind).NameKey);



        /// <summary>缔结（唯一入口）：过校验 ⇒ 落表 + 留痕。</summary>

        public static bool SignPact(Kingdom kingdom, KingdomState state, Clan a, Clan b, int kind)

        {

            if (!CanSignPact(state, a, b, kind, out var why)) { RoundtableDiagnostics.Log($"[私盟] 缔结被拒：{a?.Name} × {b?.Name}｜{why}"); return false; }

            state.Pacts.Add(new ClanPactRecord { ClanAId = a.StringId, ClanBId = b.StringId, StartDay = CurrentDay, DurationDays = 60, Kind = kind });

            // **政体大修 · 批二**：留痕文案与**实际口径**对齐（旧文案写"每家限 1 份"，而实际上限是 2 ⇒ 文案/行为漂移，
            // 本批一并修掉；同类排他也在这一行里写明）。
            RoundtableDiagnostics.LogError(
                $"[私盟] {PactKindName(kind)}：{a.Name} × {b.Name}"
                + $"（总上限 {PactCapOf(a)} 份／同类上限 {PactKindCapOf(a)} 份，随政体；与同一家之间只有一份）");

            // **政体大修 · 批二（联邦）**：**政治盟签约即时忠诚**（一次性；用户："忠诚度增强……+2 就够了"）。
            float signBonus = RoundtableEngine.GetGovernment(kingdom).PactLoyaltySigningBonus;
            if (signBonus > 0f) ApplySigningLoyalty(kingdom, a, b, signBonus);

            return true;

        }



        /// <summary>
        /// **签约即时忠诚**（**2026-10-04 政体大修 · 批二（联邦）**）：政治盟缔结当天，双方**每块封地**忠诚
        /// 一次性 +值（夹在原生 0~100 内）。用户口径："经济上给一个据点忠诚度增强，也不用太多，+2 就够了"。
        /// ⚠️ 只写 **Town.Loyalty**（`Fief.Loyalty` 是只读转发，见 `StateManager.ApplyFiefStance` 的同款注释）。
        /// </summary>
        private static void ApplySigningLoyalty(Kingdom kingdom, Clan a, Clan b, float amount)
        {
            if (kingdom?.Fiefs == null) return;
            int n = 0;
            foreach (var town in kingdom.Fiefs)
            {
                if (town == null) continue;
                if (town.OwnerClan != a && town.OwnerClan != b) continue;
                float v = town.Loyalty + amount;
                if (v > 100f) v = 100f;
                if (v < 0f) v = 0f;
                town.Loyalty = v;
                n++;
            }
            RoundtableDiagnostics.Log(
                $"[私盟·政治] {a?.Name} × {b?.Name}：**签约即时忠诚 +{amount:F1}**（{n} 块封地，一次性）");
        }

        /// <summary>解除（唯一入口）：解表 + 关系 −25 + 污点记档（冷却由污点日推导）＋AI 侧对称惩罚沿用污点口径。</summary>

        public static bool BreakPact(Kingdom kingdom, KingdomState state, Clan a, Clan b, string reason)

        {

            if (state?.Pacts == null || a == null || b == null) return false;

            int removed = state.Pacts.RemoveAll(p => p != null

                && ((p.ClanAId == a.StringId && p.ClanBId == b.StringId) || (p.ClanAId == b.StringId && p.ClanBId == a.StringId)));

            if (removed <= 0) return false;

            FavorLedger.RecordBetrayal(state.PactBetrayals, a.StringId, CurrentDay);

            FavorLedger.RecordBetrayal(state.PactBetrayals, b.StringId, CurrentDay);

            if (a.Leader != null && b.Leader != null) TaleWorlds.CampaignSystem.Actions.ChangeRelationAction.ApplyRelationChangeBetweenHeroes(a.Leader, b.Leader, -PactBreakRelationPenalty, true);

            RoundtableDiagnostics.LogError($"[私盟·解除] {a.Name} × {b.Name}｜关系 -{PactBreakRelationPenalty}｜污点记档（{PactBreakCooldownDays} 天冷却）｜{reason}");

            return true;

        }



        /// <summary>老档迁移：每家**只留最早一份**私盟并视为**军事协定**，其余自动解除且**不留污点**。</summary>

        /// <summary>老档迁移（2026-10-03 修订口径）：**同一对只留一份**、**每家最多 2 份**，保留的按**军事协定**计，多余自动解除且**不留污点**。</summary>
        public static void NormalizePacts(KingdomState state)
        {
            if (state?.Pacts == null || state.Pacts.Count == 0) return;
            var kept = new System.Collections.Generic.List<ClanPactRecord>();
            int dropped = 0;
            foreach (var pc in state.Pacts.OrderBy(x => x.StartDay))
            {
                if (pc == null) continue;
                bool samePair = kept.Any(k => k != null && ((k.ClanAId == pc.ClanAId && k.ClanBId == pc.ClanBId) || (k.ClanAId == pc.ClanBId && k.ClanBId == pc.ClanAId)));
                if (samePair) { dropped++; continue; }
                if (CountInList(kept, pc.ClanAId) >= MaxPactsPerClan || CountInList(kept, pc.ClanBId) >= MaxPactsPerClan) { dropped++; continue; }
                pc.Kind = PactKinds.Military;   // 迁移口径：旧盟约一律＝军事协定
                kept.Add(pc);
            }
            if (dropped > 0)
            {
                state.Pacts = kept;
                RoundtableDiagnostics.LogError($"[私盟·迁移] 按新口径（每家 ≤{MaxPactsPerClan} 份、同一对唯一）自动解除 {dropped} 份旧盟约（迁移期不留污点）");
            }
        }

        private static int CountInList(System.Collections.Generic.List<ClanPactRecord> list, string clanId)
            => list.Count(k => k != null && (k.ClanAId == clanId || k.ClanBId == clanId));

        /// <summary>
        /// **盟约是否仍在有效期内**（**2026-10-06 字段闭合批**：这条表达式此前**在 5 处各写一遍** ——
        /// 缓存装载（`PactCache`）、`HasPact`、`PactKindCountOf`、`ActivePacts`、`TryBreakPacts` 的"到期自然消散"跳过；
        /// 写法虽一致，但物理重复：任何一处漏改都会让"**界面看到的**"与"**AI 判据**"漂移）。
        /// 口径（唯一处）：`DurationDays &gt; 0` 且 `today - StartDay &lt; DurationDays` ⇒ **有效**。
        /// </summary>
        public static bool PactIsActive(ClanPactRecord pact, int today)
            => pact != null && pact.DurationDays > 0 && today - pact.StartDay < pact.DurationDays;

        /// <summary>本国**仍在有效期内**的私盟（界面展示用；过期条目一律不列，免得玩家看着一堆已失效的旧盟）。</summary>
        public static List<ClanPactRecord> ActivePacts(KingdomState state)
        {
            if (state?.Pacts == null) return new List<ClanPactRecord>();
            int today = CurrentDay;
            return state.Pacts.Where(p => PactIsActive(p, today)).ToList();
        }

        /// <summary>某条盟约的剩余天数（已过期返回 0）。</summary>
        public static int PactRemainingDays(ClanPactRecord pact)
        {
            if (pact == null || pact.DurationDays <= 0) return 0;
            int left = pact.DurationDays - (CurrentDay - pact.StartDay);
            return left > 0 ? left : 0;
        }

        // ══════════════════════════════════════════════════════════════════
        //  **私盟排他**（**2026-09-26 用户裁决**）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **一家能同时持有的私盟份数上限**。
        ///
        /// 用户原话：「私盟排他化，要不然**一个家族同时和很多个家族有私盟也太怪了**，要排他，
        /// 或者**最多脚踩两只船**」。用户给的是一个**区间**（严格排他 ↔ 最多两只船）
        /// ⇒ 取**上界 2**（两种读法都在用户接受的范围内）。改 `1` 即严格排他 —— **判据只在本处**，
        /// 三处创建点全部经由 <see cref="CanClanFormNewPact"/>，不存在"改了一处漏一处"。
        ///
        /// ⚠️ **只拦"新结"、不清算旧账**：老档里已经超额的家族（旧版本可无限结）**不会被强行撕约**，
        ///    它们只是**不能再结新的**，等旧盟到期自然回落到 ≤ 上限。
        ///    理由：读档即改数据是最容易被当成"存档坏了"的一类改动（同本项目既有的"自愈不动真人"口径）。
        /// </summary>
        public const int MaxPactsPerClan = 2;   // 2026-10-03 用户口径（修订）：**每家最多 2 份**（可分别与两家签），**同一对家族之间只有一份**

        /// <summary>
        /// **同一类型（轨）的私盟上限 · 基准值**（**2026-10-04 政体大修 · 批二**）：
        /// **1 ＝ 按类型排他** —— 用户口径："私盟是排他的，既有一份军事私盟不能再签订一份军事私盟"。
        /// **联邦档**用 `GovernmentProfile.MaxPactsPerKind = 2`（同类可签两份）。
        ///
        /// ⚠️ **登记**：这条基准规则**此前代码里不存在**（只有"每家 ≤2 份"与"同一对唯一"）——
        /// 本批按用户口径**补齐基线**（有意的基线修正，非回归）。
        /// </summary>
        public const int MaxPactsPerKind = 1;

        /// <summary>
        /// **私盟总上限**（读政体档案；**皇室**用 `MaxPactsPerRulingClan`）：
        /// 其余档 2；**联邦 3、皇室 4**（"皇室是最大的私盟头子"）。`clan.Kingdom` 取不到 ⇒ 回落常量。
        /// </summary>
        public static int PactCapOf(Clan clan)
        {
            var kingdom = clan?.Kingdom;
            if (kingdom == null) return MaxPactsPerClan;
            var gov = RoundtableEngine.GetGovernment(kingdom);
            if (kingdom.RulingClan == clan && gov.MaxPactsPerRulingClan > 0) return gov.MaxPactsPerRulingClan;
            return gov.MaxPactsPerClan > 0 ? gov.MaxPactsPerClan : MaxPactsPerClan;
        }

        /// <summary>**同类型上限**（基准 1 ＝ 按类型排他；**联邦 2**）。</summary>
        public static int PactKindCapOf(Clan clan)
        {
            var kingdom = clan?.Kingdom;
            int cap = kingdom == null ? MaxPactsPerKind : RoundtableEngine.GetGovernment(kingdom).MaxPactsPerKind;
            return cap > 0 ? cap : MaxPactsPerKind;
        }

        /// <summary>该家**在有效期内**、**某类型**的私盟份数（按类型排他的判据；口径与 `PactCountOf` 同源）。**走每日缓存。**</summary>
        public static int PactKindCountOf(KingdomState state, Clan clan, int kind)
        {
            if (state?.Pacts == null || clan == null) return 0;
            var c = PactCache(state);
            return c != null && c.ByKind.TryGetValue(clan.StringId + "#" + kind, out int v) ? v : 0;
        }

        /// <summary>
        /// 该家族**当前仍在有效期内**的盟约份数（过期条目不计数——判据与 <see cref="HasPact"/> /
        /// <see cref="ActivePacts"/> **同源**，都用 `today - StartDay &lt; DurationDays`）。
        /// **走每日缓存**（2026-10-06 性能批 B1：本方法是 n² 循环里的热点，原先每次 `ActivePacts()` 全表扫）。
        /// </summary>
        public static int PactCountOf(KingdomState state, Clan clan)
        {
            if (state == null || clan == null || string.IsNullOrEmpty(clan.StringId)) return 0;
            var c = PactCache(state);
            return c != null && c.Total.TryGetValue(clan.StringId, out int v) ? v : 0;
        }

        /// <summary>
        /// 该家族**还能不能再结一份**盟约（已达 <see cref="MaxPactsPerClan"/> ⇒ false）。
        ///
        /// **三处创建点共用本判据**（单一数据源，缺一处就会从那里漏出去）：
        ///   ① AI 自动结盟 `TryFormPacts`；② 玩家亲缔 `PlayerForgePact`（经 `PlayerPactBlockReason`）；
        ///   ③ AI 私人行为 `StateManager.TriggerPrivateAction` 的 PrivatePact 分支。
        /// ⚠️ 判据是"**此刻有效**"而非"历史累计"：撕毁（`BreakPact`）或到期后立刻就有余量。
        /// </summary>
        public static bool CanClanFormNewPact(KingdomState state, Clan clan)
            => clan != null && PactCountOf(state, clan) < PactCapOf(clan);   // 政体大修批二：上限读档案（联邦 3／皇室 4）

        /// <summary>
        /// **盟约的每日封地加成**（**政体大修 · 批二（联邦）**）：按该据点**所属家族**的私盟轨给出
        /// `繁荣/日`（**经济盟**：档案 `PactProsperityPerDay` × 份数）与 `忠诚/日`（**政治盟**：`PactLoyaltyPerDay` × 份数）。
        /// 其余档这两项档案值为 0 ⇒ **恒返回 0**（`StateManager.ApplyFiefStance` 里**逐字同旧**）。
        /// </summary>
        public static void PactDailyFiefBonus(KingdomState state, Clan owner,
            out float prosperityPerDay, out float loyaltyPerDay)
        {
            prosperityPerDay = 0f;
            loyaltyPerDay = 0f;
            if (state?.Pacts == null || owner?.Kingdom == null) return;
            var gov = RoundtableEngine.GetGovernment(owner.Kingdom);
            if (gov.PactProsperityPerDay <= 0f && gov.PactLoyaltyPerDay <= 0f) return;
            prosperityPerDay = PactKindCountOf(state, owner, PactKinds.Economic) * gov.PactProsperityPerDay;
            loyaltyPerDay = PactKindCountOf(state, owner, PactKinds.Political) * gov.PactLoyaltyPerDay;
        }

        /// <summary>
        /// **退位清算**（**批三 · 用户#7**）：把某家族（＝旧皇室）的私盟**当场全部解除** ——
        /// **无背盟惩罚、不留污点、不动对方的账**。用户原话："别人和你结盟是看在你是皇室的份上，
        /// 你都不是皇室了，谁还理你"。
        /// </summary>
        public static int DissolveAllPactsOfClan(KingdomState state, Clan clan)
        {
            if (state?.Pacts == null || clan == null) return 0;
            int n = state.Pacts.RemoveAll(p => p != null
                && (p.ClanAId == clan.StringId || p.ClanBId == clan.StringId));
            if (n > 0)
                RoundtableDiagnostics.LogError(
                    $"[私盟·退位清算] {clan.Name} 的 **{n} 份私盟当场解除**（无背盟惩罚、不留污点 —— 用户#7 口径）");
            return n;
        }

        /// <summary>派系成员家族名（含领袖），供界面展示。</summary>
        public static string FactionMembersLine(ClanFaction f)
        {
            if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) return Localizer.Get("politics_members_none");
            var names = f.MemberClanIds
                .Select(id => Clan.All.FirstOrDefault(c => c.StringId == id))
                .Where(c => c != null)
                .Select(c => c.Name.ToString());
            return string.Join(Localizer.Get("politics_member_sep"), names);
        }

        /// <summary>家族名（按 StringId 反查）；查无此族返回「无」。供界面与日志展示。</summary>
        public static string ClanNameById(string clanId) => ClanNameOf(clanId);

        /// <summary>
        /// **背盟破裂的每日检视**（**2026-10-02 第 5 批** · 案二 §六）。
        ///
        /// 为什么必须有：污点若只能由玩家撕约产生，本机制就是**玩家歧视条款**（案二原话）——
        /// 故 AI 也要有对称路径，且**只对"此刻有效"的盟约**动手（与 `HasPact` / `ActivePacts` 同源判据）。
        ///
        /// 两条破裂路径（`PactTaint.ShouldAiBreak`）：
        /// ① **负账触发**：一方对另一方的"欠"（人情账 imbalance）≥ <see cref="PactTaint.DebtBreakThreshold"/> ⇒ 立即破裂，
        ///    不看盟龄；破裂方＝**欠债方**（就是那个"本可出兵却拒"的家主）。
        /// ② **关系恶化**：关系 &lt; 0 且盟龄 ≥ <see cref="PactTaint.AiBreakMinPactAgeDays"/> 天 ⇒ 破裂；
        ///    破裂方＝**影响力较大的一方**（强势方先掀桌子）。
        ///
        /// 破裂的后果：**移出盟约表 ＋ 记一笔背盟污点（只记破裂方）＋ 一行日志 ＋ 国中播报**。
        /// ⚠️ **不加罚关系**：两条触发路径本身都以"关系已经很差/已欠账"为前提，再扣一遍就是重复惩罚（案二 §六：
        /// 「撕毁时的关系代价维持 −10 不动」——那 −10 是**玩家主动撕约**的既有代价，AI 路径不叠加）。
        ///
        /// ⚠️ **口径近似登记**：见 <see cref="PactTaint.AiBreakMinPactAgeDays"/> 的说明（"持续 30 天"用"盟龄 ≥30 ∧ 当前为负"近似）。
        /// </summary>
        public static void TryBreakPacts(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.Pacts == null || state.Pacts.Count == 0) return;
            if (Settings.RoundtableSettings.Instance?.PactFactionDepthEnabled != true) return;

            int today = CurrentDay;
            for (int i = state.Pacts.Count - 1; i >= 0; i--)
            {
                var pact = state.Pacts[i];
                if (pact == null) continue;
                if (!PactIsActive(pact, today)) continue;   // 到期自然消散：**不记污点**

                var a = Clan.All.FirstOrDefault(x => x?.StringId == pact.ClanAId);
                var b = Clan.All.FirstOrDefault(x => x?.StringId == pact.ClanBId);
                if (a == null || b == null) continue;

                int age = today - pact.StartDay;
                float rel = a.GetRelationWithClan(b);

                // **2026-10-06 全量审核 P2-8**：维护"关系连续为负"的起始日（案二 §六"持续 ≥30 天"的**唯一维护点**）。
                // 转负 ⇒ 记今天；转正 ⇒ 清零。老档字段为 0 ⇒ **当日起算**（当天不撕，"读档不会立刻撕盟友"）。
                if (rel < 0f) { if (pact.NegativeSinceDay <= 0) pact.NegativeSinceDay = today; }
                else if (pact.NegativeSinceDay != 0) pact.NegativeSinceDay = 0;
                int negativeDays = pact.NegativeSinceDay > 0 ? today - pact.NegativeSinceDay : 0;

                // 方向口径（与第 1 批的记账方向一致）：FavorBetween(creditor, debtor) ⇒ 请求方记债权、拒绝方欠。
                int aOwed = FavorLedger.FavorBetween(state.PactFavors, a.StringId, b.StringId, today);   // b 欠 a
                int bOwed = FavorLedger.FavorBetween(state.PactFavors, b.StringId, a.StringId, today);   // a 欠 b
                int debt = Math.Max(aOwed, bOwed);

                if (!PactTaint.ShouldAiBreak(age, rel, debt, negativeDays)) continue;




                // **性格钳位（2026-10-03 用户裁决"加强性格钳位"）**：**名节之士（荣誉主导）不会撕毁盟约**——

                // 与"名节之士拒签污点者"用同一套画像判据（`PactTaint.IsHonorDominant`：荣誉必须**严格最高**）。

                // 两侧都是名节之士 ⇒ 这份盟约**不撕**（宁可忍着）；只有一侧是 ⇒ **由不重诺的那一侧动手**。

                // 实测背景：旧口径一晚跑出 85 次破盟 ⇒ 密度过高；性格钳位把"谁才会掀桌子"交还给画像。

                var pa = GetClanTraitProfile(a);

                var pb = GetClanTraitProfile(b);

                bool honorA = PactTaint.IsHonorDominant(pa.Valor, pa.Calculating, pa.Honor, pa.Mercy, pa.Generosity);

                bool honorB = PactTaint.IsHonorDominant(pb.Valor, pb.Calculating, pb.Honor, pb.Mercy, pb.Generosity);

                if (honorA && honorB)

                {

                    RoundtableDiagnostics.Log(

                        $"[背盟] {a.Name}×{b.Name} 已满足破裂判据，但**双方都是名节之士** ⇒ 宁可忍着、不撕约（性格钳位）");

                    continue;

                }



                Clan breaker = honorA ? b                                                // 名节之士不撕 ⇒ 由对方动手

                             : honorB ? a

                             : aOwed >= PactTaint.DebtBreakThreshold ? b                 // 欠债方掀桌子

                             : bOwed >= PactTaint.DebtBreakThreshold ? a

                             : (a.Influence >= b.Influence ? a : b);                     // 关系恶化：强势方先动手
                string reason = PactTaint.BreakReason(age, rel, debt, negativeDays) ?? "盟约已无意义";

                state.Pacts.RemoveAt(i);
                FavorLedger.RecordBetrayal(state.PactBetrayals, breaker.StringId, today);

                RoundtableDiagnostics.LogError(
                    $"[背盟] {breaker.Name} **撕毁**与 {(breaker == a ? b : a).Name} 的盟约"
                    + $"（盟龄 {age} 天，关系 {rel:F0}，方向账 {aOwed}/{bOwed}）—— 理由：{reason}"
                    + $"｜记背盟污点 +1（窗口 {PactTaint.WindowDays} 天）");

                if (kingdom == Clan.PlayerClan?.Kingdom)
                    RoundtableDiagnostics.Notify(
                        Localizer.Get("notify_pact_broken", breaker.Name, (breaker == a ? b : a).Name, reason));
            }
        }

        /// <summary>某家族当前背盟污点计数（读 <c>PactBetrayals</c>）；供 UI/其它引擎层复用。</summary>
        public static int TaintOf(KingdomState state, Clan clan)
        {
            if (state == null || clan == null) return 0;
            return FavorLedger.BetrayalCount(state.PactBetrayals, clan.StringId, CurrentDay);
        }

        // （原此处是「贵族个人评分（性格权重）」region 的 `#endregion` —— 该 region 的正文横跨两个文件，
        //   收口已挪到主文件 `RoundtableEngine.ClanPolitics.cs`，故本行改为说明。2026-10-02 拆分。）
    }
}
