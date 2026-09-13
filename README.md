# 卡拉迪亚圆桌会议（Calradia Roundtable）

> **桌上的决议，桌下的利益。**

《骑马与砍杀2：霸主》的贵族政治 MOD。它**不新增任何按钮**，只改写按钮背后的决策逻辑：王国的战略方针不再由君主一人拍板——领主按各自性格与国情提出方案，全国按影响力加权表决，再交由原生 AI 执行。

- **桌上**：圆桌会议随战况召开，公开议定"这一仗打多狠"。决议、分封、协防、改制，都摆在明面走流程。
- **桌下**：私盟互相背书、派系抱团、游说买票、角逐里的利益交换——每一项都能改变桌上的票数。

明面合乎制度，暗处合乎人情。

## 基本信息

| 项 | 值 |
|---|---|
| 模块 ID | `CalradiaRoundtable` |
| 版本 | v1.0.0.0 |
| 游戏版本 | 骑马与砍杀2：霸主 v1.5.2 |
| 前置 | Bannerlord.Harmony、Bannerlord.ButterLib、Bannerlord.UIExtenderEx、Mod Configuration Menu v5（下称"四前置"） |

## 功能

**桌上的决议**

- 圆桌会议：战况变化时召开，领主按性格权重提议、按影响力加权表决。
- 三角指数：每个王国计算本我（对君主的向心力）、自我（实力与利益）、超我（道统与民心），驱动决议倾向。
- 国家政体：专制、寡头、议院、联邦四种制度，决定议事规则、执行效率与提案代价，君主可在御前会议中改革。
- 国家战略文化：九国各有行为倾向（库赛特秋掠、巴旦尼亚守土等），只加权，不代行外交决策。
- 国民度：战争疲劳、外交敌意、财政透支、民众厌战四项累积并回灌指数。
- 御前会议：玩家过问国是的统一入口——议战略、分城池、议协防、催办分封、议政体、**议人脉**。

**桌下的利益**

- 私盟：两家约定在议会上互相背书、在角逐中倾向让位，为期 90 天，到期自动失效。
- 派系：几家抱成集团，投票时集体背书、角逐中互相让位。君主不结党——结党也买不来，只看交情。
- 游说买票：定档之后、付费之前，花第纳尔把别家的票拉到自己这边。
- 分封角逐：攻下的城池先归王室，再由君主分封、封臣申领或拍卖竞标；竞争者之间可以谈价让位。
- 君主训示：你自己不结党，却可以给派系老大递一句话——"主动出击"或"固守本土"。**是建议不是命令**：首领与你的关系够好才领命，否则婉拒；为期 90 日，到期自然失效。
- 协防请求：敌军团压境时向国内求援，按民兵计价、多家分摊；同城同家 7 天内只提请一次。

## 安装

1. 游戏需为 v1.5.2，并在 Steam 创意工坊订阅四前置。
2. 将 `CalradiaRoundtable` 文件夹放入 `...\Mount & Blade II Bannerlord\Modules\`，目录结构如下：

   ```
   Modules\CalradiaRoundtable\
     ├── SubModule.xml
     ├── GUI\Prefabs\                自绘界面 prefab
     ├── ModuleData\                 配置与本地化 XML
     └── bin\Win64_Shipping_Client\CalradiaRoundtable.dll
   ```

3. 启动器中勾选 Calradia Roundtable 与四个前置，前置需排在前面。
4. 建议新开档。开发期存档记录的是 v1.1.0.0，与此版本不一致时读档会提示模组不匹配。

模块显示名保持 ASCII（`Calradia Roundtable`）。启动器读不出中文模块名，这是游戏本身的限制；中文名在游戏内呈现。

> ⚠️ 本 MOD 会写入存档（选择性持久化）。彻底停用前，请趁 MOD 仍启用另存一份干净档——否则存档里那些 `calradia_roundtable_*` 键将无法再被反序列化。

## 构建

`StrategicCouncil/CalradiaRoundtable.csproj` 顶部有两个需按本机情况设置的目录：

```xml
<BannerlordDir>骑砍2 安装目录</BannerlordDir>
<WorkshopDir>steamapps\workshop\content\261550</WorkshopDir>
```

建议不改该文件，而是新建 `Directory.Build.props`（已在 `.gitignore` 中）：

```xml
<Project><PropertyGroup>
  <BannerlordDir>D:\Steam\steamapps\common\Mount &amp; Blade II Bannerlord</BannerlordDir>
  <WorkshopDir>D:\Steam\steamapps\workshop\content\261550</WorkshopDir>
</PropertyGroup></Project>
```

然后构建：

```powershell
dotnet build "StrategicCouncil\CalradiaRoundtable.csproj" -c Debug --nologo
```

目录配置不正确时，构建会直接提示缺少哪个目录，而不是抛出一堆 `TaleWorlds.*` 引用错误。

### 部署

`bin\Win64_Shipping_Client\` 不是游戏加载点，构建产物必须同步到模块目录。**要同步的不止 DLL**——`SubModule.xml`、`ModuleData/`、`GUI/`（自绘界面 prefab）都要一起；只拷 DLL 会出现"代码明明写了、界面却不出现"：

```powershell
$src = "StrategicCouncil"
$dst = "…\Mount & Blade II Bannerlord\Modules\CalradiaRoundtable"

Copy-Item "$src\SubModule.xml" "$dst\" -Force
Copy-Item "$src\ModuleData\*"  "$dst\ModuleData\" -Recurse -Force
Copy-Item "$src\GUI\*"         "$dst\GUI\" -Recurse -Force
Copy-Item "$src\bin\Win64_Shipping_Client\CalradiaRoundtable.dll" "$dst\bin\Win64_Shipping_Client\" -Force
Copy-Item "$src\bin\Win64_Shipping_Client\CalradiaRoundtable.pdb" "$dst\bin\Win64_Shipping_Client\" -Force
```

游戏或启动器运行时会独占该 DLL，部署前需完全退出两者。DLL 被占用时复制会**失败且不报错**，务必核对运行目录的时间戳。

## 目录结构

```
StrategicCouncil/
├── SubModule.xml
├── CalradiaRoundtable.csproj
├── GUI/Prefabs/               自绘界面（Gauntlet）prefab，自动扫描，无需注册
├── ModuleData/                配置与本地化 XML
└── src/
    ├── Models/                  数据模型，不依赖游戏逻辑
    ├── Core/                    引擎逻辑
    │   ├── RoundtableEngine*.cs     分部：生命周期与编排 / 目标加权 / 政体 / 指数 / 贵族政治
    │   ├── DraftGenerator.cs        草案生成与裁定打分
    │   ├── ResolutionCost.cs        提案代价的唯一出口
    │   ├── FiefAuctionEngine.cs     分封角逐
    │   ├── DefenseRequestEngine.cs  协防
    │   ├── StateManager.cs          每日推演：国民度 / 不忠 / 国家精神
    │   ├── StrategicCulture.cs      九国战略文化
    │   ├── UiPort.cs                UI 请求端口
    │   ├── Save/                    存档定义
    │   └── Settings/                MCM 配置
    ├── UI/                      表现层
    └── HarmonyPatches/          对原生逻辑的挂钩
```

`RoundtableEngine` 原为单文件千行类，现按职责拆为若干 `partial` 分部文件。

分层为单向：`Core` 不依赖 `UI`。核心需要弹窗时调用 `UiPort` 上的方法，实现由 `UI/UiPortHost.cs` 提供，并在 `RoundtableSubModule` 启动时注入；只有 `RoundtableSubModule` 同时引用两侧。

## 开发约定

完整约定见 `docs/代码规范.md`。改代码前需注意：

1. 代价只走 `ResolutionCost`，政体只走 `RoundtableEngine.GetGovernment`，文案只走 `Localizer`，不要另建一份。
2. 三角权重用于定价（`NationalAlignment`）时保持原值，只有用于决策（裁定、提案、支持度）时才放大离差。
3. 新增需持久化的状态时另开存档 key 与类型，不要往已注册的存档类型加字段；**成员级的 `[SaveableProperty]` 一个都不能漏**——漏标不会报错，读档静默归零。
4. 编译不等于部署，见上文。

`docs/` 下的文档：

- `项目报告.md` —— 当前状态、部署版本、待办与未决问题（接手先读开头「现状速览」）
- `蓝图.md` —— 设计总纲（索引）
- `蓝图-详版.md` —— 完整蓝图：架构、数据模型、核心模块、技术栈
- `变更案-v1.1.0.md` —— v1.1.0 需求来源
- `代码规范.md` —— 编码约定
- `CHANGELOG.md` —— 版本变更
- `M2-设计简报.md` / `M2-界面草稿.md` —— 自绘界面重建期的设计过程存档（已成文归档）

## 已知问题

- 引擎使用静态状态（`RoundtableEngine._states` 等），不利于隔离测试，属已知架构债。
- 中间档「远征」在实机中仍极少出现（两端档位占压倒多数），属待调平衡项，可用 MCM「国情参与定档」调整。
- 游说不校验余额：第纳尔不足时仍会扣（`Hero.ChangeHeroGold` 可致负值）。
- MCM 的「详细日志」在联调期可能处于开启状态，长期游玩建议关闭。

## 许可

MIT，见 `LICENSE`。

## 致谢

基于 Bannerlord.Harmony、Bannerlord.ButterLib、Bannerlord.UIExtenderEx、MCM v5 构建。
