# 卡拉迪亚圆桌会议（Calradia Roundtable）

> **桌上的决议，桌下的利益。**

《骑马与砍杀2：霸主》的贵族政治 MOD。它**不新增任何按钮**，只改写按钮背后的决策逻辑：王国的战略方针不再由君主一人拍板——领主按各自性格与国情提出方案，全国按影响力加权表决，再交由原生 AI 执行。

- **桌上**：圆桌会议随战况召开，公开议定"这一仗打多狠"。决议、分封、协防、改制，都摆在明面走流程。
- **桌下**：私盟互相背书、派系抱团、游说买票、角逐里的利益交换——每一项都能改变桌上的票数。

明面合乎制度，暗处合乎人情。

## 功能

**桌上的决议**

- 圆桌会议：战况变化时召开，领主按性格权重提议、按影响力加权表决。
- 三角指数：每个王国计算本我（对君主的向心力）、自我（实力与利益）、超我（道统与民心），驱动决议倾向。
- 国家政体：专制、寡头、共和、联邦四种制度，决定议事规则、执行效率与提案代价，君主可在御前会议中改革；**2026-10-04 政体大修**后，每档政体都长出一套独占玩法——专制的**皇室吸纳**（把封臣家的人才与血脉收进皇室）、寡头的**三族共治**（提案要三席点头才算数）、共和的**派系表决**（君主也不能独断）、联邦的**私盟网络**（每家三份、皇室四份，同类也能签两份）。
- 王座也会易主：君主可以被逼退位——寡头看的是哪一家的实力已经压过皇室并且持续了三十天，共和看的是圆桌上的加权表决，联邦只要四分之一的家族不满就能启动罢免流程，而专制要三重极端同时发生，门槛全档最高。逼宫成功王座换人，失败就是君臣血仇。
- 国家战略文化：**八国**各有行为倾向（库赛特秋掠、巴旦尼亚守土等），只加权，不代行外交决策。
- 国民度：战争疲劳、外交敌意、财政透支、民众厌战四项累积并回灌指数。
- 御前会议：玩家过问国是的统一入口——议战略、分城池、议协防、催办分封、议政体、**议人脉**。

**桌下的利益**

- 私盟：两家约定在议会上互相背书、在角逐中倾向让位，为期 90 天，到期自动失效。
- 派系：几家抱成集团，投票时集体背书、角逐中互相让位。君主不结党——结党也买不来，只看交情。
- 游说买票：定档之后、付费之前，花第纳尔把别家的票拉到自己这边。
- 分封角逐：攻下的城池先归王室，再由君主分封、封臣申领或拍卖竞标；竞争者之间可以谈价让位。
- 君主训示：你自己不结党，却可以给派系老大递一句话——"主动出击"或"固守本土"。**是建议不是命令**：首领与你的关系够好才领命，否则婉拒；为期 90 日，到期自然失效。
- 协防请求：敌军团压境时向国内求援，按民兵计价、多家分摊；同城同家 7 天内只提请一次。

**什么时候用得上**

- 你带兵打下一座城，功勋榜上却总记在君主名下——论功行赏已改按实际战场贡献记账，这次记的是你。
- 桌上的票数对你不利——游说买票、私盟背书、派系集体投票，三条路都能把结果掰过来。
- 敌军团压境、孤城难守——发协防请求，按民兵计价摊给国内各家。
- 想让国家换个方向打——身为君主，改革政体、向派系首领递话；身为封臣，把你那一票按影响力砸进决议。
- 看见 AI 忽然死战、忽然停手，想知道为什么——决议六档与大远征规则，让整块大陆的战略走向「有迹可循」。

## 本版更新（v3.0.1 · 2026-12-11｜封地上限曲线 + 立族联动）
- **封地上限按人手算**：软上限 = 成年领主 −（等级−1）− 1 ＋ 政体修正；硬上限 +1。超软上限竞拍越囤越贵，到硬上限拒绝新增（竞拍/受封/恩典）。
- **立族联动**：只有人力富余（自由人手 ≥1）或封地超限的家族才分家；未达压力不进候选。
- **政体修正**：专制 +1、联邦 +1；寡头/共和 0。
- ⚠ **版本号统一**：对外版本与 `SubModule.xml <Version>` 均为 `v3.0.1`（旧档会提示「模组不匹配」，建议新开档或先备份）。

## 上一版修复（v1.3.2 · 2026-11-03｜BUG 修复小版本）
- **外敌攻占**：敌国取得的城不再被本国过期分封排期抢回；过期排期与待偿同步作废。
- **玩家君主**：AI 不再代行恩典/褫夺；不忠 ≥8 的抄地改为弹「是/否」，否后 30 天不再追问。
- **买地不涨不忠**：删除“未参战拍得城池 +2”，改战功待偿——拍卖抽成交价 20% 分红、免费分封扣关系、君主保留满 5 年按季结算（每族每季 ≤2）。
- **读档不刷屏**：大贵族“不参拍”通知静默；未分配领地通知状态随档。
- **派系合并**：立场距离 0、领袖关系 ≥25、合计 ≤4 家时自动收口，不再“主张相同却永久两派”。
- **婚配**：玩家君主国封臣恢复自动做媒（30 天/国、同族 180 天）；恩典新增「媒官推荐」批量撮合；婚配按门第/民族/关系/年龄/催婚排序，女 40 / 年龄差 15 自动不排（手动仍可）。
- **立族**：定制 NPC 固定 2 男 2 女；选人池、赐婚半桩等修复。
- ⚠ **存档**：`SubModule.xml` 版本号升到 `v1.3.2`，老档会提示「模组不匹配」，建议新开档。
- 上一版 **v1.3.1**（2026-10-19）：君主流程、分封自留城、雇佣兵持地、国策三态、议和加权、决议计时修正；上一版 **v1.3.0**（2026-10-04）：政体大修、退位、政治生活补全，详见 `docs/core/CHANGELOG.md`。

## 安装与注意事项

| 项 | 值 |
|---|---|
| 模块 ID | `CalradiaRoundtable` |
| 版本 | v3.0.1（模块 `<Version>` 同步为 `v3.0.1`；升版后老档会提示不匹配） |
| 游戏版本 | 骑马与砍杀2：霸主 v1.5.3 |
| 前置 | Bannerlord.Harmony、Bannerlord.ButterLib、Bannerlord.UIExtenderEx、Mod Configuration Menu v5（下称"四前置"） |

1. 游戏需为 v1.5.3，并在 Steam 创意工坊订阅四前置。
2. 将 `CalradiaRoundtable` 文件夹放入 `...\Mount & Blade II Bannerlord\Modules\`，目录结构如下：

   ```
   Modules\CalradiaRoundtable\
     ├── SubModule.xml
     ├── GUI\Prefabs\                自绘界面 prefab
     ├── ModuleData\                 配置与本地化 XML
     └── bin\Win64_Shipping_Client\CalradiaRoundtable.dll
   ```

3. 启动器中勾选 Calradia Roundtable 与四个前置，前置需排在前面。
4. 存档兼容：目前 MOD 各版本存档**互不兼容**；如需使用，请提前预留一份纯净存档。

模块显示名保持 ASCII（`Calradia Roundtable`）。启动器读不出中文模块名，这是游戏本身的限制；中文名在游戏内呈现。

> ⚠️ 本 MOD 会写入存档（选择性持久化）。彻底停用前，请趁 MOD 仍启用另存一份干净档——否则存档里那些 `calradia_roundtable_*` 键将无法再被反序列化。

**注意事项**

- **游说不校验余额**：第纳尔不足时仍会扣（`Hero.ChangeHeroGold` 可致负值）。游说前请备足资金。
- **MCM 的「详细日志」**在联调期可能处于开启状态，长期游玩建议关闭。
- **中间档「远征」在实机中仍极少出现**（两端档位占压倒多数），属待调平衡项，可用 MCM「国情参与定档」调整。

## 更新日志

只记最近一版。v1.2.2 以前的批次原文见 [`docs/archive/CHANGELOG-历史卷.md`](docs/archive/CHANGELOG-历史卷.md)，完整索引见 [`docs/core/CHANGELOG.md`](docs/core/CHANGELOG.md)。

**v3.0.1（2026-12-11）**——封地上限曲线 + 立族联动：软上限按人手算（成年领主 − 带队需求 − 1 + 政体修正）、硬上限 +1；超软竞拍变贵、到硬拒绝新增；立族仅限人力富余或封地超限；`SubModule <Version>` 统一 v3.0.1。

**v1.3.2（2026-11-03）**——BUG 修复小版本：外敌攻占的城不再被本国过期排期抢回；玩家君主不再被 AI 代行恩典/褫夺；不忠 ≥8 自动抄地改手动「是/否」；拍卖买地不再涨不忠（改战功待偿：20% 分红 / 免费分封扣关系 / 5 年按季结算）；读档不再刷屏未分配领地通知；同立场派系自动合并；玩家君主国封臣恢复自动结婚 ＋ 媒人台批量撮合；立族 NPC 固定 2 男 2 女。

**v1.3.1（2026-10-19）**——君主流程、分封自留城、雇佣兵持地、国策三态、议和加权、决议计时修正。

 **v1.2.2（2026-09-29）**——**六条实验轨转正（删开关、删旧路）** ＋ **战争目标⇒停战复核** ＋ **存档失败修复** ＋ **全量代码审核**：

 - **实验轨转正**：**立族 / 决策模块 / 五特质性格画像 / 分封角逐 V2 / 派系立场体系 / 自绘界面**——原先要在 MCM 手工开启的开关**全部移除**，这些功能**默认即为此前"开"时的行为**；MCM 键 **61 → 49**。
 - **分封角逐只剩一套流程**：密封出价（各家按家族资金约一成各写各的报价）＋ 桌下交易 ＋ 君主决断；旧的"每日公开竞价 / 必须压过最高价"那套**已整体删除**（含每日旧状态机与旧 AI 出价）。
 - **界面一律自绘**：31 处原生弹窗兜底与 `M2Ui.cs` 一并删除（⚠️ 自绘屏成为唯一路径，界面出异常时请反馈日志）。
 - **战争目标 ⇒ 停战复核**：既定目标全部搞定（城/堡已归我国、村镇已被掠夺）⇒ 开一次御前会议只议「要不要停战」；通过才**引用原版停战裁定**（`MakePeaceAction`，本 MOD 不另拟赔款条款）；否决后不天天问，只有目标被更新过才再复核。
 - **修复**：① 存档失败（「无法创建存档数据」——`List<WarObjective>` **容器漏注册**）；② 玩家出价界面打不开（`ShowBidding` 调用被"删原生兜底"脚本误删，**编译器抓不到**，靠全量审核的孤儿检查抓到）。
 - **质量**：新增四道部署前门禁（产物/键/存档/代码），审核后**私有死代码清零**；规范补 5 处（§五「转正即删旧路」等）。
 - 存档兼容：各版本存档**互不兼容**；如需使用，请提前预留纯净存档。

 **v1.2.1（2026-09-24）**——**档位跷跷板**：六个动员档位改为一根平衡木（以**骚扰**为中轴）：

- 档位跷跷板：**建设 / 防御**会**提升**繁荣、忠诚、治安、民兵与属村户数（建设每日每块封地：繁荣 +6、忠诚与治安 +0.5、民兵 +2、属村户数 +3）；**骚扰档各项归零**，原生日增全额保留；**袭击 / 远征**才转向军事端（远征繁荣 −15，不再是旧版的 −20）；**大远征**繁荣 −60、民兵 **+10**。
- 大远征独立化：不再是想提就提，需先过**硬性门槛**——本国在战，且忠诚 ≥35、繁荣 ≥1000，并满足下列之一：交战敌国 ≥2 / 敌军已入境 / 战事已持续一个游戏年以上。门槛对**玩家与 AI 一视同仁**，**国情倾向同样受它约束**。
- 展示层同步：六档卡片的「日耗」一栏改为**跷跷板双端读数**（左内政 / 右战力，如 `+6\|0.80x`），详情带补上此前缺失的「战力端」，MCM 说明改为按两端描述。
- 顺带订正：忠诚 / 治安下限由 **15 抬到 30**（原下限会落进原生「低忠诚惩罚 + 贪腐」区间）；协防「代价由被协防地区繁荣度承担」的旧文案（实现早已不扣繁荣）。
- 存档兼容：各版本存档**互不兼容**；如需使用，请提前预留纯净存档。

---

> 以下为开发者内容。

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
    │   ├── StrategicCulture.cs      八国战略文化
    │   ├── UiPort.cs                UI 请求端口
    │   ├── Save/                    存档定义
    │   └── Settings/                MCM 配置
    ├── UI/                      表现层
    └── HarmonyPatches/          对原生逻辑的挂钩
```

`RoundtableEngine` 原为单文件千行类，现按职责拆为若干 `partial` 分部文件。

分层为单向：`Core` 不依赖 `UI`。核心需要弹窗时调用 `UiPort` 上的方法，实现由 `UI/UiPortHost.cs` 提供，并在 `RoundtableSubModule` 启动时注入；只有 `RoundtableSubModule` 同时引用两侧。

## 开发约定

完整约定见 `docs/core/代码规范.md`。改代码前需注意：

1. 代价只走 `ResolutionCost`，政体只走 `RoundtableEngine.GetGovernment`，文案只走 `Localizer`，不要另建一份。
2. 三角权重用于定价（`NationalAlignment`）时保持原值，只有用于决策（裁定、提案、支持度）时才放大离差。
3. 新增需持久化的状态时另开存档 key 与类型，不要往已注册的存档类型加字段；**成员级的 `[SaveableProperty]` 一个都不能漏**——漏标不会报错，读档静默归零。
4. 编译不等于部署，见上文。
- **自检（六道门禁）**：正本在 `tools/audit/`（keys／code／save／docs／release／deploy），一条命令全跑：`pwsh -File tools/audit/audit-all.ps1`；CI（`.github/workflows/audit.yml`）跑其中**不需游戏**的四道，`release`／`deploy` 在本地跑或 SKIP。

`docs/` 下的文档（**分区索引见 [`docs/README.md`](docs/README.md)——接手先看它**）：

- `core/` —— **常青**：`项目报告.md`（现状速览，接手先读）、`蓝图.md`（**唯一蓝图**：第一部纲要 ＋ 第二部详版）、`代码规范.md`、`文本规范.md`、`CHANGELOG.md`
- `design/` —— **在制**：`变更案-2026-09-27-派系立场体系.md`、`变更案-2026-09-30-停战复核参与感.md`、`设计-立族NPC加点表.md`、`M2-设计简报.md`、`M2-界面草稿.md`
- `reviews/` —— **报告**：`代码审查报告-2026-10-01.md`
- `archive/` —— **只读历史**：`变更案-v1.1.0~v1.5.0.md`、`变更案-2026-09-20/21/23-*.md`、`对外契约层-草稿.md`、`CHANGELOG-历史卷.md`、`项目报告-历史卷.md`

## 已知问题

- 引擎使用静态状态（`RoundtableEngine._states` 等），不利于隔离测试，属已知架构债。

> 玩家可感知的已知问题（游说余额、详细日志、远征档位罕见）已列在上文「注意事项」。

## 许可

MIT，见 `LICENSE`。

## 致谢

基于 Bannerlord.Harmony、Bannerlord.ButterLib、Bannerlord.UIExtenderEx、MCM v5 构建。

---

# Calradia Roundtable (English)

> **Deals on the table, interests under it.**

A noble-politics mod for *Mount & Blade II: Bannerlord*. It **adds no new buttons**; it rewrites the logic behind them. A kingdom's strategic course is no longer decided by the ruler alone — lords propose according to their own personality and the state of the realm, the realm votes by weighted influence, and the native AI carries it out.

- **On the table**: the round table convenes as the war situation changes and openly decides "how hard to fight this war". Resolutions, fief grants, mutual defence and government reform are all handled openly, by procedure.
- **Under the table**: private pacts trading endorsements, factions banding together, lobbying to buy votes, interest-swapping during contests — each of them can change the vote count at the table.

Legitimate in the open, human in the dark.

## Features

**Deals on the table**

- Round table: convenes when the war situation changes; lords propose weighted by personality, and vote weighted by influence.
- Triad Index: every kingdom computes Id (loyalty to the ruler), Ego (power and interest) and Superego (legitimacy and popular will), which drive its resolution tendencies.
- Government types: autocracy, oligarchy, assembly and confederation, each setting the rules of procedure, execution efficiency and proposal cost. The ruler can reform it in the Royal Council.
- National strategic culture: **eight kingdoms** with their own behavioural tendencies (Khuzait autumn raids, Battanian defence of home soil, …). They only apply weights; they never make diplomatic decisions themselves.
- National condition: war fatigue, diplomatic hostility, fiscal overstretch and public war-weariness accumulate and feed back into the index.
- Royal Council: the single entry point for the player to meddle in state affairs — strategy, fief distribution, mutual defence, pressing land grants, government reform, and **networking**.

**Interests under the table**

- Private pacts: two houses agree to endorse each other at council and to yield to each other in contests, for 90 days, expiring automatically.
- Factions: several houses form a bloc, endorsing collectively when voting and yielding to each other in contests. Rulers do not form factions — and cannot buy one either; only personal ties count.
- Lobbying: after the tier is set and before paying, spend denars to pull other houses' votes to your side.
- Fief auctions: captured towns belong to the crown first, then the ruler grants them, vassals claim, or the fief is auctioned; competitors can negotiate a price to stand down.
- Royal directives: you form no factions of your own, but you may send a word to a faction leader — "attack" or "hold the home front". **It is advice, not an order**: leaders obey only if their relation with you is high enough, and otherwise politely decline. It lasts 90 days and expires on its own.
- Defence requests: when an enemy army bears down, ask the realm for help; priced by militia and shared among houses; at most one request per house per town every 7 days.

**When it matters**

- You take a town with your own army and the merit roll still credits the ruler — merit now records actual battlefield contribution, and this time it is you.
- The votes are against you — lobbying, pact endorsements and collective faction votes are three ways to turn the result around.
- An enemy army bears down on an isolated town — file a defence request and share the cost, priced by militia, across the realm.
- You want the realm to fight somewhere else — as ruler, reform the government and send a word to a faction leader; as a vassal, throw your influence-weighted vote into the resolution.
- You see the AI suddenly fight to the death or suddenly stop and want to know why — six resolution tiers and the Grand Expedition rule make the continent's strategic course traceable.

## Installation and notes

| Item | Value |
|---|---|
| Module ID | `CalradiaRoundtable` |
| Version | v3.0.1 (module `<Version>` is now v3.0.1; old saves will report a mismatch) |
| Game version | Mount & Blade II: Bannerlord v1.5.3 |
| Requirements | Bannerlord.Harmony, Bannerlord.ButterLib, Bannerlord.UIExtenderEx, Mod Configuration Menu v5 (the "four prerequisites") |

1. The game must be v1.5.3, with the four prerequisites subscribed on the Steam Workshop.
2. Put the `CalradiaRoundtable` folder into `...\Mount & Blade II Bannerlord\Modules\`, with this structure:

   ```
   Modules\CalradiaRoundtable\
     ├── SubModule.xml
     ├── GUI\Prefabs\                custom-drawn UI prefabs
     ├── ModuleData\                 configuration and localisation XML
     └── bin\Win64_Shipping_Client\CalradiaRoundtable.dll
   ```

3. In the launcher, tick Calradia Roundtable and the four prerequisites; prerequisites must load first.
4. Save compatibility: the mod's versions are currently **NOT** save-compatible with one another; if you intend to use the mod, keep a clean save ready in advance.

The module display name stays ASCII (`Calradia Roundtable`). The launcher cannot render non-ASCII module names — a limitation of the game itself. The Chinese name appears in game.

> ⚠️ This mod writes to the save (selective persistence). Before disabling it for good, save a clean copy while the mod is still enabled — otherwise the `calradia_roundtable_*` keys in that save can no longer be deserialised.

**Notes**

- **Lobbying does not check your balance**: denars are deducted even when insufficient (`Hero.ChangeHeroGold` can go negative). Bring enough before you lobby.
- **The MCM "Verbose Logging" switch** may be left on during development; turn it off for long campaigns.
- **The middle tier "Expedition"** still appears very rarely in play (the two extremes dominate); it is a pending balance item, tunable via the MCM option on national-condition participation.

## Changelog

Only the latest version is listed here. Pre-v1.2.1 batch texts live in [`docs/archive/CHANGELOG-历史卷.md`](docs/archive/CHANGELOG-历史卷.md); the full index is in [`docs/core/CHANGELOG.md`](docs/core/CHANGELOG.md).

**v3.0.1 (2026-12-11)** — fief-cap curve + clan-founding linkage: manpower-based soft cap (adult lords − party demand − 1 + government bonus), hard cap +1; above soft bids cost more, at hard new acquisitions are refused; clan founding only with manpower surplus or fief overflow; `SubModule <Version>` unified to v3.0.1.

**v1.3.2 (2026-11-03)** — bug-fix release: enemy captures no longer pulled back by a stale native distribution queue; AI no longer performs grace/seizure for a player ruler; disloyalty >=8 confiscation is a manual yes/no; buying land no longer raises disloyalty (war-claim settlement: 20% dividend / free-grant relation loss / 5-year conversion); no more repeated unassigned-fief notices on load; identical-stance factions merge; vassals auto-marry again plus a matchmaker bulk screen; clan-founding NPCs fixed at 2 male + 2 female.

**v1.3.1 (2026-10-19)** — ruler flow, fief retention, mercenary land ban, three-state opinion, peace weighting, resolution timer.

**v1.2.1 (2026-09-24)** — the **stance seesaw**: the six mobilisation tiers become a balance beam with **Harass** at its centre:

- Stance seesaw: **Build / Defend** now **raise** prosperity, loyalty, security, militia and village hearths (Build, per day and per fief: prosperity +6, loyalty & security +0.5, militia +2, hearths +3); **Harass is all zero**, leaving the native daily growth untouched; **Raid / Expedition** turn to the war end (Expedition −15 prosperity, no longer −20); **Great Expedition** −60 prosperity but **+10** militia.
- Great Expedition is gated: it now needs being at war plus loyalty ≥ 35 and prosperity ≥ 1000, and at least one of: two or more enemy kingdoms, enemy armies already inside your lands, or a war running for a full game year. The gate applies to **player and AI alike**, and the **national tendency obeys it too**.
- UI follow-up: the tier cards' "daily" column shows the **two ends of the seesaw** (civic / war, e.g. `+6\|0.80x`), the detail band gained the previously missing war end, and the MCM description was rewritten the same way.
- Also fixed: the loyalty / security floor was raised from **15 to 30** (the old floor sat inside the native low-loyalty penalty and corruption bands); and the stale "mutual defence costs the aided region's prosperity" text (the implementation stopped doing that long ago).
- Save compatibility: versions are currently **NOT** save-compatible with one another; keep a clean save ready in advance.

---

> Developer content follows.

## Building

Two directories at the top of `StrategicCouncil/CalradiaRoundtable.csproj` must be set for your machine:

```xml
<BannerlordDir>Bannerlord install directory</BannerlordDir>
<WorkshopDir>steamapps\workshop\content\261550</WorkshopDir>
```

Rather than editing that file, create `Directory.Build.props` (already in `.gitignore`):

```xml
<Project><PropertyGroup>
  <BannerlordDir>D:\Steam\steamapps\common\Mount &amp; Blade II Bannerlord</BannerlordDir>
  <WorkshopDir>D:\Steam\steamapps\workshop\content\261550</WorkshopDir>
</PropertyGroup></Project>
```

Then build:

```powershell
dotnet build "StrategicCouncil\CalradiaRoundtable.csproj" -c Debug --nologo
```

If the directories are misconfigured, the build tells you which one is missing instead of throwing a pile of `TaleWorlds.*` reference errors.

### Deployment

`bin\Win64_Shipping_Client\` is not a load point for the game; build output must be synced to the module directory. **It is not only the DLL** — `SubModule.xml`, `ModuleData/` and `GUI/` (custom UI prefabs) go too. Copying only the DLL produces "the code is there but the UI never appears":

```powershell
$src = "StrategicCouncil"
$dst = "…\Mount & Blade II Bannerlord\Modules\CalradiaRoundtable"

Copy-Item "$src\SubModule.xml" "$dst\" -Force
Copy-Item "$src\ModuleData\*"  "$dst\ModuleData\" -Recurse -Force
Copy-Item "$src\GUI\*"         "$dst\GUI\" -Recurse -Force
Copy-Item "$src\bin\Win64_Shipping_Client\CalradiaRoundtable.dll" "$dst\bin\Win64_Shipping_Client\" -Force
Copy-Item "$src\bin\Win64_Shipping_Client\CalradiaRoundtable.pdb" "$dst\bin\Win64_Shipping_Client\" -Force
```

The game or launcher holds the DLL exclusively while running, so fully exit both before deploying. When the DLL is locked the copy **fails silently** — always check the timestamp in the runtime directory.

## Directory layout

```
StrategicCouncil/
├── SubModule.xml
├── CalradiaRoundtable.csproj
├── GUI/Prefabs/               custom-drawn (Gauntlet) prefabs, auto-scanned, no registration needed
├── ModuleData/                configuration and localisation XML
└── src/
    ├── Models/                  data models, no game-logic dependency
    ├── Core/                    engine logic
    │   ├── RoundtableEngine*.cs     partials: lifecycle and orchestration / target weighting / government / index / aristocracy
    │   ├── DraftGenerator.cs        draft generation and adjudication scoring
    │   ├── ResolutionCost.cs        the single source of proposal cost
    │   ├── FiefAuctionEngine.cs     fief auctions
    │   ├── DefenseRequestEngine.cs  mutual defence
    │   ├── StateManager.cs          daily simulation: national condition / disloyalty / national spirit
    │   ├── StrategicCulture.cs      eight-kingdom strategic culture
    │   ├── UiPort.cs                UI request port
    │   ├── Save/                    save definitions
    │   └── Settings/                MCM configuration
    ├── UI/                      presentation layer
    └── HarmonyPatches/          hooks into native logic
```

`RoundtableEngine` used to be a single thousand-line class; it is now split into several `partial` files by responsibility.

Layering is one-way: `Core` does not depend on `UI`. When the core needs a popup it calls a method on `UiPort`, implemented by `UI/UiPortHost.cs` and injected at `RoundtableSubModule` startup; only `RoundtableSubModule` references both sides.

## Development conventions

The full conventions live in `docs/core/代码规范.md`. Before changing code, note:

1. Cost only via `ResolutionCost`, government only via `RoundtableEngine.GetGovernment`, text only via `Localizer`. Do not create a second copy.
2. Keep the triad weights at their original values when used for pricing (`NationalAlignment`); only amplify the spread when used for decisions (adjudication, proposals, support).
3. When adding state that must persist, open a new save key and type; do not add fields to an already-registered save type. **Not one member-level `[SaveableProperty]` may be missed** — a miss raises no error and silently zeroes on load.
4. Compiling is not deploying; see above.
- **Self-check (six gates)**: canonical scripts live in `tools/audit/` -- run them all with `pwsh -File tools/audit/audit-all.ps1`. CI runs the four that need no game install; `release` / `deploy` run locally or SKIP.

Documents under `docs/` (see the **[`docs/README.md`](docs/README.md) index](docs/README.md) first when taking over):

- `core/` — evergreen: `项目报告.md` (status at a glance), `蓝图.md` (the single blueprint: Part 1 outline + Part 2 full口径), `代码规范.md`, `文本规范.md`, `CHANGELOG.md`
- `design/` — work in progress: the two `变更案-2026-09-27/30-*.md` change proposals, `设计-立族NPC加点表.md`, `M2-设计简报.md`, `M2-界面草稿.md`
- `reviews/` — reports: `代码审查报告-2026-10-01.md`
- `archive/` — read-only history: `变更案-v1.1.0~v1.5.0.md`, `变更案-2026-09-20/21/23-*.md`, `对外契约层-草稿.md`, `CHANGELOG-历史卷.md`, `项目报告-历史卷.md`

## Known issues

- The engine uses static state (`RoundtableEngine._states` etc.), which hampers isolated testing — a known architectural debt.

> Player-visible known issues (lobbying balance, verbose logging, the rare Expedition tier) are listed under "Notes" above.

## Licence

MIT, see `LICENSE`.

## Credits

Built on Bannerlord.Harmony, Bannerlord.ButterLib, Bannerlord.UIExtenderEx and MCM v5.
