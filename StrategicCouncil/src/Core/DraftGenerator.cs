using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;   // Vec2：候选目标按距离排序
using CalradiaRoundtable.Core.Settings;   // 提案影响力对冲比例等 MCM 设置
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// 战略草案生成与决议裁定（蓝图 §4.1 第二步、第三步）。
    ///
    /// 裁定模型（三者相乘，缺一不可）：
    ///   国情契合 = 国情权重 · 草案画像        —— 客观条件允不允许
    ///   贵族支持 = 按家族影响力加权的支持度   —— 贵族买不买账（含各自提案立场）
    ///   草案得分 = 国情契合 × 贵族支持
    /// 只取"国情允许且贵族买账"的草案；得分最高者成为决议，
    /// 若连最优草案都得不到足够支持，则视为议会分裂，退回内政建设。
    ///
    /// 提案：每个家族有各自的最优解（个人最优解），由其性格权重与草案画像的契合度决定。
    /// 提案既用于界面展示（蓝图 §4.1 第三步"显示关键领主提案摘要"），
    /// 也是玩家参与圆桌会议的方式——提出提案即等于押上自家影响力全力支持该方案。
    /// </summary>
    public static class DraftGenerator
    {
        /// <summary>
        /// 决议通过所需的加权支持度（0-100）。低于此值即判"议会分裂"，兜底为**建设**。
        /// 设计依据：蓝图 §4.1——"提案者押上全部影响力支持自己的提案，能否过关取决于提案者影响力够不够大"。
        /// 有正式提案（君主/贵族）时，提案家族对该档 support=100，其余家族按性格契合度背书（量级低），
        /// 故 PassedScore ≈ 20 + 80×提案家族影响力占比。
        ///
        /// 取值演进：50 → 25 → **12（2026-09-11）**。
        ///   · 50（早期）：实际要求统治家族影响力占比 &gt;0.375，多数王国达不到 → 进攻决议被否决回退建设，
        ///     这就是"AI 决议全是建设"的最初根因；
        ///   · 25：让提案能落地，但**高档位仍被静默枪毙**——实测库赛特国情指向大远征
        ///     （契合 0.412，全场最高），支持度却只有 15.3 ＜ 25，于是即便赢了打分也被判"议会分裂"、
        ///     兜底为建设。高档位支持度天然偏低（愿意陪打大仗的家族本就是少数），25 等于把它们全部否决。
        ///   · **12**：只有"国情强指向且支持度尚可"的档位才可能胜出并通过；
        ///     真正无人附议的草案（如巴旦尼亚支持度 10~11）仍会被否决退回建设，"议会分裂"语义未失。
        /// </summary>
        public const float PassThreshold = 12f;

        /// <summary>
        /// 各动员等级的"理想指数画像"（本我, 自我, 超我）——"什么样的国情适合这个战略"。
        /// 例：大远征需要天命（超我 0.65）与贵族追随，穷兵黩武而不得人心者打不起来；
        ///     骚扰由本我主导（0.55），是关系恶化、情绪宣泄的产物；
        ///     建设/防御由自我主导，是实力不足或精于算计时的自保选择。
        /// </summary>
        private static readonly Dictionary<MobilizationLevel, IndexWeights> DraftNationalProfiles =
            new Dictionary<MobilizationLevel, IndexWeights>
            {
                { MobilizationLevel.Build,           IndexWeights.Normalize(0.15f, 0.55f, 0.30f) },
                { MobilizationLevel.Defend,          IndexWeights.Normalize(0.25f, 0.50f, 0.25f) },
                { MobilizationLevel.Harass,          IndexWeights.Normalize(0.55f, 0.30f, 0.15f) },
                { MobilizationLevel.Raid,            IndexWeights.Normalize(0.30f, 0.55f, 0.15f) },
                { MobilizationLevel.Expedition,      IndexWeights.Normalize(0.25f, 0.25f, 0.50f) },
                { MobilizationLevel.GreatExpedition, IndexWeights.Normalize(0.15f, 0.20f, 0.65f) },
            };

        /// <summary>
        /// 各动员等级的"理想**五特质**画像"（变更案 v1.5.0）——**领主决策线**专用，
        /// 回答"什么样的性格倾向这个战略"，是 <see cref="DraftNationalProfiles"/> 的对偶：
        ///   前者的对偶是**国情**（国家有多少本我/自我/超我），
        ///   本表的对偶是**性格**（族长有多少勇武/算计/荣誉/仁慈/慷慨）。
        ///
        /// **为什么不复用上面那张 3 维表**：3 维表把 Honor/Mercy/Generosity 压成一个标量"超我"，
        /// 本表把三者拉开——例如大远征重名节(Honor .30)而慷慨最低(.15)、各进攻档三者俱低(.05)，
        /// 这在 3 维表里**根本表达不出来**（远征与大远征的差别只剩"超我"这一个数）。
        ///
        /// **与旧表的口径关系**：每行按原 3 维表的"超我"总量分摊到 Honor/Mercy/Generosity，
        /// 故两条轨的**总体倾向保持一致**，差别只在三支之间的分配——便于对照"升维到底改变了什么"。
        /// 五项之和均为 1（与国情表同口径），与归一化画像的点积落在 [0,1]、中性值为 1/5。
        ///
        /// 数值为 v0 初值（变更案 §4.3），可按实机观感调整；调数值不改变结构。
        /// </summary>
        private static readonly Dictionary<MobilizationLevel, TraitProfile> DraftTraitProfiles =
            new Dictionary<MobilizationLevel, TraitProfile>
            {
                { MobilizationLevel.Build,           TraitProfile.Normalize(0.15f, 0.55f, 0.10f, 0.10f, 0.10f) },
                { MobilizationLevel.Defend,          TraitProfile.Normalize(0.25f, 0.50f, 0.10f, 0.10f, 0.05f) },
                { MobilizationLevel.Harass,          TraitProfile.Normalize(0.55f, 0.30f, 0.05f, 0.05f, 0.05f) },
                { MobilizationLevel.Raid,            TraitProfile.Normalize(0.30f, 0.55f, 0.05f, 0.05f, 0.05f) },
                { MobilizationLevel.Expedition,      TraitProfile.Normalize(0.25f, 0.25f, 0.25f, 0.15f, 0.10f) },
                { MobilizationLevel.GreatExpedition, TraitProfile.Normalize(0.15f, 0.20f, 0.30f, 0.20f, 0.15f) },
            };

        /// <summary>
        /// 无提案介入时的常规裁定：国情 × 各族按性格推算的支持度。
        /// ⚠️ **2026-09-30（用户口径）**：AI 也要"自选目标"——常规裁定（无提案）由**统治家族**
        /// 点名目标，与玩家路径**完全对称**（谁的主张被采纳，就用谁点名的目标）。
        /// </summary>
        public static StrategicResolution GenerateResolution(Kingdom kingdom, KingdomState state)
        {
            var resolution = Adjudicate(kingdom, state, null);
            ApplyAiNamedTargets(kingdom, state, resolution);
            return resolution;
        }

        /// <summary>
        /// 有家族正式提出提案时的裁定：提案家族对该草案押上全部影响力（支持度拉满），
        /// 其余家族仍按性格与国情推算。提案能否过关，取决于提案者的影响力够不够大。
        /// ⚠️ **2026-09-30**：AI 提案者的目标同样由"提议那一方"点名（AI 王国里即统治家族）。
        /// </summary>
        public static StrategicResolution GenerateResolutionWithProposal(
            Kingdom kingdom, KingdomState state, Clan proposer, MobilizationLevel proposal)
        {
            var resolution = Adjudicate(kingdom, state,
                proposer != null ? new Dictionary<Clan, MobilizationLevel> { [proposer] = proposal } : null);
            // 采纳的是提案者那一档 ⇒ 用**提案者**（AI = 统治家族）点的目标；
            // 未被采纳时同样由 AI 自选（仍是"AI 点名"，不再只塞一个"最弱敌国"）。
            ApplyAiNamedTargets(kingdom, state, resolution);
            return resolution;
        }

        /// <summary>
        /// AI 侧"点名目标"的统一出口（**2026-09-30**）：进攻性决议由 AI **自己**挑目标国与据点。
        /// 玩家路径不经过这里（玩家在界面上点名，两条路最终都汇入 `ApplyNamedTargets`）。
        /// </summary>
        private static void ApplyAiNamedTargets(
            Kingdom kingdom, KingdomState state, StrategicResolution resolution)
        {
            if (resolution == null || kingdom == null || !IsOffensive(resolution.Level)) return;
            var targets = PickAiTargets(kingdom, state, resolution.Level, out var targetKingdom);
            ApplyNamedTargets(resolution, kingdom, state, targets, targetKingdom);
        }

        /// <summary>
        /// 君主提案 + 玩家（封臣）提案同时参与裁定：两者各自押上家族影响力，最终按
        /// "国情契合 × 加权支持"竞争出决议。封臣只能提案、不能决定——决定权仍在君主
        /// （君主的统治家族影响力通常主导结果，但玩家的影响力也会左右支持度）。
        ///
        /// ⚠️ **2026-09-30（用户口径）**：封臣**也可以点名目标**了（此前只有君主能点名，
        /// 封臣连选择权都没有）。点名只在"**最终采纳的正是玩家提的那一档**"时生效；
        /// 若裁定采纳的是君主/议会主张，玩家点名的目标**不采用**（仍由 AI 按类型自选），
        /// 保证"目标只服务于被采纳的战略"，不越权替决议改世界。
        /// </summary>
        public static StrategicResolution GenerateResolutionWithPlayerProposal(
            Kingdom kingdom, KingdomState state,
            Clan monarch, MobilizationLevel monarchProposal,
            Clan playerClan, MobilizationLevel playerProposal, List<Clan> lobbiedClans = null,
            List<Settlement> playerTargets = null, Kingdom playerTargetKingdom = null)
        {
            var proposals = new Dictionary<Clan, MobilizationLevel>();
            if (monarch != null) proposals[monarch] = monarchProposal;
            if (playerClan != null) proposals[playerClan] = playerProposal;
            // 游说拉票（变更案 §3，P3）：被游说的家族倒向玩家提案
            if (lobbiedClans != null)
                foreach (var c in lobbiedClans) if (c != null) proposals[c] = playerProposal;
            var resolution = Adjudicate(kingdom, state, proposals);

            // 采纳了玩家主张 ⇒ 并入玩家点名的目标；否则**由 AI（统治家族）自己点名**
            //（**2026-09-30**：AI 也享有自选目标的权利，不再只塞一个"最弱敌国"）。
            // 留痕由调用方（`RoundtableUI.FinalizeResolution`）负责——本模块是纯函数，不写日志（§五红线）。
            if (resolution != null && resolution.Level == playerProposal)
                ApplyNamedTargets(resolution, kingdom, state, playerTargets, playerTargetKingdom);
            else
                ApplyAiNamedTargets(kingdom, state, resolution);

            return resolution;
        }

        /// <summary>
        /// 君主玩家在界面上选定的提案：直接采用所选等级作为决议（玩家即君主，已明确决断，
        /// 不再被全局重打分覆盖），仅做可行性兜底与贵族支持度统计用于展示。
        ///
        /// <paramref name="targetSettlements"/> 为玩家第二阶段点名的具体据点（**可多选**，可为空）：
        ///   - 非空：矛头锁定这些据点（**全部达成**才算完成既定任务），目标国以**首个**据点所属国为准（保证决议与宣战对象一致）；
        ///   - 为空：退化为按等级自动选定最弱敌国，由 AI 按"矛头类型"自行挑具体目标（既有行为）。
        /// ⚠️ 2026-09-28：形参由"**单个**据点"扩为**列表**（用户口径"**单一多选**"）。
        /// </summary>
        public static StrategicResolution GeneratePlayerResolution(
            Kingdom kingdom, KingdomState state, Clan proposer, MobilizationLevel level,
            List<Settlement> targetSettlements = null, Kingdom targetKingdom = null, List<Clan> lobbiedClans = null)
        {
            if (!IsFeasible(kingdom, state, level)) level = MobilizationLevel.Build;

            var resolution = new StrategicResolution { Level = level };

            if (IsOffensive(level))
            {
                // 大远征由玩家直接选定远征哪一国（targetKingdom）；其余档点名具体据点（以据点所属国为准）。
                // **2026-09-30**：这段并入 `ApplyNamedTargets`（**单一数据源**），与封臣裁决路径共用。
                ApplyNamedTargets(resolution, kingdom, state, targetSettlements, targetKingdom);
            }

            var proposals = proposer != null
                ? new Dictionary<Clan, MobilizationLevel> { [proposer] = level }
                : new Dictionary<Clan, MobilizationLevel>();
            // 游说拉票（变更案 §3，P3）：被游说的家族对该档支持度拉满，等同押上影响力附议
            if (lobbiedClans != null)
                foreach (var c in lobbiedClans) if (c != null) proposals[c] = level;

            resolution.ClanSupport = BuildClanSupport(kingdom, state, level, proposals);
            resolution.PassedScore = RecalculatePassedScore(kingdom, resolution);
            return resolution;
        }

        /// <summary>
        /// 把玩家点名的目标并入决议（**单一数据源**：君主直采路径 `GeneratePlayerResolution`
        /// 与封臣裁决路径 `GenerateResolutionWithPlayerProposal` 共用，避免两处各写一份而漂移）。
        ///
        /// 口径：
        ///   · 据点列表**非空** ⇒ 锁这些据点（**全部达成**才算完成既定任务，用户口径"单一多选"），
        ///     矛头国以**首个**点名据点所属国为准（保证"决议 ≠ 宣战对象"的矛盾不出现）；
        ///   · 据点为空 ⇒ 退回 `targetKingdom`（大远征）／最弱敌国（既有行为）。
        /// ⚠️ 记录"采用时矛头是否已是敌国"：和平期备战的矛头并非敌国，据此与战时决议区分，
        ///     见 `RoundtableEngine.IsResolutionTargetLost`（否则备战决议每 3 天被误判为"战线失效"重开会）。
        /// </summary>
        private static void ApplyNamedTargets(
            StrategicResolution resolution, Kingdom kingdom, KingdomState state,
            List<Settlement> targetSettlements, Kingdom targetKingdom)
        {
            if (resolution == null || !IsOffensive(resolution.Level)) return;

            var picked = (targetSettlements ?? new List<Settlement>()).Where(s => s != null).ToList();
            if (picked.Count > 0)
            {
                resolution.TargetSettlements.Clear();
                resolution.TargetSettlements.AddRange(picked);
                resolution.TargetKingdom = picked[0].MapFaction as Kingdom
                                           ?? targetKingdom ?? FindWeakestEnemy(kingdom, state);
            }
            else
            {
                resolution.TargetKingdom = targetKingdom ?? FindWeakestEnemy(kingdom, state);
            }

            resolution.TargetWasEnemy = resolution.TargetKingdom != null
                                        && kingdom.IsAtWarWith(resolution.TargetKingdom);
        }

        /// <summary>
        /// 核心裁定：遍历候选草案，按"国情契合 × 加权支持"打分取最优；
        /// 最优草案支持度不足则判定议会分裂，退回内政建设。
        /// </summary>
        private static StrategicResolution Adjudicate(
            Kingdom kingdom, KingdomState state, Dictionary<Clan, MobilizationLevel> proposals)
        {
            // 放大国情离差：否则三项都挤在 1/3 附近、与任何画像点积都 ≈ 1/3，
            // "国情契合"形同虚设，裁定的 argmax 只剩支持度这一维（见 IndexWeights.Spread）
            var nationalWeights = IndexWeights
                .Normalize(state.IdIndex, state.EgoIndex, state.SuperEgoIndex)
                .Spread(DecisionSpreadFactor);
            bool hasEnemy = FindWeakestEnemy(kingdom, state) != null;
            // 国家行为规则（变更案 §5）：该国不可选的档位直接排除（如巴旦尼亚不制定进攻性战略）
            var available = GetAvailableResolutions(kingdom);

            // 诊断：族长性格占比到底拉不拉得开（用户点名要这一项，见 LogClanTraitProfile）
            LogClanTraitProfile(kingdom);

            StrategicResolution best = null;
            float bestScore = -1f;

            foreach (var profile in DraftNationalProfiles)
            {
                // 无交战国时，任何进攻性草案都不具备可行性
                if (IsOffensive(profile.Key) && !hasEnemy) continue;
                if (!available.Contains(profile.Key)) continue;

                float nationalFit = nationalWeights.Dot(profile.Value);

                var targetEnemy = IsOffensive(profile.Key) ? FindWeakestEnemy(kingdom, state) : null;
                var resolution = new StrategicResolution
                {
                    Level = profile.Key,
                    TargetKingdom = targetEnemy,
                    // 自动裁定只认"当前交战的敌国"（FindWeakestEnemy 和平期返回 null），故此值恒为 true；
                    // 显式写出是为了与玩家提案路径（GeneratePlayerResolution）同口径，避免两处漂移。
                    TargetWasEnemy = targetEnemy != null && kingdom.IsAtWarWith(targetEnemy)
                };
                resolution.ClanSupport = BuildClanSupport(kingdom, state, profile.Key, proposals);
                resolution.PassedScore = RecalculatePassedScore(kingdom, resolution);

                // 国情允许 × 贵族买账：两者缺一，战略都落不了地。
                //
                // 2026-09-11 修正：国情改为**指数**参与（此前线性相乘，等于没参与）。
                // 实测支持度跨度 7~49（约 7 倍）、国情契合仅 0.25~0.41（约 1.6 倍），
                // 线性相乘下支持度完全支配结果——库赛特国情明明指向大远征（契合 0.412 vs 骚扰 0.321），
                // 却因支持度 15.3 vs 49.4 而落选，"国情参与定档"形同虚设。
                // 以中性契合 1/3 为基准取幂后：国情真正成为"定哪一档"的主导，支持度退为"能否落地"的门槛。
                // 指数由 MCM「国情参与定档」控制（knob/50）：0＝不参与（回到线性），200（默认）＝4 次幂。
                float fitRatio = nationalFit / (DecisionModule.NeutralBase);
                float fitWeighted = FitPower <= 0f ? 1f : (float)System.Math.Pow(fitRatio, FitPower);
                float score = fitWeighted * (resolution.PassedScore / 100f);

                // 诊断（2026-09-10）：把每个候选档的"国情契合 / 贵族支持 / 总分"都摊开。
                // "AI 为何从不提远征"此前只能靠猜——必须看清究竟是契合度输给建设，
                // 还是支持度把高档位拖死，否则调参等于蒙眼射击。
                RoundtableDiagnostics.Log(
                    $"[裁定] {kingdom.Name} {profile.Key}：契合 {nationalFit:F3}"
                    + $" 支持 {resolution.PassedScore:F1} → 分 {score:F3}");

                if (score > bestScore)
                {
                    bestScore = score;
                    best = resolution;
                }
            }

            // 最优草案也得不到足够支持：议会分裂，谁也说服不了谁。
            // 2026-09-11：阈值改由**政体**给出——专制最低(8，君主说了算)、议院最高(20，元老院难达成共识)。
            // 全局默认值仍取 PassThreshold 常量（未启用政体时行为不变）。
            float passThreshold = RoundtableEngine.GetGovernment(kingdom).PassThreshold;
            if (passThreshold <= 0f) passThreshold = PassThreshold;

            if (best == null || best.PassedScore < passThreshold)
            {
                return BuildFallbackResolution(best != null ? best.PassedScore : 0f);
            }

            return best;
        }

        /// <summary>
        /// 诊断（2026-09-10，用户点名要这一项）：把**各族族长的性格占比**与其"个人最优档"摊开。
        ///
        /// 用户的怀疑切中要害："AI 从不提远征"若只是调调极端度就能解决，早该见效。
        /// 更可能是**族长性格本身就没拉开**——归一化后各族权重都接近 (1/3,1/3,1/3)，
        /// 于是个人最优档清一色建设/防御，压根没人会去提远征；
        /// 此时无论把极端度调到多高，都只是把一堆同样的人放大成另一堆同样的人，治标不治本。
        /// 本方法打出"各族权重 + 个人最优档 + 全国分布"，让这件事可被**直接读到**而非推断。
        /// </summary>
        private static void LogClanTraitProfile(Kingdom kingdom)
        {
            if (kingdom?.Clans == null) return;

            // **2026-09-28 转正（统一）**：原「五特质画像（实验）」开关、`useTraitProfile` 判据与
            // "五维 / 三维"两分支**一并删除** ⇒ 诊断与判定同口径，都按**五特质**画像打分
            //（原三维轨的 `w.Id/Ego/Super` 与「三维→…」对照项已不存在——路只剩一条，对照项只会误导）。
            var counts = new Dictionary<MobilizationLevel, int>();
            var samples = new List<string>();
            // 「画像唯一数」的取证数据：原始档位向量与其去重集合
            var rawVectors = new List<string>();
            var distinctRaw = new HashSet<string>();

            foreach (var clan in kingdom.Clans)
            {
                MobilizationLevel best;
                string sample;

                var p = RoundtableEngine.GetClanTraitProfile(clan).Spread(DecisionSpreadFactor);
                best = DecisionModule.PickBest(p, DraftTraitProfiles.Keys, k => DraftTraitProfiles[k],
                    MobilizationLevel.Build, out _);

                // 埋点（变更案 §7.2「画像唯一数」）：记**原始档位向量**（而非归一化画像）。
                // 归一化要除以五维总和，(2,2,0,0,0) 与 (0,0,-1,-1,-1) 会碰撞成同一画像，
                // 按归一化值去重会把"相对偏好相同"误报成"性格不同"（变更案 §4.2 警示）。
                string raw = RoundtableEngine.GetClanRawTraitText(clan);
                rawVectors.Add($"{clan.Name}({raw})");
                distinctRaw.Add(raw);

                sample = $"{clan.Name}({p.Valor:F2}/{p.Calculating:F2}/{p.Honor:F2}/{p.Mercy:F2}/{p.Generosity:F2})→{best}";

                counts.TryGetValue(best, out int c);
                counts[best] = c + 1;

                // 只取前几家做样本，避免刷屏；权重为各维的归一化占比
                if (samples.Count < 6) samples.Add(sample);
            }

            string dist = string.Join(" ", counts.Select(kv => $"{kv.Key}×{kv.Value}"));
            RoundtableDiagnostics.Log($"[族性] {kingdom.Name} 各族个人最优档分布：{dist}");
            RoundtableDiagnostics.Log($"[族性] {kingdom.Name} 权重样本"
                                      + $"（勇武/算计/荣誉/仁慈/慷慨 → 最优档）："
                                      + string.Join(" | ", samples));

            // 「画像唯一数」：性格颗粒度的**首要读数**（变更案 §7.2 指标一）——2026-09-28 转正后**常写**
            //（原先"只在五维轨写、关态须逐行一致"的约束随开关一起消失）。
            RoundtableDiagnostics.Log(
                $"[族性] {kingdom.Name} 画像唯一数={distinctRaw.Count}/{rawVectors.Count}"
                + $"，原始档位向量（勇/算/荣/仁/慷）：{string.Join(" | ", rawVectors)}");
        }

        /// <summary>提案者的仇敌：支持度打此折扣——政见之外还有私怨。</summary>
        private const float RivalSupportPenalty = 0.6f;

        // ⚠️ **2026-09-27 删除两个死常量**（实现漂移收口）：`PactSupportBonus = 1.25f` 与
        //    `FactionSupportBonus = 1.3f` —— 全仓**无人引用**，真正生效的是**政体表**
        //    `GovernmentType.PactBonus` / `FactionBonus`（见下方 `value *= gov.PactBonus` /
        //    `value *= gov.FactionBonus`）。留着它们就是"**假单一数据源**"陷阱：
        //    有人改这里的数、行为却毫无变化（与 `RoundtableConstants` 那条同类）。
        //    ⇒ 私盟 ／ 派系的背书加成**只认政体表一处**（默认 1.25 / 1.30；联邦 1.40 / 1.50）。

        /// <summary>
        /// 联邦专属：既非盟友也非同派的"孤家寡人"支持度打折。
        /// 城邦联邦靠人脉集结票数，谁也不搭理的家族几乎说不上话（见 GovernmentTypes.Federation）。
        /// </summary>
        private const float UnalignedSupportPenalty = 0.5f;

        /// <summary>
        /// 汇总各家族对某草案的支持度。
        /// 提案家族（君主/封臣均可）例外：它押上全部影响力支持自己的提案（100），
        /// 对其他草案则为 0——这就是"提案"与"附议"的区别；未提案家族按性格与国情被动推算。
        /// </summary>
        private static Dictionary<string, float> BuildClanSupport(
            Kingdom kingdom, KingdomState state, MobilizationLevel level,
            Dictionary<Clan, MobilizationLevel> proposals)
        {
            var support = new Dictionary<string, float>();
            // 提案者及其立场决定了"谁跟谁过不去"
            var proposer = proposals != null && proposals.Count > 0
                ? proposals.Keys.FirstOrDefault()
                : null;

            // 政体（2026-09-11 重磅更新）：它决定这个国家**怎么议事**——
            // 提案者自持多少、私盟/同派值多少、孤家寡人在联邦里如何被稀释。
            // 修正值全部取自 GovernmentProfile（单一数据源），此处不得另写常量。
            var gov = RoundtableEngine.GetGovernment(kingdom);

            foreach (var clan in kingdom.Clans)
            {
                float value = proposals != null && proposals.TryGetValue(clan, out var proposedLevel)
                    ? (level == proposedLevel ? gov.ProposerSupport : 0f)
                    : CalculateClanSupportForDraft(state, clan, level);

                // 政治不只看国情：提案者的仇敌刻意唱反调，盟友则出面背书。
                // 提案者本人不受影响——自家提案总归是全力支持的。
                if (proposer != null && clan != proposer && value > 0f)
                {
                    if (RoundtableEngine.AreRivals(clan, proposer)) value *= RivalSupportPenalty;
                    // **派系立场兑现**（**2026-09-27 派系立场体系** · 开关默认关）：
                    //   加成不再看"**跟谁一伙**"，改看"**主张什么**" —— 投票者所在派系的**军事立场**
                    //   与**草案方向**（动员档位映射）的一致度：一致 ×1.5 / 中性 ×1.3 / 相悖 ×0.6（拍板 4）。
                    //   ⚠️ 无派或开关关着 ⇒ `TryDraftStanceBonus` 返回 false ⇒ 落到下面的既有分支，
                    //   于是**关态与无派者行为与旧版逐字一致**（双轨并行）。
                    else if (RoundtableEngine.TryDraftStanceBonus(state, clan, level, out float stanceMul))
                        value *= stanceMul;
                    else if (RoundtableEngine.SameFaction(state, clan, proposer)) value *= gov.FactionBonus;
                    else if (RoundtableEngine.HasPact(state, clan, proposer)) value *= gov.PactBonus;
                    // 联邦专属：既非盟友也非同派的"孤家寡人"说服力减半——联邦里人脉就是权力
                    else if (gov.UnalignedHalved) value *= UnalignedSupportPenalty;
                }

                support[clan.StringId] = value;
            }
            return support;
        }

        /// <summary>
        /// 按家族影响力加权计算通过分。
        /// 单独暴露，是因为玩家表态或提案后会改变某个家族的支持度，需要就地重算。
        /// </summary>
        public static float RecalculatePassedScore(Kingdom kingdom, StrategicResolution resolution)
        {
            float weightedSum = 0f;
            float influenceSum = 0f;

            // 政体（2026-09-11）：支持度聚合对影响力取**幂次 α**——
            // 议院 ^0.3 削平大族（近乎一人一票），寡头 ^1.4 放大（大族独大），
            // 专制 ^0.8 略削（君主一言九鼎，不容几个大族合起来压过君主）。
            var gov = RoundtableEngine.GetGovernment(kingdom);

            foreach (var clan in kingdom.Clans)
            {
                // 影响力即话语权：大贵族的一票远重于小家族；
                // 但"重多少"由政体决定（α≠1 时不再线性）。
                float raw = clan.Influence > 0f ? clan.Influence : 1f;
                float weight = gov.InfluencePower >= 0.999f && gov.InfluencePower <= 1.001f
                    ? raw
                    : (float)System.Math.Pow(raw, gov.InfluencePower);
                float support = resolution.ClanSupport.TryGetValue(clan.StringId, out float value) ? value : 0f;

                weightedSum += support * weight;
                influenceSum += weight;
            }

            return influenceSum > 0f ? weightedSum / influenceSum : 0f;
        }

        /// <summary>共识不足或被否决时的兜底决议：退回内政建设。</summary>
        public static StrategicResolution BuildFallbackResolution(float passedScore)
            => new StrategicResolution
            {
                Level = MobilizationLevel.Build,
                TargetKingdom = null,
                PassedScore = passedScore
            };

        /// <summary>
        /// 单个家族对某草案的支持度 = 对国政的基线满意度 × 该草案与家族性格的契合度。
        /// 两层缺一不可：国家再得人心，草案若与贵族本性相悖（如让仁慈者主推屠城式远征），他仍不支持。
        /// </summary>
        /// <summary>
        /// 国情参与定档的强度——**通道一：改变"各家族倾向支持谁"**（作用在贵族支持度上）。
        /// 由 MCM「国情参与定档」控制，**默认 200 → 2.0**（B2 时期写死 0.6，实测不足以压过"性格独裁"）。
        ///
        /// 渊源自 B2（2026-09-10）：旧行为下决议实由**势力最大的那一家族的固定性格**决定，
        /// 国情只影响支持度、不影响选哪一档——实测 69 场会议里远征 / 大远征 / 防御一次都没出现过，
        /// 而按国情算出的最优档却是大远征。这正是代码规范 §六禁止的"界面说一套、底层做一套"。
        ///
        /// 与 <see cref="FitPower"/>（通道二：裁定打分的指数）同源同旋钮、各管一段：
        /// 本值让"国情不合的档位"连贵族那关都过不去；FitPower 让"国情最合的档位"最终胜出。
        /// **两条都调高，国情才算真正参与定档**（只调一条都会被另一条抵消）。
        ///
        /// 调参：0＝关闭（回到旧行为）；200＝默认；400＝国情近乎独断（性格只作微调）。
        /// </summary>
        private static float NationalFitWeight
            => (RoundtableSettings.Instance?.NationalFitInfluence ?? 200) / 100f;

        /// <summary>
        /// 国情参与定档的**指数**（用于裁定打分）——**通道二：决定最终分高者**。
        /// 同一个 MCM 旋钮映射为 0~8 次幂（knob/50）：**默认 200 → 4 次幂**；0 ＝ 不参与
        /// （打分回到"支持度独裁"的线性相乘）。
        ///
        /// 取值演进：300（^6）→ **200（^4，2026-09-11）**。^6 时结果被推向"最契合的那一档"——
        /// 67 场实测中超我主导的王国直接落到**大远征**（3 次），中间档「远征」被完全挤掉（0 次）。
        /// 降到 ^4 让中间档也有机会胜出。
        /// </summary>
        private static float FitPower
            => (RoundtableSettings.Instance?.NationalFitInfluence ?? 200) / 50f;

        /// <summary>
        /// 该档位与当前国情（本我/自我/超我）的契合度：两个归一化向量的点积。
        /// 均值约 1/3（各分量之和均为 1 时点积的期望），故以 1/3 为中性基准。
        /// </summary>
        public static float NationalAlignment(KingdomState state, MobilizationLevel level)
        {
            if (state == null) return DecisionModule.NeutralBase;
            var w = IndexWeights.Normalize(state.IdIndex, state.EgoIndex, state.SuperEgoIndex);
            return w.Dot(DraftNationalProfiles[level]);
        }

        public static float CalculateClanSupportForDraft(KingdomState state, Clan clan, MobilizationLevel level)
        {
            float baseline = RoundtableEngine.CalculateClanSupport(state, clan);
            // 同裁定侧口径：放大性格离差，否则各族支持度几乎无差别，"谁支持什么"就失去信息量
            float alignment;

            // **2026-09-28 转正（统一）**：契合度一律用 **5 维五特质画像**（原三维 `Dot(DraftNationalProfiles…)`
            // 那条与开关判据一并删除）。
            //
            // 必须乘 TraitToSharedScale 换回旧尺度：5 维点积的中性值是 1/5、3 维是 1/3，
            // 不换算则整条支持度缩水到 0.6 倍，通过阈值（政体 8/12/20）被静默抬高、
            // 决议集体落选——那是未预期的副作用，不是差异化本身。换算只统一尺度，不改相对高低。
            alignment = DecisionModule.Score(
                            RoundtableEngine.GetClanTraitProfile(clan).Spread(DecisionSpreadFactor),
                            DraftTraitProfiles[level])
                        * DecisionModule.TraitToSharedScale;

            // B2：再乘一层"该档与国情的契合度"。以 1/3 为中性，高于者加成、低于者减成，
            // 幅度由 NationalFitWeight 控制；下限 0.2 避免把某一档彻底压死（失去多样性）。
            float fit = NationalAlignment(state, level);
            float multiplier = 1f + NationalFitWeight * (fit - DecisionModule.NeutralBase) * 3f;
            if (multiplier < 0.2f) multiplier = 0.2f;

            return baseline * alignment * multiplier;
        }

        /// <summary>
        /// **2026-09-30（用户口径）**：AI 也享有"自选目标"的权利——进攻性决议由 AI **自己点名**
        /// （目标国 ＋ 若干据点，**可多选**），不再由裁定方事后统一塞一个"最弱敌国"。
        /// 与玩家路径**完全对称**：谁的主张被采纳，就用谁点名的目标（见 `ApplyNamedTargets`）。
        ///
        /// 规则（确定、可解释、可验收）：
        ///   · 目标国：取候选中的**第一条**——`GetTargetCandidates` / `GetTargetKingdomCandidates`
        ///     已按"优先本次会议战线 → 其次交战国 → 离我方疆域重心由近及远"排好，与玩家在界面上看到的首条一致；
        ///   · 据点：**只点该目标国的**候选（保证"决议 ≈ 宣战对象"不矛盾），数量按档位递增
        ///     骚扰 1 / 袭击 2 / 远征 3（上限 <see cref="MaxAiTargets"/>）——这就是 AI 的"多选"；
        ///   · 大远征：矛头是"国家"，不点据点（与玩家选国屏同口径）。
        /// </summary>
        public const int MaxAiTargets = 3;

        public static List<Settlement> PickAiTargets(
            Kingdom kingdom, KingdomState state, MobilizationLevel level, out Kingdom targetKingdom)
        {
            targetKingdom = null;
            var picked = new List<Settlement>();
            if (kingdom == null || !IsOffensive(level)) return picked;

            if (level == MobilizationLevel.GreatExpedition)
            {
                var kc = GetTargetKingdomCandidates(kingdom, state);
                targetKingdom = kc.Count > 0 ? kc[0] : FindWeakestEnemy(kingdom, state);
                return picked;
            }

            // **族性接入（2026-09-30 用户口径：「首先要接入族性，要不多样性不行」）**——
            // 用**五特质画像** `GetClanTraitProfile`（与家族提案、国情倾向同属"领主决策线"，非国情线 3 维）：
            //   · **勇武 Valor** 高于中性 ⇒ 敢多线开战：**点更多处**（+1）；
            //   · **算计 Calculating** 高于中性 ⇒ 精算收束：**点更少处**（−1），且目标国改挑**最肥**的一个（见下）。
            // 档位基线保留（骚扰 1 / 袭击 2 / 远征 3），族性在其上做 ±1，夹在 [1, MaxAiTargets]。
            // ⇒ 同档次不同家族会点出不同数量/不同国家，多样性由此恢复（而不是所有 AI 一个样）。
            // **P2-4（2026-10-01 交叉审核）**：补上 `Spread(DecisionSpreadFactor)` 放大口径——
            // 决策线上**其余 10 处**取画像一律先 `.Spread(...)` 再与中性线比较（`RoundtableEngine.ClanPolitics`
            // 的立场票、`FiefAuctionEngine` 的授地/荣誉倾向、本类多处…）。本处漏乘 ⇒ 与中性线的偏离
            // 没被放大，**微小偏离就足以**触发 ±1 目标数（族性被"过敏化"，同档家族的点数差异过频）。
            var rulerTraits = RoundtableEngine.GetClanTraitProfile(kingdom?.RulingClan)
                .Spread(DecisionSpreadFactor);
            bool aggressive = rulerTraits.Valor > TraitProfile.Neutral;
            bool scheming = rulerTraits.Calculating > TraitProfile.Neutral;

            int want = level == MobilizationLevel.Expedition ? 3
                     : level == MobilizationLevel.Raid ? 2
                     : 1;                                   // 骚扰 → 村镇
            if (aggressive) want++;
            if (scheming) want--;
            if (want < 1) want = 1;
            if (want > MaxAiTargets) want = MaxAiTargets;

            var candidates = GetTargetCandidates(kingdom, state, level, 24);
            if (candidates.Count == 0)
            {
                targetKingdom = FindWeakestEnemy(kingdom, state);
                return picked;
            }

            // 目标国：默认取**最近**的（候选首条 ＝ 玩家在界面看到的第一条）；
            // **算计者**改为取候选里**领地最多**（最肥）的那一国——同分时保持"近者优先"的既有顺序（稳定、无随机）。
            var nearest = candidates[0].MapFaction as Kingdom;
            if (scheming)
            {
                var richest = candidates
                    .Select(s => s.MapFaction as Kingdom)
                    .Where(k => k != null)
                    .GroupBy(k => k)
                    .OrderByDescending(g => g.Key.Fiefs != null ? g.Key.Fiefs.Count : 0)
                    .Select(g => g.Key)
                    .FirstOrDefault();
                if (richest != null) nearest = richest;
            }
            targetKingdom = nearest ?? FindWeakestEnemy(kingdom, state);
            foreach (var s in candidates)
            {
                if (picked.Count >= want) break;
                if (targetKingdom != null && s.MapFaction != targetKingdom) continue;
                picked.Add(s);
            }
            if (picked.Count == 0) targetKingdom = FindWeakestEnemy(kingdom, state);
            return picked;
        }

        /// <summary>
        /// 某家族的"个人最优解"（蓝图 §4.1 第二步）：与其性格权重最契合的草案，即它要提出的提案。
        /// </summary>
        public static MobilizationLevel GetClanProposal(Kingdom kingdom, Clan clan)
        {
            // 和平期 / 战后只守不攻：跳过进攻档，家族提案自然落到建设或防御
            bool defensive = IsDefensiveMood(kingdom, RoundtableEngine.GetState(kingdom));
            // 2026-09-11 审核修正：候选必须收敛到**本国可选档位**内。
            // 此前不看 GetAvailableResolutions，君主可能提出本国根本不可选的档
            // （如 CanRaidVillages=false 的国家提"骚扰"）；Adjudicate 会跳过它 →
            // 提案被静默忽略、且因"未采纳"不收费，表现为**"提了等于没提"**（对玩家尤其困惑）。
            var available = kingdom != null ? GetAvailableResolutions(kingdom) : null;

            // 候选过滤是**业务规则**（战后只守不攻 / 本国战略文化不可选），故留在调用方；
            // 打分与选取交给决策模块（变更案 v1.3.0），与国情倾向、族性诊断同口径。
            // 两条轨**共用同一条过滤规则**（只写一遍），差别仅在打分用的画像不同——
            // 否则两条轨的"哪些档可选"会各自漂移（红线：单一数据源）。
            var candidates = DraftNationalProfiles.Keys.Where(Allowed);

            // **2026-09-28 转正（统一）**：只剩这一条路——按**五特质**画像在候选档里取最优
            //（原三维轨 `DraftNationalProfiles` 那条已删；⚠️ `Allowed` 过滤规则仍只写一遍：
            //  原先"两轨共用"是为了防口径漂移，现在一轨独用，规则本身一字未动）。
            var traitProfile = RoundtableEngine.GetClanTraitProfile(clan).Spread(DecisionSpreadFactor);
            return DecisionModule.PickBest(traitProfile, candidates, k => DraftTraitProfiles[k],
                MobilizationLevel.Build, out _);

            bool Allowed(MobilizationLevel k)
                => !(defensive && IsOffensive(k)) && (available == null || available.Contains(k));
        }

        /// <summary>
        /// 反对派家族：个人最优解（提案）不同于所提案等级的其他家族（不含玩家家族、无族长的家族）。
        /// 仅用于二次确认提示（列出谁反对）——**代价计算已移到 <see cref="ResolutionCost"/>**。
        /// </summary>
        public static List<Clan> GetOpposingClans(Kingdom kingdom, MobilizationLevel level)
        {
            var playerClan = Clan.PlayerClan;
            return kingdom.Clans
                .Where(c => c != playerClan && c.Leader != null && GetClanProposal(kingdom, c) != level)
                .ToList();
        }

        // 提案代价计算已移至 Core/ResolutionCost（按档位固定值 + 第纳尔替代，变更案 §3）。
        // 旧的「起手 100 + 反对派影响力之和 × 对冲比例」动态模型已废除，勿再使用。

        /// <summary>
        /// 关键领主提案摘要（蓝图 §4.1 第三步"显示关键领主提案摘要"）：
        /// 取影响力最大的若干家族，列出各自的主张。
        /// </summary>
        public static List<RoundtableProposal> BuildProposals(Kingdom kingdom, KingdomState state, int maxCount = 3)
        {
            var proposals = new List<RoundtableProposal>();

            var topClans = kingdom.Clans
                .OrderByDescending(c => c.Influence)
                .Take(maxCount);

            foreach (var clan in topClans)
            {
                var level = GetClanProposal(kingdom, clan);
                proposals.Add(new RoundtableProposal
                {
                    ClanId = clan.StringId,
                    Level = level,
                    TargetKingdom = IsOffensive(level) ? FindWeakestEnemy(kingdom, state) : null
                });
            }

            return proposals;
        }

        /// <summary>
        /// 目标选择：进攻性决议的用兵对象（三遍法，逐层退让）。
        ///
        /// 第一遍看 state.PreferredTargets（本次会议所针对的战线）：
        ///   为哪场战争开的会，矛头就指向哪场战争——因为跟北帝国开战才议事，
        ///   决议却把兵锋指向南帝国，玩家会觉得莫名其妙。
        /// 第二遍退回"已交战的敌国"里的最弱者（延续当前战争）；
        /// 第三遍是全境和平时取"任意其他王国"里的最弱者，作为战略假想敌。
        ///
        /// 注意第三遍的含义已变：改造后 MOD 不再自动宣战，和平期的目标只是"备战方向"，
        /// 它决定了备战投入与（经由外交层注入的）AI 扩张倾向，但打不打仍由玩家与原生外交决定。
        /// </summary>
        private static Kingdom FindWeakestEnemy(Kingdom kingdom, KingdomState state = null)
        {
            // 第一遍：本次会议所针对的战线（须仍处交战，已停战的战线不算）
            var preferred = PreferredEnemyKingdoms(kingdom, state);
            if (preferred.Count > 0) return WeakestOf(preferred);

            // 第二遍：已在交战的敌国
            var enemies = Kingdom.All
                .Where(k => k != kingdom && kingdom.IsAtWarWith(k))
                .ToList();
            if (enemies.Count > 0) return WeakestOf(enemies);

            // 第三遍：原为"全境和平 → 取任意他国最弱者作战略假想敌"。
            // 2026-09-10 改为**和平期不再指定对外目标**：假想敌会被 IsResolutionTargetLost
            // 误判成"战线失效"（双方本就没开战，!IsAtWarWith 恒为真），于是每过冷却就重开一次
            // 「战后重整会议」→ 会上又指定假想敌 → 自触发死循环。
            // 实测：69 场会议里 31 场是「战后重整」，其中 30 场敌国为 0（97% 是假事件）；
            // 库赛特更在 7 分钟内连开 5 次，每次都是「骚扰→巴旦尼亚」。
            //
            // 改为和平期不设目标后：进攻档因无可指对象而被 IsFeasible 判为不可行 → 回落建设/防御，
            // 既堵死循环，又与"和平期与战后倾向防御与建设"的设计一致。
            // 注：战争结束后的那一次重定方针仍会照常触发（TargetLost 判定不受影响），
            // 且因和平期再也拿不到新目标，它只会触发**一次**，不会复发。
            return null;
        }

        /// <summary>
        /// 本次会议所针对的战线：把 KingdomState.PreferredTargetIds 里的 StringId 解析回 Kingdom，
        /// 并只保留当前仍与我交战的敌国（已停战的战线不再算数，否则会把矛头指向已经讲和的一方）。
        ///
        /// 战线偏好存 ID 而非 Kingdom 对象，原因见 <see cref="KingdomState.PreferredTargetIds"/>——
        /// List&lt;Kingdom&gt; 缺容器定义会让反序列化进入死循环。解析动作统一收在此处，
        /// 使三处取用者（FindWeakestEnemy / GetTargetCandidates / GetTargetKingdomCandidates）口径一致。
        /// </summary>
        private static List<Kingdom> PreferredEnemyKingdoms(Kingdom kingdom, KingdomState state)
        {
            var result = new List<Kingdom>();
            var ids = state?.PreferredTargetIds;
            if (kingdom == null || ids == null || ids.Count == 0) return result;

            foreach (var id in ids)
            {
                var k = FindKingdom(id);
                if (k != null && k != kingdom && kingdom.IsAtWarWith(k)) result.Add(k);
            }
            return result;
        }

        /// <summary>按 StringId 取王国；王国已覆灭或 ID 无效时返回 null（也用于读档恢复决议时解析目标国）。</summary>
        public static Kingdom FindKingdom(string id)
            => string.IsNullOrEmpty(id) ? null : Kingdom.All.FirstOrDefault(k => k.StringId == id);

        /// <summary>取列表中领地最少的一方（领地数即国力代理）。</summary>
        private static Kingdom WeakestOf(List<Kingdom> candidates)
        {
            Kingdom weakest = null;
            int minFiefs = int.MaxValue;

            foreach (var other in candidates)
            {
                int fiefs = other.Fiefs != null ? other.Fiefs.Count : 0;
                if (fiefs < minFiefs)
                {
                    minFiefs = fiefs;
                    weakest = other;
                }
            }
            return weakest;
        }

        /// <summary>
        /// 该国当前可选的决议档位（变更案 §5.3，国家行为规则差异化）。
        /// 受战略文化约束：
        ///   · `CanDeclareWar=false` 且未处于交战 → 只能建设/防御（如巴旦尼亚不主动挑事）；
        ///   · `CanRaidVillages=false` → 排除骚扰档（不烧村）；
        /// 已交战时仍允许进攻档——被打却不能还手不合理。
        ///
        /// 注意边界：这只约束"制定什么战略方向"，**不阻止原生外交宣战**（MOD 不代行外交决策，
        /// 代码规范 §五）。已配置国家见 <see cref="StrategicCultureFactory"/>。
        /// </summary>
        public static List<MobilizationLevel> GetAvailableResolutions(Kingdom kingdom)
        {
            var culture = StrategicCultureFactory.Get(kingdom);
            var result = new List<MobilizationLevel> { MobilizationLevel.Build, MobilizationLevel.Defend };

            bool atWar = StrategicCulture.IsKingdomAtWar(kingdom);
            if (culture.CanDeclareWar || atWar)
            {
                if (culture.CanRaidVillages) result.Add(MobilizationLevel.Harass);
                result.Add(MobilizationLevel.Raid);
                result.Add(MobilizationLevel.Expedition);
                // 大远征**独立化**（用户 2026-09-24）：它不是跷跷板上的下一格，而是需要硬性门槛的
                // 非常态总动员。未达标 ⇒ **不进候选** ⇒ AI 的家族提案（GetClanProposal 走本表）、
                // 裁定与玩家界面（IsFeasible）全都够不到它。门槛与理由见 GreatExpeditionGate。
                if (GreatExpeditionGate.Allowed(kingdom, RoundtableEngine.GetState(kingdom)))
                    result.Add(MobilizationLevel.GreatExpedition);
            }
            return result;
        }

        /// <summary>骚扰及以上的等级需要对外用兵。</summary>
        public static bool IsOffensive(MobilizationLevel level)
            => level >= MobilizationLevel.Harass;

        /// <summary>
        /// AI 决策的**离差放大系数**（2026-09-10）：把家族性格与国情倾向的偏好差异拉开多少倍。
        /// 由 MCM「AI 决策极端度」控制：≤50 → ×1（不放大，旧行为）；100（默认）→ ×2；200 → ×4。
        ///
        /// 用途边界（重要）：**只用于"决策侧"**——家族提案、国情倾向、裁定打分、各家族支持度；
        /// **不用于** <see cref="NationalAlignment"/>。后者是给「逆势提案代价」定价的**度量**，
        /// 度量应保持真实；若一并放大，就会与代价乘子的强度重复叠加、双双顶到钳位，玩家只看到"一律最贵"。
        /// </summary>
        internal static float DecisionSpreadFactor
        {
            get
            {
                float f = (RoundtableSettings.Instance?.AiDecisionSpread ?? 100) / 50f;
                if (f < 1f) f = 1f;
                if (f > 4f) f = 4f;
                return f;
            }
        }

        /// <summary>
        /// 是否处于"宜守宜建"的情绪：战后重整（TargetLost）或全境无战事。
        ///
        /// 设计依据（2026-09-09）：和平期与战后应倾向防御和建设。
        /// 实测出现过「战后重整会议却定骚扰、敌国 0 还照付进攻动员代价」的荒唐局面
        /// （西帝国 第67届 战后重整会议，交战 0，决议 骚扰→巴旦尼亚）——
        /// 战线刚结束就去挑新战端，既不合"重整"之名，也让王国在无战事时空耗国力。
        /// 故这两种情形下把候选档位收敛到建设 / 防御。
        ///
        /// 注意：本判定只约束 AI 的自动裁定与家族提案；
        /// 玩家在界面仍可依 <see cref="GetAvailableResolutions"/> 自选进攻档（备战自由留给玩家）。
        /// </summary>
        public static bool IsDefensiveMood(Kingdom kingdom, KingdomState state)
        {
            // 战后重整：本次会议因战线结束而召开，先收拾摊子，不宜再启战端
            if (state != null && state.RoundtableReason == RoundtableReason.TargetLost) return true;
            // 和平期：全境无战事，休养生息
            if (kingdom == null) return false;
            return !StrategicCulture.IsKingdomAtWar(kingdom);
        }

        /// <summary>
        /// 该草案当前是否**可提交**（第一阶段选项闸门 + 玩家提案放行）。
        ///
        /// 2026-09-11 修正一处回归：旧实现为 `!IsOffensive(level) || FindWeakestEnemy != null`，
        /// 依赖"假想敌"来判定进攻档可行；而 2026-09-10 的「假想敌死循环」修复已让
        /// `FindWeakestEnemy` **和平期返回 null**，于是**和平期所有进攻档都被剪掉**——
        /// 玩家在第一阶段看不到任何进攻档，自然也就进不了第二阶段"点名用兵目标"。
        /// 症状即用户报告：**"之前决议以后可以选目标，现在选不了了"**。
        ///
        /// 这与 <see cref="GetTargetCandidates"/> 的既有设计**直接矛盾**：后者专门为和平期写了
        /// "退化到所有其他王国"的兜底，注释明写"和平期决议是备战方向，也该有可点的目标"。
        ///
        /// 修正口径：进攻档只要世上还有他国可作矛头候选即可提交（**备战自由**，
        /// 与蓝图 §一"MOD 不代行宣战、宣战归原生外交"一致）。
        /// **AI 侧不受影响**：AI 的和平期收敛由 <see cref="IsDefensiveMood"/> 与
        /// `Adjudicate` 的 `hasEnemy` 控制，二者都不经过本方法。
        /// </summary>
        public static bool IsFeasible(Kingdom kingdom, KingdomState state, MobilizationLevel level)
        {
            if (!IsOffensive(level)) return true;
            // 大远征**独立化**（用户 2026-09-24）：除"有交战敌国"外，还要过 §GreatExpeditionGate 的硬性门槛
            // （在战 / 国力尚在 / 多面受敌或敌军入境或久战不下）。玩家界面（M2CouncilSelectScreen）与
            // 生成路径（GeneratePlayerResolution / Adjudicate）共用本判据，故门槛对玩家与 AI 一视同仁。
            if (level == MobilizationLevel.GreatExpedition) return GreatExpeditionGate.Allowed(kingdom, state);
            // 和平期 / 战后无交战敌国（FindWeakestEnemy 第三遍返回 null）→ 进攻档不可提交。
            // 与 Adjudicate 的「无交战国时进攻草案不可行」同口径；草稿 §六「和平期进攻档被剪掉」。
            return FindWeakestEnemy(kingdom, state) != null;
        }

        /// <summary>取某等级对应的用兵目标；非进攻性等级返回 null。</summary>
        public static Kingdom GetTargetFor(Kingdom kingdom, KingdomState state, MobilizationLevel level)
            => IsOffensive(level) ? FindWeakestEnemy(kingdom, state) : null;

        /// <summary>
        /// 第二阶段目标选择的候选列表（大远征除外）：列出该等级"矛头类型"所对应的敌方据点。
        /// 骚扰→村镇、袭击→城堡、远征→城市；大远征的矛头是"国家"，改由 GetTargetKingdomCandidates
        /// 提供敌国列表、在 UI 第二阶段让玩家选定远征哪一国（其余据点统一享受全国加成）。
        ///
        /// 候选国范围与 FindWeakestEnemy 保持一致：优先本次会议所针对的战线，其次已交战的敌国，
        /// 全境和平时退化到所有其他王国（和平期决议是"备战方向"，也该有可点的目标）。
        /// 排序按"距我方疆域重心由近及远"，让玩家先看到最便于用兵的目标；
        /// 数量过多时只取最近的 maxCount 个，避免问询框长出上百条。
        /// </summary>
        public static List<Settlement> GetTargetCandidates(
            Kingdom kingdom, KingdomState state, MobilizationLevel level, int maxCount = 12)
        {
            var candidates = new List<Settlement>();
            if (kingdom == null || !IsOffensive(level)) return candidates;

            // 大远征的"矛头"是国家：第二阶段改由 UI 呈现敌国列表让玩家选定远征哪一国，
            // 此处不提供据点候选（据点层面统一享受全国加成，由 RoundtableEngine.KindMatches 处理）
            if (level == MobilizationLevel.GreatExpedition) return candidates;

            // 候选敌国：本次会议的战线优先，其次交战国，和平期则涵盖所有他国
            var enemies = PreferredEnemyKingdoms(kingdom, state);
            if (enemies.Count == 0)
            {
                enemies = Kingdom.All
                    .Where(k => k != kingdom && kingdom.IsAtWarWith(k))
                    .ToList();
            }
            if (enemies.Count == 0)
                enemies = Kingdom.All.Where(k => k != kingdom).ToList();
            if (enemies.Count == 0) return candidates;

            // 国家行为规则（变更案 §5）：只打邻国（如巴旦尼亚、瓦兰迪亚）。
            // 无现成"接壤"API，用疆域最近距离近似；**过滤后为空则放弃该约束**（安全兜底，避免无目标可点）。
            if (StrategicCultureFactory.Get(kingdom).MustTargetAdjacent)
            {
                var adjacent = enemies.Where(e => StrategicCultureFactory.IsAdjacent(kingdom, e)).ToList();
                if (adjacent.Count > 0) enemies = adjacent;
            }

            var enemySet = new HashSet<Kingdom>(enemies);

            // 走 Settlement.All 而非 Kingdom.Settlements：前者在各版本均可用，且可直接用 MapFaction 归类
            foreach (var settlement in Settlement.All)
            {
                if (settlement?.MapFaction == null) continue;
                if (!enemySet.Contains(settlement.MapFaction as Kingdom)) continue;
                if (IsSettlementMatchingKind(settlement, level)) candidates.Add(settlement);
            }

            if (candidates.Count == 0) return candidates;

            // 排序：该国偏好的矛头类型优先，其次"靠近我方者优先"
            // （以我方疆域重心为原点，无疆域时退回主英雄所在位置）
            var origin = GetKingdomCenter(kingdom);
            return candidates
                .OrderBy(s => StrategicCultureFactory.IsPreferredType(kingdom, s) ? 0 : 1)
                .ThenBy(s => s.GetPosition2D.Distance(origin))
                .Take(maxCount)
                .ToList();
        }

        /// <summary>
        /// 大远征档的"选国"候选：列出本次会议可远征的敌国，供玩家在第二阶段选定主攻国。
        /// 候选范围与 FindWeakestEnemy 一致（本次会议战线优先 → 已交战敌国 → 全境和平则所有他国），
        /// 多国交战时玩家可从中挑一个"主要打的"。
        /// 选中后决议只锁该国的全国加成（RoundtableEngine.KindMatches 对 GreatExpedition 返回 true），
        /// 表现为"全面远征那个国家"。
        /// </summary>
        public static List<Kingdom> GetTargetKingdomCandidates(Kingdom kingdom, KingdomState state)
        {
            var list = new List<Kingdom>();
            if (kingdom == null) return list;

            var enemies = PreferredEnemyKingdoms(kingdom, state);
            if (enemies.Count == 0)
                enemies = Kingdom.All.Where(k => k != kingdom && kingdom.IsAtWarWith(k)).ToList();
            if (enemies.Count == 0)
                enemies = Kingdom.All.Where(k => k != kingdom).ToList();

            // 国家行为规则（变更案 §5）：只打邻国；过滤后为空则放弃该约束（安全兜底）
            if (StrategicCultureFactory.Get(kingdom).MustTargetAdjacent)
            {
                var adjacent = enemies.Where(e => StrategicCultureFactory.IsAdjacent(kingdom, e)).ToList();
                if (adjacent.Count > 0) enemies = adjacent;
            }

            // 按国力由弱到强排序，让玩家优先看到"最划算"的远征对象
            return enemies.OrderBy(k => k.Fiefs != null ? k.Fiefs.Count : 0).ToList();
        }

        /// <summary>据点是否属于该等级所指的矛头类型。</summary>
        public static bool IsSettlementMatchingKind(Settlement settlement, MobilizationLevel level)
        {
            if (settlement == null) return false;
            switch (level)
            {
                case MobilizationLevel.Harass: return settlement.IsVillage;
                case MobilizationLevel.Raid: return settlement.IsCastle;
                case MobilizationLevel.Expedition: return settlement.IsTown;
                // **P3 §6.2（2026-10-01 交叉审核）**：大远征的矛头是**整个国家**，据点层面**任何据点都算匹配**
                // （与 `KindMatches` 对该档返回 `true` 的口径对齐）。原实现写 `IsTown`，与 `KindMatches` **相悖**；
                // 当前调用点（`:906` 起）在该档会提前返回，故这是一条**不可达的潜在坑**——一旦日后有人
                // 在新路径上用它，就会把"整国目标"静默缩成"只认城市"。
                case MobilizationLevel.GreatExpedition: return true;
                default: return false;
            }
        }

        /// <summary>
        /// 我方疆域重心（各封地位置的算术平均），用于把候选目标按距离排序。
        /// 无封地时退回主英雄位置，再退化为原点——仅为排序服务，精度不影响功能。
        /// </summary>
        private static Vec2 GetKingdomCenter(Kingdom kingdom)
        {
            Vec2 sum = default;
            int count = 0;

            if (kingdom?.Fiefs != null)
            {
                foreach (var fief in kingdom.Fiefs)
                {
                    var settlement = fief?.Settlement;
                    if (settlement == null) continue;
                    sum += settlement.GetPosition2D;
                    count++;
                }
            }

            if (count > 0) return sum / (float)count;

            // 无封地（流亡/新建势力）时退回主英雄所在处：优先其所属部队坐标，其次所在据点坐标
            var hero = Hero.MainHero;
            if (hero?.PartyBelongedTo != null) return hero.PartyBelongedTo.GetPosition2D;
            if (hero?.CurrentSettlement != null) return hero.CurrentSettlement.GetPosition2D;
            return default;
        }

        /// <summary>
        /// 国情倾向：与当前国情最契合的草案，即"客观条件指向哪条路"。
        /// 它只是倾向，不是决议——最终还要看贵族支持度。
        /// </summary>
        public static MobilizationLevel GetNationalTendency(KingdomState state)
        {
            var weights = IndexWeights.Normalize(state.IdIndex, state.EgoIndex, state.SuperEgoIndex)
                .Spread(DecisionSpreadFactor);
            // 和平期 / 战后：国情倾向同样收敛到建设与防御
            bool defensive = IsDefensiveMood(FindKingdom(state?.KingdomId), state);

            // 决策模块（变更案 v1.3.0）：与家族提案、族性诊断同口径
            // 大远征独立化（用户 2026-09-24）：**国情倾向同样受准入门槛约束**——
            // 门槛未达标时，"客观条件指向大远征"这句话本身就不成立，倾向里就不该出现它
            // （否则 FitPower 的幂次会把裁定又推回大远征，门槛形同虚设）。
            var tendencyKingdom = FindKingdom(state?.KingdomId);
            bool greatOk = GreatExpeditionGate.Allowed(tendencyKingdom, state);
            var candidates = DraftNationalProfiles.Keys.Where(k =>
                !(defensive && IsOffensive(k))
                && (k != MobilizationLevel.GreatExpedition || greatOk));
            return DecisionModule.PickBest(weights, candidates, k => DraftNationalProfiles[k],
                MobilizationLevel.Build, out _);
        }

        /// <summary>决议的人类可读摘要，用于游戏内提示与日志。</summary>
        public static string Describe(StrategicResolution resolution)
        {
            if (resolution == null) return Localizer.Get("resolution_none");
            string level = NameOf(resolution.Level);
            // 进攻性决议点明矛头类型（城堡/村镇/城市/国家），让 AI 目的更直观
            if (resolution.Level >= MobilizationLevel.Harass && resolution.TargetKingdom != null)
            {
                string kind = TargetKindOf(resolution.Level);
                // 玩家点名了具体据点时点出据点名，否则只说类型（由 AI 自行挑选）
                if (resolution.TargetSettlement != null)
                    return Localizer.Get("resolution_desc_with_target", level, kind,
                        resolution.TargetSettlement.Name, resolution.TargetKingdom.Name, resolution.PassedScore);
                return Localizer.Get("resolution_desc_kingdom", level, kind,
                    resolution.TargetKingdom.Name, resolution.PassedScore);
            }
            return Localizer.Get("resolution_desc_plain", level, resolution.PassedScore);
        }

        /// <summary>
        /// 各进攻挡位矛头类型的**逻辑标识**（2026-09-13，变更案 §八）：与语言无关，只供代码判断用
        /// （例如 RoundtableUI 判断"是否为大远征/选国家"）。界面、播报的显示文本一律取
        /// <see cref="TargetKindOf"/>，二者分离以免"改显示名连带改坏逻辑"。
        /// 骚扰→village、袭击→castle、远征→city、大远征→kingdom；非进攻挡位返回空串。
        /// </summary>
        public static string TargetKindIdOf(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Harass => "village",
            MobilizationLevel.Raid => "castle",
            MobilizationLevel.Expedition => "city",
            MobilizationLevel.GreatExpedition => "kingdom",
            _ => ""
        };

        /// <summary>各进攻挡位对应的用兵矛头类型**显示名**（随语言切换，用于界面与播报）。
        /// 骚扰→村镇、袭击→城堡、远征→城市、大远征→国家；非进攻挡位返回空串。</summary>
        public static string TargetKindOf(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Harass => Localizer.Get("target_kind_village"),
            MobilizationLevel.Raid => Localizer.Get("target_kind_castle"),
            MobilizationLevel.Expedition => Localizer.Get("target_kind_city"),
            MobilizationLevel.GreatExpedition => Localizer.Get("target_kind_kingdom"),
            _ => ""
        };

        /// <summary>提案的人类可读摘要。</summary>
        public static string Describe(RoundtableProposal proposal)
        {
            if (proposal == null) return Localizer.Get("resolution_proposal_none");
            string target = proposal.TargetKingdom != null ? proposal.TargetKingdom.Name.ToString() : "";
            return string.IsNullOrEmpty(target) ? NameOf(proposal.Level) : $"{NameOf(proposal.Level)}({target})";
        }

        /// <summary>
        /// 各挡位的「战争欲望」：对议和评分的修正值。正值=更愿意罢手，负值=更不愿罢手。
        ///
        /// 这是战况驱动之后挡位语义的核心：同一场战争，定"骚扰"的国家乐于见好就收，
        /// 定"远征"的国家不夺下重镇不肯罢休。玩家选挡位即等于定下"这仗打到什么程度才收手"。
        ///
        /// 与大远征配套的绝对否决在 RoundtableEngine.IsPeaceBlocked —— 扣分是相对的，
        /// 拦不住原生高分议和（惨败时议和意愿本身就可能高达数千），死战档必须直接改写评分。
        ///
        /// 单一数据源：数值与 WarDesireText 同在此处定义，外交层（DiplomacyPatches）与界面都取用同一份，
        /// 避免"界面说见好就收、实际却死战不退"的口径漂移。
        /// </summary>
        public static float PeaceBias(MobilizationLevel level)
            => level switch
            {
                // 战时办内政：恨不得立刻脱身，只要对方肯谈就谈
                MobilizationLevel.Build => 400f,
                // 守土为主：对方愿意停火正中下怀
                MobilizationLevel.Defend => 300f,
                // 低烈度施压本就是为逼对方让步，敌国肯投降即达成目的
                MobilizationLevel.Harass => 200f,
                // 夺城堡的仗打得不大，略有战果即可收手
                MobilizationLevel.Raid => 50f,
                // 远征奔着重镇而去，没拿下城池就议和等于白打
                MobilizationLevel.Expedition => -100f,
                _ => 0f,
            };

        /// <summary>
        /// 各挡位战争欲望的人类可读描述（界面与日志用），须与 PeaceBias 的取值口径一致。
        ///
        /// 2026-09-13 批次 2a：文案移入 <see cref="Localizer"/>（`level_desire_*`），本方法只做枚举→键映射，
        /// 与 <see cref="NameOf"/> 同属档位显示文案族——原先硬编码中文会让英文版出现"英文档位名 + 中文收手倾向"。
        /// </summary>
        public static string WarDesireText(MobilizationLevel level)
            => level switch
            {
                MobilizationLevel.Build => Localizer.Get("level_desire_build"),
                MobilizationLevel.Defend => Localizer.Get("level_desire_defend"),
                MobilizationLevel.Harass => Localizer.Get("level_desire_harass"),
                MobilizationLevel.Raid => Localizer.Get("level_desire_raid"),
                MobilizationLevel.Expedition => Localizer.Get("level_desire_expedition"),
                MobilizationLevel.GreatExpedition => Localizer.Get("level_desire_great_expedition"),
                _ => ""
            };

        /// <summary>
        /// 动员等级的显示名（随 MCM 语言切换）。
        ///
        /// 2026-09-13 批次 2a：此前档位名在此与 <see cref="RoundtableObserver.Describe"/> 各硬编码一份中文，
        /// 违反"单一数据源"；现统一取 <see cref="Localizer"/> 的 `level_*` 键（中英齐备，照 `文本规范.md` §2.3）。
        /// </summary>
        public static string NameOf(MobilizationLevel level) => level switch
        {
            MobilizationLevel.Build => Localizer.Get("level_build"),
            MobilizationLevel.Defend => Localizer.Get("level_defend"),
            MobilizationLevel.Harass => Localizer.Get("level_harass"),
            MobilizationLevel.Raid => Localizer.Get("level_raid"),
            MobilizationLevel.Expedition => Localizer.Get("level_expedition"),
            MobilizationLevel.GreatExpedition => Localizer.Get("level_great_expedition"),
            _ => level.ToString()
        };
    }
}
