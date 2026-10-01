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
            }

            // 红线 4：读数必须可核对（标签 + 三轴 + 凝聚力 + 纪律档）
            RoundtableDiagnostics.Log(
                $"[派系·立场] {kingdom.Name}："
                + string.Join("｜", state.Factions
                    .Where(f => f?.MemberClanIds != null && f.MemberClanIds.Count > 0)
                    .Select(f => $"{ClanNameOf(f.LeaderClanId)}【{FactionStanceLabel(f)}】"
                                 + $"(政{StanceText(f.StancePol)}/军{StanceText(f.StanceMil)}"
                                 + $"/经{StanceText(f.StanceEco)} 凝聚{f.Cohesion}"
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

                float w = 0f;
                foreach (var id in f.MemberClanIds)
                {
                    var c = Clan.All.FirstOrDefault(x => x?.StringId == id);
                    if (c != null) w += Math.Max(1f, c.Influence);
                }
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

        /// <summary>主动缔结的盟约有效期（天）。比随机冲动的 60 天略长——这是深思熟虑的选择。</summary>
        private const int ProactivePactDurationDays = 90;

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
            if (StrategicCulture.IsKingdomAtWar(kingdom)) return;
            state.Pacts ??= new List<ClanPactRecord>();
            int skippedByCap = 0;   // 本日因"任一方盟约已满"而跳过的组数（循环后一次性留痕，避免 n² 行刷屏）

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

                    state.Pacts.Add(new ClanPactRecord
                    {
                        ClanAId = a.StringId,
                        ClanBId = b.StringId,
                        StartDay = CurrentDay,
                        DurationDays = ProactivePactDurationDays,
                    });
                    RoundtableDiagnostics.Log($"[私盟] {a.Name} 与 {b.Name} 缔结盟约（关系 {rel}）");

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
            }

            // **私盟排他**（2026-09-26）：本日因"任一方满员"而未结的**组数**——一次性留痕（红线 4：读数可验）。
            if (skippedByCap > 0)
                RoundtableDiagnostics.Log(
                    $"[私盟] {kingdom.Name}：{skippedByCap} 组家族因**盟约已达上限（{MaxPactsPerClan} 家）**"
                    + "本日未结盟（私盟排他，2026-09-26）");
        }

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

                    bool relationBreak = m.GetRelationWithClan(leader) < FactionBreakRelation;
                    // **立场背离**（拍板 3）：进需距离 ≤1、出需 ≥ `FactionStanceExitDistance`(4) ⇒ 中间区**不动**（滞回，治抖动）
                    int stanceDist = StanceDistanceToFaction(faction, m);
                    bool stanceBreak = stanceDist >= FactionStanceExitDistance;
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
                    if (clan.GetRelationWithClan(fLeader) < FactionJoinRelation) return false;

                    // **立场优先**（拍板 3，开关默认关）：立场距离 ≤1 才进（进 ≤1 / 出 ≥ `FactionStanceExitDistance`(4) ⇒ 滞回）。
                    if (StanceDistanceToFaction(f, clan) > 1) return false;
                    return true;
                });

                if (faction != null)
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
                    string joinWhy = $"（与首领关系 {joinRel} ≥ {FactionJoinRelation}"
                                     + $"｜立场距离 {StanceDistanceToFaction(faction, clan)} ≤ 1）";
                    RoundtableDiagnostics.Log(becameLeader
                        ? $"[派系] {clan.Name} 加入以 {leaderBefore} 为首的派系，并凭影响力成为新首领{joinWhy}"
                        : $"[派系] {clan.Name} 加入以 {leaderBefore} 为首的派系{joinWhy}");
                    if (kingdom == Clan.PlayerClan?.Kingdom)
                        RoundtableDiagnostics.Notify(Localizer.Get(becameLeader
                            ? "notify_faction_join_new_leader"
                            : "notify_faction_join", clan.Name, leaderBefore));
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

                var leader = clan.Influence >= partner.Influence ? clan : partner;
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

            // **立场刷新**（**2026-09-27 派系立场体系**）：成员变动之后重算各派三轴立场。
            // ⚠️ 开关关着时该函数**第一行就返回**（不推导、不写日志）⇒ 关态零新增。
            RefreshFactionStances(kingdom, state);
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

        /// <summary>两族之间是否有**仍在有效期内**的私盟。</summary>
        public static bool HasPact(KingdomState state, Clan a, Clan b)
        {
            if (state?.Pacts == null || a == null || b == null || a == b) return false;
            int today = CurrentDay;
            return state.Pacts.Any(p => p != null
                && today - p.StartDay < p.DurationDays
                && ((p.ClanAId == a.StringId && p.ClanBId == b.StringId)
                 || (p.ClanAId == b.StringId && p.ClanBId == a.StringId)));
        }

        /// <summary>本国**仍在有效期内**的私盟（界面展示用；过期条目一律不列，免得玩家看着一堆已失效的旧盟）。</summary>
        public static List<ClanPactRecord> ActivePacts(KingdomState state)
        {
            if (state?.Pacts == null) return new List<ClanPactRecord>();
            int today = CurrentDay;
            return state.Pacts
                .Where(p => p != null && p.DurationDays > 0 && today - p.StartDay < p.DurationDays)
                .ToList();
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
        public const int MaxPactsPerClan = 2;

        /// <summary>
        /// 该家族**当前仍在有效期内**的盟约份数（过期条目不计数——判据与 <see cref="HasPact"/> /
        /// <see cref="ActivePacts"/> **同源**，都用 `today - StartDay &lt; DurationDays`）。
        /// </summary>
        public static int PactCountOf(KingdomState state, Clan clan)
        {
            if (state == null || clan == null || string.IsNullOrEmpty(clan.StringId)) return 0;
            return ActivePacts(state)
                .Count(p => p.ClanAId == clan.StringId || p.ClanBId == clan.StringId);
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
            => clan != null && PactCountOf(state, clan) < MaxPactsPerClan;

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

        #endregion

        #region 玩家亲自经营人脉（2026-09-13）

        // 需求背景（用户点名）："NPC 拉了私盟也看不出来，玩家也不参与这个模块的活动"。
        // 事实核查后确认两点都是真的：
        //   · 私盟/派系**只**在详细日志里留痕，玩家在界面上无从得知谁与谁结了盟——
        //     而它们实实在在影响投票背书与角逐让位，等于玩家的政治判断被蒙在鼓里；
        //   · 唯一的玩家侧路径是 TryFormPacts 的**自动**结盟（关系 ≥30 自己就结上了），
        //     玩家不但没得选，甚至事后才知道。
        // 本区补上"看得见 + 做得了"两件事：上面那些只读查询供界面列全貌，
        // 下面这些是玩家**亲自出手**的三个动作（结盟 / 解盟 / 结派）。

        /// <summary>玩家主动缔结私盟需付的影响力。</summary>
        public const int PlayerPactInfluenceCost = 100;

        /// <summary>玩家主动缔结私盟需付的第纳尔。</summary>
        public const int PlayerPactGoldCost = 20000;

        /// <summary>
        /// 玩家主动缔结私盟的关系下限。
        /// **刻意低于自动路径的 <see cref="ProactivePactRelation"/>(30)**：自动路径只认"关系够好"，
        /// 玩家则可以用钱与影响力补上人情的差额——这正是"玩家能动性"的落点。
        /// 但再低也不能低于 0：仇家不会因为几万第纳尔就与你结盟，那是收买不是结盟。
        /// </summary>
        public const int PlayerPactMinRelation = 0;

        /// <summary>撕毁盟约的关系代价（对方族长对你的观感下降）。</summary>
        private const int BreakPactRelationPenalty = 10;

        /// <summary>
        /// 玩家结派所需的关系门槛——**与自动路径同一把尺子**（<see cref="FactionPairRelation"/>，2026-09-27 由 40 调为 25）。
        /// 此处只作对外暴露，不给任何折扣：结盟可以花钱补人情（见 PlayerPactMinRelation），
        /// 结派不行——那是政治认同，买来的派系一遇风浪就散，不如不给玩家这条捷径。
        /// </summary>
        public static int PlayerFactionRelation => FactionPairRelation;

        /// <summary>
        /// 玩家**能否做"缔结私盟"这件事**——与具体对象无关的那部分前置条件。
        ///
        /// 为何单独抽出来：界面**一级的动作行**与**二级的每一行**必须说同一句话。
        /// 旧版一级动作行一律点亮，玩家钻进去却看到一整屏灰（君主点"组建派系"必是如此），
        /// 与类注释所标榜的"不静默"背道而驰。故此处既是二级
        /// <see cref="PlayerPactBlockReason"/> 的前半段，也是界面一级的置灰依据——
        /// "同源"由此落在代码结构上，而不只是句口号。
        /// </summary>
        public static string PlayerPactActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 与自动路径同规（见 TryFormPacts）：仗没打完，政治重心不在此
            if (StrategicCulture.IsKingdomAtWar(kingdom)) return Localizer.Get("politics_block_at_war");
            return null;
        }

        /// <summary>
        /// 玩家**能否做"组建派系"这件事**——与具体对象无关的那部分前置条件（同
        /// <see cref="PlayerPactActionBlockReason"/>：一级与二级同源）。
        /// </summary>
        public static string PlayerFactionActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            // 与自动路径同规：**君主不结派**（君主本就是派系的天然对立面，下场结派等于国中之国）
            if (playerClan == kingdom.RulingClan) return Localizer.Get("politics_block_ruler_no_faction");
            if (HasFaction(state, playerClan)) return Localizer.Get("politics_block_already_in_faction");
            return null;
        }

        /// <summary>
        /// 玩家能否与 <paramref name="other"/> 缔结私盟；能则返回 null，不能则返回原因。
        /// **判据与执行同源**：<see cref="PlayerForgePact"/> 用的是同一个方法，
        /// 于是界面上显示的"为何不可"与真正拒绝的理由**不可能出现两套说法**。
        /// </summary>
        public static string PlayerPactBlockReason(Kingdom kingdom, KingdomState state, Clan other)
        {
            // 先过"这件事本身能不能做"的闸（与一级动作行共用），再看与具体对象的条件
            string gate = PlayerPactActionBlockReason(kingdom, state);
            if (gate != null) return gate;

            var playerClan = Clan.PlayerClan;
            if (other == null || other == playerClan) return Localizer.Get("politics_block_pact_self");
            if (other.Leader == null) return Localizer.Get("politics_block_pact_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (HasPact(state, playerClan, other)) return Localizer.Get("politics_block_pact_exists", other.Name);

            // **私盟排他**（**2026-09-26 用户裁决**）：**两侧都要还有余量**才能谈 ——
            //   ① 自己已满 ⇒ 先撕一份再来；② **对方已满** ⇒ 同样不能结（只拦玩家自己等于白拦：
            //   AI 之间照样能把某一家堆成"多盟在身"）。两条判据与 AI 两处创建点**同源**（`CanClanFormNewPact`）。
            // ⚠️ 放在"是否已有盟约"（上一行）**之后**：同一对家族重复结盟的提示更具体，优先报那条。
            if (!CanClanFormNewPact(state, playerClan))
                return Localizer.Get("politics_block_pact_full", MaxPactsPerClan, PactCountOf(state, playerClan));
            if (!CanClanFormNewPact(state, other))
                return Localizer.Get("politics_block_pact_target_full", other.Name, MaxPactsPerClan);

            int rel = playerClan.GetRelationWithClan(other);
            if (rel < PlayerPactMinRelation)
                return Localizer.Get("politics_block_pact_relation", other.Name, rel, PlayerPactMinRelation);

            if (playerClan.Influence < PlayerPactInfluenceCost)
                return Localizer.Get("politics_block_pact_influence", PlayerPactInfluenceCost, (int)playerClan.Influence);
            if (playerClan.Gold < PlayerPactGoldCost)
                return Localizer.Get("politics_block_pact_gold", PlayerPactGoldCost, playerClan.Gold);
            return null;
        }

        /// <summary>
        /// 玩家**亲自**与某家族缔结私盟：付影响力 + 第纳尔，盟约即刻生效（期限同主动路径 90 天）。
        /// 盟约的作用与 AI 之间的一致——议会上互相背书、角逐中倾向让位（见 DraftGenerator / FiefAuctionEngine）。
        /// </summary>
        public static bool PlayerForgePact(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = kingdom != null ? GetOrCreateState(kingdom) : null;

            string block = PlayerPactBlockReason(kingdom, state, other);
            if (block != null)
            {
                // 界面已置灰，这里是**第二道闸**（防界面放了行、状态却已变），失败必留痕并告知玩家
                RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_block", block));
                RoundtableDiagnostics.LogError($"[私盟] 玩家缔盟被拒：{block}");
                return false;
            }

            playerClan.Influence -= PlayerPactInfluenceCost;
            playerClan.Leader.ChangeHeroGold(-PlayerPactGoldCost);

            state.Pacts ??= new List<ClanPactRecord>();
            state.Pacts.Add(new ClanPactRecord
            {
                ClanAId = playerClan.StringId,
                ClanBId = other.StringId,
                StartDay = CurrentDay,
                DurationDays = ProactivePactDurationDays,
            });

            // 玩家亲自出手是**低频、且事后最需要核对**的事件，故用 LogError（不受「详细日志」
            // 开关控制）——否则开关一关，"玩家到底做过什么"就零留痕（2026-09-13 曾因此误判）。
            RoundtableDiagnostics.LogError(
                $"[私盟] 玩家亲自与 {other.Name} 缔结盟约（关系 {playerClan.GetRelationWithClan(other)}，"
                + $"代价：影响力 {PlayerPactInfluenceCost}、{PlayerPactGoldCost} 第纳尔）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_formed_self", other.Name));
            return true;
        }

        /// <summary>
        /// 玩家主动撕毁与某家族的盟约。**不是免费的**：对方族长对你的观感下降 10 点——
        /// 否则玩家可以随时结盟解盟当调参面板用，而"盟约"二字也就没了分量。
        /// </summary>
        public static bool PlayerBreakPact(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = GetState(kingdom);
            if (playerClan?.Leader == null || other == null || state?.Pacts == null) return false;
            if (!HasPact(state, playerClan, other)) return false;

            state.Pacts.RemoveAll(p => p != null
                && ((p.ClanAId == playerClan.StringId && p.ClanBId == other.StringId)
                 || (p.ClanAId == other.StringId && p.ClanBId == playerClan.StringId)));

            var ha = playerClan.Leader;
            var hb = other.Leader;
            if (ha != null && hb != null && ha != hb)
            {
                // 走原生关系变更流程，复用其边界处理（与协防驳回同一套做法）
                try { ChangeRelationAction.ApplyRelationChangeBetweenHeroes(ha, hb, -BreakPactRelationPenalty); }
                catch { /* 关系调整失败不影响解盟本身 */ }
            }

            RoundtableDiagnostics.LogError(
                $"[私盟] 玩家撕毁与 {other.Name} 的盟约（关系 −{BreakPactRelationPenalty}）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_pact_broken_self", other.Name));
            return true;
        }

        /// <summary>
        /// 玩家能否与 <paramref name="other"/> 结派（与它结为新派，或加入它所在的派）；
        /// 能则返回 null，不能则返回原因。判据与自动路径同一套阈值（<see cref="FactionPairRelation"/> 等），
        /// 不做付费折扣——结派是政治认同，买不来。
        /// </summary>
        public static string PlayerFactionBlockReason(Kingdom kingdom, KingdomState state, Clan other)
        {
            // 先过"这件事本身能不能做"的闸（与一级动作行共用），再看与具体对象的条件
            string gate = PlayerFactionActionBlockReason(kingdom, state);
            if (gate != null) return gate;

            var playerClan = Clan.PlayerClan;
            if (other == null || other == playerClan) return Localizer.Get("politics_block_faction_self");
            if (other.Leader == null) return Localizer.Get("politics_block_faction_no_leader", other.Name);
            if (other.Kingdom != kingdom) return Localizer.Get("politics_block_not_in_realm", other.Name);
            if (other == kingdom.RulingClan) return Localizer.Get("politics_block_faction_ruling", other.Name);

            int rel = playerClan.GetRelationWithClan(other);
            if (rel < PlayerFactionRelation)
                return Localizer.Get("politics_block_faction_relation", other.Name, rel, PlayerFactionRelation);

            // 对方已在派中 → 走"加入"的判据：派未满、与派领袖未反目
            var hisFaction = state.Factions?.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));
            if (hisFaction != null)
            {
                if (hisFaction.MemberClanIds.Count >= MaxFactionSize)
                    return Localizer.Get("politics_block_faction_full", ClanNameOf(hisFaction.LeaderClanId), MaxFactionSize);

                var fLeader = Clan.All.FirstOrDefault(c => c.StringId == hisFaction.LeaderClanId);
                if (fLeader != null && playerClan.GetRelationWithClan(fLeader) < FactionBreakRelation)
                    return Localizer.Get("politics_block_faction_rival", fLeader.Name, FactionBreakRelation);

                // 自动路径要求"派内至少有一人与自己关系够好"——此处不必重复要求，
                // 因为玩家**指名**要加入的就是 other 所在的派，而上面已核过与 other 的关系。
                return null;
            }

            return null;   // 双方皆无派 → 结为新派
        }

        /// <summary>
        /// 玩家亲自出手结派：对方无派则结为新派，对方在派中则加入该派。
        /// 领袖仍按**影响力最高者**定（与自动路径同规，见 <see cref="RefreshFactionLeader"/>）——
        /// 于是玩家可能一进去就凭影响力当了首领，也可能只是入伙。
        /// </summary>
        public static bool PlayerForgeFaction(Kingdom kingdom, Clan other)
        {
            var playerClan = Clan.PlayerClan;
            var state = kingdom != null ? GetOrCreateState(kingdom) : null;

            string block = PlayerFactionBlockReason(kingdom, state, other);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_faction_block", block));
                RoundtableDiagnostics.LogError($"[派系] 玩家结派被拒：{block}");
                return false;
            }

            state.Factions ??= new List<ClanFaction>();

            var target = state.Factions.FirstOrDefault(f => f?.MemberClanIds != null
                && f.MemberClanIds.Contains(other.StringId));

            if (target != null)
            {
                string leaderBefore = ClanNameOf(target.LeaderClanId);
                target.MemberClanIds.Add(playerClan.StringId);
                RefreshFactionLeader(target);
                bool becameLeader = target.LeaderClanId == playerClan.StringId;
                RoundtableDiagnostics.LogError(becameLeader
                    ? $"[派系] 玩家加入以 {leaderBefore} 为首的派系，并凭影响力成为新首领"
                    : $"[派系] 玩家加入以 {leaderBefore} 为首的派系");
                RoundtableDiagnostics.Notify(Localizer.Get(becameLeader
                    ? "notify_faction_player_join_leader"
                    : "notify_faction_player_join", leaderBefore));
                return true;
            }

            var leader = playerClan.Influence >= other.Influence ? playerClan : other;
            var junior = leader == playerClan ? other : playerClan;
            state.Factions.Add(new ClanFaction
            {
                LeaderClanId = leader.StringId,
                MemberClanIds = new List<string> { leader.StringId, junior.StringId },
                StartDay = CurrentDay,
            });
            RoundtableDiagnostics.LogError($"[派系] 玩家与 {other.Name} 结为新派系，以 {leader.Name} 为首");
            RoundtableDiagnostics.Notify(Localizer.Get(leader == playerClan
                ? "notify_faction_player_form_self_leader"
                : "notify_faction_player_form_other_leader", other.Name));
            return true;
        }

        /// <summary>
        /// 贵族对国政的基线满意度（蓝图 §4.1 第二步公式）：
        /// 支持度 = 本我指数×本我权重 + 自我指数×自我权重 + 超我指数×超我权重。
        /// 它衡量"愿不愿意跟国家干"；对具体草案还要再乘一层性格契合度（见 DraftGenerator）。
        /// </summary>
        public static float CalculateClanSupport(KingdomState state, Clan clan)
        {
            if (clan.Leader == null) return 0f;

            var w = GetClanTraitWeights(clan);
            return Clamp0To100(state.IdIndex * w.Id + state.EgoIndex * w.Ego + state.SuperEgoIndex * w.Super);
        }

        /// <summary>
        /// 特质等级 [-2,2] 归一化到 [0,1]。
        /// 直接接收等级值而非 TraitObject：该类型的命名空间在 1.5.2 中未能确认，
        /// 传值可以完全绕开对它的引用，语义不变。
        /// </summary>
        private static float NormalizeTraitLevel(int traitLevel)
            => Clamp0To1((traitLevel + 2) / 4f);

        #endregion

        #region 君主训示（2026-09-13 立）

        // 缘起：玩家是君主，三条政治动作却全不可用——缔结私盟要和平（他常年作战）、
        // 组建派系**永久不可**（君主不结党）、解除盟约要有盟可解（他从没结成过）。
        // 于是点开界面只能看，什么也做不了。
        //
        // 定案（用户 2026-09-13）：开战就安心打仗，结党营私留到和平时期；
        // 君主**能看、能给派系老大递句话**就够了——"你们这一派多拉些军团打一打"、
        // "你们这个派系该多守守本土"。故本段只做「训示」，不开战时的口子。

        /// <summary>训示的有效期（游戏日）。到期自然失效，君主需重申——免得一次点击定终身。</summary>
        public const int DirectiveDurationDays = 90;

        /// <summary>
        /// 首领愿意领命所需的关系门槛。
        /// 训示是「建议」而非「命令」：交情不够，对方**婉拒**——于是"君主能否号令朝堂"
        /// 落回平日的人情经营，而不是一个按下必成的按钮。
        /// </summary>
        public const int DirectiveObeyRelation = 10;

        /// <summary>倾向调剂的持续小时数。超时后游戏自身的判断自动接管，故每日需重新下发。</summary>
        private const float DirectiveInitiativeHours = 30f;

        /// <summary>主动出击的倾向：高进攻、低规避。</summary>
        private const float AggressiveAttackInitiative = 2f;
        private const float AggressiveAvoidInitiative = 0.5f;

        /// <summary>固守本土的倾向：低进攻、高规避。</summary>
        private const float DefensiveAttackInitiative = 0.5f;
        private const float DefensiveAvoidInitiative = 2f;

        /// <summary>训示的名称。界面与日志共用这一份，避免两处各写一套说法。</summary>
        public static string DirectiveName(FactionDirective directive)
        {
            switch (directive)
            {
                case FactionDirective.Aggressive: return Localizer.Get("directive_aggressive");
                case FactionDirective.Defensive: return Localizer.Get("directive_defensive");
                default: return Localizer.Get("directive_none");
            }
        }

        /// <summary>该派系**当前仍然有效**的训示（没下过、或已过期，都返回 None）。</summary>
        public static FactionDirective ActiveDirective(ClanFaction faction)
        {
            if (faction == null || faction.Directive <= 0) return FactionDirective.None;
            if (CurrentDay - faction.DirectiveDay >= DirectiveDurationDays) return FactionDirective.None;
            return (FactionDirective)faction.Directive;
        }

        /// <summary>训示剩余天数；无训示返回 0。</summary>
        public static int DirectiveRemainingDays(ClanFaction faction)
        {
            if (ActiveDirective(faction) == FactionDirective.None) return 0;
            int left = DirectiveDurationDays - (CurrentDay - faction.DirectiveDay);
            return left > 0 ? left : 0;
        }

        /// <summary>
        /// 玩家（君主）能否训示派系；能则返回 null，否则返回原因。
        /// 与其余玩家动作同规：**一级动作行的置灰依据，就是执行时的判据**。
        /// </summary>
        public static string PlayerDirectiveActionBlockReason(Kingdom kingdom, KingdomState state)
        {
            var playerClan = Clan.PlayerClan;
            if (kingdom == null || state == null || playerClan?.Leader == null)
                return Localizer.Get("politics_block_no_data");
            if (playerClan != kingdom.RulingClan)
                return Localizer.Get("politics_block_directive_not_ruler");
            if ((state.Factions?.Count ?? 0) == 0)
                return Localizer.Get("politics_block_directive_no_faction");
            return null;
        }

        /// <summary>君主向某派系下达训示；返回是否被接受（首领婉拒时为 false）。</summary>
        public static bool PlayerIssueDirective(Kingdom kingdom, KingdomState state,
            ClanFaction faction, FactionDirective directive)
        {
            string block = PlayerDirectiveActionBlockReason(kingdom, state);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_block", block));
                RoundtableDiagnostics.LogError($"[训示] 玩家训示未成：{block}");
                return false;
            }
            if (faction == null || directive == FactionDirective.None) return false;

            var playerClan = Clan.PlayerClan;
            var leaderClan = Clan.All.FirstOrDefault(c => c?.StringId == faction.LeaderClanId);
            if (leaderClan?.Leader == null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_no_leader"));
                RoundtableDiagnostics.LogError($"[训示] 玩家训示失败：首领 {faction.LeaderClanId} 已无族长");
                return false;
            }

            string leaderName = ClanNameById(faction.LeaderClanId);
            string directiveName = DirectiveName(directive);
            int relation = playerClan.GetRelationWithClan(leaderClan);

            if (relation < DirectiveObeyRelation)
            {
                // 不听。这是「建议」的固有代价，也正是这个动作的性子所在。
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_declined",
                    leaderName, directiveName, relation));
                RoundtableDiagnostics.LogError(
                    $"[训示] 玩家训示 {leaderName} 一派「{directiveName}」被婉拒："
                    + $"关系 {relation} < {DirectiveObeyRelation}");
                return false;
            }

            faction.Directive = (int)directive;
            faction.DirectiveDay = CurrentDay;

            // 真刀真枪的调度只在此刻做一次；日常维护只用柔和的倾向调剂（见 UpdateDirectives）
            int moved = ApplyDirective(kingdom, faction, directive, true);

            RoundtableDiagnostics.LogError(
                $"[训示] 玩家令 {leaderName} 一派「{directiveName}」（关系 {relation}）："
                + $"当场调度 {moved} 支部队，有效 {DirectiveDurationDays} 日");
            RoundtableDiagnostics.Notify(Localizer.Get(moved > 0
                ? "notify_directive_obey_moved"
                : "notify_directive_obey", leaderName, directiveName, moved));
            return true;
        }

        /// <summary>君主收回对某派系的训示，任其自行其是。</summary>
        public static bool PlayerRevokeDirective(Kingdom kingdom, KingdomState state, ClanFaction faction)
        {
            string block = PlayerDirectiveActionBlockReason(kingdom, state);
            if (block != null)
            {
                RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_block", block));
                return false;
            }
            if (faction == null) return false;

            string leaderName = ClanNameById(faction.LeaderClanId);
            string was = DirectiveName(ActiveDirective(faction));
            faction.Directive = 0;
            faction.DirectiveDay = 0;

            RoundtableDiagnostics.LogError($"[训示] 玩家收回对 {leaderName} 一派的训示（原为「{was}」）");
            RoundtableDiagnostics.Notify(Localizer.Get("notify_directive_revoked", leaderName, was));
            return true;
        }

        /// <summary>
        /// 每日维护训示（挂在 <see cref="StateManager.DailyUpdate"/>，紧随 UpdateFactions 之后）。
        ///
        /// **为什么不每天重下军令**：行军令会打断部队手上正在做的事，日日重下就是日日打断——
        /// 本国刚修过"退出→加入"的日日空转（见 CHANGELOG 2026-09-12），同类教训不犯第二次。
        /// 故这里只做一件事：用 <c>MobilePartyAi.SetInitiative</c> 这味**自带复位**的柔和调剂
        /// 给派内部队加一点攻守倾向（超时后游戏自身的判断自动接管）；
        /// 真刀真枪的调度只在下达的那一刻做一次。
        /// </summary>
        public static void UpdateDirectives(Kingdom kingdom, KingdomState state)
        {
            if (kingdom == null || state?.Factions == null) return;

            for (int i = 0; i < state.Factions.Count; i++)
            {
                var faction = state.Factions[i];
                if (faction == null) continue;

                var active = ActiveDirective(faction);
                if (active == FactionDirective.None)
                {
                    if (faction.Directive > 0)
                    {
                        // 刚过期：清掉标记并留痕——玩家该知道训示不再生效了
                        RoundtableDiagnostics.LogError(
                            $"[训示] 对 {ClanNameById(faction.LeaderClanId)} 一派的训示已满 "
                            + $"{DirectiveDurationDays} 日，自然失效");
                        faction.Directive = 0;
                        faction.DirectiveDay = 0;
                    }

                    // ── **⑥ AI 训示**（**2026-09-27 派系立场体系**；**2026-09-29 转正·常开**）──
                    //   非玩家统治的国家里，AI 派系**按自己的军事立场自主行事**：主战派下「主动出击」、
                    //   守成派下「固守本土」（与 `PlayerIssueDirective` 用**同一套落地逻辑**，只是没有"婉拒"）。
                    //   ⇒ 这才让"**派系能指挥部队**"在 AI 世界里真正发生——此前全量日志里 `[训示]` **只有 2 行**
                    //     （且都是玩家当君主时点的），派系最强的这条影响实际上一场空。
                    if (!RoundtableEngine.IsPlayerRuler(kingdom)
                        && faction.LeaderClanId != Clan.PlayerClan?.StringId
                        && faction.StanceMil != 0)
                    {
                        var auto = faction.StanceMil > 0
                            ? FactionDirective.Aggressive : FactionDirective.Defensive;
                        faction.Directive = (int)auto;
                        faction.DirectiveDay = CurrentDay;
                        int moved = ApplyDirective(kingdom, faction, auto, true);

                        RoundtableDiagnostics.LogError(
                            $"[训示] **AI 派系自主**：{ClanNameById(faction.LeaderClanId)} 一派"
                            + $"（{(faction.StanceMil > 0 ? "主战" : "守成")}立场）自行下达"
                            + $"「{DirectiveName(auto)}」，调度 {moved} 支部队，有效 {DirectiveDurationDays} 日");
                    }
                    continue;
                }

                try
                {
                    ApplyDirective(kingdom, faction, active, false);
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.Log(
                        $"[训示] 维护 {ClanNameById(faction.LeaderClanId)} 一派训示时出错：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 把训示落到派内各家族族长的部队上，返回被触及的部队数。
        ///
        /// <paramref name="issueOrders"/> 为 true 时才下**行军令**，且只在下达那一刻；
        /// 日常维护传 false，只调倾向、不碰行军。
        ///
        /// 三处不碰：玩家自己的队伍（不替玩家做主）、已在军团中的队伍（军团自有其调度，
        /// 插手只会把军团拆散）、以及没有族长带队的家族。
        /// </summary>
        private static int ApplyDirective(Kingdom kingdom, ClanFaction faction,
            FactionDirective directive, bool issueOrders)
        {
            if (faction?.MemberClanIds == null || directive == FactionDirective.None) return 0;

            bool aggressive = directive == FactionDirective.Aggressive;
            float attack = aggressive ? AggressiveAttackInitiative : DefensiveAttackInitiative;
            float avoid = aggressive ? AggressiveAvoidInitiative : DefensiveAvoidInitiative;

            int touched = 0;
            foreach (var memberId in faction.MemberClanIds)
            {
                var clan = Clan.All.FirstOrDefault(c => c?.StringId == memberId);
                var party = clan?.Leader?.PartyBelongedTo;
                if (party == null || party.IsMainParty || party.Army != null) continue;

                try
                {
                    party.Ai.SetInitiative(attack, avoid, DirectiveInitiativeHours);

                    // 只在对方**手上没活**的时候才下军令——免得把正在围城/守城的队伍拽走
                    bool idle = party.DefaultBehavior == AiBehavior.None
                                || party.DefaultBehavior == AiBehavior.Hold;
                    if (issueOrders && idle) IssueDirectiveOrder(kingdom, party, aggressive);

                    touched++;
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError($"[训示] {ClanNameById(memberId)} 的部队未能受领：{ex.GetType().Name}: {ex.Message}");
                }
            }
            return touched;
        }

        /// <summary>下发行军令：出击则扑向最近的敌国城池，固守则收回自家最近的封地。</summary>
        private static void IssueDirectiveOrder(Kingdom kingdom, MobileParty party, bool aggressive)
        {
            if (aggressive)
            {
                var target = NearestEnemySettlement(kingdom, party);
                if (target != null)
                    party.SetMoveBesiegeSettlement(target, MobileParty.NavigationType.Default);
            }
            else
            {
                var home = NearestOwnedSettlement(party);
                if (home != null)
                    party.SetMoveDefendSettlement(home, false, MobileParty.NavigationType.Default);
            }
        }

        /// <summary>本国交战方中离该队最近的城镇/城堡；无战事或无目标时返回 null。</summary>
        private static Settlement NearestEnemySettlement(Kingdom kingdom, MobileParty party)
        {
            Settlement best = null;
            float bestDistance = float.MaxValue;

            foreach (var settlement in Settlement.All)
            {
                if (settlement == null || (!settlement.IsTown && !settlement.IsCastle)) continue;

                var owner = settlement.OwnerClan?.Kingdom;
                if (owner == null || owner == kingdom || !kingdom.IsAtWarWith(owner)) continue;

                float distance = party.Position.Distance(settlement.Position);
                if (distance < bestDistance) { bestDistance = distance; best = settlement; }
            }
            return best;
        }

        /// <summary>该队所属家族离它最近的自家封地；没有封地时返回 null。</summary>
        private static Settlement NearestOwnedSettlement(MobileParty party)
        {
            var clan = party.ActualClan;
            if (clan?.Settlements == null) return null;

            Settlement best = null;
            float bestDistance = float.MaxValue;

            foreach (var settlement in clan.Settlements)
            {
                if (settlement == null) continue;

                float distance = party.Position.Distance(settlement.Position);
                if (distance < bestDistance) { bestDistance = distance; best = settlement; }
            }
            return best;
        }

        #endregion
    }
}
