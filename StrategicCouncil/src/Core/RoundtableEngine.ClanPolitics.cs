using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;      // ChangeRelationAction：撕毁盟约时降族长关系
using TaleWorlds.CampaignSystem.CharacterDevelopment;
// 别名单引用：GameState 命名空间下也有 KingdomState，整段 using 会与 Models.KingdomState 撞名
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;   // 判定玩家是否处于大地图
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Party;        // MobileParty / AiBehavior：君主训示要落到部队上
using TaleWorlds.Core;
using CalradiaRoundtable.Core.Settings;
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>贵族政治——性格权重、仇敌、派系、私盟。</summary>
    public static partial class RoundtableEngine
    {

        #region 贵族个人评分（性格权重）

        /// <summary>
        /// 贵族性格权重（**三维 · 国情线专用**）：由族长特质推出本我/自我/超我系数，归一化后和为 1。
        /// Valor(勇武)→本我，Calculating(算计)→自我，Honor/Mercy/Generosity(荣誉/仁慈/慷慨)→超我。
        ///
        /// **用途已收窄（变更案 v1.5.0）**：本画像现在只服务**国情线**——各家族对国政的基线满意度
        /// <see cref="CalculateClanSupport"/>（国情指数 × 家族画像）。
        /// **领主决策线**（提案／支持度契合／荣誉／参拍／协防）已改用五维
        /// <see cref="GetClanTraitProfile"/>，不再经由本方法——因为"超我"把三项取平均，
        /// 三者分布不同的家族会被判成同一种人（详见 <see cref="GetClanTraitProfile"/>）。
        /// </summary>
        /// <summary>
        /// 超我由三项特质合成、取平均后离差被稀释的补偿系数 = √3（详见下方说明）。
        /// </summary>
        private const float SuperEgoSpreadCompensation = 1.732f;

        public static IndexWeights GetClanTraitWeights(Clan clan)
        {
            var leader = clan.Leader;
            if (leader == null) return IndexWeights.Normalize(1f, 1f, 1f); // 无族长视为无偏好

            float rawId = NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Valor));
            float rawEgo = NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Calculating));

            // 超我由 Honor/Mercy/Generosity 三项合成，而本我(Valor)、自我(Calculating)各只有一项。
            // **直接取平均会让量纲不可比**：n 项平均的标准差只有单项的 1/√n，
            // 于是超我被系统性拉回中心 0.5、很难取到极端值，而自我不受稀释。
            // 后果在实测里非常具体：
            //   · 分封中"慷慨型君主 → 免费分封"的分支**一次都没触发过**；
            //   · AuctionAI 的"荣誉 vs 狡诈"判定几乎全落狡诈一侧；
            //   · 草案评分随之系统性偏向自我/本我主导的档位（建设/防御/骚扰），
            //     超我主导的远征、大远征被压低——正是"AI 年年选骚扰"的深层成因之一。
            // 这里按 √3 放大离差（补偿 1/√n 的稀释），把三个维度拉回可比量纲，再 clamp 回 [0,1]。
            float superAvg = (NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Honor))
                           + NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Mercy))
                           + NormalizeTraitLevel(leader.GetTraitLevel(DefaultTraits.Generosity))) / 3f;
            float rawSuper = Clamp0To1(0.5f + (superAvg - 0.5f) * SuperEgoSpreadCompensation);

            return IndexWeights.Normalize(rawId, rawEgo, rawSuper);
        }

        /// <summary>
        /// 五特质性格画像（变更案 v1.5.0）——**领主决策线**的画像生产者。
        ///
        /// 与 <see cref="GetClanTraitWeights"/> 的分工（即"双线走"）：
        ///   · <see cref="GetClanTraitWeights"/>：3 维（本我/自我/超我），**国情线**用
        ///     ——各家族对国政的基线满意度 <see cref="CalculateClanSupport"/>。含 √3 量纲补偿，**原样保留**；
        ///   · 本方法：5 维（五特质），**领主决策线**用——提案、支持度契合、荣誉/参拍/协防判定。
        ///
        /// **本画像不做量纲补偿，也不需要**：旧画像之所以要 √3 补偿，是因为"超我"由三项取平均、
        /// 离差被稀释到 1/√3；五特质各自独立、不平均，稀释的前提根本不成立。
        /// 若把 √3 一并搬过来，等于对不存在的问题做过度矫正，反而把性格推向极端。
        ///
        /// 归一化复用同一个 <see cref="NormalizeTraitLevel"/>，不另写一份映射（红线：单一数据源）。
        /// </summary>
        public static TraitProfile GetClanTraitProfile(Clan clan)
        {
            if (clan?.Leader == null) return TraitProfile.Normalize(1f, 1f, 1f, 1f, 1f); // 无族长视为无偏好

            RawTraitLevels(clan, out int valor, out int calculating, out int honor,
                out int mercy, out int generosity);

            return TraitProfile.Normalize(
                NormalizeTraitLevel(valor),
                NormalizeTraitLevel(calculating),
                NormalizeTraitLevel(honor),
                NormalizeTraitLevel(mercy),
                NormalizeTraitLevel(generosity));
        }

        /// <summary>
        /// **单个英雄**的五特质画像（2026-09-21 新增 · 家族会议「成员表态」用）。
        ///
        /// 与 <see cref="GetClanTraitProfile"/> **同口径**——同一份 <see cref="NormalizeTraitLevel"/>、
        /// 同一套参数序（勇武 / 算计 / 荣誉 / 仁慈 / 慷慨），只是取数对象由"族长的画像"换成"指定英雄"。
        /// **只增不改**：既有 `GetClanTraitProfile` 一行未动（红线：单一数据源，不另写第二份映射）。
        /// </summary>
        public static TraitProfile GetHeroTraitProfile(Hero hero)
        {
            // **P3 §6.2（2026-10-01 交叉审核）**：改走 `RawTraitLevels`（**五特质唯一取数口**）——
            // 原先本方法自己手写五连 `GetTraitLevel`，与 `RawTraitLevels` 构成**两份"读哪五项"**的实现（迟早漂移）。
            if (hero == null) return TraitProfile.Normalize(1f, 1f, 1f, 1f, 1f); // 无英雄视为无偏好
        
            RawTraitLevels(hero, out int valor, out int calculating, out int honor, out int mercy, out int generosity);
            return TraitProfile.Normalize(
                NormalizeTraitLevel(valor),
                NormalizeTraitLevel(calculating),
                NormalizeTraitLevel(honor),
                NormalizeTraitLevel(mercy),
                NormalizeTraitLevel(generosity));
        }

        /// <summary>
        /// 族长的五特质**原始档位**（Valor / Calculating / Honor / Mercy / Generosity，各在 [-2,2]）。
        ///
        /// **这是五特质画像的唯一取数口**：<see cref="GetClanTraitProfile"/> 与
        /// <see cref="GetClanRawTraitText"/> 都只经此处读特质，避免"读哪五项"分散成两份而各自漂移
        /// （红线：单一数据源）。无族长时五项皆为 0（中性档）——与 <see cref="GetClanTraitProfile"/>
        /// 的"无偏好"返回值自洽（五项相等 ⇒ 归一化后等权）。
        ///
        /// **为什么还要单独暴露原始值**（变更案 v1.5.0 §4.2 / §7.2）：归一化画像要**除以五维总和**，
        /// 于是"等比缩放"的两组原始档位会碰撞成同一画像——(2,2,0,0,0) 与 (0,0,-1,-1,-1)
        /// 归一化后都是 (0.29,0.29,0.14,0.14,0.14)。故"**画像唯一数**"这类**去重**统计
        /// 必须按原始档位向量做，**不得用归一化值**，否则会把"相对偏好相同"误报成"性格不同"。
        /// </summary>
        private static void RawTraitLevels(Clan clan, out int valor, out int calculating,
            out int honor, out int mercy, out int generosity)
            => RawTraitLevels(clan?.Leader, out valor, out calculating, out honor, out mercy, out generosity);
        
        /// <summary>
        /// **按英雄**读五特质原始档位（**唯一取数口** · 2026-10-01 交叉审核 P3 §6.2 补）。
        ///
        /// 由来：<see cref="GetHeroTraitProfile"/> 原先自己手写五连 `GetTraitLevel`，与上方的 `Clan` 版
        /// 构成**两份"读哪五项"**的实现；现统一委派到这里 ⇒ 五特质只有一个读口。
        /// </summary>
        private static void RawTraitLevels(Hero hero, out int valor, out int calculating,
            out int honor, out int mercy, out int generosity)
        {
            if (hero == null)
            {
                valor = calculating = honor = mercy = generosity = 0;
                return;
            }
        
            valor = hero.GetTraitLevel(DefaultTraits.Valor);
            calculating = hero.GetTraitLevel(DefaultTraits.Calculating);
            honor = hero.GetTraitLevel(DefaultTraits.Honor);
            mercy = hero.GetTraitLevel(DefaultTraits.Mercy);
            generosity = hero.GetTraitLevel(DefaultTraits.Generosity);
        }
        /// <summary>
        /// 原始档位向量的紧凑文本（**诊断/验收专用**），形如 `2/0/-1/1/0`，
        /// 顺序为 勇武/算计/荣誉/仁慈/慷慨。用于 §7.2「画像唯一数」的按原始向量去重读数
        /// （为何不能用归一化值，见 <see cref="RawTraitLevels"/>）。
        /// </summary>
        public static string GetClanRawTraitText(Clan clan)
        {
            RawTraitLevels(clan, out int valor, out int calculating, out int honor,
                out int mercy, out int generosity);
            return $"{valor}/{calculating}/{honor}/{mercy}/{generosity}";
        }

        /// <summary>
        /// 君主的分封偏好：城池攻下后，他更愿意怎么处置（用于分封圆桌）。
        /// 返回值：1 = 论功行赏（免费分封）；0 = 挂出去拍卖；-1 = 先自己留下。
        ///
        /// **为什么不用统一的性格权重**：<see cref="GetClanTraitWeights"/> 里"超我"是
        /// Honor/Mercy/Generosity 三项的**平均值**，而"自我"只有 Calculating 一项——
        /// 量纲不对等，导致超我系统性偏低、`Ego > Super` 成为常态。
        ///
        /// ⚠ 2026-09-16（变更案 v1.5.0）备注：上面这条理由只成立于**三维 · 国情线**的画像；
        /// **领主决策线**已改用五维 <see cref="GetClanTraitProfile"/>（三项各自独立、不再取平均），
        /// 故"超我系统性偏低"在领主线**已不再成立**。
        /// 本方法**本轮刻意不改**：它未受降维之害（本就绕开统一画像），
        /// 改动其行为会波及分封门槛与君主关系，超出本变更授权。
        /// 是否回归统一画像见 `docs/archive/变更案-v1.5.0.md` §八「不做」。
        /// 实测后果：判定"超我 ≥ 自我 → 免费分封"的分支**一次都没触发过**，
        /// 所有"免费分给"其实都是封臣申领获批，君主从未主动论功行赏。
        /// 这里直接读"慷慨/算计"两个特质，语义与量纲都干净。
        /// </summary>
        public static int RulerGrantPreference(Clan ruler)
        {
            var leader = ruler?.Leader;
            if (leader == null) return 1;

            int generosity = leader.GetTraitLevel(DefaultTraits.Generosity);
            int calculating = leader.GetTraitLevel(DefaultTraits.Calculating);

            if (generosity >= 1) return 1;                          // 慷慨：论功行赏
            if (generosity <= -1 && calculating >= 1) return -1;    // 又抠又会算：先独吞
            return 0;                                               // 其余：挂出去拍卖
        }

        /// <summary>视作"仇敌"的关系上限。</summary>
        private const int RivalRelation = -20;

        /// <summary>
        /// 两族是否有仇（关系 ≤ -20）。
        ///
        /// 蓝图 §4.2 原拟用 `Clan.Hatreds` / `Clan.Rivalries` 计算私人冲动，
        /// 但 1.5.2 的 `Clan` **没有这两个成员**（那是 Warband 的概念），
        /// 故改用族长关系值推导——语义一致，且不依赖不存在的 API。
        /// 全仓曾对这两个字段零引用，等于蓝图这一层设计完全没落地。
        /// </summary>
        public static bool AreRivals(Clan a, Clan b)
        {
            if (a == null || b == null || a == b) return false;
            return a.GetRelationWithClan(b) <= RivalRelation;
        }

        /// <summary>
        /// ⚠️ **已退役（2026-09-27）**：旧口径"结派（或入派）所需的关系 = 40"的**两个出口**已被
        /// <see cref="FactionJoinRelation"/>（**入派** 25）与 <see cref="FactionPairRelation"/>（**结新派** 25）取代。
        ///
        /// **保留本常量只为历史注释可读**（下方多处注释用它说明"旧口径是什么"——改数值会让那些注释变成假话）。
        /// **代码中已零引用** ⇒ 不要再用它做判据；"与自动路径同一把尺"指的是上面那两个常量，不是本值。
        /// </summary>
        private const int FactionRelation = 40;

        /// <summary>派系瓦解阈值：成员与领袖关系低于此值即退出派系（反目成仇，便不再同派）。</summary>
        private const int FactionBreakRelation = 15;

        /// <summary>
        /// **入派关系门槛的即时取值**（**政体大修 · 批二 · 共和**）：读档案 `FactionJoinRelation`
        /// （默认 25 ＝ 现行；**共和 15** —— 用户裁决"门槛压到 15"，即**派系更容易做大**）。
        /// 传 0/负 ⇒ 回落常量 ⇒ 未配置/其余政体**逐字同旧**。
        /// </summary>
        private static int FactionJoinRelationFor(Kingdom kingdom)
        {
            int v = RoundtableEngine.GetGovernment(kingdom).FactionJoinRelation;
            return v > 0 ? v : FactionJoinRelation;
        }

        /// <summary>
        /// **自动退派关系线的即时取值**（同上）：读档案 `FactionBreakRelation`（默认 15 ＝ 现行；**共和 10**）。
        /// ⚠️ **必须与入派线拉出滞回带** —— 用户口径"压到 15"指的是**入派线**；若退派线也停在 15
        /// （入＝出）会**每日反复进退抖动**，故共和档把退派线同步下调到 10（5 点带）。
        /// </summary>
        private static int FactionBreakRelationFor(Kingdom kingdom)
        {
            int v = RoundtableEngine.GetGovernment(kingdom).FactionBreakRelation;
            return v > 0 ? v : FactionBreakRelation;
        }

        /// <summary>派系人数上限：再大就成国中之国了。</summary>
        private const int MaxFactionSize = 4;

        // ══════════════════════════════════════════════════════════════════
        //  **派系立场体系**（**2026-09-27** · 设计见 `docs/design/变更案-2026-09-27-派系立场体系.md`）
        //
        //  由来（用户原话）："拉帮结派是为了**守望相助**，在政治意义上是代表同一派系有**相近或者类似的政治诉求**，
        //  那么反过来说，**和政治相关的内容都可以反向体现到派系中**，政治、军事、经济都一样"。
        //  诊断（实证）：旧派系只是"关系俱乐部"——加入 4408 / 退出 4052（净增 356，**天天进出**）、
        //  `[训示]` 全量日志仅 2 行、加成只比私盟高 4% ⇒ 存在感≈0。故补上"诉求"这一半。
        // ══════════════════════════════════════════════════════════════════

        // ⚠️ **2026-09-29 转正（已删项）**：原总开关 `StanceEnabled`（＝`RoundtableSettings.FactionStanceEnabled`）
        //   **已删** —— 派系立场体系（三轴立场／决议按立场加成／纪律与标签／AI 训示）经实机验证通过 ⇒ **常开**：
        //   · MCM 的「派系立场体系」项已移除（`RoundtableSettings` 属性 ＋ EN/CNs 两个 `crt_*` 键同步删除）；
        //   · "关态零新增"的判据（不推导立场／不按立场给加成／不写 `[派系·立场]`）与"同派一律 ×1.3"旧路一并删除；
        //   · 保留本注释，是因为历史 CHANGELOG 多处拿它当判据，别当它没存在过。
        // ⚠️ **入退门槛与判定频率（治抖动）本来就不受本开关控制**（缺陷修复，非新功能）——转正后照旧生效。

        /// <summary>
        /// **入派关系门槛**（**治抖动 · 2026-09-27**）——与 `FactionBreakRelation`(15) 构成**滞回带**：
        /// **进需 ≥25、出需 &lt;15，15~24 之间不动**。
        ///
        /// ⚠️ 旧口径是"**与任一成员** ≥ `FactionRelation`(40)"，这正是抖动的**直接成因**：
        ///    由"与成员 A 的关系"进来，却由"与**领袖**的关系"（&lt;15）被清出去 ⇒ 实证加入 4408 / 退出 4052。
        /// ⇒ 现统一为"**只看与领袖的关系**"：**入口与出口同一把尺** ＋ 中间留滞回带。
        /// </summary>
        private const int FactionJoinRelation = 25;

        /// <summary>
        /// **结为新派**的关系门槛（**2026-09-27 派系立场体系 · 设计 §六**原文："与对方 ≥ 25 ＋ **立场距离 = 0**"）。
        ///
        /// ⚠️ **本条是"派系级抖动"的直接成因**（09-27 实机实证：新建 **52/h ≈ 解散 51/h**、退出里"立场不合" **128** 次）：
        ///    此前只有**入派**判据接了立场（距离 ≤1），而"**结为新派**"这条路仍按 `FactionRelation`(40) 结
        ///    ⇒ **按关系建、按立场清** —— 建一个被清一个，于是派系在"新建 ≈ 解散"之间天天空转 ✗
        /// ⇒ 现与入派**同一把尺**（25）＋ 开关开时**额外要求立场距离 = 0**
        ///    （比入派的 ≤1 更严：**另立门户得同心**，凑合的一对不如各自等着并入现成的派）。
        /// </summary>
        private const int FactionPairRelation = 25;

        /// <summary>
        /// **立场背离退出**的阈值（**2026-09-27 (c) 抗漂移：3 → 4**）：成员与派系立场距离 ≥ 它 ⇒ 退出。
        /// 与入派（距离 ≤1）构成**滞回带 2~3**（中间区**不动**）；再配合派系档位滞回（<see cref="StepStance"/>）双保险。
        /// ⚠️ 提到 4 的依据（实机）：退出原因 **立场不合 128 ／ 关系恶化 6** ⇒ 距离在 2~3 之间反复跨线
        ///    （源头是**国情项**里的"交战数"——它在一天内就能变，一变压着整轴翻面）。
        /// </summary>
        private const int FactionStanceExitDistance = 4;

        // ══ **异议线**（**2026-10-04 · 变更案《国策与派系异议》#10** · 用户口径"认同一览＋退派抗议＋异议过半改回"）══
        // 与既有两条线构成**三级滞回**：进派需派内立场 ≤1 ／ **离心（可抗议）≥2** ／ 自动退派 ≥4。
        // ⚠️ 中间"离心带（2~3）"**不自动走人** —— 补的正是"成员个体异议"这条缺口：给他一条**当面抗议**的路
        //   （留痕、代价、双方可见），而不是只有"忍着"或"悄悄退派"两种。

        /// <summary>**离心线**：成员个人立场与本派主张距离 ≥ 此值 ⇒ 计入离心成员（可退派抗议；过半 ⇒ 触发定位回退）。</summary>
        public const int FactionStanceDisagree = 2;

        /// <summary>退派抗议的代价：抗议方对**领袖**的关系扣减（正值）。</summary>
        public const int FactionProtestRelationPenalty = 5;

        /// <summary>异议类动作的冷却（天）：同派"退派抗议"与"异议过半回退"共用（防抖）。</summary>
        public const int FactionDissentCooldownDays = 30;

        // ══ **异议罢免领袖**（**2026-10-04** · 用户口径："**人头过半**即可罢免；被罢免者 **90 天**后可再当选"）══
        // 与"异议过半 ⇒ 定位回退"**同一把尺**（`DissentMembers`，人头制），但**两件事分开记**：
        //   回退管**主张**（改的是三标签）；罢免管**人**（换的是领袖）。可能只发生一件，也可能同日都发生。

        /// <summary>罢免门槛基数：离心成员占**非领袖成员**的比例基数 —— **0.5 ＝人头过半**（用户口径）。</summary>
        public const float FactionRecallBaseRatio = 0.5f;

        /// <summary>**被罢免者重选冷却**（天）：此期间不参与领袖重选（用户口径 90 天）；到期后照旧按"影响力最高"可再当选。</summary>
        public const int FactionRecallReElectionCooldownDays = 90;

        /// <summary>**同派罢免冷却**（天）：两次罢免的最短间隔（防"罢免 → 复辟 → 再罢免"空转）。</summary>
        public const int FactionRecallCooldownDays = 90;

        /// <summary>
        /// **同派合并冷却**（天）：两次合并的最短间隔（**2026-11-01**）。
        /// 与罢免同为 90 天，防"合并 → 重组 → 再合并"空转；只作用于**合并后的接收派**。
        /// </summary>
        private const int FactionMergeCooldownDays = 90;

        /// <summary>被罢免者对**新领袖**的关系扣减（正值）。</summary>
        public const int FactionRecallRelationPenalty = 10;

        /// <summary>
        /// **罢免领袖的门槛比例** ＝ `FactionRecallBaseRatio`(0.5) × 政体乘子
        /// （`GovernmentProfile.FactionRecallThresholdScale`：联邦 0.8 最易／共和 1.0 基准／寡头 1.2／专制 1.5 最难）。
        /// **人头制**（不按影响力）——与"异议过半 ⇒ 定位回退"共用同一个 `DissentMembers`。
        /// </summary>
        public static float FactionRecallThresholdRatio(KingdomState state)
        {
            var kingdom = DraftGenerator.FindKingdom(state?.KingdomId);
            float scale = kingdom == null ? 1f : GetGovernment(kingdom).FactionRecallThresholdScale;
            return FactionRecallBaseRatio * scale;
        }

        /// <summary>该成员是否处于"**被罢免者重选冷却**"内 ⇒ 领袖重选时**跳过**他（`RefreshFactionLeader` 与罢免重选共用）。</summary>
        public static bool IsUnderRecallCooldown(ClanFaction faction, Clan clan)
            => faction != null && clan != null
               && faction.DeposedLeaderClanId == clan.StringId
               && CurrentDay - faction.DeposedDay < FactionRecallReElectionCooldownDays;

        /// <summary>
        /// 本派的**离心成员**（非领袖、个人立场与本派主张距离 ≥ `FactionStanceDisagree`）——**唯一判据**：
        /// 供 ① 异议过半回退（`UpdateFactions`）② 派系现状全表的【离心】一览（UI）③ 退派抗议（AI/玩家）三处共用。
        /// `memberCount` 回带**非领袖成员数**（判"过半"与显示分母用同一口径）。
        /// </summary>
        public static List<Clan> DissentMembers(ClanFaction faction, out int memberCount)
        {
            memberCount = 0;
            var list = new List<Clan>();
            if (faction?.MemberClanIds == null) return list;

            foreach (var id in faction.MemberClanIds)
            {
                if (id == faction.LeaderClanId) continue;   // 领袖不参与"异议自己"
                var m = Clan.All.FirstOrDefault(c => c != null && c.StringId == id);
                if (m?.Leader == null) continue;
                memberCount++;
                if (StanceDistanceToFaction(faction, m) >= FactionStanceDisagree) list.Add(m);
            }
            return list;
        }

        /// <summary>
        /// **派系判定频率（天）**：成员进出与解散判定不再每日执行（治抖动）。
        /// 每日判定会让"擦线关系"天天翻面；改 3 日一次后，一次波动不足以引发进出。
        /// ⚠️ 用 `CurrentDay % N == 0` 判定 ⇒ **不新增存档字段**，读档后行为可复现。
        /// </summary>
        private const int FactionUpdateIntervalDays = 3;

        /// <summary>立场推导的**死区**：三轴得分绝对值低于它 ⇒ 判 **0 中庸**（不硬凑立场）。</summary>
        private const float StanceDeadZone = 0.25f;

        /// <summary>
        /// **国情项 · 战事沉降期（天）**（**2026-09-27 用户「再稳定一些」**）。
        ///
        /// 口径（对称，**纯读原版 `StanceLink`，零存档字段**）：
        ///   · **开战侧**：只数"**已持续 ≥ 本值**"的战争 —— 刚开打的仗还不算"国情"；
        ///   · **停战侧**：**近本值天内刚停**的战事**仍计入**（厌战余波，不会一停战就翻面）。
        ///
        /// ⚠️ **为什么改**（实机 09-27）：直接数"当前交战数"时，一次开战/停战就让 `wars` 跳 1~2
        ///    ⇒ 军事轴在 `+0.4 / −0.6` 之间来回 ⇒ 整轴翻面 ⇒ **全王国的派系标签一起翻**
        ///    （实测：瓦兰迪亚 3.6 小时内 守成→主战）。
        /// ⚠️ **与提案的口径差异（已记录）**：原提案是"交战数取 **7 日均值**"（要新增存档字段 + 每日结算），
        ///    实现改为**沉降窗**（读 `WarStartDate` / `PeaceDeclarationDate`）—— 效果等价（滤掉单日波动）
        ///    且**读档天然可复现、不新增任何存档字段**，故取此路。
        /// </summary>
        private const float StanceWarSettleDays = 3f;

        /// <summary>**家族三轴立场**（政治 / 军事 / 经济，各 −1/0/+1）。⚠️ **不存档**，每日由 `ClanStanceOf` 重算。</summary>
        public struct ClanStance
        {
            public int Pol;   // −1 集权 / 0 中庸 / +1 分权
            public int Mil;   // −1 守成 / 0 中庸 / +1 主战
            public int Eco;   // −1 功绩 / 0 中庸 / +1 出价
        }

        /// <summary>两族立场的**曼哈顿距离**（0~6）——入派、退出、背离三条判据共用。</summary>
        public static int StanceDistance(in ClanStance a, in ClanStance b)
            => Math.Abs(a.Pol - b.Pol) + Math.Abs(a.Mil - b.Mil) + Math.Abs(a.Eco - b.Eco);

        private static int Sign(float v)
            => v >= StanceDeadZone ? 1 : (v <= -StanceDeadZone ? -1 : 0);

        private static string StanceText(int v) => v > 0 ? "+" + v : v < 0 ? v.ToString() : "0";

        /// <summary>派系档位**翻面**所需的最小力度（成员立场的**影响力加权均值**；0.5 ＝ 需**过半**影响力反向）。</summary>
        private const float StanceFlipMargin = 0.5f;

        /// <summary>
        /// **派系档位的滞回推进**（**2026-09-27 (c) 抗漂移**）：`raw` = 成员族级立场的**影响力加权均值**（−1~+1）。
        ///
        /// 规则：① 新符号与旧档**同向**（含两侧都判中庸）⇒ 不动；② 反方向但 **`|raw| &lt; StanceFlipMargin`** ⇒
        /// **维持旧档**；③ 只有反方向且力度够 ⇒ 翻面。
        ///
        /// ⚠️ **为什么不用 3:1 均值**（用户选的 (c) 原话是"派系立场 3:1 平滑"，同凝聚力那条
        ///    `(f.Cohesion * 3 + adherence) / 4`）：凝聚力是 **0~100 的连续量**，那个式子才成立；
        ///    而三轴是 **−1/0/+1 的三值量** —— 照搬会形成**固定点**：旧=+1、新恒=−1 ⇒ `(3−1)/4 = 0.5` ⇒
        ///    仍判 +1 ⇒ **数学上永不翻面**（不是笔误，是该式对离散标签必然失效）✗
        ///    ⇒ 对**离散标签**而言，**滞回**就是"3:1 平滑"的等价物：单日波动不足以翻面，真转向（成员大换血）照样翻 ✓
        ///
        /// ⚠️ 本方法**无状态**：唯一状态是 `f.StancePol / StanceMil / StanceEco` 自身（已在档 ⇒ 不新增存档字段、读档可复现）。
        /// </summary>
        private static int StepStance(int old, float raw)
        {
            int fresh = Sign(raw);
            if (fresh == old) return old;                        // 同向（含两侧都判中庸）⇒ 维持
            if (Math.Abs(raw) < StanceFlipMargin) return old;    // 力度不足（含落在死区内）⇒ 维持旧档（滞回）
            return fresh;                                        // 反向且力度够 ⇒ 翻面
        }

        /// <summary>
        /// **族级立场推导**——**画像给倾向、处境给权重**（本设计的**第一红线**）。
        ///
        /// ⚠️ 若让性格单独决定立场，派系会退化成"**性格分组**"（玩家看到"勇武的人都在一派"），
        ///    那就不是政治集团了 ⇒ **处境项**（封地多寡 / 大族还是小族 / 是否无地）才是把
        ///    "**同性格的人分到不同派**"的那一项。
        ///
        /// 取数（全部现成，不新造）：画像 `GetClanTraitProfile(...).Spread(DraftGenerator.DecisionSpreadFactor)`、
        /// 处境 `Fiefs.Count()` / `Influence` 占比、国情 `Kingdom.All` 上的交战数。
        /// 三轴各自算分后过死区取符号（`Sign`）。
        /// </summary>
        public static ClanStance ClanStanceOf(Clan clan)
        {
            var s = new ClanStance { Pol = 0, Mil = 0, Eco = 0 };
            if (clan?.Leader == null) return s;

            var p = GetClanTraitProfile(clan).Spread(DraftGenerator.DecisionSpreadFactor);
            float valor = p.Valor - TraitProfile.Neutral;
            float calc = p.Calculating - TraitProfile.Neutral;
            float honor = p.Honor - TraitProfile.Neutral;
            float mercy = p.Mercy - TraitProfile.Neutral;
            float gen = p.Generosity - TraitProfile.Neutral;

            // —— 画像项（倾向）——
            float pol = (honor + mercy) * 1.2f;                    // 重名节/仁慈 ⇒ 反专断 ⇒ **分权**
            float mil = valor * 1.2f - calc * 0.8f;                // 勇武 ⇒ **主战**；算计 ⇒ **守成**
            float eco = calc * 1.2f - (honor + gen) * 0.9f;        // 算计 ⇒ **出价**；荣誉/慷慨 ⇒ **功绩**

            // —— 处境项（权重；让同性格也能分派）——
            int fiefs = clan.Fiefs?.Count() ?? 0;
            float inflShare = 0f;
            if (clan.Kingdom?.Clans != null)
            {
                float total = 0f;
                foreach (var c in clan.Kingdom.Clans) total += c?.Influence ?? 0f;
                if (total > 0f) inflShare = clan.Influence / total;
            }
            if (fiefs >= 3) { pol -= 0.7f; eco += 0.5f; }                    // 多封地：求稳（集权）＋ 有资本出价
            else if (fiefs == 0) { pol += 0.7f; mil += 0.6f; eco -= 0.5f; }   // 无地：要话语权/战功，没钱只能拼功
            if (inflShare >= 0.25f) pol -= 0.5f;                              // 大族：维持现有秩序
            else if (inflShare <= 0.05f) pol += 0.4f;                         // 小族：要分权

            // —— 国情项（同国相同 ⇒ 分化靠画像与处境）——
            // **2026-09-27「再稳定一些」**：不再直接数"当前交战数"，改用**战事沉降**口径
            // （开战侧要"已持续 ≥ 3 天"、停战侧"近 3 天内刚停的仍计入"）——判据与理由见 `StanceWarSettleDays`。
            // ⚠️ 从原版 `StanceLink` 现读（`WarStartDate` / `PeaceDeclarationDate`），**不新增存档字段**。
            int wars = 0;
            if (clan.Kingdom != null && Kingdom.All != null)
            {
                double today = CampaignTime.Now.ToDays;    // ⚠️ `CampaignTime.ToDays` 是 **double**（不是 float）
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k == clan.Kingdom) continue;
                    var stance = clan.Kingdom.GetStanceWith(k);
                    if (stance == null) continue;

                    if (clan.Kingdom.IsAtWarWith(k))
                    {
                        if (today - stance.WarStartDate.ToDays >= StanceWarSettleDays) wars++;
                    }
                    else
                    {
                        // **停战余波**：刚停的战事仍计入"近来战事"。
                        // ⚠️ 三重护栏（缺一会误计）：`peace >= 1`（0＝从未有过战事/`CampaignTime.Zero`）、
                        //    `peace <= today`（排除"Never"那种超大值）、窗口 ≤ 3 天。
                        double peace = stance.PeaceDeclarationDate.ToDays;
                        if (peace >= 1f && peace <= today && today - peace <= StanceWarSettleDays) wars++;
                    }
                }
            }
            if (wars >= 2) mil -= 0.6f;          // 多线作战 ⇒ 厌战 ⇒ 守成
            else if (wars == 0) mil += 0.4f;     // 无外敌 ⇒ 扩张冲动

            s.Pol = Sign(pol);
            s.Mil = Sign(mil);
            s.Eco = Sign(eco);
            return s;
        }

        /// <summary>某家族所在派系（无派 ⇒ null）。</summary>
        public static ClanFaction FactionOf(KingdomState state, Clan clan)
        {
            if (state?.Factions == null || clan == null) return null;
            return state.Factions.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(clan.StringId));
        }

        /// <summary>派系三轴立场（读成 <see cref="ClanStance"/>，便于算距离）。</summary>
        public static ClanStance FactionStanceOf(ClanFaction f)
            => new ClanStance { Pol = f?.StancePol ?? 0, Mil = f?.StanceMil ?? 0, Eco = f?.StanceEco ?? 0 };

        /// <summary>某成员**离本派立场多远**（0 = 完全一致）。</summary>
        public static int StanceDistanceToFaction(ClanFaction faction, Clan clan)
            => (faction == null || clan == null) ? 0 : StanceDistance(FactionStanceOf(faction), ClanStanceOf(clan));

        /// <summary>
        /// **重算全部派系的三轴立场**（成员族级立场按**影响力加权**合成；平票/死区 ⇒ 0 中庸）。
        /// **常开**（2026-09-29 转正：原"关态直接返回"的判据已随开关删除）。
        /// </summary>
        public static void RefreshFactionStances(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.Factions == null) return;

            foreach (var f in state.Factions)
            {
                if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) continue;

                float wPol = 0f, wMil = 0f, wEco = 0f, wSum = 0f;
                foreach (var id in f.MemberClanIds)
                {
                    var c = Clan.All.FirstOrDefault(x => x?.StringId == id);
                    if (c?.Leader == null) continue;
                    var st = ClanStanceOf(c);
                    float w = Math.Max(1f, c.Influence);      // 影响力加权（下限 1，避免零权成员被忽略）
                    wPol += st.Pol * w; wMil += st.Mil * w; wEco += st.Eco * w; wSum += w;
                }
                if (wSum <= 0f) continue;

                // ── **抗立场漂移：档位滞回**（**2026-09-27 (c)**）──
                // ⚠️ 原设计写的是"3:1 平滑"，但**三值量不能照搬连续量的均值式**（会形成固定点、永不翻面）
                //    ⇒ 改用**离散等价物** `StepStance`（规则与理由见其注释）。
                // ⚠️ 为什么非做不可（实机）：退出原因 **立场不合 128 ／ 关系恶化 6** ⇒ 现象级抖动的主因是**立场漂移**，
                //    而漂移源头在**国情项**（"交战数"一天内可变：多线作战 ⇒ 军事轴 −0.6、无外敌 ⇒ +0.4）——
                //    它一动，整轴就可能翻 ⇒ 成员刚进来就被判"背离"⇒ 派系被掏空 ⇒ 解散 ⇒ 又新建（新建 52/h ≈ 解散 51/h）。
                f.StancePol = StepStance(f.StancePol, wPol / wSum);
                f.StanceMil = StepStance(f.StanceMil, wMil / wSum);
                f.StanceEco = StepStance(f.StanceEco, wEco / wSum);

                // ── ⑤ **凝聚力**：成员族级立场与本派立场的**平均一致度**（0~100）──
                // ⚠️ 设计原话是"成员**投票**与派系立场的一致率"，**实现改为"立场齐整度"**：
                //    前者要给投票过程加副作用与落库，而本值已足以表达"这一派是不是一条心"。
                //    （口径差异已记入变更案；日后要精确到投票行为，可在决议落定时再补一条留痕。）
                var fs = FactionStanceOf(f);
                float distSum = 0f; int distN = 0;
                foreach (var id in f.MemberClanIds)
                {
                    var c = Clan.All.FirstOrDefault(x => x?.StringId == id);
                    if (c?.Leader == null) continue;
                    distSum += StanceDistance(fs, ClanStanceOf(c));
                    distN++;
                }
                int adherence = distN > 0 ? (int)Math.Round(100f * (6 - distSum / distN) / 6f) : 0;
                f.Adherence = adherence;
                f.Cohesion = (f.Cohesion * 3 + adherence) / 4;   // 平滑：不让单日波动直接决定纪律档位
                // **政体大修 · 批二（联邦）**：**派系更难维持** —— 用户口径："派系会更难维持"
                //   ⇒ 每日额外衰减（走档案 `FactionCohesionDecayPerDay`：联邦 1.0，其余档 0 ＝ 逐字同旧）。
                //   衰减放在**纪律托底之前**：领袖定了纪律的派仍能靠托底扛住（纪律＝抵抗离心的手段）。
                float cohesionDecay = RoundtableEngine.GetGovernment(kingdom).FactionCohesionDecayPerDay;
                if (cohesionDecay > 0f)
                {
                    f.Cohesion = Math.Max(0, (int)Math.Round(f.Cohesion - cohesionDecay));
                }
                // **纪律方针托底**（2026-10-03 夜）：领袖定过纪律 ⇒ 凝聚力不低于该下限（只往上托，不阻止自然上升）；
                // 各凭本心（下限 0）＝不干预，凝聚力照常随派内分歧衰减。
                if (f.DisciplineFloor > 0 && f.Cohesion < f.DisciplineFloor) f.Cohesion = f.DisciplineFloor;
            }

            // 红线 4：读数必须可核对（标签 + 三轴 + 凝聚力 + 纪律档）
            RoundtableDiagnostics.Log(
                $"[派系·立场] {kingdom.Name}："
                + string.Join("｜", state.Factions
                    .Where(f => f?.MemberClanIds != null && f.MemberClanIds.Count > 0)
                    .Select(f => $"{ClanNameOf(f.LeaderClanId)}【{FactionStanceLabel(f)}】"
                                 + $"(政{StanceText(f.StancePol)}/军{StanceText(f.StanceMil)}"
                                 + $"/经{StanceText(f.StanceEco)} 凝聚{f.Cohesion}(下限{f.DisciplineFloor})"
                                 + $" {DisciplineName(f.Cohesion)})")));
        }

        /// <summary>纪律档位阈值（⑤）：凝聚力 ≥ 它 ⇒ **强制**（成员票一律按派系立场走）。</summary>
        public const int CohesionStrict = 70;

        /// <summary>纪律档位阈值（⑤）：≥ 它（且低于强制线）⇒ **半强制**；低于它 ⇒ **自由**。</summary>
        public const int CohesionLoose = 40;

        /// <summary>纪律档位名（⑤）：强制 / 半强制 / 自由（本地化，UI 与日志共用）。</summary>
        public static string DisciplineName(int cohesion)
            => Localizer.Get(cohesion >= CohesionStrict ? "discipline_strict"
                : cohesion >= CohesionLoose ? "discipline_half" : "discipline_free");

        /// <summary>
        /// 派系立场的**自然聚类标签**（拍板 7：不显式命名"激进/保守/中立"，按三轴拼短语）。
        /// 例：`分权·主战·功绩`（本地化三段拼接；中庸即"中庸"）。
        /// </summary>
        public static string FactionStanceLabel(ClanFaction f)
        {
            if (f == null) return Localizer.Get("stance_mid");

            string pol = Localizer.Get(f.StancePol > 0 ? "stance_pol_split"
                : f.StancePol < 0 ? "stance_pol_central" : "stance_mid");
            string mil = Localizer.Get(f.StanceMil > 0 ? "stance_mil_war"
                : f.StanceMil < 0 ? "stance_mil_hold" : "stance_mid");
            string eco = Localizer.Get(f.StanceEco > 0 ? "stance_eco_bid"
                : f.StanceEco < 0 ? "stance_eco_merit" : "stance_mid");

            return pol + "·" + mil + "·" + eco;
        }

        /// <summary>某家族所在派系是否为**功绩派**（经济轴 −1）—— 角逐中"**拒绝收买**"的判据（④-1）。</summary>
        public static bool IsMeritStance(Clan clan)
        {
            if (clan?.Kingdom == null) return false;
            var f = FactionOf(GetOrCreateState(clan.Kingdom), clan);
            return f != null && f.StanceEco < 0;
        }

        /// <summary>
        /// **政体在"集权 → 分权"光谱上的秩**（④-3）——显式映射，**不依赖枚举数值顺序**
        /// （枚举值改了也不会静默把"改革方向"判反）。
        /// </summary>
        private static int GovRank(GovernmentType t)
            => t == GovernmentType.Autocracy ? 0
             : t == GovernmentType.Oligarchy ? 1
             : t == GovernmentType.Senate ? 2
             : t == GovernmentType.Federation ? 3
             : 1;   // None / 未知 ⇒ 视为中层，不影响方向判定

        /// <summary>
        /// **改革方向是否被朝中派系阻挠（④-3）**（**常开**：2026-09-29 随派系立场体系转正）：按**影响力加权**汇总国内各派的政治立场，
        /// **反对派权重 &gt; 支持派权重** ⇒ 返回"为什么"的可读串；不阻挠 ⇒ null。
        ///
        /// 方向 = `GovRank(target) − GovRank(current)`（正 = 朝**分权**改、负 = 朝**集权**改）；
        /// 某派 `StancePol × 方向 &gt; 0` 即支持、`&lt; 0` 即反对（中庸派不站边、计入总派数）。
        /// ⚠️ 这是"**派系真的能挡住国策**"的落点：改革不再只是"有钱+有影响力就能推"。
        /// </summary>
        public static string ReformBlockReason(Kingdom kingdom, KingdomState state, GovernmentType target)
        {
            if (kingdom == null || state?.Factions == null) return null;

            // ⚠️ 取 `state.Government`（持久化的**真实**政体），**不用** `GetGovernment().Type` ——
            //    后者在"政体从未启用"时返回 Neutral，而该 profile 的 `Type` 复用 `Autocracy`，
            //    会把"未启用"错判成"专制"，从而把改革方向判反（同 `Apply` 里那条注释的坑）。
            // ⚠️ 它是 **`GovernmentType?`**：`null` = 政体未启用 ⇒ **不判方向、不阻挠**（保守处理，宁可不拦）。
            if (!state.Government.HasValue) return null;
            int dir = GovRank(target) - GovRank(state.Government.Value);
            if (dir == 0) return null;                 // 同层改动（或未知）⇒ 不涉方向

            float with = 0f, against = 0f;
            int againstCount = 0, total = 0;
            foreach (var f in state.Factions)
            {
                if (f?.MemberClanIds == null || f.MemberClanIds.Count == 0) continue;

                // 影响力口径已抽成**共享实现**（2026-10-02 用户拍板"收口"）：与两案新机制（派系表态计票）
                // 用的是同一个 `FactionInfluenceSum`，同一口径从此只有一处实现。
                float w = FactionInfluenceSum(f);
                if (w <= 0f) continue;

                total++;
                if (f.StancePol * dir > 0) with += w;
                else if (f.StancePol * dir < 0) { against += w; againstCount++; }
            }

            if (total == 0 || against <= with) return null;
            return Localizer.Get("gov_block_faction_opposed", againstCount, total);
        }

        /// <summary>**草案档位 → 军事轴方向**（守成 −1 / 中庸 0 / 主战 +1）——立场兑现的唯一映射。</summary>
        public static int DraftAxisOf(MobilizationLevel level)
        {
            switch (level)
            {
                case MobilizationLevel.Build:
                case MobilizationLevel.Defend: return -1;
                case MobilizationLevel.Harass:
                case MobilizationLevel.Raid: return 0;
                default: return 1;   // Expedition / GreatExpedition
            }
        }

        /// <summary>立场一致度三档乘数（**拍板 4：照用**——一致 ×1.5 / 中性 ×1.3 / 相悖 ×0.6）。</summary>
        private const float StanceBonusAligned = 1.5f;
        private const float StanceBonusNeutral = 1.3f;
        private const float StanceBonusOpposed = 0.6f;

        /// <summary>
        /// 若该家族**有派** ⇒ 按"**派系军事立场 vs 草案方向**"的一致度给出乘数。
        /// **无派 ⇒ 返回 false**，调用方继续走既有分支（同派 ×`FactionBonus` → 私盟 ×`PactBonus` → …）。
        /// （2026-09-29 转正：原"关态 ⇒ 返回 false"的判据已随开关删除。）
        /// </summary>
        public static bool TryDraftStanceBonus(KingdomState state, Clan clan, MobilizationLevel level, out float multiplier)
        {
            multiplier = 1f;
            var f = FactionOf(state, clan);
            if (f == null) return false;

            // **⑤ 纪律分级：决定"用谁的立场"** —— 这是纪律唯一的可感差异，也是它存在的意义：
            //   · 凝聚力 ≥ `CohesionStrict`(70) ⇒ **强制**：一律按**派系立场**（个人立场不计）；
            //   · 40 ~ 69 ⇒ **半强制**：派系与个人立场**取平均后取整**（个人仍影响，但被拉向派系）；
            //   · &lt; 40 ⇒ **自由**：按**个人立场**（派系只是名分）。
            // ⇒ 同一派内部也会因**个人立场**不同而分化，这正是"派系不是铁板一块"的体现。
            var mine = ClanStanceOf(clan);
            int effectiveMil = f.Cohesion >= CohesionStrict
                ? f.StanceMil
                : f.Cohesion >= CohesionLoose
                    ? (int)Math.Round((f.StanceMil + mine.Mil) / 2.0, MidpointRounding.AwayFromZero)
                    : mine.Mil;

            int gap = Math.Abs(effectiveMil - DraftAxisOf(level));
            multiplier = gap == 0 ? StanceBonusAligned : (gap == 1 ? StanceBonusNeutral : StanceBonusOpposed);
            return true;
        }

        /// <summary>该家族是否已属于某个派系。</summary>
        public static bool HasFaction(KingdomState state, Clan clan)
        {
            if (state?.Factions == null || clan == null) return false;
            return state.Factions.Any(f => f?.MemberClanIds != null && f.MemberClanIds.Contains(clan.StringId));
        }

        /// <summary>两族是否同属一个派系（同派会在投票中集体背书）。</summary>
        public static bool SameFaction(KingdomState state, Clan a, Clan b)
        {
            if (state?.Factions == null || a == null || b == null || a == b) return false;
            return state.Factions.Any(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(a.StringId)
                && f.MemberClanIds.Contains(b.StringId));
        }

        /// <summary>和平期主动结盟的关系门槛。</summary>
        private const int ProactivePactRelation = 30;

        /// <summary>主动缔结的盟约有效期（天）。比随机冲动的 60 天略长——这是深思熟虑的选择。
        /// （**2026-10-05 改 public**：求盟确认页要写明"缔结多少天"，界面与引擎必须同一份数，不许再抄一个 90。）</summary>
        public const int ProactivePactDurationDays = 90;

        #endregion   // 贵族个人评分（性格权重）—— 该 region 的**后半段**（派系与私盟）已移入下一个文件，
                     // 故在此收口；上方的 region 只框住留在本文件的部分（2026-10-02 拆分）。
    // ── **派系与私盟段**（L656 起）已移入 `RoundtableEngine.ClanPolitics.Pacts.cs`；
    //    其后的「玩家亲自经营人脉」与「君主训示」两个 region 已移入 `RoundtableEngine.ClanPolitics.Player.cs`（2026-10-02 拆分）。
    //    本文件保留：贵族个人评分（性格权重）／立场与派系标识／政体改革准入／提议轴等。
    }
}
