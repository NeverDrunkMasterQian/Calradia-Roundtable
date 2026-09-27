using System.Collections.Generic;
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base;
using MCM.Abstractions.Base.Global;
using MCM.Common;
using TaleWorlds.Localization;

namespace CalradiaRoundtable.Core.Settings
{
    /// <summary>
    /// MCM 配置界面：暴露阈值与开关，玩家可在游戏内 MCM 菜单实时调整。
    /// 蓝图 §5（P5 完善与发布）。实例由 MCM 自动发现（AttributeGlobalSettings&lt;T&gt; 子类）。
    /// 设计依据：P5 MCM 配置界面。
    ///
    /// **文案本地化（2026-09-13 批次 2c / 2e）**：本类的设置名 / 提示 / 分组名一律写成
    /// `"{=键}中文兜底"`——`{=键}` 由**游戏本地化系统**解析，文案表在
    /// `ModuleData/Languages/{EN,CNs}/crt_strings.xml`。
    /// 用键而不用 `Localizer.Get` 的原因：特性参数必须是**编译期常量**。
    ///
    /// `{=键}` 本来只能按**游戏语言**解析；自 2026-09-13 起由 `GameTextOverride` 在运行时把这些
    /// `crt_*` 键**改写成本类下拉项 `ModLanguage` 选中的语言**，故
    /// **面板 / 自绘界面 / 对话 / 播报同看一个旋钮**——不再有"面板跟游戏语言"的第二条轨。
    /// `"{=键}"` 后的中文退化为纯粹**兜底**（覆盖器不可用 / 键未登记时才会显示）。
    ///
    /// **面板标题（2026-09-13 批次 2d）**：标题与表内条目**两条解析路径不同**，别混淆：
    ///   · 表内条目：MCM 自己跑 `new TextObject(DisplayName, null).ToString()`
    ///     （见 `MCM.UI.GUI.ViewModels.SettingsPropertyVM.RefreshValues`），所以写成
    ///     `"{=键}中文"` 就够了，MCM 替我们解析。
    ///   · 面板标题：MCM 只做 `DisplayName = SettingsInstance?.DisplayName ?? "ERROR";`
    ///     （见 `MCM.UI.GUI.ViewModels.SettingsVM.RefreshValues`），**直接赋 string、不过 TextObject**，
    ///     故标题若写成 `"{=键}中文"` 会**原样显示那串花括号**。必须在本属性里**自己解析一次**。
    /// 另：面板**每次打开都会重新解析**（`SettingsVM.RefreshValues` 先取标题、再逐级刷新分组 / 条目 / 提示），
    /// 而取标题就会先触发 `GameTextOverride.Sync`——故改旋钮后**重开一次 MCM 面板即可生效，无需重启**。
    ///
    /// **改名的注意**：本 MOD 自己的存档（`crt_settings.txt`）是**扁平存储、只按属性名**为键
    /// （分组名不参与持久化），故改显示名 / 分组名不会重置玩家已调的值；**但改属性名（`ModEnabled` 等）会**。
    /// </summary>
    public class RoundtableSettings : AttributeGlobalSettings<RoundtableSettings>
    {
        public override string Id => "RoundtableSettings_v1";

        /// <summary>
        /// MCM 面板标题。**必须返回"已解析"的字符串**：MCM 直接把本值赋给 VM 的 string 字段
        /// （不过 `TextObject`），故这里手动解析一次——这样标题才跟**MOD 语言旋钮**。
        /// 键 `crt_panel_title` 见 ModuleData/Languages/{EN,CNs}/crt_strings.xml。
        ///
        /// 解析前先同步一次 `crt_*` 覆盖：MCM 读本属性时正是"列设置列表 / 建面板"的前哨，
        /// 在这里同步最有机会赶在表内条目解析之前完成。
        /// </summary>
        public override string DisplayName
        {
            get
            {
                GameTextOverride.Sync(Localizer.IsEnglish);
                return new TextObject("{=crt_panel_title}卡拉迪亚圆桌会议", null).ToString();
            }
        }
        public override string FolderName => "CalradiaRoundtable";
        public override string SubFolder => "";

        /// <summary>
        /// 实例由基类 GlobalSettings&lt;T&gt;.Instance 提供（MCM 自动发现 AttributeGlobalSettings&lt;T&gt; 子类并托管），
        /// 返回 MCM 加载且随 UI 实时变更的设置实例。调用处一律用 null 条件访问（?.）以防 MCM 尚未就绪。
        /// </summary>

        [SettingPropertyBool("{=crt_set_mod_enabled}启用模组", Order = 0, RequireRestart = false,
            HintText = "{=crt_hint_mod_enabled}关闭后 MOD 不再运行圆桌会议与每日状态管理。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public bool ModEnabled { get; set; } = true;

        /// <summary>
        /// **派系立场体系**总开关（**2026-09-27** · 默认**关** ＝ 既有行为）。
        ///
        /// 开：派系按三轴立场（政治 / 军事 / 经济）聚拢成员，并把立场**兑现**到各政治系统
        /// （决议加成按"立场 vs 草案方向"的一致度、训示由立场驱动…）；关：一切照旧（同派一律 ×`FactionBonus`）。
        /// ⇒ **双轨并行**，与在制的 v1.3.0 / v1.4.0 / v1.5.0 三条同规；**关态零新增**（不推导、不读立场、不写新日志）。
        /// ⚠️ 例外：**派系抖动治理（入退门槛与判定频率）不受本开关控制**——那是缺陷修复，不是新功能（见 CHANGELOG 2026-09-27）。
        /// </summary>
        [SettingPropertyBool("{=crt_set_faction_stance}派系立场体系", Order = 40, RequireRestart = false,
            HintText = "{=crt_hint_faction_stance}开启后：派系按政治/军事/经济三轴立场聚拢成员，并在决议中按立场一致度加成（一致 ×1.5、中性 ×1.3、相悖 ×0.6）。关闭＝沿用旧行为（同派一律 ×1.3）。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public bool FactionStanceEnabled { get; set; } = false;

        /// <summary>MOD 语言下拉的选项值；顺序即下拉顺序，索引 0 为默认。</summary>
        public const string LanguageZh = "简体中文";
        public const string LanguageEn = "English";

        /// <summary>
        /// **MOD 语言**（2026-09-13 定案）：本 MOD 全部自绘输出（界面 / 对话 / 播报 / 日志）
        /// 的唯一语言来源，见 <see cref="Core.Localizer.IsEnglish"/>；与游戏语言**完全脱钩**。
        ///
        /// 为什么用下拉而非原来的滑条：滑条只看得出"第几格"，看不出这一格是哪门语言；
        /// 下拉直接列出语言名，且不存在"滑到中间值"这种非法状态。
        /// 为什么**显示名与选项值故意不写 `{=键}`**：写成一个语言的词，另一门语言的玩家就找不到
        /// "怎么改回来"；故显示名固定为 `"语言 / Language"`（中英并列、两门语言都认得出），
        /// 选项值固定为语言自称（`简体中文` / `English`）。**这是全 MOD 唯一不随旋钮变的文案**，
        /// 属有意为之的安全出口，别顺手"统一"掉。
        /// 提示（HintText）则走 `{=键}`，随旋钮变——它只是说明文字，看不懂也不影响改回去。
        /// </summary>
        [SettingPropertyDropdown("语言 / Language", Order = 1, RequireRestart = false,
            HintText = "{=crt_hint_mod_language}本 MOD 面板 / 界面 / 对话 / 播报的语言；改完立即生效，MCM 面板条目在下次打开时刷新。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public Dropdown<string> ModLanguage { get; set; } =
            new Dropdown<string>(new List<string> { LanguageZh, LanguageEn }, 0);

        /// <summary>
        /// 详细日志开关。
        ///
        /// 2026-09-12 已改回**默认关闭**——不再默认写 council_debug.log，需排查问题时在 MCM 手动打开。
        /// 注意：`SettingsPersistence.Load()` 虽在 `OnGameStart` 恢复了存档值，
        /// 但 MCM 之后仍可能用**本默认值**再覆盖一次，故默认值才是最终说了算的那个。
        /// </summary>
        [SettingPropertyBool("{=crt_set_verbose_log}详细日志", Order = 2, RequireRestart = false,
            HintText = "{=crt_hint_verbose_log}将三角指数明细与事件写入 council_debug.log。默认关闭，需要排查问题时再手动打开。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public bool VerboseLogging { get; set; } = false;

        /// <summary>
        /// 「启用政体」总开关（2026-09-11 政体重磅更新）。
        /// 关闭时 `RoundtableEngine.GetGovernment` 一律返回中性档案 —— 便于对比"有/无政体"的差异。
        /// </summary>
        [SettingPropertyBool("{=crt_set_enable_gov}启用国家政体", Order = 5, RequireRestart = false,
            HintText = "{=crt_hint_enable_gov}开启后，各国按其政体（专制 / 寡头 / 议院 / 联邦）议事与执行：提案者权重、支持度聚合、通过门槛、提案代价、不忠容忍、军队执行强度、三角指数权重都会不同；君主还可通过御前会议改革政体。关闭则一律取中立值（与加入政体系统前一致），便于对比差异。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public bool EnableGovernment { get; set; } = true;

        /// <summary>
        /// 「新版自绘界面」开关（2026-09-12 全套 UI 重建）。
        /// 开启：御前会议议事单等界面走 MOD 自绘的 Gauntlet 界面（单屏不滚动、层级统一）；
        /// 关闭：回退原生问询弹窗（旧版观感）——**仅用于对照排查，不作为长期选项**。
        /// </summary>
        [SettingPropertyBool("{=crt_set_m2_ui}新版自绘界面", Order = 6, RequireRestart = false,
            HintText = "{=crt_hint_m2_ui}开启后，御前会议议事单等界面改用 MOD 自绘界面（单屏显示、不滚动）；关闭则回退原生弹窗（旧版观感）。若自绘界面出现异常，可用它一键对照，无需重装模组。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public bool M2UiEnabled { get; set; } = true;

        [SettingPropertyInteger("{=crt_set_peace_interval}和平期议会间隔（年）", 1, 5, "F0", Order = 3, RequireRestart = false,
            HintText = "{=crt_hint_peace_interval}圆桌会议由战况驱动（宣战或被宣战后召开）。此值用于兜底：长期没有战事时，每隔这么多年仍召开一次常设会议，以免战略长期无法调整。常设会议只定决议方向，不会自动宣战——打不打始终由你或外交决定。")]
        [SettingPropertyGroup("{=crt_grp_general}通用", GroupOrder = 0)]
        public int PeaceCouncilIntervalYears { get; set; } = 1;

        [SettingPropertyInteger("{=crt_set_treason_threshold}叛国预警阈值", 0, 10, "F0", Order = 0, RequireRestart = false,
            HintText = "{=crt_hint_treason_threshold}家族不忠值达到此值触发叛国预警（0-10）。")]
        [SettingPropertyGroup("{=crt_grp_threshold}阈值", GroupOrder = 2)]
        public int TreasonThreshold { get; set; } = 5;

        [SettingPropertyInteger("{=crt_set_impulse_threshold}私人行为冲动阈值", 0, 10, "F0", Order = 1, RequireRestart = false,
            HintText = "{=crt_hint_impulse_threshold}私人战争冲动值达到此值可能触发烧村/伏击/私盟（0-10）。")]
        [SettingPropertyGroup("{=crt_grp_threshold}阈值", GroupOrder = 2)]
        public int ImpulseThreshold { get; set; } = 5;

        // 语言轨收敛史（避免后人重走弯路）：
        //   · 曾有两套：MCM 面板跟游戏语言、自绘界面跟「界面语言」开关 → 实测"面板英文、界面中文"；
        //   · 2026-09-13 一度改为全 MOD 跟随游戏语言（探测游戏语言包）；
        //   · 同日定案：**由本下拉项单一控制**，并用 GameTextOverride 把 MCM 面板的 `crt_*` 键也
        //     改成跟本旋钮 —— 面板 / 自绘界面 / 对话 / 播报四位一体。
        // 注：MCM 的 settings.txt 只按属性名存值，删掉旧项不影响其它设置的值。

        [SettingPropertyBool("{=crt_set_ai_targeting}AI 优先攻打决议目标", Order = 0, RequireRestart = false,
            HintText = "{=crt_hint_ai_targeting}开启后，持有进攻性决议的王国会让部队集中攻打决议指向的据点类型（村镇/城堡/城市/敌国），战略目的性更明确；关闭则恢复原生 AI 的平均进攻行为。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool AiTargetingEnabled { get; set; } = true;

        [SettingPropertyInteger("{=crt_set_target_boost}进攻专注度", 1, 20, "F0", Order = 1, RequireRestart = false,
            HintText = "{=crt_hint_target_boost}调高：部队更死磕决议指定的据点（进攻更果断、更快拿下目标），但过高可能忽视本土防御与后勤；调低：越接近原生 AI 的分散作战，攻防更均衡。1＝接近原生，20＝极度专注。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int ResolutionTargetBoost { get; set; } = 10;

        [SettingPropertyInteger("{=crt_set_mobilization_cost}动员代价强度", 0, 200, "F0", Order = 3, RequireRestart = false,
            HintText = "{=crt_hint_mobilization_cost}档位**跷跷板**的整体强度百分比：**建设/防御**为内政端（繁荣 +6/+3、忠诚治安 +0.5/+0.25，民兵与属村户数同步提升）；**骚扰**为中线、各项归零；**袭击/远征**为军事端（繁荣 −5/−15，忠诚治安随之下滑）；**大远征**另需过准入门槛。100＝标准强度，0＝关闭整机制。玩家与 AI 王国一视同仁。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int MobilizationCostScale { get; set; } = 100;

        [SettingPropertyInteger("{=crt_set_influence_drain}影响力损耗强度", 0, 200, "F0", Order = 4, RequireRestart = false,
            HintText = "{=crt_hint_influence_drain}各档位额外消耗各家族影响力的强度百分比：**除建设外都收**（防御起即有，随档位递增），每日侵蚀家族影响力，让穷兵黩武也付出政治资本——影响力耗尽将难以招募领主、推动议会议题。100＝标准强度，0＝关闭影响力损耗。玩家与 AI 王国一视同仁。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int InfluenceDrainScale { get; set; } = 100;

        [SettingPropertyInteger("{=crt_set_influence_cost}提案影响力强度", 0, 200, "F0", Order = 5, RequireRestart = false,
            HintText = "{=crt_hint_influence_cost}按档位固定的提案影响力代价的整体缩放：骚扰 30 / 袭击 50 / 远征 80 / 大远征 150（建设与防御为 0）。100＝标准，0＝完全免除提案影响力代价，200＝加倍。调低＝强行推进决议更便宜；调高＝更贵。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int InfluenceCostScale { get; set; } = 100;

        /// <summary>
        /// 「逆势提案代价」强度（2026-09-10 新增）：把决议代价与**国情／国家精神**挂钩的程度。
        /// 0＝完全关闭（回到按档位固定价，与本机制加入前一致）；100＝标准强度；200＝加倍。
        /// 调高＝逆着国情硬推更贵、顺势更便宜；**国家精神越低，这个价差越极端**。
        /// </summary>
        [SettingPropertyInteger("{=crt_set_divergence_cost}逆势提案代价", 0, 200, "F0", Order = 7, RequireRestart = false,
            HintText = "{=crt_hint_divergence_cost}让提案代价随「国情契合度」浮动：顺着国情（如厌战时提建设）更便宜，逆着国情（如厌战时提大远征）更贵；国家精神越低，这个价差越极端。0＝关闭（回到按档位固定价），100＝标准，200＝加倍。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int DivergenceCostScale { get; set; } = 100;

        /// <summary>
        /// 「AI 决策极端度」（2026-09-10 新增）：把 AI 的性格偏好与国情倾向**拉开**多少倍。
        /// 0~50＝不放大（AI 会非常中庸，几乎只提建设）；100（默认）＝×2；200＝×4（非常极端）。
        ///
        /// 为什么需要它：特质归一化后各族权重都挤在 (1/3,1/3,1/3) 附近，与任何草案画像的点积都 ≈ 1/3，
        /// 打分退化、argmax 恒取最安全的建设——实测 AI 从未提出过远征，大远征只有玩家提过一次。
        /// 调高＝AI 敢提远征/大远征，各国战略性格分明；调低＝回到人人温和的旧观感。
        /// </summary>
        [SettingPropertyInteger("{=crt_set_ai_spread}AI 决策极端度", 0, 200, "F0", Order = 8, RequireRestart = false,
            HintText = "{=crt_hint_ai_spread}把 AI 的性格偏好与国情倾向拉开多少倍：0~50＝不放大（很中庸，几乎只提建设），100＝×2（默认），200＝×4（各国敢提远征/大远征，战略性格分明）。仅影响 AI 的决策与提案，不影响提案代价的定价。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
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
        [SettingPropertyInteger("{=crt_set_national_fit}国情参与定档", 0, 400, "F0", Order = 9, RequireRestart = false,
            HintText = "{=crt_hint_national_fit}国情（本我/自我/超我）能在多大程度上左右「定哪一档」。同时作用于两条通道：①改变各家族的支持倾向 ②放大国情在最终裁定打分中的权重。0＝关闭（决议实由势力最大那家的性格独断，远征/大远征几乎不会出现）；200＝默认（远征与大远征都有机会）；300~400＝国情近乎独断（会偏向最极端的那一档）。调高＝AI 更听国情。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int NationalFitInfluence { get; set; } = 200;

        /// <summary>
        /// 「决策模块（实验）」（变更案 v1.3.0）：让协防批准与「荣誉型」判定改走统一的决策模块，
        /// 从而**随性格分化**——超我（荣誉/仁慈/慷慨）主导者更重道义，自我（算计）主导者更精算。
        ///
        /// 为什么需要它：旧实现里协防批准写死 `rel >= -20`，所有 AI 君主共用同一条线，
        /// 仁君与暴君在协防上表现**完全一致**——这正是反馈中「国家行为没有区别」的成因之一。
        ///
        /// **默认关闭**（代码规范 §九：新增设置项的默认值必须保持既有行为）。
        /// 测试时请手动开启，并对照各王国的协防批准率：预期离散度上升、且与君主性格相关。
        /// 开关**只影响这两处有行为变化的判定**；家族提案/国情倾向等处的收拢是等价重构，与本开关无关。
        /// </summary>
        [SettingPropertyBool("{=crt_set_decision_module}决策模块（实验）", Order = 14, RequireRestart = false,
            HintText = "{=crt_hint_decision_module}开启后，协防批准与「荣誉型」判定改走统一的决策模块：AI 会按家族性格区别对待（重道义者更愿驰援、精算计者更会算账），不再所有王国共用同一条写死的线。关闭＝保持既有行为（默认关闭，便于对照）。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool DecisionModuleEnabled { get; set; } = false;

        /// <summary>
        /// 五特质性格画像（变更案 v1.5.0，双轨并行 · 实验轨）。
        ///
        /// **默认关闭**（代码规范 §九：新增设置项的默认值必须保持既有行为）。
        ///
        /// 开启＝**领主决策线整体**改走"五特质直算"——族性诊断／家族提案／各家族支持度／
        ///   荣誉型判定／参拍意愿／协防立场，全部改用 5 维五特质画像；
        /// 关闭＝既有行为（3 维），且与本次改动前**逐行一致**。
        ///
        /// 与「决策模块」开关的关系：本开关开启时，领主决策线一律走五维决策模块，
        ///   该开关对领主决策线不再额外生效（它仍管的只是它自己那两处）。
        ///
        /// **国情线两态都保持原样**：国情指数、国情契合、国情倾向、对国政的基线满意度，
        ///   以及各家族支持度里"国情契合度"那一层，全部照旧。
        /// </summary>
        [SettingPropertyBool("{=crt_set_trait_profile}五特质性格画像（实验）", Order = 18, RequireRestart = false,
            HintText = "{=crt_hint_trait_profile}开启后，领主决策改用「勇武／算计／荣誉／仁慈／慷慨」五项特质直算，不再把它们压成三维：不同性格的家族从此在提案、支持度、荣誉、参拍与协防判定上真正分开（此前仁慈／荣誉／慷慨会被平均掉，性格迥异的家族行为雷同）。本开关开启时，「决策模块（实验）」对领主决策线不再额外生效（两者同开＝仍只走五维）；国情相关计算在本开关的两种状态下都不变。关闭＝保持既有行为（默认关闭，便于对照）。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool TraitProfileEnabled { get; set; } = false;

        [SettingPropertyBool("{=crt_set_gold_substitute}允许用钱替代影响力", Order = 6, RequireRestart = false,
            HintText = "{=crt_hint_gold_substitute}开启后，远征可将 50%、大远征可将 100% 的影响力代价改用第纳尔支付；骚扰与袭击不可替代。关闭则一律只收影响力。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool GoldSubstituteEnabled { get; set; } = true;

        [SettingPropertyInteger("{=crt_set_gold_per_influence}影响力兑金比率", 100, 10000, "F0", Order = 10, RequireRestart = false,
            HintText = "{=crt_hint_gold_per_influence}用第纳尔替代 1 点影响力所需的金额。默认 1000（即 1000 第纳尔 = 1 影响力）。调低＝用钱替代更划算（钱多影响力少的家族更容易强推决议）；调高＝替代更贵。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int GoldPerInfluence { get; set; } = 1000;

        [SettingPropertyInteger("{=crt_set_national_fatigue}国民度累积速度", 0, 200, "F0", Order = 11, RequireRestart = false,
            HintText = "{=crt_hint_national_fatigue}国民度（战略疲劳）四项指标的每日累积速度整体缩放：战争疲劳、外交敌意、财政透支、民众厌战。100＝变更案 §四的标准速度；0＝关闭疲劳累积（国民度恒为 0，战争毫无长期代价）；200＝加倍（战争更快拖垮国家）。该缩放只作用于累积速率，自然衰减不受其影响。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int NationalFatigueScale { get; set; } = 100;

        [SettingPropertyInteger("{=crt_set_lobby_influence}游说单票影响力", 0, 100, "F0", Order = 12, RequireRestart = false,
            HintText = "{=crt_hint_lobby_influence}游说拉票时每拉一票消耗多少家族影响力（默认 20）。该影响力 100% 可用第纳尔替代，单价＝「影响力兑金比率」（默认 1000），故单票默认 20000 第纳尔。调高＝游说更贵、更克制；调 0＝游说免费（仅作调试）。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int LobbyInfluencePerVote { get; set; } = 20;

        [SettingPropertyInteger("{=crt_set_clan_weight_cost}家族体量影响", 0, 200, "F0", Order = 13, RequireRestart = false,
            HintText = "{=crt_hint_clan_weight_cost}提案代价随家族体量放大的强度：影响力越高、封地越多的家族，推动一次决议要付出越多。0＝不放大（回到按档位固定值）；100＝标准强度（约每 400 点影响力 +1 倍，封顶 6 倍）；200＝加倍。调高＝大族更不敢穷兵黩武，但你的家族体量大时同样更贵。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int ClanWeightCostScale { get; set; } = 100;

        [SettingPropertyBool("{=crt_set_council_cutscene}圆桌会议过场演出", Order = 2, RequireRestart = false,
            HintText = "{=crt_hint_council_cutscene}触发玩家圆桌会议时播放“建国议事”即时演算过场（贵族围桌议事）；关闭则不再播放，直接进入决议界面。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool CouncilCutsceneEnabled { get; set; } = true;

        [SettingPropertyBool("{=crt_set_fief_auction_v2}分封角逐重构（实验）", Order = 15, RequireRestart = false,
            HintText = "{=crt_hint_fief_auction_v2}开启后，分封拍卖改走「桌上密封出价 + 桌下双向收买/私盟让位 + 君主决断」的新流程：各家按家族资金的 10% 各写各的报价（不再互相覆盖），中标款进君主口袋（不再蒸发），盟约与派系在桌下真的能换来让位。关闭＝保持既有行为（默认关闭，便于对照）。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool FiefAuctionV2Enabled { get; set; } = false;

        [SettingPropertyInteger("{=crt_set_fief_bid_wealth}密封出价占家族资金（%）", 1, 50, "F0", Order = 16, RequireRestart = false,
            HintText = "{=crt_hint_fief_bid_wealth}仅「分封角逐重构」开启时生效。密封出价＝家族资金 × 该比例（默认 10，即一成家底），各家各写各的、互不覆盖。调高＝出价更贵、城池更易流向富家。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int FiefBidWealthPercent { get; set; } = 10;

        [SettingPropertyInteger("{=crt_set_fief_bid_min}参拍资格线（第纳尔）", 0, 1000000, "F0", Order = 17, RequireRestart = false,
            HintText = "{=crt_hint_fief_bid_min}仅「分封角逐重构」开启时生效。绝对金额线，0＝不设线（人人可参拍）。自有出价（资金×一成）够不着这条线时：不愿背债的（荣誉型）弃权，愿背债的申请军功贷款把出价补到线上。此处必须是绝对金额——若写成「资金的百分比」会退化成常量比较（出价本身就是资金的一成），与贫富无关。建议实测本国各家族资金分布后再填。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public int FiefBidMinGold { get; set; } = 0;

        /// <summary>
        /// 「立族（新家族成立）」（变更案 2026-09-20 · 对外 v1.6.0）：**总开关**。
        ///
        /// **默认关闭**（代码规范 §九：新增设置项的默认值必须保持既有行为）。
        ///
        /// 开启＝御前会议议事单新增「立族」议题：让王国多出一个**原生 2 级家族**、
        ///   给它划拨一块封地，此后它像别的家族一样参与政治生活（投票 / 结派 / 参拍，§4.5）。
        /// 关闭＝既有行为，且与本变更前**逐行一致**（口径 8）。
        ///
        /// ⚠️ 本开关是本变更**全部新轨的总闸**，不是"立族议题"专属的功能开关。
        ///   P1 阶段先只接一处：提案资格收口 <see cref="RoundtableEngine.IsPlayerProposer"/>。
        ///   后续步骤（P2 议题准入 / P3 统一装配 / P4 持久化）逐个挂到它之后。
        /// </summary>
        [SettingPropertyBool("{=crt_set_clan_foundation}立族（实验）", Order = 19, RequireRestart = false,
            HintText = "{=crt_hint_clan_foundation}开启后，御前会议可提出「立族」议题：在王国中成立一个新家族并划拨一块封地，新家族此后像其它家族一样参与投票、结派与参拍；同时提案资格收口为「君主或封臣、且非雇佣军」的单一判定（此前雇佣军被误判为可提案）。关闭＝保持既有行为（默认关闭，便于对照）。")]
        [SettingPropertyGroup("{=crt_grp_strategy}战略落实", GroupOrder = 1)]
        public bool ClanFoundationEnabled { get; set; } = false;
    }
}
