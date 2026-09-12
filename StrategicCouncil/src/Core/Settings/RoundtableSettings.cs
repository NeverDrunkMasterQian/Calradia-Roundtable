using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base;
using MCM.Abstractions.Base.Global;

namespace CalradiaRoundtable.Core.Settings
{
    /// <summary>
    /// MCM 配置界面：暴露阈值与开关，玩家可在游戏内 MCM 菜单实时调整。
    /// 蓝图 §5（P5 完善与发布）。实例由 MCM 自动发现（AttributeGlobalSettings&lt;T&gt; 子类）。
    /// 设计依据：P5 MCM 配置界面。
    /// </summary>
    public class RoundtableSettings : AttributeGlobalSettings<RoundtableSettings>
    {
        public override string Id => "RoundtableSettings_v1";
        public override string DisplayName => RoundtableConstants.ModName;
        public override string FolderName => "CalradiaRoundtable";
        public override string SubFolder => "";

        /// <summary>
        /// 实例由基类 GlobalSettings&lt;T&gt;.Instance 提供（MCM 自动发现 AttributeGlobalSettings&lt;T&gt; 子类并托管），
        /// 返回 MCM 加载且随 UI 实时变更的设置实例。调用处一律用 null 条件访问（?.）以防 MCM 尚未就绪。
        /// </summary>

        [SettingPropertyBool("启用模组", Order = 0, RequireRestart = false,
            HintText = "关闭后 MOD 不再运行圆桌会议与每日状态管理。")]
        [SettingPropertyGroup("通用")]
        public bool ModEnabled { get; set; } = true;

        /// <summary>
        /// 详细日志开关。
        ///
        /// ⚠️ **联调期临时把默认值改为 true（2026-09-10）**——用户反馈"每次开游戏都要手动打开，很容易忘记"。
        /// 之所以改默认值才有效：`SettingsPersistence.Load()` 虽在 `OnGameStart` 恢复了存档值，
        /// 但 MCM 之后仍可能用**本默认值**再覆盖一次，故默认值才是最终说了算的那个；
        /// 盘上 `settings.txt` 亦已为 True，两处一致才稳妥。
        ///
        /// **发布前必须改回 `false`**——否则每个玩家的磁盘都会持续写 council_debug.log。
        /// 改回时同步把下方 HintText 的"默认开启"措辞一并改掉。
        /// </summary>
        [SettingPropertyBool("详细日志", Order = 2, RequireRestart = false,
            HintText = "将三角指数明细与事件写入 council_debug.log。当前为联调期，默认开启；正式发布前会改回默认关闭，需要排查问题时再手动打开。")]
        [SettingPropertyGroup("通用")]
        public bool VerboseLogging { get; set; } = true;

        /// <summary>
        /// 「启用政体」总开关（2026-09-11 政体重磅更新）。
        /// 关闭时 `RoundtableEngine.GetGovernment` 一律返回中性档案 —— 便于对比"有/无政体"的差异。
        /// </summary>
        [SettingPropertyBool("启用国家政体", Order = 5, RequireRestart = false,
            HintText = "开启后，各国按其政体（专制 / 寡头 / 议院 / 联邦）议事与执行：提案者权重、支持度聚合、通过门槛、提案代价、不忠容忍、军队执行强度、三角指数权重都会不同；君主还可通过御前会议改革政体。关闭则一律取中立值（与加入政体系统前一致），便于对比差异。")]
        [SettingPropertyGroup("通用")]
        public bool EnableGovernment { get; set; } = true;

        /// <summary>
        /// 「新版自绘界面」开关（2026-09-12 全套 UI 重建）。
        /// 开启：御前会议议事单等界面走 MOD 自绘的 Gauntlet 界面（单屏不滚动、层级统一）；
        /// 关闭：回退原生问询弹窗（旧版观感）——**仅用于对照排查，不作为长期选项**。
        /// </summary>
        [SettingPropertyBool("新版自绘界面", Order = 6, RequireRestart = false,
            HintText = "开启后，御前会议议事单等界面改用 MOD 自绘界面（单屏显示、不滚动）；关闭则回退原生弹窗（旧版观感）。若自绘界面出现异常，可用它一键对照，无需重装模组。")]
        [SettingPropertyGroup("通用")]
        public bool M2UiEnabled { get; set; } = true;

        [SettingPropertyInteger("和平期议会间隔（年）", 1, 5, "F0", Order = 3, RequireRestart = false,
            HintText = "圆桌会议由战况驱动（宣战或被宣战后召开）。此值用于兜底：长期没有战事时，每隔这么多年仍召开一次常设会议，以免战略长期无法调整。常设会议只定决议方向，不会自动宣战——打不打始终由你或外交决定。")]
        [SettingPropertyGroup("通用")]
        public int PeaceCouncilIntervalYears { get; set; } = 1;

        [SettingPropertyInteger("叛国预警阈值", 0, 10, "F0", Order = 0, RequireRestart = false,
            HintText = "家族不忠值达到此值触发叛国预警（0-10）。")]
        [SettingPropertyGroup("阈值")]
        public int TreasonThreshold { get; set; } = 5;

        [SettingPropertyInteger("私人行为冲动阈值", 0, 10, "F0", Order = 1, RequireRestart = false,
            HintText = "私人战争冲动值达到此值可能触发烧村/伏击/私盟（0-10）。")]
        [SettingPropertyGroup("阈值")]
        public int ImpulseThreshold { get; set; } = 5;

        [SettingPropertyInteger("界面语言 (0=中文, 1=English)", 0, 1, "F0", Order = 4, RequireRestart = false,
            HintText = "切换圆桌会议界面与提示文案语言（0=中文，1=英文）。")]
        [SettingPropertyGroup("通用")]
        public int UiLanguage { get; set; } = 0;

        [SettingPropertyBool("AI 优先攻打决议目标", Order = 0, RequireRestart = false,
            HintText = "开启后，持有进攻性决议的王国会让部队集中攻打决议指向的据点类型（村镇/城堡/城市/敌国），战略目的性更明确；关闭则恢复原生 AI 的平均进攻行为。")]
        [SettingPropertyGroup("战略落实")]
        public bool AiTargetingEnabled { get; set; } = true;

        [SettingPropertyInteger("进攻专注度", 1, 20, "F0", Order = 1, RequireRestart = false,
            HintText = "调高：部队更死磕决议指定的据点（进攻更果断、更快拿下目标），但过高可能忽视本土防御与后勤；调低：越接近原生 AI 的分散作战，攻防更均衡。1＝接近原生，20＝极度专注。")]
        [SettingPropertyGroup("战略落实")]
        public int ResolutionTargetBoost { get; set; } = 10;

        [SettingPropertyInteger("动员代价强度", 0, 200, "F0", Order = 3, RequireRestart = false,
            HintText = "各档位的国耗强度百分比：**除建设外都收**（防御起即有，随档位递增），每日侵蚀城镇繁荣、忠诚与治安，并消耗各家族军费、加速封臣不满。100＝标准强度，0＝关闭代价。玩家与 AI 王国一视同仁。")]
        [SettingPropertyGroup("战略落实")]
        public int MobilizationCostScale { get; set; } = 100;

        [SettingPropertyInteger("影响力损耗强度", 0, 200, "F0", Order = 4, RequireRestart = false,
            HintText = "各档位额外消耗各家族影响力的强度百分比：**除建设外都收**（防御起即有，随档位递增），每日侵蚀家族影响力，让穷兵黩武也付出政治资本——影响力耗尽将难以招募领主、推动议会议题。100＝标准强度，0＝关闭影响力损耗。玩家与 AI 王国一视同仁。")]
        [SettingPropertyGroup("战略落实")]
        public int InfluenceDrainScale { get; set; } = 100;

        [SettingPropertyInteger("提案影响力强度", 0, 200, "F0", Order = 5, RequireRestart = false,
            HintText = "按档位固定的提案影响力代价的整体缩放：骚扰 30 / 袭击 50 / 远征 80 / 大远征 150（建设与防御为 0）。100＝标准，0＝完全免除提案影响力代价，200＝加倍。调低＝强行推进决议更便宜；调高＝更贵。")]
        [SettingPropertyGroup("战略落实")]
        public int InfluenceCostScale { get; set; } = 100;

        /// <summary>
        /// 「逆势提案代价」强度（2026-09-10 新增）：把决议代价与**国情／国家精神**挂钩的程度。
        /// 0＝完全关闭（回到按档位固定价，与本机制加入前一致）；100＝标准强度；200＝加倍。
        /// 调高＝逆着国情硬推更贵、顺势更便宜；**国家精神越低，这个价差越极端**。
        /// </summary>
        [SettingPropertyInteger("逆势提案代价", 0, 200, "F0", Order = 7, RequireRestart = false,
            HintText = "让提案代价随「国情契合度」浮动：顺着国情（如厌战时提建设）更便宜，逆着国情（如厌战时提大远征）更贵；国家精神越低，这个价差越极端。0＝关闭（回到按档位固定价），100＝标准，200＝加倍。")]
        [SettingPropertyGroup("战略落实")]
        public int DivergenceCostScale { get; set; } = 100;

        /// <summary>
        /// 「AI 决策极端度」（2026-09-10 新增）：把 AI 的性格偏好与国情倾向**拉开**多少倍。
        /// 0~50＝不放大（AI 会非常中庸，几乎只提建设）；100（默认）＝×2；200＝×4（非常极端）。
        ///
        /// 为什么需要它：特质归一化后各族权重都挤在 (1/3,1/3,1/3) 附近，与任何草案画像的点积都 ≈ 1/3，
        /// 打分退化、argmax 恒取最安全的建设——实测 AI 从未提出过远征，大远征只有玩家提过一次。
        /// 调高＝AI 敢提远征/大远征，各国战略性格分明；调低＝回到人人温和的旧观感。
        /// </summary>
        [SettingPropertyInteger("AI 决策极端度", 0, 200, "F0", Order = 8, RequireRestart = false,
            HintText = "把 AI 的性格偏好与国情倾向拉开多少倍：0~50＝不放大（很中庸，几乎只提建设），100＝×2（默认），200＝×4（各国敢提远征/大远征，战略性格分明）。仅影响 AI 的决策与提案，不影响提案代价的定价。")]
        [SettingPropertyGroup("战略落实")]
        public int AiDecisionSpread { get; set; } = 100;

        /// <summary>
        /// 「国情参与定档」（2026-09-11 接手新增）：国情（本我/自我/超我）能在多大程度上左右
        /// **定哪一档**。它同时驱动两条通道，缺一条都会被另一条抵消：
        ///   · 通道一 `DraftGenerator.NationalFitWeight` ＝ 本值/100 → 改变**各家族的支持倾向**；
        ///   · 通道二 `DraftGenerator.FitPower`          ＝ 本值/50  → 放大国情在**裁定打分**中的权重。
        /// 0＝关闭（回到"势力最大那家性格独断"的旧行为）；**200＝默认**；400＝国情近乎独断。
        ///
        /// 为什么需要它：裁定分数 = 国情契合 × 支持度，而支持度跨度（实测 7~49，约 7 倍）
        /// 远大于国情契合（0.25~0.41，约 1.6 倍），原写死 0.6 时国情仅能影响支持度 ±10%，
        /// 结果是**支持度（提案者=100）独裁**，高档位又恒低于通过阈值而被兜底成「建设」，
        /// 远征 / 大远征因此长期零出现。
        ///
        /// 取值演进：300（^6）→ **200（^4，2026-09-11）**：^6 时结果被推向"最契合的那一档"，
        /// 超我主导的王国直接落到**大远征**、中间档「远征」被挤掉（67 场实测：大远征 3 次、远征 0 次）。
        /// 降到 ^4 让中间档也有机会胜出。
        /// </summary>
        [SettingPropertyInteger("国情参与定档", 0, 400, "F0", Order = 9, RequireRestart = false,
            HintText = "国情（本我/自我/超我）能在多大程度上左右「定哪一档」。同时作用于两条通道：①改变各家族的支持倾向 ②放大国情在最终裁定打分中的权重。0＝关闭（决议实由势力最大那家的性格独断，远征/大远征几乎不会出现）；200＝默认（远征与大远征都有机会）；300~400＝国情近乎独断（会偏向最极端的那一档）。调高＝AI 更听国情。")]
        [SettingPropertyGroup("战略落实")]
        public int NationalFitInfluence { get; set; } = 200;

        [SettingPropertyBool("允许用钱替代影响力", Order = 6, RequireRestart = false,
            HintText = "开启后，远征可将 50%、大远征可将 100% 的影响力代价改用第纳尔支付；骚扰与袭击不可替代。关闭则一律只收影响力。")]
        [SettingPropertyGroup("战略落实")]
        public bool GoldSubstituteEnabled { get; set; } = true;

        [SettingPropertyInteger("影响力兑金比率", 100, 10000, "F0", Order = 10, RequireRestart = false,
            HintText = "用第纳尔替代 1 点影响力所需的金额。默认 1000（即 1000 第纳尔 = 1 影响力）。调低＝用钱替代更划算（钱多影响力少的家族更容易强推决议）；调高＝替代更贵。")]
        [SettingPropertyGroup("战略落实")]
        public int GoldPerInfluence { get; set; } = 1000;

        [SettingPropertyInteger("国民度累积速度", 0, 200, "F0", Order = 8, RequireRestart = false,
            HintText = "国民度（战略疲劳）四项指标的每日累积速度整体缩放：战争疲劳、外交敌意、财政透支、民众厌战。100＝变更案 §四的标准速度；0＝关闭疲劳累积（国民度恒为 0，战争毫无长期代价）；200＝加倍（战争更快拖垮国家）。该缩放只作用于累积速率，自然衰减不受其影响。")]
        [SettingPropertyGroup("战略落实")]
        public int NationalFatigueScale { get; set; } = 100;

        [SettingPropertyInteger("游说单票影响力", 0, 100, "F0", Order = 9, RequireRestart = false,
            HintText = "游说拉票时每拉一票消耗多少家族影响力（默认 20）。该影响力 100% 可用第纳尔替代，单价＝「影响力兑金比率」（默认 1000），故单票默认 20000 第纳尔。调高＝游说更贵、更克制；调 0＝游说免费（仅作调试）。")]
        [SettingPropertyGroup("战略落实")]
        public int LobbyInfluencePerVote { get; set; } = 20;

        [SettingPropertyInteger("家族体量影响", 0, 200, "F0", Order = 10, RequireRestart = false,
            HintText = "提案代价随家族体量放大的强度：影响力越高、封地越多的家族，推动一次决议要付出越多。0＝不放大（回到按档位固定值）；100＝标准强度（约每 400 点影响力 +1 倍，封顶 6 倍）；200＝加倍。调高＝大族更不敢穷兵黩武，但你的家族体量大时同样更贵。")]
        [SettingPropertyGroup("战略落实")]
        public int ClanWeightCostScale { get; set; } = 100;

        [SettingPropertyBool("圆桌会议过场演出", Order = 2, RequireRestart = false,
            HintText = "触发玩家圆桌会议时播放“建国议事”即时演算过场（贵族围桌议事）；关闭则不再播放，直接进入决议界面。")]
        [SettingPropertyGroup("战略落实")]
        public bool CouncilCutsceneEnabled { get; set; } = true;
    }
}
