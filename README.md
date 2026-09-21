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
- 国家政体：专制、寡头、议院、联邦四种制度，决定议事规则、执行效率与提案代价，君主可在御前会议中改革。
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

## 安装与注意事项

| 项 | 值 |
|---|---|
| 模块 ID | `CalradiaRoundtable` |
| 版本 | v1.2.0.0 |
| 游戏版本 | 骑马与砍杀2：霸主 v1.5.2 |
| 前置 | Bannerlord.Harmony、Bannerlord.ButterLib、Bannerlord.UIExtenderEx、Mod Configuration Menu v5（下称"四前置"） |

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
4. 存档兼容：目前 MOD 各版本存档**互不兼容**；如需使用，请提前预留一份纯净存档。

模块显示名保持 ASCII（`Calradia Roundtable`）。启动器读不出中文模块名，这是游戏本身的限制；中文名在游戏内呈现。

> ⚠️ 本 MOD 会写入存档（选择性持久化）。彻底停用前，请趁 MOD 仍启用另存一份干净档——否则存档里那些 `calradia_roundtable_*` 键将无法再被反序列化。

**注意事项**

- **游说不校验余额**：第纳尔不足时仍会扣（`Hero.ChangeHeroGold` 可致负值）。游说前请备足资金。
- **MCM 的「详细日志」**在联调期可能处于开启状态，长期游玩建议关闭。
- **中间档「远征」在实机中仍极少出现**（两端档位占压倒多数），属待调平衡项，可用 MCM「国情参与定档」调整。

## 更新日志

只记最近一版。v1.2.0 以前的批次原文见 [`docs/archive/CHANGELOG-历史卷.md`](docs/archive/CHANGELOG-历史卷.md)，完整索引见 [`docs/CHANGELOG.md`](docs/CHANGELOG.md)。

**v1.2.0（2026-09-21）**——新家族成立与两级会议落地，并收敛 26 条批次（编号 ⑮~㊴）：

- 新家族成立：可对有封赏之功的英雄提请「立族动议」，经君主同意后走**原生路径**建族（新生 Tier 2 家族、可正常参与政治）；主家须二择一付代价——**地轨**（拆自家一块封地）或**钱轨**（输纳 5 万第纳尔）。
- 立族装配：新家族自带 3 名定制 NPC（装备复刻本文化顶级兵、姓名与外貌随母家文化、性格随机不重样），家族旗自动生成（模板共 10 套：7 主 + 3 后备）。
- 两级会议：御前会议与家族会议分层召开，公私事务分开处理；家族会议开完自动退场。
- 一批实机硬伤订正：御前会议开屏崩溃、对话选项结束对话崩溃、野外开完御前会议掉进「战斗确认界面」、家族无名 / 空名英雄连锁崩溃、家族旗图标上下颠倒、家族详情页头像空白、王国页家族「成员」只算族长、百科英雄页「最后出现位置」空引用。
- 老档自愈：定制 NPC 的「已知晓」标记与激活状态在读档首帧自动补上。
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

完整约定见 `docs/代码规范.md`。改代码前需注意：

1. 代价只走 `ResolutionCost`，政体只走 `RoundtableEngine.GetGovernment`，文案只走 `Localizer`，不要另建一份。
2. 三角权重用于定价（`NationalAlignment`）时保持原值，只有用于决策（裁定、提案、支持度）时才放大离差。
3. 新增需持久化的状态时另开存档 key 与类型，不要往已注册的存档类型加字段；**成员级的 `[SaveableProperty]` 一个都不能漏**——漏标不会报错，读档静默归零。
4. 编译不等于部署，见上文。

`docs/` 下的文档：

- `项目报告.md` —— 当前状态、部署版本、待办与未决问题（接手先读开头「现状速览」）
- `蓝图.md` —— 设计总纲（索引）
- `蓝图-详版.md` —— 完整蓝图：架构、数据模型、核心模块、技术栈
- `变更案-2026-09-20-新家族成立.md` / `变更案-2026-09-21-两级会议体系.md` —— v1.2.0 需求来源
- `设计-立族NPC加点表.md` —— 立族定制 NPC 的属性与装备设计
- `对外契约层-草稿.md` —— 对外接口层草稿（未定稿）
- `文本规范.md` —— 文本与本地化规范
- `代码规范.md` —— 编码约定
- `CHANGELOG.md` —— 版本变更（只留索引表与已定版收敛说明）
- `M2-设计简报.md` / `M2-界面草稿.md` —— 自绘界面重建期的设计过程存档（已成文归档）
- `archive/` —— 只读历史卷：`变更案-v1.1.0~v1.5.0.md`、`CHANGELOG-历史卷.md`、`项目报告-历史卷.md`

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
| Version | v1.2.0.0 |
| Game version | Mount & Blade II: Bannerlord v1.5.2 |
| Requirements | Bannerlord.Harmony, Bannerlord.ButterLib, Bannerlord.UIExtenderEx, Mod Configuration Menu v5 (the "four prerequisites") |

1. The game must be v1.5.2, with the four prerequisites subscribed on the Steam Workshop.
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

Only the latest version is listed here. Pre-v1.2.0 batch texts live in [`docs/archive/CHANGELOG-历史卷.md`](docs/archive/CHANGELOG-历史卷.md); the full index is in [`docs/CHANGELOG.md`](docs/CHANGELOG.md).

**v1.2.0 (2026-09-21)** — clan foundation and two-tier councils, with 26 batches rolled up (index ⑮~㊴):

- Clan foundation: file a "foundation motion" for a hero of merit; once the ruler agrees, the clan is founded through the **native path** (a new Tier 2 clan taking part in politics normally). The parent house pays one of two prices — **land** (give up a fief of its own) or **coin** (pay 50,000 denars).
- Foundation assembly: the new clan comes with 3 custom NPCs (gear cloned from top-tier troops of its culture, names and looks following the parent culture, random non-repeating personalities) and an auto-generated banner (10 templates: 7 primary + 3 backup).
- Two-tier councils: royal council and clan council convene separately, splitting public from private affairs; the clan council exits automatically when done.
- A batch of crash/bug fixes: royal-council screen crash on open, dialogue-option crash on close, field councils dropping into the "battle confirmation" screen, chained crashes from unnamed/empty-name heroes, upside-down clan banners, blank portraits on the clan detail page, the kingdom page counting only the leader as clan "members", and a null reference in the hero encyclopedia's "last seen" field.
- Save self-healing: the "known" flag and activation state of custom NPCs are backfilled on the first frame of a load.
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

The full conventions live in `docs/代码规范.md`. Before changing code, note:

1. Cost only via `ResolutionCost`, government only via `RoundtableEngine.GetGovernment`, text only via `Localizer`. Do not create a second copy.
2. Keep the triad weights at their original values when used for pricing (`NationalAlignment`); only amplify the spread when used for decisions (adjudication, proposals, support).
3. When adding state that must persist, open a new save key and type; do not add fields to an already-registered save type. **Not one member-level `[SaveableProperty]` may be missed** — a miss raises no error and silently zeroes on load.
4. Compiling is not deploying; see above.

Documents under `docs/`:

- `项目报告.md` — current state, deployed version, TODO and open questions (read the "status at a glance" section first when taking over)
- `蓝图.md` — design outline (index)
- `蓝图-详版.md` — full blueprint: architecture, data model, core modules, tech stack
- `变更案-2026-09-20-新家族成立.md` / `变更案-2026-09-21-两级会议体系.md` — requirements sources for v1.2.0
- `设计-立族NPC加点表.md` — attribute and equipment design for the custom foundation NPCs
- `对外契约层-草稿.md` — draft external contract layer (not finalised)
- `文本规范.md` — text and localisation conventions
- `代码规范.md` — coding conventions
- `CHANGELOG.md` — version history (index table and frozen-version notes only)
- `M2-设计简报.md` / `M2-界面草稿.md` — archived design process of the custom-UI rebuild
- `archive/` — read-only history: `变更案-v1.1.0~v1.5.0.md`, `CHANGELOG-历史卷.md`, `项目报告-历史卷.md`

## Known issues

- The engine uses static state (`RoundtableEngine._states` etc.), which hampers isolated testing — a known architectural debt.

> Player-visible known issues (lobbying balance, verbose logging, the rare Expedition tier) are listed under "Notes" above.

## Licence

MIT, see `LICENSE`.

## Credits

Built on Bannerlord.Harmony, Bannerlord.ButterLib, Bannerlord.UIExtenderEx and MCM v5.
