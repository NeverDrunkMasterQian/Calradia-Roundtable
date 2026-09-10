# 卡拉迪亚圆桌会议MOD蓝图

---

## 一、项目概述

**项目名称**：国家战略评议会（暂定）

**项目定位**：中型功能型MOD。不改变骑砍2的任何一个按钮，但改变每一个按钮背后的决策逻辑。评议会由**战况变化**驱动（宣战或被宣战后召开；长期无战事则按 MCM「和平期议会间隔」兜底，默认每年一次），玩家在会上裁定"这一仗打多狠"，决议全年影响 AI 行为。

> **宣战权责的设计决策（2026-09-05, v1.1.0，架构级）**：MOD **不下达任何宣战指令**。宣战与否完全归玩家与原生外交，评议会只裁定战争方针——进攻方向、战争欲望、动员强度。
>
> **为什么改**：老 BUG 反复修不好——玩家手动议和后又被重新宣战、休战无法确认。根因不在某处判定写错，而在机制本身：决议每天被自动执行宣战（原 `TryEnforceResolutions`），而负责去重的运行期状态在「存档纯洁」约束下无法持久化，读档即失效。补丁只能在一个无法持久化的地基上越叠越高。
>
> **为什么这样改**：把开关交还给"宣战"这一事件本身。战况一变才开会，会后无需再管宣战——没有自动宣战，就没有可被推翻的休战。连带收益是会议时机自带戏剧性："跟北帝国开战了，诸位以为这一仗该怎么打？"远胜于"又到了半年一次的例会"。
>
> **代价与取舍**：①战况靠每日快照 diff 感知，最多延迟一天——这恰与"宣战后次日召开御前会议"的节奏相符，视为特性而非缺陷。②长期和平会让评议会消失，故必须保留时间兜底（见 §4.1）。③AI 不再被 MOD 推着主动开战，其扩张倾向改为经外交层加权（`PatchHelpers.WarAppetite`）间接表达。

**核心设计哲学**：政治是“本我-自我-超我”在集体层面的投射与博弈。本MOD将这一精神分析模型转化为可计算的游戏机制。

**目标游戏版本**：Bannerlord 1.5.2（原蓝图写 1.2.x-1.3.x，以本机实装为准）

## 二、整体架构

```
┌─────────────────────────────────────────────────────────────┐
│                    国家战略评议会 MOD                          │
├─────────────────────────────────────────────────────────────┤
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────────────┐  │
│  │  评议会引擎   │  │  状态管理器   │  │   AI行为注入层        │  │
│  │ (战况触发)    │  │  (持续运行)  │  │  (Harmony Patch)    │  │
│  └──────┬──────┘  └──────┬──────┘  └──────────┬──────────┘  │
│         │                │                    │             │
│  ┌──────┴────────────────┴────────────────────┴───────┐     │
│  │              数据模型层 (Data Models)                │     │
│  │        国家精神健康度 | 家族不忠值 | 三角指数 | 战略决议   │     │
│  └────────────────────────────────────────────────────┘     │
│                              │                              │
│  ┌──────────────────────────┴──────────────────────────┐    │
│  │          事件广播层 (Event Broker)                    │    │
│  │  OnTreasonDetected | OnNationalSpiritChanged        │    │
│  └─────────────────────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────┘
```

**模块职责**：

| 模块      | 职责                      | 触发频率  |
| ------- | ----------------------- | ----- |
| 战况追踪器   | 每日快照各王国交战集合并 diff，评议会的唯一触发源（`Core/WarStateTracker`） | 每日    |
| 评议会引擎   | 战况变化时召集领主、生成决议、展示UI（和平期按 MCM 间隔兜底） | 战况驱动   |
| 状态管理器   | 维护三大指数、家族不忠值、国家精神健康度    | 每日/月度 |
| AI行为注入层 | 通过Harmony Patch修改AI决策权重（只加权，不代行决策） | 实时    |
| 事件广播层   | 向其他MOD广播叛国预警、精神变化事件     | 按需    |

> **触发源唯一原则（2026-09-05, v1.1.0）**：评议会的一切触发判定都走 `WarStateTracker.TakeDiff` 的战况 diff，不在别处另设触发条件（`FactionManager.DeclareWar` 的 Harmony Postfix 亦不用——`Kingdom.DeclareWar/MakePeace` 是 `IFaction` 的显式接口实现，按名挂不上，会报 `Patching exception in method null`）。多一个触发源，就多一处"为什么又开会了"的谜题。

## 三、数据模型

### 3.1 国家状态对象 (KingdomState)

```csharp
public class KingdomState
{
    public string KingdomId { get; set; }

    // 三角指数 (0-100)
    public float IdIndex { get; set; }      // 本我: 忠诚度/关系场
    public float EgoIndex { get; set; }     // 自我: 经济/土地/利益场
    public float SuperEgoIndex { get; set; } // 超我: 天命/民众支持度

    // 衍生值
    public float NationalSpirit { get; set; } // 国家精神健康度
    public StrategicResolution CurrentResolution { get; set; }
    public int CouncilYear { get; set; }          // 仅显示用，判定是否该开会请用 CouncilDay
    public List<ClanObedienceRecord> ObedienceRecords { get; set; }

    // —— 战况驱动（2026-09-05, v1.1.0）—— 全部为运行期内存，不进存档
    public int CouncilTerm { get; set; }          // 召开序号，仅日志/界面显示，不参与判定
    public CouncilReason CouncilReason { get; set; }  // 为何而开：WarOpened/TargetLost/Peacetime/Reload
    public string CouncilTermLabel { get; set; }  // 会议名（战时会议/战后重整会议/常设会议）
    public List<Kingdom> PreferredTargets { get; set; }  // 本次会议所针对的战线，决议优先从中选矛头
    public int CouncilDay { get; set; }           // 上次召开的游戏内天数：目标失效冷却与和平期兜底的共同计时起点
    public bool PlayerCouncilPending { get; set; } // 玩家界面待补弹（读档静默重算时挂起，回大地图补上）
}

// 召开原因：战况驱动后会议不再按会期排队，必须区分"这回是为何而开"
public enum CouncilReason
{
    WarOpened = 0,   // 新开战线（我国宣战他国，或被他国宣战）—— 最主要的触发场景
    TargetLost = 1,  // 决议所指目标已停战，决议落空，重定方针
    Peacetime = 2,   // 长期无战事的时间兜底，只定国策方向，绝不自动宣战
    Reload = 3,      // 读档/开局首帧的静默补齐，只重算战略状态，不弹窗、不播报
}
```

> **存档纯洁性（不变约束）**：`KingdomState` 全部字段仅存于运行期内存，`SyncData` 只消费式读取旧档残留后立即丢弃、从不写回。代价是读档后无从得知"这场会议玩家是否看过"，故界面去重改用进程内的 `_playerCouncilShownKey`（召开天数 + 原因 + 决议目标三元组）——战况驱动后已无会期编号，唯有三者组合才能区分同一天数场会议。

### 3.2 战略决议对象 (StrategicResolution)

```csharp
public class StrategicResolution
{
    public MobilizationLevel Level { get; set; } // 动员等级 (6 级, 见下)
    public Kingdom TargetKingdom { get; set; }
    public float PassedScore { get; set; } // 通过时的综合评分
    public Dictionary<string, float> ClanSupport { get; set; } // 各家族支持度
}

// 动员等级: 蓝图 §3.2 原 4 级 → 扩展为 6 级
// (§4.1 草案倾向列表含"建设/防御", 补齐; 数值递增便于 Phase 3 按强度调 AI 激进度)
// ~~设计决策（2026-09-02, v0.8.0，已被 v1.1.0 取代）~~：骚扰(2) 曾为"最低烈度开战档（开战开关）"。
//   该语义随 v1.1.0 移除自动宣战而作废——档位不再回答"打不打"。
public enum MobilizationLevel
{
    建设 = 0, 防御 = 1, 骚扰 = 2, 袭击 = 3, 远征 = 4, 大远征 = 5
}

// **设计决策（2026-09-05, v1.1.0，档位语义重定义）**：
//   档位回答的不再是"要不要打"，而是"这一仗打多狠、打到什么程度才收手"。
//   每个档位由三张表共同定义（进攻方向 / 战争欲望 / 动员强度）：
//
//   | 档位   | 进攻方向（矛头类型） | 战争欲望 PeaceBias（议和评分修正） | 开战意愿 WarAppetite（对第三方） | 动员强度 |
//   |------|--------------|----------------------|----------------------|-------|
//   | 建设   | —            | +400 急于脱战           | 0                    | 0     |
//   | 防御   | —            | +300                | 0                    | 0.15  |
//   | 骚扰   | 村镇          | +200 见好就收           | 0.35                 | 0.2   |
//   | 袭击   | 城堡          | +50                 | 0.6                  | 0.45  |
//   | 远征   | 城市          | -100 不夺重镇不罢休        | 0.8                  | 0.7   |
//   | 大远征 | 选国家（UI 选主攻国，全面进攻其境内所有据点） | 绝对否决（IsPeaceBlocked） | 1.0                  | 1.0   |
//
//   三表的分工与"为什么"：
//   · 战争欲望 PeaceBias —— 同一场战争，定"骚扰"的国家乐于见好就收，定"远征"的不夺下重镇不肯罢休。
//     玩家选挡位即等于定下收兵线，必须摊开讲明（界面悬浮提示「收手倾向」），而不是等他发现国家死活不肯议和。
//     大远征不在此表——扣分是相对的，拦不住原生高分议和（惨败时议和意愿本身就可能高达数千），死战档必须直接改写评分。
//   · 进攻方向 TargetKindOf —— 大远征的矛头是"国家"：UI 第二阶段改由玩家从敌国列表选定"远征哪一国／主要打击国"（多国交战时尤其必要）；选中后该档对所选国境内所有据点统一加成（CouncilEngine.KindMatches 对 GreatExpedition 返回 true），表现为"全面远征那个国家"。远征选城市、袭击选城堡、骚扰选村镇，对应各自据点类型加成。
//   · 开战意愿 WarAppetite —— 战况驱动后宣战不由 MOD 下达，本值只给原生外交加权：
//     高挡位国家更像个停不下来的强权（容易把别国拖下水），建设/防御则谁也不想多线作战。已交战的对象交还原版。
//   · 动员强度 MobilizationIntensity —— 缩放决策阈值、封臣不满与每日综合国耗。
//     防御档由 0 提为 0.15：守土同样要征兵付饷，一点代价都没有会让"防御"成为无脑最优解。
//
//   **单一数据源**：三表数值与其人类可读文案（WarDesireText）同在 DraftGenerator 定义，
//     外交层（DiplomacyPatches）与界面（CouncilUI）共用同一份，避免"界面说见好就收、实际却死战不退"的口径漂移。

// 领主提案 (Phase 2 提案权, §4.1 第二步/第三步)
public class CouncilProposal
{
    public string ClanId { get; set; }
    public string ClanName { get; set; }
    public MobilizationLevel Level { get; set; }
    public string TargetKingdomId { get; set; }
    public string TargetKingdomName { get; set; }
}
```

### 3.3 家族不忠记录 (ClanObedienceRecord)

```csharp
public class ClanObedienceRecord
{
    public string ClanId { get; set; }
    public float DisloyaltyScore { get; set; } // 0-10，>=5触发叛国预警
    public List<ViolationEntry> Violations { get; set; } // 违约明细
    public float PersonalImpulseValue { get; set; } // 私人战争冲动值
}
```

## 四、核心模块详解

### 4.1 评议会引擎 (CouncilEngine)

**入口**：`StrategicCouncilBehavior.OnDailyTick` 按**战况变化**判定是否召开——`WarStateTracker.TakeDiff` 每日快照各王国交战集合并 diff，得出新开战线与结束战线。每日每国至多召开一次，优先级如下：

| 优先级 | 触发条件                          | `CouncilReason` | 会议名     | 行为                                    |
| --- | ----------------------------- | --------------- | ------- | ------------------------------------- |
| 1   | 出现新战线（我国宣战他国，或被他国宣战）          | `WarOpened`     | 战时会议    | 矛头锁定这条新战线（`PreferredTargets`）         |
| 2   | 决议所指目标已停战，且距上次召开 ≥ 3 天       | `TargetLost`    | 战后重整会议  | 决议落空，重定方针；无敌人时只能回落建设/防御              |
| 3   | 距上次召开已满 MCM「和平期议会间隔」（默认 1 年） | `Peacetime`     | 常设会议    | 只定国策方向，**绝不自动宣战**                     |
| —   | 读档/开局首帧                      | `Reload`        | （静默补齐）  | 只重算战略状态，界面挂起补弹，不播报                    |

> **为什么必须有和平期兜底**：战况驱动后，若长期不打仗，评议会将永不召开——玩家既看不到 MOD 在工作，也无从调整战略。兜底会议保留了"定期议事"的价值，同时严守"不代玩家宣战"的分寸：和平期选进攻档只是备战（影响军备投入与扩张倾向），打不打仍由玩家在外交界面决定。界面会显式说明这一点（`Localizer.note_peacetime`）。
>
> **为什么 TargetLost 有 3 天冷却**：停战后决议的 `TargetKingdom` 仍指向那个已非敌国的对象，"目标失效"这个条件会天天成立。没有冷却就会每天重开一次会议。
>
> **为什么矛头锁定新战线**：为哪场战争开的会，矛头就指向哪场战争。若在全国范围内另挑一个最弱者，"因为跟北帝国开战才议事，决议却把兵锋指向南帝国"会让人莫名其妙。实现见 `DraftGenerator.FindWeakestEnemy` 三遍法（本次战线 → 已交战国 → 和平期假想敌）。

> **触发模型重构（2026-09-05, v1.1.0）**：上述入口取代了原「会期编号」触发（`GetCurrentCouncilTerm` / `IsOverdue` 整套会期体系已删除）。同时删除 `TryEnforceResolutions` 决议自动宣战、`EnforcedTargets`、`PlayerPeaceTargets` 与 `PlayerPeacePatch`、以及 AI 王国的 0~6 天错峰调度（会议由事件驱动、每日每国至多一次，不再需要错峰排队）。MCM「决议自动宣战」移除，「评议会召开频率（次/年）」改为「和平期议会间隔（年）」。

> **发布前修整（2026-09-04, v0.13.1）**：F8 手动召集入口已移除（测试阶段专用），评议会仅由会期自动触发；「详细日志」默认关闭。**错峰召开 + AI 结果强提示 + 递增代价展示（v0.13.0）**：AI 王国 0~6 天随机延后错峰开会、决议播报改用 `AddQuickInformation` 带头像强提示、提案六选一悬浮提示展示各挡位递增代价。
>
> **触发可靠性修复（2026-09-05, v1.0.1）**：会期判据为「会期不符 **或** 逾期兜底（超过一个会期时长 + 7 天仍未开，`KingdomState.CouncilDay`）」；读档/开局首帧只静默补数据，**界面与播报挂起而非作废**——玩家所在王国置 `PlayerCouncilPending`，由 `CouncilEngine.ProcessPendingPlayerCouncil`（每帧 `OnApplicationTick`）在玩家回到大地图时补弹（非大地图不弹）。`_playerCouncilShownTerm` 做进程内去重：同一会期只弹一次，读档不重复打扰、新战役重置保证开局必弹。关键教训：静默重算不得把本届标记为已开完，否则"读一次档丢一届"。
>
> **正式发布（2026-09-04, v1.0.0）**：①决议改由王国统治者决断——君主由玩家决断、封臣只能提案不能决定（`CouncilEngine.IsPlayerRuler` + `DraftGenerator.GenerateResolutionWithPlayerProposal` 多提案者裁定）。②提案消耗影响力：起手 100，反对派按 1:1 对冲加价，无人反对静默扣 100、有人反对二次确认（`CalculateProposalCost`/`ShowCostConfirmation`）。③第一阶段加「退出」按钮（不提案的自由）。

**流程**：

```
评议会流程（战况变化时召开，每日每国至多一次）:
    │
    ├─ 第零步: 判定是否召开（WarStateTracker 战况 diff）
    │   ├─ 新战线 → WarOpened 战时会议（矛头锁定该战线）
    │   ├─ 决议目标已停战 + 3 天冷却 → TargetLost 战后重整会议
    │   ├─ 距上次召开满和平期间隔 → Peacetime 常设会议
    │   └─ 读档/开局首帧 → Reload 静默补齐（不弹窗、不播报）
    │
    ├─ 第一步: 收集数据
    │   ├─ 计算本我指数 (各家族与国王关系均值)
    │   ├─ 计算自我指数 (国库/领地安全/扩张需求)
    │   └─ 计算超我指数 (民众忠诚/政策满意度/文化统一度)
    │
    ├─ 第二步: 生成战略草案 (各贵族个人最优解 = 提案)
    │   ├─ 三角指数决定草案倾向 (大远征/远征/袭击/骚扰/建设/防御)
    │   ├─ 每位领主按自身性格权重 (本我/自我/超我系数) 算出"个人最优解" = 提案
    │   │     - 勇武(Valor)高 → 倾向远征/大远征；算计(Calculating)高 → 袭击/建设
    │   │     - 仁慈(Mercy/Honor/Generosity)高 → 防御/建设
    │   │     - 实现: DraftGenerator.GetClanProposal / BuildProposals
    │   └─ 提案模型 CouncilProposal(家族, 主张动员等级, 目标王国)
    │         影响力最大的若干家族 = 关键领主提案摘要
    │
    ├─ 第三步: 展示UI并裁定 (30秒内完成, 提案式)
    │   ├─ 界面 = 原生 MultiSelectionInquiryData 单选六选一 (事件卡片风格, 不引入 Gauntlet XML)
    │   ├─ 显示: 三角指数条 + 国情倾向(GetNationalTendency) + 关键领主提案摘要 + 各挡位递增代价
    │   ├─ 玩家角色按身份分流 (权力结构——决议由统治者决断):
    │   │     - 君主(统治家族): 提案即定国策 → 按钮「定为国策」/「交由议会决定」
    │   │     - 封臣: 可提案押影响力，但只能提案、不能决定，最终由君主裁定
    │   │       → 按钮「提出此提案」/「附议君主裁定」
    │   │     - 非本国成员: 无 UI, 静默决议
    │   ├─ 提案消耗与二次确认:
    │   │     - 起手 100 影响力；其余家族个人最优解不同则反对，按 1:1 对冲加价
    │   │     - 无人反对: 静默扣 100 直接提案
    │   │     - 有人反对: 弹二次确认（列出反对领主与总消耗），确认扣费、取消重选
    │   ├─ 退出按钮: 有提案的自由、也有不提案的自由（直接关闭沿用默认裁定）
    │   └─ 裁定模型 (国情契合 × 加权支持):
    │         草案得分 = (国情权重·草案画像) × (按家族影响力加权的支持度)
    │         提案家族对其提案支持度拉满(100); 得分最高且支持度≥25者胜出
    │         (阈值原为 50，但统治家族影响力占比多为 0.2~0.4，实际要求占比>0.375——
    │          多数王国达不到，导致所有进攻决议被否决回退建设，表现为"AI 决议全是建设"；
    │          下调到 25 对应占比>0.06，几乎所有王国可达，详见 v1.1.2 修复)
    │         否则共识破裂, 决议降级为"建设"
    │
    └─ 第四步: 记录与执行
        ├─ 写入运行期内存 KingdomState.CurrentResolution（本届决议）
        ├─ 记录 CouncilDay（游戏内天数）与目标失效冷却、和平期兜底共用的计时起点
        └─ 清空 PreferredTargets（战线偏好只在"为这条战线开的会"里有效，会后即弃）

注：本 MOD 不执行宣战——决议只驱动 AI 倾向（外交层加权、目标评分加成、规模与募兵），
    宣战与否由玩家与原生外交决定。这是 v1.1.0 的核心决策，见 §一。
```

**贵族个人评分公式**：

```
个人支持度 = (国家本我指数 × 贵族本我权重) + 
            (国家自我指数 × 贵族自我权重) + 
            (国家超我指数 × 贵族超我权重)
```

### 4.2 状态管理器 (StateManager)

**运行频率**：每日Tick（轻量级计算）

**核心逻辑**：

```csharp
public void DailyUpdate()
{
    foreach (var clan in kingdom.Clans)
    {
        // 更新私人冲动值
        clan.PersonalImpulseValue = CalculateImpulse(
            clan.Hatreds,      // 仇恨列表
            clan.Rivalries,    // 世仇列表
            clan.CharacterTraits // 性格特质
        );

        // 检测私人行为触发 (烧村/伏击/私盟)
        if (clan.PersonalImpulseValue > Threshold)
        {
            TriggerPrivateAction(clan);
        }
    }

    // 更新国家精神健康度 (移动加权平均)
    UpdateNationalSpirit();
}
```

### 4.3 AI行为注入层 (Harmony Patches)

**目标方法（已通过 `MetadataLoadContext` 反射探针在 1.5.2 实测确认，非蓝图原列的设想）**：

| 真实目标方法 (TaleWorlds.CampaignSystem) | 注入目的 | 实现文件 |
| --- | --- | --- |
| `DefaultMobilePartyAIModel.ShouldConsiderAttacking(MobileParty, MobileParty)` | 决议指向的敌国 + 进攻性 → 强制领主考虑进攻 | `HarmonyPatches/AiAggressionPatches.cs` |
| `DefaultMobilePartyAIModel.ShouldConsiderAvoiding(MobileParty, MobileParty)` | 决议目标 → 不回避、逼正面接战 | 同上 |
| `DefaultDiplomacyModel.GetScoreOfDeclaringWar(IFaction, IFaction, Clan, TextObject&, bool)` | 按 `WarAppetite` 加权**对第三方**的开战倾向（是否扩大战争）；建设/防御 → 压低 −500。已交战的对象交还原版 | `HarmonyPatches/DiplomacyPatches.cs` |
| `DefaultDiplomacyModel.GetScoreOfDeclaringPeace(IFaction, IFaction, Clan, TextObject&, bool)` | 按 `PeaceBias` 分级调整议和意愿；大远征对矛头国走 `IsPeaceBlocked` **绝对否决**（改为否决分而非扣分） | 同上 |
| `DefaultDiplomacyModel.GetDecisionMakingThreshold(IFaction)` | 进攻性决议 → 降低开战决策阈值（更敢打） | 同上 |
| `DefaultPartySizeLimitModel.GetPartySizeLimit(PartyBase, StringBuilder)` | 按动员等级缩放领主野战部队规模上限（建设0.8×/防御0.9× → 大远征1.5×） | `HarmonyPatches/MobilizationPatches.cs` |

> **修订说明（2026-08-31）**：蓝图原列的 `MobilePartyAI.DecideRecruitment` / `MobilePartyAI.DecideTarget` / `ClanAI.CalculateSupportForPolicy` / `KingdomAI.DecideDiplomacy` 在 1.5.2 **均不存在**。
> 真实扩展点是 **Model 体系**：`MobilePartyAIModel`（抽象基类）→ `DefaultMobilePartyAIModel`，`DiplomacyModel`（抽象）→ `DefaultDiplomacyModel`。
> 这些 Default 类的相关方法是公开虚方法，直接作为 Harmony Patch 目标即可。`Campaign.Current.Models` 无 `AddModel`，故不采用"子类注册模型"路线，而用 Harmony 打默认实现。
> 全部 Patch 经 `PatchHelpers` 取决议，且 `try/catch` 兜底——任一异常退回原版 AI，不拖崩游戏。

**派对层 Patch 结构示例**：

```csharp
[HarmonyPatch(typeof(DefaultMobilePartyAIModel), "ShouldConsiderAttacking")]
public static class ShouldConsiderAttackingPatch
{
    static void Postfix(MobileParty party, MobileParty targetParty, ref bool __result)
    {
        var res = PatchHelpers.GetResolution(party.MapFaction);
        if (res?.TargetKingdom != null
            && res.TargetKingdom.StringId == targetParty.MapFaction?.StringId
            && PatchHelpers.IsOffensive(res.Level))
            __result = true; // 决议要打这个敌国 → 领主出动
    }
}
```

> **Phase 3.2 规模强度已交付（2026-09-01, v0.7.0）**：`MobilizationPatches.PartySizeLimitPatch` 已按动员等级缩放领主野战部队规模上限（建设0.8×/防御0.9×/骚扰1.0×/袭击1.15×/远征1.30×/大远征1.50×）。
> **Phase 3.3 募兵/补员速率已交付（2026-09-02, v0.9.0）**：按用户定义的"招募费用系数"模型实现——招募费用系数（`DefaultPartyWageModel.GetTroopRecruitmentCost` 上调）、王国聚落志愿兵刷新更快（`DefaultVolunteerModel.GetDailyVolunteerProductionProbability` 上调）、招募等级更高（`DefaultVolunteerModel.MaximumIndexHeroCanRecruitFromHero` 放宽索引并用 `notable.VolunteerTypes.Length` 安全封顶）、伤兵恢复更快（`DefaultPartyHealingModel.GetDailyHealingForRegulars` 上调）；均按 `MobilizationIntensity` 挡位缩放，放过玩家本体。**至此 Phase 3 全部完成。**
> **烈度分级（2026-09-02, v0.8.0）**：各挡位动员强度由 `PatchHelpers.MobilizationIntensity` 统一缩放，作用于开战意愿与决策阈值。骚扰(2) 为**最低烈度开战档（开战开关）**——`IsOffensive` 已纳入骚扰；派对层 `ShouldConsiderAttacking` 对骚扰=愿接战、`ShouldConsiderAvoiding` 对骚扰不强令不回避，故保持低烈度，袭击及以上才全面接战。
>
> **注入层语义重定义（2026-09-05, v1.1.0）**：移除自动宣战后，本层的定位由"代替王国做外交决策"改为**只加权、不代行决策**。
>   · `GetScoreOfDeclaringWar` —— 不再"决议指向谁就向谁开战"（那正是老 BUG 的源头）。改按 `WarAppetite` 表达对**尚未交战的第三方**的动武倾向：高挡位国家像个停不下来的强权，建设/防御期则 −500 不想多线作战；已交战的对象交还原版（游戏不会对交战国再宣战，干预无意义）。
>   · `GetScoreOfDeclaringPeace` —— 按 `PeaceBias` 分级（见 §3.2 三张表）。作用范围分两类：建设/防御想整体收手，对**所有**敌国都更愿议和；骚扰/袭击/远征只就**决议矛头所指的那一场战争**表态，其余战线交还原版——否则单是一条战线的死战决议会把王国钉死在所有战线上，多线战争永远收不了尾。
>   · 大远征仍走 `IsPeaceBlocked` 绝对否决：议和评分直接改写为 `PeaceVetoScore`，而非扣分。扣分是相对的，拦不住原生高分议和（惨败、厌战时节下议和意愿本身就可能高达数千）。
>   · 动员强度微调：防御档 0 → 0.15，守土同样要征兵付饷。

### 4.4 事件广播层 (Event Broker)

**对外事件接口**：

```csharp
public static class StrategicCouncilEvents
{
    // 叛国预警 (不忠值>=5)
    public static event Action<Kingdom, Clan, float> OnTreasonDetected;

    // 国家精神变化 (月度广播)
    public static event Action<Kingdom, float, float> OnNationalSpiritChanged;

    // 评议会决议通过
    public static event Action<Kingdom, StrategicResolution> OnResolutionPassed;

    // 私人行为触发 (烧村/伏击等)
    public static event Action<Clan, PrivateActionType, Target> OnPrivateAction;
}
```

**设计原则**：本MOD只负责**广播事件**，不处理内战、审判、剧情等后续逻辑。其他MOD（如内战MOD、外交大修）可通过监听这些事件实现耦合。

## 五、技术栈

| 技术                               | 用途      | 备注         |
| -------------------------------- | ------- | ---------- |
| **C#**                           | 主要开发语言  | 游戏逻辑基于C#   |
| **Visual Studio 2026**           | IDE     | .NET 10 (dotnet CLI 构建, 见 §5.2) |
| **Harmony**                      | 运行时方法修补 | 修改原版AI逻辑   |
| **MCM (Mod Configuration Menu)** | 配置界面    | 提供玩家可调参数   |
| **SubModule.xml**                | MOD定义文件 | 游戏识别MOD的入口 |

> **构建须知 (§5.2)**：本机使用 **Visual Studio 2026 + .NET 10**。VS 的 `MSBuild.exe` 解析不了 `Microsoft.NET.Sdk`（报 No .NET SDKs found），
> 须用 `C:\Program Files\dotnet\dotnet.exe build` 直接构建。中文路径会被外层脚本转码破坏，构建脚本用通配符规避。

**目录结构**：

```
StrategicCouncil/
├── SubModule.xml                    # MOD定义
├── bin/
│   └── Win64_Shipping_Client/
│       └── StrategicCouncil.dll    # 编译输出
├── ModuleData/                      # XML数据配置
│   ├── council_config.xml          # 可调参数
│   └── event_strings.xml           # 本地化文本
└── GUI/                            # 评议会UI界面
    └── council_screen/
```

## 六、开发路线图

### Phase 1: 核心框架 (2-3周)

- [ ] 创建MOD工程与SubModule.xml
- [ ] 实现`StrategicCouncilBehavior`（继承`CampaignBehaviorBase`）
- [ ] 实现年度日期检测与评议会触发
- [ ] 实现三角指数计算（本我/自我/超我）
- [ ] 基础数据模型定义

### Phase 2: 评议会逻辑 (2-3周)

- [ ] 实现战略草案生成算法
- [ ] 实现贵族个人评分计算（性格权重）
- [ ] 实现最终决议裁定逻辑
- [ ] 基础评议会UI（事件卡片风格，<30秒交互）

### Phase 3: AI注入 (3-4周)

- [ ] 使用dnSpy分析目标方法签名
- [ ] 实现募兵逻辑Harmony Patch
- [ ] 实现AI目标选择Patch
- [ ] 实现投票逻辑Patch
- [ ] 测试与调试

### Phase 4: 状态管理与事件 (2-3周)

- [x] 实现每日状态更新
- [x] 实现私人冲动值计算
- [x] 实现私人行为触发（烧村/伏击）
- [x] 实现事件广播层（OnTreasonDetected等）

> **Phase 4 已交付（2026-09-02, v0.10.0）**：`StateManager.DailyUpdate` 真实计算家族不忠值（上穿 5 → `OnTreasonDetected`）、私人冲动值（达阈值+冷却 → 烧村/伏击/私盟 `OnPrivateAction`）、国家精神健康度（移动平均 → `OnNationalSpiritChanged`）。本 MOD 只广播，演绎交下游 MOD。

### Phase 5: 完善与发布 (2周)

- [ ] MCM配置界面
- [ ] 本地化支持（中/英）
- [ ] 存档兼容性测试
- [ ] 性能优化（确保月度运算轻量级）
- [ ] 发布与文档

## 七、与其他MOD的耦合边界

| 功能     | 本MOD负责       | 其他MOD负责     |
| ------ | ------------ | ----------- |
| 战略决议生成 | ✅ 完整实现       | —           |
| AI行为导向 | ✅ 通过Patch注入  | —           |
| 叛国检测   | ✅ 不忠值计算+预警广播 | 内战触发、审判剧情   |
| 国家精神变化 | ✅ 计算+月度广播    | 民心事件、叛乱概率   |
| 私人行为   | ✅ 触发+记录      | 具体事件演绎、外交连锁 |
| 外交影响   | ⚠️ 提供数据接口    | 外交大修等MOD读取  |

----


