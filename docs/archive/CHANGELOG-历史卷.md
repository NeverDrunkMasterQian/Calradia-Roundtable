# CHANGELOG · 历史卷

> 本卷由 `CHANGELOG.md` 于 **2026-09-17** 按「**定版即归档**」原则切出，**正文一字未改**（含 append-only 时期的全部原文与"勿合并勿删改"批注）。
> **收录 A（2026-09-17 切出）**：已随 `v1.1.0` 及更早版本发布的全部批次原文——从 `## [Unreleased] - 2026-09-16（不忠死亡循环·治本…）` 起，至最早一节 `## [0.1.0] - 2026-08-30（Phase 1 脚手架）` 止。
> **收录 B（2026-09-21 追加）**：`v1.2.0` 定版的 **26 条批次原文（编号 ⑮~㊴）**，见本卷顶部「v1.2.0 批次原文」节（**只读**）。
> **现行记录**见 `CHANGELOG.md`——它只保留 头部索引表 + `## [1.2.0]` / `## [1.1.0]` 定版收敛说明 + **尚未发版**的在制节。
> 按「定版即归档」原则：一版真正发版后，其批次原文即移入本卷，主文件只留该版的收敛说明。

---

## v1.2.0 批次原文（⑮~㊴，2026-09-21 对外发布）

> **本卷于 2026-09-21 按「定版即归档」追加以下原文，一字未改。只读·勿据此改码。**
> 收录区间：`> **⑮ 在制第四条 v1.6.0「新家族成立」` 起，至 `> **归档**：待实机回填后并入 `docs\代码规范.md`（拟 §二十一…` 止。
> 源头：`CHANGELOG.md` 原「`v1.2.0` 索引表」下方的逐条批次批注；索引表本身留在主文件。

> **⑮ 在制第四条 `v1.6.0`「新家族成立」· P1 ＋ P1.5（2026-09-20 18:56，未发版，不在上表 12 个之列）**：P1 = `IsPlayerProposer` 收口 ＋ `RankMeritClans` ＋ MCM 总开关 **`crt_set_clan_foundation`**（默认 `false`）；P1.5 = **定制 NPC 模板**落地——新增 `ModuleData\clanfound_npc_templates.xml`（`SubModule.xml` 注册 `<XmlName id="NPCCharacters" path="clanfound_npc_templates" />`），**7 主模板（六大文化 ＋ 诺德）＋ 3 套后备 = 10 套**，Σ 技能均 **1920**。**语言键升至 EN / CNs 各 59**（`_audit_keys.ps1` 实跑，[A]~[F] 差集全空）；`Localizer` 中英各 531 键。**`SubModule.xml` 新增 `<DependedModule Id="NavalDLC" Optional="true" />`**（诺德模板依赖 War Sails DLC 资源）。**取代 ⑭ 的 429568 成为当前最新 DLL**：**409088** B / `E713EC80…F840`（dev / 游戏 / release **三处逐位一致**）。⚠️ **本条一并推翻一处误判**：诺德**不是**「次要文化」，而是 **War Sails DLC（模块 `NavalDLC`）的完整文化 ＋ 独立王国**（`Kingdom.nord`／"Kingdom of the Nordvyg"／首都 `Settlement.castle_EN2`）；根因是排查原版数据时**只扫 `SandBoxCore`/`SandBox`/`Native`、漏掉 DLC 模块**，红线已固化进 `代码规范.md`。详见 `docs\变更案-2026-09-20-新家族成立.md` §12。
>
> **⑯ P1.5 两处静默故障订正（2026-09-21，未发版，纯 XML ＋ 部署，DLL 不变仍为 409088）**：⑮ 里 P1.5 的两处写法**都是静默故障，靠日志看不出来**——① `<Xmls>` 的注册写成了**扁平** `<XmlName … />`（应为 `<XmlNode>` 包装）⇒ `XmlResource.GetXmlListAndApply` 只 `SelectNodes("Xmls/XmlNode")` 再取其 `XmlName` 子元素，**扁平写法选不中、不报错、静默忽略** ⇒ `clanfound_npc_templates.xml` **从未被加载过**（"照抄原版 `path="lords"`"只抄了 `path`、**没抄外层结构**）；② 诺德模板**硬引用 DLC 独有**的 `npc_companion_equipment_template_nord`（只存在于 `NavalDLC`）⇒ 未装 War Sails DLC 时 `MBEquipmentRoster.AddEquipmentRoster(null, …)` 空引用、被 `MBObjectManager.LoadXML` 的 `catch (Exception) { }` **静默吞掉**，**从该节点起整份 `NPCCharacters` 合并文档全丢**（原版 ＋ 本 MOD 一起丢，日志无痕）。**订正**：注册改 `<XmlNode>` 包装（含 `<IncludedGameTypes>`）；**新建 `ModuleData/clanfound_equipment_sets.xml`**（自带 `clanfound_nord_equipment`，按 `EquipmentRosters`（**复数**）注册，12 套 ＝ 10 战斗 ＋ 2 平民，内容为 DLC 集**逐条等价副本**），诺德模板两处 `<EquipmentSet>` 改引之；整模块同步部署（**含新增文件**）。**验收**：新建「装 / 不装 DLC 两情景引用解析」自检 —— **装备集引用 20 处两情景均 0 缺失**（修正前诺德那 2 处在"无 DLC"情景悬空）；物品 50 处仅 `nord_sword_1_t2` / `nord_casual_tunic` **2 件 DLC 独有**（按 `代码规范.md` §十四 D 表判**不致命**，槽位留空）；`Xmls/XmlNode == 2` 且 `Xmls/XmlName == 0`。**红线固化进 `代码规范.md` §十四**（新立：XML 注册结构 ＋ 跨版本引用 ＋ 两情景自检 ＋ XML 也要部署）。详见 `docs\变更案-2026-09-20-新家族成立.md` §4.8 D / §11 P1.5b / §12。
>
> **⑰ 御前会议开屏崩溃 · 硬伤加固（2026-09-21 06:37，未发版，DLL 变动）**：玩家（君主）**拉军团 → 攻城 → 原版城池归属裁决 → 找军团内家族长开御前会议**，点下对话选项后**客户端中断**。`council_debug.log` **戛然而止**在 `[御前会议] 对话判定(token=hero_main_options)：对方=弥林 我方是君主=True 对方是统治家族=False → 显示`（文件 mtime 同为 06:26:47），此后**一行不留**；`council_observe.log` 停在第 13 天（06:26:35），**世界时间未再推进**。**全量统计证明"不是被 catch 吞掉"**：`已挂层 92 / 选择界面已打开 65 / 挂层失败 0 / 议事单异常 0 / 召集异常 0 / 开屏被拒 0 / Request 被拒 0`——**成功路径写了 157 行、失败路径一行没有** ⇒ 中断点**不在任何 catch 的覆盖范围内**。**已排除**：prefab 缺失（`M2Choice.xml` 75901 B，与源码逐文件 MD5 一致）、旧 DLL（源码 09-20 18:55:56 ↔ 部署 DLL 09-20 18:56:08 同步）。**根因待崩溃报告器定性**（本轮只做加固，不臆断根因）。**加固五处**：① `M2ChoiceScreen.ProcessPending` **整段**包 try/catch（此前是整条 M2 链上**唯一裸奔的一环**，异常会中断该帧后续全部逻辑、含 `SettingsPersistence.Tick()`）＋ 在"装配完成 / 即将挂层"处埋**关键分界日志**（走 `LogError`，不受「详细日志」开关控制）；② `M2ChoiceScreen.ProcessPendingHandoff` 的交接回调同加护栏；③ `PrivyCouncilConsequence`（**跑在对话回调里、上方没有任何本 MOD 的 catch**）同加护栏；④ `M2LayerHost.Open` **补"宿主屏必须是地图屏"判断**——此前**只判 `TopScreen == null`**，而本类注释早就写着"挂层失败（通常是 TopScreen 不是地图屏）"，**代码从未真的判断过**；判据取**类型名后缀 `MapScreen`**（原版 `MapScreen` 与 DLC `NavalMapScreen` 都命中；不引入对 DLC 程序集的强依赖；日志实证 92 次挂层的宿主全为 `NavalMapScreen`）；⑤ `M2ChoiceScreen` 加**帧号**（`BeginFrame` 挂在 `OnApplicationTick` 最开头、`_pendingFrame = _frame + 1`），使"同帧登记 → 下一帧挂层"**真正成立**——此前 tick 内"先登记（第 203 行）、后挂层（第 226 行）"在**同一帧**完成，与本类注释声明的"延后到下一帧"相违。**代价与边界（须知）**：加固后若真命中"TopScreen 不是地图屏"，界面**不再挂层、也不再崩，而是记一条 `开屏被拒：TopScreen=XXX 不是地图屏`**，表现为"点了会议没反应"；`M2ChoiceScreen` 的挂层失败分支**尚未回退原生弹窗**（列后续项）。**取代 ⑯ 的 409088 成为当前最新 DLL**：**410112** B / `53F65962BDCC380F41118D3DBA46CCD0`（dev / 运行目录逐位一致）。红线固化进 `代码规范.md` §十五。
>
> **⑰ 实机验收回填（2026-09-21 09:00）**：加固后 DLL 实跑 **21 次开屏全部正常**——`选择界面已登记 21` ＝ `选择界面已打开 20` ＋ `数字输入界面已打开 1`（20＋1＝21，**严丝合缝**），`开屏异常 / 挂层失败 / 开屏被拒 / 召集入口异常` **全 0**；`[选择界面] 已挂层` 累计 **89**（宿主全部 `NavalMapScreen`，**地图屏判断未误伤**）。**时序修复已实证**：日志里 `选择界面已登记（N 项），落地帧 X（当前 X-1）` 与随后的 `装配完成 … 即将挂层` **帧号相差 1** ⇒ "同帧登记 → 下一帧挂层"真正成立（旧版是同一帧内先登记后挂层）。期间玩家于 08:29:59 / 08:30:16 / 08:30:39 **连开三次御前会议（共 6 项）全部正常**。⚠️ **但这不等于 ⑰ 的根因已定位**——原崩溃那个具体状态（军团 ＋ 攻城后那一两帧）**未被重放**，**根因仍待复现**，故 ⑰ 的加固属于"覆盖到位 + 路径畅通"，不是"问题已证明修好"。
>
> **⑱ 2026-09-21 08:54 崩溃报告 → 经查为原版缺陷，与本 MOD 无关（2026-09-21 09:00）**：ExceptionSentry 首份报告（`Modules\ExceptionSentry\Log\Crash_Report_20260921_085425.html`）的**根因在"内部异常 2"**：`System.NullReferenceException`，栈为 `HeroVM.ExecuteLink()` → `EncyclopediaManager.GoToLink` → `GauntletMapEncyclopediaView.ExecuteLink` → `EncyclopediaData.SetEncyclopediaPage` → 反射构造 `EncyclopediaHeroPageVM` → `Refresh()` → **`Helpers.HeroHelper.GetLastSeenText(Hero hero)`**——即**点开某个英雄的百科页**时崩，与界面开屏路径无关（崩溃前后 MOD 日志无任何开屏记录，最后一次开屏是 08:31:10）。**归属已证**：在游戏目录全部 DLL 里搜，`GetLastSeenText` **只出现于原版** `bin\Win64_Shipping_Client\TaleWorlds.CampaignSystem.dll` 与 `TaleWorlds.CampaignSystem.ViewModelCollection.dll`；`HeroHelper` 亦只在官方程序集（`TaleWorlds.CampaignSystem` / `ViewModelCollection` / `NavalDLC` / `SandBox` / `SandBox.GauntletUI` / `StoryMode`）——**没有任何第三方 MOD 的 DLL 含它**。本 MOD 源码 `GetLastSeenText` / `HeroHelper` / `Encyclopedia` **0 命中**，且**无任何 Hero 创建代码**（`new Hero(` / `HeroCreator` / `CreateHero` / `SpawnHero` / `AddHero` 全 0；唯一 `AddHero` 命中是注释里的 `AddHeroGeneralConversations`）。
> ⚠️ **报告里的 `[MOD]` 标记是误判，须知**：ExceptionSentry 按**命名空间白名单**打标，而 `Helpers` 是短命名空间、不在其官方白名单里，故把原版帧标成了 MOD（报告自身也记着"已识别类型 `Helpers.HeroHelper`，但没有找到对应 DLL"）。**读该工具的报告一律以"内部异常"链的最内层为准**（工具自己也提示了"优先看内部异常"）。
> **处置**：原版缺陷。若高频，可选**在本 MOD 加极小兜底 Harmony patch**（`GetLastSeenText` 判空后返回占位文本）或装社区百科修复类 mod——**本批未做**。**未验证项**：`GetLastSeenText` 的内部实现未反编译，故"该英雄为何为 null"**不下结论**。
>
> **⑲ 两级会议体系 · P2（2026-09-21 09:33，未发版，DLL 变动）**：用户判定「**立族属于家事**」并拍板把圆桌会议**拆为国家 / 家族两级**（**两次会** · **族长决断＋成员表态** · **先文档再动手**），设计另立 **`docs\变更案-2026-09-21-两级会议体系.md`**（含 §0.4 技术底座实证、§3.8 雇佣军基线、§6.6 验收、§七 分步）。**本轮交付 P2a＋P2b**：
> ① **家族会议骨架**——新增 `Core/ClanMeetingEngine`（议程装配 ＋ **参会者＝家族领主 ＋ 流浪者同伴**，两取数口**分别取不合并** ＋ **表态计算复用五特质画像**、为此**只增** `RoundtableEngine.GetHeroTraitProfile` ＋ 家族概况与日志）与 `UI/ClanMeetingUI`（**复用 `M2ChoiceScreen`**，表态借**详情带**展示；自绘 ＋ 原生双路径）；
> ② **入口（**只有一条：对话**）**——与**自己家族成员或流浪者同伴**对话（照抄御前会议那套：中英双行 ＋ priority 200 ＋ 挂 `hero_main_options`）。⚠️ **原拟的"据点菜单"入口（`town`/`castle`/`village`）已于当日按用户裁定删除**（原话："**玩家可以很方便的找到自己的家族成员，你加这个属于没事找事**"）——**实现与专属语言键一并清掉**（无死键）。**技术留档**：据点菜单 API 曾 `ilspycmd` 实证（`AddGameMenuOption` 签名、menuId 取值、`LeaveType`），并查明 `GetPresumedGameMenu` 对**不存在的 menuId 会静默新建空菜单**的陷阱——**结论留档备查，代码不保留**；
> ③ **`politics` 迁入家族会议**（**只换入口**，`PoliticalEcologyUI` 一字不改）：**开态御前移除、关态仍在原位**（口径 8）；
> ④ **雇佣军基线成立**（用户口径三："新设立一个基线"）——全库清点得 **7 处**国事接口（原变更案只列 1 处；**本轮新发现 4 处**：`ProcessPendingManualCouncil` / `PrivyCouncilCondition` / `RoundtableUI.ShowCouncil` / `FiefAuctionUI.TryNotifyPlayer`；另 2 处即「P1 遗留」项），**全部改走单一判据 `IsPlayerProposer`**（其语义**升格为"国事入口的守门人"**；**关态与旧写法逐字等价 ⇒ 关态行为一行不变**）；**家族会议不受限**（雇佣军照常可开家事会）。
> **验收**：构建 **0 警告 0 错误**；`Localizer` 中英键**集合完全一致**（新增 `clan_*` 25 键）；`_audit_deploy.ps1` `[2] CONTENT DIFFERS = none`。**取代 ⑰ 的 410112 成为当前最新 DLL**：**422912** B / `B1FDF244F36FF2738D2295AD6445E532`（dev / 运行目录逐位一致）。
> **两处口径调整（须知）**：**`motion`「待批动议」项延后到 P3a**（当前无动议源，加空项无法验收）；**P2a 的「立族动议」只到"可见 ＋ 族长决断留痕"**，选人（`ClanFoundationUI`）与御前审批在 P3a 接上。**实机验收待用户跑**，含 **§6.4**：据点菜单**提前注册**是否与原生初始化冲突 —— **若冲突则只保留对话入口**（降级方案已备）。
>
> **⑳ 对话选项"结束对话"引发的崩溃 · 根因定位与修复（2026-09-21 09:46，未发版，DLL 变动）**：装了 ExceptionSentry 后连报两次（**06:26:47 御前会议 / 09:42:09 家族会议**），**同源**。**报告本身没归对因**（把疑似 `[MOD]` 打在 `TaleWorlds.Library`、归因可信度"低"），**真正的证据在报告附带的"最近的游戏日志尾部"**：`P -> (calradia_roundtable_clanmeeting_zh)` → 紧接 `--------------- Conversation End ---------------` → `Voice object for text id is not found: `（**冒号后为空**）→ NRE；**内部异常 1** 定到 `ConversationManager.ProcessSentence`。**根因（`ilspycmd` 反编译实证）**：`ProcessSentence` 的顺序是 `UpdateCurrentSentenceText()` → **`RunConsequence()`（我们的回调在此跑）** → **之后仍要读** `_currentSentenceText`（取配音动画）与 `SpeakerAgent.Character`（取配音路径）；**在 consequence 里调 `EndConversation()` 会当场清空这两者**，而 `ProcessSentence` 不知情地继续用 ⇒ **NullReferenceException**。**为什么难复现**：那两行访问在 `if (CampaignMission.Current != null)` **之内** —— 对话不在 Mission 里跑时整段跳过，同一写法有时安然无恙（06:08 成功 / 06:26 崩）。**修复**：把 `AddPlayerLine` 的 **`outputToken` 由 `token` 自身改为 `"close_window"`**（= `ConversationManager` 预注册 stateMap 里的 **4**，`IsConversationEnded() => ActiveToken == 4`），**并删掉两个 consequence 里的 `EndConversation()`** ⇒ 结束动作改由 `DoOptionContinue` 在 **`ProcessSentence` 返回之后的安全位置**执行。**连带修复**：家族会议入口多在**据点菜单**（跟同伴说话），那种对话结束后顶层屏回的是**据点菜单屏而非大地图**，会被 ⑰ 加的"只在地图屏挂层"检查拒绝（表现为"点了没反应"）⇒ `ClanMeetingUI.ProcessPending` 增**等大地图闸门**（`M2LayerHost.CanOpenNow()`，不在大地图就挂起、只留一次痕，出城回大地图后自动开议）。**⚠️ 这是既有 bug、非本轮引入**：御前会议那条从 09-10 起就带着这个写法，家族会议入口只是**让它更容易被碰到**。**实证留档**：`close_window` **用 `findstr` 搜不到**（.NET 字符串字面量是 **UTF-16**，findstr 默认按 ANSI 搜）——本次先误判过一次"该字符串不存在"，最终靠反编译 stateMap 拿到权威取值。**取代 ⑲ 的 421376 成为当前最新 DLL**：**421888** B / `722AE1E81C776A9B650C21D8207E1CB1`（dev / 运行目录逐位一致）。规约固化进 `代码规范.md` §十五 **I / J**。**实机验收（2026-09-21 上午，用户）**：两条入口**均不再崩溃** —— ① **野外**从家族界面发起（找队伍内同伴对话）→ 开议后返回**家族页面**（非地图屏 ⇒ 闸门生效）→ 退出家族页面回到大地图时**家族会议界面正常出现**；② **据点内**与领兵族人对话同样正常 ⇒ `close_window` 与"等大地图闸门"双双按设计工作。（附带结论：**界面确实开出来了**，说明这不是"把崩溃换成静默拒绝"式的假修复。）
>
> **㉑ 家族会议自动退场（2026-09-21 09:59，未发版，DLL 变动）**：⑳ 修完崩溃后用户实测反馈"**开完议还要手动退出一次家族界面**才看到界面，很怪"。**根因是 ⑰/⑳ 那道"只在地图屏挂层"的闸门过于一刀切**：家族会议的入口本就是"**在家族界面里**跟队伍内同伴说话"，对话结束后 TopScreen 回到**家族界面**（不是地图屏）⇒ 只能挂起等玩家自己退。**改法：闸门内分两类** —— ① **家族界面 ⇒ 代为退出这一层**（新增 `M2LayerHost.IsClanScreenNow()` ＋ `ScreenManager.PopScreen()`）：该屏正是发起处、玩家意图已明确，替他退出**符合意图、不算打断**；② **据点菜单等其余非地图屏 ⇒ 仍只挂起**：那是玩家自己的操作上下文（他可能还想在城里做别的），代退就是**打断**，等他出城回大地图时自动开议。**安全性**：`PopScreen()` 经 `ilspycmd` 反编译确认是**同步**的（直接 `_screenList.Remove(TopScreen)` 再激活下一层），故关一次、下一帧即通行；新增 `_clanScreenClosing` 钉死"**最多只关一层**"，万一未生效就退回旧行为 —— **连关两层会把地图屏一并弹掉**，这是必须守住的红线。**取代 ⑳ 成为当前最新 DLL**：**421888** B / `8A52B07D53490B4DE5A0A0E78F41CF66`（dev / 运行目录逐位一致）。规约写进 `代码规范.md` §十五 **J**（含"哪类屏该代退、哪类只该等"的判据表）。**实机验收待用户跑**。
>
> **㉒ P3a · 立族动议链（2026-09-21 10:08，未发版，DLL 变动）**：变更案《两级会议体系》§七 的 **P3a** 落地——**两级链全线贯通**：① **家族会议（家事）产出动议** → ② **御前会议（国事）批准/否决**。**新增文件**：`Models/ClanMotionRecord.cs`（扁平 DTO：动议 id / 来源家族 / 提议者 / 随迁名单 / 提案日 / 状态 / 裁决日 / **审批方指定的封地**；成员仅 `string`/`int`）；`Core/ClanFoundationEngine.cs`（**P3a 段**：王国级准入 `EvaluateAiPropose`＝「规模 `Fiefs>=4`」**OR**「战局 `warCount>=2` 或 `WarFatigue>=40`」，**并带回真正算出的判据值供留痕**（红线 4）；家族级准入 `ShouldClanFoundAsSource`（封地 ≥2 ＋ 有合规夫妻）；候选遴选 `CollectCandidates`（复用 `WarMeritTracker.RankMeritClans`，不另造）；`PickCouple` / `BuildMigrateSet`（§4.3.1 取人与随迁）；`ProduceAiMotions`）；`Core/ClanMotionRegistry.cs`（**动议仓库**——**文档未指定、按现有架构归位的状态持有者**：因 `ClanMeetingEngine` 的红线是"禁持状态"，把唯一那份状态单独放出来，引擎类才保得住无状态）；`UI/ClanMotionUI.cs`（**三级递进**：选动议 → 批准/否决 → **指定封地**，照 `FiefCouncilUI` 的"一帧一屏、只置位不连弹"范式）。**改动**：`ClanMeetingUI.RouteFound`（家族会议选人 → 产出动议；**动议资格沿用 `IsPlayerProposer`——雇佣军服务期内不可提**，§3.5 末段）；`PrivyCouncilUI` 新增 `motion` 项（**三条件缺一不可**：开态 ＋ **仅君主** ＋ **确有待批动议**，故常态不给议事单加项）；`RoundtableSaveDefiner` 类定义 **11** ＋ 容器（**10 留给 P3b 的 `ClanFoundationRecord`**，编号只追加）；`RoundtableBehavior.SyncData` 新 key `calradia_roundtable_clanmotion_v1`（**刻意放在"有王国状态才写"分支之外**，避免"动了议却不落盘"的静默丢失）；`FiefCouncilUI.CandidateSettlements` **private → public**（《立族稿》§5.2「只增：抽出地块池取数口」，**实现一字未改**）；`RoundtableEngine.TriggerCouncil` **挂 AI 侧评审**（**红线 7「触发源唯一」**：立族不新增开会理由，只搭已有会议的顺风车；**包 try/catch——评审异常绝不拖垮会议本身**）。**取人规则**（§4.3.1）：A 路径＝族内挑**一对夫妻**（硬约束：非领袖 / 成年 / **部队不在军团中** / **有同族配偶**），随迁含其同族子女；B 路径＝玩家在界面**指定 N 名同伴**，走**同一份 `BuildMigrateSet`**。**⚠️ 本批边界（须知）**：**批准后不建族**——`Found()` 装配序列（迁移成员 / 注入 3 名定制 NPC / Tier 2 / 封地划拨 / **整段回滚**）属 **P3b**；日志与界面文案均写明"**待执行**"，免得被当成"批了却没反应"。**验收**：构造 **0 警告 0 错误**；键审计 `[A]`–`[F]` 全绿、**Zh=En=599**、`[G]` 无新增死键；**取代 ㉑ 成为当前最新 DLL**：**448000** B / `D7BFE320EDBC92D1E2E33171686E573F`（dev / 运行目录逐位一致）。**实机验收待跑**。
>
> **㉓ ㉑ 的"代退家族界面"被推翻 · 改为"界面直接叠在家族界面上"（2026-09-21 10:13，未发版，DLL 变动）**：㉑ 为满足"不想手动退出家族界面"而采用"**代为退出**家族界面（`ScreenManager.PopScreen()`）再开议"——**实测把画面卡在加载态**。**日志证据**（`council_debug.log` 10:11）三行**落在同一秒**：`当前不在大地图（多半是在据点菜单里发起的）：已挂起` → `当前在家族界面：已代为退出这一层` → `[选择界面] 已挂层：宿主=NavalMapScreen`，随后按 ESC、**日志再无一行**（世界时间也不再推进）。**根因**：拆屏会**连带激活下一层**（地图屏），而此刻地图屏刚 `HandleActivate/HandleResume`、**尚未稳住**，紧接着往它身上挂层就**定格**住了 —— 这与 ⑰ 立"只在地图屏挂层"时担心的"悬空层"是同一类状态时序问题的另一面。**正解：根本不动屏**——`M2LayerHost` 把**家族界面**一并列入可挂宿主（新增 `IsAllowedHost` ＝ `IsMapScreen ‖ IsClanScreen`；挂层机制经实证是 `ScreenBase.AddLayer`，**对任何屏通用**，而家族界面是"**玩家主动打开的稳定屏**"，界面直接叠上去**既不切屏、也不悬空**，玩家关掉自绘层后仍留在家族界面）。`ClanMeetingUI` **删除全部代退逻辑**（含 `_clanScreenClosing` 字段、`IsClanScreenNow` 与 `using TaleWorlds.ScreenSystem`）；**据点菜单仍只等不代退**（那是玩家自己的操作上下文）。**留档口径**：`IsClanScreen` 只用于"**判断能不能挂**"，其注释已写明"**不要**据此写代退"；规范 §十五 J 的处置表同步订正。**取代 ㉒ 成为当前最新 DLL**：**447488** B / `7201F040D09DBA6B508742DA62A1AAF2`（dev / 运行目录逐位一致）。**实机验收待跑**。
>
> **㉔ P3b · 立族装配序列（2026-09-21 10:28，未发版，DLL 变动）**：《立族稿》§七 的 **P3b** 落地——**立族全链贯通（批准即建族）**。**新增**：`Models/ClanFoundationRecord.cs`（扁平 DTO：新家族 / 来源家族 / 族长 / 随迁名单 / 注入名单 / 封地 / 成立日 / Tier / **成立时成年数** / 溯源动议 id）；`Core/ClanFoundationRegistry.cs`（记录仓库，**只是账本、不参与任何判定**）。**`ClanFoundationEngine.Found()`** 按 §4.4.2 的 ⓪~⑭ 实现：`CreateClan(id)` → **随机取名**（`NameGenerator.GenerateClanName`，**反射**）→ 文化 → **随机旗**（`CreateRandomClanBanner`，seed 用自写确定性哈希）→ 入国 → **Tier 2** → **迁移成员**（B 路径先 `CompanionOf = null` ＋ `SetNewOccupation(Lord)`；带兵者**显式补 `party.ActualClan`**）→ **注入 3 名定制 NPC**（按文化选模板 ＋ 文化幂等保险 ＋ **显式补五特质**）→ `SetLeader` → `IsNoble` → `SetInitialHomeSettlement` → `OnClanCreated` → **封地划拨**；**整段回滚**（`Rollback`：**先送人回原家族、再 `DestroyClanAction.Apply` 销毁 `Leader == null` 的空壳**——**绝不留野家族污染 `Kingdom.Clans`**）。`ClanMotionUI.DecideApprove` **批准即执行**（执行失败**不撤回"已批准"状态**——那是审批结果、与执行成败是两件事；但**明确播报** `motion_exec_failed`，不许静默）。存档新 key `calradia_roundtable_clanfound_v1` ＋ 类定义 **10**（§六 早已占位，本批补上）。**⚠️⚠️ 本轮推翻变更案 4 条 API 断言**（**编译实证**，非推测）：① **`Clan.Tier` 不是"public 可写"**，实为 `public int Tier { get; private set; }`（§4.5 把"**类内部**可写"误读成公开可写；`_tier` 全类只有该 setter 一个赋值点）⇒ **必须反射调 private setter**；② **三个"地图色字段"是 `private uint`**，外部**根本赋不了值**，且只在 `UpdateBannerColorsAccordingToKingdom` 的"`Kingdom == null`"分支才参与显示——本路径入国后走 `Kingdom != null` 分支、**直接按王国配色刷 `Banner` 对象**，故**照文档回填既编译不过、对结果也无影响**；③ **`ClanTierModel.CompanionToLordClanStartingTier` 是实例属性**，须走 `Campaign.Current.Models.ClanTierModel`；④ **`GetDeterministicHashCode` 不存在**（改自写确定性哈希）。⇒ **教训固化进 `代码规范.md` §十六**：**变更案的 API 断言一律以编译 / 反编译实证为准，P0 文档不能当权威**。**取代 ㉓ 成为当前最新 DLL**：**456704** B / `492FCA562E23B48D4100E4842BDDC7A2`（dev / 运行目录逐位一致）。**实机验收待跑**。
>
> **㉕ P3b 首个实机 bug ·「新建家族没有名字」引发的连锁崩溃（2026-09-21 10:50，未发版，DLL 变动）**：P3b 首次实机运行，**建族流程走完、但家族名为空**；玩家观察到三件事：**① 一开和新家族相关的页面就卡死；② 3 名定制 NPC 一个都没进来；③ 自己的队伍旗帜"变成新家族的"**。**崩溃报告**指向 `TaleWorlds.CampaignSystem.Encyclopedia.Pages.DefaultEncyclopediaClanPage.InitializeListItems` 的 NRE——它做的第一件事就是 `clan.Name.ToString()`。**MOD 日志更直接**：同一次建族里 `取名异常：NullReferenceException` ＋ `注入第 1/2/3 名定制 NPC 失败：NullReferenceException`。**根因是一处"自引用"时序陷阱**：`Clan.CreateClan(id)` **只建对象、立刻注册进 `CampaignObjectManager`（⇒ 立刻出现在 `Clan.All` 里），但名字一概不设（`Name` 仍是 null）**；而 `NameGenerator.GenerateClanName` 内部要**遍历 `Clan.All` 做重名加权**（`Clan.All.Count(t => t.Name.Equals(clanNameElement))`）⇒ **撞上自己这个 null，当场 NRE**；`HeroCreator.CreateSpecialHero` 内部同样要取名字 ⇒ **同源一起打挂**。**链条**：空名家族留在 `Clan.All` ⇒ 百科家族页每次打开都崩 ⇒ 玩家观感"卡死"。（**旗帜那条尚未证伪**：可能是空名家族令家族列表 UI 渲染错位，也可能是"入国时新家族旗按王国配色刷新、与其母族同色"的正常现象——**待修复后复测**。）**修复三处**：**① 建族后立刻落一个非空占位名**（用 `StringId` 本身——唯一、且一眼看得出是内部标识），**之后才去取名**；**② 三处 catch 补记完整 `StackTrace`**（原先只记 `Message`，正是本次多绕一圈的原因）；**③ 新增 `HealBlankClanNames()` 自愈**——`RoundtableBehavior` 在**读档 / 开局首帧**扫 `ClanFoundationRegistry` 记录过的家族，把仍是空名的补上名（**只认我们自己建的**，不碰别人的），**让已经产生的坏档也能救回来**。**取代 ㉔ 成为当前最新 DLL**：**457728** B / `17A5AD18E22A5652258D88DA1A135FE8`（dev / 运行目录逐位一致）。规约固化进 `代码规范.md` **§十七**。**实机复测待跑**。
>
> **㉖ 立族注入顺序订正 · 3 名定制 NPC 一个都造不出来（2026-09-21 11:02，未发版，DLL 变动）**：㉕ 修掉"家族空名"后复测，**取名这次成了**（新家族叫「里芬」）、**封地也划对了**（日志 `OwnerClan=里芬`），但**注入 3 名定制 NPC 仍全部失败**。**新堆栈精确指名**：`NameGenerator.CalculateNameScore(Hero, TextObject) → SelectNameIndex → GenerateHeroFirstName → DefaultHeroCreationModel.GenerateFirstAndFullName → HeroCreator.InitializeHeroFromSettings → HeroCreator.CreateSpecialHero` —— 即**造人时给新英雄取名字**这一步挂了。**反编译 `CalculateNameScore` 全文**后确认：它会读**该英雄所属家族 / 出生据点的既有成员**（`hero.Clan.AliveLords` ／ `hero.BornSettlement.Notables`）来做重名加权，而这些在**家族尚未设据点**时不可用。**而我按 §4.4.2 把注入 ⑨ 排在 `SetInitialHomeSettlement` ⑫ 之前** ⇒ 正好撞上。**修复：把 ⑨ 注入挪到 ⑫ 之后**（据点设好再注入）。**为何此前排在前面**：§4.4.2「顺序订正 ①」的理由是"`SetInitialHomeSettlement` 会遍历 `Heroes` 更新各人 homeSettlement，注入须在其之前才不漏"——**这条理由本身成立，但代价更大**；且**实际无碍**：`Hero.HomeSettlement` 是**惰性求值**（`_homeSettlement == null` 时自行 `UpdateHomeSettlement()`），首次访问即算对，并不依赖那次遍历。**另**：`MigrateHero` 的 catch 也补记堆栈——实机出现过"**动议 2 人、只迁成 1 人**"（玩家观察到"家族内只有一个人"），需要堆栈才能定位是 `CompanionOf` / `Clan` / `SetNewOccupation` / `ActualClan` 哪一步挂的。⚠️ **百科页仍有一处 NRE**（本次报告内部异常：`CampaignSystem.ViewModelCollection.HeroVM.RefreshValues`）——它与"家族内某个英雄的字段为空"有关，**待本轮修复后复测**；若仍在，按其堆栈继续。**取代 ㉕ 成为当前最新 DLL**：**457728** B / `4B20A392BCB8B0920CC77E2A2F46A20E`（dev / 运行目录逐位一致）。**实机复测待跑**（若注入仍失败，新堆栈会进一步指名）。
>
> **㉗ 立族注入失败的真正根因订正 ·「空名英雄」自引用（2026-09-21 12:03，未发版，DLL 变动）**：㉖ 把"注入 3 名定制 NPC 失败"归因于"**家族尚未设据点**"、并把 ⑨ 挪到 ⑫ 之后——**复测后仍全部失败**，㉖ 的归因与改法**双双被推翻**。**本轮把链路反编译走到底**：`HeroCreator.InitializeHeroFromSettings` 的顺序是 **先 `hero.Clan = clan`、后取名**，而 `Hero.Clan` 的 setter 会**立刻** `clan.OnLordAdded(this)` ⇒ **这个还没起过名的新英雄，此刻已经躺在 `clan.AliveLords` 里**；取名链路 `NameGenerator.CalculateNameScore` 会拿候选名跟 `clan.AliveLords` 逐个比对 `name.HasSameValue(item.Name)` ／ `item.FirstName`，而 `TextObject.HasSameValue` 的实现是 **`Value == to.Value`（对实参不做 null 保护）**，该英雄此刻两个名字**都是 null** ⇒ **NRE**。**原版这一行早已写了 `if (item != null)`——防了 `item`、没防 `item.Name`，缺口就在此处**；且这条路径与"据点"无关（`Occupation=Lord` 走 `AliveLords` 分支；`BornSettlement` 只对名人才用），故 ⑨／⑫ 谁先谁后**根本不改变结果**。**它同时解释了两件事**：① **3 名全失败**——不是"第 1 个失败带崩后面"，而是**每一个都栽在同一处**；② **㉖ 遗留的那个百科 NRE**（`HeroVM.RefreshValues`）——它直接写 `NameText = Hero.Name.ToString()`、**不看 null**，而崩在取名里 ⇒ `SetName` 永不执行 ⇒ **生成出来的是"空名英雄"**，百科英雄页一开即崩（与 ㉕ 的家族空名是**同一类病、不同实体**）。**修复两处**：① **根治**——新增 `src/HarmonyPatches/TextObjectNullGuardPatch.cs`：对 `TextObject.HasSameValue` 加 Prefix，**只在实参为 `null` 时接管并返回 `false`**（"没有名字"与任何名字**都不相同**，语义上是正解而非将就；实参非 null 时原样放行原实现 ⇒ **对一切正常逻辑零影响**），一处加固**同时兜住** `GenerateClanName` 里 `t.Name.HasSameValue(...)` 这类同写法炸点，且**不必反射** `NameGenerator` 的私有成员（无"字段改名即静默失效"之脆弱性）；② **止血**——新增 `ClanFoundationEngine.HealBlankHeroNames()`，由 `RoundtableBehavior` 在**读档 / 开局首帧**与 `HealBlankClanNames()` 并列跑，给**空名英雄**补名（判据两条：模板前缀 `clanfound_lord` ／ 家族在 `ClanFoundationRegistry` 里，**只认我们自己造的、不碰别人的**；取名仍失败则退 `StringId` 占位，至少不再崩百科），**专门救 ㉕／㉖ 已产生的坏档**。**⑨ 注入仍留在 ⑫ 之后**（`Hero.HomeSettlement` 惰性求值，该顺序既无必要也无害），但注释已按实证**改写**，**不再把它记作"修复手段"**。**取代 ㉖ 成为当前最新 DLL**：**459264** B / `6D0908FBC1868E80672DF3D6B874D1F4`（dev / 运行目录逐位一致）。**验收**：构建 **0 警告 0 错误**；`PatchAll` 自动发现本程序集全部 `[HarmonyPatch]`（**无需手工登记**，见 `RoundtableSubModule.TryPatchIndividually` 的教训注释）。**实机复测待跑**（看 `[命名加固]` 留痕与 3 名 NPC 是否落位）。
>
> **㉘ P3b 实机第三轮 ·「立族三件套」齐活（2026-09-21 12:41，未发版，DLL 变动）**：㉗ 之后立族流程**能走通、不报错**，玩家复测又报出**四件事**，本轮一并修掉：**① 族长的军队卡在城中心不能移动；② 3 名定制 NPC 用的还是同一套技能模板（与《设计-立族NPC加点表》的三档设计不符）；③ 这些 NPC 没有位置（没有具体所在地址，担心后期无法交互/调用）；④ 这些 NPC 没有战斗装备（AI 家族角色不会自己换装）**。
>
> **① 建队落点（`IndependentizeClanLeader`）**：原先传 `settlement.Position`（**城中心**）＋ `spawnRadius=1f`。反编译链条：`LordPartyComponent.CreateLordParty` → `InitializeMobilePartyAroundPosition(pt, Position, SpawnRadius)` → `Helpers.NavigationHelper.FindReachablePointAroundPosition`，而该方法**会把 `maxDistance` 再压到"到地图边界距离的一半"**，叠加 1f 半径 ⇒ 采样圈近乎为 0：**点一旦落在城内不可通行区 / 水面上，队伍生成即卡死、永远动不了**。**改为**：圆心取 `Settlement.GatePosition`（城门，必在陆地）＋ `NavigationType.Default`（**自动排除海洋面 ⇒ 天然不在水里**）＋ 半径 **4~10 个地图单位**（城附近但已离开城墙碰撞区），并保留 `!IsOnLand` 兜底回退城门。**为何原版自己用这套没问题**：原版建队时传的是**AI 队伍的既有落点**，不是"城内中心"。
>
> **② 三档分人**：原先 `PickTemplateForCulture` **只返回一个主模板** ⇒ 三名 NPC **共用同一 id、技能完全同构**（模板 B/C 早就写好了，**却从未被调用**）。**改为**新增 `PickTemplatesForCulture` 返回 **3 个 id**：① 战将档＝本文化主模板 `clanfound_lord_<cultureId>`；② 游侠档＝`clanfound_lord_spare_ranged`（模板 B 弓手统领）；③ 总管档＝`clanfound_lord_spare_statesman`（模板 C 内政总管）。按 `i % 3` 对位；两套后备模板**不绑文化**，丢了回退主模板（**宁可三个克隆人，也不能少一个人** —— 保底成年 ≥ 3 是硬指标）。
>
> **③ 安置落点**：这些人 `PartyBelongedTo == null`（不属于任何队伍）且 `StayingInSettlement == null` ⇒ **在地图上没有落脚点**，`GetHeroesInSettlement` 这类"按聚落取人"的原生路径全都找不到他们（**家族名单有名字、却点不出人**）。**改为**新增 `SettleNpcInSettlement`，直接把 `hero.StayingInSettlement = settlement` —— 该属性是 **public setter**，赋值即原生状态，与"留在城里的原版家族成员"完全同构，**不动 `PartyBelongedTo`、也不影响 `Rollback`**。
>
> **④ 装备（本轮最花时间的一处）**：先按"模板 `<Equipments>` 里 `npc_companion_equipment_template_<文化>` 应已生效"去反编译，走完全链（`CharacterObject.CreateFrom` → `FillFrom` → `InitializeEquipmentsOnLoad` → `Hero.SetInitialValuesFromCharacter` → `InitializeHeroFromSettings` → `HeroCreationModel.GetBattleEquipment`）后确认：**装备真正的来源只有模板的 `<EquipmentSet id=…>` 硬引用**，而对**后造出来的 Hero**，**唯一赋值通道是 `Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment`**（`Hero.BattleEquipment` / `CivilianEquipment` 都是**只读**属性，不能整体赋值；该方法内部 14 槽逐槽 `Clone()`）。
> ⇒ **改为**：新增 `AssignNpcEquipment`，**在运行时按 id 直取 `MBEquipmentRoster`**（诺德用自带的 `clanfound_nord_equipment`，六国用原版 `npc_companion_equipment_template_<cultureId>`，都取不到退 `…_empire`），再**按档位挑套装**：**战将**取"护甲槽位最齐"的、**游侠**取"带远程武器（弓/弩/投掷/投石/火器）"的、**总管**取"非空槽位最少"的轻装；平民装整套随机。**运行时直取**顺带把"引用悬空"这件事从**加载期**挪到了**运行期**（见下条），**与加载顺序解耦**。**档位用同一个 `NpcRole` 枚举同时管技能模板与装备取向**，杜绝"弓手统领披重甲"这类自相矛盾。
>
> **⑤ 顺手修掉一个静默 bug（`SubModule.xml`）**：`clanfound_npc_templates.xml` 里诺德模板写的是 `<EquipmentSet id="clanfound_nord_equipment" />`（**按 id 硬引用**），但同一批 `<Xmls>` 里 `NPCCharacters` **排在 `EquipmentRosters` 之前** ⇒ 解析诺德模板时该装备集**尚未注册** ⇒ `GetObject` 回 `null` ⇒ `AddEquipmentRoster(null, type)` 内部空引用 ⇒ 被 `MBObjectManager.LoadXML` 的裸 `catch { }` **静默吞掉**（连带丢掉该节点之后的全部内容）。**已把 `EquipmentRosters` 挪到 `NPCCharacters` 之前** —— **同一批 `<Xmls>` 是按声明顺序加载的，顺序即依赖**（规约写进 `代码规范.md` §十四 **G**）。
>
> **取代 ㉗ 成为当前最新 DLL**：**466944** B / `613B2ECB82C651EBBC3BB9A5B2CCE783449C2163C046BDDD734647543F48B4FD`。**验收**：构建 **0 警告 0 错误**。
> **部署（已完成 · 2026-09-21 12:43）**：首次复制时**游戏正在运行**、DLL 被占用未落盘；**退游戏后重跑已成功**：`CalradiaRoundtable.dll` ＋ `.pdb` ＋ `SubModule.xml` 三者 SHA256 与源码**逐一对齐**（DLL `613B2ECB…F0EC`、`SubModule.xml` `9E5A421E…55CC`），部署目录 `SubModule.xml` 行序已确认 **`EquipmentRosters`(78) 先于 `NPCCharacters`(85)**，`_audit_deploy.ps1 -Repo … -Dest …` 跑出 **`[2] CONTENT DIFFERS = none`**（`[1] MISSING` 仅 Harmony/MonoMod 运行时依赖、`[3] EXTRA` 仅 `.bak`/`.log`，均属正常）。
> ⚠️ **踩坑提示**：`Copy-Item` 到**运行中的游戏模块目录**会因文件占用**静默失败**（`-ErrorAction Stop` 才报出来）⇒ **部署前先退游戏**；`.pdb` 也在审计范围内，**要和 DLL 一起复制**，否则 `[2]` 会挂一条 DIFF。
> **实机复测待跑**（只看新关键字 `[立族·独立]` / `[立族·成立]`，旧日志不算）。
>
> **㉙ 定制 NPC 装备改「复刻本文化顶级兵」＋ 名字跟着文化走（2026-09-21 13:00，未发版，DLL 变动）**：㉘ 交付后用户实机复测，报**两个问题**：**① 装备仍不对**——三名 NPC 里**只有一个**拿到了装备、且"战将只挂一把小剑 / 总管近乎裸奔"，用户给出明确口径：**「直接从当前文化的顶级兵种身上复刻一套」**；**② 新问题·名字与文化不符**——NPC 的名字**和文化对不上**。同批明确**三档装备取向**：「战将 / 统帅 / 总管」分别对应「**步兵·骑兵** / **骑兵·弓骑兵** / **弓骑兵·弓箭手**」。
>
> **② 名字根因（`ilspycmd` 反编译实证）**：`HeroCreator.CreateSpecialHero` **在它自己内部就把名字定死了**——装配顺序是 `hero.Culture = initializationArgs.Culture ?? HeroCreationModel.GetCulture(…)` → **紧接着** `NameGenerator.GenerateHeroNameAndHeroFullName(hero, …)`，而 `GenerateHeroFirstName` 取的是 **`hero.Culture` 对应的名字表**（`GetNameListForCulture(hero.Culture, hero.IsFemale)`）。**主模板 A**（`clanfound_lord_<文化>`）绑了正确文化，但 **㉘ ③ 新启用的后备模板 B/C 不绑文化**（写死 `Culture.empire`）⇒ **游侠 / 总管两名一出生拿的就是帝国名**，而我们随后才 `hero.Culture = 母家文化` 覆盖 ⇒ **名字是帝国的、文化是诺德的**。**修法**：新增 `RenameHeroByCulture(hero, culture)`，**在 `hero.Culture` 覆盖之后**再取一次名（`hero.SetName(fullName, firstName)`）。**为何不需反射**：`NameGenerator.Current` 是 **`public static`**（`public static NameGenerator Current => Campaign.Current.NameGenerator;`）、`GenerateHeroNameAndHeroFullName` 亦为 **public**（与本文件"族名"路径不同——`Campaign.NameGenerator` 那个属性才是 `internal`）。**前置核实（防"改名静默退化成帝国名"）**：`GetNameListForCulture` **空表即回落帝国名**，故先确证**诺德（Nord）确有名字表**——`SandBoxCore\spcultures.xml` 里 nord 只有 1 个占位名（真实名单由 **`NavalDLC\ModuleData\XSLT\NavalDLC_SandBoxCore_SPCultures.xslt` 在加载期用 `<xsl:element name="name">` 追加**，`male_names` **43 条**、`female_names` 30+ 条）⇒ **取得到诺德名，不回落**；核心口 `${=xxxx}Name` 的乱码前缀是**官方字符串混淆**，运行时由游戏解出。**顺序约束**：必须排在 `SettleNpcInSettlement` 之后（`GenerateHeroFullName` 会读 `hero.Clan` / `HomeSettlement`）；失败**不阻断**（只记全堆栈，名字错配比"少一个人"轻）。
>
> **① 装备根因（三处，本轮一并修）**：
> **(a) 换掉 ㉘ 的"伙伴装备集"取数**——那套取自 `npc_companion_equipment_template_<文化>`，顾名思义面向**随从 / 伙伴**，内容是**轻装 ＋ 单件武器**，故三档战装 **6 / 9 / 3 槽**参差。**改为复刻本文化顶级兵种**：新增**单一数据源表** `RoleTroopClassPreference`（`Vanguard→{Infantry, Cavalry}`、`Ranger→{Cavalry, HorseArcher}`、`Steward→{HorseArcher, Ranged}`，**改这一张表就改掉三档取向**）＋ `PickTopTroopForRole`（按类别逐类取**等级最高**者；类别全落空则退"本文化等级最高可用兵"）＋ `CollectCultureSoldiers`（四条判据筛真兵种：`!IsHero` ＋ `Culture == culture`（引用比对）＋ `Occupation == Soldier` ＋ `!IsTemplate` ＋ **确有非空战斗装备**）＋ `PickBattleEquipmentFromTroop`（取**槽位最满的一套**，并列再随机——不直接随机会抽到缺甲缺盔的变体）与 `PickCivilianEquipmentFromTroop`。**赋值通道不变**（仍唯一走 `Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment`），`AssignNpcEquipmentFromCompanionRoster` **保留为回落层**（三层回落：兵种复刻 → 伙伴装备集 → 模板自带，**绝不让人裸奔**）。
> **(b) 揪出一个更深的真凶（本轮新发现，直接解释"只有一个有装备"）**：反编译 `Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment` 全文后确认，它是**按传入套装的 `Equipment.IsCivilian` 分流写入**的——`IsStealth ? StealthEquipment : (!IsCivilian ? BattleEquipment : CivilianEquipment)`。而旧代码"先写战斗套、再写平民套"两次调用，**若平民套那条回落到了兵种的默认套 `troop.Equipment`（兵种默认套是战斗套、`IsCivilian == false`）**，第二次赋值就会**再写一遍战斗槽、把刚配好的战斗装备整个覆盖**（且覆盖成"非最满"的那套）⇒ 表现正是"战将只挂一把剑 / 总管近乎裸奔"。**修复三处**：`PickCivilianEquipmentFromTroop` 的默认套回落**加 `IsCivilian` 守卫**（非平民套宁可返回 null，留用模板自带）；**两条配装路径的赋值点各加类型守卫**（战斗套必须 `!IsCivilian`、平民套必须 `IsCivilian`）；方法头注释按实证改写（原注释"14 槽逐槽 Clone"未道出"按类型分流"这一关键契约）。
> **(c) 三档撞款**：诺德（War Sails DLC）兵种树**只有 Infantry 与 Ranged**（顶级 `nord_huscarl` 31 / `nord_skathi` 26，**无任何骑兵与弓骑**）⇒ "战将"与"统帅"的候选类别**都会落到 Infantry**，不加约束两人会**穿得一模一样**。**修复**：加 `usedTroopIds` 台账（一次立族生命周期内），同级里顺位取**下一个**兵种 ⇒ 三人各不相同；**宁重复、不留空**。
>
> **取代 ㉘ 成为当前最新 DLL**：**498176** B / `EF99E92E0A060491BA220A1AFC9CC48014AFB18BE78D9A424121388FCF096138`（dev / 运行目录**逐位一致**，`.pdb` 已随同复制）。**验收**：构建 **0 警告 0 错误**。**实机复测待跑**（看 `[立族·成立] … 取名｜文化 <id>｜模板原名「…」→ 现名「…」` 与 `配装｜档位 …｜复刻本文化顶级兵 …` 两行；三名 NPC 的 `战装 N/12 槽` 应齐整、且**三人兵种 id 互不相同**）。
>
> **㉚ 立族三名 NPC 的「脸」「技能档」「家族旗」（2026-09-21 13:33，未发版，DLL 变动）**：㉙ 之后用户又提三条，本轮一并落地 —— **① 三名定制 NPC 各个文化共用同一张脸**；**② 模板 B（游侠 / 弓手统领）战斗技能过高、内政过低**；**③ 每次立族，新家族的旗帜图案都一样**。
>
> **① 外貌绑母家文化（`ClanFoundationEngine.ApplyCultureAppearance`）**。**根因（反编译实证）**：`HeroCreator.InitializeHeroFromSettings` → `DefaultHeroCreationModel.GetStaticBodyProperties`，对「无父母」英雄走 `FaceGen.GetRandomBodyProperties(race, isFemale, min, max, 0, seed, hairTags, beardTags, tattooTags, variation)` ⇒ **脸是在模板的 `min ↔ max` 之间插值出来的**；而本 MOD 的模板 `<face>` **只写了一个 key**（`min == max`）⇒ 插值区间退化成一个点 ⇒ **换文化不换脸**（再叠加后备模板 B/C 把毛发标签写死成 `khuzait` / `empire`，观感就是"七个人一张脸"）。**修法**（照抄原版 `HeroCreator.CreateRelativeNotableHero` 的"**两个不同的人各出一端**"口径）：① 上下界**各随机取一名同文化、同性别的原版模板**，让插值区间天然落在"这个文化的人"的长相里；② **毛发标签直接用 `culture.StringId`** —— 这正是原版 `DefaultBodyPropertiesModel.GetHairIndicesForCulture` 内部做的事（`FaceGen.GetHairIndicesByTag(race, gender, age, culture.StringId)`，两者等价）⇒ 诺德拿到 **War Sails DLC `skins.xml` 里的 `nord`** 维京发型与络腮胡，帝国拿帝国的；③ 结果只写 **`hero.StaticBodyProperties`**（＋ `Weight` / `Build`），**绝不碰 `hero.CharacterObject.BodyPropertyRange`** —— 那是**模板级共享对象**（`CharacterObject.FillFrom` 只复制引用），一改会污染该模板造出的**所有**人并**跨存档残留**。
> **参照池取自 `CultureObject` 上由 `spcultures.xml` 显式列出的三张表**（`LordTemplates` / `RebelliousHeroTemplates` / `NotableTemplates`），**而不是"扫全表再按 culture 过滤"** —— 后者会把**本 MOD 自己的模板**也算进去（它们的脸 key 全一样），等于**拿自己的脸当参照**，正是要修的病。**占位对象防护**：`spcultures.xml` 引用的对象若没加载成功（典型是 DLC 文化被引用而对象缺失），`MBObjectManager` 会建一个**脸全零的空壳**，拿它当插值端会造出畸形脸 ⇒ 参照模板**要求脸 key 非全零**，取不到就记一条如实日志、沿用占位观感（**失败不阻断**：外貌只是观感，比"少一个人"轻得多）。**模板 XML 的 key / tags 一并降级为"占位初值"**，头部注释已改写并明令「**不要**再往各模板手抄文化脸 key」（否则变成**第二个数据源**，与代码那份打架）。**一处如实留档**：验收日志**不打印"实际选中的毛发索引"** —— 实测（反射）`BodyProperties` 把索引打包进 `KeyPart1~8`，**公开面上没有 getter**，能拿到的是"该标签下允许的候选池"，故日志只打 `毛发标签 <id>（发型候选 N / 胡须候选 M）`，**不编数字**（红线 4）。
>
> **② 模板 B 重平衡（Σ 仍 1920）**。口径「**战斗过高、内政过低**」⇒ 降战斗侧、升内政与统御。**降**：弩 210→180、投掷 210→150、骑术 210→140、跑动 210→110、单手 100→70、双手 100→40、长柄 100→10、流氓 100→40；**升**：管理 40→150、医疗 40→120、工程 40→90、统御 70→150、魅力 10→90、交易 10→60、侦察 100→130、锻造 60→80（弓 210 保留 —— 那是本行身份）。**总威力一点没变**，只挪分配。⚠️ **顺带修掉一处"自己造的档"**：先写的一组新数值**无法**由「属性 25 / 专精 45」经 §1 公式逐项反推 —— 同一属性组内 `(属性−1)×10` 的**模 30 余数必须一致**，而 `工程 80`（余 20）与同组的 `管理 130` / `医疗 100`（余 10）**冲突** ⇒ 会出现"面板解释不了技能值"的档。**已重排为一组可精确反推的数值**：控制 7 / 耐力 6 / 社交 4 / 智力 4 / 活力 2 / 狡诈 2（**属性 25，含基础 12**），专精 **45 一点不多一点不少**，18 项技能**逐项等于公式算出的上限**。**规约**：**改技能值必须回代 §1 公式复核一次**（见 `docs/设计-立族NPC加点表.md` §3，本轮已按新表重写 3.1 属性 / 3.2 专精 / 3.3 技能值 / 3.4 验算，并保留"与旧值对比"表）。
>
> **③ 家族旗按文化随机（`CreateCultureBanner`）**。**旧写法**：`Banner.CreateRandomClanBanner(DeterministicSeed(newClanId))` —— 种子**由家族 id 确定** ⇒ 每次立族（同名家族 id 相同）**旗帜必然一模一样**。**改为**：从 **`CultureObject.PossibleClanBannerIconsIDs`** 里随机取**未被占用**的图标（**去重**），**本文化池用尽** ⇒ 退**中立文化池**并记一条日志，**两者都占满** ⇒ **放弃去重**（观感 > 唯一性）再记一条 —— **每个分支都留痕，不静默**。⚠️ **关键陷阱（本轮实证）**：**`Clan.Banner` 的 getter 在"本家族 == 王国统治家族"时返回的是王国旗** ⇒ 去重与判定**一律读 `Clan.ClanOriginalBanner`**，否则会把王国旗的图标误当成"某家族已占用"。**另需知**：`Clan.UpdateBannerColorsAccordingToKingdom()` 会把家族旗的**颜色**刷成王国配色 ⇒ **同国各家族长期只能靠"图标"区分** —— 这正是本批把力气花在**图标去重**上的原因（顺手删掉了已无用的 `DeterministicSeed`）。
>
> **验收**：构建 **0 警告 0 错误**；**XML 自检** —— **10 条模板、无重 id、逐条 Σ 技能值 = 1920**，且 `Xmls/XmlNode == 2` / `Xmls/XmlName == 0`（注册结构非扁平）；`_audit_deploy.ps1 -Repo … -Dest …` ⇒ **`[2] CONTENT DIFFERS = none`**。`[1] MISSING` 仅 Harmony / MonoMod / Mono.Cecil 这 **10 个 NuGet 编译期依赖**、`[3] EXTRA` 仅 `.bak` / `.log`，**均属正常**（已核实游戏本体 `bin` 与 `Modules\` 下**都没有** `0Harmony.dll` —— 它由 **`Bannerlord.Harmony` 模块**提供，本 MOD 的 `SubModule.xml` 已声明该依赖，**无需自带**）。
> **取代 ㉙ 成为当前最新 DLL**：**475648** B / `14FE763C0B7F00D7DC8FAF6B2828B765F79FB104D99A46B9C1DD90AFDEECF848`（dev / 运行目录**逐位一致**，`.pdb` 随同复制并比对）。
> ⚠️ **须知（防下一次白查）**：本条**把部署产物从 Debug 换回 Release** —— `代码规范.md` §十五 H 的收工自检要求 `dotnet build -c Release`，而本工程 `OutputPath` **不区分配置**（固定 `bin\Win64_Shipping_Client\`，谁后编译谁落盘）。因此体积 **498176（㉙ 的 Debug）→ 475648（本条的 Release）是配置差异、不是代码丢失**，勿据此怀疑改动未编进去。
> **实机复测待跑**：只看新关键字 —— 三名 NPC 各一条 `[立族·成立] … 外貌已绑文化 <id>｜脸型区间参照 <模板> ↔ <模板>｜毛发标签 <id>（发型候选 N / 胡须候选 M）`；**换文化即换脸**、**同一次立族三人脸各不相同**；新家族旗帜图标**与国内既有家族不重**。
>
> **㉛ 家族旗「图标上下颠倒」根因订正 ＋ 总管补基础战斗技能（2026-09-21 13:55，未发版，DLL 变动）**：㉚ 交付后用户复测报两件事，本轮一并落地。
>
> **① 家族旗图案上下颠倒 —— 不是定位问题，是"建旗抛异常后退回随机旗"。**（用户原话："你看一下是不是定位没定位好"）**先证伪定位**：`CreateOneColoredBannerWithOneIcon` 产出的旗是 `rotationValue = 0` / `mirror = false`、图标 `size 512` **居中于 (764, 764)**，与 6 国（`spcultures.xml` 的 `faction_banner_key`）＋ 诺德（`NavalDLC/kingdoms.xml`）的家族旗**逐字段同构** ⇒ **几何上不可能颠倒**。**再由日志锁定真凶**（`council_debug.log` 13:41:04）：`[立族·成立] 造家族旗失败，退回原版随机旗：ArgumentOutOfRangeException: Index was out of range.` —— **建旗整段失败**、退回 `Banner.CreateRandomClanBanner`，而那套走 `CentralPositionedOneIcon`：**随机镜像 ＋ 随机旋转**（`rotationValue ∈ {0, 0.25, 0.5, 0.75}`，**0.5 即 180°**）⇒ 这才是"颠倒"的来源。**抛点（反编译 `Banner.cs:218` 实证）**：去重用的 `CollectUsedBannerIconIds()` 对每个家族取 `ClanOriginalBanner.GetIconMeshId()`，而该方法内部是 **`_bannerDataList[1].MeshId`，没有越界保护**；原版确实存在"**只有底纹、没有图标**"的旗（部分派系 `banner_key` 只写第一段、只有 1 个 `BannerData`）⇒ **一碰即抛**。
> **修法两处**：**① 根因** —— `CollectUsedBannerIconIds` 改为**先量长度（`GetBannerDataListCount() > 1`）再取 id**；**② 收口** —— `CreateCultureBanner` 把"选图标"**单独包 try/catch**，且**取不到文化图标时不再退回随机旗**，改用**原版自己的哨兵 `iconMeshId = -1`**（`CreateOneColoredBannerWithOneIcon` 内部会对它自取随机图标，反编译 `Banner.cs:336` 实证）⇒ **图标可能随机，方向永远端正**。**教训固化**：**兜底路径的产物必须与主路径同构** —— 两条路若在一项**可观测不变量（朝向）**上不同，一次无害的子步骤失败就会被放大成"东西看起来是坏的"；**子步骤失败与整体失败后果不对等时，子步骤必须自己兜住、不许外溢**（与 ㉗ / §十七"补记完整堆栈"同族：**失败的粒度要对得上**）。
>
> **② 模板 C（内政总管）补"最基础的战斗能力"。**（用户原话："总管的技能完全没有战斗能力也不行……我建议直接加上单手75，长杆75，骑术80，跑动80，弓/弩100的额外技能等级，要不然战斗力实在太差，而且也看不出来装备是否正确"）按用户指定值**在原有 1920 预算之外另加 450**：单手 10→**75**、长杆 10→**75**、骑术 10→**80**、跑动 10→**80**、弓 10→**100**、弩 10→**100**；**其余一分未动**（双手 / 投掷 / 锻造仍 10，文治六项仍 210，管理 / 医疗 / 工程仍 190）⇒ **Σ 1920 → 2370**（原版领主模板区间 1370~2385，**仍在区间内**）。**为何不违反"学习上限"口径**：属性 / 专精由 `HeroDeveloper` 按 Σ 技能值**反推自动发放**（等级随之上浮，**无硬上限**），且 **NPC 不训练、"超出学习上限"本就不影响最终技能值**（原版 25 个领主模板亦有 17~18 项超限，见《设计-立族NPC加点表》§1 末段）⇒ 本模板改为**技能值优先**；**用户指定的 75 / 80 / 100 三种数值在数学上无法**由「属性 × 专精」经 §1 公式（`(属性−1)×10 + 专精×30`，模 30 余数固定）精确凑出（如 75 需 `专精×30 = 65`，**无整数解**）。`docs/设计-立族NPC加点表.md` **§0 / §4 / §5 已按新口径重写**（保留"调整前"列）。
>
> **验收**：构建 **0 警告 0 错误**（`dotnet build -c Release`）；`_audit_deploy.ps1 -Repo … -Dest …` ⇒ **`[2] CONTENT DIFFERS = none`**。**取代 ㉚ 成为当前最新 DLL**：**475648** B / `2CD1478DA358CEECA7D9FB8D525EF82A314CCE0CB378A2400A94D35F481817D5`（dev / 运行目录**逐位一致**，`.pdb` 随同复制并比对）。**发布包 `release\CalradiaRoundtable\` 已同步追平本条**（`bin` 的 DLL ＋ PDB ＋ `ModuleData\clanfound_npc_templates.xml`）——**dev / release / 游戏目录 三方 SHA256 逐位一致**（DLL `2CD1478D…`、XML `64E7F683…`、PDB `24BB6A5E…`）；本批**未动** `SubModule.xml` / `GUI/**` / `README.txt`，故三者未变。⚠️ 收工前**逐批复查发布包**是 ㉚ 补掉"**半新半旧发布包**"隐患后定下的纪律，**本批继续执行**（用户过来说"继续未完成的任务"时，发布包正是漏做的最后一步）。
> ⚠️ **须知（防下一次白查）**：本条 DLL **尺寸与 ㉚ 完全相同（均为 475648 B）但 SHA256 不同**（㉚ `14FE763C…` → 本条 `2CD1478D…`）—— 同一 Release 配置下改动仅几十行，**尺寸撞车是正常的，勿据此怀疑"没编进去"**（对照 ㉚ 那条"Debug→Release 体积差异"的须知；判"是否编进去"一律**看哈希、看体积**）。
> **实机复测待跑**：① 新家族旗**图标方向端正**（不再出现 180° 颠倒）；② 总管**技能面板**可见 单手 75 / 长杆 75 / 骑术 80 / 跑动 80 / 弓 100 / 弩 100；③ 日志**理想情况是**既不出现 `[立族·成立] 选家族旗图标失败`、也不出现 `[立族·成立] 造家族旗失败`（若仍有，新日志会指名是哪一步）。
>
> **㉜ 模板 A「均衡领主」重平衡 ＋ 家族详情页头像空白根因订正与老档自愈（2026-09-21 14:35，未发版，DLL 变动）**：本轮两件事。
>
> **① 模板 A（`clanfound_lord_*`，7 国主模板 ＋ 通用兜底 = 8 套）重平衡。** 口径「**战斗技能太高、内政技能太低**」（与 ㉚② 模板 B 同向）。**降战斗侧**：单手 / 双手 / 长柄 / 骑术 / 跑动 210→**100**、投掷 160→**10**、锻造 60→**10**、流氓习气 100→**10**、交易 70→**10**；**升内政与统御侧**：管理 / 医疗 / 工程 40→**240**、战术 / 侦察 100→**160**、统御 / 魅力 70→**160**；弓 / 弩 **10 不变**。**Σ 1920 → 1920（总威力一点没变，只挪分配）**，仍在原版领主模板区间 1370~2385 内。**定位改写**：由「步兵 / 骑兵 爽模板」改为「**均衡领主**」（能带兵、也能治国；管理 / 医疗 / 工程 **240** 为本体，**高于模板 C 的 190**）。⚠️ **口径变更（须知）**：重排后这 8 套模板**不再逐项等于 §1 的学习上限** —— 新技能值**数学上凑不出**：同一属性组内 `(属性−1)×10` 对 30 取模的余数固定（战技 / 社交 / 筑基组需余 10、内政组需余 0），而 **240 要求智力属性 ≥ 10** ⇒ 叠加其余各组下限后**属性合计只能到 23、专精需 47**，凑不出 25 / 45 ⇒ 模板 A 与模板 C **同归「技能值优先」**：属性 / 专精交由 `HeroDeveloper.InitializeHeroDeveloper()` 按 Σ **反推自动发放**。`docs/设计-立族NPC加点表.md` **§0 清单 / §1 口径 / §2 全节 / §4 口径注**、以及 `clanfound_npc_templates.xml` **头部注释**均已同步改写（两者原先**已过时**：XML 注释还写着"三套 Σ 均 1920、属性 25 / 专精 45 刚好用尽"，而模板 C 自 ㉛ 起已是 2370 —— 本轮一并订正）。
>
> **② 家族详情页「只有名字、没有头像」—— 是信息闸门，不是造人缺数据。** 现象：新家族详情页里三名定制 NPC **只有名字、头像空白**，但**百科条目正常**。**反编译实证链**：家族页头像走 `CampaignUIHelper.GetCharacterCode(hero)`，它**先问** `IsHeroInformationHidden(hero)`；为真即返回 `CharacterCode.CreateEmpty()`（界面提示语 "You haven't met this hero yet."）。而 `IsHeroInformationHidden = !InformationRestrictionModel.DoesPlayerKnowDetailsOf(hero)`，`DefaultInformationRestrictionModel` 的判据核心是 **`hero.IsKnownToPlayer`** —— 我们造的三人正好**命中"未知悉"分支**。**为何百科却正常**：百科列表闸门 `IsValidEncyclopediaItem` **只看 `IsTemplate` / `IsReady` / 隐藏位，不看信息限制** ⇒ 两处表现不一致，是**同一字段**的两种后果。**修法**：在 `ClanFoundationEngine.InjectCustomNpcs` 的 `RenameHeroByCulture(hero)` **之后**加 `MarkKnownToPlayer(hero)`（=`hero.IsKnownToPlayer = true`；该字段是 **public setter**、会触发 `OnPlayerLearnsAboutHero`，对照 `HasMet` 只有 private setter ⇒ 选前者）。⚠️ **必须排在取名之后** —— 该 setter 会生成一条**带名字的快讯**，先设会造出无名快讯。**老档自愈**：新增 `ClanFoundationEngine.HealInjectedNpcKnowledge()` —— 遍历 `Hero.AllAliveHeroes`，**只对 `IsOurInjectedNpc(hero)` 且未知悉者**补 `IsKnownToPlayer = true`（带 `[立族·自愈]` 日志），并在 `RoundtableBehavior` **读档首帧**与 `HealBlankClanNames()` / `HealBlankHeroNames()` **同处**调用 ⇒ **老档读到即修，无需新开档**。
>
> **验收**：构建 **0 警告 0 错误**（`dotnet build -c Release`）；**XML 离线自检** —— **10 套模板、id 无重复、逐条 `Σ` 技能值 = 模板 A 8 套与模板 B 各 **1920**、模板 C **2370**（十套合计 19650）**，且 `SubModule.xml` 的 `Xmls/XmlNode = 2` / `XmlName = 0`（注册结构非扁平）、`NavalDLC` 依赖 `optional="true"` 均已复核；`_audit_deploy.ps1 -Repo … -Dest …` ⇒ **`[2] CONTENT DIFFERS = none`**。**取代 ㉛ 成为当前最新 DLL**：**476672** B / `BDBBE5BB4637F0FB8CED09D4E5322272C43E88F836D381AE78324334A8D8B608`；`ModuleData\clanfound_npc_templates.xml`：**27049** B / `5E7A720D584268E94702E02F177A633901D349E71E2848BDCDF418CE1B79313C`；`CalradiaRoundtable.pdb`：**120680** B / `E77F04F2115AAAC6BD5C4159C8C0CAFD21BA5C9697CCD82D19A856ADE27141A8` —— **dev / release / 游戏目录三方逐位一致**。**发布包 `release\CalradiaRoundtable\` 已同步追平本条**（DLL ＋ PDB ＋ XML，三方 SHA256 逐位一致）。本批**未动** `SubModule.xml` / `GUI/**` / `README.txt`，故三者未变。
> ⚠️ **须知（防下一次白查）**：本条 DLL 尺寸 **475648（㉛）→ 476672（本条，+1024 B）**，是 `MarkKnownToPlayer` ＋ `HealInjectedNpcKnowledge` 两段新代码所致；XML 尺寸 **26687 → 27049（+362 B）** 是**模板 A 技能值改写 ＋ 头部注释改写**（同一文件两处改动）共同所致。判"是否编进去"一律**看哈希、看体积**。
> **实机复测待跑**：① 家族详情页三名定制 NPC **头像正常显示**（**老档直接读档即可，无需新开档**；日志出现 `[立族·自愈] 本轮共让玩家知悉 N 名定制 NPC` 即已生效）；② 模板 A 的 NPC 技能面板可见 **管理 / 医疗 / 工程 240**、战术 / 侦察 / 统御 / 魅力 **160**、战技五项 **100**；③ 新立族日志出现 `…｜玩家已知悉 True`。
>
> **㉝ 王国页家族「成员」只算族长 —— 注入的定制 NPC 停在 `NotSpawned`（2026-09-21 15:05，未发版，DLL 变动）**：用户实机截图：**王国 → 家族** 页里「克纳尔林」**成员 = 1**（只剩族长），而 ㉜ 的立族日志明明写着 `成年 4 人`（1 随迁 ＋ 3 注入）。
>
> **根因（反编译实证链，三步不缺）**：⓵ 家族页成员名单的取数在 `KingdomClanItemVM.Refresh` —— `Clan.Heroes.Where(h => !h.IsDisabled && !h.IsNotSpawned && h.IsAlive && !h.IsChild)` ⇒ `NumOfMembers`（`TaleWorlds.CampaignSystem.ViewModelCollection.dll` 实读），**闸门在 `IsNotSpawned`**；⓶ `Hero` 的**构造函数**给的初始态就是 `_heroState = (deathDay != Never ? Dead : NotSpawned)`（`Hero.cs:1561`）；⓷ `HeroCreator.CreateSpecialHero` → `InitializeHeroFromSettings` **全程没有任何 `ChangeState`**（`HeroCreator.cs` 实读）⇒ **我们注入的 3 人从来没被"放进世界"**，态一直是 `NotSpawned`。**为何日志与界面不矛盾**：`CountAdults` 数的是 `clan.Heroes`（**不过滤** spawn 态）⇒ 4；且 `Hero.Clan` 的 setter 是**无条件** `clan.OnLordAdded(this)`（`Hero.cs:501` 一带）⇒ 家族缓存里确实有 4 人 —— **人被塞进了家族，但 UI 不认**（与 ㉜② 同族：那条闸门是 `IsKnownToPlayer`，本条是 `IsNotSpawned`，**都在同一个 `Clan.Heroes` 集合上多挂一道闸门**）。
>
> **修法两处**：**① 新立族** —— `InjectCustomNpcs` 里 `CreateSpecialHero` 之后立刻 `if (hero.IsNotSpawned) hero.ChangeState(Hero.CharacterStates.Active);`（排在取名 / 已知悉 / 装备**之前**：后续步骤都希望他已是"活人"；`ChangeState` 同时把他登记进 `CampaignObjectManager.AliveHeroes` —— 反编译 `CampaignObjectManager.OnHeroAdded` 实证：**非 Dead / Disabled 的 Hero（含 `NotSpawned`）本就在 `AliveHeroes` 里**，故自愈循环能安全地扫到他）。**② 老档自愈** —— `HealInjectedNpcKnowledge()` 由"只补已知悉"扩为 **"先补激活、再补已知悉"**（两者都幂等），`RoundtableBehavior` 读档首帧照旧调用 ⇒ **已有的档读一次就修好，不必重新立族**。注入日志同时加印 `｜状态 {hero.HeroState}｜`。
>
> **教训固化**（与 §十七"子步骤失败要自己兜住"同族）：**造人 ≠ 入世** —— `HeroCreator` 只负责"造出对象"，**"让他进入世界"要靠调用方自己 `ChangeState(Active)`**；凡"新造的 Hero 在某个界面不出现 / 不计数"，**先查 `IsNotSpawned` / `IsDisabled` / `IsKnownToPlayer` 三道闸门，再回头怀疑数据对不对**。
>
> **验收**：构建 **0 警告 0 错误**；DLL **477184** B（㉜ 476672 → **+512 B**）/ `6D8A6484171504DEC4EDCC267787EEF7CB732F1959E7017ED8F7A54EC2D9A138`；`CalradiaRoundtable.pdb` **120736** B / `2E74A627D0385A80C60E0013A532820376FF8E50468B8C0BDB804CE4438A9741` —— **dev / release / 游戏目录 三方逐位一致**（游戏退出后已补走部署，`Copy-Item` ＋ SHA256 逐位复核 `MATCH=True`；部署前后游戏目录 DLL 由 ㉜ 的 `476672 / BDBBE5BB…` 更新为 `477184 / 6D8A6484…`）；本批**未动** `ModuleData` / `SubModule.xml` / `GUI/**` / `README.txt`，故只补 DLL ＋ PDB 两项。**发布包 `release\CalradiaRoundtable\` 已同步追平本条**。
> **实机复测待跑**：① 王国 → 家族页「克纳尔林」**成员数 = 4**（族长 ＋ 3 名定制 NPC）；② 日志出现 `[立族·自愈] 本轮共激活 N 名、让玩家知悉 M 名定制 NPC`（老档读档即修）；③ 新立族日志出现 `…｜状态 Active｜玩家已知悉 True`。
>
> **㉞ 「统帅挂着 200+ 弓术却抱斧头」＋「三人性格一模一样」（2026-09-21，未发版，DLL 变动）**：第二轮实机复测报出的两条。
>
> **① 技能取向与装备取向脱钩 —— 用户原话「关联是不是没做好？」** 现象：新生成的三人里，有两个能认出来（统帅 / 内政），第三人却"**给了 200+ 弓技能、没给弓、用的是步兵装备**"。**日志定案**（15:05 那次立族 · 诺德）：
> `NPC[1]｜Vanguard｜clanfound_lord_nord（近战 100／弓 10）｜nord_huscarl(Infantry 31)｜主手 皇家侍卫矛`、
> `NPC[2]｜Ranger｜clanfound_lord_spare_ranged（弓 210）｜nord_berserkr(Infantry 26)｜主手 狂熊斧`、
> `NPC[3]｜Steward｜clanfound_lord_spare_statesman｜nord_skathi(Ranged 26)｜主手 林地紫杉弓`
> ⇒ **弓 210 的那位拿到步兵斧头，装备里一根弓都没有**。**根因**：`RoleTroopClassPreference` 按用户口述排的是「统帅 → 骑兵 / 弓骑兵」，而**诺德兵种树只有 Infantry 与 Ranged**（无骑兵、无弓骑）⇒ 该档整档掉进 `PickTopTroopForRole` 末段的"本文化等级最高的可用兵"兜底，取到了 `nord_berserkr`。
> ⚠️ **定性（须记）**：**这不是"没做审查"，是审查口径本身有洞** —— ㉘ 那轮我只验了"**有没有装备**"（战装 8~9 槽 ⇒ 判定"不是裸奔"、通过），**没验"装备与技能取向对不对口"** ⇒ 缺陷正当从这条缝里漏过去。**"有装备"与"装备对"是两条判据，不能互相顶替。**
> **修法三条**：⓵ **候选类别按技能取向补齐** —— `Ranger` 补 **`Ranged`**（他本就该拿弓）、`Steward` 补 **`Infantry`**（诺德只有 1 个 `Ranged` 兵种，三人都挤远程类就只能撞同一套装备）；**顺序仍是"用户口述偏好在前、技能同族兜底在后"**。⓶ **去重从"类内退让"改为"跨类优先"** —— 先在**所有**候选类别里找没被别的档位用过的，实在没有才允许重复（原实现在单类里就地重复 ⇒ 诺德"统帅"与"总管"必穿同一套）。⓷ **兜底那一步打告警** —— 一旦走到"本文化最高级兵"，日志立刻写明"该档技能取向可能与装备不符，请对照《设计-立族NPC加点表》核对"，把这条缝**留痕**而非留白。
>
> **② 三名定制 NPC 性格完全相同 —— 用户裁定「以后固定成三正面两负面，正面负面随机」**。`ApplyFounderTraits` 旧写法是**硬编码五个固定值**（勇武 / 荣誉 / 慷慨 = 1，算计 / 仁慈 = 0）⇒ 同一次立族的三个人**必然一模一样**。**新口径**：从五特质里随机抽 **3 个给 +1、其余 2 个给 −1**；组合共 C(5,3) = **10** 种，用 `usedTraitCombos` 台账保证**一次立族内三人不撞套**（抽穷才允许重复）。注入日志新增 `｜性格 勇武+1 荣誉-1 …`，便于一眼验收。
> **老档自愈**：`HealInjectedNpcKnowledge()` 由"修两件事"扩为 **"修三件事"**（激活 → 已知悉 → **性格重刷**）。判据 = **"五维里负值个数 ≠ 2"**（旧硬编码**一个负值都没有**，新口径恒有 2 个）⇒ 命中即整条重刷，**对新人永不触发（幂等）**；自愈台账**按家族分组**，保证"同一家族内的三人"必定不同套。
>
> **验收**：构建 **0 警告 0 错误**；`_audit_deploy.ps1 -Repo … -Dest …` ⇒ **`[2] CONTENT DIFFERS = none`**（游戏目录与 release 包各跑一次）；**取代 ㉝ 成为当前最新 DLL**：**479232** B / `F25D3C69FD703505E333250C5EFD7336A14610A62F1573A2175CA04FAB1A9A9A` —— **dev / release / 游戏目录 三方逐位一致**（游戏未运行，直接覆盖成功）。本批**未动** `ModuleData` / `SubModule.xml` / `GUI/**` / `README.txt`，故只补 **DLL ＋ PDB** 两项。游戏目录旧版已备份为 `CalradiaRoundtable.dll.bak`（477184 / ㉝ 那一版）⇒ **可回滚**。
> ⚠️ **须知（防下次白查）**：DLL 尺寸 **477184（㉝）→ 479232（本条，+2048 B）**，是"档位表 ＋ 跨类去重 ＋ 性格随机 ＋ 自愈第三件事"四处新代码所致。判"是否编进去"一律**看哈希、看体积**。
> **实机复测待跑**：① 新立族（诺德）后三人装备**互不相同**，且**弓术最高的那位手里有弓**（日志 `配装｜档位 Ranger｜复刻 …｜主手 …弓`，不应再出现步兵主手）；② 三名 NPC 性格在家族页**互不相同**（日志 `｜性格 …` 三串必须不同，且每串**恰好 2 个负值**）；③ 老档读档出现 `[立族·自愈] … 性格重刷 N 名定制 NPC`。
>
> **㉟ 「空手分家」堵漏 —— 主家须输纳 5 万第纳尔"立族钱"（2026-09-21，未发版，DLL 变动）**：用户提出的**代价设计缺口**。
> ⚠️ **本条的「代价 ＝ 只能出钱」口径已被 ㊱ 订正为「地 / 钱 双轨 · 二择一」**——家主可**拆自家封地**；**封地不够才下退出钱**。**口径以 ㊱ 为准**，勿据本条实现"钱是唯一代价"。
>
> **现象与缺口（用户原话）**：「提起分封新家族，**主家是不是需要除了领地以外的代价**？因为如果是**封臣身份**，其实是可以在**不满足封地条件**下申请分家的，即提起分封申请的时候**不给封地**，而是由王国即国王来决定是不是要从王国内即国王的**自有封地内**给出封地进行分封。如果是这个情况，**主家需要在给分封家族资金支援，暂定为 5 万第纳尔**。」
> **实读实证（缺口成立）**：① `FiefCouncilUI.CandidateSettlements` 只筛 `OwnerClan == kingdom.RulingClan` 的城镇 / 城堡 ⇒ **划拨的封地恒出自君主自有封地** ⇒ **主家不出地**；② 封臣提案时**封地由君主决定"给不给 / 给哪块"** ⇒ 存在"**只分家、不给地、主家零付出**"的路径；③ 全库检索确认**此前无任何货币代价**。⇒ 不堵就是"**空手分家**"（主家把成员与战功分出去、**自己一分不出**，还指望新家族站自己这边）。
>
> **口径（默认命名常量，不进 MCM）**：`ClanFoundationEngine.SourceSupportGold = 50000`（**5 万第纳尔**）；**主家族长 → 新家族族长**转账（**不是**"上缴王国"）；付费口 = **`Hero.ChangeHeroGold`**（⚠️ **`Clan.Gold` 只读**，扣费只能落到**族长的个人金库**，与 `ResolutionCost.ApplyCost` 同规）。
>
> **「代价必须是约束，不是装饰」—— 三处同源（全用 `SourceCanAffordSupport`，判据取 `Hero.Gold`）**：① **AI 候选闸门** —— `ShouldClanFoundAsSource(clan)` 内 `if (!SourceCanAffordSupport(clan)) return false;` ⇒ **付不起的主家连动议都产不出来**（不产生"注定批不了的空转动议"）；② **界面禁批** —— `ClanMotionUI.ShowActionPicker` 置「批准」项 `enabled = canPay`，禁用原因**同时写 `DisabledReason`（M2 自绘路径）与 `Detail`（原生 `MultiSelectionInquiryData` 回退路径）** —— ⚠️ **初版只写了 `Detail`，M2 那条渲染路径因此"静默可批"，已改双写**；③ **`Found()` 前置拦截** —— **动任何东西之前**再判一次，付不起**直接返回 `false` 并落中止日志**（免得"建到一半才发现没钱"而白走一趟回滚）。
>
> **位置与事务**：**转账排在装配序列末段 ⑯**（`IndependentizeClanLeader` ⑮ 之后）—— 其后**已无会抛异常的关键装配** ⇒ 钱一付出去就不必再退（顺序订正 ③）；`PaySourceSupport` **扣费 clamp 到 ≥ 0**、**前后余额都写日志**；`Rollback(newClan, migrated, source, supportPaid)` 新增 `supportPaid` 入参，开头即 **"新家族族长 → 主家族长"原路退同额**（`take = Min(supportPaid, Max(0, newClan.Leader.Gold))`）。⚠️ **回滚不退款 ＝ 白扣一笔 ＝ 等于"无代价"**。
>
> **文案（新增 1 键 ＋ 中英同步 5 键）**：新增 **`motion_approve_poor`**（付不起时的禁用原因，`{0}` 主家名 / `{1}` 金额）；`motion_approve_hint` / `motion_approve_detail` / `motion_action_footnote` / `motion_fief_footnote` / `clan_found_pick_footnote` 一并写上"**主家向新族输纳 {0} 第纳尔立族钱**" —— **三级递进（家族会议选人 → 御前选动作 → 御前选封地）每一屏都先讲清代价**，不许"批准完才知道要出钱"。
>
> **验收**：构建 **0 警告 0 错误**；`_audit_deploy.ps1 -Repo … -Dest …` ⇒ **游戏目录 `[2] CONTENT DIFFERS = none`**（release 包仅 `README.txt` 一项为**既有预期差异**，与本条无关）；**取代 ㉞ 成为当前最新 DLL**：**482816** B / `42C06D85AF20C9E3BC96E71D4712B304ABA547A151E0F2C85081A229B5BE8DD7`（㉞ 479232 → **+3584 B**）；`CalradiaRoundtable.pdb` **122176** B / `3C96BD1400292A1EC77208F8EEAAE9B92EDBD6506DED7599427389BC1F9933BB` —— **dev / release / 游戏目录 三方逐位一致**。本批**未动** `ModuleData` / `SubModule.xml` / `GUI/**`，故只补 **DLL ＋ PDB** 两项。游戏目录旧版保留为 `CalradiaRoundtable.dll.bak`（㉞ 那一版）⇒ **可回滚**。
> ⚠️ **须知（防下次白查）**：本项目判"是否编进去"一律**看哈希、看体积**；DLL 尺寸 **479232（㉞）→ 482816（本条，+3584 B）** 系"常量 ＋ 判据 ＋ 三道闸门 ＋ 转账 ＋ 退款 ＋ 文案"所致。
> **实机复测待跑**：① `grep "立族·资金支援"` 应见 **应付 / 实付 50000** ＋ **主家余额 `X → X-50000`** ＋ **新家族族长余额 `Y → Y+50000`**（两个"从多少到多少"都要有）；② `grep "立族·成立"` 行尾应含 **`｜主家资金支援 50000/50000`**；③ 把主家族长金库压到 **< 50000** ⇒ **AI 侧无该候选 / 玩家侧「批准」禁用且两条渲染路径都给出原因 / 强行执行见中止且不建族**；④ 人为制造一次装配中途失败 ⇒ `grep "立族·回滚"` 应见 **`已退还资金支援 50000/50000`** 且**主家余额回到付款前**。
> **归档**：《立族稿》新增 **§4.11（主家资金支援）** ＋ §4.4.2 **顺序订正 ③** ＋ §8.2 **资金支援验证** ＋ §九 **风险 21** ＋ §十 **「主家代价」行** ＋ §十二 **第七轮**；《两级体系》§3.5 **★ 段** ＋ §6.3 **验收条** ＋ §七 **P3b·⑦** ＋ §八 **风险 6**。
>
> **语言口径以最上方的批次 2e 为准**：MOD 输出语言（面板 / 自绘界面 / 对话 / 播报）**只看 `RoundtableSettings.ModLanguage` 旋钮**，与游戏语言无关。
> 批次 2d 的"面板跟游戏语言"**已作废**，勿据此改码。
>
> **㊱ 「立族支援」双轨制 —— 地轨 / 钱轨【二择一】（2026-09-21，未发版，DLL 变动）**：**用户订正 ㉟**。
>
> **用户原话（口径）**：「**不是只能用钱来支援，而是可以选择用钱或者给封地**……当封臣家主提起立族动议的时候，**要看是否符合分封地，如果封地不够，下退到给钱**；御前会议开启的时候，君主对于立族动议就可以做出选择，**首先是是否同意，之后是是否同意封地拆分**（如果动议提起家族提出了拆分具体哪一块封地），**然后是没有封地但是付钱，那么就从君主的封地分一个给新家族，君主自选**……你没修之前的版本是**家族动议可以选具体给哪块地，但是君主没有接收的信息，只能选君主自己的地**。」
>
> **旧版断点（用户点破）**：《立族稿》§4.9 B 的「主家封地优先」**只活在 AI 自批路径**（`PickAutoFief`），**玩家审批路径无承接**——`ClanMotionRecord` **根本没有"家主想拆哪块地"这个字段** ⇒ 家主在家族会议点的那块地**丢在半路**，君主**只能从自己的封地选**。⇒ 双轨要先把**载体**补上。
>
> **双轨判据（同源）**：常量 **`SourceOfferFiefMinFiefs = 3`**（主家自有**城镇 / 城堡 ≥ 3 块**才拿得出一块，**拆完仍余 ≥ 2**，与 §4.9 C-1"拆分后须留一块"同源）；**`SourceCanOfferFief(clan)`** ≡ `SourceOwnFiefs(clan).Count >= 3`；**`SourceCanAffordSupport(clan)`** ≡ 族长金库 ≥ `SourceSupportGold`（㉟ 原有）。**家族级准入** `ShouldClanFoundAsSource` 放宽为：**自有封地 ≥ 2**（分家后主家不空）**且**（**拿得出地** 或 **付得起钱**）**且** 挑得出夫妻——⚠️ **"准入门槛 2"与"出地门槛 3"不是同一件事**：封地＝2 的家主**照样能分家**，只是**只剩钱轨**。
>
> **① 家族会议（`ClanMeetingUI`）· 定代价轨**：家主选完随迁成员进 **`RouteFoundFief`**——**自有封地 ＜ 3 ⇒ 不弹屏、直接下退钱轨**（`CreateFoundMotion(clan, ids, "")`，留痕 **`封地不够，下退到给钱`**）；**≥ 3 ⇒ 弹 `ShowFoundFiefPicker`**，列出**自家城镇 / 城堡**（`SourceOwnFiefs`，按 `StringId` **稳定排序**）让家主**点名要拆哪一块**，末项固定「**不拆地、改出立族钱**」（哨兵 `PayGoldChoiceId = "__pay_gold__"`；双轨是**二择一**、非强制）。产出 `ClanMotionRegistry.Create(clan, leader, members, day, offeredSettlementId)`。
>
> **动议载体（落盘）**：`ClanMotionRecord` 新增 **[SaveableProperty(9)] `OfferedSettlementId`**（**家主拟拆的自家封地**，空串 ＝ 钱轨）＋ **[SaveableProperty(10)] `CostPaidInGold`**（**审批时定下的轨**）。⚠️ **用 bool 显式落盘，不从"地属谁"反推**（反推会把"君主把地划给主家"之类的巧合误判成地轨）。
>
> **② 御前会议（`ClanMotionUI`）· 君主两级选择（`_stage` 0→1→2/3）**：`0` 选动议 → `1` 选「批准 / 驳回」→ 动议**带了地** ⇒ `2` **`ShowSplitPicker`**「**是否准其拆分封地**」（**准拆** ⇒ `DecideApprove(kingdom, _motion.OfferedSettlementId, false)` ＝ **地轨**：主家出地、**不出钱**；**不准** ⇒ 转 `3`）；动议**没带地**（或上一步被不准拆）⇒ `3` **`ShowRulerFiefPicker`** 让**君主从自己名下划一块**（**钱轨**：主家出钱、君主出地），须 `SourceCanAffordSupport` 才可点。`DescribeMotion` 末行按轨显示 `motion_offer_fief` / `motion_offer_gold` —— **"家主想拆哪块地"终于上桌了**（**正是旧版丢掉的那条信息**）。
>
> **`Found(kingdom, motion, settlement, payInGold)` 按轨结算**：`bool chargeGold = payInGold && kingdom.RulingClan != source`——⚠️ **主家就是君主家族**时（君主自己分家），"君主划地"与"主家出地"是**同一件事**，再收钱 ＝ "出地又出钱"、违背**择一** ⇒ **按地轨结算（不收钱）**。⓪ 段**硬约束二选一**：**钱轨** ⇒ `SourceCanAffordSupport`；**地轨** ⇒ `settlement.OwnerClan == source`（**必须真是主家自己的地**）**且** `SourceOwnFiefs(source).Count >= 3`（**与提议期同门槛**，不许比"家主自称拿得出地"更松，否则会出现"动议带了地、执行时才发现拆完只剩 1 块"的错位）；**两条轨都在动任何东西之前拦下**。⑯ 段 `if (chargeGold) supportPaid = PaySourceSupport(...)`，否则**地轨不出钱**（只落 `[立族·代价] 地轨…` 留痕）。
>
> **回滚（双轨补齐）**：`Rollback(newClan, migrated, source, supportPaid, settlement, fiefOwnerBefore)` 除原有**退钱**外，新增 **`OwnedFiefBackIfTransferred` 还地**——三条要害：**只在真易主过时才还**（`settlement.OwnerClan == newClan`；异常发生在 ⑭ 之前则封地仍挂原主，**任何动作都是无中生有**）；**还给人**（原主快照 `fiefOwnerBefore ?? source`：地轨 ＝ 主家 / 钱轨 ＝ 君主）；**取 `OwnerClan.Leader` 作新主**，**连领袖都取不到 ⇒ 只留痕不硬改**（红线 8：不越权改世界）。⚠️ **旧版只退钱**——因为旧版"主家从不出地"；**双轨打通后这个前提不成立**，不还地 ＝ 主家**白丢一块**（比白扣一笔更重）。
>
> **文案（新增 16 键 ＋ 中英逐键同步）**：`clan_found_motion_created_fief` / `_gold`、`clan_found_fief_pick_title` / `_head` / `_sub` / `_footnote` / `_confirm`、`clan_found_fief_row_hint` / `_detail`、`clan_found_pay_gold` / `_hint` / `_detail`、`motion_offer_fief` / `_gold`、`motion_split_title` / `_head` / `_sub` / `_footnote` / `_yes` / `_no`、`motion_approve_detail_fief` / `_gold`、`motion_done_approved_fief` / `_gold`；**改** `motion_detail`（加 `{4}` 代价轨）／`motion_action_footnote`／`privy_agenda_motion_detail`；**删**旧 `motion_approve_detail` / `motion_done_approved` / `clan_found_motion_created`（**单一钱轨口径**）。`_audit_keys.ps1` ⇒ `EN=CNs=59`、`Zh=En=627`、`[A]–[G]` 全绿。
>
> **验收**：构建 **0 警告 0 错误**；`_audit_deploy.ps1 -Repo … -Dest …` ⇒ **`[2] CONTENT DIFFERS = none`**；**取代 ㉟ 成为当前最新 DLL**：**501248** B / `C8ABC0A23B0756EE99B9CAB8B92355D643BEA0E139AB7A7C6A45F31010941B74`（㉟ 482816 → **+18432 B**）；`CalradiaRoundtable.pdb` **123876** B / `C66872E790D4F5FFB4537E4AD7C2BAABCC08EE235F78E28A600121BEFBD68E65` —— **dev / 游戏目录 逐位一致**。本批**未动** `ModuleData` / `SubModule.xml` / `GUI/**`，故只补 **DLL ＋ PDB** 两项。游戏目录旧版保留为 `CalradiaRoundtable.dll.bak` ⇒ **可回滚**。
> **实机复测待跑**：① **地轨**：主家自有 **≥ 3** 块地时提立族 ⇒ 家族会议**弹点地屏**、末项见「不拆地、改出立族钱」；`grep "家族会议"` 应见 **`代价轨 地轨（家主拟拆自家封地「X」，待君主准拆）`**；御前 **准拆** ⇒ `grep "御前会议"` 见 **`地轨：主家出地、不出钱`**、`grep "立族·成立"` 行尾 **`｜地轨：主家出地（X 拆 Y），不出钱`**，且**主家金库不变**。② **下退钱轨**：主家自有 **＜ 3** 块地 ⇒ **不弹点地屏**、直出钱轨动议（留痕 **`封地不够，下退到给钱`**）；御前 ⇒ **君主自选一块** ⇒ `grep "立族·资金支援"` 见 50000 与**主家余额 `X → X-50000`**。③ **准批后不准拆**：动议带地但君主点「不准拆分」⇒ 转君主选地、主家出钱（**轨切换可见**）。④ **回滚还地**：人为让装配中途失败于 ⑭ 之后 ⇒ `grep "立族·回滚"` 应见**封地退回原主**且 `OwnerClan` 复原；⑭ 之前失败 ⇒ 封地**本就没易主故不还**（不无中生有）。⑤ **君主自己分家**（主家 ＝ RulingClan）⇒ 走**地轨不收钱**（`chargeGold = false`），日志**不应出现资金支援行**。
> **归档**：《立族稿》**§4.11 双轨重写** ＋ §4.9 出地门槛 ＋ §8.2 双轨验证 ＋ §九 风险 22 ＋ §十 代价行 ＋ §十二 第八轮；《两级体系》**§3.5 ★ 段** ＋ §6.3 验收条 ＋ §七 P3b·⑦ ＋ §八 风险 6。
>
> **㊲ 陈年 BUG · 野外开完御前会议掉进"战斗确认界面"（2026-09-21 16:23，未发版，DLL 变动）**：用户报"**在大地图野外跟别家家主对话、开完御前会议以后，会进入到和该家主的战斗确认界面**"。**只野外复现、据点内不复现**，且是**从 ⑳ 那批代码起就一直在**的陈年问题（⑳ 只治了"点选项崩溃"，没人看"对话结束之后去哪"）。**根因（反编译 `TaleWorlds.CampaignSystem.dll` 全链实证，四处咬合）**：① **野外遇人走的是原版遭遇菜单 `encounter_meeting`** —— `PlayerEncounter.RestartPlayerEncounter` 分流到 `EncounterGameMenuModel.GetEncounterMenu`，`DefaultEncounterGameMenuModel` 对"**没有 MapEvent 的移动队伍**"这一支**固定返回 `"encounter_meeting"`**（同一方法里据点/攻城/军团各有自己的菜单，这就是"只野外犯"的原因）；② 该菜单的 `on_init`（`EncounterGameMenuBehavior.game_menu_encounter_meeting_on_init`）是**三岔口**：`PlayerEncounter.Current == null ‖ !MeetingDone` ⇒ `DoMeeting()` 开对话；否则 **`LeaveEncounter` 为真 ⇒ `Finish()` ＋ `SetMoveModeHold()`（回大地图）**，**为假 ⇒ `PlayerEncounter.StartBattle()` ＋ `GameMenu.SwitchToMenu("encounter")`（＝战斗确认界面，且 MapEvent 已建出来）**；③ **`MeetingDone` 由 `DoMeetingInternal()` 在"开对话之前"就置 true**，所以**对话一结束这个 on_init 必然重跑并落进"已经谈完了"那一支** —— 重跑机制也实证到了：`MapState.OnMapConversationOver()` 里就是 `MenuContext?.Refresh()`（⇒ `MenuContextState.RequiresCreation` ⇒ 重建当前菜单 ⇒ on_init 重跑）；④ 于是**决定"回大地图"还是"开战"的唯一开关就是 `PlayerEncounter.LeaveEncounter`**。**原版把它交给"我现在得走了"那条线**：`hero_main_options → hero_leave → close_window`，节点 `hero_leave` 的 consequence 是 `conversation_lord_leave_on_consequence()`，它在"野外"这一支（`EncounterSettlement == null && Settlement.CurrentSettlement == null`）里做的事就是 **`PlayerEncounter.LeaveEncounter = true;`**。**而本 MOD 的两条议事选项是 `hero_main_options → close_window` 直出**（⑳ 为绕开 `EndConversation` 崩溃特意选的写法，本身没错），**全程没有任何人置这个开关 ⇒ 保持 false ⇒ 被原版判成"谈完不走" ⇒ 开战 ＋ 战斗确认界面**。**修法（`RoundtableSubModule`）**：新增 `MarkLeavingEncounter()`，在 `PrivyCouncilConsequence` / `ClanMeetingConsequence` 的**第一件事**调用，`PlayerEncounter.Current != null` 时置 `LeaveEncounter = true`。**只置标志、不自己收尾** —— 真正的 `Finish() ＋ SetMoveModeHold()` 交给原版 on_init，故行为与玩家点原生"我该走了"**逐字一致**，不引入任何新的屏栈操作（与 ㉑→㉓ 的教训同向：**能交回原版做的事，绝不自己动手**）。**为何对其它场景零影响**：`PlayerEncounter.Current == null`（城里 / 据点内对话）时是空操作；且两条选项的判定都要求"**同王国 ＋ 家主/君主**"，见到的必是友方，判"离开遭遇"永远是对的。**验收**：构建 **0 警告 0 错误**；`_audit_deploy.ps1` 的 `[2] CONTENT DIFFERS` 为 **(none)**（dev / 运行目录逐位一致）。**取代 ㊱ 成为当前最新 DLL**：**528896** B / `719268BDCFC2DC14FAAC80294764C689`（⚠️ **编号订正（2026-09-21 定版收尾）**：本条原误编为 **㉘** 并插在 ㉗ 与 ㉘ 之间——其源文件落笔时间 **16:23:22** 晚于 ㊱（15:53）、早于 ㊳（17:45），故**挪到此处并改号 ㊲**；同时订正基线：取代对象是 **㊱** 而非 ㉗，且本条实测为 **Debug 构建**体量，其 **Release 输出已并入 ㊳ 的 504832 B**，不另计）。规约固化进 `代码规范.md` **§二十**。**实机复测待跑**（野外找别家家主开会，结束后应直接回大地图，**不得**出现遭遇/战斗确认菜单）。
>
> **㊳ 百科英雄页「最后出现位置」空引用加固 —— 点百科即崩（2026-09-21，未发版，DLL 变动）**：玩家**点百科 → 点开某英雄链接** ⇒ 当次操作直接崩（用户口径：「这次是点百科出现的，应该是引用为空了，但是按理来说应该不至于才对」）。
>
> **定案证据（崩在哪一帧）**：崩溃报告 `ExceptionSentry\Log\Crash_Report_20260921_172711.html` 为 `System.Reflection.TargetInvocationException`，内层堆栈**唯一点名的原版方法**是 **`Helpers.HeroHelper.GetLastSeenText(Hero)`**（该类型的命名空间在原版 `TaleWorlds.CampaignSystem` 程序集里就是**顶层 `Helpers`**，与堆栈字面一致）。⚠️ 报告记录的**顶层界面为 `NavalDLC.View.Map.NavalMapScreen`**（海战版地图屏），与本轮找到的**海上分支**缺口相吻合。
>
> **根因（反编译逐行求证）**：该方法在**四条分支、6 个文本键**上**直接解引用"队伍／军团的队长"**，却**只判了外层容器是否为 null**——`…_at_sea_in_army_as_prisoner`（`Army.LeaderParty.LeaderHero`）· `…_at_sea_as_prisoner`（`partyBase.LeaderHero`）· `…_at_sea_in_army`（ARMY）· `…_in_army_as_prisoner`（ARMY）· `…_as_prisoner`（`partyBase.LeaderHero`）· `…_in_army`（ARMY），另在常态分支**少判一层** `partyBase.MobileParty`（非移动 `PartyBase` 会在这里 NRE）。而这些取法**天生可空**：`PartyBase.LeaderHero => MobileParty?.LeaderHero`、`MobileParty.LeaderHero => PartyComponent?.Leader`，`Army.LeaderParty` 亦不保证其 `Leader` 非空。⇒ 只要存在**"编制还在、队长为空"**的队伍／军团，原版**必崩**。**而这个状态原版自己就会产生**：队长阵亡且队中再无其他英雄时，处理链走 `MobileParty.RemovePartyLeader()` → `PartyComponent.ChangePartyLeader(null)` → `LordPartyComponent._leader = null`，队伍**先成为"无队长队伍"、稍后（可能跨帧）才被解散**——那个窗口就是炸点。
>
> **已排除自因（逐条核对，勿再回头怀疑本条）**：① 立族建队**只在 `leader != null` 时发生**（`IndependentizeClanLeader` 前置判空 ＋ `LordPartyComponent.CreateLordParty(..., owner: leader, ...)`）；② 全仓库**无** `RemovePartyLeader` / `ChangePartyLeader(null)` / `KillCharacterAction` / `MakeHeroFugitiveAction` 的任何调用；③ ⑮ 脱队走 `MemberRoster.AddToCounts(hero, -1)` 且**跳过 `party.LeaderHero == hero`** 的队伍，**不可能把某支队伍的队长从名册里摘掉**。
>
> **修法（补读取侧，**不**去修数据）**：新增 **`src/HarmonyPatches/EncyclopediaLastSeenNullGuardPatch.cs`**（**本轮只新增这 1 个文件，未改动任何既有文件**），`Prefix` 挂 `Helpers.HeroHelper.GetLastSeenText`——① 先把原版**全部前置判据原样复算**（`IsDead` / `IsFugitive` / `!IsKnownToPlayer` / `LastKnownClosestSettlement == null`），其中"最近聚落"用 `GetClosestSettlement(hero)` 做**只读投影**（**刻意不调 `UpdateLastKnownClosestSettlement`**）⇒ **零副作用、零行为偏移**；② **只在确要解引用空队长时**接管，兜底文案走**原版同级模板** `str_last_seen_encyclopedia_entry` ＋ 最近聚落；③ **其余一律 `return true`** ⇒ **正常英雄页文案一个字符都不会变**。**为什么不在数据侧修**：缺的是原版**读取端**的一层判空，逐个去"修数据"既**覆盖不全**，又可能与引擎的临时状态打架（在它正要解散该队时插一脚）；这也正是 ⑰ 那条红线的同一条纪律——**先定性、再动手，不臆断根因**。
>
> **留痕（把"猜"变成"点名"）**：兜底时按 **英雄 × 缺口**去重记一行 `[百科加固]`，写明**缺口所在的原版文本键** ＋ **英雄（id / 模板 / 家族）** ＋ **所在队伍（名字 / id / 队长 / 领主·商队·匪徒·驻军·村民标记 / 人数 / 是否在海上）** ＋ **军团长的部队** ＋ **最近聚落** ⇒ 下次同类崩溃**日志直接点名**是哪一个缺口、哪一支队伍，**不必再反编译**。
>
> **验收（三层证据）**：① **编入**——首轮构建在新文件内报出 `CS0029`（`Settlement.EncyclopediaLinkWithName` 实为 `TextObject` 而非 `string`，已按超链接语义修正）⇒ **反证了该文件确在编译集合内**，修正后 **0 错 0 警**；② **部署**——**dev 与游戏目录逐位一致**：`CalradiaRoundtable.dll` **504832** B / MD5 `5DE861BB85B07DEEB81A3B7CFDBD8EFE` / SHA256 `82D42568B2DB945C563B4C8A6BFF95AD17E82F2054DA3D5509D281088B3B1006`；`CalradiaRoundtable.pdb` **124936** B / SHA256 `8B723140CC6E0DE678DE827D707C52B73298125DBC76370FA46664E8C20C1171`；③ **入包**——在**已部署**的 DLL 内检索到类型名 `EncyclopediaLastSeenNullGuardPatch`、目标类型名 `Helpers.HeroHelper` 与**留痕字面量**（⚠️ C# 字面量存于 **UTF‑16** 的 `#US` 堆，用 UTF‑8 检索会**假阴性**——本轮已踩到并复检修正，属"红字非失败"同类坑）。
>
> **取代 ㊱ 成为当前最新 DLL**：**504832** B（㊱ 501248 → **+3584 B**，即"1 个新补丁类"的体量）。本批**未动** `ModuleData` / `SubModule.xml` / `GUI/**` / `README.txt`，只补 **DLL ＋ PDB**。⚠️ **回滚路径**：游戏目录 `.bak` 仍是 **㉟ 版 482816**（由 ㊱ 部署所留，**㊱ 的 DLL 未另存副本**）——但本轮改动**仅一个新增文件**，故**回滚 ＝ 删除该 .cs 后重编**，可精确复现，不依赖 `.bak`。
> **实机复测待跑**：① **正面**（正常英雄）：连点若干不同家族英雄的百科页 ⇒ 文案与本轮前**完全一致**，且日志**不应出现**任何 `[百科加固]` 行；② **命中**（原场景重放）：海战 / 被俘 / 军团状态下再点英雄链接 ⇒ 页面**正常打开**（显示"最后在 XX 附近见过"），日志出现 `[百科加固] 拦下一次 …｜缺口 …` ⇒ **把该行贴回即可据实定案**；③ **旁证**：各点 2~3 个**无队伍的领主 / 被俘的领主 / 军团中的领主**。
> **归档**：待实机回填后并入 `docs\代码规范.md`（拟 **§十七：原版读取侧空引用 —— 只加固精确缺口、必留"缺口名"**）。

> **㊴ 「空队长缺口」被动观测探针 ＋ 对外版本定版 `v1.2.0.0`（2026-09-21 17:55，**本次定版**，DLL 变动）**：㊳ 是**读取侧兜底**（崩之前拦住），但缺口的**产生侧**——究竟是哪支领主队 / 哪个军团 / 哪支关押英雄的队伍真的出现了空队长——此前只能靠"崩溃 → 看报告 → 反编译"反推。本轮加一条**不依赖崩溃复现**的被动观测：**每日 tick 扫一遍**，只在**缺口出现 / 消失**时往 `council_observe.log` 投一行 `[缺口探针]`。
> **实现（新增 1 文件 ＋ 1 处挂点）**：新增 `src/Core/NullLeaderProbe.cs`（入口 `DailyScan()`；内部分 `ScanCore()` / `BuildSignature()` / `BuildReport()` / `CountPrisonerHeroes()`）；挂点在 `src/Core/RoundtableObserver.cs` 的 `DailyTickCore()` 末尾——即 `LogObserve(sb.ToString())` **之后**，与"观察报告"同属**每日一次**的节奏，**不新增任何 tick 回调**。
> **三类扫描对象**：① **领主队**（`MobileParty` 且队长为空）；② **军团**（遍历 `Kingdom.All` 的 `Army`：军团长部队为空，或该部队队长为空）；③ **关押英雄的队伍**（`PrisonRoster` 里有真英雄但队长为空——被俘场景）。三类**只读**，**绝不写**。
> **为什么"零副作用"是硬要求**：㊳ 的病灶正是"**读最后出现位置时空引用**"——探针**若自己去读一遍，就等于把崩溃 trigger 搬进观测代码**。故明文禁止调用 `GetLastSeenText` / 任何 `Update*` / `Change*`，只读 `LeaderHero` / `LeaderParty` / `PartyBelongedTo` 这类**原版天生可空**的属性。
> **去重签名（只在变化时写日志）**：签名一律用 `StringId`（`LORD|<partyId>` / `PRISON|<partyId>` / `ARMY|<kingdomId>|<leaderPartyId>`），排序拼串后与上一次比对，**相同则一字不写**；首次运行写一行 `[缺口探针] 已就位`，缺口清零时写一行 `缺口已消失` ⇒ **平时日志零噪音**。⚠️ `Army` **没有** `StringId`（早前反射已踩空），故军团签名取「**王国 StringId ＋ 军团长部队 StringId**」；`TroopRosterElement.Character` 是**公有字段**而非属性。全函数 **try/catch 吞异常**——观测代码**绝不允许**把主流程带崩。
> **同批：对外版本升 `v1.2.0.0`（本次定版动作）**。口径：**对外版本号**（`SubModule.xml` `<Version>`，玩家可见、是存档兼容开关）与**内部变更案编号**（`v1.3.0` 决策模块 / `v1.4.0` 分封角逐 / `v1.5.0` 五特质 / `v1.6.0` 新家族成立）**解耦**——若对外也叫 `v1.3.0`，就与"决策模块 v1.3.0"**一名两义**。故对外顺延一位：`v1.1.0.0` → **`v1.2.0.0`**，并在 `SubModule.xml` 原地写入大段注释固化该口径。
> **验收（三层证据）**：① **构建**——**0 警告 0 错误**；② **部署**——**dev / release 发布包 / 游戏目录三方逐位一致**：`CalradiaRoundtable.dll` **508416** B（㊳ 504832 → **+3584 B**）/ MD5 `21CB9213FFF8684BA153A246766CF628` / SHA256 `7D23445E9C43AEF8EA4CFBE4CB3854403C00D3EF5D29CEA02E998F3947453AE2`，`.pdb` **126060** B / SHA256 `CA83016CCF8E5B05CF5B5C1F5AC9C21676F581F1D41EE4EFFBFA77A4CBB4F2A9`；`_audit_deploy.ps1` 对**两处目标目录**均报 **`[2] CONTENT DIFFERS = none`**；③ **回滚**——部署前已把游戏目录旧 DLL 另存为 `CalradiaRoundtable.dll.bak`（**504832** B / ㊳ 版）⇒ **可一键回退**。
> **本批同时动了**：`SubModule.xml`（`<Version>` ＋ 口径注释，6703 B）、`README.txt`（版本号 3 处 ＋ 新增"本版新增（v1.2.0）"小节，中英各一，16955 B）。**未动** `ModuleData` / `GUI/**`。
> **实机复测待跑**：开档跑若干游戏日后 grep `council_observe.log` 的 `[缺口探针]`，确认"**无缺口不写、出现即留痕**"。
> **归档**：待实机回填后并入 `docs\代码规范.md`（拟 **§二十一：被动观测 —— 零副作用探针只读可空属性、只在变化时留痕**）。

---


## [Unreleased] - 2026-09-16（不忠死亡循环·治本：真实战功 + 立功降不忠 + 参战信用）

> 承接上一批（不忠越线即失申领资格）**明确留待裁定的尾巴**——其"未动"段原文写着：
> 「不忠者若因『战功第一未获城』仍被 `ApplyFiefAuctionConsequences` 记 +3 不忠，形成『越不忠 → 越拿不到 → 越不忠』的螺旋」。
> 用户实机反馈坐实了这条螺旋：「**我全程带军团攻城，君主就是不给城，还一周被抄一次**」。

**根因（三条，逐条求证——都不是"参数没调好"）**：

1. **战功是假的**。`RankContributors` 的注释自认「当前用家族影响力近似」，实际只看 `Clan.Influence`——
   影响力最高的**君主永远是"战功第一"**（实机日志各国皆然：`战功第一：珀特洛斯` / `戴·梅罗克` / `科穆诺斯`）。
   玩家"带军团攻城"打生打死，论功行赏却永远轮不到他——**"参战"这个行为在系统里根本不存在**。
2. **失格者仍被记 +3**。不忠越线者已被排除在候选之外（上一批的资格收口），此时再记一笔"战功第一却未获城"，
   等于"因失格而落选、又因落选而加罪"，与被褫夺封地的 −3 **恰好抵消（−3 +3 = 净 0）**——
   分数被**永久锁死在门槛上**：每轮抄家后立刻回弹，正是"一周被抄一次、永不脱身"。
3. **参战在公式里没有位置**。不忠只有两个下降通道——每日自然恢复 −0.01、被褫夺封地 −3（惩罚），
   **没有任何一条是为"立功"准备的**；而国家层面加压（动员 +0.05、交战 +0.03，战争期合计 **+0.08/天**）
   **无条件**加在每个人头上，个人项却只有"与君主关系 / 小家族 / 低阶"。
   结果：**连年征战者与在家躺着的人在分数上完全一样**。

**改动（四项裁定：真实战功 / 强力度降不忠 / 靠立功自然回归 / 动员加压与个人出力挂钩）**：

1. **新增 `Core/WarMeritTracker`**——真实战功账本。挂原生 `CampaignEvents.MapEventEnded`（反射求证：
   `IMbEvent<MapEvent>` + `AddNonSerializedListener`），取 `MapEventParty.ContributionToBattle` 按家族汇总：
   - 战功榜**只收攻方**（城池易主只可能由攻方拿下，分封排序用的是这份名单）；
   - 降不忠与记信用则**攻守双方都算**——守土同样是忠，只认攻方是漏项（玩家派兵守住自己的城，同样出了力）；
   - 排序权重 = `贡献 × 1000 + 投入兵力`（贡献为主、兵力为次，保证纯围城这种贡献为 0 的情形也有次序）；
   - 门槛：贡献 > 0 或投入兵力 ≥ 1，否则视为"挂名部队"不计。
2. **`RankContributors(kingdom, settlement)` 改用真实战功**，查无战功时才回落影响力——
   外交移交 / 叛变 / 读档丢失这些非战斗易主本就没有战功，此时用影响力兜底，避免分封因榜单为空而卡死。
   分封日志同步写明依据（`依据：实战贡献` / `依据：影响力·无战斗记录`），便于事后复核。
3. **新增 `StateManager.ReduceDisloyalty`**（此前**不存在**）——不忠的第一个"功劳"下降通道。
   与 `FiefAuctionEngine.AddDisloyalty` 相对：那条记过失，这条记功劳，两者都落进 `ClanObedienceRecord.Violations`，
   事后可追溯分数的来龙去脉。
4. **分封后果修订**（`ApplyFiefAuctionConsequences`）：
   - 战功第一 **−2**（加上参战时的 −1，合计 **−3**）；
   - **失格者不再记"未获城"**（新增 `CountsAsResentment`：君主 / 得主 / 已失格者三者不记）——解开第 2 条螺旋；
   - **君主不记**（他把城留下本就天经地义，此前会被自己的分封规则记一笔不忠）。
5. **参战信用**（`WarMeritTracker.HasActiveLoyaltyCredit`，窗口 60 天）：近期参战者**免缴国家层面加压**
   （动员 + 交战两项）。`UpdateClanLoyalty` 相应重构：把这两项抽成独立的 `nationalPressure` 再判断豁免。
   > **只免国家层面**——"与君主关系差 / 小家族 / 低阶"这些**个人**因素照算，
   > 否则就成了"打过仗就永远不会不忠"。关系 −100 的参战者仍是 +0.05/天，照样会越线。
6. 语言表 +4 键（中英各 +4）：`violation_merit_siege`（参战攻城「{0}」，忠勤抵过）/ `violation_merit_top`
   （攻城战功第一「{0}」，忠勤抵过）。**这两条是全表仅有的"减分"条目**。
7. 接线：事件订阅挂 `RoundtableBehavior.RegisterEvents`（**不挂 `RoundtableObserver`**——记功会直接改状态，
   属"变更"而非"观测"，与观察者的只读职责分开）；读档重置 `WarMeritTracker.Reset()` 与既有 `FiefAuctionEngine.Reset()`
   同处调用。

**已知取舍**：`WarMeritTracker` 为内存态，读档后清空（与 `FiefAuctionEngine` 的战功快照同口径）——
读档后需再打一场才有战功与信用。属"存档纯洁"的既定取舍，不新增持久化字段。

**部署**：`CalradiaRoundtable.dll` 同步至 `Modules\CalradiaRoundtable\bin\Win64_Shipping_Client`，
DLL **400384** B、SHA256 `25502F84…354F3B7C`，构建 **0 警告 0 错误**。

**待用户实机验收**：
① `[分封]` 日志的"战功第一"应是**真实出力者**（大概率是你），不再是君主；
② 日志新增 `依据：实战贡献`（打过的城）/ `依据：影响力·无战斗记录`（外交易主）；
③ 参战后出现 `[战功] XX 的 YY 于「城」立功，不忠 a → b`，且同一家族在一段时间内不再被国家加压顶高；
④ 不忠越线后**不再每周被抄**（失格者不再记 +3，分数能自然回落而非锁死）；
⑤ 打过的城落定时，若你战功第一，不忠应再降 2。

## [Unreleased] - 2026-09-16（不忠越线即失申领 / 竞标资格 + 君主恩赐只给最低标准）

> 缘起：用户实机反馈「**不忠状态下可以申请领地，申请完成以后过一天会被褫夺**」。
> 日志钉死成因——**申领路径完全不看不忠**，而褫夺线是 8。

**起因（本局实测，同一座城来回搬）**：
```
[07:11:11] [分封] 玩家于御前会议申领「马凯布」获批（与君主关系 50，门槛 20）
[07:12:02] [分封] 玩家于御前会议申领「马凯布」获批      ← 同一座城，当天又申领一次
[07:12:04] [叛国] 诺德 的 托维英 不忠过甚，特罗斯尼尔 剥夺其「马凯布」收归王室
[07:13:13] [分封] 玩家于御前会议申领「巴尔塔罕」获批
```
⇒ 死循环：申领到手 → 次日抄走 → 城回王室 → **再申领同一座** → 再抄走。
玩家看到的是"获批"的正面提示，实际白忙，国家资产在玩家与王室之间来回搬。

**根因**：`StateManager.ApplyTreasonConsequence` 判 `不忠 ≥ 8` 时剥夺 `Fiefs[0]`，
但**三条申领路径一条都没查这个值**（玩家申领 / AI 封臣申领 / 御前会议申领），AI 竞标与论功行赏同样不查。

**改动（用户裁定：门槛＝褫夺线 8；不忠者只能受君主恩赐，且只给评估价最低的一座）**：

1. **门槛收敛为单一数据源**：`ConfiscateThreshold` → **`StateManager.DisloyaltyFiefThreshold = 8f`（改 `public`）**。
   褫夺与申领 / 竞标 / 论功行赏**共用同一个 8**——会被抄家的家族，本就不该还能张口要城。
   新增只读 API `GetDisloyalty(state, clan)` 与 **`IsDisloyalToClaim(state, clan)`**，全 MOD 判断口径只此一处。

2. **封住六条口子**（全部读同一个 `IsDisloyalToClaim`）：
   - 御前会议申领 `TryPlayerClaim`——**拦在扣影响力之前**（否则玩家白付影响力还拿不到城，比直接拒绝更伤人）；
   - 房内申领 `ProcessPlayerRequest`——先置 `RequestHandled` 再拒，免得每日 tick 反复糊同一条提示；
   - AI 封臣申领 `ProcessVassalRequests`——候选过滤（有意向者全不忠时写一行日志说明）；
   - 论功行赏 `ApplyGrantMode` / `FreeGrant`——不忠者剔除，**战功第一不忠则顺延给第二、第三……**；全不忠则**改判王室暂持**（城绝不静默悬空）；
   - 角逐裁决 `GrantToBest`——候选剔除，**兜底也走 `FirstLoyalCandidate`**（否则不忠者能顺着后门把城拿走）；
   - 竞标 `AuctionAI.RunBidding` / `RunSealedBidding`（AI 侧）+ `FiefAuctionUI.ShowBidding`（玩家侧不弹框并说明原因）。

3. **君主恩赐不忠者＝最低标准**（新增 `GrantLowestFiefTo`，`GrantSettlementTo` 与 `ApplyGrantMode` 显式指定两条路径共用）：
   从王室名下挑**评估价最低**的城镇 / 城堡给他；**原城交还王室暂持**（`KeepByRuler`，既不悬空、也没把好城白送出去）；
   玩家侧明确播报"未赐「X」，改赐「Y」"；王室已无地可赐时不予分封并说明。
   > 为何不直接把君主点名的那座给他：不忠不该因为"君主心软"就换来好城，
   > 否则"失格"纯属文字，旧循环（申领到手 → 次日被褫夺）原样复活。

4. **UI**：御前会议"提出申领"项在不忠时**置灰 + 写明门槛数字**；自绘（M2）与原生（`InquiryElement`）两条路径同口径。
   语言表新增 6 键（中英各 +6）：`fief_notify_claim_blocked_disloyal` / `fief_notify_bid_blocked_disloyal` /
   `fief_notify_grant_no_land_disloyal` / `fief_notify_grant_lowest_disloyal` /
   `fief_council_claim_blocked_hint` / `fief_council_claim_blocked_detail`。

**未动（留待裁定）**：不忠者若因"战功第一未获城"仍会被 `ApplyFiefAuctionConsequences` 记 +3 不忠，
形成"越不忠 → 越拿不到 → 越不忠"的螺旋。本轮按要求只做资格收口，未改这条累计规则。

**部署**：`CalradiaRoundtable.dll` 同步至 `Modules\CalradiaRoundtable\bin\Win64_Shipping_Client`，
DLL **396288** B、SHA256 `51EDC077…31D1AEC7`，dev 产物与部署目录**时间戳一致**；构建 **0 警告 0 错误**。

**待用户实机验收**：
① 不忠 ≥ 8 的家族，御前会议"提出申领"项应**为灰**并给出门槛数字；
② 若强行由君主点名分赐给不忠家族，日志应出现 `不忠越线，本不得受封「X」；君主恩赐改为王室评估价最低的「Y」`；
③ 不忠 ≥ 8 的家族不再出现在 `[分封·开价]` 与 AI 申领日志中；
④ 论功行赏战功第一不忠时，日志应出现 `不忠越线，论功行赏剔除，顺延下一位`。

## [Unreleased] - 2026-09-16（分封角逐 V2 · P0/P1/P2：密封出价轮 + 桌下交易 + 玩家确认端口）

> 立项书：`docs/变更案-v1.4.0.md`。**双轨并行**——V2 由 MCM 总开关 `FiefAuctionV2Enabled`（默认 `false`）控制，
> **旧轨一行未删**；全 MOD 唯一判据 `FiefAuctionEngine.V2Enabled`（本轮把 `FiefAuctionUI` 三处直读设置也收拢过来，杜绝"同一个开关两处各读一遍"）。

**P0（骨架）**：新增 `FiefAuctionPhase.Backroom` 等分段与 V2 tick 通道 `TickAuctionV2`；`FiefAuctionState` 追加 `BiddingDone` / `BackroomDone`。

**P1（密封出价轮）**：出价 = 家族资金 × `FiefBidWealthPercent`（10%），`Reveal` 阶段一次性把各家 `BidAmount` 写 `[分封·开价]`。
- **门槛换锚（设计缺陷修复）**：原口径 `门槛 = BasePrice × BidMinRatio` 与出价**不同量纲**，实测量级下恒被跨过
  （`3,000 × 0.5 = 1,500` ≪ `Gold × 10% ≈ 37,500`）⇒「贷款下沉」「荣誉型弃权」两分支**永不执行**。
  今改为**绝对金额线** `FiefBidMinGold`（第纳尔，MCM，默认 `0` ＝ 不设线，**零回归**）。
  **为何不用 `Gold_i × X%`**：若门槛与出价同为 `Gold_i` 的比例，判定退化为常量比较（`10% ≥ X%`），
  **与家族贫富无关**——只是把常量从金额换成比例，问题原封不动。等价关系：`own ≥ G_min` ⟺ `Gold_i ≥ 10 × G_min`。
- `FiefBidMinPercent(50)` → `FiefBidMinGold(0)`；`BidMinRatio` 废；中英语言表 2 键（`crt_set_fief_bid_min` / `crt_hint_fief_bid_min`）同步改口径。

**P2（桌下交易）**：`ResolveBackroomV2` = **双向收买 + 私盟让位 + 提价**。
- 排序口径由 `Weight`（影响力）改 `BidAmount`（真金白银）；外层＝让位者、内层遍历**所有**出价更高者
  ⇒ 非领跑者也能买人（"第 3 名收买第 4 名"自然成立），不再只有第一名单向收买。
- 规则按序短路：同派系 → 免费让位｜**私盟 → 免费让位（新增路径）**｜死对头 → 不让｜荣誉型且关系够好 → 人情让位｜其余 → 收买。
- **提价自由变量**：收买**开局压价**（心理价位 × `BribeOpenRatio(0.5)` ⇒ 必被拒）→ 每轮 × `RaiseStepRatio(1.5)`、
  最多 `MaxRaiseRounds(2)` 次 ⇒ 终值 `1.125` 倍心理价位恰好过线；**钱包硬约束** `(资金 − 自己那笔出价) × 0.8`
  （出价那笔钱要交给君主，不能挪用）；**逐轮写 `[分封·桌下]` 日志** ⇒ `grep "提价"` 可复核递增链与上限。
- **幂等**：`BackroomDone` 收口——"每日 tick 直接跑完"与"先弹界面、玩家回调"两条路径都**恰好收口一次**。
- **守卫**：`StartContest` 加"已有出价即 return"——防清空重建丢掉已建名单与密封出价（判据取**数据**不取开关，兼容中途切开关的存档）。

**玩家侧（§五 新端口）**：新增 `UiPort.RequestFiefBackroom`（与 `RequestFiefContest` 分开——V2 桌下**只做交易、不落槌**，
"角逐是否已展开"必须能单独识别）→ `UiPortHost` → `FiefContestUI.TryShowBackroom`。
- 桌下界面**编码协议 `buy:` / `accept:` 不变**，仅把 accept 的**价格来源**改为 `PlayerYieldOfferV2`
  （把提价过程折算成确定数字：玩家一次勾选即成交、无逐轮还价交互），买方改按**出价最高者**（`BackroomBuyer`）。
- **口径单一来源**：`BribeBudgetV2` 同时供 AI 与玩家侧调用 ⇒ "界面报得出的价 = 引擎真付得出的钱"。
- **一条硬纪律**（实现中逮到并修掉）：桌下收口遍历到"玩家做买方"时**必须跳过**——否则引擎会替玩家掏钱买下他没勾过的人，
  与"绝不代玩家出价"同一条原则。玩家买谁，只认角逐会议里他自己勾的那几笔。
- 语言表：新增键 `fief_withdraw_pact`（中英各 +1）。

**部署**：`CalradiaRoundtable.dll/pdb` + 中英 `crt_strings.xml` + `csproj` 同步至 `Modules\CalradiaRoundtable`；
DLL **412160** B、SHA256 `1DEA16DC…B02`，dev 产物与部署目录**逐位一致**，`_audit_deploy.ps1` 核对**内容差异 none**
（`MISSING` 的 Harmony / MonoMod 等为脚本口径噪音，依赖由游戏侧提供，与历史部署一致）。

**待用户实机验收（须手动开总开关）**：① 口径 2 出价随财力分化；② `grep "有私盟，退出"` > 0
（⚠️ **勿用 `私盟让位` 去 grep**：日志走 `WithdrawV2` 的 `logWord` 简述「与 X 有私盟，退出「Y」角逐」，
而"私盟让位"四字只在 UI 文案 `fief_withdraw_pact` 里 ⇒ grep 它**恒为 0**。
2026-09-16 实测修正：`私盟让位` = 0 / `有私盟` = 8，**是本验收口径词写错，不是功能没生效**）；③ `grep "分封·桌下"` 出现**非领跑者**买人；
④ `grep "提价"` 中 `offer` 逐轮递增且 ≤ 可动用上限；⑤ **关开关时逐行同旧**（硬验收）。
另按 `[分封·开价]` 量出家族 `Gold` 中位数，回填 `FiefBidMinGold` 建议默认值（只改 MCM、不动代码）。

## [Unreleased] - 2026-09-15（决策模块 v1.3.0：决策收拢为单一出口 + 协防/荣誉双轨开关）

> 缘起：用户试玩反馈「**国家行为到目前为止没有太大的明显区别**」。
> 排查定案：不是"某个参数没调好"，而是**决策依据散落**——同一套「性格/国情 → 立场」的运算（归一化 → 离差放大 → 与选项画像点积）在 **6 处各写一遍**，
> 另有两处决策**根本不用**这套运算，各用一根裸线（`rel >= -20` / `Super > Ego`）了事。后者正可观测病灶的直接来源：
> 所有 AI 君主共用同一条协防线 ⇒ **仁君与暴君在协防上表现完全一致**。
> 立项书：`docs/变更案-v1.3.0.md`（含 8 个决策点逐文件实测清点 + 可证伪验收口径 + 三条"不做"边界）。
> **对外版本号仍为 `v1.0.0.0`，`SubModule.xml` 的 `<Version>` 刻意未动**（避免读档「模组不匹配」）。
> ⚠️ 与 v1.2.0（文本归一化）**两条线并行**，互不阻塞。

### Added — `Core/DecisionModule.cs`：全 MOD 决策的单一出口
- `Score(maker, option)` = 两个归一化权重（`IndexWeights`）的**点积**，落 `[0,1]`，中性值 `NeutralBase = 1f/3f`（**中性基准的唯一定义处**）。
- `PickBest<T>(maker, candidates, profileOf, fallback, out bestScore)` = 离散选择 argmax。
  **候选过滤留在调用方**——`defensive`（战后/和平期只守不攻）、`available`（国家战略文化约束）都是**业务规则**，不是几何运算；塞进来会让模块长成"万能函数"（§7.4）。
- 三条不可让渡的约束：**纯函数、无状态**（有记忆的量由调用方持有并作参数传入）· **不持久化**（零存档格式改动，读档可完全重算）· **不读设置、不反向依赖 MCM**（阈值与系数由调用方传入）。这是它"能脱离游戏 UI / 存档 / 时序单独验证"的前提。

### Changed — 决策收拢（**等价重构 · 零行为变化 · 不受开关影响**）
- `DraftGenerator`：`#1 国情倾向 GetNationalTendency`、`#2 家族提案 GetClanProposal`、`#3 族性诊断 LogClanTraitProfile` 三处 argmax 循环改为 `DecisionModule.PickBest(...)`。
- `DraftGenerator.DecisionSpreadFactor` 由 `private` 改 **`internal`**——各决策点**必须共用同一个离差放大口径**（§六），另起一套幂次就再也无法逐行比对。
- `PickBest` 的 `bestScore` 初值**刻意取 `-1f`**（与旧实现一致；打分恒 ≥ 0，故首个候选必被选中），以保证收拢后**逐字等价**，且不改变调用方已用到的中间值。

### Added — MCM 开关「决策模块（实验）」+ 两处新轨（**行为有变化，故走开关**）
- `RoundtableSettings.DecisionModuleEnabled`（**默认 `false`**，组「战略落实」）。默认关闭符合 §九「新增设置项的默认值必须保持既有行为」；**测试时请手动开启**。
- **协防批准**（`DefenseRequestEngine.AutoApprove`）：旧轨 `rel >= BaseApproveRelation(-20)` **原样保留**；新轨按君主性格浮动门槛——
  `threshold = BaseApproveRelation + (NeutralBase - Score(性格, 协防立场)) × RelationToleranceScale(60)`，
  其中 `DefenseStance = Normalize(0.32, 0.18, 0.50)`（本我 0.32 / 自我 0.18 / 超我 0.50，重道义、轻算计）。
  **中性性格（等权 1/3）处偏移量恒为 0 ⇒ 有效门槛 == 旧轨门槛**，故差异确实来自性格而非随机。
- **荣誉判定**（`FiefAuctionEngine.IsHonorable`）：旧轨 `traits.Super > traits.Ego` 保留；新轨 `Score(性格, HonorStance) > NeutralBase`（`HonorStance = Normalize(0.25, 0.15, 0.60)`），
  与 `DraftGenerator` 同口径（**先 `Spread` 再比**），不再各处各写一条裸比较。
- 两处新轨**并列书写于旧行之下**，旧行加注释说明其被开关旁路、**一行未删**（用户明确要求"暂时不要截断之前的实现方法，双轨并行让我测试"）。

### Fixed — 新增开关的 `Order` 撞车（本轮**自引入**，收工自查发现）
- 开关初版写 `Order = 13`，而「家族体量影响」`ClanWeightCostScale` **已是 13**，两者同组（战略落实）——**正是 `[1.0.0]` 刚修过的"同组 `Order` 重复 → 第二层按本地化显示名分胜负 → 中英互换"**（同一坑第二次）。
- 改 `Order = 14`（组内 0–13 已占满）。**新增设置项定 `Order` 前须先列全同组现有值**，已补进 `代码规范.md` §九。
- `Order` 是特性参数：**只改排序、不改属性名 ⇒ 不会重置玩家已保存的配置值**。

### 语言表
- `ModuleData/Languages/{EN,CNs}/crt_strings.xml` 各 **+2 键**：`crt_set_decision_module` / `crt_hint_decision_module`。**键数 47（批次 2e 口径）→ 49，中英逐键对等**（漏加即静默显示原始键名，§七）。
  ⚠️ 统计口径：`id="crt_` 匹配数为 49；**`id` 合计 49**——早先按 `'<string'` 统计会被 `<strings>` 容器标签**多算 1**（得 50），勿据此报数。

### Verified — 编译 / 部署 / 三层核对
- `dotnet build -c Debug`：**0 警告 0 错误**。
- 部署到 `Modules\CalradiaRoundtable\bin\Win64_Shipping_Client\`：`CalradiaRoundtable.dll`（**398848** B，2026-09-15 11:41:10，
  SHA256 `5D87F11DBB334C1B533C4D6F1F86C812139BA10E9B277959538B8D528D18706D`）+ `.pdb`。
- **dev 产物 == 部署目录**（大小 / SHA256 **逐位一致**），复制时无进程占用。
- 语言表 EN / CNs **各 49 键、逐键对等**（差集 0）；**代码 `{=crt_` 引用集合 == 声明键集合**（各 49，**无漏键、无死键**）。

### 实机复盘（2026-09-15 首轮日志 → 补埋点，DLL **399872** / `D4ADD294…FF39`）
> 用户交付首轮实机日志（`council_debug.log` 32885 行，覆盖 09-08 ~ 09-15；`OnSubModuleLoad` 于 **11:47:14** ⇒ 11:41:10 部署的 398848 已加载）。
- ✅ **开关确已开启（硬证据）**：MCM 落盘 `Documents\Mount and Blade II Bannerlord\Configs\ModSettings\CalradiaRoundtable\crt_settings.txt`（**12:24:19**）中 `DecisionModuleEnabled=True`、`VerboseLogging=True`。⇒ 12:24 之后跑的是**新轨**。
  - 落盘文件名是 `crt_settings.txt`（同目录另有 09-13 的旧 `settings.txt` 残留，**已不再更新**）；排查时**必须搜 `*.txt`**，只搜 `*.json` 会漏（本轮踩过）。
- ❌ **但本轮改动零日志埋点 ⇒ 整轮无法验收**：日志里搜「决策模块」**0 次**——新轨的门槛、性格契合度、关系值一个都没写出去，因此"性格到底有没有改变判定"无从取证。**这是本轮实现的遗漏，不是数据问题**。
- ➕ **已补埋点**（三处，DLL **399872**，2026-09-15 14:04:50 部署）：
  - `RoundtableDiagnostics.LogDecisionModuleSwitchOnce()`：**每次运行一行**开关状态（`[决策模块] 开关=启用/停用`）——这是"能不能验收"的前提，新轨零埋点的教训。
  - 协防：每次判定一行 `[决策·协防] 提供方=…性格(本我/自我/超我) 契合=… 门槛=… 关系=… → 新轨=批准/驳回（旧轨=批准/驳回）`（旧轨结论同写，便于算**分歧率**）。
  - 荣誉：每次判定一行 `[决策·荣誉] … 契合=… → 新轨=…（旧轨=…）`。
  - 埋点放在**调用方与诊断层**，`DecisionModule` 本身仍**不读设置、不写日志**（纯函数红线未破）。
- 📊 **首轮基线读数（旧轨/新轨混合区间，仅供量级参考）**：`[协防]` 共 **583** 条 = 批准 **514** / 驳回 **69**（驳回率 **11.8%**）；`[族性]` 240、`[裁定]` 601、`[分封]` 256 行**格式与量级正常**（弱证据表明三处 argmax 收拢未损坏既有诊断）。
- 🔍 **归因订正被日志实证**：`[分封]` 中确实出现"**免费分给**"行（如 `「拉文尼亚堡」由 巴努·胡勒延 免费分给 巴努·胡勒延`）⇒ 早先"慷慨君主免费分封**分支从未触发**"的说法**确系错误**，至少在 #8 改后实现下它在触发。
- ⚠️ **一个待验的怀疑（首轮数据无法定论）**：首轮按 `[族性] 权重样本` 粗算，被驳回方性格（自我 0.437 / 本我 0.288）与出兵方（自我 0.365 / 本我 0.365）方向符合"自我主导者更易驳回"，但该样本是**诊断用抽样（每王国前 6）**、非随机，**不得当结论**；且 `RelationToleranceScale = 60` 只让门槛在 −32 ~ −8 浮动，而实际关系值多远离 −20 ⇒ **新轨可能本就极少改变判定**。下一局用 `[决策·协防]` 行的**新旧轨分歧率**直接定性。

### 未做（须人做）
- **实机验收（用户负责，开启开关后）**：① 各王国协防批准率应**随君主性格离散化**（超我主导者的批准率应高于自我主导者）——若离散度与开启前无差别，说明性格项没真正进入判定；② **关闭开关时读数须与改动前逐行一致**（含 `[裁定]` / `[族性]` 诊断行）——这是"收拢是等价重构"的硬验收；③ 等权性格者的判定须与旧轨一致（§7.1 的设计使然）。
- **`#8 分封偏好 RulerGrantPreference`**（`generosity` vs `calculating` 直接比较）**本次不动**，列为后续候选，待 #6/#7 观察后再定。

## [1.0.0] - 2026-09-13（对外正式定版：语言轨四位一体 + MCM 分组顺序与语言解耦）

> 本版为**对外正式定版**，涵盖上方七个 `[Unreleased] - 2026-09-13` 批次。
> 依本文 append-only 约定，**下方各节标题仍保留 `[Unreleased]`（内容一字未改）**，仅在本节汇总对外口径。
> 对外版本号 `v1.0.0.0`（`SubModule.xml` 未动，避免读档「模组不匹配」）。

### 修复
- **MCM 设置面板的分组顺序改为与语言无关**：三组 `[SettingPropertyGroup]` 原先均未指定 `GroupOrder`，
  排序在 `Order` 层打平后落到**本地化显示名**，导致中文（战略落实 < 通用 < 阈值）与英文
  （General < Strategy < Threshold）排布不同。现显式指定 `GroupOrder`——通用＝0、战略落实＝1、阈值＝2，
  面板分组固定为 **通用 → 战略落实 → 阈值**（中英一致）。
- **「战略落实」组内 `Order` 去重**：同组内 `Order` 重复时会在第二层（本地化名）分胜负，同样造成中英互换
  （实测「国情参与定档 / 游说单票影响力」一对确实互换）。调整：国民度累积速度 8→11、
  游说单票影响力 9→12、家族体量影响 10→13。
- 仅改 `Order` / `GroupOrder` 特性参数，**未改任何属性名**，玩家已保存的配置值不受影响。

### 依据（反编译实证）
- MCM 分组排序链：`SettingPropertyGroupAttribute.GroupOrder`
  → `PropertyGroupDefinitionWrapper.GroupOrder` → 分组定义 `Order`
  → `MCM.UI.Utils.UISettingsUtils.SettingsPropertyGroupVMComparer`（默认组恒最后 → `Order` 升序 → 打平后按本地化名升序）。

## [Unreleased] - 2026-09-13（文本归一化 批次 2e：语言轨四位一体 —— MCM 面板也听 MOD 旋钮，**推翻**批次 2d 的方案 B）

> ⚠️ **本批推翻批次 2d 的「方案 B」**（方案 B = 面板跟游戏语言、自绘界面跟模组「界面语言」开关）。
> 推翻缘由：两条语言轨机制不同、**必然割裂**——实测出现"**面板英文 / 界面中文**"（游戏语言为中文、玩家把 MOD 旋钮切到 English 时）。
> **新定案（2026-09-13 二次定案）**：**单一旋钮全权控制**——`RoundtableSettings.ModLanguage` 下拉是 MOD 输出语言的**唯一**来源，
> 「MCM 面板 / 自绘界面 / 对话 / 播报」**四位一体**、同看一个旋钮；与游戏语言**完全脱钩**。
> **对外版本号仍为 `v1.0.0.0`，`SubModule.xml` 的 `<Version>` 刻意未动**（避免读档「模组不匹配」）。
> 注：本节是**收工回填**（代码、构建、部署均已于 2026-09-13 13:06 完成并核对，此前只有代码注释留痕、四件套未同步）。

### Added — `GameTextOverride`：运行时把 MCM 面板的 `crt_*` 键改写成旋钮语言
- **为什么需要**：MCM 的设置名 / 提示 / 分组名只能写成编译期常量 `[SettingProperty*("{=键}中文兜底")]`，
  而 `{=键}` 由**游戏本地化系统按游戏语言**解析——这正是"面板永远跟游戏语言"那条轨的成因。
- **为什么不能正常登记**：`LocalizedTextManager` 的公开面只有 `GetTranslatedText` / `AddLocalizationXml`（按当前游戏语言加载）/
  `ChangeLanguage`（整体换游戏语言），**没有**"运行时补一条指定语言的字符串"的公开 API（已反射确认）。
- **做法**（`src/Core/GameTextOverride.cs`）：反射取 `LocalizedTextManager` 的静态表 `_gameTextDictionary`（`{=键}` 解析最终就查它），
  把 `crt_*` 键按旋钮语言**写进去**。**只覆盖本 MOD 自己的键**（一律 `crt_` 前缀），游戏原生文案与其它 MOD **一个都不碰**。
  文案仍只存一份：读的就是部署包里的两份 `ModuleData/Languages/{EN,CNs}/crt_strings.xml`（**单一数据源未变**）。
- **调用点**（均可在热路径）：① `RoundtableSubModule.OnBeforeInitialModuleScreenSetAsRoot`（保证主菜单阶段首次打开面板就对）；
  ② `Localizer.IsEnglish` 每次取值（顺带同步，于是"改旋钮"与"面板文案翻新"自然同时发生，无需额外变更通知）；
  ③ `RoundtableSettings.DisplayName`（反编译实证：MCM 每次打开面板都会走到这里）。
- **⚠️ 最大陷阱（曾致"切英文仍是中文"）**：游戏调用 `LocalizedTextManager.ChangeLanguage` 时会 `Clear()` **整张** `_gameTextDictionary`，
  我们写进去的值**会被清空**。故**绝不能"写过一次就不再写"**——每次调用都先校验"哨兵值是否还在"，被清空就整体重写。
- **兜底**：反射拿不到表（游戏版本变动 / 字段改名）时**静默降级**为原行为（面板跟随游戏语言），不抛异常、不影响 MOD 自绘输出。

### Changed — 语言项改「下拉」+ 显示名**故意不占键**（安全出口）
- `RoundtableSettings.ModLanguage` 由**滑条**改为**下拉**：滑条只看得出"第几格"、看不出是哪门语言，且存在"滑到中间值"的非法状态；
  下拉直接列语言名（`简体中文` / `English`），无非法态。
- **显示名固定为 `语言 / Language`，故意不写 `{=键}`**（选项值固定为语言自称）：若写成某一门语言的词，另一门语言的玩家就找不到"怎么改回来"。
  **这是全 MOD 唯一不随旋钮变的文案**，属有意为之的安全出口，**别顺手"统一"掉**。提示（`HintText`）仍走 `{=键}`、随旋钮变。
- 键名更动：`crt_hint_ui_language` → **`crt_hint_mod_language`**（文案重写为"本 MOD 面板 / 界面 / 对话 / 播报的语言；改完立即生效，MCM 面板条目在下次打开时刷新"）；
  语言项显示名不再占键 → **键数 48 → 47**（EN / CNs **逐键对等**）。
- 两份 `crt_strings.xml` 头注释重写：删掉"面板跟游戏语言"的旧口径，改说明**由 `GameTextOverride` 按旋钮覆盖**、生效时机为**打开面板那一刻**。
- `RoundtableSettings` / `Localizer` / `RoundtableSubModule` 注释补"语言轨收敛史"（曾两套轨 → 一度全跟游戏语言 → 定案单旋钮），防后人重走弯路。

### Verified — 编译 / 部署 / 全量核对（批次 7 收口）
- `dotnet build -c Release`：**0 警告 0 错误**。
- 部署到 `Modules\CalradiaRoundtable\`：`CalradiaRoundtable.dll`（**376832** B，2026-09-13 13:06:24，SHA256 `0B2A2B0F…850D`）、`CalradiaRoundtable.pdb`；
  逐文件核对 **dev 产物 == 部署目录**（大小 / 时间 / SHA256 全一致）。
- **键对齐脚本核对**：EN / CNs 各 **47 键**、集合**完全一致**；代码里 `{=键}` 引用集合 == 声明的 47 键（**无漏键、无死键**）。
  `Localizer` 的 `Zh` / `En` 各 **522 键**、集合**逐键对等**；未发现"引用了但未定义"的键。
  （脚本另报 24 个键"未被字面量引用"，逐一核实均为**三元 / 拼接键**——如 `unit_influence`、`violation_at_war`、`fief_reason_*`——**非死键**，不清理。）
- **静态核对**（针对性检索玩家可见写入点 `TextObject(` / `Notify(` / `InquiryData` / `Title`·`HeadLine`·`SubLine`·`FootNote`·`Detail`·`Hint` 赋值）：
  均**无中文字面量**；唯一的 `TextObject("{=crt_panel_title}卡拉迪亚圆桌会议")` 是**有意保留的兜底**，符合批次 2d 设计。
- **部署核对**（逐文件比对仓库 vs 游戏模块目录）：`GUI/`、`ModuleData/`（含新增 `Languages/**`）**内容完全一致**；
  已删的 `event_strings.xml` / `council_config.xml` 在部署目录**确已不存在**。
  杂项：部署根目录仍残留 `src/`、`CalradiaRoundtable.csproj`、`probe_*.ps1`、`verify_*.ps1`（历史"整模块同步"留下的副本，其中 csproj 已与仓库不一致），
  `bin/` 另有 `CalradiaRoundtable.dll.bak` 与两份运行期日志——**均不影响加载**，未在本次清理（留待需要时统一收秋）。
  `bin/` **不含** `0Harmony.dll` 等：本 MOD 由 `SubModule.xml` 的 `<DependedModules>` 依赖 `Bannerlord.Harmony`，**不自行捆绑**（正确做法）。
- **发布包同步（本批补做）**：`release\CalradiaRoundtable\` 原先停留在 **12:01**（批次 2b/2d 版），已同步批次 2e 的
  `bin\...\CalradiaRoundtable.dll` / `.pdb`、`ModuleData\Languages\{EN,CNs}\crt_strings.xml` 与 `README.txt` 共 **5 个**文件；
  复核后发布包与仓库**零差异**（发布包按设计**不含** `src/`、`probe_*.ps1`/`verify_*.ps1`、`csproj`、`.editorconfig` 与 Harmony 依赖，属正常）。
- **未做（须人做）**：变更案 §七 验收标准 2 —— MCM 切 English 后**逐屏实机走查**。

## [Unreleased] - 2026-09-13（文本归一化 批次 2d：MCM 面板**标题**改走游戏语言）

> ⚠️ **订正注记（批次 2e 落地时追加）**：本节选定的**方案 B「面板（含标题）跟游戏语言」已被批次 2e 推翻**，
> 现为"面板也跟 MOD 旋钮"。本节仅作前后对照与历史留痕，**语言口径以批次 2e 为准，勿据本节改码**。

> 缘起：用户实机反馈"**游戏语言设成 English，MCM 里本 MOD 的设置条目却仍全是中文**（说明键没解析到、只显示了中文兜底）"。
> 排查结论：**条目其实是跟游戏语言的**——EN 语言文件在面板打开前 26 秒就已加载就绪，看到中文的场景是**面板文案在"打开面板那一刻"取值并缓存**，
> 切语言后不重开面板不刷新。但排查中查出一处**真不一致**：面板**标题**走 `Localizer`（跟模组内「界面语言」开关），与表内条目**不是一个语言源**。
> 用户选定 **方案 B**：**面板（含标题）跟游戏语言**；MOD 自绘界面 / 提示保留独立「界面语言」开关（维持原设计）；只修掉标题不一致，
> 并写明"**面板切换语言需重启游戏**"。**对外版本号仍为 `v1.0.0.0`，`SubModule.xml` 的 `<Version>` 刻意未动**。

### Fixed — 面板标题跟随游戏语言（消掉"标题中文 / 条目英文"）
- **根因（反编译 MCMv5 实证，非推断）**：标题与表内条目**两条解析路径不同**——
  · 表内条目：`MCM.UI.GUI.ViewModels.SettingsPropertyVM.RefreshValues` 里
    `Name = new TextObject(SettingPropertyDefinition.DisplayName, null).ToString()`，**MCM 替我们解析** `{=键}`；
  · 面板标题：`MCM.UI.GUI.ViewModels.SettingsVM.RefreshValues` 里只有
    `DisplayName = SettingsInstance?.DisplayName ?? "ERROR";`，**直接把 string 赋给 VM、根本不过 `TextObject`**。
- **改法**：`RoundtableSettings.DisplayName` 由 `RoundtableConstants.ModName`（走 `Localizer`）改为
  `new TextObject("{=crt_panel_title}卡拉迪亚圆桌会议", null).ToString()`——即**标题自己解析一次**，故跟游戏语言。
  两份语言文件各新增 `crt_panel_title`（英 `Calradia Roundtable` / 中 `卡拉迪亚圆桌会议`），**键数 47 → 48**。
- **订正批次 2b 的一处错判**：该节"收尾自查删掉一个假键"判定"面板标题是运行期属性，**用不上** `{=键}`"——**错在"用不上"三个字**。
  `{=键}` 当然可用，只是**得自己跑一次 `TextObject`**。`crt_mod_name` 虽不复用（命名也不贴切），本批以语义明确的 `crt_panel_title` 落地；
  该键**有 `DisplayName` 引用，不是死键**。
- `RoundtableConstants.ModName` **保留**：仍供 Harmony 补丁的数值来源说明行使用（`new TextObject(RoundtableConstants.ModName)`），
  那属于 MOD 自绘内容、跟「界面语言」开关。已在 `RoundtableConstants` 与 `Localizer` 注释标明"**面板标题不再走这里**"，防后人误解。

### Changed — 「界面语言」提示与语言文件注释订正（写明生效时机）
- `crt_hint_ui_language`（中英）改写：**MCM 面板（标题与表内条目）跟随游戏语言**、不受该项影响；
  面板文案在**打开面板那一刻**取值，故**切换语言后需重开面板**、**改游戏语言本身则需重启游戏**。
- 两份 `crt_strings.xml` 头注释重写：原文写"面板标题归 `Localizer`，不在本文件里"——**已过期**；
  现说明本文件**含面板标题**，并标出"标题与表内条目是两条解析路径（**标题须自己过 `TextObject`**）"。
- 发布包 `README.txt` 增补「语言说明（重要）」：面板跟游戏语言 / 重开面板 / 改游戏语言需重启 / 「界面语言」只管自绘界面。
- 同步更新 `docs/代码规范.md` §七（语言分工定稿 + 两条解析路径 + "先反编译别推断"的教训）与 `docs/变更案-v1.2.0.md`（批次 2d 条目）。

### Verified — 编译 / 部署 / 键对齐
- `dotnet build -c Release`：**0 警告 0 错误**；部署前已确认游戏与启动器**未运行**（避免 DLL 被占用致"改了像没生效"）。
- 已复制到 `Modules\CalradiaRoundtable\`：`CalradiaRoundtable.dll`（**372736** B，2026-09-13 12:01:45，`CB4E1C9A…`）、
  `CalradiaRoundtable.pdb`、`ModuleData\Languages\{EN,CNs}\crt_strings.xml`——**部署时间戳均晚于构建**。
- **键对齐脚本核对**：EN / CNs 各 **48 键**，**全部可在 DLL 内寻址**（UTF-8 特性 blob + UTF-16 用户串堆两路都查）——无漏键、无死键。

## [Unreleased] - 2026-09-13（文本归一化 批次 2b 收尾：MCM 面板 `{=key}` 本地化 + 违规条目键化 + 死文件清理）

> 用户点名四项决断（q-0…q-3），本批全部落地。**对外版本号仍为 `v1.0.0.0`，`SubModule.xml` 的 `<Version>` 刻意未动**（避免读档「模组不匹配」）。

### Changed — MCM 面板改走游戏本地化（q-0）
- `RoundtableSettings` 的**全部 47 处**设置名 / 提示 / 分组名由中文字面量改为 `"{=键}中文兜底"`；
  新增 `ModuleData/Languages/{EN,CNs}/language_data.xml` + `crt_strings.xml`（中英**各 47 键、逐键对等**）。
  自此 **MCM 面板跟随游戏语言**：英文游戏看到全英文面板，中文游戏看到中文面板。
- **为什么用 `{=键}` 而不用 `Localizer`**：`[SettingProperty*]` 的 `Name` / `HintText` / `GroupName`
  必须是**编译期常量**，用不了运行期字典；且 MCM 面板本就是原生界面的一部分，跟随游戏语言反而更一致。
  `"{=键}"` 之后的中文是**兜底**，仅当当前游戏语言查不到该键时才显示。已在 `RoundtableSettings` 类注释写明机制。
- 语言文件为 **UTF-8 无 BOM**（与游戏自带样本一致，防乱码）；`language_data.xml` 的 `id` 分别取
  `English` / `简体中文`，`subtitle_extension` 取 `en-GB` / `zh-HANS`。

### Fixed — 收尾自查删掉一个"假键"
- 曾一并写入 `crt_mod_name`，但**面板标题走的是 `RoundtableSettings.DisplayName`（运行期属性）**，
  用不上 `{=键}`，该键全仓零引用；为避免"假的单一数据源"，已从中英两文件删除。
  现两文件**各 47 键、与代码 `{=键}` 一一对应，无死键、无漏键**（已脚本核对）。

### Changed — MOD 显示名不再持有中文常量（q-1）
- `RoundtableConstants.ModName`：`public const string = "卡拉迪亚圆桌会议"` → `public static string => Localizer.Get("mod_name")`
  （`Localizer` 新增 `mod_name` 键：中「卡拉迪亚圆桌会议」/ 英「Calradia Roundtable」）。
  `ModName` 是该类"只管程序用标识串、不持有展示文案"规则的**唯一例外**——它是玩家可见显示名
  （MCM 面板标题 + Harmony 补丁的数值来源说明行），按单一数据源规则文字源必须归 `Localizer`，故这里只**转发**。
  **不要改回 `const`**：属性形式才能随「界面语言」开关实时取串。
- 由此形成的语言分工已写入代码注释与发布包 `README.txt`：**MCM 面板表内条目跟随游戏语言**；
  **面板标题 + MOD 自绘界面 / 提示跟随模组内「界面语言」开关**。

### Changed — 违规条目由"成品文案"改为"键 + 参数"（q-2）
- `ViolationEntry` 新增 `[SaveableProperty(3)] ReasonKey` / `[SaveableProperty(4)] ReasonArgs`；
  原 `Description`(1) / `Score`(2) 字段号**保持不变**（纯增量追加，属存档格式兼容约定）。
- 新增静态工厂 `Text()` / `Key()` / `Government()` / `GovernmentNone()` / `Create()`；
  `ResolveDescription()` / `ResolveArg()` 对**旧档**回落读 `Description`，新档一律走键 + 参数。
- 5 个写入点改走工厂：`StateManager`（不忠预警 / 剥夺封地）、`GovernmentUI`（政体改革）、
  `FiefAuctionEngine`（三种不忠理由 + 贷款逾期 + 分封）。
- **两个坑（血泪）**：① `AddDisloyalty` 实际有**5 种**理由文案（不是最初以为的 3 种），
  已补 `fief_reason_claim_rejected` / `fief_reason_loan_overdue` 中英键；
  ② 政体改革条目**不能在事后**拿 `beforeProfile.Type` 反推旧政体——`Neutral` 与 `Autocracy` **共用同一档案**，
  必须在改革**前**捕获 `state.Government`。政体"未启用"与 `Autocracy` 的歧义用 `GovernmentNone()`（`g:-1`）表示，
  解析时映射回 `GovernmentTypes.Neutral`。
- 参数编码：ASCII `0x1F`（单元分隔符）分隔，前缀 `t:` 字面文案 / `k:` 本地化键 / `g:` 政体枚举；
  数字一律按 `CultureInfo.InvariantCulture` 格式化，避免存档里的数字被本地化。

### Removed — 两个死文件（q-3）
- `ModuleData/event_strings.xml`（仅 3 条占位串，且含**更名前**的旧名「国家战略评议会」，零引用）；
- `ModuleData/council_config.xml`（MCM 接入前的静态阈值配置，已被 MCM 完全取代，零引用）。
- **依据**：未在 `SubModule.xml` 的 `<Xmls>` 注册的 ModuleData XML **不会被引擎加载**，留着只会误导后人。

### Fixed — `SubModule.xml` 的误导注释
- 原注释称"本 MOD 的 XML 数据（配置/本地化）由引擎自动加载 ModuleData 下的文件"——**半错**：
  只有 `ModuleData/Languages/**` 由游戏语言系统按 `language_data.xml` 自动发现，
  其余 ModuleData XML **必须注册才会被读取**。注释已按事实重写。

### 编译与部署（三层验证）
- `dotnet build CalradiaRoundtable.csproj -c Release` → **0 警告 0 错误**。
- 已复制到游戏目录 `Modules\CalradiaRoundtable\` 与发布包 `release/CalradiaRoundtable/`，
  三处 SHA256 逐位一致：`D5AA203B30B991B3E870708ABAC0B86DB1347F2CBBC31C67DFD038BBFBAE0444`，
  DLL **372736** B（2026-09-13 11:28:52），部署时无进程占用。
- **发布包补齐两处**：① 新增 `ModuleData/Languages/**`（缺它英文玩家面板会显示成 `{=crt_set_xxx}` 原始键名）；
  ② 补上 `GUI/Brushes/M2Roundtable.xml`（此前漏打——两个 prefab 共 3 处引用 `M2.Roundtable.TitleCrisp.Text`，
  缺此文件标题画刷**静默失效**，属最难查的一类故障）。发布包 `README.txt` 已同步提醒。

### 记档（未做，勿误判为已完成）
- **游戏内实机验收未做**：需玩家进游戏确认 ① MCM 面板随游戏语言切换；② 旧档读档后违规条目回落显示正常。

## [Unreleased] - 2026-09-13（文本归一化 批次 0–2a：立项 + `Localizer` 归一 + 模型层显示名双语化）

> 用户点名：「游戏本身做了中英双语言版本，中文版本的文本风格也不统一，英文更别说了，现在要做文本的统一归一化处理及翻译，立个项然后开始做吧」。
> 缘起：双语其实是**半成品**——`Localizer` 的 163 键中英齐备，但 **2026-09-10 之后新增的功能基本绕过它**写中文字面量；
> 玩家把 MCM 切到 English，只有老界面变英文，议事单 / 分封 / 政治生态 / 过场字幕仍是中文，**一屏中英混排**。
> 立项书与术语表见 `变更案-v1.2.0.md` / `文本规范.md`；本条只记已交付的 0–2a 三批。

### Added — `Localizer` 新增 25 键（中英各一份，两侧 187 / 187 逐键对等）
- 档位名 6（`level_build` … `level_great_expedition`）、档位战争欲望描述 6（`level_desire_*`）、
  政体界面 11（`gov_current_mark` / `gov_state_current` / `gov_state_changeable` / `gov_current_reason` /
  `gov_afford_fail` / `gov_reform_shock` / `gov_pay_line` / `gov_pay_short` / `gov_gate` / `gov_summary_sep` / `gov_reform_done`）、
  御前会议政体行 2（`privy_agenda_gov_hint` / `privy_agenda_gov_detail`）。
- 新增 `Localizer.IsEnglish` 与 `Localizer.Pick(zh, en)`：供**模型自带的双语字段**二选一（如 `GovernmentProfile.Summary` / `SummaryEn`），
  **禁止**再用"中文（English）"并列的写法。

### Fixed — 单一数据源：6 个档位名原来被写了两遍
- `DraftGenerator.NameOf` 与 `RoundtableObserver.Describe` 各硬编码一份中文档位名（**改一处漏一处**）。
  现两处统一取 `Localizer` 的 `level_*`，方法内只留枚举→键映射。

### Changed — 模型层显示名双语化（去中英并列、补英文）
- `DraftGenerator.WarDesireText` 6 条中文入表（`level_desire_*`）。**动机**：它与档位名在同一条界面提示里并排，
  只改档位名会让英文版出现"英文档位名 + 中文收手倾向"。其中"不夺**重镇**不罢休"按术语表归一为"不夺**城镇**不罢休"。
- `GovernmentProfile` 新增 `SummaryEn`，5 个政体（专制 / 寡头 / 议院 / 联邦 / 中立）英文摘要补齐。
- `GovernmentUI`：删掉 `$"{p.Name}（{p.NameEn}）" + " ← 现行"` 这套"中英并列"，改 `Localizer.Pick`；
  头部 / 两套列表 / 两套确认框共 5 处，以及 `RoundtableUI` 政体行、`PrivyCouncilUI`「议政体」行、`M2CouncilSelectScreen` 政体行，全部随语言二选一。
  顺手清掉 4 条残留硬编码：`"扣 {0} 影响力 / {1} 第纳尔"`、`"付不起"`、`"改革会引发一轮不忠震荡（反对者尤甚）。"`、
  改制完成通知 `"[政体] 本国政体已改为「{0}」…"`。英文版不再出现中文括号、` ← ` 与 `——`。

### 编译与部署
- `dotnet build CalradiaRoundtable.csproj -c Release` → **0 警告 0 错误**。
- 已复制到 `Modules\CalradiaRoundtable\bin\Win64_Shipping_Client\`（`.dll` + `.pdb`），
  两侧 SHA256 逐位一致：`BBDB35E1706F0EB9BA577E60B34533519C04F8BE8DE4A467ECCCD574A48C94D6`，DLL **306688** B（2026-09-13 10:44:30），部署时无进程占用。

### 记档（未做，勿误判为已完成）
- `DraftGenerator.TargetKindOf`（4 条目标类别文本）**刻意未翻**：它同时被 `RoundtableUI.cs:212` 拿去做**逻辑判断**（`kind == "国家"`），
  直接翻译会让英文版判定恒假、大远征误走普通档提示分支。**批次 2b 须先改为按枚举 / 键比对**再双语化（详见 `变更案` §八）。
- `ViolationEntry.Description`（`"政体改革（A → B）"`）全仓**只写不读**（无界面读取 `Violations`），暂不涉及玩家可见文本。

### 待办（后续批次）
- 2b：M2 系列 `hint` / `detail` 约 88 条 key 化；3：过场字幕；4：prefab 静态标签改代码注入；5：MCM 22 项双语（方案 A 中英并列）；6：残留清理；7：全量核对 + 部署。

## [Unreleased] - 2026-09-13（君主「只见不能做」补口：御下训示 + 结党归和平期）

> 用户点名：「开战就安心打战，结党营私等和平时期吧」＋「君主能看，能给派系老大建议就可以了」。
> 缘起：玩家是君主时，界面三条政治动作**全部不可用**——缔结私盟要和平（他常年作战）、
> 组建派系**永久不可**（君主不结党）、解除盟约要已有盟（他从未结成过）。**点开界面只能看，什么也做不了。**
> 本版按用户两条决断落地：**决策①** 战时闸**一律不动**，结党营私留给和平期（本条只是确认，无代码改动）；
> **决策②** 君主新增「御下训示」——自己不结党，但可以**看**、可以**给派系老大递句话**。

### Added — 君主训示（引擎侧，`RoundtableEngine.ClanPolitics.cs` 新增 `#region 君主训示`）
- **训示二式**：`主动出击`（高进攻/低规避）与 `固守本土`（低进攻/高规避），
  对应玩家口中"你们这一派多拉些军团打一打"与"你这个派系应该多守守本土"。
- **服从判定 = 关系门槛**：与派系**首领**关系 < `DirectiveObeyRelation(10)` 时**婉拒**，
  训示**不生效**并如实告知"交情还不足以开这个口"。
  这条把「君主能否号令朝堂」落回**平日人情经营**，而不是一个按下必成的按钮——训示是**建议**，不是命令。
- **有效期 90 日**（`DirectiveDurationDays`）：到期**自然失效并留痕**，君主需重申，免得一次点击定终身。
- **落地手法分两档**（关键设计，勿改）：
  - **下达那一刻**：`ApplyDirective(..., issueOrders: true)` 真下**一次**行军令——
    出击扑最近敌国城池（`SetMoveBesiegeSettlement`），固守收回自家最近封地（`SetMoveDefendSettlement`）；
    但只在对方 `DefaultBehavior` 为 `None`/`Hold`（**手上没活**）时才下，免得把正围城/守城的队伍拽走。
  - **每日维护**：`UpdateDirectives` 只做 `MobilePartyAi.SetInitiative` 这味**自带复位**的柔和倾向调剂，
    **绝不碰行军**。理由：行军令会打断部队手上的事，日日重下＝日日打断——本国刚治过
    "派系退出→加入"的日日空转（见下条 2026-09-12），**同类教训不犯第二次**。
- **三处不碰**：玩家自己的队伍（不替玩家做主）、已在军团中的队伍（军团自有调度，插手只会拆散军团）、
  没有族长带队的家族。
- **收回**：`PlayerRevokeDirective` 可随时收回训示，任其自行其是。
- **钩子**：`StateManager.DailyUpdate` 在 `UpdateFactions` 之后挂 `UpdateDirectives`（紧随其后，同源秩序）。
- **存档**：`ClanFaction` 追加 `[SaveableProperty(4)] Directive` / `[SaveableProperty(5)] DirectiveDay`
  （**新号追加，不动旧号**——编号一经写入存档即不可改）；新增枚举 `FactionDirective { None=0, Aggressive=1, Defensive=2 }`。

### Added — 御前会议「政治生态」新增第四条动作「御下训示」（仅君主）
- 一级总览动作行由**三条增为四条**（`act_directive`），仍固定排在最前、保证在第一页；
  非君主或本国尚无派系时，**在这一级就置灰并写明原因**（沿用既有"动作闸"同源做法）。
- **三级流程**：一级「御下训示」→ 二级选派系（列出各派首领 + 当前训示 + 剩余天数）→
  三级选方针（主动出击 / 固守本土 / **收回训示**）。派系一项已有训示时，三级多出"收回"分支。
- `ShowTargetPicker` 重构为共用壳 `ShowPicker(title, headLine, items, primaryLabel, onPick)`：
  `onPick` 返回 true 表示**交接给下一层、不复位**；返回 false 表示留在本层。
  训示的二、三级据此复用同一套自绘选择界面，**不新造组件**（界面指北扩散期纪律）。
- 派系**只读现状行**补一句当前训示（`politics_row_faction_directive`），君主一眼看出哪派眼下奉着什么令。

### Fixed — 补齐两处悬空本地化 key
- `politics_break_hint` / `politics_break_detail` 被 `PoliticalEcologyUI` 引用，但 `Localizer` 词表**从未定义**
  ——取不到 key 时界面**显示空白而不报错**，属既有隐患。本次中英两侧一并补齐。

### 实机验收（2026-09-13）
- **已通过**：服从判定**双侧均如实触发**——与派系首领关系达标者**领命**、关系不足者**婉拒**（玩家实测）。
- **未实测且决定不等**：`DirectiveDurationDays(90)` 的**到期自动失效**。用户决定**不实机空等 90 天**，
  改以「倒计时递减」做**等价验收**（见下方口径备忘）。**90 天为设计值，本次未做任何改动。**
- **仍未覆盖**（勿误判为已验证）：被接受后派内部队是否真按令行军（`SetMoveBesiegeSettlement` /
  `SetMoveDefendSettlement`）；派系只读现状行是否显示当前训示；`UpdateDirectives` 的
  「过期 → 清标记 + 留痕」分支（约 5 行）。

### 口径备忘（下次改这里前先读）
- **90 天到期怎么验（勿当 bug）**：`DirectiveDay` 存的是 `CurrentDay = (int)CampaignTime.Now.ToDays`，
  即**绝对纪元天**（见 `RoundtableBehavior.cs:551` 注释），**读档不清零**，倒计时因此可靠。
  验收只看二级派系列表的「余 N 天」**逐日递减**（90→89→88…）——数字在走，即证明
  **落盘 / 递增 / 判据**三段同源正确；"归零"只是同一个 `CurrentDay - DirectiveDay >= DirectiveDurationDays`
  比较的终点，**不是**另一套逻辑。**不要**因"没等到 90 天"就判定此功能未验证，更不要为测试去改短天数。
- **训示不参与"战时/平时"闸**：用户决策①明确"开战就安心打战"，故 `PlayerPactActionBlockReason` 等
  战时闸**一条不动**；训示是**常设**的君主职权（打仗正是它该用的场合）。
- 「组建派系」对君主仍是**永久禁用**——不是 bug，是设计（君主不结党）。
  君主"做不了事"的感受，由本条「训示」补上出口，而不是给君主开结党的后门。

## [Unreleased] - 2026-09-13（玩家参与政治生态：私盟与派系「看得见、做得了」）

> 用户点名：「NPC 拉了私盟也看不出来，玩家也不参与这个模块的活动，让玩家也参与进去」。
> 核查后确认这两句话**都是真的**：私盟/派系此前只在详细日志里留痕，却实实在在影响投票背书与角逐让位；
> 玩家侧唯一的路径是自动结盟（关系够好就自动结上了），不但没得选、甚至事后才知道。本版一并补上"看得见"与"做得了"。

### Added — 御前会议新议题「议人脉（私盟与派系）」，**不限君主**
- 新增 `src/UI/PoliticalEcologyUI.cs`（两级自绘界面，复用 `M2ChoiceScreen`；原生弹窗作兜底）：
  - **一级 · 政治生态**：前三条是玩家可亲自出手的举措，其后罗列本国当下人脉全貌——
    每个派系（首领 + 成员）、每条未过期私盟（两家 + 剩余天数），**玩家参与的条目加「（你）」**。
  - **二级 · 选定对象并执行**：结盟列出候选家族（关系 + 代价）；结派标明这一选是"结为新派"还是"入伙"。
- 议题**不限君主**：封臣同样身在朝中、同样要经营人脉（放在 `PrivyCouncilUI.BuildAgenda` 君主专属块之外）。

### Added — 玩家亲自出手的三个动作（引擎侧）
- `PlayerForgePact`：付 **100 影响力 + 20000 第纳尔**，与本国某家缔结 90 天盟约。
  **门槛刻意低于自动路径**（关系 ≥0 即可，自动路径要 ≥30）——自动路径只认"关系够好"，
  玩家则可以用钱补上人情差额，这正是"玩家能动性"的落点；但再低不行：仇家不会因几万第纳尔就与你结盟，那是收买不是结盟。
- `PlayerBreakPact`：撕毁自己名下的盟约。**不是免费的**——对方族长观感 -10；
  否则玩家能把结盟解盟当调参面板用，"盟约"二字也就没了分量。
- `PlayerForgeFaction`：与某家结为新派，或入伙它所在的派。**与自动路径同一把尺子**（关系 ≥40），
  **不给付费折扣**——结派是政治认同，买来的派一遇风浪就散。君主不结党（与 AI 同规）。
  首领仍按影响力最高者定，故玩家可能一进去就凭影响力当了首领。
- 判据与执行**同源**：界面是否置灰、置灰理由，与真正执行时的拒绝理由取自**同一个方法**
  （`PlayerPactBlockReason` / `PlayerFactionBlockReason`），不可能出现两套说法。

### Changed — NPC 结盟 / 结派时**通知玩家**（原先只有详细日志知道）
- 私盟：原本只在**涉玩家自家**时提示，现**本国范围内**任何盟约缔结都提示一行。
- 派系：新增提示（"某家加入某派" / "某家结为新派"）——此前玩家侧完全静默。
- 频率核对：盟约到期（90 天）后可再结，同一对家族约每 90 天提示一次；派系只在成派/入伙那一瞬提示一次。
  5 家规模下本国约 10 对，属可接受量级，换来的是玩家对本国人脉变化的持续感知。

### 界面口径备忘（下次改这里前先读）
- **动作行固定在前三条**：`M2ChoiceScreen` 是单列表且会分页（7 项/页）；若把只读的现状行排前面，
  动作行会被挤到第二页——入口找不到最恼人。
- 只读行用 `Enabled=false`，点它只在详情带说明"这是现状"（不静默、不提交）；这是本项目一贯的"指示性"做法。
- 二级不设"再确认一次"：代价已写进会议头与主按钮文案，再插一级等于两步变三步
  （对比 `GovernmentUI` 之所以要第三级，是因为"改制引发不忠震荡"后果重得多，值得再拦一次）。

## [Unreleased] - 2026-09-13（存档持久化失守修复 + 派系震荡修复）

> 正式定版 v1.0.0 之后的联调修复，两处均为**逻辑根治**；不改存档 key、不改 `SubModule.xml` 版本号（避免读档「模组不匹配」）。
> ⚠ 本版**补回了 SaveableProperty**：属性编号一经写入存档即不可再改（改号 ＝ 读档错位），日后新增字段只能**追加新号**。

### Fixed — 存档持久化失守：模型属性漏标 `[SaveableProperty]`，读档即归零
- 现象：读档后「政治生态」恢复数为 **0**——政体改革、私盟、派系、不忠记录、军功贷款**全部归零**；
  而日志仍打印「已恢复 N 个王国的关键状态」，看上去一切正常，**掩盖了失守**。
- 根因：`TaleWorlds.SaveSystem` **只序列化带 `[SaveableProperty(n)]` 的成员**。以下 5 个类的属性**全部漏标**：
  `RoundtableSaveState`（含 `RoundtableLoanSnapshot`）、`KingdomSocialSnapshot`、
  `ClanObedienceRecord`（含 `ViolationEntry`）、`ClanFaction`、`ClanPactRecord`。
  于是 `SyncData` 读回的是"空壳"对象：字段全为默认值/空表，**反序列化不报错、静默丢失**。
  写侧正常（内存对象有值），读侧才发现全空——这类 bug 不会抛异常，只会在某一刻"数值莫名归零"时暴露。
- 修法：为上述 5 个类的每个属性补 `[SaveableProperty(n)]`（编号 1..n，**类内唯一**）。
- 顺带修正日志口径：`ApplySnapshot` 改为**返回真正恢复的王国数**，日志据此打印
  （原先打印的是"枚举到的快照数"，不是"成功挂上的王国数"——正是它让本 bug 潜伏至今）。
- 归档后果：**修复之前存下的档**，这些字段**从未落盘**，读回也补不回来（信息不存在）；
  要这些状态就需新开档，或回退到字段尚存的更早存档。修复后的档从此正常。

### Fixed — 派系「退出→加入」日日空转（退出看领袖、加入看任一成员，两把尺子）
- 现象：同一家族对**同一个派系领袖**反复"退出→加入"，逐日刷屏。
  全日志 **3993 次"退出"**、8596 条派系日志；重灾区 `狄俄尼科斯→科雷尼俄斯` **617 次**、
  `戴·洛塔德→戴·贡里克` 505 次、`法伦忒斯→俄斯提科斯` 415 次、`维特然尼斯→墨斯特里卡洛斯` 409 次；
  按天：09-10 有 4580 条、09-11 有 2683 条。
- 根因：`RoundtableEngine.UpdateFactions` 里**加入与退出用的不是同一把尺子**——
  退出判据看**与领袖**的关系（`< FactionBreakRelation(15)` 即退），
  加入判据却只看**与任一成员**的关系（`>= FactionRelation(40)` 即可入）。
  于是"与领袖已反目(<15)、却与其他成员交好(≥40)"的家族，当天退出、当天又被同一派系吸回；
  关系不动则日日空转——**无实害，但日志刷屏，且派系规模在震荡中失真**。
- 修法：加入候选**补一道"与该派领袖未反目"前置过滤**（`relation(leader) >= FactionBreakRelation`），
  使加入与退出**同看领袖关系**；保留"派内有人关系够好即可加入"的原设计，**阈值一律不改**。
- 口径（**勿改回去**）：退出与加入**必须同看领袖关系**。日后若想让"成员人缘"也影响加入，
  须**同时**把它接进退出判据，否则本次震荡立刻复现。

## [1.0.0] - 2026-09-12（正式定版）

> 正式定版 V1.0.0（对外版本号 v1.0.0.0，`SubModule.xml` 未改，避免读档「模组不匹配」）。
> 本版 = 2026-09-11「公测首发」之后的全部收尾：全套界面自绘化 + 战争疲劳接线 + 详细日志默认关闭。
> 发布包：`CalradiaRoundtable_v1.0.0.0_20260912.zip`（含 GUI prefab `M2Choice.xml` + `M2CouncilSelect.xml`）。
> 以下各「[1.0.0]」条目（由近及远）即本版内容，本次一并定版。

## [1.0.0] - 2026-09-12（战争疲劳接线 + 详细日志默认关闭）

> 依据「功能可视性」审计结论（项目报告.md「其余待办」第 2、4 条）落地两处收尾。

### Fixed — 战争疲劳从「死指标」接入真实消费点
- 现象：`WarFatigue` 此前只在 `StateManager.UpdateNationalFatigue` 累积 + 存 `RoundtableSaveState` + 写诊断行，
  **没有任何消费点**——数值在涨、会存档、日志可见，却对游戏世界毫无影响（审计确认的"静默运行"）。
- 修法：`RoundtableEngine.CalculateIdIndex` 把战争疲劳作为**本我的第二侵蚀项**，与"外交敌意"并列：
  `baseId × (1 − 敌意/150) × (1 − 疲劳/200)`。
  语义：外交敌意是"外部到处是敌人"，战争疲劳是"内部领主被长期战争拖垮"——同归本我（忠诚/军心），来源不同。
- 系数口径：分母取 200（比外交敌意 150 更温和）——战争疲劳累积缓慢（约每年 +2~+4），
  短期战争几乎无感、长期战争才显著侵蚀军心，与本我→国家精神→叛国阈值/不忠放大/逆势代价 的既有链路贯通。
- 行为无破坏：不新增持久化字段、不改存档 key、不碰 `NationalSpirit` 公式，只在本我上多乘一个因子。
- 和平期恢复（同日补）：`UpdateNationalFatigue` 在 `!atWar` 分支按日**线性**恢复战争疲劳，
  满值 100 约需 **180 天（半年）** 清空（每日 −100/180 ≈ −0.556）；不乘 `NationalFatigueScale`，
  与外交敌意的自然衰减口径一致。累积侧仍按 MCM「国民度累积速度」缩放。

### Changed — 「详细日志」默认改回关闭
- `RoundtableSettings.VerboseLogging` 默认值 `true → false`（联调期临时值归还），同步更新注释与 `HintText` 措辞。
- 注意：只改默认值、不改属性名，**已保存过 MCM 配置的玩家仍是 `true`**；新玩家/重置后才是 `false`。

## [1.0.0] - 2026-09-12（全套 UI 重建 · 第 1 批：通用底座 + 御前会议五屏）

> 立项依据：样板页 `M2CouncilSelect` 已定版 ⇒ 按界面指北的「从一个页面扩散到所有页面」
> 把 token / 组件 / 流程横铺到其余界面。扩散期纪律：**只替换内容与布局，
> 不引入新色、新按钮样式、新分隔线**（需要新组件先回样板页做成"第二套"）。

### Added — 自绘界面通用底座（三个新文件 + 一页 prefab）
- `src/UI/Gauntlet/M2LayerHost.cs`：把 M1/M2 用血的教训换来的"挂层/摘层"机械动作抽成**通用层控制器**
  （层序 500 / `SetInputRestrictions()` / 精灵类别显式加载且 try-catch / 摘层失败不拖垮游戏 / ESC 轮询）。
  存在理由：重建十来个界面时若各抄一遍，会长出"十套挂层写法"——正是本轮要消灭的不统一。
- `src/UI/Gauntlet/M2ChoiceRequest.cs`：通用选择界面的请求模型（项 Id / 标题 / 短提示 / 可选性 / 不可选原因 / 详情 + 单选多选 + 主次按钮文案 + 确认取消回调）。
  **把原生 `MultiSelectionInquiryData` 的全部语义装进来**，于是"列几项让玩家挑"的弹窗全都塌缩成"装配一次请求"。
- `src/UI/Gauntlet/M2ChoiceViewModel.cs` + `M2ChoiceScreen.cs` + `GUI/Prefabs/M2Choice.xml`：
  **7 槽位 × 4 绑定**（Name / Hint / Fill / Visible）+ 10 个全局绑定 + 分页（>7 项自动分页，左下一块分页牌匾）。
- `src/UI/Gauntlet/M2Ui.cs` + MCM 新开关「新版自绘界面」（默认开）：**原生实现全部保留作兜底**，
  实机出问题可在 MCM 一键回退对照，**不必重新构建部署**。

### Changed — 御前会议全线自绘（原生保留兜底）
- `PrivyCouncilUI`（议事单）、`FiefCouncilUI`（分城，两级）、`DefenseCouncilUI`（议协防）、
  `FiefExpediteUI`（催办分封）、`GovernmentUI`（议政体，两级）。
- **业务逻辑一字未改**，改的只是"装进 `InquiryElement`"→"装进 `M2ChoiceItem`"。
  两处必要的适配：① 第二级标识由"对象"改为**字符串**（`clan:<StringId>` 前缀承载家族选择）；
  ② 据点/城用 `StringId` 往返（`Settlement.All.FirstOrDefault`）。
- 新增本地化键 6 个：`privy_agenda_hint_line` / `privy_agenda_footnote`（议事单专用）、
  `ui_choice_hint_line` / `ui_choice_footnote`（**所有自绘选择界面共用**，中英各一份）。

### 口径（新增，勿改回去）
- **Token 的权威定义仍在样板页 `M2CouncilSelect.xml` 头部注释 ⑩⑫**；`M2Choice.xml` 是照抄，
  其头部注释写明"哪四条不许在本页特化"。
- 选中态**不引入新色**：靠「`✓ ` 前缀 + 行内胆由 `#FFF0DB` 降到 `#DCC69F`」两重表达；
  不可选态用同色 α0.4（透出面板底色 ⇒ 观感变灰）。运行时换色走 `Slot{n}Fill` 绑定到 `Widget.Color`
  （原生 `PowerLevelComparer.xml` / `BannerBuilderSigilLayerItem.xml` 同款写法，已实证可绑定）。
- 分页牌匾左缘取 x=110 而非内容列左边界 60：**避让左下包角**（包角足迹 96）。

### Changed — 决议选择**正式接入**（用户实测报告后补做，同批）
- **现象**（用户报告）：读档后**自动发起**的第一次会议仍是原生界面（截图）。
- **根因**：`UiPort.ShowCouncil` 是引擎触发会议的**唯一出口**（战况触发 / 读档补弹 / 御前会议「重议国是」都走它），
  此前它一律调原生六选一；自绘屏只能从议事单的**临时项**进入 ⇒ 正式流程根本没走新界面。
  这不是"读档特例"，是**全量会议都还没接**。
- **修法**：`RoundtableUI.ShowCouncil` 在 `M2Ui.Enabled` 时改为 `M2CouncilSelectScreen.Request`
  （过场 CG 与入参校验原样保留）；确认/退出仍走 `ProposeFromExternal` / `AbstainFromExternal`，
  与原生**共用同一条下游链路**。同时删除议事单里的「【M2 原型】决议选择（自绘）」临时项与 `Route("m2ui")` 分支
  （已冗余：走「重议国是」即得自绘屏）。
- ⚠ **连带修一处行为漂移（真机必看）**：原生 `MultiSelectionInquiryData` / `TextInquiryData` 都是**暂停游戏**的，
  而"挂一层"默认**不暂停** ⇒ 迁移后会变成"世界照常推进（AI 行动、季节流逝），玩家在决策时挨打"。
  已在 `M2LayerHost` 里显式暂停（记住开屏前的 `Campaign.TimeControlMode`、摘层时还原），
  并把 `M2CouncilSelectScreen` 也接到 `M2LayerHost`（它原先自带一套挂层代码 ⇒ 两套会各走各的）。

### Changed — 决议流程四屏 + 分封/协防四屏迁移（同批第二、三批）
- **决议流程**（`RoundtableUI`）：游说拉票（**多选**）/ 代价确认 / 点名据点 / 选远征国 四屏换成自绘。
  自绘路径下"一次收买/一个家族"用**字符串标识**承载（`clan:<StringId>` 等），
  `ConfirmLobby` 的入参由 `List<InquiryElement>` 改为 `List<string>`（原生路径用 `ToClanIds` 适配）。
  ⚠ 代价确认的长文案必须**压进三层**（会议头 2 行 / 信息行 1 行 / 详情带 ≈4 行，详情带高度由 prefab 定死）
  ⇒ 反对派只列前 4 家 + 计数，与原 sb 同口径但更紧。
- **分封与协防**：`FiefGrantUI`（分封决策）/ `FiefContestUI`（角逐，**多选**）/
  `DefenseRequestUI`（两步：批准驳回单选 + 抽兵领地多选）/ `FiefAuctionUI`（不参拍通知 + 军功贷款确认）。
- **通用组件的两处补强**（都是被真实需求逼出来的）：
  · `M2ChoiceRequest.ShowCancel`——纯"通知类"单按钮弹层（"知道了"）不该给第二个同义出口，
    置 false 即隐藏次按钮（ESC 仍等同取消）；
  · **分页**在 `FiefCouncilUI` 第二级（最多 8 位受封候选 + 3 个动作 = 11 项）首次真正用上，
    证明"固定 7 槽 + 分页"够用，不必上 `ListPanel`（后者在本机程序集上未验证）。

### Removed — 临时测试页与临时入口（正式接入完成后的收尾）
- 删除 `CouncilTest{Screen,ViewModel}.cs` + `CouncilTest.xml`（M1 连通性测试，`Request()` 早已无调用方）
  与 `M2MaterialTest{Screen,ViewModel}.cs` + `M2MaterialTest.xml`（材质/装饰选型墙，选型已定稿并回迁）；
  同步移除 `RoundtableSubModule` 的两处 tick 与议事单里的「【M2 测试】原生贴图候选墙」临时项、
  `Route("m2mat")` 分支，以及**游戏模块目录里对应的两个 prefab**（否则引擎仍会扫描到无 ViewModel 的页）。
- **仍保留的原始路径**：MCM「新版自绘界面」关闭时逐个回退原生弹窗（`UiPort` 双实现口径）——
  该开关是过渡期的对照手段，**原生实现暂不删除**（全量迁移稳定后再评估）。

### Added — **第二套组件：自绘数字键盘**（用户选定方案 2，2026-09-12 同轮收官）
- **动机**：Gauntlet **没有原生输入框 / ComboBox**（原版用 `TextInquiryData`），全量自绘后
  "替代支付点数"与"竞标出价"两处会露出原生小框。按扩散期纪律"新组件先回样板页做成第二套"，
  做成**通用组件**（`M2ChoiceRequest.NumberInput`），而不是在某一页悄悄特化。
- **形态**：`M2NumberInputSpec { Min, Max, Initial, UnitLabel, StepSmall, StepLarge, Preview, OnConfirm }`
  ＋ prefab 的 `M2NumberBlock`（1280×402，占选项行同一区域，二者二选一显示）：
  左区＝数值牌（金框 + 奶油内胆 + 大号数值 + 单位）＋范围提示＋四个档位键（-10 / -1 / +1 / +10）；
  右区＝3×4 数字键盘（1-9 / 退格 / 0 / 清空）。
  **零新增颜色、零新增按钮样式**——沿用金框 `#C9A063` + 内胆 `#FFF0DB` + 墨棕字 `#644644`。
- **两个刻意的口径**（改了会出 bug）：
  · `Preview` 必须是**纯函数**（每次按键都调它刷新详情带），有副作用的计算留在 `OnConfirm`
    —— 替代支付那条已核验 `ResolutionCost.ApplySubstitute` 只做算术、无副作用；
  · **「清空」回到下限而不是 0**：竞标出价的合法下限是"当前最高价 +1"，回 0 反而非法。
- **两处接入**：`RoundtableUI.ShowSubstituteInput`（「点」，0~上限，步长 ±1/±10）与
  `FiefAuctionUI.ShowBidding`（第纳尔，下限＝当前最高 +1，步长 ±100/±1000）。
  **至此 MOD 内不再有面向玩家的原生弹窗文本输入框**。
- ⚠ 文案避开 `⌫` 这类符号字形（简体中文映射到楷体，符号未必有字形 ⇒ 会显示成方框），改写成「退格」。

### Fixed — "返回重选档位"绕过自绘开关，退回旧界面（用户实测截图报告）
- **现象**：替代支付填了付不起的点数 → 提示"财力不足" → 紧接着弹出的是**原生六选一**。
- **根因**：所有"回到第一阶段"的路径（游说取消 / 代价确认取消 / 付不起退回 / 目标选择取消）
  都**直接调 `ShowProposalSelection`**——那是原生函数，于是绕过了 `M2Ui` 开关。
  自绘化只改了"入口"（`ShowCouncil`）与"各阶段"，漏改了"**回退到上一阶段**"这一类。
- **修法**：新增 `RoundtableUI.ReturnToProposalSelection(kingdom, state)` 作**唯一入口**
  （自绘开 ⇒ 清游说记录 + `M2CouncilSelectScreen.Request`；关 ⇒ 原样走 `ShowProposalSelection`），
  并把 **10 处**返回点全部改为经它中转；`ShowProposalSelection` 的注释上写明"调用方一律走统一入口"。
- **同类隐患排检**：把 `src/UI/` 下所有 `MBInformationManager.Show* / InformationManager.Show*`
  逐条核对了 21 处，确认其余全部位于各自方法的"自绘关闭"分支之后（唯二例外是过场 CG 与
  三条原生兜底路径本身）。**教训**：迁移一个流程时，除了"进入 + 各阶段"，
  必须显式清点"**回退 / 重来**"这类跨阶段跳转。
- **顺带修正一条误导文案**：替代支付失败的提示原为"请减少替代点数或改选更低档位"——
  方向片面（替代点数**加大**省影响力但更花钱、**减小**反之）。现先判"缺影响力还是缺第纳尔"
  再说怎么调。

### Verified
- 构建 **0 警告 0 错误**；`M2Choice.xml` 校验 `WELL_FORMED_OK`（画刷未找到项与本项目既有页面同源，属脚本在本目录下的已知噪声）。
- 部署：DLL **267776** B、`M2Choice.xml` **5859ED50…**，dev ↔ `Modules\CalradiaRoundtable\` **SHA256 逐位一致**（部署时无进程占用）。
- **待用户实机验收**：议事单/分城/协防/催办/政体五屏的开、关、选中、分页、ESC 与两个 MCM 开关对照。

## [1.0.0] - 2026-09-12（M2 材质定稿 + 四角包角五轮迭代 + 自建贴图路线证伪）

### Added — 视觉候选墙（临时调试页，用途随轮次改）
- 新增 `GUI/Prefabs/M2MaterialTest.xml` + `src/UI/Gauntlet/M2MaterialTestScreen.cs` + `M2MaterialTestViewModel.cs`：
  一页"候选墙"——把"原版大概没有现成资源、又不宜直接改正式界面去试"的东西一次性摆出来实机挑，选完再回迁。
  入口＝御前会议议事单临时项（**不进正式流程**）。三轮用途依次为：材质样条 → 自建贴图验证 → 原生贴图候选墙。
  做法沿用项目既有惯例（M1 起）：**先验证再铺开**。

### Changed — 面板材质定稿（取自样片墙 ④）
- **面板内胆**：`StdAssets\Popup\canvas` 染白（渲染偏深青灰、无质感）→ **奶油底 `#FFF0DB` + `StdAssets\flat_panel_texture` 染 `#644644` α0.5**，
  即用户选定的"羊皮纸内胆"，兑现 G6 定下的「铜金花纹框 + 羊皮纸内胆」。
- **会议头底带**：底色改**奶油降一档 `#E6D5B5`**。原因：内胆变浅后两者同色会"化"在一起；不引入新色相，只压明度
  （4 角色规范里"主要色同色相深浅变化"不算新色）。
- ⚠ **第一版把"纯色 + 花纹蒙版"做错了**：蒙版层写成 `Color="#C9A063FF"` **完全不透明**，把底色整块盖掉，
  "纯色 + 蒙版"名存实亡——看到的只是贴图本身。**正解：蒙版层必须半透明，alpha 即强度，底色才透得出来。**

### Changed — 四角包角 v1 → v5（五轮实机迭代，v5 定稿）
- v1：每角 3 件单色块（横条 + 竖条 + 24×24 角块），回迁自样片墙 ③-C。
- v2：加长加厚 + 外角切斜 → **两个错**：① 外角斜切把 v1 的方块"倒没了"；② 整体声明在按钮牌匾**之后**，右下角压住「提出此提案」。
- v3：修 z 序（整体移到按钮牌匾**之前**）+ 恢复 32×32 方块 + 倒角改到**臂的自由端** + 光源改**右上强 / 左下弱**。
- v5（定稿）：**改用原生贴图去锯齿**——
  - 棱面：3 条硬色带 → 底层方向性细分 + **`GradientDivider_9`**（中心亮、两边暗的**对称**渐变）覆盖层；
  - 端头：阶梯倒角 → **`SquareWRoundedCorners_9`**（实心纯色金 + 圆角）做圆头，圆角来自贴图 ⇒ 该处锯齿**从根上消除**；
  - 尺寸：臂厚 **18**（原 12）、端头 **26×26**（原 12×12，比臂厚大 8、两侧各溢出 4，用**负 Margin `-4`** 对称居中）；总足迹仍 96。
  - 为什么不用另一候选 `horizontal_gradient_divider_9`：它是"左亮右暗"的**单向**渐变，而四角是**镜像**布局
    ⇒ 用左边两角亮的是外侧、用右边两角亮的却是内侧，方向自相矛盾。对称渐变四角通用。

### Fixed — 会议头届次行被标题牌匾整行压掉（G1 引入的回归）
- `M2TitlePlaque` 的 `MarginTop` 98 → **76**。面板 820 高垂直居中 ⇒ 上沿 y=130；届次行在面板内 `MarginTop=16` ⇒ y=146；
  牌匾高 64 ⇒ 约束为 `MarginTop + 64 ≤ 146`（不压届次行）且底边 > 130（保持跨边覆盖）⇒ 取 76（跨过上沿 10px、届次行留 6px 余量）。
  原值 98 把会议头第一行「国名 · 届次 · 会期 · 触发原因」整行盖掉。**上下界推导已写进 prefab 注释**，避免再被改回去。

### Fixed — 配色"角色"错位两处（4 角色规范落地）
- **摘要行**（国情倾向 / 关键领主提案）字色：点缀金 `#C9A063` → **次要色 `#644644`**。
  原因：金压奶油底对比度不足；且点缀色本就不该承载信息（`代码规范.md` §十二·补之三 铁律 3"信息与装饰分离"）。
- **会议头底带边框**：补充色 `#8F9CAF`（蓝灰）→ **描金 `#B0894E`**。纯装饰框线不该用补充色（同一铁律"一色一角色"）。

### 结论 — 自建贴图路线**证伪**（重要，别再走）
- **动机**：装饰件用轴对齐实心矩形拼，硬边 + 阶梯倒角在非整数 UI 缩放下必然锯齿；几何拼件**无法抗锯齿**，只能靠贴图。
- **做法**：按本机解包样例（`Modules/Native/LauncherGUI/SpriteParts/`）在模块内建 `GUI/SpriteParts/ui_roundtable/`
  （PNG + `NineRegionSprite` 定义 + `Config.xml`），贴图由 `tools/gen_roundtable_sprites.py` 程序化生成（4× 超采样 ⇒ 抗锯齿）。
- **结果：不生效。** 四条证据（互相印证）：
  1. `UIResourceManager.LoadSpriteCategory("ui_roundtable")` **抛 `NullReferenceException`** ——
     该 API 对**未知类别名**不是返回 null 而是抛异常；不 try/catch 会打断整个 `Open()`，
     表现为"层加了又被摘掉、**页面根本打不开**"（本轮实测踩到，排查见日志 `[M2-样片] 打开失败：NullReferenceException`）。
  2. 引擎程序集里只有 `GUI/GauntletUI/` 与 `SpriteParts` / `SpriteSheets` 两个**路径属性**
     （`set_SpriteParts` + `RefreshSpriteData`），路径由游戏侧传入，模块插不上话。
  3. 全盘只有两处 `SpriteParts`：模块自己的 + `LauncherGUI`（**启动器专用，不是游戏 UI**）；
     **游戏自身 UI 图集不在磁盘上**（打包在资源包内）。
  4. 要让我们自己的散图生效，须走官方 `.tpac` 资源包打包工具链 —— **成本远超收益**。
- **产物已删除**（含生成器）；结论归档于本节与 `代码规范.md` §十二·补之四。
- **替代方案（已采用）**：**原生自带贴图**——边缘由 GPU 采样，天然抗锯齿。

### 部署
- 本轮只改 prefab 与文档，**DLL 无需重建**。
- 部署＝整模块同步（DLL + `GUI/` 全树 + 清单），逐项 SHA256 核对通过。

### Changed —— 设计语言统一 + 内容精简（用户："内容太杂、设计语言不够统一"）

**先做的客观清单**（不靠肉眼印象）：全文件字色**只有 3 种**、画刷**只有 6 种**、**零处显式 `FontSize`**。
⇒ 问题不在"颜色太多"，而在 **① 层级缺失**（会议头各行同画刷同字号、无主次）
与 **② 同一信息反复出现**（财力 / 代价各两处，★最优三处）。

**内容精简四条**（用户选定"四条全做"）：
1. 详情带删「（当前财力：…）」——会议头国力带已有一份。口径：**一条信息只出现一次**。
2. 政体说明（约 30 字）从会议头政体行移到**提示行首行**——它是背景说明，不是本次会议的数据。
3. ★最优**只保留卡片名**一处（原为卡名前缀 / 国情数值后缀 / 摘要行 三处）。
4. 卡内国情**去掉数值只留条**（条已表意），原位改放"国情段 ↔ 数值两列"的分组线。
⇒ 政体行由"数据 + 30 字说明"缩成一行数据；卡内 11 行 → 10 行。
VM 侧同步摘掉 `Card{n}FitValue`（6 属性 + 6 字段 + `SetCardContent` 的参数与六处赋值）——**无死绑定**。

**token 三条**（权威定义写在 `GUI/Prefabs/M2CouncilSelect.xml` 头部注释 ⑩，本节只留摘要，避免两处漂移）：
- **对齐**：会议头"文字列"恒为 **1280 宽居中** ⇒ x = 60..1340；国力带是绝对定位仪表组，
  改用 `HorizontalAlignment=Left`，使首项与行尾右缘**恰好落在这条列的两端**。卡片区独立成区块：39..1361。
- **颜色角色**：**一切信息走次要色 `#644644`**；点缀金只做框线；奶油三档管底色
  （面板 `#FFF0DB` ＞ 数据条轨道 `#E6D5B5` ＞ 底带 / 按钮牌匾 `#DCC69F`）。
  ⚠ **补充色 `#8F9CAF` 归零（全文件 0 处）**：用户指定的落点（★最优 / ✓达门槛）分别藏在
  "卡片名字符串"与"多行数值字符串"里，prefab 无法只给其中一个字符上色；
  要恢复强调色必须先拆控件（把 ★ 拆成 6 个独立 TextWidget）。
- **组件只有一套**：按钮 = 浅底金框 + 墨棕字（主次靠金线粗细与宽度，**不靠反色**）；
  数据条 = 轨道 `#E6D5B5` / 填充 `#644644` / 分格线 `#FFF0DB`；分隔线 = 2px 点缀金。

**连带修**：轨道由补充色改 `#E6D5B5` 后，会议头底带若仍是 `#E6D5B5`，会让三条国力条的
**轨道与底带同色而看不见**（"满格 100"的读数没了）⇒ 底带压到 `#DCC69F`（同色相，不引新色）。

### Fixed —— 用户批注轮（截图圈注六处）

1. **牌匾接管真标题**：牌匾（`@Title`）改显示届次行「国名 · 届次 · 会期 · 触发原因」
   （用户认定"这行才是真正的标题"）；随后**删除**会议头原第一行「卡拉迪亚圆桌会议 · 领主/君主提案」
   —— 旧 `M2SubTitle` 控件、VM 的 `SubTitle` 绑定、`Screen.BuildTitle()` 一并移除，
   并把为它让出的 24px 归还给下方各块（会议头 4 行 → 3 行）。
2. **牌匾下移**：`MarginTop` 76 → **98**，令"牌匾垂直中心 = 面板上沿 y=130"，骑在上沿线上、上下各露 32。
   ⚠ **本条推翻本文件上面的「届次行回归」修法**：那轮把 `98 → 76` 当成解法，**是错的方向**——
   正解是**牌匾按用户要求下移到 98、会议头各行下移让位**（GovLine 42 / HeaderRule 112 /
   IndicesRow 118 / Summary 150 / 底带 196-180 → 184-168 / BandRule 194 / CardRow 196）。
   硬约束「牌匾底边 = 162 ⇒ 会议头第一行必须排在面板内 y ≥ 32」已写进 prefab 的 `M2TitlePlaque` 注释。
3. **牌匾金色倒角边**：改为与右下主按钮**同构**的"外暗金 → 内亮金 → 深底"三段式
   （改前是"深底打底、亮金环叠在底上"，层级与按钮不同）。
4. **按钮牌匾左移**：`MarginRight` 30 → **60**，右缘落在 x=1340（与内容列右边界同一竖线）。
5. **基座降一级**：面板基座 / 内胆 `#FFF0DB` → `#E6D5B5`（用户："奶油色的基座太亮"）。
6. **卡名分隔线缩短**：由 `StretchToParent` 满宽 212 改固定 **140** 居中（六处一起）。

### Changed —— 定版轮（用户批注两处；此轮后定版）

1. **牌匾金色包边**：按用户"复用基座的包边实现方法"，**逐层照搬主面板那一套**——
   `720(#7A5C34) → 716(#7A5C34F2) → 712(#B0894EF2) → 708(#C9A063F2) → 704 内胆`，
   每层内缩 **4**（与主面板 1400/1396/1392/1388/1384 同比）⇒ 肉眼是一条 **16px 厚**的金色包边，
   最亮的一层紧贴内胆形成内高光。**内胆仍是 704×48，标题排版零影响**。
   ⚠ 层序必须"由大到小"（反过来大层会盖住小层、包边整条消失），已写进注释。
2. **包角方块改纯色**：四角的"角块"原为 4 个 16×16 象限拼 32×32（`#C9A063`/`#E0C48C`/
   `#7A5C34`/`#C9A063` 四色对角光），现合成 **1 个 32×32 纯色 `#C9A063` 方块**；
   每角件数 10 → 7。臂与端头圆头（原生贴图 `GradientDivider_9` / `SquareWRoundedCorners_9`）未动。

### 结论 —— M2 决议选择界面**定版**

- **部署**：prefab 127438 字节 + DLL 226816 字节，dev ↔ 游戏模块目录 **SHA256 逐位一致**（游戏/启动器未运行）。
- **验证**：`dotnet build -c Release` **0 警告 0 错误**；prefab 结构校验 `WELL_FORMED_OK`；
  `SubTitle` / `M2SubTitle` / `FitValue` / `#8F9CAF` 全文件**仅注释提及、0 处控件或绑定残留**。
- **未做（挂账）**：`M2-界面草稿.md §三` 的 A–E 五项（卡片选中态高亮、不可提交 / 付不起置灰、
  ★/✓ 强调色、会议头关闭按钮、操作带游说入口）；其中"强调色"依赖拆 ★ 控件。

## [1.0.0] - 2026-09-11（M2 配色定版 · 标题/按钮悬浮牌匾 · 渲染管线归档）

### Added — 配色与功能区块（五轮实机迭代定稿）
- **调色板定稿（用户供色）**：奶油 `#FFF0DB`（标题/详情）、冷蓝灰 `#8F9CAF`（会期/国力/摘要数据行）、墨棕 `#644644`（羊皮纸卡文字与面板基座族）、描金系（框线与发光带，外暗内亮）。
- **面板基座定稿**：`BlankWhiteSquare_9` 染 `#644644` 内芯 + 四圈同心 `rounded_frame_9` 金线（外圈暗 `#7A5C34` → 内圈亮 `#C9A063`）。
- **功能区块**：标题上移为面板上沿**悬浮牌匾**（跨边覆盖、图层高于外框）；两按钮移入右下**悬浮牌匾**（跨底边、按钮 240→190、牌匾挂面板局部坐标 `MarginTop 782`——相对定位，不受屏幕分辨率与换算误差影响）。
- 牌匾金框照主面板逻辑做**同心三层**（外暗内亮），标题牌匾补齐四圈与主面板一致。

### Fixed — 配色三轮不生效的根因链（反编译/实测归档，详见代码规范 §十二·补之二）
- 文字染色用错属性：`Brush.Color` 只染控件精灵/贴图层，`TextWidget` 无贴图故恒无效；**文字字色必须 `Brush.FontColor`**（直接覆盖、所见即所得）。
- 相乘染色数学：`Color`/`Brush.Color` 均与贴图相乘、只能往深里乘——深色贴图（`scrollable_field_9` 近纯黑）乘正红金丝雀仍是黑；给深色底换色必须垫可染色的白方块承担颜色。
- `!常量` 对 Color 属性疑似静默不解析（数字/画刷名有官方先例，颜色没有）——颜色一律字面量直写。
- 深色九宫格 `scrollable_field_9` 自带黑色半透明描边（"金框与底色之间黑圈"的来源），垫色方案禁止引入；`rounded_frame_glow_9` 光晕实测近乎隐形，发光改用多层同心 `rounded_frame_9` 金线确定性实现。

### 文档
- `代码规范.md` §十二·补之二新增**渲染管线速查**（文字/精灵/属性常量/层级命中/精灵类别五组规则）——下一阶段"蒙皮/材质与颜色调整"以此为准。

## [1.0.0] - 2026-09-11（M2 决议选择自绘原型 · 视觉与交互验收通过）

### Added — M2 决议选择原型（挂层模式，六卡同屏横向对比）
- 新增 `GUI/Prefabs/M2CouncilSelect.xml`、`src/UI/Gauntlet/M2CouncilSelectScreen.cs`（静态层控制器）、`M2CouncilSelectViewModel.cs`（7 全局 + 6×4 卡片绑定）。
- **架构定案：不推屏、往地图屏挂层**。`PushScreen` 会压得地图屏隔帧渲染，背景以 20-30Hz 闪烁（实测）；改为向 `ScreenManager.TopScreen`（地图屏）`AddLayer` / `RemoveLayer`。层序 **500**——压过地图名牌层（序 1 时名牌浮在 UI 上且可交互）与百科层 310。
- **卡片照抄原版王国决策卷轴**：`Kingdom.Voter.Tuple` 画刷（`SPKingdom\Decision\option`，自带悬停提亮 / 选中换图五态）。其精灵属 `ui_kingdom` 类别、按需加载，直接开层时贴图缺失——照抄原版 `GauntletKingdomScreen` 生命周期：开屏 `UIResourceManager.LoadSpriteCategory("ui_kingdom")`、关屏 `Unload()`；csproj 补 `TaleWorlds.TwoDimension` 引用。
- **面板**：`scrollable_field_9` 叠 6 层做不透明基座（alpha 累积，圆角不破坏）+ `rounded_frame_9` 染金圆角框 + `rounded_frame_glow_9` 外发光（用户定稿）。
- **数据口径全走引擎单一数据源**（`ResolutionCost` / `DraftGenerator`）；支持阈值三常量上移 `RoundtableUIConstants`；`RoundtableUI` 新增 `ProposeFromExternal` / `AbstainFromExternal` 交接点——选定档位后下一帧交回原生流程（游说 → 代价确认 → 落定），原生实现保留兜底。
- 入口：御前会议议事单临时项「【M2 原型】决议选择（自绘）」（视觉定稿后移除）；打开前补刷三角指数（调试入口绕过 `TriggerCouncil`，指数会停在 0）。

### Verified — 实机截图验收
- 六档同屏无滚动横向对比；整卡点选、详情带刷新、主按钮交回原生游说 / 代价确认全链通。
- 遮蔽：不透明基座遮住游戏画面；层序 500 后地图名牌不再浮在 UI 上、不可交互。
- 羊皮纸卷轴造型与选中提亮符合预期（用户定稿）。

### Fixed
- **地图点击穿透**：反编译 `MapScreen` 实证闸门为 `ScreenManager.FirstHitLayer == SceneLayer`（L1640）——全屏遮罩此前挂 `DoNotAcceptEvents`，空白处点击全部穿到地图；改为遮罩接受事件即堵住。`SetIsInTownManagement` 等旗标经反编译证实只是 UI 记账、不进点击路径，反射方案已撤除。
- **卡片文字糊版**：正文控件缺 `SuggestedHeight`（高度为 0、互相叠印）+ 长行自动折行；改手动拆行 + 显式高度。
- **三角指数全 0**：调试入口绕过 `TriggerCouncil` 不刷新指数，入口处补 `RefreshNationalIndices`。

## [1.0.0] - 2026-09-11（M1 自绘界面链路验证通过 · 移除临时测试入口）

### Verified — 自绘 Gauntlet 界面四项判定全部通过
- 触发御前会议议事单临时项后，实机读数确认链路全通：
  - 光标**不在**按钮上：`top=1 focus=1 mouse=0 hit=0 frm=0 me=0 hov=3`；
  - 光标**移到**关闭按钮上：`mouse=1 hit=1 frm=1 me=1`，`hov` 3 → **7**（`HoverBegin` 事件确实命中按钮控件）；
  - **点击后页面正常关闭** → `Command.Click` → `ExecuteClose` → `CloseRequested` → `PopScreen` 全链通。
- **根因定案**：第一轮"读数全绿却点不动"，真因是 prefab 事件传递——非交互容器未加 `DoNotAcceptEvents="true"`（参与命中测试、挡在按钮前），按钮未加 `DoNotPassEventsToChildren="true"`（铺满的 `TextWidget` 子控件吃掉了按下事件）。补齐这两条即通，与官方 prefab 写法一致。
- 无效读数确认剔除：`in`（`IsFocusedOnInput`）本界面恒 `0`，已证伪其语义（见 `代码规范.md` §十二）；`ord`（跨屏全局层序号）在本场景无意义。
- **技术真值已归档**：`代码规范.md` 新增 §十二「自绘界面（Gauntlet）规约」（prefab 位置与免注册 / 事件传递两条铁律 / 资源名不得编造 / 整模块部署 / 无效读数清单 / 焦点与输入细节）。

### Removed
- 御前会议议事单移除临时项「【测试】自绘界面连通性」（`PrivyCouncilUI.BuildAgenda` 与 `Route`），按 M1 既定计划"链路验证通过后移除"执行。
- **暂留**：`GUI/Prefabs/CouncilTest.xml`、`src/UI/Gauntlet/CouncilTestScreen.cs`、`CouncilTestViewModel.cs` —— 作 M2 首屏的可用模板（一屏遮罩 + 居中面板 + 绑定 + 命令回调的最小骨架已实测可跑）。**M2 首屏落地后一并删除**；在此期间 `CouncilTestScreen.Request()` 无调用方，属**已知保留**而非遗漏。
- 同步修正 `PrivyCouncilUI.BuildAgenda` 的陈旧文档注释（原写"目前两项"，实为五项）。

## [1.0.0] - 2026-09-11（公测首发）

> 对外版本号 **v1.0.0.0**（内部开发期用 1.1.x 编号）；本节汇总 2026-09-09 ~ 09-11 联调期的全部改动。
> 发布包：`release\CalradiaRoundtable_v1.0.0.0_20260911.zip`
> 内容：`SubModule.xml` + `README.txt` + `bin/Win64_Shipping_Client/{CalradiaRoundtable.dll,.pdb}`
> （不含 `.log`/`.bak`，无 `ModuleData`——`<Xmls>` 为空，引擎无需 XML）。
> 构建：`dotnet build -c Release`，0 警告 0 错误。**注意 `OutputPath` 不分配置**，Release 会覆盖 Debug 产物。

### Added — 自绘 UI（Gauntlet）基础设施 · M1 连通性验证（2026-09-11）

**背景**：原生问询弹窗（`MultiSelectionInquiry`）在"多档位选择"场景下必须滚动、且无法横向对比，决议选择尤其难用——因为**需要横向比较的信息被做成了纵向列表**。定策为自绘 Gauntlet 界面，**原生弹窗保留作兜底**，全量迁移完成后再移除（新旧并存由 `UiPort` 天然支持：只是同一个接口的两份实现）。

**M1 只做一件事：验证链路。** 在链路未验证前铺开写界面等于赌运气。

- 新增 `GUI/Prefabs/CouncilTest.xml`、`src/UI/Gauntlet/CouncilTestScreen.cs`、`CouncilTestViewModel.cs`：最小可判定的一屏（一屏遮罩 + 居中面板 + 文本 + 按钮），四项判定一次过：prefab 扫描 / `ScreenBase` 推屏 / 数据绑定 / 按钮回调。
- **技术真值（反射本机 v1.5.2 程序集确认，与部分网上文档不符）**：
  - prefab 放在 **模块根的 `GUI/Prefabs/`**（**不是** `ModuleData/`），且**无需在 `SubModule.xml` 注册**——官方 `Native`/`SandBox`/`SandBoxCore` 的 `<Xmls>` 里没有任何 GUI 条目，该目录是自动扫描的。按网上"注册 `GauntletPrefabs`"的做法会白折腾。
  - `GauntletLayer(string name, int localOrder, bool shouldClear)`（三参，无默认值）；`LoadMovie(string movieName, ViewModel dataSource)`，movieName 即 prefab **文件名**。
  - `ScreenBase` 为抽象类，`OnInitialize`/`OnFinalize` 是 `protected virtual`（须 `override`）；`ScreenManager.PushScreen(ScreenBase)`/`PopScreen()` 为静态方法。
  - 本机程序集里**没有** `ViewCreatorManager`，故直接 `new` 屏幕（`ScreenBase` 有无参构造），少一层依赖。
  - 资源名一律取自官方 prefab 实际用法：`Sprite="BlankWhiteSquare_9"`（官方最常用），`Brush` 用 `WideButton.Flat` / `Popup.Button.Text` / `Kingdom.DecisionTitleMedium.Text` / `Kingdom.DecisionParagraph.Text`——**资源名写错会静默不显示**，故不自行编造。
- **⚠️ 部署方式变更（重要）**：此前部署只同步 DLL；自绘界面起必须**整模块同步**（`SubModule.xml` + `ModuleData/` + `GUI/` + DLL），否则界面不会出现。README 部署章节已同步改写。
- 触发入口：御前会议议事单中的临时项「【测试】自绘界面连通性」，**链路验证通过后移除**。

### Added — 国家政体系统 + 私盟/派系落地（2026-09-11，重磅更新；DLL 211456）

**与 `StrategicCulture` 正交的新轴**：文化管"能不能/偏好怎么打"，**政体管"怎么议事、怎么执行"**。开局按王国固定，**君主可主动改革**，MCM 有总开关。

**四类政体与归属**：专制（西帝国·瓦兰迪亚·斯特吉亚）· 寡头（南帝国·阿塞莱）· 议院（北帝国）· 联邦（库赛特·巴旦尼亚·诺德）。
> 注：帝国三家**共用同一文化**，无法按文化区分，故 `GovernmentTypes.FixedTable` 按**王国 StringId** 映射；顺带补上了 `StrategicCultureFactory` 漏登记的 `nord`。

**决策层**
- **提案者自持支持度**随政体变（专制 130、寡头 120、议院 100、联邦 110）。
- **影响力幂次 α**：议院 `^0.3`（近一人一票）· 专制 `^0.8` · 联邦 `^1.0` · 寡头 `^1.4`（大族独大）。
- **私盟/同派加成**随政体变；**联邦专属：未结盟的"孤家寡人"支持度 ×0.5**（人脉就是权力）。
- **通过阈值**改由政体给出：专制 8 · 联邦 14 · 寡头 16 · 议院 20（`PassThreshold` 常量降为未启用时的默认）。
- **提案代价乘子**：专制 ×0.85 · 联邦 ×0.90 · 议院 ×1.00 · 寡头 ×1.15。

**执行层**：决议对 AI 军队的加成乘 `ArmyBoostScale`（专制 ×1.15 … 联邦 ×0.85）；宣战倾向加 `WarAppetiteDelta`（专制 +0.15、议院 −0.25，含下限钳位）；议和倾向加 `PeaceScoreDelta`（寡头 +150、议院 +100）。

**三角指数权重**：精神公式的三项权重随政体浮动并**重新归一化**（联邦更看本我、寡头/专制更看自我、议院更看超我），保证精神量级不随政体漂移。

**不忠/叛国**：不忠累积乘 `DisloyaltyScale`（专制 ×1.15、联邦 ×0.70）；叛国阈值加 `TreasonThresholdDelta`（专制 −1、联邦 +3，含下限钳位）。

**私盟 / 派系落地**（此前"看着没落地"的三条真因一并解决）
1. **持久化**：`Pacts`/`Factions`/政体写入**独立 key** `calradia_roundtable_social_v1`（新类型 `KingdomSocialSnapshot` + `ClanPactRecord`/`ClanFaction` 注册，**纯新增类型**）。此前三者均为运行期、**读档即清零**——私盟与派系是关系长期积累的产物，清零等于永远攒不出政治集团。
2. **结盟不再只靠随机**：新增 `RoundtableEngine.TryFormPacts` —— 关系 ≥30 的两家在**和平期主动结盟**；**联邦门槛降至 15**。玩家家族被卷入时给一行通知（此前玩家完全无感）。
3. **联邦放大**：盟友 ×1.40 / 同派 ×1.50（其余政体 1.10~1.30）。

**改革入口**：御前会议议事单新增「**议政体**」（**仅君主**，封臣不显示）。代价 = **200 影响力 + 50000 第纳尔**，并触发**一轮不忠震荡**（与统治家族关系为负者 +1.5，其余 +0.5）。政体存于 `KingdomState.Government`（**可空枚举**——"没改革过"与"改革成专制"必须可区分）。

## [1.0.0] - 2026-09-10 (御前会议议事单 · 协防双向代价 · 分封归王室)

### Fixed（2026-09-11 对话入口静默回归 + 自绘界面输入接通）

- **御前会议对话项：token 记错（09-10）→ 挂点记错 → 排到看不见的位置（09-11）**，三次同栽一处，现逐条实证定稿：
  - `lord_talk` 经 UTF-16 字面量扫描本机 v1.5.2 程序集核实，只作为 `turn_companion_to_lord_talk*` 的子串存在，**并非引擎对话节点**；挂它会被 `AddPlayerLine` **静默忽略**（不报错 / 不崩 / 无日志），功能无声消失。
  - `lord_start` 虽真实、实测命中，但它是对话**入口**节点——**挂它会把正常对话整个顶掉**（进对话后只剩本选项，原生"问点事 / 任务 / 交易 / 离开"全部不见）。**入口节点一律不得挂**。
  - `lord_pretalk` = 领主对话**主菜单枢纽**（实证：在 `StoryMode.dll` 中**仅出现 1 次**，且紧邻"话题分支台词"群，正是话题讲完后的**回跳目标**）。挂点定稿在此。
  - **优先级必须 > 100（改用 200）**：`ConversationManager.SortSentences` 的排序键是 `OrderByDescending(x => x.Priority)`（反射其排序 lambda 的 IL 实证：仅调用 `get_Priority`），即**优先级越大排得越靠前**。原先用默认 100 与原生选项同值，同值退化为"后加入的排最后"，本选项被挤到长列表**最底部、界面里看不见**——实测表现就是"对话里找不到召开选项，退出对话时反而弹出了议事单"（其实正是点到了最底下那一条）。改 200 后排在**首位**：一眼可见，且不覆盖任何原生选项。
  - 判定依据仍是条件日志里的 `token=`：若进对话后日志**无** `token=lord_pretalk` 行，才说明挂点不对（而非条件不满足）。
  - 同步更正 `代码规范.md` 该条规则为"token 名一律以字面量扫描 / 日志实测为准"。
- **自绘 Gauntlet 界面"鼠标可见但点不动"**：已排除两条
  1. `SetInputRestrictions(bool, InputUsageMask)` 的第二参是**限制（阻断）**语义——传 `InputUsageMask.All`(=7，MouseButtons|MouseWheels|Keyboardkeys) 等于把点击/滚轮/键盘**全挡在层外** → 已改为**无参** `SetInputRestrictions()`；
  2. 取焦点从 `OnInitialize` 移到 **`OnActivate`**（`OnDeactivate` 里 `IsFocusLayer=false` + `TryLoseFocus` 交还）。
  改完**仍然点不动**。部署 DLL 时间戳(7:47:12) 晚于全部源码(7:47:05)，已确认新代码在场，而日志里**没有任何**点击回调行 → 判定"点击根本没到达 ViewModel"。本轮不再猜，改为**装仪表**：
  - `OnFrameTick` 每秒一行 `[M1] tick isTop=? sameFocused=? focusedOnInput=? layerActive=? focusLayer=? leftPressed=?`——前三项定位焦点归属，`leftPressed`（全局输入）用于区分"点击压根没发生"与"点击发生了但没送到按钮"；
  - `OnInitialize/OnActivate/OnDeactivate/OnFinalize` 各加一行生命周期日志，确认回调链是否完整；
  - 加 **ESC 兜底退出**（走全局输入，不依赖层焦点），既保证一定能退出，也用来判定输入事件是否可达。
  `InputUsageMask` 在 `TaleWorlds.Library`（**非** `TaleWorlds.InputSystem`）。
- **⚠ 更正上一条的错误结论（同轮反射证伪，务必先读）**：上一轮断言"`SetInputRestrictions` 第二参是阻断语义，传 `InputUsageMask.All` 会把点击全挡在层外"——**错的**：
  - 该方法**不在 `ScreenLayer` 上**，而在 `TaleWorlds.ScreenSystem.InputRestrictions` 上；签名是 `SetInputRestrictions(bool isMouseVisible = true, InputUsageMask mask = All)`，IL 只做 `set_InputUsageMask` + `SetMouseVisibility`（另无分支）；
  - 故"**无参**"与"传 `(true, All)`"**完全等价**——两轮实测的输入限制状态本就一模一样，**它不是点击失效的原因**，不要再从这条线索改；
  - 枚举全貌：`Invalid=0 | MouseButtons=1 | MouseWheels=2 | Mouse=3 | Keyboardkeys=4 | All=7 | BlockEverythingWithoutHitTest=8`（末项供遮挡层用）。
  - 教训：**"参数语义"这种结论必须反射 IL 求证，不能靠记忆或类比**；本轮因此白跑一轮。
- **对话选项挂点纠正：`lord_pretalk` → `hero_main_options`**（用户报"选项被放在对话结束那一段"后查实）。
  - 用反射把 `TaleWorlds.CampaignSystem.CampaignBehaviors.LordConversationsCampaignBehavior.AddHeroGeneralConversations` 的 **IL `ldstr` 操作数按序解出来**，还原出真实的四元组 `lineId | 节点 | 下一节点 | 文本`。原生选项**全部**挂在 `hero_main_options` 下：
    `main_option_discussions_1`「我想加入你的军队」、`main_option_discussions_3`「有件事我想和你谈谈」(`{=lord_conversations_343}`)、`main_option_discussions_4`「我有个提议可免无谓流血」、`main_option_questions_1`「我想问点事」、`hero_give_issue`、`main_option_prisoner_interaction`、`clan_member_manage_troops/_inventory`、`player_is_leaving_neutral_or_friendly`「我现在得走了」(`{=9mBy0qNW}`)。
  - `lord_pretalk` 只是 NPC 台词 `hero_pretalk_2`「Is there anything else?」所在节点，其 `next` 指向 `hero_main_options` —— 挂错它，选项就落到"谈完收尾"那一段，与上述两条不同框。
  - **⚠ 方法论的坑：字面量在字符串堆里相邻 ≠ 调用顺序。** 本轮先按堆偏移相邻误判成 `main_option_discussions_2`，IL 里实为 `_3`。查对话节点/选项归属，**必须解 IL 的 ldstr 序列**，不能靠堆内相邻或文本搜索。
  - 副产品：定位中文串要先去 `Modules\*\ModuleData\Languages\CNs\std_*.xml` 拿 `id`，再据前缀判断真实定义程序集（`std_TaleWorlds_CampaignSystem` → 定义在 `bin\Win64_Shipping_Client\TaleWorlds.CampaignSystem.dll`，**不在 Modules 下**）。
  - 附带更正 `lord_start` 的旧结论：`AddPlayerLine` 语义上**不可能删除别人的选项**，旧记录的"挂 lord_start 后原生选项全部不见"更可能是"本选项 priority=200 排首位后被当成唯一项"，标记为存疑未复核。
- **鼠标输入诊断改"印在界面上"**（ESC 已实测可关，说明 `OnFrameTick` 与全局输入可达，坏的只是"点击到层"这一环）：`OnFrameTick` 每 0.25 秒把 `top/focus/in/mouse/hit/frm/me/ord/clk/f` 刷进 ViewModel，显示在面板底部。
  - 为什么放屏幕而不是日志：点击根本进不到 VM，日志注定是空的，只能翻文件猜；而**界面内容一定渲染得出来**（已实测）。
  - 各项对应真实开关（均为反射确认的 public 成员）：`top`=`ScreenManager.TopScreen`、`focus`=`FocusedLayer`、`in`=`ScreenLayer.IsFocusedOnInput()`、`mouse`=`_layer.Input.IsMouseButtonAllowed`（由 `ScreenLayer.ProcessEvents()` 依 `_usedInputs` 设置）、`hit`=`_layer.HitTest()`（`ScreenManager` 正靠它挑 `FirstHitLayer`）、`frm`=`IsHitThisFrame`、`me`=`Input.MouseOnMe`、`ord`=`ScreenOrderInLastFrame`、`clk`=全局左键计数、`f`=当前聚焦层名。
  - 坑：带参重载 `HitTest(System.Numerics.Vector2)` 的 `Vector2` 在未引用的 `System.Numerics.Vectors` 里，直接用会 **CS0012**；用**无参 `HitTest()`** 等价且零新依赖。

### Fixed（2026-09-11 全量代码审核后的修复批次）
**高（全修）**
- **分封原子性**：`FinalizeAuction` 改为「**先易主、成功后才扣款/落定/结算后果**」；易主失败则不落定、不扣款、不记不忠，留在待处置表重试——**杜绝"付了钱却没得到城"**。`GrantFree` 的调用方也改为**仅落定后才撤下**记录（原先失败也撤，城池归属被静默丢弃）。
- **叛国抄没死分支**：抄没判定从"越线那一帧"移到**每次结算后独立检查** `DisloyaltyScore >= ConfiscateThreshold(8)`——原先越线时分数远达不到 8，整条抄没永远不可达。
- **`RoundtableConstants` 真正接线**：日志名 3 处、MOD 名 3 处改用常量；删除与 `Localizer` 重复的 `Slogan/ModNameEn`（界面文案的文字源统一归 Localizer）。并修正其文档里"更名为同名"的残留断句。
- **MCM「允许用钱替代影响力」对玩家失效**：开关纳入 `MaxSubstituteInfluence` 统一拦截（玩家入口据此判据弹框），AI 与玩家口径一致。

**中（全修）**
- **军功贷款利息真正计息**：应还总额 = 本金 + 利息，按**游戏历法**（84 天/年）折算年数——原先 `InterestRate` 只写不读，界面/日志明示的"年利率 5%"从未收取。
- `GetClanProposal` **收敛到 `GetAvailableResolutions`**：君主不再提本国不可选的档（原先提了会被 `Adjudicate` 静默忽略且不收费，表现为"提了等于没提"）。
- `RoundtableObserver.OnDailyTick` **加异常兜底**（原与 Behavior 相反、全程无 try/catch）。
- `FiefContestUI` **进入即置位** `PlayerRequestAsked`，杜绝玩家一日未决被**每日重复弹窗**。
- 协防手动兵源 `contributors` **过滤 null**（provider 解析失败时会 NRE）。
- `RoundtableBehavior` 分封处理**按王国隔离异常**（抽出 `TickFiefAuctionsForKingdom`，原先一国出错中断其余所有王国）。
- **陈旧注释 4 处**：协防类文档（"花国库/繁荣度代价"→家族互助+民兵调动）、`GreedyKeepRatio` 死常量、`CalculateExpansionPressure`（4→按常量）、`MustTargetAdjacent`（"仅预留"→已生效）、`ReinforcementPatches` 与实现相反的注释、两条 MCM 文案（动员/影响力损耗**并非只作用于远征/大远征**，除建设外都收）。
- **重复常量收敛**：`MaxFiefsForBid = 5`（原 4 处各写一份）；新增 `GameDaysPerYear = 84`。

**低（清理）**
- 删除死代码：`DefenseCostMode` 枚举、`DefenseRequest.Approved`、空类 `WarObservePatch`、`RoundtableWarTracker.HasBaseline`、`ResolutionCost.CanSubstitute`/`Describe(MobilizationLevel)`、`RoundtableEngine.AreBloodFeud`、`FiefBidEntry.BidDay`、`RoundtableUIConstants` 5 个零引用常量、`Localizer` 6 组无调用 key。
- `ReinforcementPatches` 空封顶**越界防护**（`templates` 为空时直接返回，原先可能对空列表返回索引 0）。
- **MCM `Order` 去重**（通用组两个 2；战略落实组两个 7）。
- `RoundtableEngine` 治安/忠诚均值**逐元素判空**。

### Known Issues（2026-09-11 审核；**剩余未处理，均为低**）
- `StrategicCulture.KingdomId`/`DisplayName` 属性未被读取，但删除需同时改 8 国静态表的 16 处赋值，收益极低故暂留。
- UI 若干 `catch { }` 未补日志（`FiefGrantUI`/`RoundtableUI`/`FiefContestUI`/`DefenseRequestUI`）——属"弹窗失败静默"的既有取舍。
- `RoundtableEngine.GetOrCreateState(null)` 与 `BuildDiagnosticLine` 的 `Fiefs.Count` 仍无判空（有外层兜底）。
- `HarmonyPatches/WarObservePatch.cs` 已确认是空类，但该路径在工具工作区之外，无法自动删除——**请手动删除**。
- `BloodFeudRelation` 常量在 `AreBloodFeud` 删除后成为死常量，待一并清理。

### 旧 Known Issues（2026-09-11 全量代码审核，**未修**；详见 `项目报告.md` 审核清单）
- **高**：①`FiefAuctionEngine.FinalizeAuction` 扣款/后果与易主**不成事务**（中标者可能付了钱却没得到城）；②`StateManager` 叛国"抄没封地"分支**不可达**（死代码）；③`Core/RoundtableConstants.cs` 自称单一数据源却**全仓零引用**（MOD 名/日志名多处硬编码）；④MCM「允许用钱替代影响力」**对玩家路径无效**（半接线）。
- **中**：军功贷款"年利率 5%"从不计息；`GetClanProposal` 不看 `GetAvailableResolutions`（君主可能提不可用档而被静默忽略）；`RoundtableObserver` 每日 tick 无 try/catch；`FiefContestUI` 未决时每日重复弹窗；`GrantFree` 失败仍移除记录；协防手动兵源 null 风险；协防/分封/扩张压力的**陈旧注释**；"≥5 城不参拍"等常量 4 处重复。
- **低**：一批死代码（`DefenseCostMode` 枚举、空类 `WarObservePatch`、`ResolutionCost.CanSubstitute/Describe`、`RoundtableEngine.AreBloodFeud`、`RoundtableUIConstants` 5 常量、`Localizer` 6 组无调用 key 等）；MCM `Order` 重复；UI 若干 `catch { }` 无日志。
- **发布前必办**：`RoundtableSettings.VerboseLogging` 默认 `true`（联调期临时），须改回 `false`。

### Added
- **御前会议议事单（`UI/PrivyCouncilUI`，按用户定策重构）**：御前会议不再等于"重开圆桌会议"，而是**玩家过问国是的统一入口**——开会后先出议事单，由玩家挑本次议什么事，再进对应功能。议题**不在对话里选**（原「要求分配城市」对话项已删除）。当前四项：①重议国是（战略决议）②分配城池（君主处置 / 封臣申领，按身份自动切换）③议协防（君主主动调拨守备，仅君主）④催办分封（立刻推进城池归属，仅君主）。新增议题只需在 `PrivyCouncilUI.BuildAgenda` 加一项、在 `Route` 给出去处。
- **开会对象按身份区分**：统治者家族（君主）可找本国**任意家族族长**议事；封臣只能觐见**统治者家族的族长**。两者都要求对方是家族族长且同属本国。
- **主动协防（`UI/DefenseCouncilUI` + `DefenseRequestEngine.ProactiveReinforce`）**：君主先手为某城调拨守备，不必等敌军压境、由封臣张口求援才被动批驳。后果与批准一次协防请求相同。
- **催办分封（`UI/FiefExpediteUI` + `FiefAuctionEngine.Expedite`）**：把某座城的归属立刻推进——尚未定夺的现在定夺、竞标中的提前落槌、王室持有但未满申领期的先放行再受理。

### Changed
- **协防改为双向代价 + 地区化（按用户定策）**：⚠️ **已被下方「协防再次改制（家族互助 + 民兵调动）」取代**——"地区补兵（城+250/村+80）+ 被协防地区繁荣度 −150 + 二选一索取影响力/第纳尔"这套方案**已废弃**，现行为以"抽调民兵、按民兵计价、多家分摊、玩家点名出兵领地"为准。此处仅作历史留档，勿据此理解当前代码。（连带：`Models/DefenseCostMode` 枚举已无引用，属待清理死代码。）
  - 守备范围由"单个据点"扩为**地区**：被协防的城镇/城堡 **+ 其下辖村庄**一并补充民兵（城 +250 / 村 +80）。
  - **请求方付代价**：由拍板者在界面上二选一——索取影响力 150，或索取第纳尔 6000（付不起第纳尔自动回落到影响力）。
  - **被协防一方付代价**：被协防地区**繁荣度 −150**（下限 500，与动员代价同口径）。原"君主私人垫付 8000 第纳尔"已取消。
  - **AI 更审慎**：请求生成前先要求请求方付得起代价；`AutoApprove` 在"被协防地区繁荣度见底"或"请求方付不出"时直接不批。
- **协防：加冷却 + 触发收紧（2026-09-10，用户反馈"整天就在那忙着批协防"、"随便有个部队跑过去就要求协防"）**：
  - **冷却 7 天**：新增 `KingdomState.DefenseCooldowns`，键＝「**请求家族 | 据点 | 被请求家族**」，天数 `DefenseCooldownDays = 7`。同一家族就**同一地区**向**同一家**求援，7 天内只提一次——**批准或驳回都记**（问过一次就是问过了）。按**地区**而非家族全局计算：A 城告急不妨碍 B 城同时求援，但同一座城 7 天内只惊动同一家一次。冷却表与 `DefenseRequests` 同属**运行期、不进存档**（读档归零，至多多问一次，可接受）。
  - **触发收紧为"敌军团压境"**：`IsThreatened` 由"任意敌国领主部队在 35 内"改为**必须隶属军团**（`party.Army != null`）。战役里领主部队四处游弋是常态，散兵路过构不成威胁，**成建制的军团压境**才值得惊动国内调兵。`ThreatText` 同口径，文案改为"率**军团**逼近"。副作用：协防请求量大幅下降，被围城但未组成军团的围城方不再触发（可按需回退）。
- **和平期与战后倾向防御 / 建设**：新增 `DraftGenerator.IsDefensiveMood`——战后重整（`RoundtableReason.TargetLost`）或全境无战事时，家族提案与国情倾向**跳过全部进攻档**，候选只剩建设/防御。仅约束 AI 自动裁定，玩家在界面仍可自选进攻档备战。

### Fixed
- **分封"收归王室"被原版覆盖（用户报告"城市还是分给其他封臣"）**：原版的城池归属裁决是**异步的、晚于易主**的，会在 MOD 收归王室之后又把城判给某个封臣。新增 `FiefAuctionEngine.ReassertCrownOwnership`，在拍卖落槌前**每日把城拉回统治家族**（日志「被原版裁决分给 X，已拉回王室」）。
- **协防把高民兵据点压回 2000**：原 `Math.Min(现有 + 250, 2000)` 会把繁荣度高、民兵本就 >2000 的据点**反向压低**（实测敌我多座城镇/城堡齐刷刷"接近两千"）。改为**只增不减**，民兵的自然上限交回原版机制。
- **【设计澄清 + 修复】读档不必重开会；国情改为"读档时重算"而非持久化（2026-09-11 接手，用户定策）**：用户提出"存档纯洁已不可能，那就没必要每次读档都开会，可以把开会结果与国情一并持久化"。核实后确认**决议（开会结果）P4 起早已持久化**，真正缺的只有国情——但结论是**国情不该持久化**：
  - **国情是"世界的函数"**：三角指数由关系/金币/治安/交战数/忠诚/文化/治理算出，再被**已持久化的**国民度四项侵蚀。读档时世界并未变化，**重算得到的与存档时完全一致**；持久化反而会随天数陈旧。真正缺的只是"读档时别忘了算它"。
  - **顺带挖出一个更严重的 bug**：`ResolutionRestored` 的王国会**跳过整场会议**，于是连三角指数也没算 → **指数恒为 0** → `UpdateNationalSpirit` 据此算精神（`target = 50+(0−50)×2` → 夹为 0）→ **精神被算成 0**，把"精神低落"的全部后果（叛国阈值下浮到 60%、封臣不忠累积放大、厌战加速）**凭空触发**。日志中反复出现的 `精神 0` 正是它（不只是"未初始化"，而是"被跳过算"）。
  - **修法（拆分"开会"）**：把 `TriggerCouncil` 的第一步抽成独立的 `RoundtableEngine.RefreshNationalIndices(kingdom, state)`（算三角指数 + 补精神初始化）；读档首帧**对每个王国无条件先刷新国情**，再仅对"决议未恢复"的王国静默重开一次会议。
  - **📌 上一条的口径经用户指正后修正：国家精神改为持久化**。我最初把它与三角指数一并归为"世界函数、无需持久化"，**这是错的**——国家精神**有平滑记忆**（`old×0.85+target×0.15`）**且参与正反馈**（精神低 → 厌战加速 → 超我↓ → 精神更低），属**累积型**状态；读档归零会抹掉"势头"，使颓势可被反复读档洗白。**三角指数仍不持久化**（纯世界函数，重算即等价）。
    - 实现：**独立 key** `calradia_roundtable_spirit_v1`，存 `Dictionary<string,float>`（KingdomId → 精神）。之所以不塞进 `RoundtableSaveState`：那是**已注册**的存档类型，加字段按惯例得换 key，而换 key 会**一次性丢弃**玩家现有的国民度/决议/贷款/不忠记录。用新 key + 已注册的 `Dictionary<string,float>` 容器，**零存档格式改动、旧存档零影响**；旧存档无此 key ⇒ 空表 ⇒ 由初始化兜底。
    - 另加运行期标记 `KingdomState.NationalSpiritInitialized`，区分"读档恢复的真实 0（谷底）"与"尚未初始化的 0"——早先用 `NationalSpirit > 0f` 判"是否初始化"，会把真实谷底值误判并覆盖。
  - 效果：①决议已恢复 → **不再重开会**（真正实现"读档不开会"）；②国情一律有效，不再有"指数/精神为 0 的幽灵王国"；③**零持久化改动**（不动已注册存档类型、不换 key、不丢既有存档数据）。
- **【实机复验·修】精神值读档后归零，导致诊断误导 + 提案代价虚高（2026-09-11 接手）**：第二次复验日志中 `精神 0` **反复出现**（且总是与 `疲劳/敌意/透支/厌战` 五项同时归零 = 读档特征）。查明：
  - `NationalSpirit` **不在 `RoundtableSaveState`**（不持久化），读档后恒为 0，直到当日 `DailyUpdate` 才算出真值；而**读档后的第一场圆桌会议正好在这之前**。后果：①诊断行显示"精神 0"，把"读档首帧"误读成"国家精神崩溃"；②`ResolutionCost.DivergenceMultiplier` 在精神 0 时把逆势加价**放大到 2 倍**（amplify = 1+(1−0)），该场提案代价凭空虚高。
  - 修法：抽出 `ComputeSpiritTarget`（单一数据源）并新增 `StateManager.EnsureNationalSpiritInitialized(state)`；在 `RoundtableEngine.TriggerCouncil` **算完三角指数后立刻补初始化**。**不引入任何持久化改动**（避免重蹈"给已注册存档类型加字段"的覆辙）。
  - 顺带澄清：本次复验的精神均值被这些"读档 0"拉低到 48，**并非下行螺旋**——单国走势为 69→61→70→59→76→81→94→…→82，健康震荡。
- **【实机复验】"国情参与定档"此前是空转——补上第二条通道并下调通过阈值（2026-09-11 接手）**：实机日志显示「自我去地板」已生效（九国中六国由本我/超我领先，库赛特大远征契合 **0.412** 已是全场最高），但**远征/大远征仍为 0**。查明是**两道闸门**把国情选出的档位连杀：
  - **闸门一：支持度独裁**。`score = 国情契合 × 支持度`，而支持度跨度 **7~49（7 倍）**、契合仅 **0.25~0.41（1.6 倍）**，线性相乘下支持度完全支配结果（库赛特契合指向大远征 0.412 vs 骚扰 0.321，却因支持度 15.3 vs 49.4 落选）。
    - 修法：国情改为**指数**参与打分——以中性契合 1/3 为基准取幂 `(fit / ⅓)^k`，k 由 MCM「国情参与定档」映射（knob/50）。国情由此真正主导"定哪一档"，支持度退为"能否落地"的门槛。
    - **默认值演进 300(^6) → 200(^4，2026-09-11 用户定）**：^6 时结果被推向"最契合的那一档"，67 场实测中**大远征出现 3 次、而中间档「远征」被完全挤掉（0 次）**；降到 ^4 让中间档也有机会胜出。
    - 于是该旋钮现在**同时作用于两条通道**：①改变各家族的支持倾向（`NationalFitWeight`＝knob/100）②裁定打分的指数（`FitPower`＝knob/50）。**只调一条会被另一条抵消**——这正是上一版"调高却无效"的原因。
  - **闸门二：`PassThreshold` 静默枪毙高档位**。该阈值校验的是**原始支持度**，而高档位支持度天然偏低（愿意陪打大仗的家族本就是少数）。实测大远征支持度 15.3 ＜ 25 → 即便赢了打分也被判"议会分裂"、兜底为建设。
    - 修法：`PassThreshold` **25 → 12**（演进：50 → 25 → 12）。真正无人附议的草案（如巴旦尼亚支持度 10~11）仍会被否决退回建设，"议会分裂"语义未失。
- **【审核后续】以"战时决议 / 和平期备战"判据替代粗判，兼顾战后重定方针（2026-09-11 接手）**：上一版为堵住"备战决议每 3 天被误判为战线失效"，在 `IsResolutionTargetLost` 里加了"全境无战事一律 false"的**粗判**，副作用是把**战后正当的重定方针**也一并掐掉了（原设计：战争结束后应重开一次会议改回建设）。
  - 修法：给 `StrategicResolution` 增加运行期标记 **`TargetWasEnemy`**（"采用本决议时矛头是否已与我交战"）。`IsResolutionTargetLost` 改以它作判据：
    - `false`（和平期备战，矛头本就不是敌人）→ 不适用"战线失效"，**不重开会**（杜绝 3 天循环）；
    - `true`（战时决议）+ 目标已停战 → **照常重开一次**，恢复原设计行为。
  - 两个采用路径均写值：`GeneratePlayerResolution`（按实际 `IsAtWarWith` 判定）与 `Adjudicate`（自动裁定只认交战国，恒 true，显式写出以防两处漂移）。
  - ⚠️ **刻意不持久化**：`RoundtableSaveState` 是**已注册的存档类型**（`AddClassDefinition` 5 号），给它加字段可能让读档时后续字段错位——项目历史上正是踩过"类型定义不匹配 → 点'是'即卡死"。故该标记仅存活于运行期，读档后默认 `false`（视为备战）；若确为战后情形，由既有的**和平期兜底会议**（`RoundtableReason.Peacetime`）自然重定方针，属可接受的延迟自愈。
- **【审核发现】和平期备战决议无限期抽国力 + 日志与实扣漂移（2026-09-11 接手）**：由"恢复和平期进攻档"这一改动**连带引出**，审核时自查发现并修掉。
  - `StateManager.ApplyMobilizationCost` 原先**只看档位强度 `intensity`、不问是否真在交战**（`DailyUpdate` 里算出的 `atWar` 只传给了忠诚/冲动两个方法）。于是玩家在和平期定下的备战决议会**每日照扣繁荣/忠诚/治安/金币/影响力，且永不自动重置**——正是用户早先抱怨的"无战事还持续付进攻性动员代价"。
  - 修法：`ApplyMobilizationCost` 新增 `atWar` 闸门，**未与决议目标交战时一律不收**（备战不等于开战）。AI 不受影响（其和平期进攻档已被 `IsDefensiveMood` 挡住）。
  - **连带**：`RoundtableEngine` 的 `[动员代价]` 日志原先只要进攻档就播报，与新闸门不同口径——会报出一笔**实际并未扣除**的代价（"文案与实现漂移"）。已同步为：交战中播报代价；备战时播报"备战中（矛头 X 尚未交战），不产生每日动员代价"。
- **【回归】和平期再也选不了用兵目标（2026-09-11 接手，用户报告"之前决议以后可以选目标，现在选不了了"）**：根因是「假想敌死循环」修复的**副作用**，两处代码语义直接打架。
  - `DraftGenerator.IsFeasible` 原为 `!IsOffensive(level) || FindWeakestEnemy(...) != null`，依赖"假想敌"判定进攻档可行；而 2026-09-10 的死循环修复已让 `FindWeakestEnemy` **和平期返回 null** → **和平期所有进攻档被剪掉**：
    - ① `RoundtableUI.BuildProposalOptions` 用 `IsFeasible` 过滤选项 → 第一阶段根本看不到进攻档 → **进不了第二阶段"点名目标"**；
    - ② `GeneratePlayerResolution` 第 98 行 `if (!IsFeasible(...)) level = Build` → 玩家的进攻提案被**静默降级为建设**。
  - 而 `GetTargetCandidates` 恰恰**专门为和平期写了兜底**（"退化到所有其他王国"，注释明写"和平期决议是备战方向，也该有可点的目标"）——两者自相矛盾。
  - 修法：`IsFeasible` 改为"进攻档只要世上还有他国可作矛头候选即可提交"（**备战自由**，与蓝图 §一"MOD 不代行宣战"一致）。**AI 侧不受影响**——AI 的和平期收敛由 `IsDefensiveMood` 与 `Adjudicate` 的 `hasEnemy` 控制，均不经过本方法。
  - **连带防护（必须）**：恢复和平期进攻档后，`TargetKingdom` 会指向一个**尚未交战**的国家，`IsResolutionTargetLost` 的 `!IsAtWarWith(target)` 将恒为真 → 每 3 天重开一次会议，**正是当初被修掉的死循环**。故在 `IsResolutionTargetLost` 增加前置判断：**全境无战事时一律返回 false**（备战决议不算"战线失效"）。
- **AI 从不提远征 / 大远征 —— 定位到直接机制并修正（2026-09-11 接手）**：根因有**两条**，均已修。
  - **① 高档位被通过阈值卡死（直接机制）**：裁定分数 = `国情契合 × 支持度`，但两者跨度极不对称——实测**支持度 13~50（约 3 倍）**，**国情契合仅 0.30~0.39（约 30%）**。旧 `NationalFitWeight` 写死 `0.6`，使国情对支持度的影响只有 ±10%，于是支持度（实为"谁提案"）完全主导；高档位（远征 0.323 / 大远征 0.320）支持度恒在 13~20、**低于 `PassThreshold = 25`，被判"议会分裂"兜底为「建设」**。这就是 23 场会议里远征 / 大远征零出现的直接原因——**不是没人提，是提了也过不了阈值**。
    - 修法：新增 MCM「**国情参与定档**」（0-400，默认 **200**），`NationalFitWeight` 改由它控制。国情明确指向某档时，该档支持度足以越过阈值。设 0 ＝ 关闭（回到"势力最大那家的性格独断"）。
  - **② 自我指数系统性虚高（根因）**：`自我 = 0.40×经济 + 0.30×治安 + 0.30×扩张压力`，两个子项是"高地板"——
    - `EconomicMassReference` 500 万 → **1200 万**：实测仍有 **4 国经济卡在 100.0**（瓦兰迪亚/诺德/西帝国/阿塞莱），白送 `0.40×100 = 40` 分常数。
    - `SecurityWeight 0.30 → 0.20`、`ExpansionWeight 0.30 → 0.40`：**治安对各国近乎常数**（普遍 72~100，稳送约 25 分），信息量极低；而扩张压力（0~100，随敌国数跨满量程）才真正区分王国。把权重从"常数项"移给"变量项"。
    - 效果：自我不再恒为三项最高，超我主导的远征 / 大远征才可能成为国情最优档。
- **国家精神开局齐为 0（2026-09-10 依实机日志修正）**：`NationalSpirit` 初值 0，而 `UpdateNationalSpirit` 每日只做 `old*0.85 + target*0.15` 平滑——从 0 起步要**二十余天**才爬到应有水平，这期间"精神低落"的全部负面后果（叛国阈值下浮到 60%、不忠累积放大 ×2、厌战加速）照常生效。实测开局九国精神**全为 0**（日志 `精神 0`）。修法：**首次计算不做平滑**（`old <= 0` 时直接取 target）。
- **派系日志自指**：`RefreshFactionLeader` 在打日志**之前**执行，加入者若影响力最高会立刻当选首领，于是打出「X 加入以 X 为首的派系」。改为先记旧首领名，当选时另说"并凭影响力成为新首领"。
- **时间日志误导**：`[战况] 第91433天` 是 `CampaignTime` 的**绝对纪元天数**（÷84 天/年 ≈ 年号 1088），`[观测] 第6天` 是**会话计数**（每日 +1、读档清零）——两者都不是"战役已进行天数"。已分别改为「年Y 纪元第D天」与「会话第N天 年Y（纪元第D天）」。差值运算本就正确，无功能影响。

### Notes
- 编译 0 警告 0 错误，已部署至 `Modules\CalradiaRoundtable\bin\Win64_Shipping_Client\`（DLL 182784）。回退用同目录 `CalradiaRoundtable.dll.bak`（⑨ 之前的 17:04 旧版）。
- **族长性格占比可观测（2026-09-10，用户点名要这一项）**：`DraftGenerator.LogClanTraitProfile` 每次裁定打出两行——①各族"个人最优档"分布（如 `Build×6 Harass×3`）②权重样本（`家族名(本我/自我/超我)→最优档`）。用途是检验**族长性格到底拉不拉得开**：若各族权重都接近 (1/3,1/3,1/3)，则"没人提远征"源于**输入本身无差异**——此时调"AI 决策极端度"只是把一堆同样的人放大成另一堆同样的人，治标不治本。
- **裁定打分可观测（2026-09-10）**：`Adjudicate` 为每个候选档打一行 `[裁定] 某国 档位：契合 X 支持 Y → 分 Z`。此前只能猜"AI 为何从不提远征"，现在能看清究竟是**国情契合**输给建设、还是**贵族支持度**把高档位拖死。
- **当前部署（2026-09-10 末次）＝ DLL 195072**，已核验 dev 与游戏模块目录一致、源码无更新残留。较 182784 新增：决议代价与国情/国家精神联动（+MCM「逆势提案代价」）、国家精神离差放大、国民度进入会议诊断行、AI 决策离差放大（+MCM「AI 决策极端度」）、**协防冷却 7 天**、**协防触发收紧为"敌军团压境"**。**实测重点见 `项目报告.md` 顶部「当前部署与实测待验」。**
- 引擎层**不依赖 UI**：`FiefAuctionEngine.Expedite` 只处理 AI 分支，玩家君主的分封圆桌界面由 `FiefExpediteUI` 先行接管。

### Changed（AI 决策修正 · 2026-09-10 依据实机日志诊断）
- **A · 堵死「假想敌自触发」死循环**：`DraftGenerator.FindWeakestEnemy` 第三遍原为"全境和平 → 取任意他国最弱者作战略假想敌"。该假想敌会被 `RoundtableEngine.IsResolutionTargetLost` 误判为"战线失效"（双方本就没开战，`!IsAtWarWith` 恒为真），于是每过 `TargetLostCooldownDays`(3 天) 就重开一次「战后重整会议」→ 会上又指定假想敌 → **自触发死循环**。
  - 实测：69 场会议里 **31 场是「战后重整」**，其中 **30 场敌国为 0（97% 是假事件）**；库赛特在 7 分钟内连开 5 次（第 47/50/53/54/55 届），每次都是「骚扰→巴旦尼亚」，三角指数几乎冻住。
  - 修法：**和平期不再指定对外目标**（第三遍返回 `null`）。进攻档因无可指对象被 `IsFeasible` 判为不可行 → 回落建设/防御，循环从源头不可能发生。战争结束后的那一次重定方针**照常触发且只触发一次**（和平期拿不到新目标，不会复发）。
- **B2 · 国情真正参与定档**：`DraftGenerator.CalculateClanSupportForDraft` 在"家族性格契合度"之外，再乘一层**国情契合度**（`NationalAlignment`：归一化国情向量与该档画像的点积，以 1/3 为中性），强度 `NationalFitWeight = 0.6`。
  - 动机：旧行为下决议实由**势力最大的那一个家族的固定性格**决定，国情只影响支持度、不影响选哪一档。实测按国情算出的最优档是**大远征**，实际却定**骚扰**；69 场会议里远征／大远征／防御**一次都没出现过**。这正是 `代码规范 §六` 禁止的"界面说一套、底层做一套"。
- **C · 修数值饱和与超我权重**：
  - `EconomicMassReference` **50 万 → 500 万**：原值下所有王国的"经济"项一律饱和到 100，等于给每个王国的自我指数白送 `0.40×100 = 40` 分常数，各王国数值挤在窄带里、常年不变。
  - `WarsForFullPressure` **4 → 3**：1 个敌国由 25 分提到 33 分，战况更能体现在"自我"上。
  - 超我子项权重 **忠诚 0.45→0.40、文化 0.30→0.35**：实测忠诚 47~75、文化 87~100，文化既高且稳，加重它可抬起超我，让远征／大远征有机会胜出。
- **协防问询补全决策信息**：正文新增【威胁来源】（敌军所属国家＋领主＋距离，"谁、在哪、被谁威胁"），并把求援方由家族名细化到**族长姓名**。此前信息不足，批准/驳回都成了无脑按钮（用户反馈"协防感觉不大"）。新增 `DefenseRequestEngine.ThreatText`。
- **协防再次改制（2026-09-10，用户定策）——家族互助 + 民兵调动**：
  - **被请求方不再限王室**：早前误按"王室出兵"实现，等于把互助变成君主的恩赐。现为**王国内任一合格家族**（有钱 ≥2 万 / 有影响力 ≥100 / 领地安全且兵力充足：城池民兵 ≥400 且自家无遭威胁据点），取可调民兵最多的一家。`DefenseRequest` 新增 `ProviderClanId`。
  - **民兵改为"调动"而非"凭空造兵"**：自出兵家族城镇/城堡抽出多少，求援据点进驻多少（拆东墙补西墙，出兵方自己的城随之空虚）。旧实现凭空 +250 且连带属村 +80，副作用是"一旦敌方协防基本打不进去"。同时移除被协防地区繁荣度 −150 与治安/忠诚保底 70。
  - **按民兵计价**：1 民兵 = 10 第纳尔 = 1 影响力；请求方**混合支付**（先第纳尔、不足按 10:1 折影响力），第纳尔归出兵方。派出量 = `min(250, 请求方付得起, 出兵方有兵)`。
  - **分流**：被请求方是玩家家族 → 弹确认框；AI 之间 → 自动裁定，只在玩家所属王国给一行提示（避免全球数千条刷屏）。
  - **驳回代价**：关系 −10；不忠按关系的 5%（＝0.5）**仅当"本帮得上却拒绝"时才记**——无兵可出/对方付不起属"帮不了"，不记不忠（此类占绝大多数，故不会重演不忠雪崩）。新增 `AdjustRelation`。
- **协防需求量改为按据点规模计算 + 支持多家分摊（2026-09-10，用户定策）**：
  - 原先写死 250，与据点规模脱节（"大城与小堡一个价"说不通）。现由 `DefenseRequestEngine.RequiredMilitia` 算出：**城市 300 ＋ 每座属村 80；城堡 200 ＋ 每座属村 80**。例：城市「拉格塔」下辖 3 座村 → 540 名 → 折 5400 第纳尔，早期是笔咬牙的开支。
  - 实际派出量 = `min(需求量, 请求方付得起, 出兵方有兵)`；日志写明"需求 N 名 / 实到 M 名"。
  - **多家分摊**：先由被请求的本家出兵，不足再依次请国内其他合格家族补齐（可调民兵多者先上），各家按其出力分别收第纳尔。后期前线可演变为"一次请很多家一起来"。新增 `OtherProviders`。
  - 另确认：出兵方的抽兵顺序为**按民兵余量从多到少**（先抽兵最多的城，尽量少动几座），**确定性、非随机**；确实自出兵方城池扣除（`s.Militia -= take`）并加到求援据点。
- **出兵领地由玩家点名（2026-09-10，用户指出隐患）**：自动抽兵按民兵余量从多到少取，最先被抽干的往往是**前线要塞**（兵多者常在前线），等于自拆屏障。现批准协防后新增第二步「选定出兵领地」（`MultiSelectionInquiryData` 多选），**只在勾选范围内抽**，凑不满也不动其它领地；界面把遭威胁的领地标为 ⚠ 前线。新增 `DefenseRequestEngine.IsSettlementThreatened` / `DrawFromSettlements`，`Resolve` 增加可选 `sourceIds`。
- **御前会议对话项不再顶掉常规对话（2026-09-10）**：此前为"让玩家找得到"而同时挂了 `lord_talk` 与 `lord_start`。`lord_start` 是**对话入口节点**，在其上挂玩家选项会让**第一屏只剩本选项、覆盖原生对话选项**。现只保留 `lord_talk`（领主对话的**常规主菜单**），本选项与原生选项并列显示。教训已写入代码注释：**入口节点不应挂功能选项**。
- **决议代价与国情 / 国家精神联动（2026-09-10，用户定策）**：新增 `ResolutionCost.DivergenceMultiplier`——**逆着国情硬推更贵、顺势而为更便宜**，且国家精神越低这个反差越极端。
  - 乘子 = `1 +（中性契合度 1/3 − 该档契合度）× 强度(4) × 精神放大 × MCM强度`，夹在 **[0.5, 3.0]**（顺势最低半价，逆势最高三倍）。精神归零时放大到 2 倍，精神满值不放大。
  - 三处代价入口统一乘该系数（`BaseInfluenceCost` / `CalculateFinalCost` / `CalculateAICost`），AI 与玩家一视同仁——AI 也会因逆势太贵而收敛。第纳尔替代上限由 `BaseInfluenceCost` 派生，自动跟随。
  - 新增 MCM「逆势提案代价」（0-200，默认 100，0＝关闭回到固定价）。
  - 与 B2（国情参与定档）形成合力：不合国情 → **支持度低 + 更贵** 双重阻力；国民度从此有了玩家可直接感知的后果。
- **国家精神结束"中庸"（2026-09-10）**：`UpdateNationalSpirit` 改为**以 50 为中性放大离差 2 倍**（`SpiritSpreadFactor`），平滑由 0.90/0.10 改为 0.85/0.15。原因：三角指数常年落在 60~70，加权后精神稳在 65 上下、**永远高于 `LowSpiritThreshold(50)`**，"精神低落→叛国阈值下浮 / 不忠累积放大"整套从未真正启动过。放大后 65→80（昂扬）、40→20（倾颓）。
- **国民度进入会议诊断行（可观测性）**：`BuildDiagnosticLine` 补充 `精神 / 疲劳 / 敌意 / 透支 / 厌战` 五项。此前国民度在日志里完全不可见，无法判断决议代价为何变贵、精神是否低落。
- **AI 决策极端化：让 AI 敢提远征 / 大远征（2026-09-10，用户反馈"从没见过 AI 提议通过远征"）**：新增 `IndexWeights.Spread(factor)`——以等权 1/3 为中性**放大权重离差**。
  - **根因**：特质归一化后各族权重都挤在 (1/3,1/3,1/3) 附近，与**任何**草案画像的点积都 ≈ 1/3（全部打平），`score = 国情契合 × 支持度` 里的"国情契合"**实际不参与区分**，打分退化成只看支持度，argmax 恒被最安全的建设夺走；打平时又由遍历顺序取第一个（建设）。超我主导的远征 / 大远征因此永远出不了头。
  - 应用于**决策侧四处**：裁定打分的国情权重、家族提案、国情倾向、各家族支持度。**不用于 `NationalAlignment`**（它是给「逆势提案代价」定价的度量，须保持真实，否则与代价乘子强度重复叠加、双双顶到钳位）。
  - 新增 MCM「**AI 决策极端度**」(0-200，默认 100)：≤50＝×1 不放大（旧中庸行为）；100＝×2；200＝×4。
- **详细日志改为默认开启（联调期临时）**：`RoundtableSettings.VerboseLogging` 默认值 `false → true`。原因是用户反馈"每次开游戏都要手动开、很容易忘记"；且 `SettingsPersistence.Load()` 恢复的存档值会被 MCM 用默认值再覆盖一次，故只有改默认值才真正生效（盘上 `settings.txt` 亦已为 True）。
  - 🔴 **发布前必须改回 `false`**（并同步改回 `HintText` 里"默认开启"的措辞）——否则每个玩家的磁盘都会持续写 `council_debug.log`。代码内已加注释锁住。

## [1.1.0] - 2026-09-08 (卡拉迪亚圆桌会议 · 项目更名)
> 注：下方另有一个 `[1.1.0]`（2026-09-05 战况驱动重构），属公测重订**前**的内部预发布编号（内部线为 1.1.x，对外已统一重订为 1.0.0 公测）。本节为更名后的 1.1.0，编号沿用《修改变更案 — 卡拉迪亚圆桌会议 v1.1.0》。

### Changed
- **项目更名：国家战略评议会 → 卡拉迪亚圆桌会议（Calradia Roundtable）**，Slogan「桌上的决议，桌下的利益」。
  - 程序集 `StrategicCouncil.dll` → `CalradiaRoundtable.dll`；命名空间 `StrategicCouncil.*` → `CalradiaRoundtable.*`；`StrategicCouncil.csproj` → `CalradiaRoundtable.csproj`。
  - 类更名：`StrategicCouncilSubModule→RoundtableSubModule`、`CouncilEngine→RoundtableEngine`、`CouncilUI→RoundtableUI`、`CouncilDiagnostics→RoundtableDiagnostics`、`WarStateTracker→RoundtableWarTracker`、`StrategicCouncilSettings→RoundtableSettings`；未列入变更案的 `CouncilObserver`/`CouncilProposal`/`CouncilReason`/`CouncilSceneNotificationItem` 也统一为 `Roundtable*`，避免更名改一半。
  - `SubModule.xml`：`<Id>` 由 `StrategicCouncil` 改为 `CalradiaRoundtable`（目录名与 Id 必须一致，否则依赖解析错位），显示名改为「卡拉迪亚圆桌会议」（模块名与子模块名两处）。
  - 文案全仓扫尾：玩家可见文案「国家战略评议会→卡拉迪亚圆桌会议」「评议会→圆桌会议」「国策→决议」，新增 `roundtable_slogan`（中英双语）。共改写 21 个文件，残留 `评议会`/`国策`/`StrategicCouncil` **均为 0**（名称现集中由 `RoundtableConstants` 提供，下次更名只改一处）。

### Added
- **用钱替代影响力（变更案 §3，P1）**：新增 `Core/ResolutionCost` 作为代价**单一数据源**。提案代价由旧的「起手 100 + 反对派影响力 × 对冲比例」改为**按档位固定值**——建设/防御 0、骚扰 30、袭击 50、远征 80、大远征 150；其中远征可将 50%、大远征可将 100% 改用第纳尔支付（默认 1000 第纳尔 = 1 影响力）。AI 是否用钱由 `ShouldAISubstituteWithGold` 判定（富族优先用钱）。相应地：`DraftGenerator.CalculateProposalCost` 与 `ProposalBaseCost` 已移除（`GetOpposingClans` 保留，仅用于提示"谁反对"）；MCM 的「提案影响力对冲比例」「决断影响力代价」两个旋钮作废，替换为「提案影响力强度」（0-200 整体缩放）、「允许用钱替代影响力」（开关）、「影响力兑金比率」（100-10000，默认 1000）。扣第纳尔走 `Hero.ChangeHeroGold`（`Clan.Gold` 只读，直接写编译不过）。
- **国家行为规则差异化（变更案 §5，P1 余项）**：新增 `Core/StrategicCulture` + `StrategicCultureFactory`，为 8 个王国配置独特战略行为（库赛特秋掠见好就收、巴旦尼亚不主动挑事、西帝国大军团极难议和、阿塞莱最容易罢手等）。按「只加权不强制」落地：①约束可选决议档位（`DraftGenerator.GetAvailableResolutions`，已接入 `Adjudicate`）；②加权原生 AI 的宣战评分（`WarAppetiteWeight`）与议和评分（`PeaceWeight`）。**`MaxWarDurationDays` 到期不强制撤退、也不强制停战**——仅让议和倾向按每天 +2 温和上升，维持「不代行外交决策」原则（代码规范 §五）。未配置国家返回中立默认，行为与接入前完全一致。**全部字段均已接线，无占位**：`ArmySizeMultiplier`→`MobilizationPatches.PartySizeLimitPatch`（军团规模）；`DisloyaltyAccumulationRate`→`StateManager` 不忠累积；`PreferredTargetType`→`RoundtableEngine.GetResolutionTargetBoost`（偏好类型 ×1.25）与 `GetTargetCandidates` 候选排序；`MustTargetAdjacent`→`GetTargetCandidates`/`GetTargetKingdomCandidates`（以两国据点最近距离近似"接壤"，阈值 120，**过滤后为空则放弃约束**）；`MinFiefsToPeace`→`DiplomacyPatches` 议和惩罚（以"境内异文化据点数"近似已攻下城数，当前 8 国均为 0，故不改变行为）。
- **分封圆桌（变更案 §2，P2）**：攻下城池后第 3 天召开分封竞标，各家族以第纳尔竞标城池归属；战功前三但财力不足者可申请军功贷款（年利率 5%、期限 2 年、按季还款，逾期加重不忠）；分封结果反作用于不忠值（战功第一未获城 +3、战功二三名 +1、未参战却拍得 +2）。新增 `Models/FiefAuction.cs`（三个模型，挂 `KingdomState.ActiveAuctions`/`ActiveLoans`）、`Core/FiefAuctionEngine`（排期/出价/贷款/结算/还款/不忠联动）、`Core/AuctionAI`（变更案 §2.3 的 8 条出价规则）、`UI/FiefAuctionUI`（出价与贷款界面）。实现取舍：①触发沿用**每日 diff** 而非原生事件（`ChangeOwnerOfSettlementAction` 事件签名随版本变动，diff 已在战况追踪上验证）；②出价界面用 `TextInquiryData`（`InquiryData` 只有按钮、不支持输入）；③**玩家缺席不代其出价**，只弹一次；④读档首帧只重建快照、不排期，避免把历史易主当作今日战果（代价：未结算竞标丢失，属存档纯洁的已知取舍）；⑤战功排名当前用家族影响力近似（精确战功需挂战斗事件，后续可换）。
- **国民度（战略疲劳）系统（变更案 §四，P2 余项）**：`KingdomState` 新增四项指标（战争疲劳 / 外交敌意 / 财政透支 / 民众厌战，0-100），由 `StateManager.UpdateNationalFatigue` 每日累积与衰减——战争每日 +0.022 疲劳、高烈度额外叠加、财政透支在远征+时累积、民众厌战随战争时长加速；外交敌意随"新开战 / 烧村"累加、按日 0.999 缓退。累积速率由新 MCM「国民度累积速度」（0-200，默认 100）整体缩放，自然衰减不受其影响。四项指标经 `RoundtableEngine.CalculateIdIndex/EgoIndex/SuperEgoIndex` 回灌三角指数（外交敌意侵蚀本我、财政透支侵蚀自我、民众厌战侵蚀超我），使长期战争产生真实政治代价（变更案 Fixed：AI 不再年年选骚扰）。外交敌意的"新开战"侦测用按王国缓存的交战国数（`WarCountCache`，开局随战局清缓存防误判）。
- **游说拉票机制（变更案 §3，P3）**：圆桌会议定档后、付费落定前新增「游说拉票」步骤——玩家可花第纳尔把其他家族的票拉到自己这边。每票消耗 `ResolutionCost.LobbyGoldCost`（默认 20000 第纳尔 ＝ 20 影响力 ×「影响力兑金比率」，100% 可替代，MCM「游说单票影响力」可调），在裁定里把被游说家族对该档支持度拉满（等同押上影响力附议），经 `DraftGenerator.GeneratePlayerResolution/GenerateResolutionWithPlayerProposal` 的 `lobbiedClans` 参数参与加权投票、提升 `PassedScore`。已支持本档（支持度 ≥ 50）的家族不列入可游说对象；多选、可跳过，合并进提案代价一并付费；落定日志输出支持/反对拆解并给被游说者标「已游说✓」（变更案 §6.3）。游说状态为短期、不持久化（每次重开会议清空），与「存档纯洁」一致；封臣提案同样可游说、把票拉向自己的提案。
- **选择性持久化（变更案 §7.1，P4）**：放弃「存档完全纯洁」旧原则，改为挑关键状态持久化，存档 key 用全新的 `calradia_roundtable_states_v1`（换名而非复用旧 `council_states`，彻底断开与旧雷数据的关联）。**持久化**：国民度四项、当前决议（含大远征计时起点 `StartDay`）、开会计时 `CouncilDay`、军功贷款、家族不忠记录；**不持久化**：进行中的竞标 `ActiveAuctions`、战线偏好、短期游说状态、UI 状态。落盘一律经由扁平 DTO `Models/RoundtableSaveState.cs`（只含 `float/int/string` 与两个简单 `List`，对象引用降级为 StringId、读档时再解析），**不把 `KingdomState` 整体交给存档系统**——它混装 `List<Kingdom>`、`Dictionary<string, FiefAuctionState>` 等成员，容器稍有遗漏即重演读档死循环。`RoundtableSaveDefiner` 已补齐 `RoundtableSaveState`(5) / `RoundtableLoanSnapshot`(6) 及二者容器的注册。
- **分封流程重构（2026-09-08，用户定策）**：攻下的城池不再一律竞标，改为**先硬性收归王室**，第 3 天召开分封圆桌决定处置方式（新增 `FiefGrantMode` 枚举、`UI/FiefGrantUI`；`ScheduleAuction` → `ScheduleFiefDistribution`）：
  - **免费分封**：荣誉/慷慨型君主（超我 ≥ 自我）论功行赏，无偿分给战功第一（无战功数据时退回"影响力最大者"口径）；
  - **拍卖**：贪婪型君主（自我 > 超我）挂出竞标、价高者得（沿用原 AuctionAI 与军功贷款）；
  - **君主留下**：极度自我（自我 ≥ 超我 × 1.4）先独吞，此后封臣可按性格（自我主导）申领，由君主按关系（≥10）或影响力（≥君主的 80%）定夺，驳回记 1 点不忠（只处理一次，避免刷爆）；
  - **玩家是君主时弹 UI** 由玩家拍板：免费分给谁 / 拍卖 / 自己留下 / 稍后决定，**不代玩家决策**。
  - 同时修正：分封只针对城镇/城堡，不再把村庄当封地分掉（村庄在 Bannerlord 中非独立封地）。
  - **治本：修正贵族性格权重的量纲不对等（2026-09-09）**：`RoundtableEngine.GetClanTraitWeights` 中"超我"是 Honor/Mercy/Generosity **三项平均**、"自我"只有 Calculating **一项**；n 项平均的标准差仅为单项的 1/√n，导致超我被系统性拉回中心 0.5、`Ego > Super` 成为常态。影响面：①分封"慷慨型君主免费分封"从不触发；②`AuctionAI` 的"荣誉 vs 狡诈"判定几乎全落狡诈一侧；③草案评分系统性偏向自我/本我主导的建设/防御/骚扰，压低超我主导的远征/大远征——即"AI 年年选骚扰"的深层成因之一。修法：按 **√3 放大超我离差**以补偿 1/√n 的稀释，再 clamp 回 [0,1]，三维度重回可比量纲。⚠️ **这是全局性改动，AI 的草案倾向与出价性格都会变化，需重新观察平衡。**
  - **分封角逐与利益交换（2026-09-09 新增，用户定策）**：一座城不是只有一个人来申领——**利益是要争取的**，所有想要它的封臣都是竞争者。新增 `FiefContestant` 与 `UI/FiefContestUI`：
    - **角逐**：竞争者按"影响力 + 战功第一加成"排出领跑者，最多 5 人；
    - **利益交换**：狡诈型（自我主导）**给钱就退**（收买价 = 评估价 × 0.6）；荣誉型（超我主导）**不吃收买**，但与领跑者关系 ≥30 会主动让位（人情）。交换在 AI 之间自动进行并留痕；
    - **玩家双向参与**：可花钱收买对手退出，也可能被领跑者收买、自行决定拿不拿钱让位；
    - **综合角逐会议 UI**：一屏列出所有竞争者及其态度（可被收买 N / 坚持不让（荣誉型）/ 已退出（原因））与你能发起的全部交易，可多选，或不介入交给 AI 争；
    - **君主定夺**：在剩余竞争者中按"竞争力 + 与君主关系 ×2"选定；无人竞争时退回战功第一。
    - 取代了原先单向的申领流程（`UI/FiefRequestUI` 已删除）。
  - **政治生活扩展（2026-09-09，用户勾选纳入）**：
  - ①**世仇/仇恨接线**：蓝图 §4.2 的 `Clan.Hatreds`/`Clan.Rivalries` **在 1.5.2 的 Clan 上并不存在**（那是 Warband 概念，照搬会编译不过），故改用族长关系值推导（≤-20 仇敌、≤-50 世仇）。接入三处：私人行为优先挑仇家地盘；分封角逐中死对头给钱也不让位；投票时提案者的仇敌支持度 ×0.6。
  - ②**国家精神健康度落地**：此前 `NationalSpirit` 只计算与广播、**不作用于任何判定**。现接入：精神<50 时叛国阈值下浮（最低 60%）、不忠**累积**放大 1.0~2.0 倍（只放大上升、不放大回落）、民众厌战同步加速。
  - ③**私盟影响投票**：新增 `ClanPactRecord`（谁与谁、起始日、有效期 60 天）。此前私盟只广播事件、不留痕，"结了盟"对政治毫无影响；现盟友在裁定中支持度 ×1.25。
  - ④**支持名单前置**：第 1 步选项悬浮提示增加「支持：A、B / 反对：C、D」（变更案 §6.3）。
  - ⑤**替代支付自由输入**（变更案 §6.1 第 2 步）：允许替代的档位不再按固定比例自动替代，改为 `TextInquiryData` 让玩家自选替代多少点影响力（0 ~ `MaxSubstituteInfluence`）；新增 `ResolutionCost.BaseInfluenceCost` / `MaxSubstituteInfluence` / `ApplySubstitute`。
  - ⑥**叛国的实际后果**：不忠 ≥8 时君主剥夺其一处封地、收归王室（可与分封圆桌衔接）；剥夺后不忠回落 3 点（既是惩罚也是冷却）。此前不忠"只记一行日志"、政治上毫无代价。
  - ⑦**家族派系（政治集团）**：若干家族因共同利益抱团成派（`ClanFaction`：领袖 / 成员 / 成立日），挂 `KingdomState.Factions`，由 `RoundtableEngine.UpdateFactions` 每日检视。形成：关系 ≥40 且无派的家族结派（影响力最高者为领袖，上限 4 人）；**瓦解**：领袖覆灭或成员与领袖关系 <15 即退出，退出后不足 2 人则派系解散（均有日志）。接线：同派在投票中支持度 ×1.3（强于私盟 1.25，见 `DraftGenerator.BuildClanSupport`），在分封角逐中主动让位给派内领跑者（见 `FiefAuctionEngine.ResolveContest`）。无专门 UI，经日志体现。
  - ⑧**御前会议（玩家主动召集）**：玩家与本国任意领主（家族领袖）交谈时，对话出现「召开御前会议」选项，主动重开圆桌会议（重新议事、随时改换战略），复用圆桌会议全套 UI（`TriggerCouncil(kingdom, Manual, …)`）。为避免对话与问询同帧互相吞噬，对话结尾 `ConversationManager.EndConversation()`，实际开会延后到下一帧由 `RoundtableEngine.ProcessPendingManualCouncil` 落地。新增 `RoundtableReason.Manual`、本地化 `term_manual`/`privycouncil_option`。
  - ⑨**协防请求（2026-09-09）**：封臣（或 AI 家族）据点遭敌威胁时，向君主请求协防。每日由 `DefenseRequestEngine.UpdateDefenseRequests` 检视本国各封臣城镇/城堡：遭敌国领主部队逼近（或围城，围城方即贴在据点上被距离判定直接捕获）且其领主尚无未裁决请求时，生成 `DefenseRequest`（挂 `KingdomState.DefenseRequests`，运行期状态、不进存档）。玩家为君主 → `DefenseRequestUI` 弹问询（批准/驳回，沿用 FiefGrantUI「挂起下一帧」范式，绝不代玩家决断，选「稍后再议」次日会再追问）；AI 为君主 → 按与请求方关系及国库自动裁定。批准效果：据点补民兵 + 治安/忠诚保底、国库垫付 8000 第纳尔（君主领袖 `ChangeHeroGold`）、请求方不忠略降；驳回：请求方不忠微升。威胁解除的请求自动作罢，不触发效果。新增 `Models/DefenseRequest`、`Core/DefenseRequestEngine`、`UI/DefenseRequestUI` 与本地化 `defense_request_*`；挂接点在 `StateManager.DailyUpdate` 与 `RoundtableSubModule.OnApplicationTick`。
- **封臣玩家可主动申领领地（2026-09-09）**：君主"留下"的城在持有期满后进入可申领状态；若玩家是该国封臣，**先弹 UI 问玩家**——「提出申领」/「放弃（让其他封臣去争）」，玩家放弃才轮到 AI 封臣。界面明示与君主的关系与获批门槛（如"关系 33，获批需 40，可能被驳回并招致不满"），审批口径与 AI 封臣完全一致，且**只问一次**。新增 `UI/FiefRequestUI`、`FiefAuctionEngine.ProcessPlayerRequest`。
  - **分封给玩家时补游戏内提示**：城"莫名其妙多出来"最令人困惑，现会提示「XX 将「Y」赐予你的家族（论功行赏 / 批准了你家族的申领）」。
  - **分封逻辑修正（2026-09-09 实测）**：①**"免费分封"一次都没触发过**——判定用 `GetClanTraitWeights`，其中"超我"是 Honor/Mercy/Generosity **三项平均**、"自我"只有 Calculating **一项**，量纲不对等使 `Ego > Super` 成为常态，君主从不主动论功行赏（日志里所有"免费分给"其实都是封臣申领获批）。改为直接读 `Generosity`/`Calculating` 特质（新增 `RoundtableEngine.RulerGrantPreference`）。②**申领几乎必过**——关系门槛固定 10 太低，实测 33/37/100 全部通过、驳回从未发生，"以国王意见为准"形同虚设；改为按君主慷慨度分档（20/40/60），影响力门槛 0.8→1.2 倍君主。③**"留下"形同虚设**——君主决定留下后当天就被申领走（实测 2 分钟）；改为至少持有 10 天才接受申领。④申领排序改为**战功第一优先**（论功行赏），不再单纯按影响力。
- `Core/RoundtableConstants.cs`：MOD 名 / Slogan / 日志文件名**单一数据源**。
- `UI/RoundtableUIConstants.cs`：代价、支持、反对前缀与「已游说✓」等结构性文案常量，为 P1（用钱替代影响力）与 P3（游说）预留，避免同一分隔符在三处界面各写一份。

### Notes
- 编译通过（0 警告 0 错误），已部署到 `Modules\CalradiaRoundtable`；旧模块目录已**移出** `Modules\`（移至 `D:\temp\StrategicCouncil_module_retired_*`，可回滚，非删除）。
- **破坏性变更**：①Module Id 变更 → 老存档不再识别本 MOD，需新开档；②MCM 设置 `Id` 变更 → 玩家已保存设置重置；③已分发的 `StrategicCouncil_v1.0.0_beta.zip` 作废，需按新名重新封包。
- **P0 更名踩坑（2026-09-08 修复）**：`SubModule.xml` 的 `<Name>` 曾随更名改为中文「卡拉迪亚圆桌会议」，导致**启动器 MOD 列表读不出该模块名**（该项空白）。启动器直接读本字段且不接受非 ASCII，**已改回 ASCII `Calradia Roundtable`**（子模块 `<Name>` 同步改为 `CalradiaRoundtable`）。中文名改由游戏内呈现（`Localizer` 的 "loaded" 提示等）。已在 XML 内加注释锁住，**勿再改回中文**。
- **P4 前置待办（重要）→ 已办结**：`KingdomState.PreferredTargets` 原为 `List<Kingdom>` 且**未注册容器定义**（v1.1.2 反序列化死循环卡死的元凶），现已改为 `PreferredTargetIds`（`List<string>`，存 StringId），经 `DraftGenerator.PreferredEnemyKingdoms` 统一解析；三处取用者与一处赋值点已同步更新。
- **P4 已知取舍**：MOD 停用后，存档中的 `calradia_roundtable_states_v1` 无法再被反序列化——这是放弃「存档纯洁」的固有代价。需彻底拔模时，请趁 MOD 仍启用另存一份干净存档。
- **首轮实机日志暴露的 4 个修复（2026-09-08）**：
  - ①**影响力被扣成负数**：`ChangeClanInfluenceAction` 不会替我们 clamp，实测出现「余 影响力 -95」，负值会污染原生逻辑。`ResolutionCost.ApplyCost` 改为**只扣付得起的那一半**（金币同理，不凭空负债），日志标注「⚠ 余额不足，仅扣部分」。
  - ②**提案被否决仍扣费**：AI 提「骚扰」但最终决议是「建设」时照样扣 30 影响力——花了钱还没效果。改为**只有提案被采纳为决议才收费**，日志标注（已采纳）/（未获采纳，不收费）；读档首帧的 Reload 重算同样不收费。
  - ③**同一次会议裁定两次**：`TriggerCouncil` 先按"无提案"裁定一遍并 `RaiseResolutionPassed` 广播、写诊断行，AI 分支随后按提案覆盖一遍——**广播出去的是被覆盖前的旧决议**，诊断行也显示错误结果（日志里「[圆桌会议] 决议 建设」紧跟「[提案] 决议 骚扰」）。已把裁定/广播/诊断下放到各分支，**只算一次**。
  - ⑤**付不起也能强行提案**（玩家主导大远征时暴露）：玩家仅 42636 第纳尔却"成功"提案了需 190000（大远征 150000 + 游说 40000）的决议——因为扣费只会被 clamp 到 0、提案照样生效，代价形同虚设。新增 `ResolutionCost.CanAfford`：代价确认界面显示当前财力、付不起时明确提示且**不显示"确认"按钮**，确认回调再做二次核验。
  - ⑥**扣费时机过早**：代价原本在"代价确认"处就扣，但之后还有"选国 / 选具体目标"两步且允许返回，中途退出即成"钱花了、决议没定"（实测玩家付了 42636 却未落定大远征决议）。已把扣费推迟到 `FinalizeResolution` **真正落定决议时**；`ContinueProposal`/`ShowTargetSelection`/`ShowTargetKingdomSelection` 相应透传代价参数。
  - ⑦**分封把村子也分了**（实测暴露）：`FiefAuctionEngine.ScheduleAuction` 不区分据点类型，任何易主的**村庄**都会排期竞标并拍给家族（实测：评估价 750 的村子被拍得）。但村庄在 Bannerlord 里并非独立封地——它依附于所属城镇/城堡，原生分配也从不单独封村子。已加类型过滤，**只对 `IsTown || IsCastle` 排期**。
  - ④**分封出价失控**：`AuctionAI` 荣誉型分支把"评估价的 80%"误写成"**自身财富**的 80%"，导致评估价 3000 的城被出到 375353（125 倍），且同一家族对多座城出价完全相同（因为锚的是同一个财富值）。已改为锚定**评估价 ×1.1**；其余分支本就正确锚定评估价。
- **P3 游说代码审核修复（2026-09-08）**：①`lobby_skip` 按钮文案为「不游说，直接提案」，回调却退回第一阶段重选档位（文案与行为漂移），已改为直接进入代价确认；②「支持/反对」分界 50 与「中立」分界 20 原在 `ShowLobby` 与 `DescribeLobbySupport` 各硬编码一份，已提取为 `RoundtableUI.SupportThreshold` / `NeutralStanceThreshold` 常量；③游说原按勾选项数计费、按实际解析结果生效，极端情况下会"付 N 票的钱只生效 M 票"，已统一按实际生效票数计费（顺带消除 3 次重复解析）。编译 0 警告 0 错误并部署。

## [1.0.0] - 2026-09-06 (公测首发 · 对外版本号重订)
### Changed
- **对外版本号重订为 v1.0.0.0（公测）**：内部开发期使用 1.1.x 编号，现统一重订为对外的 1.0.0 公测版。`SubModule.xml` 版本由 `v1.1.0.0` 改为 `v1.0.0.0`（下方 1.1.x 条目为预发布历史，保留备查）。
  - **存档兼容提示（重要）**：开发期存档（如 save021.sav）记录的是 v1.1.0.0，与本版不一致会在读档时弹"模组不匹配"。**新玩家无旧档、不受影响；公测建议新开档。** 本机若仍需继续旧档，可保留本地安装为 v1.1.0.0。
- **发布包内容收敛**：仅 `SubModule.xml` + `bin/Win64_Shipping_Client/StrategicCouncil.dll`（附 `.pdb` 便于排查）+ `README.txt`。
  - `ModuleData/` 下 `council_config.xml`、`event_strings.xml` 为 MCM / 本地化之前的早期占位文件，**代码零引用**，不随包发布。
  - `0Harmony` / `Mono.Cecil` / `MonoMod.*` 等由四前置提供，不随包发布。
  - 开发期产物（`src/`、`obj/`、`.csproj`、探针脚本 `probe_*.ps1`、校验脚本 `verify_*.ps1`）不随包发布。
- `README.txt` 同步更新：版本号改为 v1.0.0（公测）；MCM 全量清单补入「影响力损耗强度」「提案影响力对冲比例」「决断影响力代价」「和平期议会间隔」；订正过时描述（评议会改由战况驱动、大远征三年上限、每日损耗 vs 一次性决断代价的区别）。

### Notes
- 重新构建（0 警告 0 错误）后封包。待实机验证：解压到 Modules 后启动器能否勾选启用、新开档能否进入游戏并触发评议会。

## [1.1.4] - 2026-09-06 (决断影响力代价独立按钮 · 对冲比例方向澄清)
### Added
- **MCM「决断影响力代价」（战略落实分组，0–500，默认 100）**：此前"你拍板/推翻主流意见时一次性付的影响力"基础值 100 是硬编码，没有专属按钮，玩家以为它没被纳入可调范围。`CalculateProposalCost` 现读取 `DeciderInfluenceBaseCost` 作基础值（默认仍是 100，行为不变）；一次提案的总开销 ＝ 本项基础值 ＋ 反对派影响力之和 ×「提案影响力对冲比例」。配合「影响力损耗强度」（那是**决议后每日**侵蚀，与本项是两回事）形成清晰区分。

### Fixed
- **「提案影响力对冲比例」HintText 误导方向**：旧文案写"调低可让提案更易通过"，但该比例只改变你**掏多少影响力去压倒反对派**，并不决定议会是否采纳你的提案——君主提案本就直接生效、封臣提案能否压过君主由双方影响力加权投票（`DraftGenerator.Adjudicate`/`RecalculatePassedScore`）决定。已重写 HintText 讲清方向，并把 `CouncilUI.ShowCostConfirmation` 的"起手 100"提示改为引用真实基础值（`DeciderInfluenceBaseCost`），避免与硬编码数字漂移。

### Notes
- 编译通过（0 警告 0 错误），DLL 已部署。待实机验证：MCM 把「决断影响力代价」调低后，强行推行国策的一次性影响力开销是否随之下降；并确认玩家此前若误调「影响力损耗强度」期望降低决断代价，现能找到正确的「决断影响力代价」按钮。

## [1.1.3] - 2026-09-06 (大远征三年上限安全阀门)
### Added
- **大远征「三年后自动结束」安全阀门**：原设计大远征永不停止宣战，但当目标唯一、可选国极少且目标迟迟打不死时，既不会触发 `TargetLost`（仍在交战）、也无新战线触发重议，王国会被永久钉死在战争状态、且永不停战。新增 `CouncilReason.GreatExpeditionExpired`：大远征持续满 3 年（252 天，基于 `DaysPerYear=84`）即由 `StrategicCouncilBehavior` 每日 tick 强制重开评议会重新定夺——是「这一仗打到什么程度」的定期复核，而非强制停战，符合本 MOD「评议会决定」的哲学；玩家为君主时弹界面可亲手收手，AI 王国由统治家族重新提案。
  - 计时载体：`StrategicResolution.StartDay`（生效日，运行期内存、不进存档，故读档/开局首帧会重新计时——这是「存档纯洁」设计的固有取舍）。
  - 刷新点：`CouncilEngine.TriggerCouncil` 每次重议都将大远征 `StartDay` 刷为当前召开日；玩家在 UI 亲选时由 `CouncilUI.FinalizeResolution` 补刷（落定不经过 `TriggerCouncil`，否则 `StartDay` 恒为 0、上限永不触发）。非大远征档 `StartDay` 清零。

### Notes
- 编译通过（0 警告 0 错误）。待实机验证：大远征打满三年是否弹出「大远征到期会议」、玩家能否借此收手；AI 王国到期后是否重新定夺。

## [1.1.2] - 2026-09-06 (修复：AI 决议恒为「建设」)
### Fixed
- **所有 AI 王国的决议都是「建设」，像没启动一样**：触发链本身是好的——`StrategicCouncilBehavior` 战况驱动开会、`CouncilEngine` 由统治家族（`RulingClan`）提出其性格最优档作为提案都正常（`CouncilEngine.cs:341` 注释已记录此前"无提案者导致回退建设"的教训，并已加回提案者）。真正的 bug 在 `DraftGenerator.Adjudicate` 的否决阈值 `PassThreshold=50`。
  - 机制：有正式提案时，提案家族对该档 `support=100`，其余家族按性格契合度背书（量级低），加权后 `PassedScore ≈ 20 + 80×提案家族影响力占比`。Bannerlord 中统治家族影响力占比多为 0.2~0.4，`50` 实际要求占比**>0.375**——不少王国达不到，于是进攻决议的 `PassedScore` 恒低于阈值被 `BuildFallbackResolution` 否决回退建设。
  - 修法：`PassThreshold` 由 `50` 下调到 `25`（对应占比>0.06，几乎所有王国可达），让提案得以落地；极弱提案（占比过低）仍退回建设，保留"国民买账"语义。蓝图 §4.1 的"支持度≥50"描述同步改为 ≥25。

### Notes
- 编译通过（0 警告 0 错误）。待实机验证：AI 王国（非玩家）决议是否呈现与统治家族性格相符的多样性（勇武型多骚扰/袭击、仁慈荣誉型多大远征等），而非清一色建设。

## [1.1.1] - 2026-09-06 (进攻方向映射修正 · 新增影响力损耗旋钮)
### Fixed
- **进攻方向（矛头类型）映射错乱：大远征本应"选国家"，却和远征一样在第二阶段只列出具体城市**。根因是 `DraftGenerator.IsSettlementMatchingKind` 与 `GetTargetCandidates` 对 `GreatExpedition` 也返回 `IsTown`（城市）。底层 `CouncilEngine.KindMatches` 大远征早已是"全国加成"（正确），问题只在"选目标"那一步。
  - 修法：`GetTargetCandidates` 对 `GreatExpedition` 直接返回空（不列据点）；UI 第二阶段（`CouncilUI.ShowTargetSelection`）检测到大远征改走 `ShowTargetKingdomSelection`——调用新增的 `DraftGenerator.GetTargetKingdomCandidates` 列出可远征的敌国（本次会议战线＞已交战国＞所有他国），让玩家**选定远征哪一国／多国交战时选一个主要打击国**。选中后 `GeneratePlayerResolution` 接收 `targetKingdom`，该档对所选国境内所有据点统一加成，表现为"全面远征那个国家"。
  - 最终映射：**大远征→选国家、远征→选城市、袭击→选城堡、骚扰→选村镇**，与界面 `TargetKindOf` 文案、`KindMatches` 底层逻辑三处口径一致（单一数据源，见代码规范 §六）。
- 提案悬浮提示"下一步"文案区分：大远征显示"下一步选定远征国家"，其余档显示"下一步点名具体目标"。

### Added
- **MCM「影响力损耗强度」（战略落实分组）**：此前动员代价（`StateManager.ApplyMobilizationCost`）只耗金币/民心/繁荣，**完全不碰影响力**；唯一耗影响力的是玩家提案（`提案影响力对冲比例`）。新增旋钮让高动员档位（远征/大远征）**每日额外侵蚀各家族影响力**，使"穷兵黩武"也付出政治资本（影响力耗尽将难以招募领主、推动议会议题），与金币/民心代价并列构成"打得起但打不久"的权衡。0＝关闭影响力损耗，100＝标准，200＝加倍；玩家与 AI 王国一视同仁。代价摘要 `StateManager.DescribeMobilizationCost` 同步显示"家族影响力 -X"。

### Notes
- 编译通过（0 警告 0 错误）。待实机验证：大远征第二阶段是否弹出敌国列表、选国后是否全面进攻该国；MCM「影响力损耗强度」调高后高动员王国影响力是否明显下滑。

## [1.1.0] - 2026-09-05 (评议会改由战况驱动 · 移除自动宣战)
### Changed
- **触发模型重构（用户提议）：评议会由「定期会期」改为「战况变化」驱动**。
  - 旧模型按半年/一年召开，并由 MOD 依据决议直接下达宣战（`TryEnforceResolutions`）。只要决议仍是进攻档，每天都会被重新执行——玩家手动议和后，次日又被"决议执行"重新宣战，休战形同无法确认。而负责去重的运行期状态在「存档纯洁」的约束下无法持久化，读档即失效，始终修不干净。
  - 新模型把开关交还给"宣战"这一事件本身：**战况一变（宣战或被宣战）才开会**，会议只裁定"这一仗打多狠、打到什么程度才收手"。自动宣战的代码连同它存在的问题一起消失——没有自动宣战，就没有可被推翻的休战。
  - 触发源为 `Core/WarStateTracker`：每日快照各王国交战集合做 diff。之所以不在 `Kingdom.DeclareWar/MakePeace` 上挂 Patch，是因为二者为 `IFaction` 的显式接口实现，Harmony 按名挂不上（会报 `Patching exception in method null`）；每日 diff 已被 `CouncilObserver` 长期验证，且天然把同一天的多次宣战合并为一次事件。
  - 每国每日至多召开一次，优先级：`WarOpened`（新战线）＞ `TargetLost`（决议目标已停战）＞ `Peacetime`（和平期兜底）。
- **会议定位由召开原因决定**（新增 `Models/CouncilReason`）：`WarOpened` 战时会议 / `TargetLost` 战后重整会议 / `Peacetime` 常设会议 / `Reload` 读档静默补齐。界面与播报均点明"因何而开"。
- **矛头锁定本次会议所针对的战线**：`KingdomState.PreferredTargets` 记录新开战线，`DraftGenerator.FindWeakestEnemy` 改为三遍法（本次战线 → 已交战国 → 和平期假想敌）。"为哪场战争开的会，矛头就指向哪场战争"，不再在全国范围内另挑一个最弱者。
- **战争欲望（议和倾向）重映射并收为单一数据源** `DraftGenerator.PeaceBias` + `WarDesireText`：建设 +400 急于脱战 / 防御 +300 / 骚扰 +200 见好就收 / 袭击 +50 / 远征 -100 不夺重镇不罢休 / 大远征仍走 `IsPeaceBlocked` 绝对否决。数值与界面文案同处定义，避免"界面说见好就收、实际却死战不退"的口径漂移。
- **开战意愿改为「是否扩大战争」** `PatchHelpers.WarAppetite`：战况驱动后宣战不再由 MOD 下达，本值只给原生外交加权——高挡位国家更像扩张中的强权（对第三方 大远征 1.0 / 远征 0.8 / 袭击 0.6 / 骚扰 0.35），建设/防御则 -500 不想多线作战；已交战的对象交还原版。
- **动员强度微调**：`MobilizationIntensity` 防御档由 0 改为 0.15——守土同样要征兵付饷，一点代价都没有会让"防御"成为无脑最优解。
- **MCM**：「决议自动宣战」删除；「评议会召开频率（次/年）」改为「和平期议会间隔（年）」（1-5，默认 1）。

### Added
- **`Core/WarStateTracker`**：战况快照与 diff，评议会唯一的触发源；快照仅存运行期内存，`ClearStates`/`ResetPlayerCouncilShown` 时重置，避免跨战局把旧战况误报成新战线。
- **和平期兜底会议**：距上次开会满 N 年（MCM 可调）仍无战事也召开一次常设会议，只定国策方向、**绝不自动宣战**。缺了它，长期和平会让 MOD 彻底静默、战略无从调整。
- **决议目标失效自动重定方针**：`CouncilEngine.IsResolutionTargetLost` + 3 天冷却（`TargetLostCooldownDays`）。停战后决议落空即重开会议，无敌人时只能回落建设/防御，王国不会一直挂着"大远征某国"继续承担高档位国耗。
- **战况诊断日志**：`[战况] 第N天 | 新战线 X → Y | 战事结束 A ↔ B`，仅在战线真的开合时写入（不受「详细日志」开关控制），是排查"该开会却没开"的第一手依据。
- **界面**：标题显示"第 N 届 + 会议名 + 召开原因"；提案悬浮提示新增「收手倾向」；和平期会议显式说明"只定国策方向，宣战仍需你亲自在外交中决定"（`Localizer.note_peacetime`，中英双语）。

### Removed
- **`TryEnforceResolutions`（决议自动宣战）整段删除** —— 本次重构的核心。宣战与否完全交还玩家与原生外交。
- `KingdomState.EnforcedTargets`（已宣战去重集合，随自动宣战一并失效）。
- `KingdomState.PlayerPeaceTargets` 与 `HarmonyPatches/DiplomacyPatches.PlayerPeacePatch`（"玩家主动休战"补丁）—— 没有自动宣战，就不需要用补丁去压制它。
- `KingdomState.CouncilScheduled` / `PendingCouncilDays`（错峰调度）—— 会议由事件驱动、每日每国至多一次，不再需要错峰排队。
- `CouncilEngine` 的会期体系：`GetCurrentCouncilTerm` / `GetHalfYearIndex` / `TermLengthDays` / `IsOverdue` / `OverdueGraceDays` / `DefaultSessionsPerYear`。
- `Localizer` 的 `war_declared`、`term_first_half`、`term_second_half`（改为 `term_war` / `term_postwar` / `term_peacetime`）。

### Fixed
- **修不掉的老 BUG：玩家手动议和后被反复重新宣战、休战无法确认**。根因是"决议每日自动执行宣战"这一机制本身，而非某处判定写错；本次换思路后从机制上消除。
- 顺带修掉 `DraftGenerator` 缺 `using StrategicCouncil.Core.Settings`（`ProposalPressureRate` 引用不到）导致的编译错误。

### Notes
- 编译通过（0 警告 0 错误）。部署时须先关闭游戏/启动器，否则 DLL 被占用。
- 已知取舍：战况 diff 最多延迟一天感知变化——这恰与"宣战后次日召开御前会议"的节奏相符。
- 待实机验证：宣战/被宣战次日是否如期弹出战时会议；议和后是否触发战后重整会议；和平期是否按间隔召开常设会议；停战后国耗是否随决议回落而停止。

## [1.0.1] - 2026-09-05 (修复：会期到了却不开会)
### Fixed
- **读档会永久吞掉本会期的玩家评议会（用户报告「时间已经过了，但是没触发会议」）**：`StrategicCouncilBehavior.OnDailyTick` 在读档/开局首帧会静默重算各国决议，而 `CouncilEngine.TriggerCouncil` 在重算时就把 `CouncilTerm` 记为"本届已召开"。于是只要玩家在本会期内读过一次档，本届的玩家评议会界面就永远不会再弹出——读一次档丢一届，表现为游戏里时间早过了却迟迟不开会。
  - 修法：静默重算只补数据，**界面与播报改为挂起而非作废**。玩家所在王国置 `KingdomState.PlayerCouncilPending`，由 `CouncilEngine.ProcessPendingPlayerCouncil`（`SubModule.OnApplicationTick` 每帧调用）在玩家回到大地图时补弹；非大地图状态（战斗/场景/菜单）不弹，宁可再等一帧。
  - 去重：新增 `CouncilEngine._playerCouncilShownTerm`（进程内），同一次游戏运行里同一会期只弹一次界面，避免"每次读档都被弹一次"；`OnNewGameCreated` 时重置，保证新战役开局那一届必定弹出（不同战役可能起始同年、会期编号相同）。
  - 播报：读档首帧不再播报他国决议（`TriggerCouncil` 新增 `notify` 参数），避免每次读档把同一届各国决议重播一遍。
- **会期判定加「天数硬兜底」**：`KingdomState.CouncilDay` 记录上次召开的游戏内天数，判定条件由 `CouncilTerm != currentTerm` 扩为「会期不符 **或** `CouncilEngine.IsOverdue`（超过一个会期时长 + 7 天宽限仍未开）」。正常情况下兜底永不触发；一旦会期编号因故停摆（MCM 频率被改动、日历取值异常等），仍能保证定期开会，不再出现"无限期等待"。

### Added
- **会期诊断日志（始终写入，不受「详细日志」开关控制）**：会期推进或首帧时向 `council_debug.log` 写一行 `[会期] 当前=<会期编号>（X年 <季> 第N天） | 玩家王国=… 已召开=…（第N天）待补弹=… 逾期=… | 静默补齐=…`，以及补弹时的 `[补弹评议会]` 行。下次再遇"该开会却没开"，直接看这两行即可定位。

### Changed
- `SubModule.xml` 版本号 `v1.0.0 → v1.0.1`。

### Notes
- 编译通过（0 警告 0 错误）；DLL 已部署（72,704 字节）。排查建议：MCM 打开「详细日志」，玩到跨季（春/夏 → 秋/冬）观察是否弹出评议会；若仍无，把 `council_debug.log` 里的 `[会期]` 行发来即可精确定位。

## [1.0.0] - 2026-09-04 (正式发布)
### Changed
- `SubModule.xml` 版本号升为 `v1.0.0`。

### Added
- **提案影响力消耗 + 二次确认（用户要求）**：玩家提案需消耗影响力——起手 100，其余家族（个人最优解不同于所提案等级者）会反对，按"一比一对冲"加上反对派的影响力之和（`DraftGenerator.CalculateProposalCost`/`GetOpposingClans`）。无人反对时静默扣 100 直接提案；有人反对时弹二次确认（列出反对领主与总消耗，`CouncilUI.ShowCostConfirmation`），确认后经 `ChangeClanInfluenceAction.Apply` 扣费，取消则回到第一阶段重选。AI 君主的决断仍由三角指数（国情契合 × 加权支持）裁定，不参与扣费。
- **评议会"退出"按钮（用户要求）**：第一阶段提案选择增加"退出"选项（`MultiSelectionInquiryData.isExitShown=true`），有提案的自由、也有不提案的自由——直接关闭界面、沿用默认裁定。

### Fixed
- **决议改由王国统治者决断（用户指出）**：此前玩家只要属于某王国（哪怕是封臣）就能直接定该国决议；现改为——玩家是君主（`CouncilEngine.IsPlayerRuler`：统治家族为玩家家族，或玩家角色即王国领袖）才弹 UI 由玩家决断；玩家是封臣时也弹 UI，但**只能提案、不能决定**，提案押上家族影响力后与 AI 君主的提案竞争裁定（`DraftGenerator.GenerateResolutionWithPlayerProposal`），最终决定权在君主；玩家不在该国则 AI 君主静默裁定。涉及 `CouncilEngine.TriggerCouncil`、`StrategicCouncilBehavior.OnDailyTick`、`CouncilUI`（恢复并区分"君主决断/封臣提案"）、`DraftGenerator`（裁定支持多提案者）。
- **实机卡死修复（用户报告）**：`CouncilDiagnostics.StrongNotify` 由 `MBInformationManager.AddQuickInformation` 改为 `InformationManager.DisplayMessage` 彩色消息——前者在 1.5.2 于 DailyTick 中调用会导致游戏卡死；`CouncilUI.ShowCostConfirmation` 的二次确认弹窗改为经 `ShowInquiryNextFrame` 挂到下一帧再弹，避免在六选一回调内同帧直接弹新框导致卡住。

### Notes
- 发布包仅需 `SubModule.xml` + `bin/Win64_Shipping_Client/StrategicCouncil.dll`（可选附带 `.pdb`）；`0Harmony`/`Mono.Cecil`/`MonoMod` 等依赖由四前置（Bannerlord.Harmony/ButterLib 等）提供，**不要**打包进 MOD。
- `ModuleData/council_config.xml` 与 `event_strings.xml` 为早期占位（现已由 MCM 与 C# `Localizer` 取代），可一并删去、不再随包发布。

## [0.13.1] - 2026-09-04 (发布前修整 · 移除测试入口)
### Removed
- **F8 手动召集评议会（测试阶段专用入口）**：`StrategicCouncilSubModule.OnApplicationTick` 不再监听 `InputKey.F8`，相关边沿触发/冷却逻辑、`no_kingdom`/`mod_disabled` 提示、`using TaleWorlds.InputSystem` 一并删除。`OnApplicationTick` 仅保留评议会第二阶段弹窗调度 `CouncilUI.ProcessPendingInquiry()`（该逻辑是玩法必需，非测试功能）。

### Changed
- **「已加载」提示去测试化**：`Localizer.loaded` 由"国家战略评议会：已加载（大地图上按 F8 手动召集评议会）"改为"国家战略评议会：已加载"（英文同步）。
- **详细日志默认关闭**：`StrategicCouncilSettings.VerboseLogging` 默认值 `true → false`（发布态）；`council_observe.log` 观测日志不受影响仍持续输出，需要排查时在 MCM 打开「详细日志」即可。
- **`SubModule.xml` 版本号**：`v0.12.0 → v0.13.1`（与 CHANGELOG 对齐）。
- `StrategicCouncilSettings.ModEnabled` 的 HintText 去掉"含手动 F8"字样。

### Notes
- 测试阶段结束，MOD 进入「边玩边测 / 可发布」状态；正式发版时可再升 `v1.0.0`。
- 编译通过（0 警告 0 错误）；DLL 已部署。移除 F8 后，玩家评议会仅由会期自动触发（每年 1~2 次，MCM「评议会召开频率」可调），不再有手动入口。

## [0.13.0] - 2026-09-04 (评议会错峰召开 + AI 结果强提示 + 递增代价展示)
### Added
- **评议会错峰召开（用户要求）**：`StrategicCouncilBehavior.OnDailyTick` 不再让 8 个王国挤在同一天开会。玩家王国会期一到立即召开；AI 王国在首次进入新会期时随机安排 0~6 天延后，在玩家评议会结束后一周内陆续完成各自的评议会（`KingdomState.CouncilScheduled` / `PendingCouncilDays` 运行期字段，不进存档）。
  - 效果：AI 决议播报不再同日刷屏，沉浸感更好；`CouncilEngine.TriggerCouncil` 召开时复位错峰标记，下一会期重新调度。
- **AI 评议会结果「强提示」播报（用户要求）**：`CouncilDiagnostics.StrongNotify` 用 `MBInformationManager.AddQuickInformation`（带头像的醒目 toast，观感类似"关系提升"）替换原 `Notify`（左下角普通消息），用于播报 AI 王国评议会结果；失败时自动退回 `Notify`，提示不丢失。播报文案沿用"X 年 Y 会期评议会决定：执行 Z 战略（矛头指向 N）"，并附君主头像。
- **提案界面展示递增代价（用户要求）**：`CouncilUI.BuildProposalOptions` 的悬浮提示新增"代价：{每日综合国耗}"，复用 `StateManager.DescribeMobilizationCost`，让玩家在六选一时看清各挡位代价随动员强度递增（骚扰 < 袭击 < 远征 < 大远征），高档位"有得必有失"一目了然。

### Changed
- `CouncilEngine.TriggerCouncil` 的 AI 播报由 `Notify` 改为 `StrongNotify`（带君主头像）。
- `KingdomState` 新增 `CouncilScheduled`（bool）/`PendingCouncilDays`（int）两个运行期内存字段（不进存档，符合"存档纯洁、可热拔插"）。

### Notes
- 全部用真实 SDK API：`MBInformationManager.AddQuickInformation(TextObject, int, BasicCharacterObject, Equipment, string)` 经反射探针在 1.5.2 实测确认签名；错峰调度用 `System.Random` 每日 Tick 倒计时，无新增外部依赖。
- 编译通过（0 警告 0 错误）；DLL 已部署（67,584 字节）。待游戏内运行验证（AI 决议播报是否在一周内错峰出现、toast 是否带头像、提案悬浮提示是否显示代价）。

## [0.12.0] - 2026-09-03 (AI 优先进攻据点类型 + 评议会过场 + MCM 战略落实)
### Added
- **AI 真正优先进攻决议指向的据点类型（蓝图 §4.3，落实"落到实处"）**：
  - `HarmonyPatches/AiTargetingPatch`：HarmonyPatch `TargetScoreCalculatingModel.GetTargetScoreForFaction`，在 AI 给每个敌据点打分时调用 `CouncilEngine.GetResolutionTargetBoost` 把评分乘以偏向倍数，使 AI 部队真正扑向决议矛头指向的据点。
  - `Core/CouncilEngine.GetResolutionTargetBoost`：按攻击方王国的当前进攻性决议返回评分加成倍数，挡位→据点映射为 骚扰→村镇(仅 Raider 劫掠村庄) / 袭击→城堡(仅 Besieger 围攻城堡) / 远征→城市(仅 Besieger 围攻城镇) / 大远征→敌国任意据点(全面进攻)；且只对"目标王国"的据点生效，建设/防御档不偏向。
  - 措拖：此前决议只改"开战意愿/议和意愿"，未绑定具体攻城目标；现补齐目标选取层，避免"宣了战却平均分散"。
- **评议会即时演算过场（用户要求）**：玩家触发评议会时调用 `MBInformationManager.ShowSceneNotification(new KingdomCreatedSceneNotificationItem(playerKingdom))`，播放游戏本体"建国议事"即时演算 CG（贵族围桌场景 `scn_kingdom_made`）；`try/catch` 兜底，失败不影响决议流程。
- **MCM 新增「战略落实」分组（用户要求：可调项进 ESC 菜单、文案写后果）**：
  - `AI 优先攻打决议目标`（开关，默认开）：关闭则恢复原生 AI 平均进攻行为。
  - `进攻专注度`（滑块 1-20，默认 10）：倍数大小；调高更死磕指定据点、更快拿下目标，但过高可能忽视本土防御与后勤；调低越接近原生分散作战。
  - `评议会过场演出`（开关，默认开）：关闭则不再播放围桌 CG，直接进决议界面。
  - 接线：`CouncilEngine.GetResolutionTargetBoost` 读 `ResolutionTargetBoost` 与 `AiTargetingEnabled`；`CouncilUI.ShowCouncil` 读 `CouncilCutsceneEnabled`；MCM 实时生效，无需重启。

### Changed
- `CouncilEngine.GetResolutionTargetBoost` 移除硬编码常量 `ResolutionTargetBoost=10f`，改为读 MCM 实时值（MCM 未就绪回退默认 10）；`AiTargetingEnabled` 关闭时返回 1（完全不偏向）。

### Notes
- 全部用真实 SDK API（`MBInformationManager.ShowSceneNotification`/`KingdomCreatedSceneNotificationItem`、`TargetScoreCalculatingModel.GetTargetScoreForFaction`、`AttributeGlobalSettings<T>` 的 `SettingProperty*` + `HintText`），MCM 实时生效机制与现有设置一致。
- 编译通过（0 警告 0 错误）；DLL 已部署。待游戏内运行验证（AI 是否明显集中攻打指定据点类型、`[MOD目标]` 日志、过场是否播放）。

## [0.11.0] - 2026-09-02 (Phase 5 完善与发布)
### Added
- **存档序列化（蓝图 §5，修复"跨档丢失"痛点）**：
  - `Core/Save/StrategicCouncilSaveDefiner : SaveableTypeDefiner`：向 Bannerlord 存档系统注册 `KingdomState`/`StrategicResolution`/`ClanObedienceRecord`/`ViolationEntry` 及 `List<>`/`Dictionary<>` 容器（唯一 TypeId `0x53510001`，避免与其它 MOD 冲突）。
  - `StrategicCouncilBehavior.SyncData(IDataStore)`：官方存档钩子，保存前把 `CouncilEngine.States` 拷入缓冲交给引擎，读档后整体 `ReplaceStates` 回填。`Kingdom` 引用经游戏内置 MBObjectBase 引用机制原生序列化。
  - 效果：年度评议会产出的决议（含进攻性目标王国）、家族不忠/违约记录、私人行为冷却等全量随战局存档/读档保留，不再每局重置。
- **MCM v5 配置界面（蓝图 §5）**：
  - `Core/Settings/StrategicCouncilSettings : AttributeGlobalSettings<StrategicCouncilSettings>`：MCM 自动发现并托管，游戏内可实时调整。
  - 暴露：启用模组 / 决议自动宣战 / 详细日志 三个开关；叛国预警阈值、私人行为冲动阈值 两个 0-10 滑杆；界面语言（0=中文,1=English）下拉。
  - 接线：`StateManager` 的叛国/冲动阈值改为读 MCM 实时值；`StrategicCouncilBehavior` 的每日更新与自动宣战受「启用模组」「决议自动宣战」开关控制；`CouncilDiagnostics` 文件日志受「详细日志」开关控制。`F8` 手动召集也受「启用模组」开关控制。
- **本地化（蓝图 §5）**：
  - `Core/Localizer`：中/英双语字典，由 MCM「界面语言」切换（默认中文）；接入 `CouncilUI` 标题/按钮/正文与 `StrategicCouncilBehavior`/`SubModule` 的提示文案，切换后即时生效。
  - 选型：用 C# 字典而非 Bannerlord XML 本地化，行为完全可控、无运行时语言加载依赖。

### Changed
- **性能优化（蓝图 §5）**：`StateManager` 新增按敌国缓存的聚落列表 `EnemySettlementCache`，私人行为触发时不再每次全量扫描 `Settlement.All`；每日遍历逻辑不变。

### Notes
- 全部用真实 SDK API（`SaveableTypeDefiner`/`IDataStore.SyncData<T>`/`AttributeGlobalSettings<T>`/`SettingProperty*` 均经 `MetadataLoadContext` 探针在 1.5.2 运行时 dll 实测确认签名），无未确认 API。
- 已知限制：存档为单战局内存状态随官方存档流转（未单独做多存档分文件）；若目标王国在读档时已灭亡，`StrategicResolution.TargetKingdom` 由存档系统置空，属正常容错。
- 编译通过（0 警告 0 错误）；DLL 已重新生成。待游戏内运行验证（`council_debug.log` 的 `[决议执行]` 行 + 存读档后状态是否保留）。

## [0.10.0] - 2026-09-02 (Phase 4 状态管理与事件)
### Added
- `Core/StateManager`（每日 Tick 轻量更新，蓝图 §4.2）：填充原占位逻辑，真实计算三类状态并向事件层广播。
  - 家族不忠值（`ClanObedienceRecord.DisloyaltyScore`，0-10）：与统治家族关系差/小家族/低阶/战争损耗上升，和平与好关系回落；上穿 5 广播 `OnTreasonDetected` 并记一条违约。
  - 私人冲动值（`PersonalImpulseValue`）：高动员 + 与统治家族关系紧张 + 交战数 + 小家族 推高；达阈值且冷却结束触发私人行为（交战→对敌国聚落烧村/伏击，和平→与同王国其他家族私盟），广播 `OnPrivateAction`，冷却 20 天避免刷屏。
  - 国家精神健康度（`KingdomState.NationalSpirit`）：三角指数加权移动平均，变化显著广播 `OnNationalSpiritChanged`。
- `StrategicCouncilEvents` 既有 `OnTreasonDetected`/`OnPrivateAction`/`OnNationalSpiritChanged` 现被真实驱动（本 MOD 只广播，内战/审判/剧情交由下游 MOD）。
- `ClanObedienceRecord` 新增 `PrivateActionCooldown` 字段（私人行为冷却）。

### Changed
- `StrategicCouncilBehavior` 每日已是真实调用 `StateManager.DailyUpdate`（此前为占位空逻辑）；统治家族自身不参与不忠/私兵评估。

### Notes
- 全部用真实 SDK 数据（`Clan.GetRelationWithClan`/`FactionsAtWarWith`/`IsMinorFaction`/`Tier`/`Fiefs`、`Kingdom.RulingClan`、`Settlement.All`；`Village` 为 `SettlementComponent` 子类，故经 `SettlementComponent is Village` 判定），无未确认 API。
- 编译通过（0 警告 0 错误）；DLL 已部署。待游戏内运行验证（看 `council_debug.log` 的 `[不忠]`/`[私人行为]` 行）。

## [0.9.0] - 2026-09-02 (Phase 3.3 募兵/补员速率 · 招募费用系数模型)
### Added
- `HarmonyPatches/ReinforcementPatches`（Phase 3.3，按用户定义重构为"招募费用系数"模型）：高动员挡位王国"花更多钱、招更多(更高等级)兵"。
  - `RecruitmentCostPatch`：`DefaultPartyWageModel.GetTroopRecruitmentCost` 上调招募费用（×系数：大远征≈2.5 / 袭击≈1.7 / 骚扰≈1.3），对应"用更多钱换更多兵"；放过玩家本体花费（`isPlayer`）。
  - `VolunteerRefreshPatch`：`DefaultVolunteerModel.GetDailyVolunteerProductionProbability` 上调（大远征≈4× 产出概率、袭击≈2.4×、骚扰≈1.6×，封顶 1），王国统治下村镇/城市志愿兵刷新更快；聚落阵营有决议即受益（含玩家王国，被动收益）。
  - `VolunteerTierPatch`：`DefaultVolunteerModel.MaximumIndexHeroCanRecruitFromHero` 放宽招募方可获取志愿兵最高索引（大远征 +3 / 远征 +2 / 袭击 +1 / 骚扰 +1），即招募等级更高；放过玩家本体，并用 `notable.VolunteerTypes.Length` 安全封顶避免越界。
  - `HealingRatePatch`（保留原 P3.3 诉求）：`DefaultPartyHealingModel.GetDailyHealingForRegulars` 上调每日伤兵恢复（×0.8·intensity），伤兵更快归队=补员速率。

### Changed
- 移除早期试作的 `FoodConsumptionPatch`（口粮消耗下调）：与用户定义的"招募费用系数"模型不符，改为上述招募费用/刷新/等级三档注入。

### Notes
- 全部目标方法签名经 `MetadataLoadContext` 探针在 1.5.2 实测确认（`DefaultPartyWageModel`/`DefaultVolunteerModel`/`DefaultPartyHealingModel` 真实虚方法），无 `method null` 风险。
- 编译通过（0 警告 0 错误）；DLL 已部署。仍待游戏内运行验证（启动器灰选已破）。

## [0.8.0] - 2026-09-02 (Phase 3 决议落地 · 烈度分级)
### Added
- **宣战落实泛化到所有王国**：`StrategicCouncilBehavior` 的进攻性决议当日经 `DeclareWarImplementation` 直连落实宣战（修复此前进入战时 `return` 绕过宣战分支的 bug），AI 王国通过进攻决议即向目标开战，日志带 `[MOD目标]` 标记。
- **AI 提案者 = 王国统治家族**（`kingdom.RulingClan`）：此前仅玩家王国产生提案，现 8 个 AI 王国均能产出提案（北帝国/库赛特/西帝国/巴旦尼亚/阿塞莱/斯特吉亚/瓦兰迪亚/诺德）。
- **各挡位动员强度因子 `MobilizationIntensity`**：大远征 1.0 / 远征 0.7 / 袭击 0.45 / 骚扰 0.2 / 建设防御 0；缩放 `GetScoreOfDeclaringWar` 开战意愿与 `GetDecisionMakingThreshold` 决策阈值，使战争烈度随挡位递增。
- **骚扰重新定义为最低烈度开战档（开战开关）**：`IsOffensive` 阈值由 `≥袭击` 改为 `≥骚扰`；骚扰会向目标宣战，但派对执行保持低烈度（领主愿接战烧村/杀商队，不强令不回避大军）。

### Changed
- **议和分级（按挡位）**：仅大远征拒和（-1000）；远征/袭击恢复可受降（交还原版议和意愿，敌方求和/我方劣势时可接受投降）；骚扰乐见休战（+200）；建设/防御优先休战（+300）。

### Fixed
- **AI 王国不参战（用户发现）**：根因为提案者仅玩家家族 + 宣战链在战时 `return`。两处均修复，日志已见 AI 王国（斯特吉亚）依「骚扰」决议向敌国宣战。
- **骚扰语义**：由"须已交战的低烈度行为"改为"最低烈度开战档"——决定骚扰敌国即等于准备开战，与袭击/远征/大远征同逻辑只差烈度。

### Notes
- 编译通过（0 警告 0 错误）；最终加载（07:30）日志 `Harmony PatchAll 成功：全部 Patch 已应用`。
- 日志验证：斯特吉亚(AI) 依「骚扰」决议向 北帝国 宣战；巴旦尼亚 骚扰→西帝国（已交战）轻量骚扰正常。
- 已知待调：AI 进攻提案常因支持度 <50 降级为「建设」（投票阈值偏严），后续 Phase 3.3 调权重/阈值。

## [0.7.0] - 2026-09-01 (Phase 3.2 规模强度)
### Added
- `HarmonyPatches/MobilizationPatches`：按动员等级缩放领主野战部队的"队伍规模上限"。
  - `PartySizeLimitPatch`：`DefaultPartySizeLimitModel.GetPartySizeLimit` 返回值 × 系数（建设 0.8 / 防御 0.9 / 骚扰 1.0 / 袭击 1.15 / 远征 1.30 / 大远征 1.50）。
  - 仅作用于移动中的领主部队（`PartyBase.MobileParty != null`），不动驻军；玩家本体部队（`IsMainParty`）不缩放，避免干扰手感。
  - 上限抬高后领主 AI 自然募兵填满，使"国家战略"体现在军团体量上。

### Changed
- 全部 Harmony Patch 的输入参数改用**位置参数**（`__0`/`__1`/`__2`）绑定，避免游戏原方法参数改名导致 Patch 静默失效（之前若参数名不匹配会拿到 null 被守卫跳过，等于白打）。

### Notes
- 编译通过（0 警告 0 错误）；DLL 已部署。仍未能运行验证（启动器卡点未破）。
- 仅注入"规模上限"；按动员等级调**募兵速度/补员速率**（非单纯上限）留待 Phase 3.3 细化。

## [0.6.0] - 2026-08-31 (Phase 3 AI 注入)
### Added
- `HarmonyPatches/AiAggressionPatches`：派对层注入。
  - `ShouldConsiderAttackingPatch`：王国决议指向的敌国 + 进攻性(袭击+) → 强制领主考虑进攻。
  - `ShouldConsiderAvoidingPatch`：决议目标 → 不回避、逼正面接战。
- `HarmonyPatches/DiplomacyPatches`：外交层注入。
  - `DeclareWarScorePatch`：进攻性决议 → 向目标开战胜算 +1000；建设/防御 → -500。
  - `DeclarePeaceScorePatch`：正打决议目标 → 议和意愿 -1000；建设/防御 → +300。
  - `DecisionThresholdPatch`：进攻性决议 → 开战决策阈值 ×0.7（更敢打）。
- `HarmonyPatches/PatchHelpers`：从 `IFaction` 解析王国决议 + 进攻性判定；全部 Patch 经此并 `try/catch` 兜底。

### Changed
- `StrategicCouncilSubModule.OnSubModuleLoad`：移除过时 TODO，注明 Phase 3 Patch 目标（经反射探针确认）。

### Notes
- **API 修正（重要）**：蓝图 §4.3 原列的 `MobilePartyAI.DecideRecruitment` / `MobilePartyAI.DecideTarget` / `ClanAI.CalculateSupportForPolicy` / `KingdomAI.DecideDiplomacy` 在 1.5.2 均不存在。
  真实扩展点是 `DefaultMobilePartyAIModel` / `DefaultDiplomacyModel` 的公开虚方法（已由 `MetadataLoadContext` 反射探针确认签名）。`Campaign.Current.Models` 无 `AddModel`，故采用 Harmony 打默认实现。
- 编译通过（0 警告 0 错误），DLL 已部署（30,720 字节）。仍未能运行验证（启动器卡点未破）。
- 仅注入"目标选择 + 开战/议和意愿"；按动员等级调派对募兵/规模强度（Phase 3.2）待补。

## [0.5.0] - 2026-08-31 (Phase 2 提案权)
### Added
- `Models/CouncilProposal`：领主提案模型（家族主张的动员等级 + 目标王国）。
- `Core/DraftGenerator.GetClanProposal`：每位领主根据其性格权重算出"个人最优解"＝提案（蓝图 §4.1 第二步）。
- `Core/DraftGenerator.BuildProposals`：影响力最大的若干家族提案摘要（蓝图 §4.1 第三步"显示关键领主提案摘要"）。
- `Core/DraftGenerator.GetNationalTendency`：国情倾向（与当前国情最契合的草案）。
- `Core/DraftGenerator.GenerateResolutionWithProposal`：有家族正式提案时的裁定，
  提案家族对该草案支持度拉满（100），其余家族按性格与国情推算。
- 裁定模型改为「国情契合 × 加权支持」：草案得分 = `国情权重·草案画像` × 按家族影响力加权的支持度；
  得分最高且支持度≥50 者胜出，否则共识破裂、降级为建设。
- `UI/CouncilUI` 改为提案式单选（`MultiSelectionInquiryData`，六选一）：
  君主＝「定为国策」/「交由议会决定」，封臣＝「提出此提案」/「附议国情方案」；
  界面含三角指数条 + 国情倾向 + 关键领主提案摘要。

### Fixed
- **漏掉提案权（用户指出）**：原实现只让领主对既定方案投赞成/反对，丢弃了蓝图要求的"各贵族个人最优解"。
  现每位领主（含玩家）都能提出自己的方案，玩家提案会押上家族影响力参与裁定。

### Notes
- 多选问询走 `MBInformationManager.ShowMultiSelectionInquiry`（TaleWorlds.Core），`InformationManager` 只提供 `ShowInquiry`/`ShowTextInquiry`。
- 文案为硬编码中文，本地化待 Phase 5。
- 编译通过（0 警告 0 错误），DLL 已同步部署。

## [0.3.0] - 2026-08-31 (Phase 2 草案生成 + 决议裁定)
### Added
- `Models/IndexWeights`：三角权重三元组（本我/自我/超我，和为 1），统一表示
  「国家指数」「贵族性格」「草案理想画像」，使三者可用点积直接比较。
- `Core/DraftGenerator`：战略草案生成与决议裁定，裁定分三层：
  1. 国情层：`国情权重 · 草案画像` → 候选草案排序
  2. 贵族层：`支持度 = 基线满意度 × 性格契合度`
  3. 权力层：支持度按**家族影响力加权**，≥50 通过；全部不通过则退回"建设"
- 草案画像（`DraftProfiles`）：建设/防御/骚扰/袭击/远征/大远征 各自的理想国情权重。
- 目标选择：进攻性草案取交战国中领地最少者；无交战国则不提案进攻。
- 决议写入 `KingdomState.CurrentResolution` 并广播 `StrategicCouncilEvents.OnResolutionPassed`。

### Changed
- `MobilizationLevel` 由 4 级扩为 6 级：建设(0)/防御(1)/骚扰(2)/袭击(3)/远征(4)/大远征(5)。
  （蓝图 §3.2 只有 4 级，§4.1 的倾向列表含"建设/防御"，故补全；数值递增便于 Phase 3 按强度调 AI。）
- `CouncilEngine.CalculateClanSupport` 重构为使用 `IndexWeights`；新增 `GetClanTraitWeights` 对外暴露性格权重。
- 年度流程接上草案生成；诊断行与游戏内提示增加决议摘要。

### Notes
- 编译通过（0 警告 0 错误），DLL 已同步部署到游戏目录。
- 仍未能运行验证（启动器拒绝启用本地 MOD，见项目报告卡点）。

## [0.4.0] - 2026-08-31 (Phase 2 评议会 UI)
### Added
- `UI/CouncilUI`：评议会界面。原生 `InquiryData` 弹窗，内容含三角指数文本条、
  决议摘要、支持/反对最烈的领主态度；按钮为「批准」/「否决（转为建设）」。
- 玩家可批准或否决决议；否决会把决议降级为"建设"并记录日志。
- 只为玩家所属王国弹窗，其余王国静默决议（避免一年弹一屏幕窗）。

### Changed
- `CouncilEngine.TriggerAnnualCouncil`：区分玩家王国（弹 UI）与 AI 王国（仅日志+提示）。

### Fixed
- **权力结构逻辑 bug（用户指出）**：原实现默认玩家可直接批准/否决王国决议，
  但玩家常是封臣而非君主。现按身份分流：君主＝最终裁决（批准/否决）；
  封臣＝仅表态（支持/反对），立场按家族影响力计入后重算通过分；跌破阈值则共识破裂、降级为建设。

### Notes
- 未采用自建 Gauntlet 界面：模块当前无法运行验证，Gauntlet XML 布局错误只能运行时暴露，风险过高。
  已确认本机工坊 MOD 的 UIExtenderEx prebab 约定（`GUI/Prefabs/<Prefab><Window>`），留作后续升级参考。
- 文案为硬编码中文，本地化待 Phase 5。
- 编译通过（0 警告 0 错误），DLL 已同步部署。

## [0.2.2] - 2026-08-31 (诊断层 + 部署)
### Added
- `CouncilDiagnostics`：日志文件（`council_debug.log`，模块同目录）+ 游戏内 `InformationManager` 提示；全程 try/catch，诊断失败不影响游戏。
- `CouncilEngine.BuildDiagnosticLine`：输出三角指数及全部子项（经济/治安/忠诚/文化/治理 + 家族数/领地数/敌国数），用于校验公式数值。
- 触发点：`OnGameStart` 提示"已加载"；`TriggerAnnualCouncil` 提示 + 记录明细。

### Changed
- 部署到游戏 `Modules\StrategicCouncil\`（SubModule.xml + DLL + ModuleData），待运行验证。

### Notes
- 年度触发会在**开局第一次每日 Tick 即触发**（新王国 CouncilYear 为 0 ≠ 当前年），无需等待游戏内一年。

## [0.2.1] - 2026-08-31 (首次编译通过)
### Fixed
- 补齐 `TaleWorlds.ObjectSystem` 引用（`Kingdom.StringId` 继承自 `MBObjectBase`，缺它会报 CS0012）。
- `CampaignTime` 无 `GetMonthOfYear`/`GetDayOfMonth`（游戏为季节历），年度触发改为跨年判定 `state.CouncilYear != 当前年`。
- `DefaultTraits` / `TraitObject` 实际在 `TaleWorlds.CampaignSystem.CharacterDevelopment`，补 using。
  `NormalizeTraitLevel` 改为直接接收 int 特质等级，不再依赖 `TraitObject` 类型名。
- `Kingdom.Treasury` 在 1.5.2 不存在（真实成员为 `KingdomBudgetWallet`，类型未定位），
  经济质量改用各家族 `Clan.Gold` 之和作为代理。
- 移除多余的 `TaleWorlds.CampaignSystem.Events` using（1.5.2 已无此子命名空间）。

### Notes
- ✅ 首次编译通过：**0 警告 0 错误**，产物 `bin/Win64_Shipping_Client/StrategicCouncil.dll`。
- 构建须用 `C:\Program Files\dotnet\dotnet.exe build`（VS 2026 的 MSBuild.exe 解析不了 Microsoft.NET.Sdk）。
- 仅编译验证，尚未在游戏中运行验证。

## [0.2.0] - 2026-08-31 (三角指数公式)
### Added
- `CouncilEngine` 三角指数正式公式（蓝图 §4.1 第一步）：
  - 本我 `IdIndex` = 封臣族长与国王个人关系均值，[-100,100]→[0,100]（排除统治家族）。
  - 自我 `EgoIndex` = 0.40×国库充裕度 + 0.30×领地治安均值 + 0.30×扩张压力（敌国数，4 个满分）。
  - 超我 `SuperEgoIndex` = 0.45×民众忠诚均值 + 0.30×文化统一度 + 0.25×治理均衡度（影响力基尼系数的补）。
- 贵族个人支持度 `CalculateClanSupport`（蓝图 §4.1 第二步）：本我/自我/超我指数按族长特质权重加权，
  权重来源 Valor→本我、Calculating→自我、Honor/Mercy/Generosity→超我，归一化后和为 1。
- 王国状态内存注册表 `CouncilEngine.GetOrCreateState` / `GetState`（存档序列化留到 Phase 5）。

### Notes
- 治理均衡度为"政策满意度"的代理指标（影响力分布基尼系数），待确认真实政策支持度 API 后替换。
- 代码尚未编译验证，等 VS 2026 安装完成后首次生成。

## [0.1.1] - 2026-08-30 (SDK + 四前置接入)
### Changed
- 目标游戏版本定为 **v1.5.2**（原蓝图写 1.2.x-1.3.x，以本机实装为准）。
- `SubModule.xml` 改按 1.5.2 格式，新增四前置依赖：`Bannerlord.ButterLib` / `Bannerlord.Harmony` / `Bannerlord.UIExtenderEx` / `Bannerlord.MBOptionScreen`。
- `.csproj` 接入真实 SDK：
  - 引用游戏 managed DLL（`D:\Steam\...\bin\Win64_Shipping_Client`，`Private=false`）。
  - 引用四前置主程序集：0Harmony / Bannerlord.ButterLib / Bannerlord.UIExtenderEx / MCMv5（`Private=false`）。
  - 移除过时的 Lib.Harmony NuGet 2.3.3，改用本机 `0Harmony.dll`（v2.4.2），避免与游戏运行时版本错配。

### Notes
- 本机 CodeBuddy 环境无 `dotnet`/`msbuild`，编译须在本机 VS2022 进行。
- 四前置路径硬编码 Steam 工坊数字 ID，换机/退订需改 csproj 的 `Bannerlord*` 属性。

## [0.1.0] - 2026-08-30 (Phase 1 脚手架)
### Added
- 工程初始化：`SubModule.xml` + `StrategicCouncil.csproj` + `.editorconfig`
- 数据模型：`KingdomState` / `StrategicResolution` / `ClanObedienceRecord`
- 核心模块骨架：SubModule 加载 + Harmony 初始化、CampaignBehavior 年度触发
- `CouncilEngine` 三角指数计算占位（本我/自我/超我）
- `StateManager` 每日状态更新占位
- `StrategicCouncilEvents` 事件广播层（叛国预警 / 精神变化 / 决议通过 / 私人行为）
- `ModuleData` 配置与本地化文本占位
- 四件套文档（蓝图索引 / 项目报告 / CHANGELOG / 代码规范）

### Notes
- 当前为结构脚手架，尚未接入真实游戏 SDK，未做编译验证。
- Harmony 目标方法签名待 dnSpy 确认（蓝图 §4.3）。
