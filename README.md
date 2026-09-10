# 卡拉狄亚圆桌会议 · Calradia Roundtable

> 给《骑马与砍杀2：霸主》的**贵族政治** MOD。
> 让王国不再由君主一人独断——每年（或随战况变化）召集领主开圆桌会议，按贵族性格、国情倾向与政治盟约裁定国家大政方针。

- **模块 ID**：`CalradiaRoundtable`
- **当前版本**：`v1.0.0.0`（公测首发）
- **适配游戏**：骑砍2 v1.5.2
- **依赖**：Bannerlord.Harmony · Bannerlord.ButterLib · Bannerlord.UIExtenderEx · Mod Configuration Menu v5（俗称「四前置」）

---

## 它做了什么

| 模块 | 说明 |
|---|---|
| **圆桌会议** | 决议不再由君主独断：各家族按性格权重提议，全国按影响力加权表决，君主一票不足以定乾坤（专制除外） |
| **三角指数** | 每个王国实时计算 `本我（对君主的向心力）/ 自我（实力与利益）/ 超我（道统与民心）`，直接驱动决议倾向 |
| **国家政体** | 专制 / 寡头 / 议院 / 联邦四种制度，**改变议事规则、执行效率与政治代价**；君主可在御前会议中主动改革 |
| **国家战略文化** | 九国各有性格：库赛特秋掠、巴旦尼亚守土、西帝国军团压境……**只加权，从不代行外交决策** |
| **分封角逐** | 攻下的城池不再被原版异步判走：王室持有、封臣申领、拍卖竞标、君主定夺 |
| **协防请求** | 敌**军团**压境时向国内求援，按民兵计价、多家分摊；7 天冷却，不会天天来烦你 |
| **国民度** | 战争疲劳 / 外交敌意 / 财政透支 / 民众厌战四项累积并回灌指数，让"长期战争"产生真实政治代价 |
| **御前会议** | 玩家过问国是的统一入口：议战略、分城池、议协防、催办分封、**议政体** |

---

## 安装（玩家）

1. 确认游戏版本为 **v1.5.2**，并通过 Steam 创意工坊订阅「四前置」。
2. 把 `CalradiaRoundtable` 整个文件夹放进：
   ```
   ...\Mount & Blade II Bannerlord\Modules\
   ```
   目录形如：
   ```
   Modules\CalradiaRoundtable\
     ├── SubModule.xml
     └── bin\Win64_Shipping_Client\CalradiaRoundtable.dll
   ```
3. 启动器里勾选 **Calradia Roundtable** 与四个前置，注意加载顺序（前置在上）。
4. 建议**新开档**。开发期存档记录的是 `v1.1.0.0`，与本版不一致会在读档时提示模组不匹配。

> 模块显示名保持 **ASCII**（`Calradia Roundtable`）——启动器 MOD 列表读不出中文名，这是游戏限制，不是 bug。

---

## 从源码构建（协作者）

**唯一需要改的地方**是 `StrategicCouncil/CalradiaRoundtable.csproj` 顶部的两个目录：

```xml
<BannerlordDir>你的 骑砍2 安装目录</BannerlordDir>
<WorkshopDir>你的 steamapps\workshop\content\261550</WorkshopDir>
```

推荐**不要**改这个文件，而是新建 `Directory.Build.props`（已被 `.gitignore` 忽略）：

```xml
<Project><PropertyGroup>
  <BannerlordDir>D:\Steam\steamapps\common\Mount &amp; Blade II Bannerlord</BannerlordDir>
  <WorkshopDir>D:\Steam\steamapps\workshop\content\261550</WorkshopDir>
</PropertyGroup></Project>
```

然后：

```powershell
dotnet build "StrategicCouncil\CalradiaRoundtable.csproj" -c Debug --nologo
```

路径没配好时构建会**直接给出中文报错**告诉你缺哪个目录，不会抛一堆 `TaleWorlds.*` 找不到。

### 部署（关键，别漏）

`bin\Win64_Shipping_Client\` **不是**游戏加载点，必须把产物拷到模块目录：

```powershell
$src = "StrategicCouncil\bin\Win64_Shipping_Client"
$dst = "…\Mount & Blade II Bannerlord\Modules\CalradiaRoundtable\bin\Win64_Shipping_Client"
Copy-Item "$src\CalradiaRoundtable.dll" $dst -Force
Copy-Item "$src\CalradiaRoundtable.pdb" $dst -Force
```

> 游戏运行时该 DLL 被独占，部署前须**完全退出游戏与启动器**。
> 历史教训：曾误判"编译即部署"，导致整轮改动未生效、白测一局。

---

## 目录结构

```
StrategicCouncil/
├── SubModule.xml              模块清单（版本 / 依赖 / 入口类）
├── CalradiaRoundtable.csproj  构建配置（仅需改两个目录）
└── src/
    ├── Models/                纯数据模型：可序列化、不依赖游戏逻辑
    ├── Core/                  引擎逻辑
    │   ├── RoundtableEngine*.cs   引擎分部：生命周期与编排 / 目标加权 / 政体 / 指数 / 贵族政治
    │   ├── DraftGenerator.cs      草案生成与裁定打分
    │   ├── ResolutionCost.cs      **提案代价的唯一出口**
    │   ├── FiefAuctionEngine.cs   分封角逐
    │   ├── DefenseRequestEngine.cs 协防
    │   ├── StateManager.cs        每日推演：国民度 / 不忠 / 国家精神
    │   ├── StrategicCulture.cs    九国战略文化
    │   ├── UiPort.cs              **UI 请求端口（IUiPort）**——核心不依赖 UI 的关键
    │   ├── Save/                  存档定义
    │   └── Settings/              MCM 配置
    ├── UI/                    表现层（问询弹窗、场景通知）
    └── HarmonyPatches/        对原生逻辑的挂钩
```

`Core/` 下的 `RoundtableEngine` 原为单文件千行类，已按职责拆为 `partial` 分部文件——**按功能找文件，不必通读**。

**分层是单向的**：核心逻辑**不依赖**表现层。核心要弹窗时只说"请求展示"
（`UiPort.ShowCouncil(...)` 这类调用），实现由 `UI/UiPortHost.cs` 提供、
在 `RoundtableSubModule`（组装根）启动时注入。全 MOD **只有组装根**同时认识 Core 与 UI，
因此核心逻辑可以脱离游戏 UI 单独演进与验证。

---

## 开发约定（改代码前请读）

完整版见 `docs/代码规范.md`，最要紧的四条：

1. **单一数据源**——代价只走 `ResolutionCost`、政体只走 `RoundtableEngine.GetGovernment`、文案只走 `Localizer`。**禁止**在别处另写一份常量或直接读底层表。
2. **"度量"与"决策"分开放大**——同一组三角权重，用于**定价**（`NationalAlignment`）必须保真，用于**决策**（裁定/提案/支持度）才可放大离差。混在一起会双双顶到钳位。
3. **新增持久化一律"新 key + 新类型"**——不要往已注册的存档类型加字段（会牵连玩家旧档）。旧档不含新类型 ⇒ 零风险。
4. **编译 ≠ 部署**——见上文「部署」一节。

文档（`docs/`）：

| 文件 | 用途 |
|---|---|
| `项目报告.md` | **开工前先读**：当前状态、部署版本、待办与未决问题 |
| `蓝图.md` | 设计总纲（**索引**，权威正文见下条） |
| `蓝图-详版.md` | 完整蓝图：架构 / 数据模型 / 核心模块详解 / 技术栈 / 耦合边界 |
| `变更案-v1.1.0.md` | v1.1.0 需求来源（变更案原文） |
| `代码规范.md` | 约定与踩过的坑 |
| `CHANGELOG.md` | 版本变更 |

---

## 已知问题

- **战争疲劳**目前只累积、无消费点（死指标），待接线。
- 引擎使用**静态状态**（`RoundtableEngine._states` 等），不利于隔离测试；是已知的架构债，非缺陷。
- 详细日志 `VerboseLogging` 在联调期可能被打开——长期游玩请在 MCM 里关掉，否则日志会持续增长。

---

## 许可

见 `LICENSE`。

## 致谢

基于 **Bannerlord.Harmony / ButterLib / UIExtenderEx / MCM v5** 构建。
