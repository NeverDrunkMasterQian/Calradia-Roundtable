using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;                                    // 取名要走反射（Campaign.NameGenerator 是 internal）
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;                     // ChangeOwnerOfSettlementAction / DestroyClanAction
using TaleWorlds.CampaignSystem.CharacterDevelopment;        // DefaultTraits（显式补五特质）
using TaleWorlds.CampaignSystem.ComponentInterfaces;         // ClanTierModel（Tier=2 用原生常数）
using TaleWorlds.CampaignSystem.Extensions;                  // MBEquipmentRosterExtensions（GetBattleEquipments/GetCivilianEquipments）
using TaleWorlds.CampaignSystem.Party;                        // MobileParty.NavigationType（建队落点按陆上选点）
using TaleWorlds.CampaignSystem.Party.PartyComponents;        // LordPartyComponent（⑮ 族长独立化：建领主队伍）
using TaleWorlds.CampaignSystem.Settlements;                 // Settlement
using TaleWorlds.Core;                                       // Banner / Occupation
using TaleWorlds.Library;                                    // MBReadOnlyList<T>（文化旗帜图标池）
using TaleWorlds.Localization;                               // TextObject（族名）
using TaleWorlds.ObjectSystem;                               // MBObjectManager（取定制模板）
using CalradiaRoundtable.Models;

namespace CalradiaRoundtable.Core
{
    /// <summary>
    /// **立族核心 · 定制 NPC 组**（2026-10-02 纯搬移 · P3 §6.5 后续）
    ///
    /// 搬移原则同上：逻辑与注释一字不改、公共 API 与调用点零改动。
    /// 归组依据：只做 4 名定制 NPC（**2 男 2 女**）这一件事 —— 构成（模板/职业档 NpcRole/预算与技能表/perk 授予/技能合成 §4.8 E）＋ 落地（造人注入 → 特质三正两负 → 落点 → 按文化改名）。
    /// 装备见 .Equipment.cs、外貌见 .Appearance.cs。本文件含两段原文，拼接处用一条分隔带标出。
    /// </summary>
    public static partial class ClanFoundationEngine
    {
        /// <summary>
        /// 每族注入的定制 NPC 数（**2026-10-31 用户口径：固定 4 名 ＝ 2 男 2 女**，不随移入数浮动）。
        ///
        /// 旧口径是 3 名全男 ⇒ 用户实机观感「满地图的未婚男青年」；现按 <see cref="CustomNpcSlots"/> 固定
        /// 2 男 2 女，并让新增的第 4 名固定走**内政主管**档（前三名仍是战将 / 统帅 / 内政主管）。
        /// ⚠️ 性别由**模板的 `is_female`** 决定（`HeroCreator.CreateSpecialHero` 没有性别参数），
        /// 故 XML 里必须有对应的 4 个**女性壳**（`clanfound_lord_shell_female_*`）。
        /// </summary>
        private const int CustomNpcCount = 4;

        /// <summary>注入时的年龄——**必须成年**，否则"保底成年 ≥ 3"失效、整个设计目的落空（§4.8 A）。</summary>
        private const int CustomNpcAge = 24;

        /// <summary>
        /// 兜底模板 id —— **壳也取不到时**的最后一档（旧模板 A 通用兜底，仍在册，见 XML【冻结区】）。
        ///
        /// ⚠️ 兜底优先级（2026-09-25 重构后）：4 个壳 → 本兜底 → **报错中止**（不静默造白板人）。
        /// 它只提供"能造人的骨架"：技能由 <see cref="ApplyComposedSkills"/> 整段覆盖。
        /// </summary>
        private const string FallbackTemplateId = "clanfound_lord_template";

        /// <summary>
        /// 4 个**壳**的 id 前缀（**2026-09-25 重构**）——完整 id = 前缀 ＋ 编队后缀。
        ///
        /// ⚠️ 必须与 <see cref="CustomNpcTemplatePrefix"/>（`clanfound_lord`）**同前缀**：
        /// <see cref="IsOurInjectedNpc"/> 靠它认领"我们自己造的英雄"（空名 / 头像 / 性格自愈）。
        /// 新壳若另起前缀，老档自愈会**静默漏掉**新造的人。
        /// </summary>
        private const string ShellTemplatePrefix = "clanfound_lord_shell_";

        /// <summary>诺德文化 id（`Culture.nord` · War Sails DLC 的独立王国）——**海战技能只发这一家**。</summary>
        private const string NordCultureId = "nord";

        /// <summary>
        /// 海战三技能的真 id（**水兵 / 大副 / 船长**）。
        /// ⚠️ 由 **`NavalDLC.dll` 注册**：反射实证 `TaleWorlds.Core.DefaultSkills` 里**只有原版 18 项**，
        /// 没有这三项 ⇒ 未装 DLC 时 `GetObject` 回 **null**，必须整组跳过（口径同装备红线）。
        /// ⚠️ 用户口中的"船长"对应 id 是 **`Shipmaster`**（不是 `Captain`——那是物品名 `captain_sword`）。
        /// </summary>
        private static readonly string[] NavalSkillIds = { "Mariner", "Boatswain", "Shipmaster" };

        /// <summary>诺德专用**自带**装备集 id（不引 DLC 独有对象，见 ModuleData/clanfound_equipment_sets.xml）。</summary>
        private const string NordEquipmentRosterId = "clanfound_nord_equipment";

        /// <summary>定制 NPC 模板 id 的公共前缀（`clanfound_lord_&lt;cultureId&gt;` 与兜底 `clanfound_lord_template` 都带它）。
        /// 自愈时用它**认领我们自己造的英雄**，见 <see cref="IsOurInjectedNpc"/>。</summary>
        private const string CustomNpcTemplatePrefix = "clanfound_lord";

        /// <summary>
        /// 中立文化 id（SandBoxCore/spcultures.xml 原生定义）。**只用于家族旗图标池的兜底**：
        /// 母家文化的 `possible_clan_banner_icon_ids` 被现有家族占满时改取它这一池
        /// （用户 2026-09-21 口径："如果没有可用的，再从中立里面随机"）。
        /// </summary>
        private const string NeutralCultureId = "neutral_culture";

        /// <summary>
        /// 定制 NPC 的**档位**（4 个名额）——一把尺子同时管住"技能模板"与"装备风味"，
        /// 保证两边不会各说各话（技能模板 B 拿了战将的重甲就会四不像）。
        /// 口径照《设计-立族NPC加点表》：三套模板 Σ 技能值都是 1920，只差**投向**。
        /// </summary>
        private enum NpcRole
        {
            /// <summary>战将档 —— 主模板 A（文化近战/骑兵取向）；装备复刻本文化的 **步兵 / 骑兵** 顶级兵。</summary>
            Vanguard = 0,

            /// <summary>游侠档 —— 装备复刻本文化的 **骑兵 / 弓骑兵 / 弓箭手** 顶级兵；
            /// **技能模板随装备类别选**（远程类 → 模板 B 弓手统领；近战类 → 主模板 A，
            /// 见 <see cref="PickTemplateForRole"/>，2026-09-25 订正）。</summary>
            Ranger = 1,

            /// <summary>总管档 —— 模板 C 内政总管（文治拉满、战力仅基础值）；装备复刻本文化的 **弓骑兵 / 弓箭手** 顶级兵。</summary>
            Steward = 2,
        }

        /// <summary>
        /// **一次立族的 4 个名额：性别 ＋ 档位**（**2026-10-31 用户口径**：`改成固定2男2女`）。
        ///
        /// 排布：**前两名男性（战将 / 统帅）、后两名女性（内政主管 ×2）**——
        /// 新增的第 4 名固定内政主管档（用户口径："我们新加的这个新的NPC就固定内政主管的模板"）。
        ///
        /// ⚠️ **顺序即注入顺序**：`[立族·成立] 定制 NPC[1..4]` 与之一一对应。
        /// ⚠️ **不要再用 `i % 3` 硬算档位**：那样第 4 名会绕回战将，且男女比例不可控（旧口径的成因）。
        /// </summary>
        private static readonly NpcSlot[] CustomNpcSlots =
        {
            new NpcSlot(false, NpcRole.Vanguard),   // NPC[1] 男 · 战将
            new NpcSlot(false, NpcRole.Ranger),     // NPC[2] 男 · 统帅
            new NpcSlot(true,  NpcRole.Steward),    // NPC[3] 女 · 内政主管
            new NpcSlot(true,  NpcRole.Steward),    // NPC[4] 女 · 内政主管（新增）
        };

        /// <summary>一个注入名额（性别 ＋ 档位），供 <see cref="CustomNpcSlots"/> 使用。</summary>
        private readonly struct NpcSlot
        {
            public readonly bool Female;
            public readonly NpcRole Role;

            public NpcSlot(bool female, NpcRole role)
            {
                Female = female;
                Role = role;
            }
        }

        /// <summary>
        /// **档位 → 本文化兵种类别的优先序**（单一数据源：改这一张表就改掉三档取向）。
        ///
        /// 口径来自用户 2026-09-21 口述：「三个角色分别是战将、统帅、总管，他们的装备应该对应的是
        /// **步兵/骑兵，骑兵/弓骑兵，弓骑兵/弓箭手**」——即
        ///   · **战将 Vanguard** → 步兵 / 骑兵；
        ///   · **统帅 Ranger**（代码内名 `Ranger`、界面文案"弓手统领"）→ 骑兵 / 弓骑兵；
        ///   · **总管 Steward** → 弓骑兵 / 弓箭手。
        ///
        /// ⚠️ **2026-09-21 实机订正（㉞）——每档末位必须补上"与该档技能取向同族"的类别**：
        /// 原表只照用户口述的"骑兵 / 弓骑兵"排，遇上**天生缺骑兵与弓骑**的文化（诺德，见下）
        /// 便整档掉进兜底，于是 **`Ranger` 档（模板 B，弓 210）复刻到了 `nord_berserkr`（Infantry，
        /// 主手狂熊斧）——技能表给足弓、装备里却没有弓**：实机表现就是"一个新家族成员挂着 200+ 弓术
        /// 却抱着斧头穿步兵甲"。现每档末位都补技能同族类别：`Ranger` 补 `Ranged`（他本就该拿弓）、
        /// `Steward` 补 `Infantry`（诺德只有 1 个 `Ranged` 兵种，三人都挤远程类就只能撞同一套装备）。
        /// **顺序依然有意义**：用户口述的偏好在前，技能同族的兜底在后。
        ///
        /// ⚠️ 两份候选是**有序回落**，不是"二选一随便挑"：先在**第一类**里找顶级兵，找不到才退**第二类**。
        /// ⚠️ **有的文化天生缺类**——诺德（War Sails DLC）兵种树**只有 Infantry 与 Ranged**
        /// （顶级 = `nord_huscarl` 31 级 / `nord_skathi` 26 级；**没有任何骑兵与弓骑**，
        /// 见 `NavalDLC\ModuleData\naval_characters.xml`）⇒ 三档都可能出现"候选类别一个都取不到"的情况，
        /// 由 <see cref="PickTopTroopForRole"/> 末段的"本文化等级最高的可用兵"兜底，**不会留空**；
        /// 该兜底**会打告警**（㉞ 补），因为它是"技能取向与装备不符"的唯一残余来源。
        /// </summary>
        private static readonly Dictionary<NpcRole, FormationClass[]> RoleTroopClassPreference =
            new Dictionary<NpcRole, FormationClass[]>
            {
                // 战将：近战（模板 A 单手/双手/长杆 100，弓 10）
                { NpcRole.Vanguard, new[] { FormationClass.Infantry,    FormationClass.Cavalry     } },
                // 统帅：远程（模板 B 弓 210）——末位 `Ranged` 专防"缺类文化把弓手配成斧头兵"
                { NpcRole.Ranger,   new[] { FormationClass.Cavalry,     FormationClass.HorseArcher,
                                            FormationClass.Ranged      } },
                // 总管：弓骑/弓手（模板 C 含弓弩基础）——末位 `Infantry` 是"缺类文化不撞款"的退路
                { NpcRole.Steward,  new[] { FormationClass.HorseArcher, FormationClass.Ranged,
                                            FormationClass.Infantry    } },
            };

        // ══════════════════════════════════════════════════════════════════
        //  §4.8 E · 定制 NPC **技能合成**（**2026-09-25 重构** · 正交两表交互）
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// **战斗面**（4 套）——只写"战斗八项"，与 <see cref="CivilProfile"/> **正交**。
        ///
        /// 用户 2026-09-25 口径原文：「模板只需要四套……**步兵一套、骑兵一套、弓手一套、弓骑兵一套**，
        /// 这是**战斗技能模板**；然后是**内政模板三套**既战将、总管、统帅，这样就可以**两套模板交互**，
        /// 自然产生不同的变化」。
        ///
        /// ⇒ 4 × 3 = **12 种组合由代码交叉产生**，XML 只留 4 个壳（壳要 4 个的唯一原因见
        ///   `ModuleData/clanfound_npc_templates.xml`【现行】段：`default_group` 运行时改不了）。
        ///
        /// ⚠️ 决策沿革（**勿按废案改码**）：2026-09-25 上午的方案是"11 套模板、一套写满 18 项技能，
        ///    由 `PickTemplatesForCulture` / `PickTemplateForRole` 按文化 / 兵种类别挑一套"——它有两个病：
        ///    ① 组合数（4 战斗 × 3 内政 = 12）一旦要全撑开就得写 12 套 XML；② 每套都是 18 项重复数值，
        ///    改一次口径要动 N 处。用户当日裁决改为"**技能运行时套用**"（反编译实证
        ///    `Hero.ClearSkills()` / `Hero.SetSkillValue()` 都是 public，与装备复刻同构）。
        /// </summary>
        private enum CombatProfile
        {
            /// <summary>步兵面 —— 单手 / 双手 / 长杆 ＋ 跑动。</summary>
            Infantry = 0,

            /// <summary>骑兵面 —— 长杆 / 骑术 ＋ 单手。</summary>
            Cavalry = 1,

            /// <summary>弓手面 —— 弓 / 弩 ＋ 投掷。</summary>
            Ranged = 2,

            /// <summary>弓骑面 —— 弓 / 投掷 ＋ 骑术。</summary>
            HorseArcher = 3,
        }

        /// <summary>
        /// **内政面**（3 套）——只写"内政十项"，与 <see cref="CombatProfile"/> 正交，
        /// 与档位 <see cref="NpcRole"/> **一一对位**（战将 / 统帅 / 总管），见 <see cref="CivilProfileOf"/>。
        /// </summary>
        private enum CivilProfile
        {
            /// <summary>战将 —— 战术 · 统御 · 魅力为主。</summary>
            General = 0,

            /// <summary>统帅 —— 统御 · 战术 · 侦察 · 流氓为主。</summary>
            Marshal = 1,

            /// <summary>总管 —— 管理 · 医疗 · 工程 · 交易为主。</summary>
            Steward = 2,
        }

        /// <summary>战斗面总预算（每套 Σ；四套**同预算**，只差投向）。</summary>
        private const int CombatBudget = 540;

        /// <summary>内政面总预算（每套 Σ）。战斗 540 ＋ 内政 1380 = **1920**，与旧模板 A **同预算**（强弱不变）。</summary>
        private const int CivilBudget = 1380;

        /// <summary>海战三技能的**总额上限**（**额外加** · **仅诺德**；用户 2026-09-25："总和不超过 350"）。</summary>
        private const int NavalSkillBudget = 350;

        /// <summary>海战三技能的**每项下限**（随机分配时保底，避免"一项 350、另两项 0"这种一眼假的分配）。</summary>
        private const int NavalSkillFloor = 40;

        /// <summary>
        /// **文化 → 允许的战斗面**（2026-09-25 新增）。**不在表里**的文化 = 四类全允许。
        ///
        /// 用户口径（2026-09-25）：「如果文化为**诺德**，就在调用模板的时候**去掉骑兵和弓骑兵**」。
        /// 事实依据（当日实测 `NavalDLC/ModuleData/naval_characters.xml` 的 `default_group` 分布）：
        /// 诺德兵种 **步兵 124 / 弓手 13 / 骑兵 1 / 弓骑 0** —— 本条几乎是把"自然结果"写死。
        /// 但仍**显式白名单**：否则将来 DLC 补了骑兵兵种，这里会**无声漂移**
        /// （"诺德突然冒出骑兵统领"这类症状最难查，而且技能与装备会一起漂）。
        /// </summary>
        private static readonly Dictionary<string, FormationClass[]> CultureCombatWhitelist =
            new Dictionary<string, FormationClass[]>
            {
                { NordCultureId, new[] { FormationClass.Infantry, FormationClass.Ranged } },
            };

        /// <summary>该文化是否允许这个兵种类别 / 战斗面（白名单缺省 = 全允许）。</summary>
        private static bool IsCombatClassAllowed(CultureObject culture, FormationClass cls)
        {
            if (culture == null || string.IsNullOrEmpty(culture.StringId)) return true;
            if (!CultureCombatWhitelist.TryGetValue(culture.StringId, out var allowed) || allowed == null)
                return true;
            return allowed.Contains(cls);
        }

        /// <summary>兵种类别 → **战斗面**（`General` 等非战斗编队一律按步兵面处理）。</summary>
        private static CombatProfile CombatProfileOf(FormationClass cls)
        {
            if (cls == FormationClass.Cavalry) return CombatProfile.Cavalry;
            if (cls == FormationClass.HorseArcher) return CombatProfile.HorseArcher;
            if (cls == FormationClass.Ranged) return CombatProfile.Ranged;
            return CombatProfile.Infantry;
        }

        /// <summary>
        /// 档位 → **内政面**（战将 / 统帅 / 总管）。
        /// ⚠️ **与战斗面正交**：同一档位的三个人可能落到不同战斗面（装备取向决定），
        /// 同一种兵也可能配不同内政面 —— 这正是用户要的"**两套模板交互，自然产生变化**"。
        /// </summary>
        private static CivilProfile CivilProfileOf(NpcRole role)
        {
            if (role == NpcRole.Ranger) return CivilProfile.Marshal;    // 统帅
            if (role == NpcRole.Steward) return CivilProfile.Steward;   // 总管
            return CivilProfile.General;                                // 战将
        }

        /// <summary>
        /// 战斗面 → **壳 id**（取不到壳时退 <see cref="FallbackTemplateId"/>；再取不到返回 null，
        /// 由调用方**报错中止**——不静默造白板人）。
        /// </summary>
        private static string PickShellId(CombatProfile combat, bool female)
        {
            string suffix;
            switch (combat)
            {
                case CombatProfile.Cavalry: suffix = "cavalry"; break;
                case CombatProfile.Ranged: suffix = "ranged"; break;
                case CombatProfile.HorseArcher: suffix = "horsearcher"; break;
                default: suffix = "infantry"; break;
            }
            string expected = ShellTemplatePrefix + (female ? "female_" : "") + suffix;
            string id = ResolveTemplateId(expected);
            if (id != null) return id;

            // **2026-10-31**：女性壳取不到（多半是只换 DLL 未部署 XML）⇒ 记错并回落**同战斗面的男性壳**。
            // 宁可性别配比漂移，也不要少一个人；但**必须留痕**（与"不静默造白板人"同一条红线）。
            if (female)
            {
                string maleId = ResolveTemplateId(ShellTemplatePrefix + suffix);
                if (maleId != null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·壳] 女性壳取不到（期望 id={expected}）⇒ 回落**男性壳**「{maleId}」："
                        + "本次立族的 2 男 2 女配比会漂成男性（多半是只换 DLL 未部署 XML）。");
                    return maleId;
                }
            }

            id = ResolveTemplateId(FallbackTemplateId);
            // **P2-22（2026-10-01 交叉审核）**：**走兜底必须留痕** —— 兜底模板在 prefab 侧是
            // `default_group="Cavalry"`，而 `default_group` **运行时不可改**（§十八 E 已实证）⇒
            // 战将/游侠/总管会**全部落到骑兵编队**，技能与装备却仍按代码写对：又一处"取向脱钩"，
            // 而原先**完全无痕迹**（告警只在"连兜底都取不到"时才打，文案也与实际路径不符）。
            if (id != null)
                RoundtableDiagnostics.LogError(
                    $"[立族·壳] 战斗面 {combat} 的壳取不到（期望 id={expected}）⇒ 回落兜底壳「{id}」"
                    + "（该壳 default_group=Cavalry ⇒ **编队取向会与技能/装备脱钩**）。"
                    + "多半是只换 DLL 未换 XML，或 SubModule.xml 的 prefab 注册写歪。");
            // 连兜底也取不到 ⇒ 返回 null，由调用方报错中止（不静默造白板人）
            return id;
        }

        /// <summary>
        /// **战斗面数值表**（**单一数据源**；四套 Σ 均为 <see cref="CombatBudget"/>）。
        ///
        /// 改这里即改"战斗取向"——**不必动 XML**（壳里的同名八项只用于造人时反推等级 / 属性，会被本表覆盖）。
        /// ⚠️ 八项之外**一律不写**：清单外的技能由 <see cref="CivilTable"/> 负责，两张表**无交集**。
        /// </summary>
        private static Dictionary<SkillObject, int> CombatTable(CombatProfile profile)
        {
            var t = new Dictionary<SkillObject, int>();
            switch (profile)
            {
                case CombatProfile.Cavalry:      // 长杆 / 骑术双高；弓弩不练；跑动最低（骑在马上）
                    t[DefaultSkills.OneHanded] = 110; t[DefaultSkills.TwoHanded] = 40;
                    t[DefaultSkills.Polearm] = 160;   t[DefaultSkills.Bow] = 10;
                    t[DefaultSkills.Crossbow] = 10;   t[DefaultSkills.Throwing] = 30;
                    t[DefaultSkills.Riding] = 140;    t[DefaultSkills.Athletics] = 40;
                    break;
                case CombatProfile.Ranged:       // 弓 / 弩 / 投掷三高；近战仅自保
                    t[DefaultSkills.OneHanded] = 60;  t[DefaultSkills.TwoHanded] = 30;
                    t[DefaultSkills.Polearm] = 20;    t[DefaultSkills.Bow] = 170;
                    t[DefaultSkills.Crossbow] = 120;  t[DefaultSkills.Throwing] = 40;
                    t[DefaultSkills.Riding] = 20;     t[DefaultSkills.Athletics] = 80;
                    break;
                case CombatProfile.HorseArcher:  // 弓 / 投掷 ＋ 骑术（马上火力）；近战最低
                    t[DefaultSkills.OneHanded] = 40;  t[DefaultSkills.TwoHanded] = 20;
                    t[DefaultSkills.Polearm] = 40;    t[DefaultSkills.Bow] = 170;
                    t[DefaultSkills.Crossbow] = 10;   t[DefaultSkills.Throwing] = 110;
                    t[DefaultSkills.Riding] = 130;    t[DefaultSkills.Athletics] = 20;
                    break;
                default:                         // Infantry：单手 / 双手 / 长杆 ＋ 跑动
                    t[DefaultSkills.OneHanded] = 130; t[DefaultSkills.TwoHanded] = 120;
                    t[DefaultSkills.Polearm] = 100;   t[DefaultSkills.Bow] = 10;
                    t[DefaultSkills.Crossbow] = 10;   t[DefaultSkills.Throwing] = 20;
                    t[DefaultSkills.Riding] = 30;     t[DefaultSkills.Athletics] = 120;
                    break;
            }
            return t;
        }

        /// <summary>**内政面数值表**（**单一数据源**；三套 Σ 均为 <see cref="CivilBudget"/>）。</summary>
        private static Dictionary<SkillObject, int> CivilTable(CivilProfile profile)
        {
            var t = new Dictionary<SkillObject, int>();
            switch (profile)
            {
                case CivilProfile.Steward:   // 总管：管理 / 医疗 / 工程 / 交易
                    t[DefaultSkills.Tactics] = 100;     t[DefaultSkills.Scouting] = 100;
                    t[DefaultSkills.Roguery] = 10;      t[DefaultSkills.Leadership] = 100;
                    t[DefaultSkills.Charm] = 150;       t[DefaultSkills.Trade] = 200;
                    t[DefaultSkills.Steward] = 240;     t[DefaultSkills.Medicine] = 230;
                    t[DefaultSkills.Engineering] = 240; t[DefaultSkills.Crafting] = 10;
                    break;
                case CivilProfile.Marshal:   // 统帅：统御 / 战术 / 侦察 / 流氓
                    t[DefaultSkills.Tactics] = 220;     t[DefaultSkills.Scouting] = 220;
                    t[DefaultSkills.Roguery] = 150;     t[DefaultSkills.Leadership] = 240;
                    t[DefaultSkills.Charm] = 180;       t[DefaultSkills.Trade] = 20;
                    t[DefaultSkills.Steward] = 150;     t[DefaultSkills.Medicine] = 100;
                    t[DefaultSkills.Engineering] = 90;  t[DefaultSkills.Crafting] = 10;
                    break;
                default:                     // General 战将：战术 / 统御 / 魅力
                    t[DefaultSkills.Tactics] = 240;     t[DefaultSkills.Scouting] = 180;
                    t[DefaultSkills.Roguery] = 20;      t[DefaultSkills.Leadership] = 240;
                    t[DefaultSkills.Charm] = 200;       t[DefaultSkills.Trade] = 20;
                    t[DefaultSkills.Steward] = 160;     t[DefaultSkills.Medicine] = 160;
                    t[DefaultSkills.Engineering] = 150; t[DefaultSkills.Crafting] = 10;
                    break;
            }
            return t;
        }

        /// <summary>
        /// **海战三技能随机分配**（用户 2026-09-25 口径：**仅诺德** · **额外加** · Σ ≤ <see cref="NavalSkillBudget"/>）。
        ///
        /// ⚠️ 三个技能（`Mariner` / `Boatswain` / `Shipmaster`）**由 `NavalDLC.dll` 注册** —— 反射实证
        /// `TaleWorlds.Core.DefaultSkills` 里**只有原版 18 项**，没有这三项 ⇒ 未装 War Sails 时
        /// `GetObject` 回 **null**，此时**整组跳过**（不是"给 0"）。口径同装备红线：
        /// **绝不引用只在一个版本存在的对象**。
        /// ⚠️ 分配法：每项先保底 <see cref="NavalSkillFloor"/>，余量"随机切两刀"分三份后**洗牌**——
        /// 若不洗牌，第一项总是拿 `[0,余量]` 上的均匀值，后两项只是残差 ⇒ "水兵系统性偏高"。
        /// </summary>
        /// <returns>三项技能 → 值；**不该发 / 发不了**（非诺德、未装 DLC）时返回 null。</returns>
        private static Dictionary<SkillObject, int> RollNavalSkills(CultureObject culture)
        {
            if (culture == null || culture.StringId != NordCultureId) return null;

            var objs = new SkillObject[NavalSkillIds.Length];
            for (int i = 0; i < NavalSkillIds.Length; i++)
            {
                objs[i] = MBObjectManager.Instance?.GetObject<SkillObject>(NavalSkillIds[i]);
                if (objs[i] == null) return null;   // 未装 DLC（或技能被改名）⇒ 整组跳过
            }

            int rest = NavalSkillBudget - NavalSkillFloor * objs.Length;
            int a = rest > 0 ? MBRandom.RandomInt(rest + 1) : 0;
            int b = rest - a > 0 ? MBRandom.RandomInt(rest - a + 1) : 0;
            int c = rest - a - b;
            var extra = new[] { a, b, c };
            for (int i = extra.Length - 1; i > 0; i--)          // Fisher–Yates 洗牌（见上面"⚠️ 分配法"）
            {
                int j = MBRandom.RandomInt(i + 1);
                int tmp = extra[i]; extra[i] = extra[j]; extra[j] = tmp;
            }

            var result = new Dictionary<SkillObject, int>();
            for (int i = 0; i < objs.Length; i++)
                result[objs[i]] = NavalSkillFloor + extra[i];
            return result;
        }

        /// <summary>**P2-23**：`Hero.SetPerkValueInternal` 的缓存（**internal** ⇒ 只能反射；取不到则为 null）。</summary>
        private static System.Reflection.MethodInfo _setPerkValue;

        /// <summary>**P2-23**：「无该 API」的说明只写一次。</summary>
        private static bool _perkApiLogged;

        /// <summary>
        /// **按最终技能值补 perk**（**P2-23 / 2026-10-01 交叉审核**）。
        ///
        /// 为什么必须补：反编译实证 `ClearSkills()` / `SetSkillValue()` **只写 `Hero._heroSkills`**、
        /// **不触发 `PerkHelper`** ⇒ 技能 Σ1920 的定制 NPC 原先**一个 perk 都没有**，而同技能值的原版领主
        /// **满 perk**（perk 是 Bannerlord 主要的战力／内政来源）⇒ 观感与战力都明显弱于"同级真人"。
        ///
        /// 规则（照原版语义）：遍历 `PerkObject.All`，**技能值 ≥ `RequiredSkillValue`** 即授予；
        /// **同层二选一**（`AlternativePerk`）只授先满足的那一条（免得同层两条互斥 perk 同时挂上）；
        /// 跳过 `IsTrash` 项。
        ///
        /// ⚠️ 授予走**反射**：公开侧只有 `GetPerkValue` / `ClearPerks`，写入的
        ///    `Hero.SetPerkValueInternal(PerkObject,Bool)` 是 **internal**（已反射实证）⇒ 用缓存的
        ///    `MethodInfo` 调用；取不到或单条失败都**不影响造人**，只留痕（与 §七"反射 + 留痕"体例一致）。
        /// </summary>
        private static void GrantPerksForSkills(Hero hero, Dictionary<SkillObject, int> skills)
        {
            if (hero == null || skills == null || skills.Count == 0) return;

            try
            {
                var all = PerkObject.All;
                if (all == null || all.Count == 0) return;      // 战役未就绪（DefaultPerks 尚未初始化）

                if (_setPerkValue == null)
                {
                    _setPerkValue = typeof(Hero).GetMethod("SetPerkValueInternal",
                        System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Public);
                }
                if (_setPerkValue == null)
                {
                    if (!_perkApiLogged)
                    {
                        _perkApiLogged = true;
                        RoundtableDiagnostics.LogError(
                            "[立族·成立] 本版本取不到 `Hero.SetPerkValueInternal` ⇒ 定制 NPC **只清 perk、不补 perk**"
                            + "（技能仍正确）。这条偏差记在 §十八 的已知偏差里，供日后复核游戏 API。");
                    }
                    return;
                }

                int granted = 0, skippedAlt = 0, failed = 0;
                var taken = new HashSet<PerkObject>();
                foreach (var perk in all)
                {
                    if (perk == null || perk.IsTrash || perk.Skill == null) continue;
                    if (!skills.TryGetValue(perk.Skill, out int val) || val < perk.RequiredSkillValue) continue;
                    if (perk.AlternativePerk != null && taken.Contains(perk.AlternativePerk)) { skippedAlt++; continue; }

                    try { _setPerkValue.Invoke(hero, new object[] { perk, true }); taken.Add(perk); granted++; }
                    catch { failed++; }
                }

                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 已按最终技能补 perk：{hero.Name} 授 **{granted}** 条"
                    + (skippedAlt > 0 ? $"（同层二选一另跳过 {skippedAlt} 条）" : "")
                    + (failed > 0 ? $"，**{failed} 条授予失败**" : ""));
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 补 perk 异常（已吞，不影响造人）：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **把两张表合成后写进英雄**（2026-09-25 新增）——`InjectCustomNpcs` 里"文化覆盖"之后的第二步。
        ///
        /// 为什么改成运行时写：反编译实证 `Hero.ClearSkills()` / `Hero.SetSkillValue(SkillObject,int)`
        /// 都是 **public** ⇒ 技能与装备**一样可以"造人后整体套用"**，不必"每个组合一个 XML 模板"
        /// （旧方案 11 套模板 = 11 份重复的 18 项数值，改一次口径要动 N 处）。
        ///
        /// 顺序：**清空** → 战斗面 → 内政面 → 海战（仅诺德）→ 返回读数串（供日志核对）。
        /// ⚠️ 两张表**无交集**（战斗八项 ∩ 内政十项 = ∅）⇒ 是"拼"，不存在"谁覆盖谁"的隐式规则；
        ///    若日后往某张表里塞进另一张也有的技能，**后者静默覆盖前者**——故新增技能项必须归口一处。
        /// ⚠️ **等级 / 属性 / 专精不重算**：`HeroDeveloper.SetInitialLevelFromSkills()` /
        ///    `DistributeUnspentFocusPoints()` 都是 **internal**（调不到）。造人时游戏已按**壳里的战斗八项**
        ///    反推过一次（Σ 540）⇒ 等级 / 属性比"按 Σ1920 反推"**略低但有界**，属**保守**偏差，
        ///    不会造出超强 NPC。要精确对齐需另补常数（刻意未做，见 docs/design/设计-立族NPC加点表.md §6）。
        /// </summary>
        private static string ApplyComposedSkills(Hero hero, CultureObject culture, NpcRole role, CombatProfile combat)
        {
            if (hero == null) return "技能未写（hero 为 null）";

            var civil = CivilProfileOf(role);
            var combatTable = CombatTable(combat);
            var civilTable = CivilTable(civil);
            var naval = RollNavalSkills(culture);

            try
            {
                hero.ClearSkills();
                // **P2-23（2026-10-01 交叉审核）**：**连壳模板可能残留的 perk 一并清掉** ——
                // `ClearSkills()` / `SetSkillValue()` 只碰 `Hero._heroSkills`（反编译实证），而 perk 是逐条
                // 记在 `Hero._heroPerks` 上的 ⇒ 壳模板带进来的 perk 会**与新技能错配**（例如"弓 25 解锁"的
                // perk 挂在弓被改成 5 的英雄身上）。清空之后由 `GrantPerksForSkills` 按新技能重补。
                hero.ClearPerks();
                foreach (var kv in combatTable) if (kv.Key != null) hero.SetSkillValue(kv.Key, kv.Value);
                foreach (var kv in civilTable) if (kv.Key != null) hero.SetSkillValue(kv.Key, kv.Value);
                if (naval != null)
                    foreach (var kv in naval) if (kv.Key != null) hero.SetSkillValue(kv.Key, kv.Value);
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 技能合成失败（{hero.Name}）：{ex.GetType().Name}: {ex.Message}");
                return $"技能合成**失败**（战斗面 {combat} / 内政面 {civil}）——见上一行日志";
            }

            // **P2-23（2026-10-01 交叉审核）**：技能写完后**按最终技能值补 perk**（壳模板残留的 perk 已在上面清掉）。
            var finalSkills = new Dictionary<SkillObject, int>();
            foreach (var kv in combatTable) if (kv.Key != null) finalSkills[kv.Key] = kv.Value;
            foreach (var kv in civilTable) if (kv.Key != null) finalSkills[kv.Key] = kv.Value;
            if (naval != null) foreach (var kv in naval) if (kv.Key != null) finalSkills[kv.Key] = kv.Value;
            GrantPerksForSkills(hero, finalSkills);

            int sumCombat = combatTable.Values.Sum();
            int sumCivil = civilTable.Values.Sum();

            // **预算配平保险丝**（2026-09-25）：两张表的 Σ 必须各自等于预算，否则"改数值时漏配平"
            // 会让 NPC 强弱**无声漂移**（Σ 涨了=凭空变强，Σ 掉了=变弱），而这种漂移在游戏里看不出来。
            if (sumCombat != CombatBudget || sumCivil != CivilBudget)
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] ⚠️ 技能表预算不符：战斗 {sumCombat}/{CombatBudget}、内政 {sumCivil}/{CivilBudget}"
                    + $"（战斗面 {combat} / 内政面 {civil}）——改数值时忘了配平，强弱会漂，请对照 CombatTable / CivilTable");

            string head = $"战斗面 {combat}(Σ{sumCombat})＋内政面 {civil}(Σ{sumCivil})＝Σ{sumCombat + sumCivil}";
            if (naval == null)
                return head + "｜海战 未发（非诺德 或 未装 War Sails）";

            return head
                 + $"｜海战额外 {string.Join("+", naval.Select(kv => $"{kv.Key.StringId} {kv.Value}"))}"
                 + $"（Σ{naval.Values.Sum()}）";
        }


        // ────────────────── 以下为同一职责的后半段（原文两段拼接处）──────────────────

        /// <summary>
        /// **注入定制 NPC**（§4.8 ⑨）——按文化取模板造人，并**显式补五特质**。
        ///
        /// ⚠️ **为什么必须显式补特质**：`DefaultHeroCreationModel.GetTraitsForHero` **只在
        /// `hero.Mother != null` 时**补特质，而这些是**无父母**的新造英雄 ⇒ 不补就**性格全 0**，
        /// 在政治上完全不可预测（§4.8 F）。这正是模板 XML **刻意不写 `<Traits>`** 的原因。
        ///
        /// ⚠️ **文化赋值是幂等保险**：模板 culture 天然等于母家文化，但若母家文化判定与模板选取
        /// 出现不一致，这一行能兜住（§4.8 E）。
        ///
        /// **四个名额各占一档，固定 2 男 2 女**（**2026-10-31 用户口径**，取代 2026-09-21 的"三名"）：
        ///   ① `Vanguard` 战将（男）／② `Ranger` 统帅（男）／③ `Steward` 内政主管（女）／④ `Steward` 内政主管（女，新增）。
        /// 性别**由女性壳的 `is_female` 决定**（`HeroCreator.CreateSpecialHero` 没有性别参数）——
        /// 新增的 4 个 `clanfound_lord_shell_female_*` 与同名男性壳一一对应，只差性别。
        /// 四档同时喂给 <see cref="AssignNpcEquipment"/>，保证"技能取向"与"装备风味"一致——
        /// ⚠️ 但"一致"**不是自动成立的**：它依赖 <see cref="RoleTroopClassPreference"/> 每档末位
        /// 都带上技能同族类别，否则缺类文化（诺德无骑兵/弓骑）会把弓手档配成斧头兵（㉞ 实机订正）。
        ///
        /// **性格各异**（2026-09-21 补）：四人由 <see cref="ApplyFounderTraits"/> 各抽一套
        /// "三正两负"组合，并通过 `usedTraitCombos` 台账保证互不撞套（性格完全相同已属缺陷）。
        ///
        /// **外貌**（2026-09-21 补）：模板里的脸 key 与 hair/beard/tattoo 标签**只算占位初值**，
        /// 造人后由 <see cref="ApplyCultureAppearance"/> 按**本次母家文化**重设——
        /// 否则七个文化的人会长得一模一样（所有模板共用同一个 key）。
        /// </summary>
        private static List<Hero> InjectCustomNpcs(Clan newClan, CultureObject culture, Settlement settlement,
            int count = 0)
        {
            // **2026-10-31 用户口径**：固定 4 名 ＝ 2 男 2 女（见 `CustomNpcSlots`）。
            // `count` 仍接受政体档案传入，但**上限锁死在名额表长度**——多传不会多造；
            // 少传（历史调用 0/负数）回落常量。
            if (count <= 0) count = CustomNpcCount;
            if (count > CustomNpcSlots.Length)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 注入数 {count} 超过固定名额 {CustomNpcSlots.Length}（2 男 2 女）"
                    + $" ⇒ 按 {CustomNpcSlots.Length} 名执行");
                count = CustomNpcSlots.Length;
            }
            var list = new List<Hero>();
            // 一次立族内四名 NPC 的"已用兵种"台账：让四档尽量穿上不同兵种的装备（见 PickTopTroopForRole）
            var usedTroopIds = new HashSet<string>();
            // 一次立族内四名 NPC 的"已用性格组合"台账：四人的三正两负组合必须互不相同（见 ApplyFounderTraits）
            var usedTraitCombos = new HashSet<string>();

            for (int i = 0; i < count; i++)
            {
                var slot = CustomNpcSlots[i];
                var role = slot.Role;                            // 0 战将 / 1 统帅 / 2~3 内政主管
                bool female = slot.Female;                       // 固定 2 男 2 女（前两男、后两女）

                // **2026-09-25 定案：先定"装备"，再由装备类别定"战斗面"**（技能取向与装备取向同源）。
                //   ⚠️ 沿革（勿按废案改码）：旧版按 `i` 死绑模板 ⇒ "游侠档"复刻到近战兵时技能与装备脱钩
                //   （用户实机截图取证：阿塞莱"统帅档"复刻 `aserai_vanguard_faris`（骑兵 / 骑枪）而模板仍是
                //   弓手模板 ⇒ "挂着满弓术却抱骑枪"）。随后改成"11 套模板按兵种类别挑"——功能对，但
                //   **组合数一撑开就要 12 套 XML、每套 18 项数值各写一份**。
                //   ⇒ 现行：**装备类别 → 战斗面（4 套表之一）**、**档位 → 内政面（3 套表之一）**，
                //   两表**正交**；技能在造人后由 <see cref="ApplyComposedSkills"/> 一次性写入（§4.8 E）。
                var troop = PickTopTroopForRole(culture, role, usedTroopIds);
                var combat = CombatProfileOf(troop?.GetFormationClass() ?? FormationClass.Infantry);
                string templateId = PickShellId(combat, female);

                try
                {
                    var template = MBObjectManager.Instance?.GetObject<CharacterObject>(templateId);
                    if (template == null)
                    {
                        // 模板没加载会走到这里——**要留痕**：那通常意味着 SubModule.xml 的
                        // `<Xmls>` 注册又写歪了（扁平 `<XmlName>` 会被静默忽略，见 §4.8 D）
                        RoundtableDiagnostics.LogError(
                            $"[立族·成立] 定制 NPC 壳 `{templateId ?? "(null)"}` 取不到"
                            + $"（SubModule.xml 未注册 / XML 未部署？）｜战斗面 {combat}"
                            + "｜⚠️ 4 个壳是 2026-09-25 新增的，**只换 dll 不换 XML** 就会全部取不到｜本族定制 NPC 中止注入");
                        break;
                    }

                    var hero = HeroCreator.CreateSpecialHero(
                        template, settlement, newClan, null, CustomNpcAge);
                    if (hero == null) continue;

                    // ⚠️⚠️ **2026-09-25 顺序订正（用户指正 · 反编译实证）**：
                    //    `ChangeState(Active)` **不是**"本地改个标志位"——反编译 `Hero.ChangeState`：
                    //      · `_clan?.OnHeroChangedState(this, heroState)`（**家族侧**）
                    //      · `Campaign.Current.CampaignObjectManager.HeroStateChanged(this, heroState)`（**对象管理器侧**）
                    //      · `case Active: CampaignEventDispatcher.Instance.OnHeroActivated(this, heroState)`（**全局事件广播**）
                    //    ⇒ 它等于**向整个世界宣告"此人已就位"**。旧版把它放在**造人后的第一步**，于是原生各方
                    //    收到的是"**文化＝模板占位(empire)、名字＝模板名、装备＝模板自带、性格＝0**"的半成品；
                    //    而此后我们再改文化 / 外观 / 名字 / 装备时**再没有任何事件通知**（原生缓存 / 百科 / 家族 VM
                    //    不会刷新）⇒ 这正是"名字与文化对不上、面板数据看着怪、家族页异常"这类症状**反复出现**的机制来源。
                    //    ⇒ 现在**把激活挪到最后**（本段末尾），使**一次广播就是一个成品**。
                    //    ⚠️ 唯一硬约束仍是"**玩家打开家族页之前必须已激活**"（家族页过滤 `!IsNotSpawned`，见 ㉝）——
                    //    本方法是同一个调用里跑完，天然满足 ✓。
                    //    ⚠️ 残留（原生不可控）：`CreateSpecialHero` 内部就会 `hero.Clan = clan` 并派发家族级通知，
                    //    那一次广播时他仍是半成品——那一段在原生内部，MOD 无法延后。

                    hero.Culture = culture ?? hero.Culture;   // 幂等保险
                    // **技能合成**（2026-09-25 重构）：战斗面 × 内政面 **正交**，海战三技能仅诺德额外加。
                    // ⚠️ 必须排在 Culture 覆盖**之后**（海战技能按 Culture 发放）、激活**之前**（激活即"面世"，
                    //    见上方顺序订正注释）；返回值是读数串，供日志一眼核对三个 Σ。
                    string skillReadout = ApplyComposedSkills(hero, culture, role, combat);
                    ApplyCultureAppearance(hero, culture);    // 外貌绑文化：模板里的脸 key 只算占位，这里按母家文化重设
                    ApplyFounderTraits(hero, usedTraitCombos); // 三正两负随机；否则性格全 0、且三人会同质
                    RenameHeroByCulture(hero, culture);       // ⚠️ 必须紧跟 Culture 覆盖：取名只认 hero.Culture
                    // 复刻本文化顶级兵种装备（三档尽量不撞款）——**传入上面已选定的兵种**，
                    // 避免重挑一次（也让"战斗面按该兵类别选"与"实装装备"**必然同源**）。
                    AssignNpcEquipment(hero, culture, role, usedTroopIds, troop);

                    // ★ **全部设定完成，最后才"面世"**（顺序订正见上）：先成品、再广播。
                    if (hero.IsNotSpawned) hero.ChangeState(Hero.CharacterStates.Active);
                    SettleNpcInSettlement(hero, settlement);  // 有地址、能被对话/宴请等按聚落取到
                    MarkKnownToPlayer(hero);                  // ⚠️ 必须排在取名之后（会发生成一条带名字的快讯）；漏了则家族详情页**只有名字没有头像**（见方法注释）

                    list.Add(hero);

                    // 验收读数：**档位 / 模板 / 驻地 / 实装槽位 / 已知悉**五项一起打，下次只看这一行就能判定
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 定制 NPC[{i + 1}] {hero.Name}｜档位 {role}｜性别 {(hero.IsFemale ? "女" : "男")}｜壳 `{templateId}`"
                        + $"｜{skillReadout}｜等级 {hero.Level}"
                        + $"｜驻地 {hero.StayingInSettlement?.Name?.ToString() ?? "无（未能安置）"}"
                        + $"｜战装 {CountNonEmptySlots(hero.BattleEquipment)}/{(int)EquipmentIndex.NumEquipmentSetSlots} 槽"
                        + $"｜平装 {CountNonEmptySlots(hero.CivilianEquipment)}/{(int)EquipmentIndex.NumEquipmentSetSlots} 槽"
                        + $"｜性格 {DescribeTraits(hero)}"
                        + $"｜状态 {hero.HeroState}｜玩家已知悉 {hero.IsKnownToPlayer}");
                }
                catch (Exception ex)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] 注入第 {i + 1} 名定制 NPC 失败：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
                }
            }
            return list;
        }

        /// <summary>
        /// **新家族成员的五特质**（§4.8 F：模板刻意不写 `<Traits>`，性格全由这里给足）。
        ///
        /// 口径（2026-09-21 实机反馈后改写）：
        ///   · **恰好 3 个正面（+1）、2 个负面（-1）**——不是"五维全清廉"；
        ///   · **哪个特质归正面、哪个归负面，每次随机**（从五特质里随机抽 3 个作正面，其余 2 个为负面）；
        ///   · **一次立族内四人尽量不撞同一套**（组合共 C(5,3)=10 种，用台账去重；抽穷了才允许重复）。
        ///
        /// ⚠️ 旧写法是**硬编码五个固定值**（Valor/Honor/Generosity=1，Calculating/Mercy=0），
        /// 三名 NPC 必然**一模一样**——用户实机一眼看出"三个人的性格完全相同"（㉞）。
        /// ⚠️ 去重台账由调用方持（<paramref name="usedCombos"/>），生命周期 = 一次立族，
        /// 与装备侧的 `usedTroopIds` 同思路。
        /// </summary>
        /// <param name="hero">目标英雄。</param>
        /// <param name="usedCombos">一次立族内的"已用性格组合"台账；传 null 即关闭去重。</param>
        private static void ApplyFounderTraits(Hero hero, HashSet<string> usedCombos)
        {
            if (hero == null) return;
            try
            {
                var positives = PickPositiveTraitSet(usedCombos);
                foreach (var trait in FounderTraitPool)
                {
                    if (trait == null) continue;
                    hero.SetTraitLevel(trait,
                        positives.Contains(trait) ? FounderTraitMagnitude : -FounderTraitMagnitude);
                }
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError($"[立族·成立] 补特质失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// 五特质固定池（顺序即 <see cref="TraitComboSignature"/> 的次序来源，**勿随意调整**——
        /// 签名依赖它保持稳定）。
        /// </summary>
        private static readonly TraitObject[] FounderTraitPool =
        {
            DefaultTraits.Valor,        // 勇武
            DefaultTraits.Honor,        // 荣誉
            DefaultTraits.Mercy,        // 仁慈
            DefaultTraits.Generosity,   // 慷慨
            DefaultTraits.Calculating,  // 算计
        };

        /// <summary>正面特质个数（负面个数 = 池大小 − 本值 ⇒ 当前为 **3 正 2 负**）。</summary>
        private const int FounderPositiveTraitCount = 3;

        /// <summary>正面/负面的幅度（±本值；改这里即改"性格多鲜明"）。</summary>
        private const int FounderTraitMagnitude = 1;

        /// <summary>
        /// 随机抽一套"3 正面"的组合，并尽量避开 <paramref name="usedCombos"/> 里已占用的组合。
        /// 抽穷（10 种组合全被占）时允许重复，但**仍登记**，让后续档位继续绕开。
        /// </summary>
        private static HashSet<TraitObject> PickPositiveTraitSet(HashSet<string> usedCombos)
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var picked = DrawTraitSubset();
                if (usedCombos == null || usedCombos.Add(TraitComboSignature(picked)))
                    return picked;                                  // 未登记过 ⇒ 本次占用成功
            }
            // 组合已用尽（四人不会触发：C(5,3)=10 > 4；除非 CustomNpcCount 被调大）⇒ 允许重复，仅登记
            var fallback = DrawTraitSubset();
            usedCombos?.Add(TraitComboSignature(fallback));
            return fallback;
        }

        /// <summary>从 <see cref="FounderTraitPool"/> 里**不放回**随机抽 `FounderPositiveTraitCount` 个。</summary>
        private static HashSet<TraitObject> DrawTraitSubset()
        {
            var pool = new List<TraitObject>(FounderTraitPool);
            var picked = new HashSet<TraitObject>();
            for (int i = 0; i < FounderPositiveTraitCount && pool.Count > 0; i++)
            {
                int index = MBRandom.RandomInt(pool.Count);
                picked.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return picked;
        }

        /// <summary>组合签名——按池内固定次序拼 `StringId`，**同一组合必得同一串**（与抽取顺序无关）。</summary>
        private static string TraitComboSignature(HashSet<TraitObject> positives)
        {
            var ids = new List<string>();
            foreach (var trait in FounderTraitPool)
            {
                if (trait != null && positives.Contains(trait))
                    ids.Add(trait.StringId);
            }
            return string.Join("+", ids);
        }

        /// <summary>
        /// 把英雄当前五特质拼成 `勇武+1 荣誉-1 …` 的日志串。
        /// **验收判据：同一次立族内四人的这一串必须互不相同。**
        /// </summary>
        private static string DescribeTraits(Hero hero)
        {
            if (hero == null) return "无";
            var parts = new List<string>();
            foreach (var trait in FounderTraitPool)
            {
                if (trait == null) continue;
                parts.Add($"{TraitShortName(trait)}{hero.GetTraitLevel(trait):+0;-0;0}");
            }
            return string.Join(" ", parts);
        }

        /// <summary>特质中文短名（**只用于日志**，不参与任何判定）。</summary>
        private static string TraitShortName(TraitObject trait)
        {
            if (trait == DefaultTraits.Valor) return "勇武";
            if (trait == DefaultTraits.Honor) return "荣誉";
            if (trait == DefaultTraits.Mercy) return "仁慈";
            if (trait == DefaultTraits.Generosity) return "慷慨";
            if (trait == DefaultTraits.Calculating) return "算计";
            return trait?.StringId ?? "?";
        }

        /// <summary>
        /// 五特质里**负值的个数**。自愈（<see cref="HealInjectedNpcKnowledge"/>）用它判定
        /// "这名定制 NPC 是否还是 ㉞ 之前的硬编码性格"：旧硬编码**一个负值都没有**，
        /// 而新口径必然恰好 `池大小 − 正面数`（＝2）个负值。
        /// </summary>
        private static int CountNegativeTraits(Hero hero)
        {
            if (hero == null) return 0;
            int count = 0;
            foreach (var trait in FounderTraitPool)
            {
                if (trait != null && hero.GetTraitLevel(trait) < 0) count++;
            }
            return count;
        }

        // 【已删除 · 2026-09-25 重构】**旧的两处"选模板"逻辑**，留痕备查（**勿按旧逻辑改码**）：
        //   · `PickTemplatesForCulture`：按文化挑「主模板 A ＋ 2 套后备」（→ 11 套 XML）；
        //   · `PickTemplateForRole`：再按"本档实际复刻的兵种类别"换模板（弓→B / 骑兵→D / 步兵→A / 总管→C）。
        //   两者都被 **`CombatTable` / `CivilTable` 的正交合成**取代（4 战斗面 × 3 内政面，
        //   造人后用 `Hero.SetSkillValue` 一次写入；XML 只留 4 个壳）。
        //   为什么废弃：组合数一撑开就要 12 套 XML、每套 18 项数值各写一份，**改一次口径要动 N 处**；
        //   而"技能可运行时赋值"是 public API（反编译实证）⇒ 与装备复刻同构，没有理由再进 XML。
        //   决策沿革与理由见上方 §4.8 E 的 <see cref="CombatProfile"/> 注释；数值表见 `CombatTable` / `CivilTable`。

        /// <summary>取模板 id：对象不存在（XML 未注册 / 未部署 / 加载顺序被吞）时返回 null，由调用方决定回落。</summary>
        private static string ResolveTemplateId(string candidateId)
        {
            if (string.IsNullOrEmpty(candidateId)) return null;
            return MBObjectManager.Instance?.GetObject<CharacterObject>(candidateId) != null ? candidateId : null;
        }

        /// <summary>
        /// **把新造的定制 NPC 安置进家族据点**（§4.8：让他们"有地址"）。
        ///
        /// ⚠️ 不安置的后果：`Hero.StayingInSettlement` 为 null 时，这些人既**不属于任何队伍**
        /// （`PartyBelongedTo == null`），也**不在任何聚落里** ⇒ 在地图上没有落脚点。家族页、
        /// 对话、宴请、`GetHeroesInSettlement` 这类"按所在聚落取人"的原生路径全都找不到他们，
        /// 相当于凭空蒸发（用户 2026-09-21 实测：家族成员名单有名字，但点不出人、叫不到）。
        ///
        /// `Hero.StayingInSettlement` 是 **public setter**，赋值即原生状态——与"留在城里的原版
        /// 家族成员"完全同构，不需要动 `PartyBelongedTo`，也不会影响 <see cref="Rollback"/> 的清理。
        /// </summary>
        private static void SettleNpcInSettlement(Hero hero, Settlement settlement)
        {
            if (hero == null || settlement == null) return;
            try
            {
                hero.StayingInSettlement = settlement;
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] 安置 {hero.Name} 到 {settlement.Name} 失败：{ex.GetType().Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// **按新文化给定制 NPC 重新取名**（2026-09-21 新增，修"名字与文化不对应"）。
        ///
        /// **根因**（反编译 `TaleWorlds.CampaignSystem.HeroCreator` 实证）：
        /// `CreateSpecialHero` 在**它自己内部**就把名字定死了——装配顺序是
        ///   `hero.Culture = initializationArgs.Culture ?? HeroCreationModel.GetCulture(hero, bornSettlement, clan)`
        ///   → **紧接着** `NameGenerator.GenerateHeroNameAndHeroFullName(hero, …)`，
        /// 而 `GenerateHeroFirstName(hero)` 取的是 **`hero.Culture` 对应的名字表**
        /// （`GetNameListForCulture(hero.Culture, hero.IsFemale)`）。
        /// ⇒ 名字用的是**模板自带的 culture**。主模板 A（`clanfound_lord_&lt;文化&gt;`）绑了正确文化，
        /// 但**后备模板 B/C 不绑文化**（写死 `Culture.empire`）⇒ 游侠/总管两名拿到的就是**帝国名**，
        /// 而我们随后才 `hero.Culture = 母家文化` 覆盖 ⇒ **名字是帝国的、文化是诺德的**，
        /// 观感就是"人和名字对不上"。
        ///
        /// **修法**：文化覆盖之后**再取一次名**。`NameGenerator.Current` 是 **public static**
        /// （`public static NameGenerator Current => Campaign.Current.NameGenerator;`），
        /// 且 `GenerateHeroNameAndHeroFullName` 是 **public** ⇒ **本方法不需要反射**
        /// （与本文件"族名"路径不同：那里取的是 `Campaign.NameGenerator`，那个属性才是 internal）。
        ///
        /// ⚠️ **必须在 `hero.Culture` 赋值之后**：取名唯一的文化来源就是该属性。
        /// ⚠️ **必须在据点/家族就绪之后**：`GenerateHeroFirstName` → `SelectNameIndex` → `CalculateNameScore`
        ///    会读 `hero.Clan.AliveLords` 与 `hero.HomeSettlement` 做重名加权，两处为空时可能 NRE
        ///    （与 ㉗ 那处空名崩溃同源，见 `HarmonyPatches/TextObjectNullGuardPatch.cs`）。
        /// ⚠️ 失败**不阻断**：名字错配只是观感问题，比"少一个人"轻得多 ⇒ catch 里记全堆栈后放行。
        /// </summary>
        private static void RenameHeroByCulture(Hero hero, CultureObject culture)
        {
            if (hero == null || Campaign.Current == null) return;
            try
            {
                var before = hero.Name?.ToString() ?? "（空）";

                TextObject firstName = null, fullName = null;
                NameGenerator.Current?.GenerateHeroNameAndHeroFullName(hero, out firstName, out fullName, true);

                if (firstName == null || fullName == null)
                {
                    RoundtableDiagnostics.LogError(
                        $"[立族·成立] {hero.StringId} 按文化（{culture?.StringId ?? "null"}）重取名未取到，沿用「{before}」");
                    return;
                }

                hero.SetName(fullName, firstName);
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.StringId} 取名｜文化 {culture?.StringId ?? "null"}"
                    + $"｜模板原名「{before}」→ 现名「{hero.Name}」");
            }
            catch (Exception ex)
            {
                RoundtableDiagnostics.LogError(
                    $"[立族·成立] {hero.Name} 按文化重取名失败（沿用原名）：{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

    }
}
