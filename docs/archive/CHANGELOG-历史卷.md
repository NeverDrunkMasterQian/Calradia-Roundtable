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

---

## 【收录 C · 2026-10-19 追加】v1.2.1 ~ v1.3.0 期间批次原文（原 CHANGELOG 193~4498 行，正文一字未改）

> 切出缘由：主文件按「定版即归档」只留收敛说明，而 2026-09-16 ~ 2026-10-07 的 `[Unreleased]` 各节（均已随 v1.2.1 / v1.2.2 / v1.3.0 发布）一直留在主文件，`###` 节号重复乱序。
> **只读·勿据此改码**。

## [Unreleased] - 2026-09-16（五特质性格画像 v1.5.0：领主决策线升 5 维 · 双轨并行 · 总开关默认关）

> 立项书 `docs/archive/变更案-v1.5.0.md`。落 v1.3.0 §7.3 遗留的「**家族四面体**」。
> **实验轨**：MCM 总开关 `TraitProfileEnabled` **默认 `false`**；关闭时**逐行同旧**（唯一新增输出是埋点强制要求的开关通报行 `[性格画像] 五维开关=停用｜…`）。
> **零存档改动**（画像为纯函数派生，不新增持久化字段、不改任何 key）。

### Added
- **五特质性格画像** `src/Models/TraitProfile.cs`：由家族族长的 **勇武（Valor）/ 算计（Calculating）/ 荣誉（Honor）/ 仁慈（Mercy）/ 慷慨（Generosity）** 五项特质直算画像，取代"把后三项压成一个标量超我"的旧口径。**缘起**：3 维把 荣誉/仁慈/慷慨 相加取平均，「重名节者」与「滥好人」被判成同一种人，性格颗粒度被抹平——这与 v1.3.0「国家行为没区别」同源。
- `RoundtableEngine.GetClanTraitProfile(clan)`：家族五特质画像（复用既有的 `NormalizeTraitLevel`，**不做 √3 量纲补偿**——旧补偿是为"三项取平均致离差稀释到 1/√3"，五特质各自独立、该前提不成立）。
- `DecisionModule` 五维重载：`TraitNeutralBase`（= 1/5）、`TraitToSharedScale`（= `NeutralBase / TraitNeutralBase` = 5/3）、`Score(TraitProfile, TraitProfile)`、`PickBest<T>(TraitProfile, …)`。**原 3 维签名与 7 个调用点一字未动**。
- `DraftGenerator.DraftTraitProfiles`：6 档草案的五维画像（各档原"超我"总量按语义分摊到 荣誉/仁慈/慷慨 ⇒ 两轨总体倾向一致、差别只在三支分配）。
- MCM 新设置项「**五特质性格画像（实验）**」`crt_set_trait_profile`（`TraitProfileEnabled`，默认 `false`，组内 `Order = 18`——实施前已 grep 全量 Order 取未占用值）；`HintText` 含**四态矩阵**。语言表 EN / CNs **各 +2 键**（`crt_set_trait_profile` / `crt_hint_trait_profile`）。
- 实机埋点（变更案 §4.6）：①`[性格画像] 五维开关=启用/停用`（每次运行一行）；②六处消费点各写全输入/中间量/阈值/结论；③**旧轨结论同写同一行**（`（三维轨=…）`），使"本变更改变了多少判定"可直接读数——`[决策·荣誉]` / `[决策·参拍]` / `[决策·协防]` / `[决策·协防·量]` / `[族性]…（三维→档）`。
- `[族性]` 新增 `画像唯一数=N/M，原始档位向量（勇/算/荣/仁/慷）…`；配套 `RoundtableEngine.RawTraitLevels`（**五维度取数的唯一口**，`GetClanTraitProfile` 一并改走它——红线：单一数据源）与诊断用 `GetClanRawTraitText`。**为何必须用原始向量**：归一化画像要**除以五维总和**，`(2,2,0,0,0)` 与 `(0,0,-1,-1,-1)` 会**碰撞**成同一画像，用归一化值去重会把"相对偏好相同"误报成"性格不同"。

### Changed
- **双线分家（用户冻结口径）**：**国情线**（国情指数 / 国情契合 / 国情倾向 / `CalculateClanSupport` 基线 / 支持度里的国情契合层）**一字不改**，仍走 `IndexWeights`（含 √3 补偿）；**领主决策线整体改走 5 维**——族性诊断 / 家族提案 / 各家族支持度 / 荣誉型判定（`FiefAuctionEngine.IsHonorable`）/ 参拍意愿（`WantsMoreLand`）/ 协防立场（`AutoApprove` + `ReliefWillingnessScale`）。六处均按 `TraitProfileEnabled` 分支，**旧轨一行未删、并列书写。**
- `DraftGenerator.DraftProfiles` **改名**为 `DraftNationalProfiles`（**数值逐项相等**，已与 `HEAD` 基线逐项核对——改名不改数）。
- 判定立场画像同步升维：`HonorStanceTrait = Normalize(0.25, 0.15, 0.30, 0.20, 0.10)`、`DefenseStanceTrait = Normalize(0.32, 0.18, 0.25, 0.15, 0.10)`、`LandHungerStance = Normalize(0.15, 0.40, 0.15, 0.15, 0.15)`。
- `FiefAuctionEngine.WantsMoreLand` 的裸比较 `Ego >= Super` **收拢**进决策模块（消除代码规范 §五"决策散落"违规）。
- 参与**有量纲**运算处**必须乘 `TraitToSharedScale`**（5 维点积中性值 1/5 vs 3 维 1/3）：否则支持度整体缩水 0.6 倍、政体阈值（8/12/20）被静默抬高致**决议集体落选**。

### Fixed
- `HintText` 初版漏写两开关的**四态矩阵**（变更案 §4.6 明确要求）→ 中英语言表 + `cs` 内联默认值**三处同步**补入。仅改文本，**键名与 `Order` 一字未动**（避免重置玩家值）。
- §7.2 验收指标一「**画像唯一数**」**原不可读数**（日志只有归一化画像）→ 补原始档位向量输出（见上 Added 末条）。

### Notes
- **关开关等价性（静态复核，逐行过 `git diff` 与 `HEAD` 基线）**：`DecisionModule` 旧签名一字未动；`DraftNationalProfiles` 数值逐项相等；L1 关态表达式与原式**逐字符相同**（日志串拼接后与原文一致）；L2 过滤规则抽为本地函数 `Allowed`（同谓词）；L3 关态同式（`TraitToSharedScale` 只在开态乘）；L4 / L5 / L6 关态分别回退 `Super > Ego` / `Ego >= Super` / `-20` 门槛与意愿倍数。
- **取证口径**：`[性格画像] 五维开关=停用｜…` 这行**必然**在改动前基线里不存在（埋点要求两态都写），故"零差异"对照须**先剔除该行**再逐行 diff（同 v1.3.0 的 `[决策模块] 开关=…` 行）。
- **L3 未加 `（旧轨=…）`**：它是**连续量**而非"判定"（§4.7"度量与决策分开放大"），其分歧经既有 `[裁定]` 行的 `支持` 分量逐档可读，故不额外造行。
- **部署**：`CalradiaRoundtable.dll / .pdb` + 中英 `crt_strings.xml` 同步到 `Modules\CalradiaRoundtable`，`_audit_deploy.ps1` 核对 **内容差异 none**；`_audit_keys.ps1` 核对 XML 键 EN / CNs 各 **57**、代码 `{=crt_` 引用集合 == 声明集合（**无漏键、无死键**）、`Localizer` `Zh`/`En` 各 **531** 键对等。
- **✅ 已用户实机验收（2026-09-20，用户口述"基本没问题"）**（§7.3 三步，日志取 `council_debug.log`）：①关开关出一份**基线日志** → 按上述取证口径剔行后 `diff` 须零差异；②开开关出一份 → 统计 §7.2 四项（**画像唯一数** / 个人最优档离散度 / 判定分歧率 / 新轨自洽）；③分封 / 协防 / 参拍各观察若干次。

---

## [Unreleased] - 2026-09-16（决策修复：`DefenseWillingnessGain` 误置 100 倍 / 「意愿 → 数量」退化成开关）

> **一句话**：上一批（决策模块 v1.3.0 第二轮「意愿 → 数量」）的代码里 `DefenseWillingnessGain` 写作 **`180f`**，
> 而同一段注释声明的数值口径 `[0.81, 1.21]` 反解出来是 **`1.8f`** ——**恰好大 100 倍**。
> 后果不是"更敏感"，而是**全部撞钳位**：实测 `意愿 ×K` **253 条全部等于 `0.60` 或 `1.40`、零中间值**，
> 连续通道**退化成二元开关**，**恰恰回到了这条轨道立起来时要摆脱的形态**。已修为 `1.8f`。

| 项 | 内容 |
|---|---|
| 性质 | **纯缺陷修复**（注释与实现不一致），**非玩法设计变更** |
| 改动 | `src/Core/DefenseRequestEngine.cs`：`DefenseWillingnessGain` `180f` → **`1.8f`**（全仓唯一引用处） |
| 未动 | `MinWillingness` / `MaxWillingness` **保留**（升级为"永不触发但必须存在"的防御，理由见下）；`DefenseStance`、门槛、`RelationToleranceScale` 一律未动 |
| 验证 | `dotnet build -c Debug` **0 警告 0 错误**；dev ↔ game **逐位一致**；`_audit_deploy.ps1` 未列出 DLL/PDB 差异 |
| DLL | **422400** B / `A806F052…9873`（2026-09-16 15:24，**取代 400384 为当前最新**） |
| 依据 | `docs/archive/变更案-v1.3.0.md` **§9.11**（含可复算判据） |

**为什么钳位"保留"而不是删掉**：修正后契合度理论区间 `[0.18, 0.50]` 映射为 `[0.72, 1.30]`，落在 `[0.6, 1.4]` 之内
⇒ **当前参数下永不触发**。但**正是它把这次事故降级了**——若不是钳位兜底，`180f` 会让 `goal = (int)(goal × 负数)` 变成负值，
判定直接倒向"派不出兵"，**一个性格极端的新家族就能让协防静默失效**。
**结论：钳位从"边界防御"升级为"事故降级器"，价值不降反升。**

---

## [1.2.1·明细 C] - 2026-09-24（批次 C · 展示层与说明文案）

> 用户 2026-09-24：「检查完 log 以后处理下一批次」。批次 A（跷跷板数值）/ B（大远征门槛）已**实机验证通过**（结论见本节末），本批收口**展示层与说明文案**。

| # | 项 | 内容 |
|---|---|---|
| 1 | **卡片第五行改「跷跷板双端读数」** | `M2CouncilSelectScreen.DailyLabel` 由原来的"国耗五档词（无/低/中/高/极高）"改为**纯数字双端**：左＝内政侧每日繁荣增量、右＝军事侧部队规模系数（建设 `+6\|0.80x`、骚扰 `0\|1.00x`、大远征 `-60\|2.00x`）。数值取自 `StanceBalance`（唯一数据源），且**语言无关** |
| 2 | **详情带补上"战力"一侧** | 明细带此前只有代价与内政数值、**完全没有战力** —— 玩家看得到选内政端要花多少影响力，却看不到要付什么战力代价。新增 `m2_stance_line`：`跷跷板：内政端（繁荣 +6/日）｜战力端（部队规模 0.80x）` |
| 3 | **MCM 说明改口径（原说明已与实现相反）** | 「动员代价强度」原文写"**除建设外都收**（防御起即有，随档位递增），每日侵蚀繁荣/忠诚/治安"——跷跷板下建设/防御是**增益**、骚扰是**零**，词义整个反了。改为按两端描述，三处同步：`RoundtableSettings` 的回退文案 ＋ `crt_strings.xml` 中/英 |
| 4 | **死键清理** | 删 `mobcost_none`（已无引用）＋ `m2_daily_none/low/mid/high/very_high` 五键（两条语言共 12 行）；新增 `m2_stance_line`（中英各 1 行）⇒ 中英键数**仍逐键对等** |
| 5 | **行标签同步** | `m2_card_row_labels` 第 5 行「日耗」→「内政/战力」（英 `Daily`→`Civic/War`）。**行数必须仍是 5**——prefab 里那对 120 高的两列控件一变行数就错位 |

**产物**：`CalradiaRoundtable.dll` **513024** B / SHA256 `B8BE04B99FCF54E46F6CE3164481D1C0FD9D8077B087477D236FD4A8D233C7F3`（2026-09-24 22:48:29）；`.pdb` **127980** B / `9D763148…16A2E`。构建 **0 警告 0 错误**。

> ⚠️ **部署状态**：`ModuleData\Languages\{CNs,EN}\crt_strings.xml` **已同步**（逐位一致）；**`dll` 未部署** ——
> `TaleWorlds.MountAndBlade.Launcher`（PID 31296）占用中（`Copy-Item` 抛 `IOException`）。关闭启动器后补复制 `dll` 即可。

**批次 A / B 的实机验收结论（留档，187+230 游戏日）**：档位分布 大远征 **46.6% → 10.2%**、远征 **0% → 16.2%**、骚扰 12.1% → 25.9%、防御 4.6% → 13.0%、袭击 4.8% → 10.1%、建设 32.0% → 24.5% —— **跷跷板五格全部被用起来**。门槛留痕 81 次（达标 14 / 未达标 67；原因含「无交战敌国」18、「单一敌国且敌军未入境、战事未满 84 天」12、「繁荣 <1000（城市已打空，先恢复）」6）。**无叠加**：9 王国 × 230 日，每（王国,日）恰好 1 行。繁荣首→末：南帝国 **386→1636**、阿塞莱 662→1174、西帝国 391→781、瓦兰迪亚 408→781、库赛特 1991→2330、诺德 1600→1978、斯特吉亚 449→663；唯一显著下滑者巴旦尼亚 **1689→1125** —— 它 209 天都在**袭击**档，正是设计预期。

---

## [1.2.1·明细 B] - 2026-09-24（大远征独立化 · 硬性门槛）

> 用户 2026-09-24 定策：「把大远征独立化，给出几个硬性标准，达标了再大远征；国情倾向里也做一样的处理。」
> 依据：实机日志（187 游戏日）显示 AI 把 **46.8%** 的天数挂在大远征（西帝国 **168/186** 天、斯特吉亚 **167/186**），
> 全图繁荣被压到下限带（**代价退化**——到底后再也掉不动），而中间档「远征」**0 天**出现。

**本批做了什么**：

| # | 项 | 内容 |
|---|---|---|
| 1 | **新增大远征准入门槛** | `Core/GreatExpeditionGate.cs`：**2 必须**（在战 ／ 忠诚 ≥35 且 繁荣水位 ≥1000）＋ **3 择一**（敌国 ≥2 ／ 敌军入境 ／ 久战 ≥84 天）；全部读既有数据，**不新增存档字段** |
| 2 | **四处单点收口** | `GetAvailableResolutions`（不进候选）、`IsFeasible`（不可提交，**玩家与 AI 同规**）、`GetNationalTendency`（**国情倾向同样过滤**）、`BuildDiagnosticLine`（追加 `\| 大远征 达标/未达标（原因）`） |
| 3 | **口径同源** | 门槛的"忠诚"用 `RoundtableEngine.CalculateLoyaltyScore`（由 `private` 放开为 `public`，与 `[圆桌会议]` 诊断行**同数**）；"繁荣水位"新增 `AverageProsperity`（**原生刻度均值**）；"敌军入境"复用 `DefenseRequestEngine.IsSettlementThreatened`（与协防同 ThreatRadius = 35 口径） |

**产物**：`CalradiaRoundtable.dll` **513024** B / SHA256 `6AE99ADF823C78CD01851CA72D5D02CFEFCBFBC432F6BDB3D51398F8E40AF188`（2026-09-24 12:14:44）；`.pdb` **127984** B / `9C688BF0…B77499`。构建 **0 警告 0 错误**。

> ✅ **已部署**（2026-09-24）：`Modules\CalradiaRoundtable\` 的 `dll` / `pdb` 与源码产物 **SHA256 逐位一致**。
> 过程留痕：首次复制被 `TaleWorlds.MountAndBlade.Launcher`（PID 384）占用模块目录的 DLL，`Copy-Item` 抛 `IOException`
> —— 又一次「**编译 ≠ 部署**」的实证：**部署前必须确认启动器与游戏都已退出**，且复制后一定要核对哈希（本次是靠报错才发现，若换作静默失败就会白测一轮）。

**验收**：`grep "大远征 " council_debug.log` 看诊断行是否给出原因；对照全局档位分布（目标：**远征 > 0%**、大远征显著下降）。

---

## [1.2.1·明细 A] - 2026-09-23（档位跷跷板 · 批次 A · 数值骨架）

> **在制，未发版**；`SubModule.xml` 的 `<Version>` **一字未动**（维护期口径：以 `v1.2.0` 为基线的机制补正）。
> 需求来源（用户 2026-09-23 定稿）：`docs\archive\变更案-2026-09-23-档位跷跷板.md`。
> 存档：**不新增任何字段**，读旧档即生效。

**动因（反编译实证，1.5.2）**：用户反馈"骚扰/袭击档位下繁荣度几乎不增长"——核实为**量级越界**，**不是政策叠加**。
原生城镇繁荣日增上限只有 **+6**（且仅繁荣 &lt;1500 时可得；1500~6000 几乎只剩粮食项 +0~2），而旧实现骚扰即 −12/天、袭击 −27/天 ⇒ **任何战时档位必然负增长**（垃圾档位设计冲突）。三处反证：全仓 `Prosperity` 仅一处写入（`StateManager:498`）；`CurrentResolution` 四处赋值全是替换、每日现读；实机 `council_debug.log` 420 条 `[动员代价]` 数值与公式逐位吻合、无放大。

**本批做了什么（批次 A · 数值骨架）**：

| # | 项 | 内容 |
|---|---|---|
| 1 | **新增单一数据源** | `Core/StanceBalance.cs`：六档 → 内政侧（繁荣/忠诚/治安/民兵/属村户数）与军事侧（军团规模）**唯一一份表** ＋ 软顶/下限；`MobilizationPatches` 的军团规模系数一并收拢（**取值一字未改**，纯搬移） |
| 2 | **每日结算改跷跷板** | `StateManager.ApplyMobilizationCost` → `ApplyStanceEffects`。骚扰＝**全零**（中轴）；建设 +6 繁荣 / +0.5 忠诚治安 / +2 民兵 / **+3 属村户数**；防御 +3 / +0.25 / +1 / +2；袭击 −5 / −0.25 / −0.30 / −1 / −1；远征 **−15** / −0.60 / −0.70 / −2 / −2；大远征 −60 / −0.60 / −0.70 / **+10 民兵** / −3 户数 |
| 3 | **正增益必须封顶** | 城镇繁荣 6000 / 城堡 3000 / 忠诚治安 100 / 属村户数 1200（原生挡不住 +6：城镇繁荣 &gt;6000 只有 −1 的反向项）；**单侧限位**——已越限的既有值不因增益被拉回（否则"建设"会削掉原生已长成的繁荣） |
| 4 | **不再看战争状态** | 移除原「和平期不收代价」的 `anyWar` 闸门（变更案 §3.5）：效果**持续到下次开会被更换为止** |
| 5 | **唯一档位埋点** | 每王国每日一行 `[档位生效]`：档位 ＋ 唯一来源 ＋ 各项数值 ＋ 均繁荣/均忠诚/均治安（万一出现叠加，该行会同时暴露两个档位） |
| 6 | **顺带订正** | 忠诚/治安下限 **15 → 30**（原生惩罚线 25 / 贪腐线 50、25，15 等于把城市永久钉在原生惩罚带）；城堡繁荣下限 300；协防「代价由被协防地区繁荣度承担」的**陈旧文案**（中英 ＋ `DefenseCouncilUI` / `DefenseRequestEngine` 两处注释——实现自 2026-09-10 起已不扣繁荣） |
| 7 | **UI 摘要改口径** | `mobcost_daily`（中英）改为「+ 增益 / − 损耗」双向显示，并补入民兵与属村户数两项 |

**产物**：`CalradiaRoundtable.dll` **511488** B / SHA256 `B0714B564028C371710BD2D1E0F71F92D11C2FE175E74E1A9F8DD663FD8CDBF5`（2026-09-23 20:54:19；`.pdb` **127180** B / `803D7A2B…2C4B`）。
已部署到 `Modules\CalradiaRoundtable\`：`dll` / `pdb` / `README.txt` 与源码产物 **SHA256 逐位一致**（顺带把部署目录里落后的 `README.txt` 由 16955 B 追平到 19123 B）。构建 **0 警告 0 错误**。

**实机验收口径**：开档跑 5 个游戏日，`grep "\[档位生效\]" council_debug.log` —— 建设档应付繁荣/民兵/属村户数上行，骚扰档持平（原生日增全额保留），远征档明确下滑；再把 MCM「动员代价强度」设 0 作反证（全部效果同时消失）。

**未闭环（下次续做）**：批次 B（AI 决策：`GetClanProposal` 注入机会成本判分 ＋ `[跷跷板]` 埋点）与批次 C（六档详情带双向刻度、MCM 说明、`mobcost_none` 死键清理）。

---

## [Unreleased] - 2026-09-25（立族动议两条断链修复 · 玩家封臣的动议无人裁 ＋ AI 自批不执行）

> **来源**：用户实测反馈「君主只有一座城的时候我从我的领地拆地新建家族，君主不审批」，要求查日志。
> **结论**：**不是**"君主封地太少"，而是**两级链只有"玩家当君主"这一支落地了**——另一支（玩家是封臣 / AI 家族）**两条腿都断**。

**两条断链（代码 ＋ 实测双证）**

| # | 现象 | 根因 |
|---|---|---|
| ① | 玩家（**封臣**）提的立族动议产出后**永远停在"待批"** | AI 侧唯一裁决点（`ClanFoundationEngine.ProduceAiMotions`）**只批自己刚产出的那一条**，且挑源家族时**显式跳过 `Clan.PlayerClan`**；玩家侧的审批界面又只在 `IsPlayerRuler` 时才出现（`PrivyCouncilUI` 的「待批动议」项）⇒ **玩家封臣的动议无人可裁** |
| ② | AI 王国"自批通过"**从没建出过家族** | `Found()`（整段装配序列）全仓**只有一个调用点**——玩家审批界面 `ClanMotionUI.DecideApprove`；AI 那一路只 `Decide()` 一句就写"待执行"，**没有任何执行者** |

**实测证据**（`council_debug.log`，覆盖 09-08~09-25）
- `[御前会议] 对话判定(token=hero_main_options)：对方=哈尔达尔 我方是君主=False 对方是统治家族=True → 显示` ⇒ 玩家为**封臣**；
- 两条动议（`player_faction_26481_6` / `player_faction_26489_8`，代价轨**地轨**、拟拆自家封地「西比尔」）产出后**无任何后续裁决行**；同期 AI 自己的动议却有 `[立族·审批] … AI 君主自批通过`;
- `[立族·审批]` **354 条**（全部标 **待执行**）↔ `[立族·成立]` **0 条**（09-21 之后）＋ `[存档] 已恢复 342 条立族动议`（只进不出）。

**修法（四条）**

| # | 项 | 内容 |
|---|---|---|
| 1 | **AI 君主受理待批动议** | 新增 `ClanFoundationEngine.ResolvePendingMotions()`，由 `ProduceAiMotions` 在**同一会议窗口**内调用（**红线 7：不新增触发源**）：结算**非本次产出**的待批动议——**这就是玩家封臣的请求被受理的入口**；玩家是君主时**一律不介入**（审批权在玩家手上，AI 不代行） |
| 2 | **批准即执行** | 新增 `ExecuteMotion()`（`Found()` 的**第二个调用点**）：裁决后**当场建族**，失败**整段回滚**并留痕；来源是玩家家族时**把结果播报回玩家**（`Localizer` 中英各新增 6 键：批准地轨 / 批准钱轨 / 否决 / 过期 / 无地可划原因 / 积压清理） |
| 3 | **钱轨无地 ⇒ 否决 ＋ 君主自留 1 块** | `PickRulerFief` 改为"划完仍须自留 `RulerFiefKeepMin = 1` 块"；划不出就**否决**——旧版记"已批准（封地未定，待执行时补选）"，而执行侧根本没有"补选"这一步 ⇒ 空头批文。**正对用户"君主只有一座城"的直觉** |
| 4 | **时效 ＋ 上限 ＋ 积压清理** | `MotionExpiryDays = 10`（游戏日）超时**过期作废**，新增状态 `ClanMotionStatus.Expired = 3`（与"否决"分开记：**没人裁 ≠ 君主不准**）；`MaxMotionsPerCouncil = 2`（条/国/次，**玩家家族优先**，防 AI 积压把玩家挤到队尾）；**一次性存量清理** `ClanMotionRegistry.PurgeBacklog()` 挂在"读档后首个 tick"（`RoundtableBehavior`，新存档标记 `calradia_roundtable_motionpurge_v1`，**只跑一次**）——否则修好 ② 之后那 342 条会在下次会议**集体批准并执行 ⇒ 凭空冒出几百个家族** |

**口径（用户 2026-09-25 裁决）**：时效 **10 游戏日**、上限 **2 条/国/次**、玩家那条 pending 动议**一并作废、重新提**。

**产物**：`CalradiaRoundtable.dll` **518656** B / SHA256 `EC808ACB464FACBEA8C4771B416D6B04CF992F09A0445FA82DA6A6329634990B`（2026-09-25 14:38:19；`.pdb` **129004** B / `29EFE66EB2950C4D87DE4C3BD40E7985AB924B99D1C60A114478993F82BACECD`）。
已部署到 `Modules\CalradiaRoundtable\`：`dll` / `pdb` **两侧 SHA256 逐位一致**（顺带把此前**掉队的 `.pdb`** 追平），`_audit_deploy.ps1` ⇒ `[1] MISSING = none` / `[2] CONTENT DIFFERS = none`。构建 **0 警告 0 错误**（Release）。⚠️ **`SubModule.xml` `<Version>` 一字未动**（存档兼容开关，冻结在 `v1.2.0.0`）。

**实机验收口径**：开档后 `grep "立族·积压清理" council_debug.log` 应见**恰好一次**清理行（含待批 / 已批未执行条数）；此后以**封臣**身份经家族会议提一条立族动议，跑到下一次御前会议，应见 `[立族·审批] … AI 君主自批通过动议 player_faction_…` ＋ `｜**执行建族**`，并收到一次播报。**反证**：关掉 MCM 立族总开关，上述两类行**都不应出现**（关态零新增）。

**未闭环**：① **尚未对外发版**（Steam `ChangeNotes` / 工坊正文 / GitHub Release / 包内 `README.txt` 本轮**一律未动**，等定版指令）；② 「挂起再补弹」那类路径（`PlayerCouncilPending`）未复查是否有同类"提了没人管"；③ 本文所据的实机日志（14.4 MB / 09-08~09-25）留档于游戏模块 `bin\Win64_Shipping_Client\council_debug.log`，未入库；④ ~~时效与会议节奏的口径冲突待裁决~~ ⇒ **已于 2026-09-25 当日定案：受理改为"提出后满 3 天"**（见下方 ✅ 定案块）。

---

**⚠️ 同日追加（用户第一次实测反馈后 · 2026-09-25）**

新版本**确已生效**：开档即见 `[立族·积压清理] 一次性迁移完成：作废 346 条历史动议（待批 3 / 已批准未执行 343）`，且北帝国新家族 `泽巴勒斯` **真的建出来了**（`Tier=2`／随迁 4 人＋注入 3 名定制 NPC／`castle_EN5` 阿特里翁堡／`地轨` 全链走通，含 `[立族·代价]` 与 `[立族·独立]` 两行留痕）⇒ **地轨全链闭合**。但实测同时暴露三处（**第 7 条是本批自曝**）：

| # | 现象（实测） | 根因 | 修法 |
|---|---|---|---|
| 5 | **钱轨全军覆没**：`[立族·审批] … 执行建族` 紧接 `[立族·成立] 中止：封地 castle_comp_B8 / castle_comp_V4 解析不到` | `PickRulerFief` 取的是 **`Town.StringId`**，而 `Clan.Fiefs` 的元素是 `Town`——实测（NavalDLC 地图）`castle_V4`（据点）↔ `castle_comp_V4`（Town）⇒ 该 id **任何 `Settlement` 都不匹配**。⚠️ **是旧版就有的错**（只是此前从无执行者，一直没爆）；玩家君主侧选地走 `FiefCouncilUI.CandidateSettlements`（本就是 Settlement），故**只有 AI 侧中招** | 改取 **`Town.Settlement.StringId`**（与 `SourceOwnFiefs` / `FiefAuctionEngine` 同口径） |
| 6 | 执行失败后动议停在 `已批准`，**再也不会被处理**（死批文） | `PendingFor` 只筛待批 ⇒ 那条批文谁都再也看不到 | 新增 `ClanMotionRegistry.Revert()`：执行未成功 ⇒ **退回待批**（下次会议重试，超时效则作废） |
| 7 | **时效抢在裁决之前把动议清掉**（本批自曝）：sweep 只在会议窗口内跑，而"超时作废"原排在裁决之前 ⇒ 一条等了很久、**这次会议终于轮到**的动议会被**先作废**，等于永远轮不到它 | 顺序错 | 改为 **先裁后清**：本轮已裁者（含"批了但没建成、已回退待批"的）记入 `handled`，不再清 |

> ⚠️ **实测发现的口径冲突（已由用户当日裁决）**：**和平期兜底会议间隔 = 84 天**（`DaysPerYear 84 × PeaceCouncilIntervalYears`），而**动议时效 = 10 游戏日** ⇒ 长期和平的王国里，动议**几乎必然在下一个会议之前过期**——"提了没人管"会以另一种形式回来。另需记明一条**设计事实**（用户 2026-09-25 二次反馈"是不是漏了审批按钮"）：**封臣身份下没有审批按钮**——`PrivyCouncilUI` 的「待批动议」项只在 `IsPlayerRuler` 时出现；玩家封臣的动议**由 AI 君主裁决**（实测：用户 14:47 重提，诺德上次开会为 14:26 ⇒ 当时"没审批"属**预期行为**）。

**✅ 定案（用户 2026-09-25 当日拍板）：受理改为"提出后满 3 天"** —— 用户原话：「把审批改为提出后三天审批……和平或者长期战争的影响很大」。

| 项 | 改前 | 改后 |
|---|---|---|
| **受理触发** | 只在**御前会议窗口**内（随 AI 提议搭顺风车） | **每日**（`RoundtableBehavior.OnDailyTick` → `ResolvePendingMotions`） |
| **受理时限** | 无（等到开会） | **提出后满 `MotionApprovalDelayDays = 3` 天即裁**；未到期的留在待批（**正常等待期，非积压**） |
| **每国上限** | 每场会议 2 条 | 每国**每日** 2 条（`MaxMotionsPerSweep`） |
| **AI 自批** | 产出即自批（静默、且**不执行**） | **产出即止**（`[立族·待裁]` 留痕）⇒ **3 天后**由 AI 君主裁决**并当场建族** |
| **时效 10 天** | 主判据 | **退化为兜底**（只对"排不上队/裁决不了"的生效） |
| **红线 7** | 立族只搭会议顺风车 | **修订**：**提议**仍只在会议窗口（不新增开会理由）；**受理**与会议解耦。即"开会决定要不要提；提了多久给答复"另算 |

**追加产物**：`CalradiaRoundtable.dll` **519680** B / SHA256 `E1FB2F4E716BB228EE508A1C8D20B89EF31C74A444D7DAB63E5D74E8C06E9365`（2026-09-25 14:57:49；`.pdb` **134144** B / `D8F0B54BD098925CE5330C731090A66CCAFEEAFA9DC59FA3A191C38490FEFC0D`）。构建 **0 警告 0 错误**（Release）。
✅ **已部署**：`dll` / `pdb` 与源码产物 **SHA256 逐位一致**（14:52 那次被运行中的游戏占用而未成，用户退出游戏后本次补上；`.bak` 依次留存 14:38 与 14:52 两版）。
**实机验收口径（增量）**：封臣身份提一条动议 ⇒ 当日应见 `[立族·待裁] … **满 3 天即裁**`；第 N+3 天的每日 tick 应见 `[立族·审批] … **执行建族**`（钱轨**不再**出现"解析不到"中止行；执行失败则见 `**已退回待批**`）。**反证**：时限内的等待是正常的，日志应写 `[立族·受理] … 有 N 条动议未到时限（须满 3 天，本日不裁决）`，而**不该**出现任何裁决行。

**同日追加 ②（用户二次反馈「还是没审核，我提动议以后等了三天没反应」后 · 2026-09-25）**

实测复核 ⇒ **机制是通的，那次是"排期未到"**：

| 动议 | 提案日 | 在 day 26535 的年龄 | 实测结果 |
|---|---|---|---|
| 用户 `player_faction_26533_19` | **26533** | **2**（< 3） | 正确判为"未到时限"，**将于第 26536 天开裁** |
| 诺德 AI `clan_nord_3_26532_18` | 26532 | **3**（≥ 3） | **已裁 ＋ 真的建出「里芬」**：`授封地 castle_ES8`／**钱轨 50000/50000**／`成立日 26535` ⇒ **钱轨 id 那个坑确认修好** |

用户"等了三天"的印象，来自 **14:08 / 14:28 / 14:44 那三条动议**——它们正是积压清理里被作废的 **`待批 3`**（用户自己选的"一并作废、重新提"），16:00 重提的 `player_faction_26533_19` 才是新的那条。

**据此补两条可观测性（不改任何判定口径）**：

| # | 项 | 内容 |
|---|---|---|
| 8 | **受理回执带排期** | `ClanMeetingUI` 产出动议的播报改为三态带排期：**AI 君主受理 ⇒ "君主将于 {0} 天后（第 {1} 天）裁决——不必等御前会议（和平期照来）"**；**玩家是君主 ⇒ "由你在御前会议裁决（AI 不代行）"**；**未入国 ⇒ "暂无君主可裁"**（`Localizer` 中英各 +3 键 `motion_schedule_*`；原 `clan_found_motion_created_*` 改带 `{2}` 排期参数）。理由：受理与会议解耦后，回执不带"何时给答复"，"提了没人管"就会以另一种形式回来 |
| 9 | **未到时限也打排期** | `[立族·受理] … 有 N 条动议未到时限` 追加 `｜最早一条 <id>（提案日 N）**第 M 天开裁**（还需 K 天）`——免得把**正常等待**误判成"没反应" |

**追加②产物**：`CalradiaRoundtable.dll` **521216** B / SHA256 `F98EF228C6F983193DEEAF744D41493F8A9CCC5997D902861AB741114CC5DB5C`（2026-09-25 16:29:30）。构建 **0 警告 0 错误**；已部署 `dll`/`pdb` 两侧 SHA256 逐位一致，`_audit_deploy.ps1` ⇒ `[1] MISSING = none` / `[2] CONTENT DIFFERS = none`；`_audit_keys.ps1` ⇒ `Localizer Zh=631 En=631`（[E] 差集空）。

---

**同日追加 ③（用户第三次反馈「新生成的家族，生成的 NPC 文化要跟着家主的文化生成，不能家主是库塞特文化的，家里其他人还是诺德人」· 2026-09-25）**

**根因**：新家族的**族性文化取的是母家文化**（`source.Culture`）——旧注释的理由是"两级链下 A/B 路径都是 `source.Culture`"，但它默认了"**家主 = 母家一员、文化同源**"。三条路能打破这个假设（用户实机命中的是第 ② 条）：

| # | 情形 | 后果 |
|---|---|---|
| ① | **外嫁 / 入赘**：家主本人是外族嫁进来的，族谱上仍属本家 | 同上错位 |
| ② | **B 路径（玩家指派同伴）**：同伴可以是**任意文化**（用户家族诺德、指派的却是**库塞特同伴**） | **族名 / 家族旗 / 3 名注入 NPC 全按诺德生成，而家主是库赛特** |
| ③ | 立族前文化被改动的其它罕见路径 | 同上 |

**修法**：`var culture = members[0].Culture ?? source.Culture;` —— **认家主（新族长）**：`members[0]` 既是 ⑧ 的第一位随迁者、又是 ⑩ `SetLeader(migrated[0])` 的那一位（`BuildMigrateSet` 把主候选放在首位，见其注释）⇒ 它就是新族长。**"族名 / 家族旗 / `Clan.Culture` / 3 名定制 NPC" 四者一起跟家主走**（四者本就共用这一个 `culture` 局部量，故一处订正即全链一致）。
**明确不做**：**随迁的真实英雄一律不改文化**（他们带着自己的出身文化进新家；改名 / 改貌 / 改文化都不做）——本条只管"**新家族的族性**"。
**留痕**（红线 4）：`[立族·成立]` 行新增 `**族性文化 <id>（认家主 X／母家 Y）**`，一眼可核对"族性是否跟家主走"。
**产物**：`CalradiaRoundtable.dll` **521216** B / SHA256 `AE869B9E2064C0FDDC3874980D6869B64715AF3C720A98B008BB39F240E137F8`（2026-09-25 17:17:19）。构建 **0 警告 0 错误**。
✅ **已部署**（用户裁决"**不用追溯老档，先部署**"）：`dll`（`AE869B9E…`）/ `pdb`（`0188BBEF…`）与源码产物 **SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1] MISSING = none` / `[2] CONTENT DIFFERS = none`。⚠️ **`<Version>` 一字未动**；⚠️ **老档不做自愈**（用户裁决）——本次订正**只影响今后新建的家族**，存档里已建出的跨文化家族不回溯。
**实机验收口径**：指派一名**与家主不同文化**的同伴立族（或等 AI 分家出跨文化家主）⇒ `[立族·成立]` 行的 `族性文化` 应等于**家主**的文化（不再是母家），且三行 `定制 NPC[n]` 的模板 / 名字 / 装备文化**与之一致**。

---

**同日追加 ④（用户第四次反馈 · **实机截图取证**：「阿塞莱顶级兵是骑兵，战将模板给了个弓手」· 2026-09-25）**

**取证**（用户百科截图 ＋ `council_debug.log` 双向对上；阿塞莱新族 `巴努·赫沙尔`，成立日 26545）：

| NPC | 档位 | 技能模板 | 复刻的兵种 | 判定 |
|---|---|---|---|---|
| 苏忒因 | Vanguard | `clanfound_lord_aserai`（战技 100／弓 10） | `mamluke_palace_guard`（**步兵** 26，双手杖） | ✅ 一致 |
| **于哈**（用户截图那位） | **Ranger** | **`clanfound_lord_spare_ranged`（弓 210／弩 180）** | **`aserai_vanguard_faris`（骑兵 31，骑枪）** | ❌ **技能与装备脱钩** |
| 纳松 | Steward | `clanfound_lord_spare_statesman`（文治 210） | `aserai_mameluke_heavy_cavalry`（**弓骑** 26，反曲弓） | ✅ 大体一致 |

**根因**：**技能模板按数组下标死绑**（`0→主模板 / 1→弓手模板 / 2→总管模板`），而装备由**另一张表**（`RoleTroopClassPreference`）按文化兵种树挑 ⇒ 两边各说各话：`Ranger` 档只要在该文化复刻到**近战兵**（如阿塞莱顶级兵 `aserai_vanguard_faris` 骑兵），就得到"**弓 210 的技能 ＋ 抱骑枪的装备**"——用户截图里"弓 158 ＋ 长杆 186 同时虚高"正是它的实机表现。⚠️ ㉞ 只补了"**缺骑文化**"那一侧（末位补 `Ranged`），"**有骑兵文化**"这一侧从未对齐。

**修法**：**技能模板跟着"本档实际复刻的兵种类别"走**（新方法 `PickTemplateForRole`）——**远程类**（`Ranged`/`HorseArcher`）⇒ 模板 B（弓手统领）；**近战类**（`Infantry`/`Cavalry`）⇒ 该文化**主模板 A**（战技 100／骑术 100／弓 10）；**总管档**恒模板 C。实现上把"选兵"提到造人**之前**（`InjectCustomNpcs`：先挑兵 → 按类别定模板 → 造人 → 用**同一个兵种**配装；`AssignNpcEquipment` 新增 `presetTroop` 入参），保证"模板与装备**必然同源**"。
⚠️ **未改**：加点表数值一字未改；装备取向表一字未改（仍是用户 2026-09-21 口述那套）——只把"模板 ↔ 装备"从"按下标死绑"改成"**按装备类别反推**"。
⚠️ **已知取舍**：骑兵文化下"战将（步兵）"与"统帅（骑兵）"会**共用主模板 A** ⇒ 两人技能数值相同；要彻底区分需**另立"骑兵统领"模板**（新数值待用户给定，Σ 口径见加点表 §0）。
**产物**：`CalradiaRoundtable.dll` **521216** B / SHA256 `DF80564284FA6A2DECB03EDD…`（2026-09-25 17:45:45）。构建 **0 警告 0 错误**；已部署且两侧 SHA256 逐位一致。
**实机验收口径**：阿塞莱（或任意有骑兵的文化）新立一族 ⇒ `[立族·成立] … 配装｜档位 Ranger｜…（兵种类别 Cavalry，等级 …）` 那一行对应的 `定制 NPC[2] … 模板` 应为 **`clanfound_lord_<该文化>`（主模板）**，**不再**是 `clanfound_lord_spare_ranged`；**只有当该档复刻到 `Ranged`/`HorseArcher` 时**才应出现 `spare_ranged`。

---

**同日追加 ⑤（用户第五次反馈：「**肯定要分一套，要不然就等于没有统帅了**」· 2026-09-25）**

**新建「模板 D · 骑兵统领」**（`clanfound_lord_spare_cavalry`，模板总数 **10 → 11 套**）：

| 项 | 值 |
|---|---|
| 定位 | **近战骑兵的统领** —— 长杆 **210** ＋ 骑术 **210** **双满**（本行身份）；**弓只给 10**（骑兵不练弓）；投掷 100 作马上副手；文治 180 档 |
| Σ | **1920**（与模板 A / B **同预算** —— 是把模板 A 的均衡**重新分配**，不是加预算：长杆 100→210、骑术 100→210、单手 100→150、投掷 10→100；双手 100→10、跑动 100→70、魅力 160→100、管理/医疗/工程 240→180） |
| `default_group` | `Cavalry` |

**为什么必须分一套**：④ 把"技能模板"改成"**跟着该档复刻的兵种类别走**"之后，骑兵文化下**统帅档**复刻到 `Cavalry` 兵种；若那时回退主模板 A，则"**战将（步兵）**"与"**统帅（骑兵）**"**技能数值完全相同** ⇒ **统帅这个角色等于不存在**（用户原话）。

**分发规则**（`ClanFoundationEngine.PickTemplateForRole` · 单一数据源）：

| 该档实际复刻到的类别 | 用哪套模板 |
|---|---|
| `Ranged` / `HorseArcher`（远程） | 模板 B 弓手统领 |
| **`Cavalry`（近战骑兵）** | **模板 D 骑兵统领（本次新增）** |
| `Infantry`（步兵） | 该文化主模板 A |
| （总管档，恒） | 模板 C 内政总管 |

⚠️ 模板 D 对象缺失（未部署 / 未注册）时**退回主模板 A**，不会留空。
**产物**：`CalradiaRoundtable.dll` **521728** B / SHA256 `941BA55C55579F5FF2A0…`（17:59:54）；模板 XML **30695** B / `57248D010FB655415380…`（**11 个 `NPCCharacter`，已用 `[xml]` 校验合法性**——写歪会被静默丢整份文档，见该文件头）。构建 **0 警告 0 错误**；**已部署 `dll` ＋ `pdb` ＋ 模板 XML**，两侧 SHA256 逐位一致；`_audit_deploy.ps1` ⇒ `[1] MISSING = none` / `[2] CONTENT DIFFERS = none`。
**实机验收口径**：骑兵文化（如阿塞莱）新立一族 ⇒ `[立族·成立] 定制 NPC[2] …｜档位 Ranger｜模板 clanfound_lord_spare_cavalry`，且该 NPC 百科上**长杆 / 骑术高、弓极低**（对比：修复前是"弓 158 ＋ 长杆 186 同时虚高"）；复刻到远程兵的文化仍见 `spare_ranged`。

---

**同日追加 ⑥（用户指正「**C 段流程前后反了**」· 2026-09-25）**

用户给的顺序：**`4-6-7-8-10-1-3-2-12-5-9-11-13`**（造人→文化→外观→性格→取名→档位→模板→兵种→装备→**激活**→落位→已知悉→日志）。逐项核对结论：

| 项 | 代码原状 | 判定 |
|---|---|---|
| 4 / 6 / 7 / 8 / 12 / 13（造人 / 文化 / 外观 / 性格 / 装备 / 日志） | 一致 | ✅ |
| **5 激活（`ChangeState(Active)`）** | 原在**造人后的第一步** | ❌ **用户指正成立** —— 见下方反编译实证 |
| 1 / 2 / 3（档位 / 选兵 / 选模板） | 在**造人之前** | ⚠️ **不能挪**：模板是 `HeroCreator.CreateSpecialHero` 的**入参**，没有它造不出人（若要"先造人再定技能"，那是把技能从模板搬到运行时的**另一条路线**，需另立批次） |
| 9 落位 / 11 已知悉 | 9 在取名前、11 在装备前 | ✅ 位置自由：`SettleNpcInSettlement` 只写 `StayingInSettlement`；`MarkKnownToPlayer` 只要求"在取名之后" |

**反编译实证（本轮修复依据）** —— `Hero.ChangeState`（`TaleWorlds.CampaignSystem.dll`）：
```csharp
_heroState = newState;
_clan?.OnHeroChangedState(this, heroState);                                // 家族侧
Campaign.Current.CampaignObjectManager.HeroStateChanged(this, heroState);  // 对象管理器侧
switch (newState) { case Active:
    CampaignEventDispatcher.Instance.OnHeroActivated(this, heroState);     // ★ 全局事件广播
}
```
⇒ **它不是"改个标志位"，而是向整个世界宣告"此人已就位"**。旧版把它放在造人后**第一步** ⇒ 原生各方收到的是"**文化＝模板占位 `empire`、名字＝模板名、装备＝模板自带、性格＝0**"的**半成品**；而此后我们再改文化 / 外观 / 名字 / 装备时**再没有任何事件通知**（原生缓存 / 百科 / 家族 VM 不会刷新）⇒ 这正是"**名字与文化对不上、面板数据看着怪、家族页异常**"这类症状**反复出现**的机制来源（前几轮我们一直在治它的下游表现）。

**修法**（`InjectCustomNpcs` 每人循环内）：
档位 → 选兵 → 选模板 → **造人** → `hero.Culture` → 外观 → 性格 → **取名** → **装备** → **激活** → 落位 → 已知悉 → 日志。
即"**先成品、再面世**"——一次广播就是一个成品。

**安全性验证（两处，均反编译确认）**：
- 原生 `Helpers.EquipmentHelper.AssignHeroEquipmentFromEquipment` 是**纯槽位拷贝**（`for (i<12) target[i] = new EquipmentElement(...)`），**不读 `HeroState`、不触发事件** ⇒ 装备排在激活之前**安全** ✓；
- 取名依赖 `hero.Clan.AliveLords` 与 `HomeSettlement`，两者在 `CreateSpecialHero` 内部即已就绪 ⇒ 取名无需等待激活 ✓；
- 家族页过滤 `!IsNotSpawned` 的硬要求仍在**同一次调用内**满足（㉝ 不受影响）✓。

⚠️ **残留（原生不可控）**：`CreateSpecialHero` **内部**就会 `hero.Clan = clan` 并派发**家族级**通知，那一次广播时他仍是半成品——该段在原生内部，MOD 无法延后。
**产物**：`CalradiaRoundtable.dll` **521728** B / SHA256 `663814F04B93D1AC8BD9EFAD…`（2026-09-25 18:09:21）。构建 **0 警告 0 错误**；已部署、两侧 SHA256 逐位一致，`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none。
**实机验收口径**：新立一族 ⇒ 日志 `定制 NPC[n] …｜战装/平装槽位满 · 性格三正两负 · 状态 Active`（同前）；**关键差别**：立刻打开家族页 / 百科，应**一次性显示正确**的名字、文化、装备与性格（"先广播半成品、再改属性"的窗口已消除）。

---

## [Unreleased] - 2026-09-25（二）（立族定制 NPC · 技能体系重构：模板 11 套 → **4 壳 ＋ 正交两表**）

> **来源**：用户提出「模板只需要四套……**步兵/骑兵/弓手/弓骑** 这是**战斗技能模板**，再加**内政模板三套**战将/总管/统帅，
> 两套模板**交互**自然产生变化；文化为诺德就去掉骑兵与弓骑兵；海战三属性随机加、**总和不超过 350**——
> 你干嘛非得什么都做一套 XML，**装备都能套用了，技能不是一样交叉套一下**」。
> **结论**：**成立**。当日走完全流程（求证 → 改码 → 构建 → 部署 → 文档）。

**先求证再动手（三条硬证据，均当日反射 / 实测）**

| # | 问题 | 结论 |
|---|---|---|
| 1 | 技能能不能"造人后再写"？ | **能**。反射 `TaleWorlds.CampaignSystem.dll`：`Hero.ClearSkills()` / `Hero.SetSkillValue(SkillObject,int)` / `Hero.Level`（**public 字段**）/ `HeroDeveloper.AddAttribute`·`AddFocus`·`UnspentFocusPoints`(setter) **全为 public**；而 `SetInitialLevelFromSkills()` / `DistributeUnspentFocusPoints()` 是 **internal**（调不到，见下方"已知偏差"） |
| 2 | 那"壳"要几个？ | **4 个**。`default_group`（默认编队）**运行时改不了**：`CharacterObject` 只有 `GetFormationClass()`、无 setter，且模板对象**被所有英雄共享** ⇒ 只能"一编队一壳"；**内政三套不必进 XML** |
| 3 | 海战三技能是什么？ | 真身 **`Mariner`（水兵）/ `Boatswain`（大副）/ `Shipmaster`（船长）**（不是 `Captain`——那是物品 `captain_sword`）。`TaleWorlds.Core.DefaultSkills` 常驻的**只有原版 18 项**，这三项由 **`NavalDLC.dll` 注册** ⇒ **不装 War Sails 时取不到，必须整组跳过** |

**改动（两条链：XML 只留壳；数值归一进代码）**

| # | 项 | 落点 |
|---|---|---|
| 1 | **XML：11 套 → 4 个壳 ＋ 冻结区** | `ModuleData/clanfound_npc_templates.xml`：新增 `clanfound_lord_shell_{infantry,cavalry,ranged,horsearcher}`（各只写**战斗八项 Σ540** ＋ `default_group`）；旧 11 套划入【冻结区 · 勿改勿删】——**老档里的定制 NPC 按 `CharacterObject` id 反查模板**（反编译 `Hero.Deserialize`：`GetObject<CharacterObject>(StringId)` 紧接 `.Age`，取不到即空引用 ⇒ **删 id 会崩档**） |
| 2 | **技能合成：4 战斗面 × 3 内政面（正交）** | `ClanFoundationEngine`：`CombatTable`（步兵/骑兵/弓手/弓骑，各 Σ540）＋ `CivilTable`（战将/总管/统帅，各 Σ1380）⇒ 叠加恒 **Σ1920**（与旧模板 A **同预算 ⇒ 强弱不变，只是重排**）；造人后 `ClearSkills()` → 逐项 `SetSkillValue()` 一次写入；**12 种组合由代码交叉产生** |
| 3 | **海战三技能（仅诺德 · 额外 · Σ≤350）** | `RollNavalSkills`：只对 `Culture.nord` 发放；每项保底 40、余量"随机切两刀"后**洗牌**（不洗牌会让第一个技能系统性偏高）；**未装 DLC 整组跳过**并留痕 |
| 4 | **诺德白名单（剔除骑兵/弓骑）** | `CultureCombatWhitelist`：`nord → {Infantry, Ranged}`；**选兵与战斗面壳同步过滤**（否则会出现"诺德骑兵兵种 ＋ 步兵技能表"这种半截错配）；实测依据：诺德兵种 **步兵 124 / 弓手 13 / 骑兵 1 / 弓骑 0** |
| 5 | **预算配平保险丝** | 两表 Σ 与 `CombatBudget`/`CivilBudget` 不符即打日志——防"改数值漏配平"造成**无声的强弱漂移**。独立复算（从源码正则累加）：4×8 项各 Σ540、3×10 项各 Σ1380 ✓ |

**口径（用户 2026-09-25 裁决）**：海战 350 **额外加**（不匀内政）、**只给诺德**、内政与兵种**正交**、数值**照草案**（"基本够用就行"）。

**产物**：`CalradiaRoundtable.dll` **525824** B / SHA256 `98675140FC1586BDD3EB392314A1C64A642BA6125EB3CC7CAC5298C667A6A11E`（2026-09-25 18:39:40；`.pdb` **135760** / `0EFA8483D795BB76C8749923335677F320E0EF26FD6A2141F0D830FB7B506880`）；
XML `ModuleData/clanfound_npc_templates.xml` **39420** B / `6161AC54F4283764169FE7A08E85A3EE4513D854E980A9778D083B8506975FBD`（18:32:58）。
**三件均已部署**（dll / pdb / XML 两侧 SHA256 逐位一致；`_audit_deploy.ps1` ⇒ `[1] MISSING = none` / `[2] CONTENT DIFFERS = none`）。构建 **0 警告 0 错误**。⚠️ **`SubModule.xml` `<Version>` 一字未动**。**未对外发版**。

**实机验收口径**：新立一族后 `grep "定制 NPC" council_debug.log`，应见形如
`定制 NPC[n] …｜档位 Vanguard｜壳 clanfound_lord_shell_infantry｜战斗面 Infantry(Σ540)＋内政面 General(Σ1380)＝Σ1920｜海战 未发（非诺德 或 未装 War Sails）｜等级 N｜驻地…`;
诺德立族应见 `｜海战额外 Mariner x+Boatswain y+Shipmaster z（Σ350）`（三项皆 ≥40、合计恰 350）。
**反证三条**：① 三名 NPC 的口径应**两两不同**（战斗面随装备类别、内政面随档位）；② 关态（MCM 立族总开关关闭）**不应**出现任何 `定制 NPC` 行；③ 若日志出现 `⚠️ 技能表预算不符`，说明有人改表忘了配平（**不是**本次回归）。

**已知偏差（刻意接受，非缺陷）**：技能在**造人后**写入 ⇒ 等级 / 属性 / 专精仍是按**壳里战斗八项（Σ540）**由 `InitializeHeroDeveloper()` 反推的，比"按 Σ1920 反推"**略低但有界**（**保守方向**，不会造出超强 NPC）。要精确对齐需另补常数——**刻意未做**（成本/收益不成比例；用户口径"基本够用就行"）。

**未闭环**：① **未提交**（工作区：`src/Core/ClanFoundationEngine.cs` ＋ `ModuleData/clanfound_npc_templates.xml` ＋ `CHANGELOG.md` ＋ `项目报告.md` ＋ `设计-立族NPC加点表.md`）；② **未对外发版**（Steam / 工坊 / GitHub / 包内 `README.txt` / `release\` 一律未动）；③ 加点表已加 §6「现行」，其 §0/§2/§3/§3.5/§4 **自此为历史**——**勿据此改码**。

---

## [Unreleased] - 2026-09-26（家族退盟**空引用加固**：原版地雷 ＋ 本 MOD 的放大效应）

> **来源**：用户报「报错了，现在比较频繁」（ExceptionSentry `Crash_Report_20260926_120249.html`）。
> **结论**：崩溃点**完全是原版**（栈里没有一帧是本 MOD），但**是本 MOD 把它踩响的** —— 立族量级从 0 涨到 ~1000 条/天，
> 世界家族数暴增 ⇒ 每日"家族退盟"随机事件暴增 ⇒ 撞上这颗原版地雷的概率暴增。用户裁决 **A（治本：给原版打空值补丁）**。

**症状与证据**

| 项 | 内容 |
|---|---|
| 异常 | `System.NullReferenceException` · 09-26 12:02:49（09-25 15:40 / 16:13 / 16:31、09-26 10:18 / 11:43 同栈） |
| 调用链 | `DiplomaticBartersBehavior.DailyTickClan` → `ConsiderClanLeaveKingdom` → `LeaveKingdomAsClanBarterable.Apply()` → `ChangeKingdomAction.ApplyInternal` → `CampaignEventDispatcher.OnClanChangedKingdom` → **`CharacterRelationCampaignBehavior.OnClanChangedKingdom`（抛出点）** |
| 时序 | 立族成立/中止行：09-24 = **0** → 09-25 = **1810** → 09-26 = **982**；崩溃自 **09-25 15:40** 起（09-25 之前的报告是**另一种**签名 `TargetInvocationException`，与本条无关） |
| 旁证 | 同期 `地轨失效：拟拆封地已不在主家手里（现属 X）` **673 / 470** 条 —— 原生退盟会把该家族封地**收归王国君主**，正是"家族在成批退盟"的指纹 |

**根因（反编译 `TaleWorlds.CampaignSystem.dll`，两处叠加）**

```csharp
// ① 抛出点：对首领不做空值保护
Hero leader = clan.Leader;                                  // Clan.Leader => _leader，可为 null
foreach (Clan clan2 in oldKingdom.Clans)
    ChangeRelationAction.ApplyRelationChangeBetweenHeroes(leader, clan2.Leader, relationChange);
// ② 被调方同样不防（第一行就直接用它）
relationChange = Campaign.Current.Models.DiplomacyModel.GetEffectiveRelationChange(originalHero, originalGainedRelationWith, relationChange);
```
⇒ 只要旧王国里**任一家族没有首领**（"族长已死/被清除而家族仍在册"的残壳），该王国**每次**有家族退盟都会崩；
而残壳**长期存在** ⇒ 一踩再踩、**读档重开也没用**。
（**不是** `oldKingdom` 为 null：`ApplyInternal` 第 37 行先捕获旧王国、第 161 行派发的正是它，退盟判据里也有 `clan.Kingdom != null`。）

**修法（本轮只加 1 个文件，未改任何既有文件）**

新增 **`src/HarmonyPatches/ClanChangedKingdomNullGuardPatch.cs`**（`[HarmonyPatch(typeof(CharacterRelationCampaignBehavior), "OnClanChangedKingdom")]`），
前缀**三条分支**，只在会崩的那一种情形接管：

| 分支 | 条件 | 行为 |
|---|---|---|
| ① | 非退盟（原版立刻 return） | **放行原版** |
| ② | 退盟家族与旧王国**全体都有首领** | **放行原版**（正常世界里几乎 100% 命中此条 ⇒ **行为与不加补丁完全一致**） |
| ③ | 存在空首领（＝崩溃情形） | 接管：**照原版语义补做**（同样的 ±40/−20、同样的逐家族配对），仅**跳过空首领的配对**并留痕（写出"哪一家族没首领"） |

**绑定已硬验证（不改游戏任何文件）**：在独立进程里加载游戏程序集 ＋ `0Harmony.dll`（2.4.2）＋ 本 MOD 新 dll，
跑 `CreateClassProcessor(...).Patch()` ⇒ **Harmony 真的生成了 `OnClanChangedKingdom_Patch1`**（目标解析与参数绑定均通过）。

**产物**：`CalradiaRoundtable.dll` **528384** B / SHA256 `255119A6A71C92A7EA6F23C7CB308E19B579F36B287DFD8929C2142EF0937AA2`（2026-09-26 12:22:00；`.pdb` **136308** / `28C1A868244CFC1804C6DE5CAF3B9ED898223054EF1CBDF1829000EC80E445F2`）。构建 **0 警告 0 错误**。
**部署**：首次复制时**启动器（`TaleWorlds.MountAndBlade.Launcher` PID 31364）仍在运行**、占用 dll ⇒ 关掉后重试成功；`dll` / `pdb` **两侧 SHA256 逐位一致**。⚠️ **`SubModule.xml` `<Version>` 一字未动**；**未对外发版**。
（顺带记档：这是本项目第二次踩"**部署时宿主进程占用 dll**"——第一次是游戏本体，这次是**启动器自己**，它崩溃/关游戏后仍驻留。）

**实机验收口径**：崩溃应**不再复现**；`grep "退盟加固" council_debug.log` 应见 `[退盟加固] 拦下一次**原版必崩**的家族退盟…｜跳过 N 个「旧王国里没有首领的家族」｜首个残壳 = X（id=…，成员 N 人）`。
**反证**：若世界里**没有**空首领家族，则这条日志**一条都不该有**（分支 ② 放行原版、不写日志）——出现即说明确有残壳，且补丁正按设计接管。

**未闭环 / 下一批**：① **B 项（降触发面）未做**——「地轨失效 ⇒ 不再无限重试」「立族限速」「新家族设退盟保护期 `ShouldStayInKingdomUntil`」三件仍待办；② 空首领残壳**本身**未修（补丁只让它不再致命；是否给残壳补一个族长待定）；③ 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-26（二）（分家两条硬判据 ＋ 自愈判据收紧：**不再动原版真人的数据**）

> **来源**：用户报「还有一家 `拉西律斯` 也莫名其妙被灭族了，族长 阿林匹娅」，并当场裁决两条分家判据：
> 「分家的目标如果涉及源家族族长，则要分**非家族族长家庭**，并且以**家庭内的男性角色**为新家族族长，这样逻辑才通顺」。

**两条修复**

| # | 项 | 落点 |
|---|---|---|
| **D** | **分家不得带走源家族族长**（两道保险） | `ClanFoundationEngine.PickCouple` ＋ `BuildMigrateSet` |
| **C** | **自愈不再改原版真人的数据** | `HealInjectedNpcKnowledge` 判据收紧为 `IsOurGeneratedNpc` |

**D 的实证（硬证据 · 09-25 15:19 的 `拉西律斯`）**
- 提议行：`夫妻 阿林匹娅 × 约戎`；而 **约戎 正是源家族 `列奥尼帕得斯` 的族长**（同日 15:16 的代价行写的正是"主家 列奥尼帕得斯（族长 约戎）"）；
- 当日 16:33 的自愈日志显示 **`约戎` 已属 `拉西律斯`** ⇒ **源家族当场失去族长**。
- **根因**：`PickCouple` 只排除了"**被挑中的那一位**是族长"，**没排除"配偶是族长"**，而 `BuildMigrateSet` 按"本人 ＋ 配偶 ＋ 子女"**整户**迁移 ⇒ 把族长一并带走；而 `Hero.Clan` 的 setter（反编译 `Hero.cs:507`）只做 `OnLordRemoved/OnLordAdded`、**不清旧家族的 `_leader`** ⇒ 旧家族留下**悬空 / 空首领**（`Clan.Leader == null` 正是让原版 `OnClanChangedKingdom` **必崩**的那颗地雷，见同日上一条加固）。

**修法（用户口径三条）**：① **整户不可分**——`PickCouple` 排除"配偶是族长"的候选（与"被挑中者是族长"同等待遇）；
② **新族长取男性**——`PickCouple` 要求被挑中者 `!IsFemale`（旧实现按"等级最高"挑，挑中女性就会出现"女主当家、源家族族长当配偶被带走"的错位）；
③ **第二道硬闸**——`BuildMigrateSet.Add` 里 `h == sourceClan.Leader ⇒ return`，**任何调用方**都带不走族长（含 B 路径）。

**C 的实证**：`HealInjectedNpcKnowledge` 原用 `IsOurInjectedNpc`（第二条判据 = "家族在立族账本里"）⇒ 把**我们建的族里的原版真人**也纳入，于是 ⓷ 会**改写真人的五维特质**（触发条件只是"负特质数 != 2"）、⓶ 还会替真人标 `IsKnownToPlayer`（按该方法自己的口径 = **篡改玩家的探索进度**）。
实证：09-26 15:04 的日志里，`拉西律斯` 的**真人族长 阿林匹娅**、从源家族迁来的**真人 约戎** 都被"性格重刷"；且**每次读旧档都可能再刷一次**（读回旧档 ⇒ 特质回到旧值 ⇒ 又判定"需重刷"）。
修法：新增**最严判据** `IsOurGeneratedNpc`（只看 `hero.Template.StringId` 是否带本 MOD 前缀），自愈三件事（激活 / 已知悉 / 性格）**一律只对我们生成的那几名生效**；`IsOurInjectedNpc` **原样保留**，供 `HealBlankHeroNames` 这类"宁松勿紧"的**认领**场景用。

⚠️ **已知副作用（预期中间态，不是回归）**：分家要求"被挑中者为男性 ＋ 配偶不是族长"后，**合格家庭数会减少**（"族长夫妻"这类家庭整户被排除）⇒ AI 提出的分家动议会变少 —— 顺带部分满足了原 B 项的"限速"诉求。

**产物**：`CalradiaRoundtable.dll` **528384** B / SHA256 `A49E34170F944E189A00BB4DD0A4F2B85467A9D7829681D7F070928E8E452E20`（2026-09-26 15:46:36；`.pdb` **136376** / `044F89E46A5B5CDD35024AB953330C2D1B212AAAE598075B431FFF114E938381`）。构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**。
⚠️ **`<Version>` 一字未动**；**未提交、未发版**。（注：本次 dll 与上一版**同尺寸** —— PE 段按 4096 对齐，**判版本一律看哈希**，勿按体积。）

**未闭环**：① 「`巴努·亚塔什` 那一家」的死因**仍未定案**（它**不是** D 这条：其提议是"夫妻 鲁瓦 × 罗蒙德"，源族长 佛尔克 09-26 09:39 仍在位）⇒ 仍需观测（`Clan.SetLeader` / `ChangeKingdomAction` / `DestroyClanAction` 探针）；② B 项其余两件（地轨失效不再无限重试、新家族设 `ShouldStayInKingdomUntil`）仍待办。

---

## [Unreleased] - 2026-09-26（三）（**家族观测探针**：把"莫名被灭族"的因果抓现行）

> **来源**：用户「你探针加了没？我不想一直看到有家庭莫名其妙灭族」，并给出怀疑：**「这个家族灭族前是**没封地**的状态，一般这样的小家族容易**叛国到其他国家**」**。
> **本轮只装观测、不动行为**：诊断期装置，抓到因果后可整体摘除（见文末"未闭环"）。

**新增（1 个文件 ＋ 1 行调用）**
- `src/HarmonyPatches/FoundedClanObserverPatch.cs`（**6 个探针 ＋ 每日 diff**）；
- `RoundtableBehavior.OnDailyTick` 里加一行 `FoundedClanObserver.ObserveDaily();`。

**观测点（每个都带调用栈，只对"我们账本里的族"记录，避免刷屏）**

| # | 钩子 | 能回答什么 |
|---|---|---|
| 1 | `Clan.SetLeader`（prefix 暂存旧首领 → postfix 比对） | **首领被换/被置空**的时刻与调用者（该字段全原版只有 4 个赋值点） |
| 2 | `ChangeKingdomAction.ApplyInternal` | **进出王国**：`detail` 直接区分**退盟** / **改投别国**（`JoinKingdomByDefection`）/ 并入 / 王国覆灭 |
| 3a–c | `DestroyClanAction.Apply` / `ApplyByFailedRebellion` / **`ApplyByClanLeaderDeath`** | **家族被销毁**，且**入口名本身就是理由**——`ApplyByClanLeaderDeath` ＝ **"族长死亡且无人继位"** |
| 4 | `Clan.DeactivateClan`（internal） | 被判"已消灭"的**标记时刻**（先于销毁，能看到更早的因果） |
| 5 | 每日 diff（`ObserveDaily`） | 逐族比对"王国 / 族长 / 封地数 / 成员数 / Tier / 是否已消灭"，**只在变化时**记一条（首帧只建基线）⇒ 一眼看出**哪天开始变空** |

**取证过程中的两个坑（已记档）**
1. `DestroyClanAction` 的唯一汇合点 `ApplyInternal(Clan, **DestroyClanActionDetails**)` 的第二个参数是**不可访问（internal）的嵌套枚举** ⇒ MOD 在签名里写不出这个类型（`CS0122`）⇒ 改挂**三个公开入口**（3a–c），反而让日志直接带上"因为什么"；
2. 探针类**必须 `public`**（与既有补丁一致）：验证脚本用 `GetNestedTypes()`（默认只列公开类型）时 `internal` 的探针**一个都看不到** —— 统一改 public 后 6/6 可见。

**绑定硬验证（独立进程，不改游戏任何文件）**：加载游戏程序集 ＋ `0Harmony.dll` 2.4.2 ＋ 本 dll，逐个 `CreateClassProcessor(...).Patch()` ⇒ **6/6 探针 ＋ 既有 2 个补丁（`ClanChangedKingdomNullGuardPatch` / `TextObjectNullGuardPatch`）全部挂上**。

**用户怀疑对应的原版机制（反编译实证 · 供读日志时对照）**
- `DiplomaticBartersBehavior.DailyTickClan` 里那条 `rand < 0.2` 分支就是 **`ConsiderDefection`（改投别国）**；
- 而改投走 `ChangeKingdomAction` 的 `JoinKingdomByDefection` ⇒ 与"加入"同一分支：**先 `clan.ClanLeaveKingdom()`**，其后果是**该家族所有封地被收归旧王国君主**（`ApplyInternal` 的 `LeaveKingdom` 分支逐块 `ChangeOwnerOfSettlementAction.ApplyByLeaveFaction(kingdom.Leader, …)`）⇒ **"无封地的小家族改投"这条路本身就丢地**；若改投交易最终没成，家族就卡在**"无国无地"**，正是最危险的状态。

**产物**：`CalradiaRoundtable.dll` **533504** B / SHA256 `7E63491278482AEB…`（2026-09-26 15:52:13；`.pdb` **137592** / `9CCCB8D4B6FC76B5…`）。构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none。⚠️ **`<Version>` 一字未动**；未提交、未发版。

**怎么读日志**：`grep "\[族观测\]" council_debug.log`。正常世界里应只有少量"**王国变更**"（我们的族偶尔改投，那是原版玩法）；要抓的是 **`⚠️ 家族销毁`** 与 **`⚠️ 被判消灭`**，以及它们紧邻的**每日状态变化**行。

**未闭环**：① 探针为**诊断期临时装置**（抓到因果后建议摘除，或降级为只记销毁事件）；② 「`巴努·亚塔什`」的具体死因**待实测样本**；③ B 项其余两件仍待办；④ 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-26（四）（分家下限：**源家族必须留下一个完整家庭**）

> **来源（用户原话）**：「分家以后源家族**至少要保留一个完整家庭**，如果不能满足的话**不能提起动议**」。
> 这是"分家判据"的**第三条**（前两条见 `[Unreleased] - 2026-09-26（二）`：涉及族长的家庭整户不可分 / 新族长取家庭内男性）。

**判据口径**
- **完整家庭 = 同族夫妻**（`h.Spouse != null && h.Spouse.Clan == clan`，双方都在 `AliveLords` 里）；
- 判的是"**这一户迁走之后还剩几户**"⇒ 凡有**任一成员**被本次随迁带走的家庭**一律不计**（只迁走一半同样叫拆散）；
- **只数夫妻、不数子女**：子女随户走（`BuildMigrateSet` 整户迁），若把子女当"户"，会出现"留下一个只剩孩子的残户也算数"的误判。

**落点（两条路都堵住）**

| 路径 | 落点 | 说明 |
|---|---|---|
| **A · AI 分家** | `ClanFoundationEngine.PickCouple` **逐候选**判定 | 取人时就把"会掏空源家族"的候选**跳过**；全部候选都不合规 ⇒ 返回 false ⇒ **AI 不提这条动议**、界面显示"不可立族" |
| **B · 玩家指派同伴** | `ClanMeetingUI.CreateFoundMotion` 新增闸门 | B 路径走的是**另一条取人函数**（`BuildMigrateSetForCompanions`）⇒ 必须单独把关，否则玩家可绕过下限把自家掏成残壳 |

配套改动：新增纯读判据 `ClanFoundationEngine.CountIntactFamilies(Clan, ICollection<Hero>)`（可传 `null` 只数当前户数）；
`DescribeCandidateGate` 的不可立族原因补一条"**分家后将留不下一个完整家庭**"；`Localizer` 新增键 **`clan_found_no_family`**（Zh / En 成对）。

**⚠️ 为什么按"逐候选"判、而不是只数一次总数**：不同候选带走的户不同（还要连带配偶与子女），
"总数 ≥ 2"只是**必要不充分**——必须对每个候选算一次"迁走后剩几户"。

**⚠️ 为什么只卡"提起动议"、不在执行期硬拦**：① 用户口径就是"**不能提起动议**"；
② 执行期（`Found()`）硬拦会复现"批准 → 失败 → 退回待批 → 明日再批再失败"的老毛病
（该循环已在观测中，见 `[Unreleased] - 2026-09-26（二）` 的未闭环项）。**执行期状态漂移（3 天内有人阵亡）不在本判据覆盖范围**。

**⚠️ B 路径的触发条件（首版写漏，构建后当场订正）**：必须是"**本来有、迁完没了**"（`before ≥ 1 && after < 1`），
**不是** `after < 1` —— 玩家自家若**本来就没有完整家庭**（孤身一人 ＋ 只有同伴），B 路径**不该**被禁：
那不是在掏空源家族，而"禁止孤身贵族立族"会把本功能直接堵死。
A 路径（`PickCouple`）不需要这一层：候选本身必是同族夫妻 ⇒ `before` 天然 ≥ 1（同一条不等式，两路各自表述）。

**产物**：`CalradiaRoundtable.dll` **534528** B / SHA256 `6C3668718A83813B5217BD8A7FCDD8E23330490DB972F70A9CF9E8A4086717EE`（2026-09-26 17:59:02；`.pdb` **137872** / `274707C36915EFE77EDD29369365E9E2A1EE942C98EF4723B3714314622951F8`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ XML 59/59、Localizer **Zh 632 / En 632 对等**、`[A]~[F]` 全空。⚠️ **本批未改 XML**（只动 dll ＋ 新增一个本地化键）。⚠️ **`<Version>` 一字未动**；未提交、未发版。

**实机验收口径**：① 只剩一户夫妻的原版家族**不再**收到分家动议（`grep "立族·AI 提议"` 里看不到它）；
② 玩家自家若只剩一户夫妻，指派同伴时会弹"**无法提起立族动议：迁走这户人之后，你家就再没有完整家庭了**"；
③ 能被抽取的家族，抽完仍**至少剩一户夫妻**（可用 `[族观测]` 每日 diff 核对成员数变化）。

**未闭环（**已于 `[Unreleased] - 2026-09-26（五）` 全部销项**）**：① 执行期漂移未覆盖（见上）；② 「`巴努·亚塔什`」死因待样本；③ B 项其余两件仍待办；④ 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-26（五）（B 项收口：**立族限速 ＋ 退盟保护期**；执行期漂移补齐；「巴努·亚塔什」定案到机制层）

> **来源**：用户「**把待办处理了吧**」——清 `项目报告.md`「下一步建议」与 CHANGELOG 各节「未闭环」。

**① 立族限速**（`ClanFoundationEngine.FoundRateLimitDays = 7`）
- 判据：**同一王国**在 7 天内已成立过新家族 ⇒ **不再产出 AI 立族动议**（`ProduceAiPropose` 早退 ＋ 留痕）；
- 计数依据 = 新字段 **`ClanFoundationRecord.KingdomIdAtFounding`**（`[SaveableProperty(11)]`，随存档持久化）。
  ⚠️ **不能拿 `newClan.Kingdom` 现算**：家族后来会退盟 / 转投，那样"同一份存档两次求值"结果不同（违反可复现口径）；
- ⚠️ **只限 AI 提议**：玩家自己的动议（家族会议那条路）**不受此闸约束**（同 §3.5"玩家不受冷却限制"）；
- 闸的位置：放在"判据说该提议"**之后** ⇒ 日志能区分"**不该提**"与"**该提但被限速**"（红线 4）。
- 触发动机（实测）：成立日成簇（`26602/26605/26607`、`26663/26666/26667/26670`）⇒ 观感是"新家族一窝蜂冒出来"。

**② 新家族退盟保护期**（`ClanFoundationEngine.LeaveProtectionDays = 30`）
- `newClan.ShouldStayInKingdomUntil = CampaignTime.DaysFromNow(30)`，**刻意排在 ⑥ 入国之后**（入国是一整套副作用；
  本字段最后设 ⇒ 不会被入国流程里的任何写入覆盖；**顺序写反会静默失效**，日志上完全看不出来）；
- 反射实证：`Clan.ShouldStayInKingdomUntil` 的 **get / set 均为 public**，类型 `CampaignTime`（工厂 `CampaignTime.DaysFromNow`）；
- 直接由来（实证为本项）：「`巴努·亚塔什`」09-25 23:17 成立 → **13 小时后**退瓦兰迪亚（`Kingdom=null`）且**当时该族无首领**
  ⇒ 原版 `OnClanChangedKingdom` 空首领必崩，被「退盟加固」补丁拦下（`council_debug.log` L108268）。本项**从源头**少制造这种局面；
- ⚠️ 口径是"**显著降低**刚立族就退盟"，**不是杜绝**（君主驱逐 / 亡国等路径不受该字段约束）。

**③ 执行期漂移补齐**（销 `（四）` 的未闭环 ①）
- `Found()` 预检里新增：解析出随迁成员后复查"**拆出后源家族仍须留一个完整家庭**"；
- 与提议期**逐字同规**（`before ≥ 1 && after < 1`，不是 `after < 1`）；失败**沿用既有预检处置**
  （**不执行 → 退回待批 → 超期作废**，与地轨两条同规），**不另造机制**（避免再引入"批准→失败→反复重试"的新循环）。

**④ 「`巴努·亚塔什`」定案（改判为：**已定位到机制**）**
- 证据链（`council_debug.log`）：成立于第 26703 天（09-25 23:17，`L101478`）→ 持续活跃（战功 / 协防 / 分封桌下，直至 09-26 09:58）
  → **12:30 退盟（`Kingdom=null`）、且该家族当时无首领**（`L108268`，被「退盟加固」拦下）；
- 结论：「被灭族」实为「**族长丢失（无首领）＋ 退盟**」这条链，**不是**原版无故灭族；
  探针上线时间（09-26 15:52）**晚于该事件约 3.4 小时** ⇒ 这一案本身取不到更细的调用栈；
- 探针**转为值守、暂不摘除**：现行 `[族观测]` 已抓到机制级证据 —— **首领死亡 ⇒ 原版 `ChangeClanLeaderAction.ApplyInternal` 自动补位**
  （`L110106` / `L110299` / `L112689`：`旧=莉亚欣→新=埃隆`、`旧=卢康→新=于瓦尔`、`旧=萨赛莎→新=哈立德`，栈含 `← KillChar…`），
  且 **46 条样本 `已消灭=False` 全数成立、零灭族**。⇒ **同类样本尚未复现，摘除待用户一句话**（一行开关即可摘）。

**产物**：`CalradiaRoundtable.dll` **536576** B / SHA256 `F9DD09CE7A390DDD1D84BD5395CC71D598CB10032DB3437094ECF749CE0C3741`（2026-09-26 22:35:50；`.pdb` **138184** / `12FD96AAD56D822C5E541A7A0EF2AAE625EFF322E1C4E427BD0252A59445E3B5`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ XML 59/59、Localizer **Zh 632 / En 632 对等**。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未提交、未发版。

**实机验收口径（可证伪）**
- `grep "立族·AI 提议"` 应见 `｜**限速**：7 天内已成立过新家族（最近一家 \`…\`，第 N 天…）⇒ 本窗口不提议` ⇒ 限速真的在跑；
- 新成立的家族，`[立族·成立]` 行尾应带 `｜**退盟保护至第 N 天**（成立第 M 天 ＋ 30）`，且 **`N = M + 30`**
  （对不上 ⇒ ⑥.5 被入国流程覆盖，需查顺序；这正是把"读回字段本身"写进日志的原因）；
- 随后 30 天内，这些新家族**不应**出现"退盟（`Kingdom=null`）"（可与 `[族观测]` 的 `王国=` 字段逐日比对）。

**未闭环**：① 探针**值守中**（见 ④，摘除待指令——它是本项目唯一的"家族消失"取证装置）；② **B 项三件全部办结**
（~~「地轨失效 ⇒ 不再无限重试」早前已由"退回待批 ＋ 时效作废"实现~~ ⚠️ **此句 2026-09-27 被实机日志推翻**：时效作废当时**永远走不到这类动议**（`handled` 死锁），直到 `[Unreleased] - 2026-09-27` 才真正满足；「立族限速」「退盟保护期」本批，二者已于 **2026-09-27 实机验收**）；③ 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-26（六）（**私盟排他化**：一家至多 2 份盟约）

> **来源（用户原话）**：「私盟排他化，要不然**一个家族同时和很多个家族有私盟也太怪了**，要排他，或者**最多脚踩两只船**」。

**口径**：`RoundtableEngine.MaxPactsPerClan = 2`
- 用户给的是一**区间**（严格排他 ↔ 最多两只船）⇒ 取**上界 2**（两种读法都在用户接受的范围内）；**改 1 即严格排他**，**判据只在一处**。
- 判"**此刻有效**"而非"历史累计"：`PactCountOf` 只数**未过期**的盟约（与 `HasPact` / `ActivePacts` **同源**，都用 `today - StartDay < DurationDays`）⇒ 撕约或到期后**立刻**就有余量。
- ⚠️ **只拦"新结"、不清算旧账**：老档里已超额的家族**不会被强行撕约**，只是不能再结新的，等旧盟到期自然回落到 ≤ 2（读档即改数据最容易被当成"存档坏了"，违反本项目既有的"自愈不动真人"口径）。

**三处创建点全部收口（单一数据源，缺一处就漏）：**

| # | 创建点 | 改法 |
|---|---|---|
| ① | **AI 自动结盟** `TryFormPacts`（关系够好自己结） | 两两配对循环里，**任一方满员就跳过这一对**；循环后一次性留痕 `N 组家族因盟约已达上限本日未结盟`（避免 n² 行刷屏） |
| ② | **玩家亲缔** `PlayerForgePact`（经 `PlayerPactBlockReason`） | **两侧都查**：自己满 ⇒「你已有 N 份盟约…先撕毁一份再谈」；**对方满** ⇒「…轮不到与你结新盟」（只拦玩家自己等于白拦，AI 之间照样能把某家堆成多盟） |
| ③ | **AI 私人行为** `StateManager.TriggerPrivateAction` 的 PrivatePact 分支 | ⚠️ 旧实现 `FirstOrDefault(c => c != clan && c != RulingClan)` 是**在无序集合上取第一个**＝随机抓一个，且**根本不看双方是否已有盟** ⇒ 现改为"**只挑双方都还有余量的人**"；自己已满 / 无可用对象 ⇒ **本次私人行为作废**并留痕（冷却仍由调用方照常设定，不会天天重试） |

**新增本地化键**：`politics_block_pact_full` / `politics_block_pact_target_full`（Zh / En 成对，各 634 键）。

**产物**：`CalradiaRoundtable.dll` **538112** B / SHA256 `7319C433C5D02ADD2D715D19BFDEFB38E737669715B681040470F2A964A8D2A2`（2026-09-26 22:40:43；`.pdb` **138396** / `B575C3A762E6D97F6695F8A4FEEEB0D1BA9CE3C630B830798419E659BB9E7B54`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ XML 59/59、Localizer **Zh 634 / En 634 对等**、`[A]~[F]` 全空。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未提交、未发版。

**实机验收口径（可证伪）**
- `grep "\[私盟\]" council_debug.log` 应见 `N 组家族因**盟约已达上限（2 家）**本日未结盟`；且此后**任何家族的有效盟约数 ≤ 2**（可与界面「政治生态」的「本国现有盟约 N 份」＋ 逐家明细交叉核对）；
- 玩家侧：已有 2 份盟约时，政治生态里对第 3 家的「缔结私盟」**置灰**并给出对应文案；
- `grep "\[私人行为\]" council_debug.log` 应见 `想结私盟，但自己的盟约已达上限` 或 `朝中已无还有余量的对象` ⇒ 说明第 ③ 处闸真的被走到过。

**未闭环**：① 老档里**已超额**的家族不会被撕约（设计如此，见上）；② 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（实机验收：新 dll 窗口 09-26 22:40 ~ 09-27 03:58 ＋ **修"僵尸动议"死循环**）

> **来源**：用户「昨晚有一些 log 了，你可以看一下问题解决了没有」。
> 窗口：`council_debug.log` **2738** 行 / `council_observe.log` **99** 行（部署新 dll 之后），**零 Exception**。

**一、验收结论（逐条对照，可证伪）**

| # | 上批改动 | 实机读数 | 判定 |
|---|---|---|---|
| ① | **私盟排他**（≤ 2 家） | `[私盟]` **185** 行 ＝ **19 缔结** ＋ **166 因"已达上限"未结**；按族名统计**每族最多出现 2 次**（0 族越界） | ✅ **生效** |
| ② | **新家族退盟保护期**（30 天） | `[立族·成立] 「赫拉瓦尔丁」…成立日 26925｜**退盟保护至第 26955 天**（成立第 26925 天 ＋ 30）` ⇒ **26925 ＋ 30 ＝ 26955 逐位对上** | ✅ **生效**（字段真被写入、未被入国流程覆盖——正是把"读回字段"写进日志的目的） |
| ③ | **立族限速**（7 天） | 窗口内 `立族·AI 提议` 25 条、`限速` **0** 条 | ⚠️ **未触发**（该窗口无"同一王国 7 天内已成立"的提议场景）⇒ 闸门**没被走到**，不是"失效" |
| ④ | **分家下限**（源家族留一个完整家庭） | `完整家庭` **0** 条 | ⚠️ **未触发**（无违反场景） |
| ⑤ | **家族观测探针** | `[族观测]` **29** 条；`首领变更` **2** 条**全部 `已消灭=False`**，调用栈为 `ChangeClanLeaderAction.ApplyInternal ← KillCharacterAction.ApplyInternal ← AgingCampaignBehavior.IsItTimeOfDeath` ⇒ **族长老死、原版自动补位**；**零灭族** | ✅ 与"死因＝族长丢失（无首领）"的机制推断一致 |

**二、⚠️ 上批"B 项①已办结"的说法被日志推翻 ⇒ 本批修复（僵尸动议死循环）**

- **症状**：5 条地轨动议（`clan_empire_north_3_26528_15` / `_26529_16` / `clan_battania_4_26604_6` / `clan_battania_3_26640_6` / `clan_nord_4_26691_25`）在窗口内各被"**自批 → 中止 → 退回待批**" **49 次**；`立族·作废` **0 次**、`超期` 仅 3 条（都是别的动议）。它们的提案日是 `26528 / 26529 / 26604 / 26640 / 26691`（距今数百天）⇒ **早该作废却一直在重试**，并**吃掉 `MaxMotionsPerSweep` 配额**：同窗口 `[立族·受理] 巴旦尼亚 本日已达上限 2 条，余 1 条顺延至明日` —— 正是那两条僵尸在吃。
- **根因**（`ClanFoundationEngine.ResolvePendingMotions`）：② 的"批了但没建成 ⇒ `Revert` 回待批"＋ ③ 的 `if (handled.Contains(m.Id)) continue;`（"本轮已裁的不再作废"）**互为死锁** —— 失败件回到待批后**仍是最老的一条** ⇒ 每轮都排在最前被自批 ⇒ 又被记入 `handled` ⇒ **永远轮不到作废**。
- **修**：③ **只按状态判**（`Pending` 且超期 ⇒ 作废），删掉 `handled` 那套（声明 ＋ 两处 `Add`）。「先裁、后清」的本意（让久等的动议**先拿到它那一次机会**）由 ② 保证：本轮已裁过一次，成功则状态不再是 `Pending`（本行自然跳过），失败即说明条件仍不成立 ⇒ 按部就班作废。
- **预期效果**：这 5 条僵尸会在**下一次受理 tick** 被清掉（各先"再裁一次"留 3 行日志，随即作废），此后**不再有"地轨失效无限重试"**。
- ⚠️ **上批 `（五）` 里"「地轨失效 ⇒ 不再无限重试」早前已由『退回待批 ＋ 时效作废』实现"这句是错的** —— 时效作废当时**永远走不到这类动议**，见上；本批才真正满足该口径。

**产物**：`CalradiaRoundtable.dll` **538112** B / SHA256 `95EE33B7DF93AB989D5A49D56533A1ED6F9216D8936906473BD720727CFF03BD`（2026-09-27 10:45:58；`.pdb` **138364** / `7EC09C748992AD8E23DB049E8CAE4C263A54BDAA8302DBDCEBD8E4DD93C24176`）。构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未提交、未发版。

**下一批待验（可证伪）**：① 下一次受理 tick 后 `grep "超时作废"` 应见那 5 条 ＋ 汇总行 `本轮另清掉 5 条超期动议`；② 此后 `退回待批` 次数应**大幅下降**（正常情形 ≤ 1 次/动议，而非每天一次）；③ 新动议不应再被"顺延至明日"长期挤住。

**未闭环**：① **立族限速 / 分家下限两条闸门尚未被实机走到**（需要一个"同一王国 7 天内再提"或"源家族只剩一户夫妻"的场景才能验收）；② 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（二）（**立族成立公告** ＋ 查证"立族好感度损耗"到底有没有设计）

> **来源（用户原话）**：「① 加一个说明，现在新家族建立以后我只是认识了新家族的新 NPC 成员，但是**我不知道具体是哪个国家的哪个家族成立了**，加一个公告或者日志提示；② 其次是之前设计里，**立族会有好感度损耗**，我似乎没发现有这个情况存在，你看一下设计然后告诉我为什么」

**① 立族成立公告（已实现并部署）**
- **根因**：立族对玩家此前只有两处输出——`MarkKnownToPlayer`（把 NPC 加进"已知悉"名单 ⇒ 头像不再空白）＋ **日志**（`LogError` 只写文件）
  ⇒ 玩家"**认识了几个人**"，却**没有任何一条消息告诉他谁在哪儿立了家**。
- **落地**：`Found()` 成功路径新增 `Notify(Localizer.Get("notify_clan_founded", 王国, 新家族, 母家, 族长, 封地))`——
  **五项齐全**（缺任何一项都回答不了"**哪个国家的哪个家族**"）。新增键 `notify_clan_founded`（Zh / En 成对）。
- ⚠️ **只在"不是玩家自家分家"时播**：玩家自己提的立族他本已一屏屏点过，且 `ExecuteMotion` 末尾已按轨回报（`motion_ruler_approved_fief` / `_gold`）⇒ 再播一次是重复打扰。
- ⚠️ **频率安全**：立族是**低频大事件**（实测 ≈ 1 家/天量级），全图播报不会刷屏——这正是它不同于"私盟缔结"那种高频事件的地方。

**② "立族好感度损耗"查证结论：设计里从来没有这条**（不是"没生效"）

| 查哪儿 | 结果 |
|---|---|
| 《立族稿》`docs/archive/变更案-2026-09-20-新家族成立.md` | **零处**提"关系 / 好感"；且 L586 明确写：「**分家会削弱源家族**……本稿**不另设机制**，用**三道既有门槛**兜住」⇒ 立族代价被定为 **门槛（家族级准入 ＋ 封地 ≥ 2）＋ 地/钱双轨**，**不含关系项** |
| 全仓 `*.md`（含 `docs/archive`、`.codebuddy`、`release-notes`）搜「好感 / 关系损耗 / 关系下降 / 扣好感」 | 「好感」**仅 1 处**，在 `docs/core/文本规范.md`（术语表：好感/关系 → `Relation`），**不是设计条目** |
| 代码 | `ClanFoundationEngine` **零处关系操作**（无任何 `ChangeRelationAction`）⇒ 与文档一致 |

**那"好感度"的印象从哪来？** 最可能是 **分封 v1.4.0 §4.5 的 `ApplyGrantGratitude`**（`docs/archive/变更案-v1.4.0.md`）：
- 原文：「**关系奖惩（修病灶 6）**：新增 `ApplyGrantGratitude`……缺口补平部分（义务）→ 荣誉型 +0 / 自我型 +1；超出底线部分（恩惠）→ 超出点数 × 2 × 性格系数（荣誉 1.2 / 自我 1.0）；**封顶：当前关系 ≥ 60 时不再发放**」；
- 且明确「**落败者的不满仍走 `AddDisloyalty`（不忠）**，中标者的感激走**关系**——**两套机制各司其职，不混**」。
- 而这条属 **P3**（`项目报告.md`：「验收通过后进 **P3**（君主决断：新得分 ＋ 付款进君主口袋 ＋ `ApplyGrantGratitude`）」）⇒ **实测 `ApplyGrantGratitude` 在代码里 0 处 = 未实现**（`ApplyFiefAuctionConsequences` 已实现，它只管落败者的不忠）。

⇒ 「没看到好感变化」有**两层**原因：
**① 设计上**：立族路径**根本没有关系项**（代价走门槛 ＋ 钱/地）；
**② 即使算上分封**：设计里"**落败者的不满**"进的是**不忠值**（`AddDisloyalty`，**已实现**，能在不忠读数上看到），"**中标者的感激**"才是**关系**——而它（P3）**尚未接入**。
⚠️ 顺带一条：立族的受封方是**一个全新家族**（没有既有关系基线）⇒ 即使 P3 接上，**立族本身也几乎看不出关系变化**。要让"立族"直接产生可感的关系变化，那是**改设计**（需新口径），故本轮**没有擅自加**。

**产物**：`CalradiaRoundtable.dll` **538624** B / SHA256 `AE43557A323DE4CCF595B7C821C0A38A71F3CBEED8E0E42E51BA465B4752F615`（2026-09-27 10:51:31；`.pdb` **138376** / `30056D8A21395A2EF0A11FE3B53C5A31776EBBB3EA2E8599553BEB2B7DF81AA9`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ XML 59/59、Localizer **Zh 635 / En 635 对等**、`[A]~[F]` 全空。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未提交、未发版。

**实机验收口径**：任意一次**非玩家家族**的立族成功后，应弹一行
`[立族] {王国} 的「{新家族}」自立门户——由「{母家}」分家，族长 {X}，封地「{Y}」。`
（`grep "立族·成立"` 的文件日志照旧不变。）

**未闭环 / 待你拍**：① **要不要真的给"立族"加关系效果**？两条路：(a) 接 **P3 `ApplyGrantGratitude`**（按原设计给**分封中标者**加关系，不动立族）；(b) 给**立族本身**新造关系代价/收益——属**改设计**，需要你给口径（加给谁、多少）。② 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（三）（**立族 · 初始关系生成**：源家族私盟 → 战争状态 → 性格耦合，三遍自然生成）

> **来源（用户原话）**：「新家族立族以后**关系项目一片空白**……可以选继承源家族的好感度关系，但**和其他 mod 耦合麻烦、也不合道理**……新家族的建立在王国内是一种**权利稀释**……我认为王国内的其他家族及其他国家家族对于新家族会有**天然的好恶**……我的想法是**首先看源家族的私盟关系做奖惩，其次是看当前战争状态做奖惩，最后看性格耦合做奖惩，自然生成关系**」

**六条拍板（用户 2026-09-27 逐条答复，不可再议）**

| # | 口径 | 落地 |
|---|---|---|
| ① | **幅度 +30 ~ −30**（理由："一般玩家不玩砍头流时好感度就在这个范围；**超过 −50 触发血仇**，处理麻烦且有损耗"） | **三遍各 ±10** ⇒ ±30 是**结构性结果**（不是事后夹取）；另留 ±30 保险丝 |
| ② | **扩散** | **亲属扩散**：对**目标族长的配偶与子女**施加**同向、减半**（Δ÷2）的变化——对齐原版 `affectRelatives` 口径。**只扩一层**（不扩"子女的子女"、不扩同族旁支） |
| ③ | **同国和平 −10 / 战时 +10** | 就地实现（和平期新家族＝**权力稀释/新搅局者** ⇒ 各家天然警惕；外敌当前 ⇒ 多一个家族多一份力 ⇒ 转正）。敌国 **−10**、中立国 **0**、无国者 **0** |
| ④ | **源家族侧"不动，固定 50"**（"分家关系再差也不可能立马反目成仇"） | `sourceLeader.SetPersonalRelation(迁移者, 50)` —— **本方案唯一一处覆写**（其余一律增量） |
| ⑤ | **不回填老档** | 只在 `Found()` 成立时生成一次；老档里的新家族维持原样 |
| ⑥ | **公告不用长篇**："提一句新家族对玩家家族的态度就行了，用**仇恨、敌视、中立、友善、热情**这样的描述" | 成立公告追加第 6 项 `｜对你家的态度：**{态度}**`；新增 5 个态度键（分界 **±15 / ±50**：−50 以下即用户说的"血仇"区，母家 +50 落在**热情**） |

**实现（`ClanFoundationEngine` §4.12）**
- `GenerateInitialRelations(kingdom, source, newClan, migrated)`：**源家族侧固定 +50（覆写）** → 对 `Clan.All` 逐家算三遍
  `Δ = ①私盟/仇敌 + ②战争 + ③性格`，夹到 ±30 后**增量写入** `ApplyRelationChangeBetweenHeroes(newLeader, otherLeader, Δ, false)`，
  再**亲属扩散**，并**每对一行**留痕（三遍分项 + 现关系 + 态度档）。
- 三遍取数**全部复用既有单一数据源**：`HasPact`／`AreRivals`／`Kingdom.IsAtWarWith`／`GetClanTraitProfile`
  （`.Spread(DraftGenerator.DecisionSpreadFactor).Dot(...)`；中性值 `TraitProfile.Neutral = 1/5`）。
  ⚠️ 点积在 [0,1] 上**两侧不对称**（0.2 以下只剩 0.2 空间）⇒ **分段线性**缩放，否则"性格相悖"最多只扣到 −2（这一遍会变成只加分）。
- 调用点：**成立日志之后、公告之前**（要用 `newClan.Leader`，且公告要念态度）；**异常在方法内兜住**——
  关系生成失败**不影响立族本身**（家族已建出，关系只是修饰）。
- 跳过**小派系**与**无领袖**的家族（它们不入国政、也无从建立领袖对领袖的关系）。

**⚠️ 已知副产物（须知）**：源家族 **+50 ≥ 自动结盟门槛 `ProactivePactRelation = 30`** ⇒ **母家与新家族会在下一个每日 tick 自动结成私盟**。
这符合"分家不分心"，但会**占掉母家 2 个私盟名额之一**。不要这个副产物 ⇒ 把 `MotherClanRelation` 降到 **29** 即可（一处改）。

**⚠️ 边界**：私盟表按**王国**存（`KingdomState.Pacts`）⇒ **第①遍只对同王国生效**；跨国的"母家盟友"读不到 ⇒ 跨国只由 ②战争 ③性格 决定。

**产物**：`CalradiaRoundtable.dll` **542208** B / SHA256 `87A01D8C7116AB387034AC2386B7A4A59B742BE7AC305914081E98779031295E`（2026-09-27 11:31:27；`.pdb` **139520** / `84D131FEEC5EF53FB774D6458D9AAEF7571DA0F6C4A77B46CD0F5067BF1AEB6D`）。
构建 **0 警告 0 错误**；dll / pdb 两侧 SHA256 逐位一致；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ XML 59/59、Localizer **Zh 640 / En 640 对等**、`[D]~[F]` 全空（5 个态度键为**非字面**取键，已另行逐键比对 10 处声明 ＋ 5 个返回值）。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未提交、未发版。

**实机验收口径（可证伪）**：下一次立族成功后
① `grep "\[立族·关系\]"` 应见**源家族侧一行**（`随迁 N 人 一律设为 50`）＋**每对一行**（含 `盟/敌`、`战`、`性格` 三项分项）＋ **汇总一行**；
② 公告应带 `｜对你家的态度：**X**`（X ∈ 仇恨/敌视/中立/友善/热情）；
③ 抽查断言：**同王国和平期**的改动应**以负为主**（Δ 里"战"项 = −10），战时则相反；**母家**关系应为 **50**（热情）；
④ 下一个每日 tick 后 `grep "\[私盟\]"` 应见**母家与新家族结盟**那一条（+50 的副产物，预期行为，不是 bug）。

**未闭环**：① 母家自动结盟副产物**你是否接受**（不接受就把 50 → 29）；② 老档不回填（设计如此）；③ 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（四）（实现漂移收口：**删两个死常量**；并**纠正我自己的一处误判**）

> **来源**：用户「实现漂移先修了，修完我们讨论」。本轮**只修漂移、不动设计**。

**① 已修（真漂移）**：`DraftGenerator` 的 `PactSupportBonus = 1.25f` / `FactionSupportBonus = 1.3f` **全仓零引用**
（实际生效的是**政体表** `GovernmentType.PactBonus` / `FactionBonus`：`value *= gov.PactBonus` / `gov.FactionBonus`）
⇒ 两个常量**已删除**，原位留注释指明唯一口径（政体表：默认 **1.25 / 1.30**，联邦 **1.40 / 1.50**）。
⚠️ 顺手复核确认：同处的 `RivalSupportPenalty`（L383 在用）与 `UnalignedSupportPenalty`（L387 在用）**不是死代码，一字未动**。

**② 撤销并纠正（我上一轮判错了）**：「私盟寿命两套」**不是漂移**——`RoundtableEngine.ClanPolitics.cs:232` 原文写着
「主动缔结的盟约有效期（天）。**比随机冲动的 60 天略长——这是深思熟虑的选择**」
⇒ **主动结盟 90 天 / 冲动私盟 60 天属明文设计要求**。我的改名改动**已全部撤回**
（`ProactivePactDurationDays` 恢复原样：声明 90 / 两处引用 90 / `ClanPactRecord` 默认仍 60）。
⚠️ **教训（写给下次，包括我自己）**：**"同一机制出现两种数值"未必是漂移** —— 先读那行常量自带的注释与设计稿，再决定动不动手；
这次差一点就把一个**有意的设计**当 bug 改掉。

**③ 未修（并入下一轮设计讨论）**：派系「入派判据 ＝ 与**任一成员** ≥ 40」而非"与领袖" —— 它与「**补上玩家组建派系**」同属
"**派系成形语义**"这一块，按用户口径**留到讨论后一起动**。

**产物**：`CalradiaRoundtable.dll` **542208** B / SHA256 `A6CB8D71812C5D445D02AAB9684C61E2DB4AF8DA1C62717E5698BF1C9D503ED4`（2026-09-27 11:43:24；`.pdb` **139520** / `271504D49E3139415A1D710D75517D4F76A8BA8E3E4F1D74CE6AF69E378FC63C`）。
构建 **0 警告 0 错误**；dll / pdb 两侧 SHA256 逐位一致；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未提交、未发版。

**未闭环**：① 「派系 = 桌上的（御前会议/国事）／私盟 = 桌下的（家族会议/家事）」的归属调整 ＋ 「玩家组建派系」的入口与门槛 —— **待讨论后执行**；② 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（五）（**派系立场体系 · 批次一**：治抖动 ＋ 立场三轴 ＋ 决议按立场兑现）

> **来源**：用户「**拉帮结派是为了守望相助**，……代表同一派系有**相近或者类似的政治诉求**……**和政治相关的内容都可以反向体现到派系中**，政治，军事，经济都一样」，
> 并在七条拍板后指示「**开始吧**」。设计存档：**`docs/design/变更案-2026-09-27-派系立场体系.md`**（G2 成稿 → §十四 已回填批次一状态）。

**背景（实证，本批的立项依据）**：旧派系只是"**关系俱乐部**"——全量日志 `[派系]` 9011 行中，**加入 4408 / 退出 4052**（净增仅 356 ⇒ 成员**天天进出**）；
**`[训示]` 全量仅 2 行**（且都发生在玩家当君主时）；加成只比私盟高 **4%**、角逐让位与私盟**完全同效** ⇒ **存在感≈0**。

**本批落地（批次一：①②③ ＋ 总开关）**

| 项 | 内容 |
|---|---|
| **① 治抖动** | 入派由"**与任一成员 ≥40**"改为"**与领袖 ≥ `FactionJoinRelation`(25)**"（**入口/出口同一把尺**，与退出线 15 构成**滞回带 15~24**）；判定频率降为 **3 日一次**（`CurrentDay % 3`，**不新增存档字段**）；新增 **退出 / 解散 / 首领更替 三条播报**（此前只写日志） |
| **② 立场三轴** | `ClanFaction` 新增 `StancePol/Mil/Eco` ＋ `Cohesion/Adherence`（`SaveableProperty 6~10`，老档默认 **0＝中庸**）；`ClanStanceOf` 由**画像 ＋ 处境 ＋ 国情**推导（**画像给倾向、处境给权重**——避免退化成"性格分组"）；`RefreshFactionStances` 按影响力加权合成派级立场并留痕 `[派系·立场]` |
| **③ 兑现①** | `DraftGenerator` 背书分支：**有派且开关开** ⇒ 按"**派系军事立场 vs 草案方向**"（动员档位映射）的一致度给 **×1.5 / ×1.3 / ×0.6**（拍板 4"照用"）；**无派或关态** ⇒ **逐字走旧逻辑** |
| **总开关** | MCM **`FactionStanceEnabled`（默认关 ＝ 既有行为）** ⇒ 与在制 v1.3.0／v1.4.0／v1.5.0 同规；**关态零新增**。⚠️ **① 治抖动不受开关控制**（缺陷修复，非新功能） |

**实施时的两处口径调整（已在变更案 §十四 记明）**
1. ③ 的"**训示默认值**"**并入 ⑥**（训示本质是"下达动作"，与"AI 自主下达"同批做才自洽；单独做只是 UI 预选，收益为零）；
2. 立场推导的**国情项只取交战数**（无战 ⇒ 主战冲动；≥2 线作战 ⇒ 守成），权重小于画像与处境；死区取 **0.25**。

**产物**：`CalradiaRoundtable.dll` **548352** B / SHA256 `9C1503B635378CCA5D5FBB5CE21493A4447535C35CDA12E79085CE2EA69987AF`（2026-09-27 13:28:30；`.pdb` **141352** / `B9F7472669536F206287A90CFD11C407DF77E74392FD905B8160DF2FFC36D7E9`）。
**部署含两本语言 XML**：`ModuleData/Languages/EN/crt_strings.xml`（15,335 B）与 `…/CNs/crt_strings.xml`（13,333 B）——新增 MCM 键 `crt_set_faction_stance` / `crt_hint_faction_stance`。
构建 **0 警告 0 错误**；dll / pdb ／ 两本 XML **逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ **XML 61/61/61**、Localizer **Zh 647 / En 647 对等**、`[A]~[F]` 全空。⚠️ **`<Version>` 一字未动**；未提交、未发版。

**实机验收口径（可证伪）**
- **①**：`grep "\[派系\]"` 中"加入/退出"**次数应下降一个量级**（对照 4408/4052 的基线）；且**退出 / 解散 / 首领更替**三件事在游戏内应各弹一条通知；
- **②**：开开关后 `grep "\[派系·立场\]"` 应见每国每派 `(政±/军±/经±)` 读数，且**不同派的读数应分化**（若清一色 `0` ⇒ 推导失效，需查画像/处境取数）；
- **③**：同一份草案下，**主战派与守成派的家族支持度应明显分离**（相差 1.5/0.6 ≈ 2.5 倍量级）；
- **关态对照（硬验收）**：开关关闭时，`council_debug.log` 里**不得出现** `[派系·立场]`，且支持度读数与改动前**逐行一致**（仅 ① 的入退次数会变少——那是修复）。

**未闭环（批次二）**：④ 角逐让位／协防／政体改革／立族接入立场；⑤ 纪律分级＋背离清出＋立场标签；⑥ AI 训示。② 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（六）（**派系立场体系 · 批次二（收官）**：④ 四系统接入 ＋ ⑤ 纪律与标签 ＋ ⑥ AI 训示）

> **来源**：用户「**一次把所有的都做出来**，然后给我个验收清单，我实际玩的时候看验收」。
> ⇒ 本批把设计稿 ④⑤⑥ 全部落地；**实机验收清单见 `docs/design/变更案-2026-09-27-派系立场体系.md` §十五**。

**④ 立场兑现②（四个系统接入）**

| 项 | 落点 | 规则 |
|---|---|---|
| **④-1 角逐** | `FiefAuctionEngine.TryBribeV2` 入口 | **功绩派**（经济轴 −1）**拒绝收买**（"按战功分地"不许被钱买走）＋留痕 `想收买 X…但后者属功绩派 ⇒ 拒绝收买，谈崩` |
| **④-2 协防** | `DefenseRequestEngine.ReliefWillingnessScale` | 拆为"性格/决策模块核 ＋ **军事轴立场调制**"两层（**立场层独立于另两个开关**，否则三开关互相依赖、验收验不动）：**守成派 ×1.2**（守土正合其意）、**主战派 ×0.9**（更想自己出击）<br>⚠️ 与设计原话的差异：设计写"主战派对**进攻性**请求加成"，但本 mod 的协防**只有守土这一类请求** ⇒ 按"守成派更愿守土"落地 |
| **④-3 政体改革** | `RoundtableEngine.ReformBlockReason` ＋ `GovernmentUI`（**UI 与执行处双闸**） | **反对派影响力权重 > 支持派** ⇒ **改革推不动**（先拦后扣费 ⇒ 不会"钱花了、制度没改"）。⚠️ 两处保守处理：`state.Government == null`（政体未启用）⇒ **不判方向、不阻挠**；方向判定用**显式 `GovRank` 映射**，**不依赖枚举数值顺序** |
| **④-4 立族** | `ClanFoundationEngine` §4.12 加**第 ④ 遍** | 立族＝**权力稀释** ⇒ **集权派对新家族 −5、分权派 +5**（与前 3 遍无交集；总封顶仍 ±30） |

**⑤ 纪律分级 ＋ 背离清出 ＋ 立场标签**
- `Adherence` = 成员族级立场与本派立场的**平均一致度**；`Cohesion` 按 **3:1 平滑**（防单日跳动决定档位）。
  ⚠️ 与设计原话的差异：设计写"成员**投票**一致率"，实现改为"**立场齐整度**"（前者要给投票过程加副作用与落库；本值已足以表达"这一派是不是一条心"）。
- **纪律档位决定"用谁的立场"** —— 这是纪律唯一可感的差异：**≥70 派系立场（强制）／40~69 折中（半强制）／&lt;40 个人立场（自由）**；
- **背离清出**：已在 ① 落地（立场距离 ≥3 退出，与进 ≤1 构成滞回）；设计原话的"连续 N 天"**未实现**（需给每个成员加计数器）——用"更严的距离阈值 ＋ 3 日判定"达到同等抗抖动效果，**口径差异记录在案**；
- **标签**：`FactionStanceLabel` 拼三轴短语（"集权·主战·功绩"），并显示在**政治生态派系行**（标题带标签、副行带纪律档 ＋ 凝聚/从属度）。

**⑥ AI 训示**：`UpdateDirectives` 中，**非玩家国家**的 AI 派系**按自身军事立场自主下达**（主战⇒主动出击、守成⇒固守本土），与 `PlayerIssueDirective` 同一套落地逻辑（无"婉拒"、跳过玩家自家派）。
⇒ 这才让"**派系能指挥部队**"在 AI 世界真正发生（此前全量日志 `[训示]` **仅 2 行**）。

**产物**：`CalradiaRoundtable.dll` **552960** B / SHA256 `7BC97579292AE92AE6024F49615D756433A237F8BA3068D54442CE3163C3F9E8`（2026-09-27；`.pdb` `8B6010389E2BEAD4AA3DD1D2D42F1FD6144BCFA20F42ADE46B77326E936C12CF`）。
**部署含两本语言 XML**（新增 11 组本地化键：立场标签 7 ＋ 纪律 3 ＋ 改革阻挠 1）。
构建 **0 警告 0 错误**；dll / pdb ／ 两本 XML **逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none；`_audit_keys.ps1` ⇒ **XML 61/61/61**、Localizer **Zh 658 / En 658 对等**、`[A]~[F]` 全空。⚠️ **`<Version>` 一字未动**；未提交、未发版。

**未闭环**：① 三处**与设计原话的口径差异**（投票一致率→立场齐整度、连续 N 天→阈值＋降频、协防"进攻性请求"→守土）均已记录在案，等你实机后定夺是否回补；② 本轮改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-27（七）（实机复验：8 项生效 ＋ **修"派系级抖动"**／立场项跨国恒 0／分项缺项／抗漂移 (c)）

> **来源**：用户「昨晚有一些log了，你可以看一下问题解决了没有」→ 我给出复验结论并**发现 4 处问题** → 用户「**4选C，开始吧**」。

### 一、复验：8 项确认生效

窗口 **09-27 13:35 → 16:00**（**5042 行**；`[派系·立场]` 有输出 ⇒ MCM 开关是打开的）。

| 项 | 实机读数 | 判定 |
|---|---|---|
| **僵尸动议清账** | 13:50:18 **一次性作废 5 条**（`…north_3_26528_15`／`…26529_16`／`battania_4_26604_6`／`battania_3_26640_6`／`nord_4_26691_25`），理由 `距今 399/398/323/287/236 天 > 时效 10 天`；此后**未再复现** | ✅✅ 死锁修复生效 |
| **退盟保护期** | 4 家立族，算式 **4/4 全对**：26950→**26980**、26964→**26994**、26964→**26994**、26969→**26999** | ✅ |
| **AI 训示** | `AI 派系自主` **81 条**（全量历史仅 2 条），方向与立场一致（主战⇒主动出击） | ✅✅ 最大改观 |
| **立场／标签／凝聚力** | `[派系·立场]` 135 行；后期 `凝聚 79~97 强制纪律`，标签按国分化（斯特吉亚＝分权·主战·功绩／瓦兰迪亚＝中庸·守成·功绩／诺德＝集权·守成·出价） | ✅ |
| **私盟排他** | `已达上限` **38** 次留痕 | ✅ |
| **立族关系生成** | `[立族·关系]` **261** 行（4 家逐对 ＋ 汇总） | ✅ |
| 零异常／零灭族 | `Exception` **0** ｜ `已消灭=True` **0** | ✅ |
| **立族限速** | **0 次**触发（4 家分属不同王国、各自 >7 天 ⇒ 没撞上） | ⚠️ 未触发（非失效） |

### 二、发现并修掉的 4 处问题

**① 派系级抖动**没消失、换了形态（最要紧）**
按小时：13 时 新建 12／解散 21｜14 时 26／24｜**15 时 52／51**；退出原因 **立场不合 128 ／ 关系恶化 6**。
**根因**：**设计 §六 的"结为新派"这条我没落地** —— 只改了**入派**判据（距离 ≤1），"结为新派"仍按 `FactionRelation`(40) 且**不看立场** ⇒ **按关系建、按立场清**，建一个被清一个 ✗
**修复**：新增 `FactionPairRelation = 25`（＝设计 §六 原文"与对方 ≥ **25**"）＋ 开关开时**要求立场距离 = 0**（同心才另立门户）。
**附带**：`PlayerFactionRelation` 同步 40 → **25**（玩家与 AI "同一把尺"）；`FactionRelation`(40) 现已**零代码引用** ⇒ 标注**已退役**、仅留作历史注释的锚点（⚠️ **不改数值**：下方多处注释用它说明"旧口径是什么"，改了就变假话）。

**② ④-4"立场"项对跨国恒为 0**（代码复核确认）
旧写法 `FactionOf(stanceState, other)` 里的 `stanceState` 是**新家族所在国**的状态，而**他国家族**的派系存在**他们自己王国**里 ⇒ 查不到 ⇒ 政治轴只在同国生效 ✗（设计要的是"王国内的其他家族**及其他国家家族**"都吃这项）。
**修复**：改按 `GetState(other.Kingdom)` 现取；⚠️ 用**只读 `GetState`** 而非 `GetOrCreateState` —— 不给"只是被扫到的国家"凭空建出空 state。

**③ 每对关系行漏"立场"分项**（红线 4）
`p4` 已参与 `delta = p1 + p2 + p3 + p4`，却不出现在分项里（实机那批 `Δ=-3` 配 `0+0−3` 只是**碰巧** p4=0 才相等）⇒ 事后无法核对。
**修复**：补 `＋ 立场 {p4}`；注释改为"**四遍**分项必须能核对"。

**④ 抗漂移（用户选 (c)）**
- **退出阈值 3 → 4**（`FactionStanceExitDistance`）：与入派（≤1）构成滞回带 **2~3**；退出日志补**真正算出的距离**（`立场不合，距离 D ≥ 4`）。
- **派系档位滞回**（`StepStance` ＋ `StanceFlipMargin = 0.5`）：⚠️ **口径差异（第四处，已记录）** —— 用户原话是"派系立场 **3:1 平滑**"，但三轴是 **−1/0/+1 的三值量**，照搬连续量的 `(旧*3 + 新)/4` 会形成**固定点**（旧=+1、新恒=−1 ⇒ 得 0.5 ⇒ 仍判 +1 ⇒ **永不翻面**；这是数学必然，不是笔误）⇒ 改用**离散等价物**：只有"**反方向且力度 ≥ 0.5**"才翻面（＝需**过半影响力**反向），否则维持旧档。状态仍只用 `StancePol/Mil/Eco` 自身 ⇒ **不新增存档字段**、读档可复现。
- 顺带：**入派／立派日志补理由**（设计 §九"进/出/立/散都写明理由"，此前只写了出/散）—— 入派记 `（与首领关系 N ≥ 25｜立场距离 D ≤ 1）`（⚠️ 关系值必须在 `Add` **之前**取：加入者若当选新首领，之后再算就成了"与自己比"恒 0），立派记 `（关系 N ≥ 25｜立场距离 0，同心）`。

**产物**：`CalradiaRoundtable.dll` **553984** B / SHA256 `68F20EFE417D0D7F0D5D59218C246FF138E9578B57B577F15CB574FDF93B7F36`（2026-09-27 17:21:39；`.pdb` **142744** / `439E8AF72FE7D5BD9DDE665657105F11D989DA8B3E38CC9D3805E1694ADFD928`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none（`[3]` 有一条**既有的** `CalradiaRoundtable.dll.bak` 残留，与本体无关）；`_audit_keys.ps1` ⇒ **XML 61/61/61**、Localizer **Zh 658 / En 658 对等**、`[A]~[F]` 全空。⚠️ **本批未改 XML、未新增本地化键**；**`<Version>` 一字未动**；未提交、未发版。

**实机复验口径（可证伪）**
1. `grep "[派系]"` ⇒ **新建／解散的数量应显著下降**（此前 15 时级 52／51）；且三类日志都带理由：立派 `（关系 N ≥ 25｜立场距离 0，同心）`、入派 `（与首领关系 N ≥ 25｜立场距离 D ≤ 1）`、退出 `（立场不合，距离 D ≥ 4）`；
2. `grep "结为新派系"` 的量应**大幅少于**"因立场被清"的量 ⇒ 两侧不再互相追着跑；
3. `[派系·立场]` 里同一派的**标签不该在相邻两次刷新间反复翻面**（滞回生效；凝聚/纪律档同理更稳）；
4. `[立族·关系]` 每对行应见 `＋ 立场 +5／−5`，**且跨国家族也会出现**（此前恒 0）⇒ 政治轴跨国生效；
5. 玩家侧：政治生态里"缔结派系"的关系门槛提示应为 **25**（原 40）。

**未闭环**：① ~~派系级抖动的**收敛性**要下一批日志才算验完~~ ✅ **已于（八）验证：新建/解散 由 52/51 每小时级降到 1~4 每小时级**；② 口径差异 **3:1 平滑 → 档位滞回** 仍待你定夺是否回补；③ ~~本轮改动**未提交**~~ ✅ 已随（八）提交。

---

## [Unreleased] - 2026-09-27（八）（**灭族真相修复**：原版"独立家族 28 天"两层对策；国情项战事沉降；探针措辞订正）

> **来源**：用户四条指令 ——「1 搞（订正探针措辞）／2 既然知道原因就修复（**但先确定退的是什么盟**）／3 再稳定一些／4 改完 2 的修复再提交」。

### 一、机制定性（**IL token 反解 ＋ 反射读值 ＋ 实机栈**，三重实证）

**用户的问题：「无地退盟退的是什么盟？」⇒ 答：退的是「王国」（成为原版术语 `independent clan` 独立家族），不是私盟、不是派系。**

| 环节 | 证据 |
|---|---|
| 判据 | `CanClanBeDiscontinued` 的 IL 引用成员 = `IsBanditFaction / IsMinorFaction / IsRebelClan / Kingdom / PlayerClan / Settlements` ⇒ **非土匪·非小派系·非叛军·非玩家家族 ＋ 无王国 ＋ 无据点** |
| 计时 | `AddIndependentClan` → `CampaignTime.DaysFromNow(...)` 入 `_independentClans`；**`SurvivalDurationForIndependentClanInDays` 反射读值 = `28`（天）** |
| 处置 | `DailyTickClan`（引用 `_independentClans` / `CampaignTime.IsPast` / `DiscontinueClan`）→ `DiscontinueClan`（`DestroyClanAction.Apply` ＋ 移出表） |
| 实证 | 实机栈：`DestroyClanAction.Apply ← FactionDiscontinuationCampaignBehavior.DailyTickClan ← …DailyTickClan`（09-27 21:27:28 `巴努·亚塔什`） |

⇒ 「**莫名被灭族**」= **退盟 ⇒ 独立家族 ⇒ 28 天没找到东家 ⇒ 原版按设计清理**（既非原版无故灭族，也非本 MOD 删除）。
窗口内被清 3 家（`消灭=True` 仅 4 行，对照 `消灭=False` 84 行）：`clanfound_clan_khuzait_4_26495`（速尼特）／`clanfound_clan_khuzait_5_26516`（南浑特）／`clanfound_clan_vlandia_1_26700`（巴努·亚塔什），**全部成立于退盟保护期部署之前**。

### 二、修复：**两层对策**（用户 指令 2）

| 层 | 落点 | 做法 |
|---|---|---|
| **① 主动自救** | `ClanFoundationEngine.RescueHomelessFoundedClans()`（新文件 `ClanFoundationEngine.Rescue.cs`，类改 `partial`）＋ `RoundtableBehavior.OnDailyTick` 调用 | 每日遍历**我们立的**（`ClanFoundationRegistry`）无国家族 ⇒ 找东家：**母家国优先**，其次**同文化 ＋ 未与母家交战 ＋ 与族长关系最好**的王国；入国用 `Clan.Kingdom` 公开 setter（同立族 ⑥ 写法），并**续退盟保护期**（防"刚回家又走"） |
| **② 兜底保命** | 新补丁 `HarmonyPatches/FoundedClanDiscontinueGuardPatch.cs`（两个挂点） | `FactionDiscontinuationCampaignBehavior.**DiscontinueClan**` Prefix ⇒ 我们立的家族**不销毁**（⚠️ 这才是止销毁那一刀：`DailyTickClan` 的 IL **不调用** `CanClanBeDiscontinued`）+ `**CanClanBeDiscontinued**` Prefix ⇒ 判据侧同口径答"不能清" |

**⚠️ 不做的事**：只拦**我们立的**（原版家族一律放行 ⇒ 行为逐字不变）；**不改任何数据、不写存档字段**（唯一状态是日志节流的静态表）；**无存活族长时不自救入国**（那是"残壳"，带它入国会撞原版 `OnClanChangedKingdom` 空首领 NRE —— 见 `ClanChangedKingdomNullGuardPatch`），只留痕、等继承人成年，期间靠兜底保命。

### 三、国情项：**战事沉降**（用户 指令 3）

`ClanStanceOf` 不再直接数"当前交战数"，改为**对称沉降窗**（`StanceWarSettleDays = 3` 天）：
- **开战侧**：只数"**已持续 ≥ 3 天**"的战争（刚开打的仗还不算国情）；
- **停战侧**：**近 3 天内刚停**的战事**仍计入**（厌战余波，不会一停战就翻面）。
**⚠️ 口径差异（第五处，已记录）**：原提案是"交战数取 **7 日均值**"（需新增存档字段＋每日结算），实现改为**沉降窗**——读原版 `StanceLink.WarStartDate / PeaceDeclarationDate` 即可，**零存档字段、读档天然可复现**，效果等价（滤掉单日波动）。
**触发动机（实机）**：直接数交战数时，一次开战/停战就让军事轴在 `+0.4 / −0.6` 间跳 ⇒ **全王国的派系标签一起翻**（瓦兰迪亚 3.6 小时内 守成→主战）。

### 四、探针措辞订正（用户 指令 1）

`FoundedClanObserverPatch` 两处把 `AliveLords` 标成"成年领主"⇒ 改为「**存活领主**」（`成员` 走 `Clan.Heroes`，含子女与同伴 ⇒ 旧标签会被误读成"这家族没有成年人"，实际含义是"**已无存活领主**"）。

**产物**：`CalradiaRoundtable.dll` **558592** B / SHA256 `363183370EC3032B12BC17292436C759424D35DF0CF62A0D71C17920FF159ED4`（2026-09-27 22:10:42；`.pdb` **144196** / `EBEF4611BE7FEBCBBB2FC9FAD307CC40754363C2626778C7D71ABFA3D125DCC2`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]` 全 none（`[3]` 仅有既有的 `.dll.bak` 与运行日志）；`_audit_keys.ps1` ⇒ **XML 61/61/61**。⚠️ **本批未改 XML、未新增本地化键**（新日志都是**诊断级** `LogError`，不进 `Notify`）；**`<Version>` 一字未动**；**未发版**。

**实机验收口径（可证伪）**
1. **不该再出现**「`⚠️ 家族销毁` ＋ `DestroyClanAction` ＋ id 为 `clanfound_*`」的组合（旧案已清；新案应被拦）；
2. `grep "[立族·保命]"` 应见 `**拦下原版销毁**（独立家族 28 天到期）：「X」｜王国=**无**｜封地 0｜存活领主 N`（按游戏日节流，一家一天一条）；
3. `grep "[立族·自救]"` 应见 `**回流**：无国 ⇒ 加入 X（母家国（母家 Y 现属 X）…）`；找不到时见 `找不到可投靠的王国`；每日一条小结 `回流 N 家｜无国待救 M 家`；
4. `[派系·立场]` 里**整派标签的翻转应明显减少**（战事沉降生效）：一次开战/停战不再直接推动军事项。

**未闭环**：① 沉降窗只滤单日波动，**真转向仍会翻**（成员大换血时应当翻）；② 若长期出现"找不到东家"，会积下一批"**保命中的无国家族**"（可读 `[立族·自救] 小结` 的"无国待救"数）——若真出现，再议给他们别的出路；③ 本批改动**已提交**、**未发版**。

---

## [Unreleased] - 2026-09-28（**新立族家族不在"君主分配城市"列表里**：不是没联动，是被我们自己的 UI 裁掉了）

> **来源（用户原话）**：「新立族家族在君主分配城市的时候没出现在列表里，第一页没有，第二页也没有，是不是没写联动或者检查？」

**一、先排除"没写联动"（反解实证，登记链是完整的）**

`Clan.Kingdom` setter → `Clan.SetKingdomInternal` → `Clan.EnterKingdomInternal` → **`Kingdom.AddClanInternal`** → `Kingdom._clans.Add` ✓；
而 `Kingdom.Clans` 直接返回 `_clans`（无过滤）⇒ **新家族本来就在** `kingdom.Clans` 里。
旁证：原版授予弹窗 `KingdomGiftFiefPopupVM.RefreshClanList` 遍历的正是 `Kingdom.Clans`，且只过滤
`FactionHelper.CanClanBeGrantedFief`（IL 反解 = **非雇佣兵 ＋ 非玩家家族**）⇒ **原版那个弹窗当时就能看到它**。

**二、真凶：我们自己的分封 UI 的硬上限**

```csharp
// 旧实现（FiefCouncilUI.GrantCandidates）
.OrderByDescending(c => c.Influence)
.Take(8)        // ← 硬上限
```

- **`Take(8)`** ＋ 分页页大小 **`M2ChoiceScreen.SlotsPerPage = 7`** ⇒ 列表恒为 **⌈8/7⌉ = 2 页**，**第 9 名以后根本不进列表**；
- 新立的家族**影响力≈0** ⇒ 按影响力降序必然排在末尾 ⇒ **无论翻几页都看不到**；
- ⇒ 与用户症状（"**第一页没有、第二页也没有**"）**逐项吻合**（正是那 8 条撑出的 2 页）。

**三、修复（`FiefCouncilUI.GrantCandidates`）**

1. **去掉 `Take(8)` 硬上限**——分页已能承载任意长度（同一处 UI 的"第 X/Y 页"就是它自己的分页）；
2. 排序改为 **封地数升序 → 影响力降序**——正好落在本方法自己的口径"**领地尚不算多者**"上，
   **新家族（0 封地）排最前**，君主一眼就能分出去；
3. 顺带把字面量 `5` 换成 **`FiefAuctionEngine.MaxFiefsForBid`**（单一数据源，值同为 5 ⇒ 判据不变）。

⚠️ **核对过"修完点得动"**：`FiefAuctionEngine.GrantSettlementTo` 无二次拦截（只要求 `target.Leader != null`，
我们立的族都设了族长）⇒ 列表里出现即可授予 ✓。

**产物**：`CalradiaRoundtable.dll` **558592** B / SHA256 `2E4DBC0A591A6FC919842E3096E5DDA8213681AD88185F0625E323AD34E98AA8`（2026-09-28 14:18:34；`.pdb` **144224** / `C623219FC4C42642EE28159CEAFE57145BA662314CD1B2EB1838CF6262616467`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空。⚠️ **本批未改 XML、未新增本地化键**；**`<Version>` 一字未动**；未发版。

**实机验收口径**
- 分封（受封）名单里：**新立的家族应出现在最前面**（0 封地优先），且**总数不再被截到 8 条**；
- 仍受一条**规则**限制（非本 bug）：`Fiefs.Count < MaxFiefsForBid(5)` 与"君主自己不在受封名单里"。

**顺带发现（未改，属"设计名额"不是 bug）**：分封**角逐**的参选名单是 `FiefAuctionEngine` 里
`OrderByDescending(Weight).Take(MaxContestants = 5)`，`Weight = 影响力 ＋（该城战功第一 +500）`——
新家族影响力≈0 ⇒ 基本进不了这 5 个名额（**若该城战功第一是它，则 +500 有机会进**）。
⇒ 若你希望新家族更容易拿地，可考虑给"新立族"在角逐权重上加一个衰减加成（**待你定**，未擅自改）。

**未闭环**：① 角逐名额那条是否要给新家族加成（见上）；② 本批改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-28（二）（**钱轨立族"没分到地"的真相：不是 AI 君主不分，是我们自己的分封圆桌把它抢回去了**）

> **来源（用户原话）**：「走**钱轨**的立族，**AI 君主家族没有分地给这个家族**，你看一下实现」
> ＋ 同句给出的口径：「影响力靠前的都是大家族，**大家族优先拿地、小家族后拿地这个逻辑没问题**，
> **唯一需要真正优先的是"无地家族"**」。

### 一、先证伪"AI 君主不分地"：**它分了，而且每一例都分了**

日志里 **8 例钱轨立族**全部满足：审批行 `AI 君主自批通过 … 授封地 castle_EW3/castle_EN3/castle_EN6/…`（来源 `PickRulerFief`，
即**从君主自己名下**划）＋ 成立行 `封地 X（OwnerClan=新家族）` ⇒ **授地这一步是好的** ✓。

### 二、真正的问题：**地随后被"我们自己的分封圆桌"拿走**

| 证据 | 内容 |
|---|---|
| `[族观测]` 每日 diff | **芬·布拉查**：14:06:46 成立拿到「雷索斯堡」→ **14:10:49 `封地=0`**（**4 分钟**）；**穆尼提德斯** `封地 1 → 0`；**弗罗林** `0 → 1 → 0`（反复） |
| `[分封]`（14:09:31） | 「雷索斯堡」**被原版裁决分给 芬·布拉查**，已拉回王室（芬·格鲁芬多克）听候分封圆桌处置 |
| `[分封]`（14:14:13） | 「雷索斯堡」由 **森民** 以 320880 第纳尔拍得 |
| 旁证（`[叛国]`） | 另有我们立的族被**不忠褫夺**过（如「戴·韦雷克桑堡」09-27 两次）——那是既有机制的正当触发，不是本 bug |

**机制**：立族把君主划出的那块地交给新家族时，**那块地可能还挂在 `state.ActiveAuctions`（待处置表）里**
（它先前是一次**真实攻城**的战果、圆桌尚未落槌）⇒ 每日 `FiefAuctionEngine.ReassertCrownOwnership`
发现"归属漂移出统治家族"就把它**拉回王室**，随后圆桌把它**拍给别家** ⇒ 新家族**刚拿到地就变无地**。
（`TakeDiff` 只比较 **MapFaction** ⇒ 立族这次"同国内换家族"**不会**触发新排期 ⇒ 病根只是"**既有的待处置条目没撤**"。）

### 三、修复（三处）

| # | 落点 | 做法 |
|---|---|---|
| ① | `FiefAuctionEngine.CancelPendingDistribution(...)`（新增）＋ `ClanFoundationEngine.Found()` **⑭.5** 调用 | **授地即落定**：把那块据点从"待处置表"撤下并留痕（与 `GrantSettlementTo` 的"落定即撤下"**同一口径**）。⚠️ 必须排在 ⑭ 易主**之后**（此时归属者才是新家族） |
| ② | `FiefAuctionEngine.ReassertCrownOwnership` 新增豁免 `IsFoundingGrant(...)` | 若漂移到的家族**正是该据点成立时获授的那一家**（`ClanFoundationRecord.GrantedSettlementId` 一致）⇒ **圆桌不拉回、不重新分封**（双保险：即使条目因别的原因重建也不抢） |
| ③ | `FiefAuctionEngine` 角逐名单（`Take(MaxContestants)`） | **`无地（0 封地）家族一律先占名单`**，余额再按 `Weight` 补齐 —— 落在用户口径"**唯一需要真正优先的是无地家族**"上（与上一批 `FiefCouncilUI.GrantCandidates` 的"受封名单无地者排最前"同口径）。**不加"新立族"加成**（用户明确否决） |

**产物**：`CalradiaRoundtable.dll` **560128** B / SHA256 `B65662A5BC9553CA3753AA90661EC081EEA1F1183F1DFCF02F1D4AC495467D0C`（2026-09-28 14:24:51；`.pdb` **144496** / `1C01BE3C31F3078BEFCC546D473AE860DCAA9C3AC49827A5072A6E69EE633762`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空。⚠️ **本批未改 XML、未新增本地化键**；**`<Version>` 一字未动**；未发版。

**实机验收口径（可证伪）**
1. 新立族成立后 `[族观测]` 的 **`封地` 不再掉回 0**（此前 `芬·布拉查` 4 分钟即掉）；
2. 若那块地原本挂在待处置表里，成立日志后应紧跟一条
   `[分封] 「X」本已挂在**待处置表**（原定第 N 天开圆桌…）⇒ **因立族授地给 Y 而撤下**`；
3. 若圆桌仍试图拉回（条目被别处重建），应见 `[分封] 「X」现属 Z——**那是我们立族授给该家族的地** ⇒ 圆桌**不拉回**`；
4. 角逐名单里**无地家族一定在列**（可以对着 `[分封·开价]` 逐名核对）。

**未闭环**：① **立族失败回滚**时（`Rollback` 把地还给原主）**不会**把该据点重新排回待处置表——它会留在王室手里（可接受，但记一笔，日后若需要可在回滚里补排期）；② 本批改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-28（三）（**玩家为君主时：御前会议加"跟自家人也能召集"的入口**，与家族会议同规）

> **来源（用户原话）**：「再给玩家为君主时加一个**和开家族会议一样的**御前会议接口，
> 要不然每次开会都要**国王找族长**太麻烦了」。

**一、现状（为什么"找族长"是唯一路径）**

玩家召集御前会议**只有对话这一条入口**（`hero_main_options` 上的「召开御前会议」），
其条件 `PrivyCouncilCondition` 要求 **对方是本国某家族族长**（`isLeader && sameKingdom && (playerRuler || isRulerClan)`）——
⇒ **君主也得满世界去堵一位族长**才能开会 ✗。
而**家族会议**的入口条件（`ClanMeetingCondition`）是"**自家人**"（`AliveLords` ∪ `Companions`）——
**同伴天天跟在身边** ⇒ 现实中"最常用的那个反而最难达到"，正是用户抱怨的点。

**二、修复**

`RoundtableSubModule.PrivyCouncilCondition` 新增一条路径（与家族会议**逐字同规**）：

```csharp
bool isOwnFamily = (playerClan.AliveLords?.Contains(partner) ?? false)
                || (playerClan.Companions?.Contains(partner) ?? false);
bool viaLord      = isLeader && sameKingdom && (playerRuler || isRulerClan);   // 旧路径（不变）
bool viaOwnFamily = playerRuler && isOwnFamily;                                // 新路径：仅君主
bool ok = proposer && (viaLord || viaOwnFamily);                               // proposer = 非雇佣军基线（不变）
```

- **两个取数口分别判、不用 `Clan.Heroes`**（后者把同伴混进领主口径，见《立族稿》§4.3.1 A）——与 `ClanMeetingCondition` 同规；
- **只在"君主"身份放宽**：**封臣照旧**只能觐见统治者家族的族长（《两级体系》口径不变）；
- 诊断留痕**同步扩展**：把"君主 × 自家人"也纳入（否则"君主对同伴不显示"时无从取证），
  行内新增 `自家人=True/False（族长路径=… 自家人路径=…）`。

**三、顺手订正一处悬空引用（文档失真）**

`AddClanMeetingLine` 的注释里写着"据点菜单那条是兜底（见 `RegisterClanMeetingMenuOptions`）"，
而**全仓核对：该方法从来不存在**（只出现在这条注释里）⇒ 事实上**家族会议也只有对话一条入口**。
已把注释改成事实陈述，并写明"日后若要据点菜单入口，照 `AddGameMenuOption` 正式补（菜单项文案同对话行一样是**注册时取一次**的字符串 ⇒ 需同时补 `Localizer` 中英键）"。

**产物**：`CalradiaRoundtable.dll` **560128** B / SHA256 `758029410901EB0EDA95285B491CC68567E902559FC097523E62CEF2B879166F`（2026-09-28 14:30:00；`.pdb` **144576** / `4596132E9E71E324E6EF2192C42344E0912E075D627F6FAA88CD9F9E1C22D0F3`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空；`_audit_keys.ps1` ⇒ **XML 61/61/61**、`[A]/[B]` 空。⚠️ **本批未改 XML、未新增本地化键**（文案沿用既有 `privycouncil_option`）；**`<Version>` 一字未动**；未发版。

**实机验收口径（可证伪）**
1. **君主**与**自家同伴或族中领主**对话 ⇒ 选项应出现，且日志留一行
   `[御前会议] 对话判定(token=hero_main_options)：对方=… 我方是君主=True … 自家人=True（族长路径=False 自家人路径=True） → 显示`；
2. 该选项仍在**对话首位**（`priority 200`），点击后出的是**议事单**（`PrivyCouncilUI`，不是直接开圆桌）——口径与旧入口一致；
3. **封臣**侧行为**不变**（仍只能觐见统治者家族族长）；非君主玩家对同伴对话**不显示**该选项；
4. 雇佣军基线不变（`IsPlayerProposer` 仍是一票否决）。

**未闭环**：① "据点菜单也能开"（不依赖对话）**未做**——需要时再正式补（见上"悬空引用订正"）；② 本批改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-28（四）（**「波罗斯」30 年无主**：不是城市坏了，是家族挂着一个"已故的外族首领"）

> **来源（用户原话）**：「现在已经 1135 年夏季 1 日了，这个城市在没有领主管理的情况下挂了 30 游戏年，你看一下问题在哪」
> ＋ 三张百科截图（定居点「波罗斯」／家族「列奥尼帕得斯」／人物「约戎」）。

**一、症状与链条（截图即证据）**

| 截图 | 读数 |
|---|---|
| 定居点「波罗斯」 | 所有者 = **约戎** ＋ 家族「列奥尼帕得斯」（南帝国） |
| 家族「列奥尼帕得斯」 | 等级 5／势力 450／**领袖 = 约戎**／定居点 = 波罗斯 |
| 人物「约戎」 | 「**他于 1105 年无疾而终，享年 60 岁**」｜**家族 = `拉西律斯`**（**不是**列奥尼帕得斯） |

⇒ **该家族的 `Leader` 指向一个"早已去世、且根本不在本族"的人** ✗ —— 家族无主 ⇒ 城无主 ⇒「30 年没有领主管理」。

**二、成因（是我们那天那个立族旧 bug 的存量）**

`2026-09-25` 的旧 bug：**把源家族的族长当作"配偶"整户迁走**——
`约戎` 本是 `列奥尼帕得斯` 的族长，却被迁进新家族 `拉西律斯`。搬家只改了**他本人的 `Clan`**，
**没有改原家族的 `_leader` 指针** ⇒ 原家族从此挂着"外族族长"。
而**原版的族长补位只在"族长死亡事件"里发生**：他 1105 年去世时**已属拉西律斯**
⇒ 补位落在拉西律斯那一侧，**列奥尼帕得斯永远补不上** ⇒ 该家与它的城一起"无人管理"30 年。
⚠️ **该 bug 已于 2026-09-26 修掉**（分家三条硬判据：涉及族长的家庭整户不可分等）——
**新案例不会再产生**；但**存量坏档没人治**，本批补的就是这一块。
日志侧同类样本（同一天 `[立族·自救]` 行）：`拉西律斯 / 巴努·亚塔什 / 南浑特 / 速尼特 / 那塔倪斯` **全是"无存活族长（残壳）"**。

**三、修复：每日「首领自愈」`ClanFoundationEngine.HealLeaderlessClans()`**

- **触发条件（只在已经坏了时接管）**：`Leader == null` **或** `!Leader.IsAlive` **或** `Leader.Clan != clan` ⇒ 健康家族**一律不碰**；
- **优先让原版自己挑**（`ChangeClanLeaderAction.ApplyWithoutSelectedNewLeader`：继承规则由原版说了算，我们不掺政治）；
  原版挑不出（多为"无合格继承人"）时，才退到"**族内活着的成员里，成年优先、再按等级降序**"——
  **宁可立个未成年族长，也别留空**（`Clan.Leader == null` 正是让原版 `OnClanChangedKingdom` 必崩的那颗地雷，
  见 `ClanChangedKingdomNullGuardPatch`）；
- **只动 `Clan.Leader` 一个点**：不改归属、不改关系、不建队伍；先对 `Clan.All` **快照**再遍历（补位会触发事件）；
- **覆盖所有家族**（不止我们立的）：首领悬空本身就是坏态——原版的死亡补位打不到它，不修就永远不修，
  且它是"家族莫名消失 / 原版崩溃"的上游；
- ⚠️ **顺序**：`RoundtableBehavior.OnDailyTick` 里本方法排在"流离失所自救"**之前**
  （"无存活族长"的残壳**先补上首领**，下一步才谈得上归国）。

**产物**：`CalradiaRoundtable.dll` **562688** B / SHA256 `E121A70BBA0CBA5B73BF96E7BAA838A0286B6B08FCCCC7893A2E70539331FF18`（2026-09-28 16:57:51；`.pdb` **145076** / `7676BAEE22676BC72DE5B0999B5B7330215107C5BAE3D69862C0ED09E8E887C6`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空。⚠️ **本批未改 XML、未新增本地化键**；**`<Version>` 一字未动**；未发版。

**实机验收口径（可证伪）**
1. 读档后**首个每日 tick**（或次日）应见 `[族·自愈] 「列奥尼帕得斯」首领异常（**已故**（约戎））⇒ 已改立 **X**（…）`；
   同类残壳（`拉西律斯` 等）应同时被补立，或明确报 `**族内无活人可立**`；
2. 百科复查：家族「列奥尼帕得斯」的**领袖应变成族内活人**，`波罗斯` 的所有者随之恢复正常管理；
3. 末行小结 `[族·自愈] 本日小结：补立首领 N 家｜无法补立 M 家`（首日之后应迅速回落为 0，说明是**存量**而非持续产生）。

**未闭环**：① **那 30 年的损失追不回**（城建设 / 驻军 / 繁荣停滞已成事实），本批只保证"此后不再出现"；② **治的是存量**——新案例由 2026-09-26 的分家判据堵住，但**同类坏态若由其它路径产生（例如第三方 MOD 直接改 `Hero.Clan`）仍会进来**，本自愈同样会兜住并留痕；③ 本批改动**未提交**、**未发版**。

> ⚠️ **本节的"补位式自愈"已被下一节（五）取代**——用户指出"**那是结果不是病根**"，正确解法是**族长唯一化**。见 `[Unreleased] - 2026-09-28（五）`。

---

## [Unreleased] - 2026-09-28（五）（**族长唯一化** —— 用户口径订正：一人两家才是病根）

> **来源（用户原话）**：「不对，**你直接复活 NPC 逻辑不符**，这个问题是**同一个 NPC 是两个家族的族长**造成的，
> **把族长唯一化**才是正确的解决方式」。

**一、订正说明（我上一版错在哪）**

（四）里我按"**族长已故 ⇒ 补一位新族长**"来治 —— 用户判断正确：**那是结果，不是病根** ✗。
病根是 **`Clan.Leader` 指向了"同时被多家当作族长"的同一位英雄**：

- `约戎`（`列奥尼帕得斯` 的原族长）被 `2026-09-25` 的立族旧 bug（**当配偶整户迁走**）搬进新家族 `拉西律斯`，
  又因当时"取等级最高者当 husband"而**同时成为新家族的族长** ⇒ **一人兼两家** ✗；
- 佐证：日志同日的 `[立族·自救]` 里 **`拉西律斯` 自己也报"无存活族长"** —— 正是同一个 `约戎`（已故）被它当作族长 ✓；
- 他 1105 年去世后，原版补位只作用于**他当时所属**的那一家 ⇒ 另一家（`列奥尼帕得斯`）**永远挂着已故外族族长**
  ⇒ 家族无主 ⇒ 其城「波罗斯」**30 个游戏年无人管理**。
- **机制层面**：迁移只改了**英雄本人的 `Clan`**，**没有清掉原家族的 `_leader` 指针** —— 这才是根。

**二、新实现 `ClanFoundationEngine.UniqueizeClanLeaders()`（每日；**取代**（四）的 `HealLeaderlessClans`）**

① **拆分双族长**：一位英雄领多家 ⇒ **保留"他自己的家族"**（`hero.Clan`）；
若他**已故 / 无归属** ⇒ **哪家都不留**；其余各家**当场改立本族活人**。
② **残余补位**：唯一化之后仍异常（`Leader == null` / 已故 / 不是本族人）的家族 ⇒ 改立本族活人。
③ **选人口径**：只从**本族活人**里挑（**成年优先 → 等级降序**）；**宁可立未成年，也不留空**
（`Clan.Leader == null` 是原版 `OnClanChangedKingdom` 必崩的地雷）。
④ ⚠️ **绝不复活任何人**：只改 `Clan.Leader` 指针，**已故英雄哪家都不留**；同一轮用 `taken` 集合
保证"新挑出来的人不会被派去第二家"。
⑤ **覆盖所有家族**（不止我们立的）；先对 `Clan.All` **快照**再遍历。

**三、源头护栏（立族侧）**

`Found()` 新增 **⑩.5**：`newClan.SetLeader(migrated[0])` **之后**调
`ClanFoundationEngine.EnsureLeaderUnique(newClan.Leader)` ——
若新族长**还在别家当家**，当场把**那一家**改立本族活人（保留他作自己家族的族长）。
源头其实已被 `2026-09-26` 的三条硬判据堵住（**涉及族长的家庭整户不可分**），这里是**保险丝**
（第三方 MOD / 老档残壳等其它路径仍可能造出"一人两家"）。

**产物**：`CalradiaRoundtable.dll` **564224** B / SHA256 `D8DC69A14C3ACD1640FEBD95B631759B3272E5E5A45EEBDB5EFA6064B4518CE8`（2026-09-28 17:11:16；`.pdb` **145848** / `106C6DACA31694AE997FDF258E5AEA88AF1528505E37E0A8BC44B8AC957ED37D`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空。⚠️ **本批未改 XML、未新增本地化键**；**`<Version>` 一字未动**；未发版。

**实机验收口径（可证伪）**
1. 读档后首个每日 tick 应见
   `[族·唯一化] 「列奥尼帕得斯」的族长 **约戎** 同时领 2 家（他已故 / 无归属 ⇒ **哪家都不留**） ⇒ 改立 **X**（本族…）`
   与 `[族·唯一化] 「拉西律斯」…`（若两家都指着他，两条都会出现）；
2. 末行小结 `[族·唯一化] 本日小结：**双族长**拆 N 处｜改立族长 M 家｜无活人可立 K 家`，**次日起应归零**（证明是存量）；
3. 百科复查：`列奥尼帕得斯` 的**领袖变成族内活人**，`波罗斯` 随之恢复管理；
4. **反证**：若某家族"无活人可立"，日志会写明**保持现状**（**不会**凭空复活已故者）⇒ 那一家仍无主，属已知边界。

**未闭环**：① 那 30 年的损失追不回；② "无活人可立"的家族（只有已故者 / 空）本批**不处理**（不复活、也不硬造人）——
   留待原版或日后新成员；③ 本批改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-28（六）（**每个政策一个结束期限**：由"仅大远征三年"推广为**按档位期限表**）

> **来源（用户原话）**：「我想了想，要不要给每个政策一个结束？就是**除了防御和建设以外**，
> 剩下的三个目标都给一个结束期限」。

**一、现状（为什么该做）**

原先**只有「大远征」有三年上限**（`GreatExpeditionMaxDurationYears`）。其余档位一旦落定就**永不复核**：
战线还在打 ⇒ 不触发 `TargetLost`；又无新战线 ⇒ 不触发 `WarOpened` ⇒ **王国会一直挂着那个档位的国耗**，直到天荒地老。
（用户拟给"剩下的三个"，实际枚举除建设/防御外是**四个**：骚扰 / 袭击 / 远征 / 大远征 ⇒ 本批按**四个**都设。）

**二、期限表（**单一数据源** `RoundtableEngine.ResolutionTermDays`）**

| 档位 | 期限 | 依据 |
|---|---|---|
| **建设 Build / 防御 Defend** | **0 ＝ 无期限** | 内政与守土本就该长期（用户明确排除这两档） |
| **骚扰 Harass** | **42 天（半年）** | 小规模袭扰，半年就该复核一次 |
| **袭击 Raid** | **84 天（1 年）** | 中等强度，一个战季 |
| **远征 Expedition** | **168 天（2 年）** | 大规模用兵，需足够时间见效 |
| **大远征 GreatExpedition** | **252 天（3 年）** | **沿用既有上限**（数值口径一字未改） |

⚠️ 要调期限**只改这一张表**（`DaysPerYear = 84` 为基准）。配套公开 `HasTerm(level)` / `TermDays(level)`。

**三、到期语义：是「定期复核」，**不是**强制停战**

与既有大远征口径**逐字一致**，只是推广到各档：到期 ⇒ 强制重开圆桌会议，让玩家/AI 重新定夺
"这一仗打到什么程度"；计时基准 `StartDay`（每次重议刷新为召开日）**随决议持久化** ⇒ 跨读档连续
（否则反复读档即可无限续期，上限形同虚设）。

**四、落点（5 处）**

| # | 位置 | 改动 |
|---|---|---|
| ① | `RoundtableEngine.ResolutionTermDays` + `HasTerm`/`TermDays` | 新增期限表（原"仅大远征"的两条常量收敛为表里那一行） |
| ② | `RoundtableEngine.IsResolutionExpired` | **取代** `IsGreatExpeditionExpired`：按档位期限判定（建设/防御 = 0 ⇒ 永不判到期） |
| ③ | **计时起点**：`RoundtableEngine` 落定处 ＋ `RoundtableUI` 玩家路径 | 🔴 **本次最实的一处修复**：旧口径**只对"大远征"刷 `StartDay`**（其余档位置 0）⇒ **其余档位永远不到期**，"给了期限"等于没给 ✗ ⇒ 现改为"**凡有期限的档位**（骚扰/袭击/远征/大远征）都刷" |
| ④ | `RoundtableReason.TargetExpired = 6` | 新原因（**只增不改号**：`4 = GreatExpeditionExpired` 保留不动——它可能已写进老档，改号会让老档读回语义错位） |
| ⑤ | `RoundtableBehavior` 每日触发行 ＋ 会期名/原因文案 | 触发改为 `IsResolutionExpired` ＋ 新原因；新增键 **`term_policy_review`（方针复核）** / **`reason_policy_expired`（`{0} 已到期限，`）**（Zh / En 成对） |

**产物**：`CalradiaRoundtable.dll` **564736** B / SHA256 `8EA4CAD60A680A29C76BA905BCD4A1FFE1D7A406DBB48D7CF6929072772848A5`（2026-09-28 18:37:54；`.pdb` **145968** / `B46007EBE4F4DA88424C6081B4FB2F6B7BD40FD6D04BE3B9CCF35E750C79865A`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空；`_audit_keys.ps1` ⇒ **XML 61/61/61**、`[A]/[B]` 空（**本批未改 XML**，两个新键走 `Localizer` 词典）。⚠️ **`<Version>` 一字未动**；未发版。

**实机验收口径（可证伪）**
1. 决议落定后应能看到 `StartDay` 在**各档位**都被记起（旧档位决议的 `StartDay` 为 0，需**下一次会议重定**后才开始计时——**不追溯**）；
2. 骚扰档满 **42 天**（袭击 84 / 远征 168 / 大远征 252）⇒ 每日 tick 应重开会议，会期名 **「方针复核」**、原因行含 **`{档位名} 已到期限，`**；
3. **反证**：**建设 / 防御**档永不因"到期"重开（只能由战况或和平期兜底触发）；
4. 大远征行为**与旧版一致**（仍 252 天，只是走新原因值 `6`）。

**未闭环**：① 期限数值（42 / 84 / 168 / 252）是我按"动员强度递增"取的，**要调只动一张表**；
② 老档里"骚扰/袭击/远征"的 `StartDay` 多为 0 ⇒ 需下次会议重定后才计时（**不追溯**）；
③ 建议后续：战略卡片上显示"**期限 / 剩余天数**"（可解释性），本批未做；
④ 本批改动**未提交**、**未发版**。

> ⚠️ **本节的分档时限已被下一节（七）按用户口径撤回**——时间**只对大远征**有效。见 `[Unreleased] - 2026-09-28（七）`。

---

## [Unreleased] - 2026-09-28（七）（口径大改：**时间只对大远征**；新增**战争目标账本**＋**目标可多选**）

> **来源（用户原话）**：「不，**每个决策的类型也不一样，所以不能单纯看时间**，大远征看时间是因为
> **大远征不能提休战**，其他挡位都有明确的目标，所以其他挡位的停战目标也不同，**远征我觉得是达成了既定目标，
> 既打下了预定的目标城市，触发一次停战**，这个停战要**先开御前会议讨论要不要停战**，再看**会议结果决定要不要
> 引用原版停战裁定**，其他两个也同理，同时还需要**增加每个目标的可多选**，现在都只能选一个目标」。
> ＋ 追加口径：「1 **全部搞定**才能算是既定任务完成｜2 **单一多选**，但要**保留每次开会的既定目标，
> 直到停战以后一次性清空**——不论达成还是没达成，以防多次宣战/被宣战造成的目标覆盖｜
> 3 **骚扰就看我预定的这几个骚扰村镇是不是都被掠夺了**，都被掠夺才算达成｜
> 4 **不需要兜底时限**：时间打长了自然有原版休战兜底，再不行可以开御前会议改目标」。

**一、撤回：时间上限**只留大远征**（（六）那批作废）**

`ResolutionTermDays` 现只对大远征返回 252 天，其余档位一律 0：
**骚扰/袭击/远征的出口是"目标达成"，不是时间**；也不设兜底时限（用户口径 4）。
（（六）那批的 42/84/168 三行已删，**该批从未提交**。）

**二、新增：战争目标账本 `WarObjective`（本批核心）**

| 要点 | 实现 |
|---|---|
| **为什么不挂在决议上** | 决议每次开会都会被重算覆盖 ✗ ⇒ 目标必须**独立记账**（`Models/WarObjective.cs`：敌国 StringId ＋ 目标据点 id 列表 ＋ 首次确立日） |
| **只增不改** | 会议结论里的目标由 `RoundtableEngine.MergeWarObjective` **并入**该敌国的账本（重复的跳过）⇒ 这就是"**保留每次开会的既定目标**" |
| **停战才清空** | `PruneWarObjectives`（每日、逐国）发现**与该敌已不再交战** ⇒ `ClearWarObjective` **整条一次性清掉**（**不论达成与否**）；读档后也跑 ⇒ 老档"仗早打完却还挂目标"的残账被自然清掉 |
| **持久化** | `KingdomState.WarObjectives` ＋ 存档 `RoundtableSaveState.WarObjectives`（`[SaveableProperty(15)]`）＋ `RoundtableSaveDefiner` 注册 `WarObjective`（类型 id **12**）；快照/恢复两端都已接线（**恢复排在决议之前**，否则"无决议但有账本"会被 `continue` 吞掉） |

**三、新增：目标**可多选**（"单一多选"＝矛头单一、据点多选）**

- 模型：`StrategicResolution.TargetSettlements`（**List**）；旧的 `TargetSettlement` 改为**只读**属性（取首个）
  ⇒ `RoundtableEngine.Targeting` / `DraftGenerator` 等**读**方**零改动**，只有写方改成列表；
- 存档：新增 `[SaveableProperty(16)] TargetSettlementIds`（`List<string>`）；旧单值 `TargetSettlementId` **保留并同步写首个**
  ⇒ **老档**读列表为空时由单值回填（平滑迁移）；
- 界面：目标选择**两条路都改多选**——自绘 `M2ChoiceScreen`（`MultiSelect = true`）＋ 原生兜底
  `MultiSelectionInquiryData`（上限由 `1` 改为 `candidates.Count`）；
- 链路：`FinalizeResolution(...)` / `GeneratePlayerResolution(...)` 的第 5 参由 `Settlement` 改为 `List<Settlement>`；
- 留痕：提案日志打印**点名的全部据点与个数**（红线 4）。

**产物**：`CalradiaRoundtable.dll` **569344** B / SHA256 `055B99D8A525BB880E209F93E2383E7B483A9C66DA34EBFE5139E25EA5165195`（2026-09-28 18:49:43；`.pdb` **147416** / `DC06A6656D3CA00E51C692134535DA017EDDBDCDB0FA44ECD82E7D837A207D00`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空。⚠️ **本批未改 XML、未新增本地化键**；**`<Version>` 一字未动**；未发版。

**本批到位／未到位（**诚实分界**）**
- ✅ 到位：撤回时间表 ｜ 战争目标账本（按敌国、只增不改、停战清空、持久化） ｜ 目标多选（模型＋存档＋两条 UI 路径）
- ⛔ **下一批（未做）**：
  ① **达成检测**——城堡/城市＝"已归我国"，**村镇＝"已被掠夺"**（需挂 `MapEvent.IsRaid` 记一笔，
     因为原版村镇**不可占领**，只能掠夺；用户口径 3 正是这个）；
  ② **触发停战会议**——全部达成 ⇒ 触发圆桌会议（新增原因「**目标达成**」＋会期名「**停战复核**」）；
  ③ **停战表决与执行**——议事单加「是否停战」项 ⇒ 表决 ⇒ 通过才 `MakePeaceAction.ApplyByKingdomDecision(我国, 敌国, 赔款, 期)`
     （＝"**引用原版停战裁定**"），否决则维持方针并留痕。

**未闭环**：① 以上"下一批"三项；② 本批改动**未提交**、**未发版**。

---

## [Unreleased] - 2026-09-28（八）（**目标达成 ⇒ 停战复核会议 ⇒ 引用原版停战裁定**（"下一批"三件全做完））

> **来源（用户原话）**：「**直接全做完了我再测**」＋ 前一轮的四条口径：
> 「① **全部搞定**才算既定任务完成｜② **单一多选**，目标**保留到停战**才一次性清空｜
> ③ **骚扰＝预定的这几个村镇全被掠夺**｜④ **不要兜底时限**（时间长了有原版休战兜底，再不行开御前会议改目标）」。

### 一、掠夺记账（骚扰档的达成依据）

新增挂点 `WarObjectiveEngine.OnMapEventEnded`（订阅 `CampaignEvents.MapEventEnded`，与 `WarMeritTracker.OnMapEventEnded` 同处登记）：
`mapEvent.IsRaid` ⇒ 取 `MapEventSettlement` ⇒ **`Settlement.Village.VillageState == Looted`**（真掠夺成功才记）⇒
按攻方 `AttackerSide.LeaderParty.MapFaction` 找到该国对"该村所属国"的目标账本 ⇒ **只记在册目标** ⇒ 写入 `WarObjective.RaidedSettlementIds`（幂等）。
**为什么必须挂事件**：村镇原版**不可占领**，而"被掠夺"是会随时间**恢复的状态** ⇒ **每日轮询会漏**（打完当天没轮到查、或恢复后查不出来都会漏）⇒ 必须"记一次就留在账本"。

### 二、达成检测：**"全部搞定"**才算（用户口径 ①）

`WarObjectiveEngine.IsObjectiveReached(kingdom, obj)`：
**城镇 / 城堡** ⇒ `MapFaction == 我国`（已拿下）；**村镇** ⇒ 已在 `RaidedSettlementIds`（已被掠夺）；
据点**已不存在** ⇒ 不计障碍（否则永远达不成）。目标为空（AI 自裁决议不点名据点）⇒ 不适用本机制。

### 三、停战复核会议

- 新增原因 **`RoundtableReason.ObjectiveReached = 7`**（**只增不改号**：4/6 保留不动）+ 会期名 **「停战复核」**（`term_peace_review`）+ 原因文案带**对手国名**（红线 4）；
- 每日 `WarObjectiveEngine.TickPeaceQuestions`（紧跟 `PruneWarObjectives`）：账本里某项**全部搞定**且该敌仍在交战 ⇒ 记 `PendingPeaceEnemyId` ＋ `TriggerCouncil(..., ObjectiveReached, true, true)`；
- **玩家是君主** ⇒ 由界面问（`RoundtableUI.ShowCouncil` 顶部新增"停战复核"分支：⚠️ 必须**先于** `CurrentResolution == null` 的守卫，否则问询会凭空消失；**自绘 M2 两条路都做了**——`M2ChoiceScreen` 单选「停战 / 继续作战」＋ MCM 关掉自绘时的原生 `MultiSelectionInquiryData` 兜底）；
- **AI 王国** ⇒ `ResolvePeaceByAI` 按**派系立场票决**：**主战派**（军事轴 +1）按**影响力加权** vs 其余 ＋ 君主一票；平票/不明确 ⇒ **倾向停战**（目标已达成 ⇒ 见好就收）；票数与结果全程留痕。

### 四、"引用原版停战裁定"

`WarObjectiveEngine.ApplyPeace` ⇒ **`MakePeaceAction.ApplyByKingdomDecision(我国, 敌国, 0, 0)`**（原版公开入口）。
⚠️ **赔款/期限传 0**：本 MOD **不替原版拟和平条款**（"引用裁定"＝**用原版那套停战生效路径**，自己拟条款会越权改世界、与红线 8 相悖）。
停战后账本由 `RoundtableEngine.PruneWarObjectives` **当日清空**（＝用户口径 ②"停战以后一次性清空，不论达成与否"）。

### 五、状态与存档（**必须持久化**，否则有具体坏事）

| 字段 | 不持久化的后果 |
|---|---|
| `KingdomState.PendingPeaceEnemyId`（`[SaveableProperty(17)]`） | 读档后那届**问询凭空消失**（玩家永远看不到"要不要停战"） |
| `KingdomState.PeaceDeclinedDay`（`[SaveableProperty(18)]`） | 读档后**同一天反复弹**同一个问题（否决形同没否决） |
| `WarObjective.RaidedSettlementIds`（`[4]`） | 掠夺记录丢失 ⇒ 骚扰档**永远达不成** |
| `WarObjective.LastMergedDay`（`[5]`） | 否决节流失效（见下） |

### 六、否决的节流（用户口径 ④）

否决 ⇒ 记 `PeaceDeclinedDay`，**不再天天问**；只有"**目标被更新过**"（`LastMergedDay` 更晚）才值得再复核一次
⇒ 把选择权交回玩家：**想改目标可主动开御前会议**（正是用户那句"再不行可以开御前会议改目标"）。

**产物**：`CalradiaRoundtable.dll` **578048** B / SHA256 `324356BB5307BE950AA00E92EDFEE95260ADFF28BA2BC5FC39CCF7CEFC2C5DBB`（2026-09-28 18:54:11；`.pdb` **149476** / `40CBCB43C77C587FE69042A636B08289FFD5AF484C6FD8B39E7D84881071ADD6`）。
构建 **0 警告 0 错误**；dll / pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空；`_audit_keys.ps1` ⇒ XML 61/61/61（新键走 `Localizer` 词典，Zh/En 成对）。⚠️ **本批未改 XML**；**`<Version>` 一字未动**；未发版。
⚠️ **编译期实证一处 API 误用**：`Settlement` **没有** `VillageState`（CS1061）⇒ 它在 **`Settlement.Village` 组件**上，已改。

**实机验收口径（可证伪）**
1. **掠夺记账**：`grep "掠夺"` ⇒ `[战争目标] {国} 掠夺「{村}」⇒ 记入对 {敌} 的目标账本（已掠夺 n/m）`；不在目标里的村镇掠夺**不记**；
2. **达成举手**：`grep "全部搞定"` ⇒ `[战争目标] {国} 对 {敌} 的既定目标**全部搞定**（N 个…）⇒ 召开**停战复核**会议`；
3. **会议结果**：AI ⇒ `[战争目标] {国} 停战复核**会议结果**：主战派 X vs 停战派 Y（按影响力加权）⇒ **通过/否决**`；
   玩家 ⇒ 弹「**停战复核**」屏（停战 / 继续作战 两项），确认/取消都收口；
4. **引用原版裁定**：`grep "引用原版停战裁定"` ⇒ `**停战复核通过** ⇒ 引用原版停战裁定：A × B 停战`；随后应见 `[战争目标] 与 X **已停战** ⇒ 清空其目标账本`；
5. **反证**：**大远征**不会走这条（它无据点目标、且不能议和）——它仍只受 **252 天**时间上限约束；**建设/防御**永不因本机制动作。

**未闭环**：① 赔款/期限**传 0**（不另拟条款）——若你要"带赔款的原版裁定"，说一声改传参；② 目标**全部达成但敌国已被别国灭掉** ⇒ 账本由 `Prune` 之外的分支留着（不误触发，属可接受）；③ ~~本批改动**未提交**~~ ✅ 已提交 `d7b5817`。

---

## [Unreleased] - 2026-09-28（九）（**紧急修复：存档失败「无法创建存档数据」——漏注册 `List<WarObjective>` 容器** ＋ 新增存档审计脚本）

> **来源**：用户「刚刚加的东西似乎有问题，我存个档失败了，提示无法创建存档数据」。

### 一、根因（一行之差，但**这一档直接存不了**）

`RoundtableSaveState.WarObjectives` 的类型是 **`List<WarObjective>`**。上一批做了两件事中的**一件**：
- ✅ `AddClassDefinition(typeof(Models.WarObjective), 12, null)`（**类型**认识它了）
- ❌ **漏了** `ConstructContainerDefinition(typeof(List<WarObjective>))`（**容器**没注册）

⇒ 存档系统在构造这个容器时**找不到定义** ⇒ 直接报**「无法创建存档数据」**（读档侧则是另一种表现：陷入死循环）。

⚠️ **这是"老雷"原样复发**：本定义文件的开头注释与变更案 §7.1 **早就写着**"缺任一容器都会让反序列化找不到容器定义而陷入死循环（v1.1.2 卡死的老雷）"——
但那条经验**只覆盖了"读档"侧**，这次的病灶在**"存档"侧**（表现不同：**报错**而非卡死）⇒ 说明"写下的教训"如果只是一句话，**照样会忘** ⇒ 见第三节的机械化对策。

### 二、修复

`RoundtableSaveDefiner.DefineContainerDefinitions()` 补一行：**`ConstructContainerDefinition(typeof(List<WarObjective>));`**
并在该行上方留注释，写明"注册类 ≠ 注册容器"两件事必须同时做（免得后人又只做一半）。

**影响面**：**只影响"建新档"**——既有存档**不受影响**（新 dll 读旧档照旧：新类型/新字段读不到就是默认值）。
⚠️ 那次**失败的存档槽**若留下了残缺文件，**建议直接删掉、不要去读**（读残缺档正是 v1.1.2 卡死那类风险的入口）。

### 三、防返工：新增 `_audit_save.ps1`（机械核对，不靠人记）

把这类漏项从"靠人记"改成"靠脚本查"（**纯 ASCII** ⇒ 规避 PS5.1 无 BOM 按 ANSI 读的中文乱码坑）：

| 检查 | 内容 |
|---|---|
| **[A]** | 每个带 `[SaveableProperty]`/`[SaveableField]` 的类 ⇒ 必须有 `AddClassDefinition` |
| **[B]** | 每个 saveable 属性用到的容器（`List<T>` / `Dictionary<K,V>`）⇒ 必须有 `ConstructContainerDefinition` |
| **[C]** | 注册了但源码里找不到的类 ⇒ **仅提示**（`StrategicResolution`/`KingdomState` 是**为旧档保留**的，**绝不能删**） |
| **[D]** | 嵌套容器（`List<List<…>>`）⇒ 必须为零（本设计不支持） |

**反证（证明这脚本真能抓到本次这个 bug）**：
- 对 **HEAD（出问题那版）** 的定义文件跑 ⇒ `[B] MISSING: List<WarObjective>` ✔ 精确命中；
- 对**修复后**的树跑 ⇒ `RESULT: PASS（A=0 B=0 D=0｜info: legacy=1）` ✔。

**产物**：`CalradiaRoundtable.dll` **578048** B / SHA256 `7E632FB262F4986D51A39569455B59F8831A901B87559CE27EBBCF2B51FA3F6E`（2026-09-28 19:23:59；`.pdb` **149480** / `111566FDE2E5CCE32238697B325287AAE0CE947424FF1CAE95FE61453657FDD4`）。构建 **0 警告 0 错误**；dll/pdb **两侧 SHA256 逐位一致**；`_audit_deploy.ps1` ⇒ `[1]/[2]/[3]` 全空；`_audit_keys.ps1` 未受影响；`_audit_save.ps1` ⇒ **PASS**。⚠️ **未改 XML**、**`<Version>` 一字未动**、**未发版**。

**验收口径（可证伪）**
1. **能存档**：任意时刻手动存档 ⇒ **不再**出现「无法创建存档数据」；
2. **新字段真的进去了**：读回存档后，`[战争目标]`/停战复核链路照常（账本、`PendingPeaceEnemyId`、`RaidedSettlementIds` 都在）；
3. **旧档照旧能读**（新类型是新增的，旧档不含 ⇒ 取默认值）；
4. **回归**：以后每批改完先跑 `_audit_save.ps1`，**必须 PASS** 再部署。

**未闭环**：① 本修复**未提交**（等你说"提交"）；② 若你的存档槽里已有那次失败留下的残档，按上面第二节**删掉**即可。

---

## [Unreleased] - 2026-09-29（十）（**全量代码审核**：抓到 1 处真回归 ＋ 死代码清单 ＋ 新增 `_audit_code.ps1`）

> **来源**：用户「来吧，开始做全量代码审核」（承接转正六批时那句「**误删的公共件做全量审核的时候能找出来**」）。

### 一、方法：先机械化，再人工复核

新增 **`StrategicCouncil/_audit_code.ps1`**（纯 ASCII，规避 PS 5.1 无 BOM 按 ANSI 读的坑），六项文本级检查：

| 检查 | 内容 |
|---|---|
| **[A]** | 私有成员（const / 字段 / 方法）全仓只出现**一次**（＝只剩声明）⇒ 死代码 |
| **[B]** | `[SaveableProperty]` 成员全仓只出现一次 ⇒ 死存档字段（没人读写的持久化负担） |
| **[C]** | 任意成员全仓只出现一次 ⇒ **真孤儿**（⚠️ 首版判据写成"只在本文件内被引用"，把每个普通私有辅助方法都算进去了 ⇒ 58 行噪声，同日改为"全仓仅一次"） |
| **[D]** | 遗留标记（`TODO/FIXME/XXX/HACK` 与「临时/暂时/先这样/待办」） |
| **[E]** | 静默 `catch { }` 清单（**仅盘点**：本项目多处是有意吞异常，带注释说明） |
| **[F]** | `Localizer` 词典里**从未被字面引用**的键（`attitude_*` 属运行时拼装 ⇒ 白名单排除） |

扫描面：**85 文件 / 27,590 行**。

### 二、⚠️ 抓到 1 处**真回归**（转正脚本误删，已修）

**症状**：`FiefAuctionUI.TryNotifyPlayer` 里那行
`ShowNextFrame(() => ShowBidding(kingdom, state, auction, playerClan));`
被「删原生兜底」的批量脚本当成兜底删掉了 ⇒ **`ShowBidding` 全仓零调用** ⇒ **玩家再也进不了出价界面**。

**根因（脚本模型的适用边界）**：第 5 批脚本的模型是"`if (M2Ui.Enabled)` 之后直到方法末 ＝ 原生兜底"。此处**不成立**——
该 `M2Ui.Enabled` 段只覆盖"**大贵族不参拍**"的通知分支，**后面还有正常路径**（玩家可参拍 ⇒ 打开出价界面）。
⇒ 已在原处补回，并把"**`if (M2Ui.Enabled)` 之后未必是兜底**"写进本次审核结论（脚本已不再是唯一依据）。

**为什么靠编译器抓不到**：删掉的是**一行调用**，语法完全合法、类型也正确 ⇒ 只有"**调用图/孤儿**"视角（本次的 [C]）才看得见。
这正是"误删的公共件要靠全量审核找出来"的真实案例。

### 三、清掉的死代码（6 处私有成员，转正后遗留）

`DefenseRequestEngine.DefenseAffinity`（三维轨残骸）、`RoundtableEngine.ClanPolitics.BloodFeudRelation`、
`FiefContestUI.ToEncodedIds`、`RoundtableUI.BuildProposalOptions` / `BuildCouncilText` / `ToClanIds`（都是被删的 `ShowProposalSelection` 原生链遗留）。

⚠️ **删除过程本身踩了两次坑（如实记录）**：批量删方法时，**多行签名**只删掉了签名行、把方法体留成了**孤立 `{…}` 块** ⇒ 类收尾括号被顶掉 ⇒ 编译器报出上百个 `CS0106/CS1022`（`RoundtableUI.cs` / `FiefContestUI.cs` / `DefenseRequestEngine.cs` 各一次）⇒ 均已按"孤立块按括号配对精确删除"修好。
**结论：删代码这件事，编译器是最后一道，但不是唯一一道；改完必须回看结构。**

### 四、**存量死代码清单（HEAD 时代就已无引用，非本次造成）**

逐项与 `HEAD` 对照确认（HEAD 出现次数 == 现在次数 == 1 ⇒ 早就是死的）：
`ClanFoundationEngine.DescribeCandidateGate`／`ClanMotionRegistry.HasPending`／`DraftGenerator.TargetKindIdOf`（★）／
`FiefAuctionEngine.ProcessVassalRequests`／`PlayerRequestRelationNeeded`／`ProcessPlayerRequest`／
`StanceBalance.IsCivicStance`／`IsMilitaryStance`／`CivicWeight`。

★ `TargetKindIdOf` 是**级联死代码**：它在 HEAD 的唯一调用方正是本次按"死代码"删掉的那个孤儿 ⇒ 属**预期级联**，不是回归。

**假阳性（须知道，别当真孤儿删）**：`M2ChoiceViewModel.ExecuteChoice0..6 / ExecuteDigit0..9 / ExecuteCancel / ExecutePrevPage / ExecuteNextPage / SetSlotFill` ——
这些是 **Gauntlet 数据绑定方法**，由 **Prefab XML** 调用，文本检索看不见。

### 五、其余发现

- **[B] 死存档字段：0** ⇒ 持久化层干净（含刚修的 `List<WarObjective>` 容器）；
- **[D] 遗留标记：2 处**，均为历史规划占位（`RoundtableDiagnostics` 的文件日志 MCM 化、`RoundtableEngine.Indices` 的政策支持度 API）⇒ 保留；
- **[E] 静默 catch**：多数带注释属有意（"取属村失败按 0 计"等）；**两处无注释**建议补：`ClanFoundationEngine:3685`、`DefenseRequestEngine:714`；
- **规范待同步（3 处，下一批做）**：`代码规范.md` §五"双轨并行"、§九"实验轨必须有开关埋点"、§四"默认关闭的实验轨对外记作零变化"——
  本轮方向已改为"**实机验收通过即转正：删开关 ＋ 删旧路 ＋ 统一一份实现**"，规范需补对应的**转正规约**（否则下一位接手者会照着旧规矩再造一条双轨）。

**产物**：`CalradiaRoundtable.dll` **548352** B / SHA256 见部署核对（2026-09-29 10:16:07；`.pdb` **140308**）。构建 **0 警告 0 错误**；dll/pdb 两侧一致；未改 XML；`<Version>` 一字未动。

**未闭环**：① 第四节"存量死代码"9 项**未删**（本次只报告：删它们会再次触发级联，宜单独一批用"括号配对 + 编译器 + [C] 复跑"三步走）；② 规范 3 处待补；③ **未提交**。

---

## [Unreleased] - 2026-09-29（十一）（**审核修复落地** ＋ **规范补齐 5 处**：把"转正即删旧路"写成规矩）

> **来源**：用户「开始修复，并且补规范吧」。

### 一、代码修复：私有死代码**清零**

- 又清 2 处**级联死代码**：`RoundtableUI.DescribeSupportFor` / `Bar`（它们的唯一调用方是被删的 `BuildCouncilText` / `BuildProposalOptions`）＋ 随之变死的专属常量 `RoundtableUI.BarLength`；
- 给审核点名的 **2 处无注释静默 `catch`** 补上"为什么可以吞"的说明（`ClanFoundationEngine` 的只读认领查询、`DefenseRequestEngine` 的协付款后续动作）；
- ⇒ `_audit_code.ps1` 现在：**dead-private = 0** ✓，dead-save = 0 ✓，dead-key = 0 ✓。

### 二、⚠️ **尝试删除"存量 9 项孤儿"失败，已放弃（如实记录）**

写了"支持多行签名 / 块体 / 表达式体"的删除器，**干跑就发现边界失控**：
`DescribeCandidateGate` 算出 **447-726（280 行）**、`DescribeSupportFor` 算出 **256-369（114 行）**——全是误判（那两个方法各自只有几行）。
⇒ **判定：文本工具不适合删"存量死代码"**（它需要真正的语法树）。**本批不动它们**，只在案：等有 Roslyn/IDE 重构能力时再清。
（`dead-private` 那类"只剩声明"的成员之所以能安全删，是因为它们的边界可由**编译期错误**立刻反证；孤儿们没有这个保护。）

### 三、规范补齐（5 处，本轮的重点）

| 位置 | 新增/修订 |
|---|---|
| **§五** | 新增「**转正即删旧路**（2026-09-29 立 · 用户拍板）」：**五件事一起做**（① 删 MCM 开关＋两个 `crt_*` 键 ② 删旧实现整段、不留关态分支/双实现分派 ③ 同一件事只剩一份实现、删"新旧对照"日志项 ④ **逐条依据行保留** ⑤ 版本记账＋构建部署）；附**本轮已收口的 6 条**；并写明"**公共件判据＝是否仍被在跑的路径调用**"（列了 V2 里必须保留的 7 个件） |
| **§九** | 实验轨埋点三条（开关状态行 / 逐条判定 / 旧轨对照）**限定为"实验期"**；**转正后**折算：①开关状态行删 ②逐条判定行必须留 ③旧轨对照删 |
| **§四** | 版本记账补一条：**转正那一刻起就占版本位**（隐藏行为变默认可见＝功能可见化 ⇒ 中间位；若同时动存档布局 ⇒ 首位）；本轮 6 条转正，发版时须按此记账 |
| **§三** | 把四道自研门禁写成**部署前硬门禁**（`_audit_deploy`/`_audit_keys`/`_audit_save`/`_audit_code`）＋ 两处**已知假阳性**（Gauntlet 数据绑定方法、运行时拼装键名）＋ 新增「**删代码专项规约**」（两轮返工换来的三步走） |
| **§二** | 新增「**静默 `catch { }` 的规约**」：只允许三类边界（Harmony 补丁 / 观测诊断 / UI 回调），其余必须写"为什么可以吞"；并给出反例（把**核心判定的失败**也吞掉＝藏 bug） |

**产物**：`CalradiaRoundtable.dll` **547840** B（2026-09-29 10:37:16；`.pdb` **140088**）。构建 **0 警告 0 错误**；dll/pdb 两侧一致；
**四道门禁全绿**：`_audit_deploy`（33 期望文件，`[1]/[2]` 全 none）／`_audit_keys`（EN=CNs=49）／`_audit_save`（PASS）／`_audit_code`（dead-private=0 / dead-save=0 / dead-key=0；orphan=43＝存量清单＋XML 假阳性；silent-catch=52＝已受 §二 新规约束的清单）。

**未闭环**：① 存量孤儿 43 项（含假阳性）**不删**（理由见第二节）；② ~~本轮**未提交**~~ ✅ 已提交 **`d5d066b`**（32 文件，已推送 GitHub）。

---

## [1.2.2] - 2026-09-29（对外正式发布 · 六条实验轨转正 ＋ 战争目标⇒停战复核 ＋ 存档修复 ＋ 全量审核）

> **发版指令**：用户「走一遍发版流程吧」（承接「定个小版本号，现在版本号到哪了？」）。
> **本版对外版本 ＝ `v1.2.2`** —— 该号 **09-25 就已为在制批次预留**（见 `release-notes\README.md` 的待办条）；本次发版即把它兑现，
> 覆盖 **09-25 ~ 09-29** 的全部在制内容（下方 `[Unreleased] - 2026-09-2x` 各节即其明细，**原文未改**）。
> ⚠️ **`SubModule.xml` 的 `<Version>` 一字未动（冻结在 `v1.2.0.0`）** —— 它是**存档兼容开关**（2026-09-25 实测「一改就坏档」，首传包因此作废重传）。
> ⚠️ **为何记尾位而非中间位**：本版含"转正＝功能可见化"（按 §四 本应记中间位），但中间位会落到 `v1.3.0`，
> 与**内部变更案号 `v1.3.0`（决策模块）撞名**（"一名两义"是历史上特意避开的坑）⇒ 按 §四 新补的**例外**走尾位，并在本节声明。
> ⚠️ **订正记录（2026-09-29）**：定号过程中我一度定为 `v1.3.1`（误以为 `v1.2.2` 已被占用），核对 `release-notes\README.md` 后改回 **`v1.2.2`** —— 该号本就为在制批次预留，**未浪费号段**。

**本版范围**（明细见各 `[Unreleased]` 节）：

| # | 内容 |
|---|---|
| ① | 立族动议两条断链修复 |
| ② | 立族定制 NPC 技能体系重构：11 套模板 → **4 壳 ＋ 正交两表**（含模板 XML） |
| ③ | 家族退盟空引用加固：**Harmony 治本补丁** |
| ④ | **派系立场体系** |
| ⑤ | **战争目标达成 ⇒ 停战复核 ⇒ 引用原版停战裁定** |
| ⑥ | **存档失败修复**：`List<WarObjective>` **容器漏注册** |
| ⑦ | **六条实验轨转正**（删 MCM 开关 ＋ 删旧实现 ＋ 同一件事只剩一份实现） |
| ⑧ | **全量代码审核**：修 1 处真回归（`ShowBidding` 被误删 ⇒ 玩家出价界面打不开）＋ 私有死代码清零 ＋ 新增四道部署前门禁 |
| ⑨ | 规范补齐 5 处（§五「转正即删旧路」等） |

**产物**：`CalradiaRoundtable.dll` **547840** B / SHA256 `1DE1A10EA473F547C542C89B68B2CDD1D10450D9…`（`.pdb` **140088** / `62EA468A…`）——
构建 **0 警告 0 错误**、dll/pdb 与部署目录**逐位一致**；**四道门禁全绿**（`_audit_deploy` 33 期望文件 [1]/[2] 全 none；`_audit_keys` EN=CNs=49；`_audit_save` PASS；`_audit_code` dead-private=0 / dead-save=0 / dead-key=0）。
**发布包**：`release\CalradiaRoundtable_v1.2.2.0_20260929.zip` —— **1,229,662** B / SHA256 `4176545D17FCAF9BA93D34716703C5CC04A563794EBA18817CD8E129C524E633` / **23** 条目 / 解压 **3,368,197** B / 污染检查干净。

**发版记录**：`release-notes\steam_20260929.md`（Steam 工坊：含 `ChangeNotes` 文案与上传命令模板）＋ `release-notes\github_20260929.md`（GitHub：tag / 附件 / `digest` 口径）。
**本版实现提交**：`d5d066b`（32 文件，+1109/−2474）；发版同步提交见 `github_20260929.md`。

**已上线（2026-09-29 实测）**：
① **Steam 工坊**：上传器 `Uploading done!`（`k_EItemUpdateStatusCommittingChanges` 后）＋ **线上核验**（公开 API）`result=1` / `time_updated` **2026-09-29 15:27:25** / `file_size` **3368197**（**＝本地包解压总字节**）/ `visibility=0`（公开）/ 描述 **7804 B 未变**（两条首行 `v1.2.0`→`v1.2.2` **等长** ⇒ 未触及第 5 个坑的体积上限）；上传末尾那行 `Console.ReadKey` 堆栈是**"按任意键退出"在无控制台下的噪声**，非失败（线上已核验）。
② **GitHub Releases**：tag **`v1.2.2`**（annotated `c1ca6fc3…`）→ `d73b877`；Release **`398911537`**（正文取本节，1,997 字符）；附件 **`597580374`**，`digest` 与本地 SHA256 **逐位相符**。

**未闭环**：工坊**正文内容**仍为 v1.2.0 的描述（按指示**只升首行版本号**；「■ v1.2.0 新增」段保持原样 —— 那是 **v1.2.0 功能**的标题）。

---

## [Unreleased] - 2026-09-30（**封臣提案也可点名用兵目标**（用户报为 bug））

> **来源**：用户「发现个问题，现在玩家作为封臣的时候，御前会议提案，袭击以上挡位没有目标选择权，按理来说应该是可以做选择的，修一下」。

### 一、根因（旧设计写死在代码里）

`RoundtableUI.ContinueProposal` 原文：`if (isRuler && DraftGenerator.IsOffensive(level))`
⇒ **只有君主进第二阶段点名目标**（原注释写明"封臣只提案、不决定目标"，用兵目标由君主裁定）；
且下游**两处把 `isRuler` 写死为 `true`**（因为原来只有君主会走到那里，所以语法上"没暴露"）。

### 二、改法（封臣可点名，但**不越权**）

| 位置 | 改动 |
|---|---|
| `ContinueProposal` | 去掉 `isRuler &&` ⇒ **君主与封臣都进目标选择**（大远征走选国屏） |
| `ShowTargetSelection` / `ShowTargetKingdomSelection` | 新增 `bool isRuler` 形参；**下游两处硬编码 `true` 全部改为传入值**（否则封臣会走成"君主直采"路径，反而更糟） |
| `DraftGenerator.ApplyNamedTargets` | **新提取的单一数据源**：原先"多选据点 / 矛头国取首个据点的所属国 / `TargetWasEnemy`"这段只写在 `GeneratePlayerResolution` 里，现两条路径共用 |
| `GenerateResolutionWithPlayerProposal` | 新增 `playerTargets` / `playerTargetKingdom` 形参；**只在"裁定采纳的正是玩家提的那一档"时**才并入玩家点名目标，否则目标仍由 AI 按类型自选（＝原行为，**不越权替决议改世界**） |

留痕（验收口径，打点放在**调用方**，`DraftGenerator` 保持纯函数 —— §五红线）：
`[提案目标] 封臣点名目标：玩家主张={档} ⇒ 裁定档位={档}（采纳玩家主张 ⇒ 用玩家点名目标／未采纳玩家主张 ⇒ 改由 AI 按类型自选）｜最终目标={据点或国家}`

**产物**：`CalradiaRoundtable.dll` **548864** B / SHA256 `FCC0320698FBD9D0750FE3395E0FF3A61AC7C0A22D6A132A405A8C787A0FE6E8`（`.pdb` **140256** / `B9F6F362E4256D748B0DCD2DB05123898A325FB25B6BEA9C88473A9DDF833FDF`）。
构建 **0 警告 0 错误**；dll/pdb 两侧一致；`_audit_deploy` ⇒ `[1]/[2]` 全空（`[3]` 仅旧 `.bak` 与游戏日志）；`_audit_keys` ⇒ EN=CNs=49（**未改任何文案键**）；`_audit_save` ⇒ PASS；`_audit_code` ⇒ dead-private=0 / dead-save=0 / dead-key=0。
⚠️ **未改 XML**、**`<Version>` 一字未动**、未发版。顺带把部署目录的 `README.txt` 同步为仓库版（v1.2.2 那次升版只改了仓库侧，`_audit_deploy` 的 `[2]` 报了 DIFF，已消除）。

**验收口径（可证伪）**
1. 玩家为**封臣**时提**袭击 / 远征** ⇒ **应弹出目标选择屏**（城堡 / 城市，**可多选**）；
2. **大远征** ⇒ 弹**选国屏**（敌国列表）；
3. `grep "封臣点名目标"` ⇒ 采纳玩家主张时写"用玩家点名目标"、否则写"改由 AI 按类型自选"，且 `最终目标=` 与界面所选一致；
4. 玩家为**君主**时行为与改动前**完全一致**（同一路径，仅把常量参数改成传值）。

**未闭环**：① ~~本批改动未提交~~ ⇒ **已随 `9cdee60` 落地**（与下方「停战复核加固」批同处一提交）；② 若裁定采纳的是君主主张，玩家点名的目标会被忽略 —— 这是**刻意**的（目标必须服务于被采纳的战略）；若你要"玩家点名的目标也反过来影响裁定"，说一声再议。

### 三、AI 也享有"自选目标"（同日追加 · 用户口径：「那 AI 呢？…包括 AI 是否可以多选目标」）

**改前**：AI 侧**根本不点名**——`Adjudicate` 一律 `TargetKingdom = FindWeakestEnemy(...)`（最弱敌国），据点则事后由 `RoundtableEngine.KindMatches` 按类型自选 ⇒ 机制只做了一半（玩家能点名、AI 不能）。

**改后**（与玩家**完全对称**：**谁的主张被采纳，就用谁点名的目标**）：

| 位置 | 改动 |
|---|---|
| `DraftGenerator.PickAiTargets` | **新增**：AI 自己挑"目标国 ＋ 据点"——目标国取**候选首条**（`GetTargetCandidates` / `GetTargetKingdomCandidates` 已按"本次会议战线 → 交战国 → 距我方疆域由近及远"排好，与玩家在界面看到的首条一致）；据点**只点该目标国的**（保证"决议 ≈ 宣战对象"不矛盾）；**大远征只点国家、不点据点**（与玩家选国屏同口径） |
| `MaxAiTargets = 3` ＋ 按档位递增 | **AI 的多选数量**：骚扰 **1** / 袭击 **2** / 远征 **3**（上限 3） |
| `ApplyAiNamedTargets` | **新增**：AI 侧点名目标的**统一出口**（`GenerateResolution` 常规裁定、`GenerateResolutionWithProposal` AI 会议两条路都走它） |
| `GenerateResolutionWithPlayerProposal` | 玩家主张**未被采纳**时，不再只塞"最弱敌国"，改为**AI（统治家族）自己点名**——即"你当封臣时，AI 君主也会点它自己的目标" |

**产物（本追加）**：`CalradiaRoundtable.dll` **549376** B / SHA256 `27BAACCE400A122F2E5C88A13D8F52E42AC19F846A057C0045F6AB904AC17BDB`（`.pdb` **140656**）。构建 **0 警告 0 错误**；`_audit_deploy` `[1]/[2]` 全空；`_audit_keys` EN=CNs=49（**仍未改任何文案键**）；`_audit_save` PASS；`_audit_code` dead-private=0 / dead-save=0 / dead-key=0。

**验收口径（可证伪）**
1. **AI 王国**（或"你是封臣、君主是 AI"的王国）出进攻决议 ⇒ `grep "\[AI目标\]"` ⇒ `[AI目标] {国} {档}｜目标国={国}｜据点={据点、据点…}`；
2. **多选**：袭击应见 **2** 个据点、远征 **3** 个（同一目标国），骚扰 **1** 个村镇；
3. **大远征**：只出现 `目标国=…｜据点=（未点名，按类型自选）`（矛头是国家）；
4. 与玩家路径一致：**采纳谁的主张就用谁点的目标** —— 玩家主张被采纳 ⇒ 用玩家所点；未采纳 ⇒ 用 AI 所点。

**未闭环**：① ~~未提交~~ ⇒ **已随 `9cdee60` 落地**；② 同上一节；③ AI 的多选数量目前**按档位**递增（骚扰1/袭击2/远征3），未接族性（如"好战者点更多"）——若要按性格分化，说一声再加。

---

## [Unreleased] - 2026-09-30（二）（**停战复核从未触发**：诊断 ＋ 三件套加固）

> **来源**：用户 2026-09-30 实机报「**停战以后没开御前会议**，你看一下怎么回事」；诊断见下；用户裁决原话：
> 「**三个一起吧，让玩家有点参与感，同时也可以视情况决定要不要战争扩大化**」。
> **变更案**：`docs\design\变更案-2026-09-30-停战复核参与感.md`（机制改动，按 §六 体例立案）。

**诊断（改动的依据 · 全部实测）**

1. 整份 `council_debug.log`（**171,873 行**，09-08 ~ 09-30）里**没有一次** `[战争目标] … 全部搞定 ⇒ 召开停战复核`；
   会期名分布（战时会议 854 / 圆桌会议 279 / 战后重整会议 275 / 常设会议 81 / 御前会议 12）**也没有「停战复核」届**
   ⇒ 本功能自 09-28 上线以来**一次都没触发过**（不是"偶发漏开"）。
2. 末次实例（**第 26317 天**）原始行序：`19:12` 决议「远征」（目标＝**巴尔加德、西比尔、瓦尔诺瓦波尔**）→ `19:50` 取巴尔加德
   → **`20:58:59`** 取瓦尔诺瓦波尔 ＋ 西比尔归我国，**同一秒** `[战况] 战事结束 斯特吉亚 ↔ 诺德`，
   紧接 `与 斯特吉亚 已停战 ⇒ 清空其目标账本（原有 3 个）`。
3. **两条根因**（都不是"漏写代码"，而是**时机**与**口径**）：
   - **顺序**：每日收口 `PruneWarObjectives`（清账本）**先于** `TickPeaceQuestions`（判达成）⇒ 判的时候账本已空、直接早退；
   - **判据**：达成要求"全部搞定 **且仍在交战**" ⇒ 原版停战一旦抢先，这届复核**永远不会开**
     （与"原版休战兜底"的既定口径一致，但玩家只看到"停战了、会没开"）。
   - 另：**停战是原版外交发起的**（本 MOD 只在大远征档封锁议和）⇒ "停战没经会议"**不违反**红线 8。
4. 附带事实：**玩家是诺德封臣**（`我方君主=False`，家族 布卢托斯，君主 奥特尔）⇒ 即便触发，君主那一支也只会**静默票决**。

**三件套（对应"三个一起"）**

| # | 改动 | 落点 |
|---|---|---|
| A | **据点易主当刻判达成**（事件驱动，抢在原版停战之前开会） | `WarObjectiveEngine.OnSettlementOwnerChanged`（挂 `CampaignEvents.OnSettlementOwnerChangedEvent`，签名**反射核实**）＋ `TryRaisePeaceQuestion`（与每日兜底**共用同一实现**） |
| B | **抢先留痕**：原版停战抢在复核前面时记一行 | `RoundtableEngine.PruneWarObjectives`：清账本前若"其实已全部达成" ⇒ `[停战复核] 未触发：… 原版停战抢先（N 个已全部达成）` |
| C | **封臣参与**：宽限窗口 ＋ 游说票 ＋ 随会提案 | `PeaceLobbyDays=2` 表态窗口；界面**开场问一次**（主和／主战／不表态，`M2ChoiceScreen`，`LogTag=[停战复核·游说]`）；`ResolvePeaceByAI` 把玩家家族票**改走游说**（影响力 ×2，**避免一族两票**）；未被采纳时**单独播报** |

**存档**：新增 `KingdomState.PendingPeaceDay` / `PlayerPeaceLobby` ⇒ 快照 `[SaveableProperty(19)]` / `[SaveableProperty(20)]`
（⚠️ 18 号已被 `PeaceDeclinedDay` 占用，**只增不改号**；老档取默认值 ⇒ 窗口判据自然成立，不会卡住不决）。

**产物（本追加）**：`CalradiaRoundtable.dll` **559104** B / SHA256 `7F62203DEDEEA4CE45DF5367733A05559F40136BE0C87E692D0C48C597959BEE`（`.pdb` **142220** B）；构建 **`-c Release`**、**0 警告 0 错误**；已部署（仓库/部署目录逐位一致）。
**门禁**：四道**全绿** —— `_audit_deploy` 期望 33 文件 [1]/[2] 全 none；`_audit_keys` EN=CNs=**49**、`Localizer` Zh=En=**690**、[A]~[F] 全 none；`_audit_save` PASS；`_audit_code` dead-private=0 / dead-save=0 / dead-key=0。

**验收口径（可证伪）**
1. 取**账本已点名**的据点时，**当刻**出现 `… 全部搞定 … ｜触发源=据点易主`，并弹「停战复核」（原先只在每日收口判、且常被停战抢先）；
2. **封臣**身份下，该届会议**开场先出游说屏**；选主战后日志出现 `[停战复核] … 计票：玩家…游说**主战**，权重 …`；
3. 若原版停战抢先，日志出现 `[停战复核] 未触发：… 原版停战抢先`（一眼区分"抢跑"与"真没达成"）。

**提交**：**`9cdee60`**（已推送 `origin/main`）。⚠️ 该提交**同时携带上一节「封臣可点名用兵目标」批此前未提交的源码改动**（两批落在同一提交，**各自内容完整**；上两节的「未闭环 ①」已一并订正）。

**未闭环**：① 实机验收待用户（封臣游说屏是**新增界面节点**，尤需确认弹屏时序：游说屏 → 圆桌会议）；② "扩大战事"目前**复用既有圆桌提案链**（未单独做第三个按钮）——若要一个直给按钮，说一声再加。

---

## [Unreleased] - 2026-09-30（三）（**停战复核 · 第二轮**：计票分流 ＋ 君主否决权[代价按政体] ＋ 战后会议不再因读档丢失）

> **来源**：用户复核第（二）节的时序后追加裁决：「1、同意，**并且加一个，代价要看政体来决定**；
> 2、**可以不开，但是正常议和以后的和平期政策决定会还是得有**；3、不用」。
> **变更案**：`docs\design\变更案-2026-09-30-停战复核参与感.md` §八（第二轮修订）。

**口径改动（相对第（二）节）**

| 项 | （二） | （三） |
|---|---|---|
| 计票含谁 | 各家立场票 ＋ **君主本人一票** ＋ 玩家游说票；和/战直接落定 | **君主不再投票** —— 他是"**认可 / 否决众议**"的裁定者（职责与权重分离） |
| 战占多 | 仍等 2 天窗口 → 票决 → 维持现方针 | **不等窗口、当刻收口**：维持现方针 ＋ 播报，随后**照常进圆桌会议**（可提案升档） |
| 和占多 | 票决 ⇒ 直接停战 | **交君主**：玩家君主 ⇒ 问询屏（**屏上列出众议**）；AI 君主 ⇒ 裁定，**可否决** |
| 君主否决 | 无此概念 | **有**，且须付**按政体决定**的代价 |

**君主否决众议（新增）**：门槛＝① 君主／其派系**主战** 且 ② 君主家族影响力 ≥ 主和派总量 × **1.5**；
代价＝影响力 −（主和派总量 × **0.25** × `PeaceVetoCostScale`）＋ 每位主和派家族 不忠 +（**1.5** × `PeaceVetoDisloyaltyScale`）。
乘子（**`GovernmentProfile` 新增两字段＝单一数据源**）：专制 **0.6 / 1.5**（否决便宜但离心重）、寡头 1.2 / 1.0、议院 **2.0 / 0.8**（压票＝违宪，最贵）、联邦 1.5 / 1.2、中立 1.0 / 1.0。
**玩家君主同口径**：屏上选项**预告代价**（`DescribePeaceVetoCost`），实扣与预告**同一函数**；两笔代价各自 try/catch 自兜（代价没落成也**不影响决议落地**）。

**"议和之后的和平期决定会"必须仍有**：原有 `TargetLost` ⇒ **3 天**后「战后重整会议」保留；
并**修一处真缺口** —— `StrategicResolution.TargetWasEnemy` 原**刻意不持久化**，读档后变 false ⇒ 战后会议被推迟到**一年一度**的常设会议
（＝"仗打完了却不议事"）⇒ 现追加 `RoundtableSaveState(21)` 随档（旧档缺字段取默认 false，平滑）。
⚠️ 澄清：**"和占多且君主停战 ⇒ 不开"指那届「停战复核」会**；**战后重整会议是另一场**，照旧开。

**产物（本追加）**：`CalradiaRoundtable.dll` **564224** B / SHA256 `1A8CB20CA08D2061654C7C0B33848732CBE8822D6910D258963C011586BC4BEA`（`.pdb` **143264** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：四道**全绿**（deploy [1]/[2] 全 none；keys EN=CNs=49、`Localizer` Zh=En=**695**、[A]~[F] 全 none；save PASS；code dead-private=0 / dead-save=0 / dead-key=0）。
⚠️ 途中**自查抓到并修掉两个自己的问题**：① `StateManager` 无 `using System` ⇒ 新代码用 `Math` **编译失败**（改 `System.Math`）；
② 重构把 `notify_peace_lobby_peace_lost` 弄成**死键**（键门禁 [G] 报出 ⇒ 补回"战占多而玩家游说主和"的单独播报）。

**验收口径（可证伪）**
1. 战占多 ⇒ `[停战复核] … 众议**主战占多**…⇒ **不交君主**` ＋ 播报，且**照常弹圆桌会议**；
2. 和占多 ＋ AI 君主压得住 ⇒ `[停战复核] … **否决**主和的众议…｜代价（按「{政体}」政体）：影响力 −X、主和派 N 家各离心 +Y`，且 `[离心]` 行逐家可见；
3. 和占多 ＋ 玩家君主 ⇒ 问询屏 SubLine 带 `（众议：主战 X / 主和 Y）`，"继续作战"选项**带代价预告**；
4. 停战后 **3 天**（**含读档后**）⇒ `[圆桌会议] … 战后重整会议`。

**提交**：**`671b574`**（已推送 `origin/main`；12 文件 / +477 −64）。

**未闭环**：① 实机验收待用户；② 政体乘子为**首版估值**（改 `GovernmentTypes` 一处即可调）；③ "扩大战事"仍复用既有提案链（未做独立按钮）。

---

## [Unreleased] - 2026-10-01（**交叉审核整改 · 第一批**：P0×3 ＋ P1×11）

> **来源**：用户「**代码审查报告-2026-10-01.md**，之前的测试我已经处理过了，暂时没遇到问题，这是交叉审核的报告，**对着报告开始修吧**」。
> **报告基线**：`40c73b7`；报告自身口径：P0×3 / P1×13 / P2×24 / P3×34（＋已证伪 15 条）。
> **本批范围**：**全部 P0 ＋ 11 条 P1**（余者见文末"未闭环"，写明原因）。

**P0（功能永久失效）**

| # | 修法 | 落点 |
|---|---|---|
| **P0-1** | 共用自绘屏"**只拒收、无回滚**"：① 新增 `M2ChoiceScreen.AcceptedCount`（被受理的请求计数）；② **六个调用方**（`GovernmentUI` / `FiefExpediteUI` / `FiefCouncilUI` / `ClanMotionUI` / `ClanMeetingUI` / `DefenseRequestUI`）改为"**受理才置 `_showing`**"，被拒即丢弃本次请求（入口保持可用）；③ `DefenseRequestUI` 遭拒时**把该项留在队首**下帧重试；④ 补上**挂层失败**这条同样"无回调"的路径 ⇒ 挂层失败时**回调取消口**（挂下一帧），彻底消除"已受理但永不回调" | `M2ChoiceScreen.cs`、六个 UI |
| **P0-2** | `M2CouncilSelectScreen.ProcessPendingHandoff`（**整条每帧链唯一裸奔点**）照抄兄弟类补 try/catch ＋ `LogError`（含 StackTrace） | 同左 |
| **P0-3** | 立族账本改记**实际** `StringId`（`newClan.StringId`）——`Clan.CreateClan` 撞号会自动加后缀，记"请求 id"必产僵尸壳＋真家族失去 28 天保命 | `ClanFoundationEngine.cs` |

**P1（逻辑 / 事务 / 口径）**

| # | 修法 |
|---|---|
| **P1-2（半）** | `_firstTickAfterLoad` 复位**移入 `finally`** —— 原先它在 `try` 内收尾，一次异常即 `silent` 恒真 ⇒ 触发链（WarOpened/TargetLost/TargetExpired/Peacetime）全短路 ⇒ MOD"安静地不再议事"。⚠️ **逐国 try/catch 隔离**（同条后半）留待下一批（需整体重排缩进，风险＞收益） |
| **P1-3** | "专注 ×2"改按**多选**判定（`res.TargetSettlements.Contains`）—— 原先只有第一座吃加成，而账本要求全部达成 ⇒ 战线拖长；注释同步改 |
| **P1-4** | `EnemySettlementCache` 纳入统一复位（新增 `StateManager.ResetCaches()`，`OnGameStart` 改调它）＋ **据点易主事件即时失效**（`InvalidateEnemySettlementCache`，挂在既有 `OnSettlementOwnerChanged`） |
| **P1-5** | `StateManager` 内 7 处"吞掉扣费/扣影响力/改封地/属村"的静默 `catch` **全部补 `LogError`**（带家族/据点名＋异常型）；隔离本身保留。**客观证据：`_audit_code` 的 silent-catch 54 → 47** |
| **P1-7** | 申领改为**用扣费前**影响力判定（`influenceBefore`）—— 原先"先扣后判"会让压线玩家因支付本身落选，而 AI 三处读的是未扣余额（两套口径）；扣费失败同时补留痕 |
| **P1-8** | 停战复核取消口**不再等同否决**：`CancelLabel` 改「**稍后再议**」、`OnCancel` 改为**不落定、不付代价、问题保留**（下次会议开场再问）＋ 播报 |
| **P1-9** | 玩家君主与 AI **共用同一门槛**：抽出 `CanVetoPeaceMajority(kingdom, state, out why)`（AI 侧改调它 ⇒ 单一实现），界面侧**门不够即置灰并写明原因** |
| **P1-10** | Harmony 重试前**先 `UnpatchAll(_harmony.Id)`**再逐个重挂（幂等）—— 原先 `PatchAll()` 部分失败后重挂会把已成功的再挂一遍 ⇒ 效果翻倍（本机 0Harmony 2.4.2 实验实证） |
| **P1-11（半）** | 回滚销毁空壳后**显式移出对象管理器**（`RemoveFromObjectManager`，反射 `CampaignObjectManager.RemoveClan`；原版只对叛军家族做）⇒ 不再永久占 id。⚠️ `Leader != null` 那条"保留不销毁"分支**刻意不动**（删一个已有族长的家族＝删活人，风险高于收益），留待单独评估 |
| **P1-12** | 玩家审批路径执行失败即 `Revert`（与 AI 同规）—— 原先失败不撤回 ⇒ **永久死批文**；注释同步改 |
| **P1-13** | 保命补丁加**显式预算**：① 族内无存活领主 ⇒ 放行；② 多活满 **60 天** ⇒ 放行（交回原版 GC）；日志写"已多活 N 天" |

**产物（本追加）**：`CalradiaRoundtable.dll` **568832** B / SHA256 `41A013501281B7840F7D23F3312BFAEA25028DD742E5C84623AAFADE84994995`（`.pdb` **144576** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：四道**全绿**（deploy [1]/[2] 全 none；keys EN=CNs=49、`Localizer` Zh=En=**698**；save PASS；code dead-private=0 / dead-save=0 / dead-key=0，**silent-catch 54→47**）。
⚠️ **自查修掉自己的两处编译问题**：`StateManager` **无 `using System`**（先 `Math` 后 `Exception` 连续踩两次 ⇒ 本批显式补上并留注释）；漏写 `RemoveFromObjectManager` 帮手方法。

**未闭环（下一批候选，按报告 §九 批次推进）**
- **P1-1**（玩家点名目标不进账本 ⇒ 需把"决议落定"收成唯一入口 `CommitResolution`）：**改动跨 `TriggerCouncil` 与 `RoundtableUI.FinalizeResolution` 两处**，属结构性改动，单独一批做更稳；
- **P1-6**（免费分封失败 ⇒ 僵尸条目）：需接 `ApplyGrantMode` 重试链与 `Expedite` 新分支，同上；
- **P1-2 后半**（逐国 try/catch 隔离）、**P0-2 后半**（`OnApplicationTick` 顶层兜底）、**P1-11 后半**（`Leader != null` 分支）；
- **P2×24 / P3×34**（含发布包 DLL 落后两批、包内 10 个前置程序集、旧名/旧版本扫描、门禁覆盖面缺口、35 个死本地化键、4 份变更案归档等）。

---

## [Unreleased] - 2026-10-01（二）（**交叉审核整改 · 第二批**：P1-1 ＋ P1-6 ＋ 两条"后半"）

> **来源**：用户「**继续下一批吧**」（承第一批「对着报告开始修吧」）。

| # | 修法 | 要害 |
|---|---|---|
| **P1-1** | 抽出**决议落定唯一入口** `RoundtableEngine.CommitResolution(kingdom, state, source)`＝**计时起点 ＋ 战争目标入账 ＋ 议和封锁留痕 ＋ 动员代价留痕**；`TriggerCouncil`（会议裁定）与 `RoundtableUI.FinalizeResolution`（**玩家定稿**）**共用同一处** | 原先 `MergeWarObjective` **只有一个调用点**（`TriggerCouncil` 内），而玩家点名的目标是在界面定稿时才写进决议的 ⇒ **账本记的是"将被丢弃的 AI 预案"**：玩家把点名的城全打下来可能**不开会**，反而 AI 预案目标被"达成"时开会。修后：**谁的主张被采纳，谁点的目标就进账本** |
| **P1-6** | 免费分封**未落定**（`GrantFree` 易主失败只 `return`）⇒ ① `Propose` 分支**复位拍板标记**（次日回到"待拍板"重走同一出口）；② `Expedite`（催办）**补 FreeGrant 分支**（原先无分支 ⇒ 玩家催办**静默无效**） | 原先该城**永久留在王室**（每日被 `ReassertCrownOwnership` 钉住、`ScheduleFiefDistribution` 的 `ContainsKey` 守卫让它**再也进不了分封圆桌**，直到读档） |
| **P1-2 后半** | 每日 tick 的逐国循环改为**每国各自 try/catch**（异常隔离 + 逐国留痕） | 原先逐国**共享一个外层 catch**：任何一国抛异常都会**跳过其余王国** |
| **P0-2 后半** | `OnApplicationTick` 补**顶层 try/catch 兜底**（每帧入口是最后一道防线） | 原先任一处漏护栏即冒泡进游戏主循环、**中断该帧后续逻辑**（含 `SettingsPersistence.Tick()`）且日志无痕 |

**其它**：`TriggerCouncil` 里与 `CommitResolution` 重复的"动员代价"块已删（否则同一笔代价**刷两行日志**）；新增落定留痕行 `[决议落定] {国}「{档}」｜来源={会议裁定\|玩家定稿}｜计时起点 …｜目标 N 处`（验收用）。
⚠️ 两处"最小 diff"取舍：`OnApplicationTick` 与逐国循环的 try/catch 块内**刻意保持原缩进**（行为修复优先，缩进重整留待格式化批次），已在两处注释写明。

**产物（本追加）**：`CalradiaRoundtable.dll` **569856** B / SHA256 `1471FC174045B0C7E37FB5DE383ED49326625A5727B3D5DE5EBB6278A24EEC2A`（`.pdb` **144736** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：四道**全绿**（deploy [1]/[2] 全 none；keys EN=CNs=49、`Localizer` Zh=En=698；save PASS；code dead-private=0 / dead-save=0 / dead-key=0，silent-catch 47）。

**还剩（第三批候选）**
- **P1-11 后半**（回滚里 `Leader != null` 那条"保留不销毁"分支：删一个已有族长的家族＝删活人，**需单独评估**，默认不动）；
- **P2×24**：优先 **P2-10/11/13/20**（发布包：重建 + 三方 SHA256 + 包内旧名/缺件/前置程序集扫描）；
- **P3×34**：文档口径（项目报告自相矛盾、CHANGELOG 头部失效、4 份变更案归档）＋ 35 个死本地化键 ＋ 陈旧注释。

---

## [Unreleased] - 2026-10-01（三）（**交叉审核整改 · 第三批**：发布/部署工程 ＋ 文档口径）

> **来源**：用户「**继续**」。本批 = 报告 §九 **第 3 批（item 26/27/28 ＋ 31/32 部分）**。

**① 新增第 5 道门禁 `_audit_release.ps1`**（报告 §七 缺口 1）。补的正是"发布包内容"这一块——四道旧门禁**零处**涉及 `release/`，故 10 个前置程序集与旧名 README **连发三版无人拦**。判据五段：
① 包内文件**白名单**（`代码规范` §十 五件套）；② 必需件齐全；③ **不得含前置/外来 DLL**；④ **包内 DLL 必须与仓库当场构建同哈希**（防"包落后源码"）；⑤ 包内文本不得残留**旧名**（战略评议会／Strategic Council）与**旧游戏版本**（v1.5.2）。
**首次实跑：全绿** —— `extra=0 / missing=0 / foreignDll=0 / staleDll=0 / textHits=0`，[4] 段为 `SAME 1471FC17…`。⚠️ 脚本自带 **UTF-8 BOM**（含中文正则，PS 5.1 下必须带 BOM —— 正是报告 §七 对 `_audit_code.ps1` 的批评点）。

**② 发布包重建（白名单）**：`release\CalradiaRoundtable\` **24 件（含 10 个前置 DLL：0Harmony ＋ Mono.Cecil×4 ＋ MonoMod×5）→ 13 件 / 1,022,763 B**；包内 DLL 由 **547840（v1.2.2 旧件）→ 569856（当场构建）**。⚠️ `release\*.zip` 历史件**未动**（v1.0.0 ~ v1.2.2 仍为已发布产物）。

**③ 部署目录治理（报告 P2-20）**：删除整棵 `src\`（59 文件 / 652,693 B）、`CalradiaRoundtable.csproj`、`.editorconfig`、8 个 `probe_*/verify_*` 脚本、**42 MB 日志**（30,583,757 ＋ 11,512,316 B）与 `.dll.bak`（525,824 B）⇒ 模块根层只剩 `bin / GUI / ModuleData / README.txt / SubModule.xml`。
**门禁判据同步修两处**（否则清理后反而"报错"）：`_audit_deploy.ps1` 的 [3] **目录盲区**（原先只遍历 GUI/ModuleData/bin ⇒ 根目录的 src\、csproj、脚本**永远检不到**）改为**遍历整棵部署目录**；其**期望清单**把 `*.ps1` / `*.csproj` / `.editorconfig` 剔出（部署目录**只应含运行时模块件**）⇒ 复核 `expected=23 / [1][2][3] 全 none`。

**④ 文档口径（报告 §6.4 与 item 31/32 部分）**
- 包内 `README.txt`：旧名 **4 处**（中「战略评议会」×2 ／ 英「Strategic Council」×2）→「圆桌会议 ／ Calradia Roundtable」；游戏版本 **2 处** v1.5.2 → **v1.5.3**；根 `README.md` 游戏版本 **4 处** → v1.5.3；
- `docs\core\项目报告.md` 现状速览「对外版本号」格：删掉**已失效**的「未对外发版…**无 tag**」（09-25 旧口径）与**重复粘贴的残句**，改为按 09-29 双渠道**实证**陈述（`time_updated` 15:27:25 ／ `file_size` 3368197 ／ tag `v1.2.2` ／ Release `398911537` ／ 附件 `597580374`）；
- `docs\core\CHANGELOG.md` 头部第 7 行：删掉"仅存 ⑬/⑭ 两节原文"的**过期硬写**，改为"**以标题搜索为准、不再硬写节数**"，并标明最新收敛节为 `[1.2.2]`；
- `.gitignore`：用字「卡拉**狄**亚」→「卡拉**迪**亚」；补 `_he_compat_patch.ps1` ／ `_mod_compat_audit.ps1` 两条忽略（原先仍以 `??` 出现在 `git status`）。

**未闭环（下一批）**：**P2-9** 35 个死本地化键 ＋ 修两个门禁的**死键判据**（报告 §七 缺口 3：`_audit_code` 的 [F] 结构性永不报警）；**P2-1/2/3/4/5/6/7/8/14/15/17/18/19/22/23/24** 等代码级健壮性；**P3** 其余（源码树更名前残渣 zip、`tools/*` 硬编码路径、跨战局静态残留、`Localizer` 类注释、`ClanFoundationEngine` 拆 partial、§十八 F 规范订正等）。

---

## [Unreleased] - 2026-10-01（四）（**交叉审核整改 · 第四批**：死键清理 ＋ 门禁死键判据 ＋ 4 条代码级 P2）

> **来源**：用户「**继续**」。本批 = 报告 §九 第 2 批里的 **item 24（死键 ＋ 门禁判据）** 与 **item 6/16/22（P2-6 / P2-1 / P2-19）**。

**① 死键清理（P2-9 ＋ §七 缺口 3）**
- **判据重算**（报告口径：**除 `Localizer.cs` 外**代码/XML 零引用）：语料＝`src\**\*.cs`（排除 `Localizer.cs`）＋ `ModuleData\*.xml` ＋ `GUI\**\*.xml` ＋ `SubModule.xml` ＋ `README.txt`（95 文件 / 1.42 MB）；
  先排除"运行时拼接"假阳性（逐个前缀查代码字面量：`council_index_` / `identity_` / `lobby_native` / `substitute_native` … **全部 0 命中**）⇒ 得 **33 个真死键**（与报告 35 个同源，少 2 个：把那 2 个留作误报余量）。
- **删除**：33 键 × **两份字典**（Zh/En）＝ **66 行** ⇒ `Localizer` **698 → 665** 键；`_audit_keys` 复核 **Zh=En=665** 对等 ✓。
  典型：整套 `*_native*`（`lobby_native_*` / `substitute_native_*` / `fief_auction_*_native` / `target_*_native_hint`）、`proposal_next_*`、`council_index_*`、`identity_ruler/vassal`、`privy_agenda_politics*` —— 皆为 2026-09-29「自绘界面转正、删 31 处原生兜底」的漏删旧路文案。
- **同步订正一处陈旧注释**：`M2CouncilSelectScreen` 原先写"`council_title_ruler` / **`_vassal`** 两键保留"，但封臣侧原生兜底早已删除 ⇒ `_vassal` 即死键，已删并在注释里写明缘由。
- **修门禁判据**（这是本条的**要害**）：`_audit_code.ps1` 的 [F] 原用 `Count-Word`（**含 `Localizer.cs`** 的字面量计数）与 `-le 1`——
  而 Localizer 有 **Zh/En 两份字典** ⇒ 每键至少出现 2 次 ⇒ 判据**结构性永不成立**（历史输出恒为 `(none)`，35 个真死键全部漏网）。
  现改为：**构造"除 Localizer.cs 外"的语料（.cs ＋ 模块 XML/TXT），零引用即死键**。**修后实跑：`dead-key=0`**（[F] 段无输出）⇒ 判据与清理结果**互相印证**。

**② 代码级 P2（4 条）**

| # | 修法 |
|---|---|
| **P2-1** 计票日志与实现相反 | `TallyPeaceVote`：玩家**已表态"不参与"**（`none`）时其家族票**也不计**（原先只对 peace/war 跳过 ⇒ `none` 时照旧按派系立场计票，与"其家族票亦不计入立场票"的日志**正相反**）。按报告建议**改实现**：既然问了而他弃权，就不该再用默认立场替他投票 |
| **P2-6** 异常走 verbose 通道（默认零痕迹） | **7 处** `Log(...异常...)` → **`LogError`** ＋ 异常型（`VerboseLogging` 默认 false ⇒ 原先这些异常**默认配置下完全无痕**）：`StateManager` 每日状态机（＋Stack）／`StateManager` 剥夺封地／`FiefAuctionEngine` 收归王室／拉回王室／易主失败（**P1-6 那条重试线索**）／`RoundtableEngine.ClanPolitics` 训示受领／`RoundtableSceneNotificationItem` 围桌角色 |
| **P2-19** 补丁 Prefix 无整体护栏 | **3 个 Prefix 全部包 try/catch**：`FoundedClanDiscontinueGuardPatch.Prefix` / `.FoundedClanDiscontinueJudgementPatch.Prefix` / `ClanChangedKingdomNullGuardPatch.Prefix`——异常一律 `return true`（**放行原版**＝最保守失败姿态），并 `LogError` 留痕。原形态是"异常逃逸进原版调用栈"（与 2026-09-26 崩溃同形） |
| 附 | 三处"最小 diff"取舍：`Prefix` 的 try 块内**刻意保持原缩进**（注释已写明） |

**产物（本追加）**：`CalradiaRoundtable.dll` **562176** B / SHA256 `E062819DE7B9B67BACCF9392AF036BEB67C31E7B39989E5426A7A3D823483927`（`.pdb` 143,...）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。DLL **比上版小 7.7 KB**，正是删掉 33 键 ×2 字典的可见证据。
**发布包**：已刷新并**由第 5 道门禁当场核对** —— 刷新后 `SAME E062819D…`、`extra=0 / missing=0 / foreignDll=0 / staleDll=0 / textHits=0` ⇒ **PASS**。
> ⚠️ 本批首次跑 `_audit_release.ps1` 时它**报出 `staleDll=1`**（包内仍是上一批的 `1471FC17`）——即报告 P2-13 那类问题**被门禁自动抓到**，刷新后转绿。这验证了新门禁的判据有效。

**未闭环（第五批）**：**P2-2**（不忠值两处直写入口：`DefenseRequestEngine.AdjustDisloyalty` 与 `GovernmentUI` 改革震荡 ⇒ 改走 `StateManager` 统一入口）、**P2-4**（决策裸比较未乘放大口径）、**P2-5**（`TriggerCouncil` 同日去重）、**P2-17**（设置文件原子写）、**P2-14/15**（UI 计时基准／宿主屏脱落）、**P2-3/7/8/18/22/23/24**；**P3** 其余。

---

## [Unreleased] - 2026-10-01（五）（**交叉审核整改 · 第五批**：P2-2 / P2-4 / P2-5 / P2-17）

**① P2-2 不忠值两处直写 ⇒ 收进唯一公开入口**
- **`GovernmentUI` 的改革震荡**：原**手工建记录 ＋ 直写 `DisloyaltyScore`**（与统一入口逐字重复）⇒ 改走 `StateManager.AddDisloyalty`；**从此有留痕**（`[离心] … 不忠 x → y（violation_reform）`）——改革是全王国**最重**的一次震荡，原先恰恰**没有记录**。
- **`DefenseRequestEngine.AdjustDisloyalty`**：原只改数值、**不写流水** ⇒ 两个方向分别改走 `AddDisloyalty`（驳回：`violation_defense_denied`）与 `ReduceDisloyalty`（驰援：`violation_merit_reinforce`），并把**据点名透传**进流水（两个调用点补传 `settlement`）。
- 新增 **2 键 × Zh/En**（`violation_defense_denied` / `violation_merit_reinforce`）⇒ `Localizer` **665 → 667**（`_audit_keys` 复核 `Zh=En=667` ✓）。

**② P2-4 决策线补放大口径**：`DraftGenerator` 的族性 ±1（勇武 +1／算计 −1）原用**裸画像**与中性线比较，而决策线**其余 10 处**一律 `.Spread(DecisionSpreadFactor)` ⇒ 补上（否则**微小偏离**即触发，"族性过敏化"、同档家族点数差异过频）。

**③ P2-5 `TriggerCouncil` 同日去重**：自动入口有**两条互不相干**的链（每日战况链 / 战争目标链），同日先后命中会**连开两届**，后一届把前届刚定的决议**悄悄顶掉** ⇒ 加同日去重 ＋ **三条刻意例外**：`Reload`（读档静默补齐，去重会让它永远补不上）、`Manual`（玩家主动召集——点了没反应就是"坏掉了"）、**`ObjectiveReached`**（停战复核：宁可多开一届，**绝不吞掉**，2026-09-30 刚因它没开会）。被跳过的自动原因**留痕**，且它已写好的状态（`PendingPeaceEnemyId`／`PreferredTargetIds`）**保持不动**。

**④ P2-17 设置持久化**：① `Save` 改**原子替换**（写 `.tmp` → `File.Replace`；目标不存在则 `Move`）——原先直写目标文件，**写一半被强杀即截断**，`ReadInto` 只读到前几项、其余静默回默认值（玩家体感＝"设置自己变回去了"）；② `Tick` **降频**（原**每帧**反射建字典比对 ⇒ 每 60 帧≈1 秒一次）。

**产物（本追加）**：`CalradiaRoundtable.dll` **562688** B / SHA256 `8303629EE60D4CD4AAA787C8A3A79A6EAD7F6FB29EB300F9BD6CD895BE84C2F5`（`.pdb` **144844** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys `Zh=En=667`；code `dead-key=0`；save **PASS**；release **PASS**（包内 `8303629E…` ＝ 仓库产物 —— 首跑仍照例先报 `staleDll=1`，刷新后转绿）。

**未闭环（第六批）**：**P2-14/15**（`PoliticalEcologyUI` 计时基准／宿主屏脱落检测）、**P2-3**（战功回落两份实现）、**P2-7**（探针加开关）、**P2-8**（协防零驰援仍给忠诚）、**P2-18**（`GameTextOverride` 永久闩锁）、**P2-22**（编队兜底告警）、**P2-23**（perk 缺失）、**P2-24**（诺德远程武器）；**P3** 其余（源码树更名前残渣 zip、`tools/*` 硬编码旧路径、跨战局静态残留、`Localizer` 类注释、`ClanFoundationEngine` 拆 partial、§十八 F 规范订正）。

---

## [Unreleased] - 2026-10-01（六）（**交叉审核整改 · 第六批**：P2-3 / P2-7 / P2-8 / P2-18 / P2-22）

| # | 修法 |
|---|---|
| **P2-3** 战功"查无战功回落影响力"有**两份实现** | 收进 `WarMeritTracker.RankByInfluence(kingdom, top=5)`（**新增公开方法**，带口径注释）；`FiefAuctionEngine` 的"非战斗易主"分支改调它 ⇒ 该口径**只剩一处**（§六 单一数据源；原先改一处即静默漂移） |
| **P2-7** 常驻诊断探针**每日全量扫世界、无开关** | `NullLeaderProbe.DailyScan` 加**开关**：与「详细日志」**同口径**（`VerboseLogging` 默认 false ⇒ **整段扫描直接不跑**，而不是"跑了不打印"）。本探针遍历 `MobileParty.All`、对每支空队长队伍调 `CountPrisonerHeroes`（→ 原版 `GetTroopRoster()` **返回新建列表**），中后期上千支队伍时是每日固定开销；其产出只进 `council_observe.log`（纯诊断） |
| **P2-8** 协防"**批准零驰援**"也照给忠诚 | 加 `sent > 0` 前置。`sent` 可为 0（请求方付不起／抽不到兵），原先**无条件** `-1.0f` ⇒ 玩家君主可反复"批准零驰援"（同城 7 天冷却一次）给封臣**刷忠诚**。口径：**真的派出了兵**才算"倚仗" |
| **P2-18** `GameTextOverride`**一次瞬时失败＝本局永久降级、且无日志** | 拆开两类失败：① **字段/类型不存在**（真·不支持）⇒ 仍永久闩锁，**但补 `LogError` 留痕**（原先一条都没有，"面板为何不跟随 MOD 语言"无从查）；② **本次写入失败**（如与游戏 `LoadLanguage()` 的 `Clear()` 撞车）⇒ **不闩锁、下帧自然重试** ＋ **节流留痕**（首次与每 600 次）——§七 明令的"每次校验哨兵、被清空就整体重写"从此**不会再被一次失败永久废掉** |
| **P2-22** 定制 NPC 的"编队取向"**静默退化** | `PickShellId` **走兜底壳即记 `LogError`**（含期望壳 id／实际 id／"兜底壳 `default_group=Cavalry` ⇒ 编队取向与技能装备脱钩"的提示）。原先告警只在"连兜底都取不到"时才打（文案还与实际路径不符），走兜底**完全无痕**；而 `default_group` **运行时不可改**（§十八 E 已实证） |

**产物（本追加）**：`CalradiaRoundtable.dll` **563200** B / SHA256 `3CFD0797722960934A8800140258125419FCAD679BAC334A81889D2C20F2898C`（`.pdb` **144912** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys `Zh=En=667`；code `dead-key=0`；save **PASS**；release **PASS**（发布包已刷新，`SAME 3CFD0797…`）。

**未闭环（第七批）**：**P2-14/15**（`PoliticalEcologyUI` 兜底复位计时基准／`M2LayerHost` 战役时间可能永久停在 `Stop`）、**P2-23**（定制 NPC 技能写了、**perk 一个都没给**）、**P2-24**（诺德装备集整套**没有远程武器**）、**P2-21**（每帧入口链顶层兜底）、**P2-20**（部署目录被当工作副本）；**P3** 其余。

---

## [Unreleased] - 2026-10-01（七）（**交叉审核整改 · 第七批**：P2-14 / P2-15 ＋ P2-20 · P2-21 复核）

**① P2-15 宿主屏被原版弹掉 ⇒ 战役时间可能永久停在 `Stop`（本批最要紧）**
- `M2LayerHost` 新增 **`StillAttached`**（`_layer != null && _hostScreen != null && _hostScreen.HasLayer(_layer)`）与 **`ConfirmDetached()`**
  （**连续两帧**确认才收口，避开"刚 `AddLayer`、枚举尚未反映"的瞬时假阳性）。
- `M2ChoiceScreen.ProcessPendingHandoff` / `M2CouncilSelectScreen.ProcessPendingHandoff` 每帧核对：
  `Host.IsOpen && Host.ConfirmDetached()` ⇒ **`LogError` 留痕 ＋ 按取消收口**（`M2ChoiceScreen` 与 ESC 分支同规：摘事件、回调 `OnCancel`、挂到下一帧交接；`M2CouncilSelectScreen` 的 ESC 语义本就是"关屏、什么都不发生"，故直接 `Close()`）。
- 修的是这条链：宿主屏若被换屏/原生接管而消失，`IsOpen` 仍为 true ⇒ 帧处理与 ESC 轮询**全部提前返回**，
  而 `Close()` 是**唯一**还原战役时间之处（`RestoreCampaignTime` 只被它调用）⇒ **世界可能再也不推进**。

**② P2-14 `PoliticalEcologyUI` 兜底复位的计时基准不随层级推进**
- `Request(...)` 与 `ShowPicker(...)`（二级/三级入口，`M2ChoiceScreen.Request` 之前）**都刷新 `_showingSinceMs`**。
- 原状：只在 `ProcessPending` 写一次 ⇒ 玩家在一级停留超过 `ShownGraceMs`(2s) 后，**每次**进二级都会误判
  "本次请求没成屏"、把本类状态机**静默复位**并打一条**误导性 `LogError`**（帧序上二级其实不会被丢弃——报告已按帧序纠正初判，真实后果就是这个）。

**③ P2-20 / P2-21 复核结论（本批不改代码）**
- **P2-20 已不成立**：实测部署模块目录只剩 **5 项**（`bin` / `GUI` / `ModuleData` / `README.txt` / `SubModule.xml`，共 23 文件，`src\` 下 **0** 个）
  ⇒ 报告点名的"整棵 `src\` ＋ `.csproj` ＋ probe/verify 脚本"**已在本轮前几批清理**。
  ⚠️ 但**门禁盲区仍在**：`_audit_deploy.ps1` 的"多余文件"检查**只扫 `GUI` / `ModuleData` / `bin` 三个子目录**，
  对**模块根**的杂项无感 ⇒ 列入下一批（把检查面扩到模块根）。
- **P2-21 已闭环**：`RoundtableSubModule.OnApplicationTick` 的**顶层兜底**已在 2026-10-01（一批）按 P0-2 后半补上
  （`try` 块＋注释「每帧入口是最后一道防线」）；报告建议的"写成 §十五 检查项"列入下一批随规范一起回灌。

**产物（本追加）**：`CalradiaRoundtable.dll` **563712** B / SHA256 `A01CB7B35C915026F05C9B3FEDA17E63739009071DE86A9196D914080A3099BF`（`.pdb` 144,996 B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys `Zh=En=667`；code `dead-key=0`；save **PASS**；release **PASS**（包内 `A01CB7B3…`）。

**未闭环（第八批）**：**P2-23**（定制 NPC 技能写了、**perk 一个都没给**：`ClearSkills/SetSkillValue` 不触发 `PerkHelper`，`ClearPerks()` 也未调）、**P2-24**（诺德装备集 10 套**全无远程武器**，`Select-String "Bow|Crossbow|Thrown"` 0 命中 ⇒「弓手统领」回落必拿近战套且静默；**待定**：游戏内诺德远程物品 id 需实证——`Native`/`SandBoxCore` 的 XML 里**搜不到** `nord_*` 远程 id，得先定位物品所在模块）、**P2-20 门禁扩面**、**P2-21 规范条**；**P3** 其余。

---

## [Unreleased] - 2026-10-01（八）（**交叉审核整改 · 第八批**：P2-23 补 perk ＋ §十五 规范条 ＋ P2-20 复核）

**① P2-23 定制 NPC「本事」只交一半 ⇒ 补 perk（本批主项）**
- **实证（反编译，本批新查）**：`Hero.ClearSkills()` / `SetSkillValue(SkillObject,int)` 都是 **public**，但只写 `Hero._heroSkills`；
  而 perk 逐条记在 `Hero._heroPerks` 上 ⇒ 原先**技能 Σ1920 的 NPC 一条 perk 都没有**，同技能值的原版领主却**满 perk**
  （perk 是 Bannerlord 主要的战力／内政来源）⇒ 观感与战力都明显弱于"同级真人"。
- **API 实证（Cecil）**：`PerkObject.All`（public，`DefaultPerks` 初始化）/ `.Skill` / `.RequiredSkillValue` / `.AlternativePerk` / `.IsTrash` 全 public ✓；
  `Hero.GetPerkValue` / `ClearPerks` 是 public ✓，而**写入侧** `Hero.SetPerkValueInternal(PerkObject,Bool)` 是 **internal**
  ⇒ 本 MOD 用**缓存 `MethodInfo` ＋ 反射**调用（与 §七 的"反射 ＋ 留痕"同体例）。
- **实现**：`ApplyComposedSkills` 里 `ClearSkills()` 之后**补 `ClearPerks()`**（清壳模板残留 perk，免得"弓 25 解锁"的 perk
  挂在弓被改成 5 的英雄身上）；技能写完后按**最终技能值**调新的 `GrantPerksForSkills(hero, finalSkills)`：
  遍历 `PerkObject.All`，**技能值 ≥ `RequiredSkillValue`** 即授予、**同层二选一**（`AlternativePerk`）只授先满足的一条、跳过 `IsTrash`；
  取不到反射 API 时**只清不补**并留痕（记入 §十八 已知偏差）；每次造人写一行授perk 计数（`[立族·成立] 已按最终技能补 perk：… 授 N 条`）。
- **踩坑留痕**：本轮两次 `replace_in_file` 模糊匹配把 `ClanFoundationEngine` 的**单行长 doc 切断**（后半段丢 `///`）＋
  **复制出一行 `return result;`** ⇒ 编译报 CS1056/CS1519/CS0162。已按"行内定位 + 整行脚本修"修回，**全量重建 0 警告 0 错误**。
  **教训**：锚点落在"很长的中文 doc 行"上时不要只写行的前半段——要么整行照抄，要么改用脚本按 `Trim()` 定位。

**② P2-21 规范回灌**：`代码规范.md` §十五 新增 **I 条「每帧入口的护栏与 tick 顶层兜底」**（2026-10-01 立）：
每帧入口必须自带 `try/catch` ＋ 必留痕；`OnApplicationTick` 顶层必须再包一道兜底；兜底块内保持原缩进；**交接回调同样要护栏**。

**③ P2-20 复核（本批不再改码）**：`_audit_deploy.ps1` 的 **`[3] EXTRA` 检查已在本轮早前批次扩为"遍历整棵部署目录"**
（脚本内注释即记着这条 §七 缺口），实测部署模块目录只剩 5 项、`[1][2][3]` 全 none ⇒ **本条闭环**。

**产物（本追加）**：`CalradiaRoundtable.dll` **565248** B / SHA256 `6ECAC072504C21D35EBB5B71A219AD58F2A424D170B2DEB7DAD202955B1BEFEA`（`.pdb` **145680** B）；`-c Release`、**0 警告 0 错误**（全量重建）；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys `Zh=En=667`；code `dead-key=0`；save **PASS**；release **PASS**（`SAME 6ECAC072…`）。行尾复核：本批 3 个源文件裸 LF 均为 0。

**未闭环（第九批）**：**P2-24**（诺德装备集无远程武器）——**已定位诺德物品在 `Modules\NavalDLC`**，
但 `ModuleData\items.xml` / `naval_weapons.xml` 按 `<Item id="nord_` 搜**零命中**（属性顺序或命名待再查）
⇒ 下一步：先在 `NavalDLC` 内搜已知 id `nord_sword_1_t2` 定位物品定义文件与格式，再取同类"弓/弩/箭"id
补 1–2 套带弓的诺德集（并按报告建议：Ranger 档退化时告警）；**P3** 其余（陈旧注释一批、`tools/*` 硬编码旧路径、跨战局静态残留、`ClanFoundationEngine` 拆 partial、§十八 F 订正）。

---

## [Unreleased] - 2026-10-01（九）（**交叉审核整改 · 第九批**：P2-24 诺德带弓套 ＋ 游侠档退化留痕）

**① 定位（前置实证，延续上一批的待办）**
- 诺德物品就在 **`Modules\NavalDLC`**；`nord_sword_1_t2` 的定义在 **`ModuleData\naval_weapons.xml:516`**。
  ⚠️ 该 `<Item …>` 元素**跨多行**（`id` 一行、`type` 另一行）⇒ 之前按单行 `<Item id="nord_`、`type="Bow"` 检索**全部零命中**，是这个待办卡住的真正原因。

**② 根因（两侧对齐后完全清楚）**
- NavalDLC 的 `npc_companion_equipment_template_nord` **战斗 10 套全是近战单剑**（本 MOD 当年是**逐条照抄**）⇒
  引擎 `PickBattleEquipmentFor` 的「**游侠档偏好带远程的套**」（判据 `HasRangedWeapon`）**整池无命中**；
- `AssignNpcEquipmentFromCompanionRoster` 的**同文化补池**（`r.EquipmentCulture == culture`）对诺德也**为空** ⇒
  `preferred.Count == 0` ⇒ 退回整套随机 ⇒ **静默**拿到近战套（"弓手统领拿刀"）。

**③ 修法（两条，均按报告建议）**
- **a. 给诺德补 2 套「带弓的战斗套」**（`ModuleData/clanfound_equipment_sets.xml`，**本文件唯一的主动偏离**，已在文件头注明缘由与不依赖 DLC 的理由）：
  弓/箭一律用**基础游戏**（SandBoxCore）物品 `Item.nordic_shortbow` ＋ `Item.piercing_arrows` / `Item.barbed_arrows`
  ⇒ **没装 DLC 也能拿到弓**；近战备份仍用原版同源的 `Item.nord_sword_1_t2`。⇒ 游侠档的偏好**从此有命中**（治本，不改引擎判据）。
- **b. 引擎加两条留痕**：㈠ 游侠档「**补池为空**」时记 `LogError`（把"弓手统领拿刀"的完整因果一次说清）；
  ㈡ `battlePick` **最终仍不含远程武器**时再记一条（取向脱钩**不许静默**）。

**产物（本追加）**：`CalradiaRoundtable.dll` **565760** B / SHA256 `94E0C4C81A7C3F85D99F7DED7DD4657FE9B9985F3798A6FD70F55CA6FB03A5C6`；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys `Zh=En=667`；code `dead-key=0`；save **PASS**；release **PASS**（`SAME 94E0C4C8…`，且本轮把 `clanfound_equipment_sets.xml` 一并同步进发布包）。
**已知偏差（报告要求，写进设计文档）**：perk 已按最终技能补齐（P2-23），**等级/属性仍按壳的 Σ540 反推** ⇒ 比"按 Σ1920 反推"**略低但有界**，属**保守**偏差（`docs/design/设计-立族NPC加点表.md` 末尾已追加）。

**未闭环（第十批）**：**P3 其余**（陈旧/错位注释一批、`tools/*` 硬编码旧路径、跨战局静态残留、`ClanFoundationEngine` 拆 partial、§十八 F 规范订正）。

---

## [Unreleased] - 2026-10-01（十）（**交叉审核整改 · 第十批**：P3 注释/规范订正 —— "陈旧注释是最廉价的 bug 源"）

**① §6.1 陈旧/错位注释（3 处）**
- **`StateManager`**：`ReduceDisloyalty` 的「因**立功**而下调不忠」整段 summary 原先被后插入的 `AddDisloyalty` **顶成了它的文档**
  （两个相邻 `/// <summary>` 归到同一个方法）⇒ 已**整块搬回** `ReduceDisloyalty` 之上（纯搬移，代码零改动）。
- **`Models\StrategicResolution.TargetSettlements`**：原有**两段相邻 summary**（前一段写"**单个**点名目标"，是旧字段时代残留）
  ⇒ 后人极易照前段误判写入路径；现只留列表语义一段，并把"点名据点不属于 TargetKingdom 时以据点所属国为准"的注意点并入。
- **`Models\StrategicResolution.TargetWasEnemy`**：注释写"⚠️ **刻意不持久化**、读档后默认 false"——**与实现相反**
  （`RoundtableSaveState` 的 `[SaveableProperty(21)]` 已随档）⇒ 订正为"已随档"，并写明持久化的意义
  （读档后仍能区分"战时决议"与"和平期备战"）。

**② §6.4 文档卫生（2 处）**
- **`代码规范.md` §七** 原写"当前 **57 / 57**；`Localizer` 各 **531** 键对等"——**过期数字**（照它核对会得出"丢了 8 / 164 个键"的**错误结论**）
  ⇒ 改为**"一律以 `_audit_keys.ps1` 实跑输出为准"**，并附 2026-10-01 实跑值（XML **49/49/49**、`Localizer` **667/667**）。
- **`Localizer.cs` 类注释** 仍写"MCM 面板文字由 MCM 跟随游戏语言、**无法由 MOD 控制**"——**已过期**
  （`Core/GameTextOverride` 批次 2e 起由旋钮接管，后来者据此可能**误删 `GameTextOverride`**）⇒ 订正为"MCM 条目与标题也已听旋钮"；
  仍成立的只有"**非 `crt_*` 的游戏原生文案**照旧跟随游戏语言"。

**③ §6.5 规范订正（1 处，报告明确要求"该订正的是规范、不是代码"）**
- `代码规范.md` §十八 F 原要求 `ChangeState(Active)` 放在**取名/已知悉/装备之前**——与实现**方向相反**。
  实现刻意放到**最后**（依据：该调用会广播 `OnHeroActivated` ⇒ "**一次广播就是一个成品**"，且仍满足"家族页打开前必已激活"）。
  ⇒ 已订正规范表述：**只要在"对玩家/其它系统可见"之前完成即可；本项目选择放在装配最后一步以单次广播收口**，
  并写明"照旧文改回去＝重新引入半成品广播"。

**产物（本追加）**：`CalradiaRoundtable.dll` **565760** B / SHA256 `BB6D1EF97C3915F9BE31723963F7742BAB98BB2BC23D4D51AC587243350B7078`（`.pdb` **145692** B）；`-c Release`、**0 警告 0 错误**（全量重建）；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys **XML 49/49/49**、`Localizer` **667/667**；code `dead-key=0`；save **PASS**；release **PASS**（`SAME BB6D1EF9…`）。

**未闭环（第十一批 · P3 剩余，逐条列清）**
1. **§6.3 `ids[0]` 未判空**（`GovernmentUI` / `FiefCouncilUI` / `FiefGrantUI`）——同仓 4 处已判、这 3 处漏判 ⇒ "点了没反应"且无提示；
2. **§6.3 自绘界面硬编码中文**（`M2CouncilSelectScreen` 的"国家精神/财力"、`PoliticalEcologyUI` 的"【…】/（凝聚…）"）⇒ 切英文后**中英混排**（需补 4 个 `Localizer` 键）；
3. **§6.3 `M2ChoiceScreen.CloseInternal` 不清 `_pendingOpen`/`_pendingHandoff`**（连按两次 ESC 可能多开一屏，置信度中）；
4. **§6.3 协防对玩家"每日重问、永不过期"**（"稍后再议"次日必再弹）；
5. **§6.2 单一数据源**：中性基准 `1f/3f` 仍被重写 4 处（`DraftGenerator`×3、`ResolutionCost`）、`GetHeroTraitProfile` 绕过唯一读口、`IsSettlementMatchingKind` 死分支把大远征映成 `IsTown`；
6. **§6.5 立族专项**：性格自愈判据会被**玩法改动**触发（每次读档重刷）→ 改幂等标记；`PickSuccessor` 无"必须成年"闸门；`ClanFoundationEngine` **拆 partial**（3,867 行）；
7. **§6.4 工程卫生**：`tools/*` 硬编码旧路径、源码树更名前残渣 zip、跨战局静态残留、**MCM 键改名（`UiLanguage`→`ModLanguage`）需补一次迁移**（老玩家语言被静默重置是**已发生**的事实）。

---

## [Unreleased] - 2026-10-01（十一）（**交叉审核整改 · 第十一批**：P3 尾巴第一批 —— 判空/单一数据源/挂起清理）

**① §6.3 ids[0] 补判空（3 处，报告点名"与同仓写法不对称"）**
- GovernmentUI（政体改革回调）、FiefCouncilUI（第 2 级选城）、FiefGrantUI（免费分封）⇒ 三处 OnConfirm 开头加 if (ids == null || ids.Count == 0) { … return; }。
- 后果说明：不判的话空选会 NRE，被各自的 catch 吞掉 ⇒ 表现为"**点了没反应**"且无提示（同仓 4 处入口早已判过）。

**② §6.2 单一数据源：中性基准 1f / 3f 归口（4 处）**
- DraftGenerator ×3（:283 / :519 / :544）＋ ResolutionCost（NeutralFit 常量）⇒ 一律改读 **DecisionModule.NeutralBase**（该常量自己的注释就写着"**全 MOD 唯一定义处**——各处不得再写 1f / 3f"）。
- ⚠️ 刻意**不动** Models\IndexWeights.cs 里的 1f / 3f：那是**三维归一化权重**自身的定义（Id/Ego/Super 各 1/3），语义自洽且不属决策线；强行改反而把两处语义绑死。

**③ §6.3 M2ChoiceScreen.CloseInternal 清挂起**
- 原只摘层、不动 _pendingOpen / _pendingReq / _pendingHandoff ⇒ 上一位"待交接的取消回调"会在后续某帧被消费，**连按两次 ESC 可能多开一屏**。
- 现三者在 CloseInternal() 里一并清掉；两个调用方（ESC 分支、挂层失败分支）都在其**之后**才设 _pendingHandoff ⇒ **顺序安全**（注释已写明）。

**产物（本追加）**：CalradiaRoundtable.dll **565760** B / SHA256 `BA703FA2465C6180FC8782E14EF11AB2BC1BADD5C99950E9017D0A023B3BF391`（.pdb **145760** B）；-c Release、**0 警告 0 错误**（全量重建）；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys Zh=En=667；code dead-key=0；save **PASS**；release **PASS**。

**未闭环（第十二批 · P3 余下）**：§6.3 自绘界面**硬编码中文**（中英混排）、§6.3 协防"**每日重问、永不过期**"、FiefCouncilUI:205 与 RoundtableUI:744 两处同类判空、§6.2 GetHeroTraitProfile 绕读口 ＋ IsSettlementMatchingKind 死分支、§6.5 性格自愈幂等 ＋ PickSuccessor 成年闸门 ＋ ClanFoundationEngine 拆 partial、§6.4 	ools/* 旧路径/残渣 zip/跨战局静态残留/**MCM 改名迁移**。

---

## [Unreleased] - 2026-10-01（十二）（**交叉审核整改 · 第十二批**：P3 尾巴第二批 —— 去硬编码中文/判空/成年闸门）

**① §6.3 自绘界面**去硬编码中文**（3 处，补 4 键）**
- `PoliticalEcologyUI`：立场标签行（外层拼"【…】"）与副行（拼" · 纪律（凝聚 x／从属 y）"）原先**在 C# 里写死中文**
  ⇒ 切英文后**中英混排**（`FactionStanceLabel`/`DisciplineName` 内部走 `Localizer`，外层却写死）。现改走 `Localizer.Get("politics_stance_title"/"politics_stance_hint", …)`。
- `M2CouncilSelectScreen`：会议头两行（国家精神 / 财力）⇒ 改走 `Localizer.Get("m2_head_spirit"/"m2_head_wealth", …)`。
- `Localizer` 补 **4 键 × Zh/En** ⇒ **667 → 671**（`_audit_keys` 复核 `Zh=En=671`；`_audit_code` 复核 `dead-key=0` ⇒ 新键**都被引用**）。

**② §6.3 `ids[0]` 再补两处判空**：`FiefCouncilUI:206`（御前会议处置）、`RoundtableUI:744`（大远征点名目标）
⇒ 空选 NRE 被 `catch` 吞掉 = "点了没反应"；两处按同仓写法补 `if (ids == null || ids.Count == 0) { … return; }`。

**③ §6.5 `PickSuccessor` 加**成年闸门**：原 `OrderByDescending(h => h.IsChild ? 0 : 1)` 只是**排序偏好**
⇒ 族内只有孩子时仍立**未成年族长**；而原版多处按"成年领主"取人（封地处置、`Clan.GetHeirApparents`）
⇒ 表现近似"残壳"。现改 `Where(… && !h.IsChild)`：**无成年人返回 null**；两个调用点**都已处理 null**（`:76` 判空跳过、`:147` 记 `stuck++` 并留痕）。

**产物（本追加）**：`CalradiaRoundtable.dll` **566784** B / SHA256 `21665E76C2868A36EAAB84B0E86E23B7C436A517C5D48E716F7CB30F6F9DFBAB`（`.pdb` **145796** B）；`-c Release`、**0 警告 0 错误**（全量重建）；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2][3] 全 none；keys `Zh=En=671`；code `dead-key=0`；save **PASS**；release **PASS**（`SAME 21665E76…`）。

**本批踩坑（留痕）**：脚本里"**函数返回 `List[string]`**"的写法被 PowerShell **枚举成定长数组** ⇒ `RemoveAt`/`Insert` 静默失败，
而我的 ✓ 日志照打、**编译也照样过**（因为代码根本没改）。⇒ 教训：**脚本化改码之后必须"按内容复检"**（本批复检才发现 5 处未落地并重做）。
另：本批提交命令首次写成双引号字符串、内含全角引号 ⇒ PowerShell 词法解析失败、**整段脚本未执行**（改用单引号 here-string ＋ 占位符替换后成功）。

**未闭环（第十三批 · P3 余下）**：§6.3 协防"**每日重问、永不过期**"、§6.2 `GetHeroTraitProfile` 绕唯一读口 ＋ `IsSettlementMatchingKind` 死分支、
§6.5 性格自愈幂等 ＋ `ClanFoundationEngine` 拆 partial、§6.4 `tools/*` 旧路径/残渣 zip/跨战局静态残留/**MCM 改名迁移**。

---
## [Unreleased] - 2026-10-01（十三）（P3 尾巴三：大远征死分支订正 ＋ 五特质唯一取数口归口）

- **§6.2 IsSettlementMatchingKind 死分支**：GreatExpedition 原写 
eturn settlement.IsTown，与 KindMatches 对该档的 	rue **相悖**
  （大远征矛头是**整国** ⇒ 据点层面任何据点都匹配）。当前调用点在该档提前返回 ⇒ 这是**不可达的潜在坑**，日后有人在新路径用它
  会把"整国目标"静默缩成"只认城市"。现订正为 
eturn true ＋ 说明注释。
- **§6.2 五特质唯一取数口**：GetHeroTraitProfile 原先**自己手写五连** GetTraitLevel，与自称"唯一取数口"的 RawTraitLevels 构成**两份实现**。
  现新增 RawTraitLevels(Hero,…)（真正实现），Clan 版与 GetHeroTraitProfile **都委派**它 ⇒ 只有一个读口（判据一字未改，只并实现）。
- **产物**：dll **566784** B / `D1FCE717D315A157F536BCFEFEE41EFB56FDD9856E2ACBA976FEE52E3B19C5E0`（pdb **145848** B）；-c Release、**0 警告 0 错误**；五道门禁全绿（deploy 23/全 none、keys Zh=En=671、code dead-key=0、save PASS、release PASS）。
- **踩坑（留痕）**：脚本化改码"删到第一个 }"的假设**错了两轮**（体内有嵌套 if {}；随后又误删新方法体的关键行与签名续行），三轮才收敛；
  中途**特意 git checkout -- <file> 回 HEAD 再重做**，未留半成品。⇒ 教训：脚本改 C# 应"按整段已知文本替换"或"按配对括号计数"，**每轮必须 -t:Rebuild 验证，报错先回干净点**。
- **未闭环（第十四批 · P3 余下）**：协防"每日重问、永不过期"、性格自愈**幂等**、ClanFoundationEngine **拆 partial**、
  	ools/* 旧路径／源码树更名前残渣 zip／跨战局静态残留／**MCM 改名迁移**。

---
## [Unreleased] - 2026-10-01（十四）（P3 工程卫生：设置旧键迁移 ＋ 残渣 zip 归档）

- **§6.4 MCM 键改名迁移（报告点名"已发生的事实"）**：设置项曾从 `UiLanguage`（int）改名为 `ModLanguage`（`Dropdown<string>`），
  而 `Save` 是**按属性名写盘** ⇒ 老玩家升级后**语言选择静默回默认**（§九 红线：改属性名＝重置玩家已保存的值）。
  现于 `SettingsPersistence.Load()` 加**单向迁移**：旧键在、新键不在时才迁移（**按 0=中文 / 1=英文 的假设**），
  并写一行 `LogError` 留痕（`[设置] 已迁移旧键 UiLanguage=… → ModLanguage=…`）⇒ 若假设不符，玩家再选一次即可，之后按新键持久化。
- **§6.4 旧名残渣 zip 归档**：`StrategicCouncil_v1.0.0.zip` / `v1.0.1.zip` / `dist\StrategicCouncil_v1.0.0_beta.zip`
  ⇒ 移入 `archive\legacy-zips\`（不删、留档，符合本项目"定版即归档"的惯例）。
- **§6.4 `tools/*` 旧路径复核：已干净**（全仓非 `docs/src` 的脚本/配置里**零**"战略评议会"命中；`obj/` 下的路径是构建产物且已被忽略）。
- **产物**：dll **566784** B / `C7B1967F89ECE019B455E4D11A2C4EFAFBBB0CEED20D3B9D74CFFDCA8EAA0F32`（pdb **145912** B）；`-c Release`、**0 警告 0 错误**；五道门禁全绿。
- **未闭环（第十五批）**：协防"每日重问、永不过期"、性格自愈**幂等**、`ClanFoundationEngine` **拆 partial**、跨战局静态残留。

---

## [收口] - 2026-10-01（十五）（**交叉审核整改 · 总收口**）

> 本节是**十四批整改的汇总与收口点**；逐批细节见上方（一）…（十四）。

- **闭环**：**P0 / P1 / P2 全部清零**（P0-1 共用自绘屏"只拒收无回滚"、P0-2 每帧入口顶层兜底、宿屏脱落致战役时间钉死、停战复核**从未触发**、
  死键清理 ＋ 两道门禁的死键判据修复、单一数据源归口（中性基准／五特质读口／战功回落）、异常一律走 `LogError`、
  3 个补丁 Prefix 全包护栏、定制 NPC 补 perk、诺德补 2 套带弓装备、设置项**旧键迁移**、残渣 zip 归档…）。
- **剩余（P3 · 4 项）**：协防"每日重问"、性格自愈**幂等**、`ClanFoundationEngine` **拆 partial**、跨战局静态残留
  —— 每项的**具体做法**已写进 `项目报告.md` 的「🎯 整改总收口」节（建议顺序 **1 → 2 → 4 → 3**）。
- **绿点**：`HEAD = c9089d9`；dll **566784** B / `C7B1967F89ECE019…`；仓库/部署/发布包**三处逐位一致**；**五道门禁全绿**。
- **本轮的元教训（已回灌 `代码规范.md` §二十二）**：脚本化改码必须"**按内容复检**"；改 C# 用**整段文本替换或配对括号计数**，
  每轮 `-t:Rebuild`；**编译报错先 `git checkout` 回干净点**；写命令用**单引号 here-string**（别让中文全角引号当字符串结束符）。

---
## [Unreleased] - 2026-10-01（十六）（**P3 尾巴四**：协防重问降频 ＋ 性格自愈幂等）

**① §6.3 协防"每日重问、永不过期"**
- **症状**：`DefenseRequest` 未裁决就留着（UI 的"稍后"只做 `OnResolved`，**不置 `Resolved`**），而引擎**每天**把它重新入队 ⇒
  玩家"稍后再议"后**次日必再弹**；创建侧的 7 天冷却**只约束新建**，对"同一份挂着不裁"毫无作用（报告原话）。
- **修法**：**重问与新建复用同一个节流常量** `DefenseCooldownDays`（7 天）——**请求当天问一次**，此后每 7 天问一次，
  其余日子**静默跳过**；威胁解除仍**即时作罢**。⇒ **一个节奏常量**，避免两套时钟漂移（§六 单一数据源）。
- ⚠️ 若你认为"7 天太长/太短"，改这一个常量即可（UI 文案"稍后"的语义随之 = "等下一轮再问"）。

**② §6.5 性格自愈幂等（本批要害）**
- **症状**：判据是"负值个数 ≠ 2"，而**特质值会被玩法改动**（事件／剧情／其它 MOD 给 ±1）⇒ 任何单点变化都让判据成立
  ⇒ **每次读档都重刷整套"三正两负"**，**覆盖玩家的世界演化**，且每次都写日志（看起来"一直在自愈"）。
- **修法（三步，登记制）**：
  ① 新增 `[SaveableProperty(12)] ClanFoundationRecord.TraitHealedNpcIds`（本类型 1~11 已用，序号按类型独立）；
  ② **造人时即登记**（`ClanFoundationEngine` 记录装配处，与 `InjectedNpcIds` 同一循环）；
  ③ 自愈第 ⓷ 步改为：**只在"从未登记"且"形态仍是旧硬编码（负值个数 == 0）"时补刷一次**，然后登记；
  此后**无论玩法怎么改都不再碰它**。⇒ 幂等、且**不再覆盖世界演化**；老档只按旧指纹补刷一次并登记。

**产物（本追加）**：`CalradiaRoundtable.dll` **569856** B / SHA256 `541CB56936C3923A5A8F6A4256F1EAF91D30E5AD56FF647163ED489C32D0DA80`（`.pdb` **146792** B）；`-c Release`、**0 警告 0 错误**（全量重建）；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2] 全 none（`[3]` 只列运行期日志）｜keys `Zh=En=671`｜code `dead-key=0`、**`dead-save=0`**（新增 12 号存档字段也过了存档门禁）｜save **PASS**｜release **PASS**（`SAME 541CB569…`）。

**未闭环（第十七批 · P3 仅剩 2 项）**：`ClanFoundationEngine` **拆 partial**（3,867 行，纯搬移、建议单独一批配全量回归）、**跨战局静态残留**（先出静态字段清单，在 `OnNewGameCreated` 统一复位）。

---
## [Unreleased] - 2026-10-01（十七）（**P3 尾巴五**：跨战局静态残留清理）

**症状与风险（报告 §6.4）**：本 MOD 大量用 `static` 保存"每局一份/每帧一次"的临时状态，而**同一进程内换局**
（新开局 / 读入另一份存档）**不会自动清零** ⇒ 残留以三种方式咬人：
① **握着上一局的 `Kingdom` / `Hero` 引用**（跨局已失效对象）；② **去重键/签名来自旧局** ⇒ 新局该报的被**静默吞掉**；
③ 界面静态状态（`_vm` / `_req` / `_pendingHandoff`）跨局存活 ⇒ 可能把**旧局回调**在**新局**里执行一次。

**修法**：新增 `Core/RoundtableSessionReset.cs`（`ForNewSession()`，**6 项逐项 try/catch ＋ 计数留痕**），
由 `RoundtableSubModule.OnGameStart` 的战役分支调用（**新开局与读档都会走**；与既有 `ClearStates` /
`FiefAuctionEngine.Reset` / `WarMeritTracker.Reset` / `StateManager.ResetCaches` 同一处，语义一致：**内存态随战局重建**）。

| # | 清理项 | 不清的后果 |
|---|---|---|
| 1 | `RoundtableEngine._pendingManualCouncil` / `_councilSeq` | 握着**上一局的 `Kingdom`**；"第 N 届"序号从旧局接着数 |
| 2 | `M2ChoiceScreen` 静态（`CloseInternal()` ＋ 帧号复位） | `_req`/`_vm`/`_pendingHandoff` 跨局存活 ⇒ **旧局回调在新局执行** |
| 3 | `M2CouncilSelectScreen` 静态（关屏 ＋ 12 个字段清空） | `_kingdom`/`_state`/`_playerClan`/`_cards`… 全是**上一局对象** |
| 4 | `PoliticalEcologyUI._pending` / `_showing` / `_showingSinceMs` | 新局首帧拿**旧局 `Kingdom`** 去挂层 |
| 5 | `NullLeaderProbe._lastSignature` / `_hadHoles` / `_armedLogged` | 新局第一次扫描被**旧局签名压住**（缺口一句都不报） |
| 6 | `FoundedClanObserver.SetLeaderProbe._oldLeader` | 暂存的是**已失效的 `Hero` 引用** |

⚠️ **刻意不动**（各有设计理由，已在代码与本节写明）：`_playerCouncilShownKey`（**仅新开局**清，读档不清——正是为了"反复读档不被反复弹窗"）、
既有的三个引擎内存态（调用点已各自清）、`GameTextOverride` 的本地化字典缓存（**全局**状态，清了反而要重装）。

**产物（本追加）**：`CalradiaRoundtable.dll` **570880** B / SHA256 `03396F7BDD9ABFB84B94E729993CF2C1547966D094ECF72DB2969ED7ABE6FA3F`（`.pdb` **147688** B）；`-c Release`、**0 警告 0 错误**（全量重建）；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2] 全 none（`[3]` 只列运行期日志）｜keys `Zh=En=671`｜code `dead-key=0`、`dead-save=0`｜save **PASS**｜release **PASS**（`SAME 03396F7B…`）。
**踩坑留痕**：首个编译错误是"`HarmonyPatches.FoundedClanObserverPatch` 不存在"——**文件名与类名不一致**（类实际叫 `FoundedClanObserver`）⇒ 引用按**类名**写，别照文件名猜。

**未闭环（第十八批 · P3 仅剩 1 项）**：`ClanFoundationEngine` **拆 partial**（3,867 行，纯搬移）。

---
## [Unreleased] - 2026-10-01（十八）（**P3 收官**：`ClanFoundationEngine` 拆 partial —— 自愈与认领组独立成文件）

- **依据**：报告 §6.5「违反 §五 千行类一律拆 partial」——该类实测 **3,908 行**（约千行上限的 **3.9 倍**），内含 7 块可独立命名的职责。
- **做法（纯搬移，照 `RoundtableEngine` 先例）**：把**尾部整段「自愈与认领组」**（**313 行**）搬进新文件
  `ClanFoundationEngine.SelfHeal.cs`（**345 行含包裹**）——**逻辑与注释一字未改、公共 API 与调用点零改动**；
  类声明**本就是 `partial`**（同目录另有 `.Rescue.cs`，早前拆出）⇒ **无需改声明**（脚本首跑因此"未找到类声明"而中止＝**没写盘**，正是想要的失败姿态）。
- **为什么先搬这一段**：① 它**在文件尾部**（整段连续，切点风险最低）；② 职责自成一类 —— 只做
  「**给历史坏档补名字/状态/性格**」＋「**认领我们自己造的英雄**」，与"立族装配""动议裁决"零耦合。
- **效果**：主文件 **3,908 → 3,595 行**（−313）；`ClanFoundationEngine` 现有三个文件：
  `.cs`（主，3595）／`.Rescue.cs`（302，早前）／`.SelfHeal.cs`（345，本次）。
- **验证（纯搬移的强判据）**：全量重建 **0 警告 0 错误**（编译通过＝成员确实都在同一个 partial 类里）；
  并逐项复检"**主文件已无 / 新文件已有**"（`HealBlankClanNames` ／ `HealInjectedNpcKnowledge` ／ `IsOurInjectedNpc` ✓✓✓）。

**产物（本追加）**：`CalradiaRoundtable.dll` **570880** B / SHA256 `1DE58BFCBF44A2611DBB9087A9AE3689C81BF99A4C809940A36C1EA26DA0E410`（`.pdb` **147776** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2] 全 none｜keys `Zh=En=671`｜code `dead-key=0`／`dead-save=0`｜save **PASS**｜release **PASS**。

**✅ P3 收官**：交叉审核报告的三档条目（P0／P1／P2／P3）**至此全部闭环**。若日后还要继续，只剩**可选**项：
把 `ClanFoundationEngine` 其余 6 块职责（AI 提议判据／动议受理裁决／`Found` 装配＋回滚／定制 NPC 全套／家族旗／初始关系）**也**拆出去。

---
## [Unreleased] - 2026-10-05（一〇九）（**边界写明：开局表 ≠ 全游戏政体（用户提点）**）

- **用户提点**（原话）："这个只是开局时候的政体，不是整个游戏的，可别搞错了。"
- **核对结论：代码本来就是这么实现的**（本次只把"边界"写到**表所在处**与文档，防日后误读）：
  · 全 MOD **唯一入口** `RoundtableEngine.GetGovernment(kingdom)`，解析顺序
    **① 改革值（`KingdomState.Government`，可空枚举、随存档持久化）→ ② 开局表 `GovernmentTypes.FixedTable` → ③ MCM 总开关关 ⇒ 中性**；
  · 唯一入口注释里本就有"**不得直接读 `FixedTable`**"的纪律；全文复核 `FixedTable` 读取点**只有** `Of(...)` 与入口自身 ⇒ **无绕过路径** ✓。
- **本次改动**（纯注释/文档，**行为零变化**）：
  · `GovernmentType.cs` 表头注释改名为"**开局初始政体**"＋写明"只管开局/未改革"与解析顺序＋指向回归测试；
    顺手订正注释里一处**过时示例**（帝国三家政体已按 10-04 定案对调）。
  · `蓝图.md` §4.6：`开局按文化固定` ⇒ **`开局按王国固定`**（原句本身是陈旧口径 —— 帝国三家同文化但政体不同，只能按王国）；
    归属表标题加"**开局**归属；改革后以存档为准"。
  · CHANGELOG（一〇八）补"边界"小节：**改过政体的存档不受归属改动影响**；**未改革的老档即时生效**。
- 验证：编译 **0/0**；测试 **159**（155 通过／4 跳过，含九国归属回归测试）；门禁 **7/7 PASS**；
  ✅ 已部署 **835,072 B** / SHA256 `A20FD67F4DC73582F35F34D2C3397905FB27E58D1BACB5A64C60D856B76A7602`（游戏目录与构建目录逐位一致）。

---

## [Unreleased] - 2026-10-05（一〇八）（**六国初始政体：按王国页＋统治者页逐国定案（用户裁决）**）

- **用户定案**（原话）：巴旦尼亚"卡拉多格菜点归菜点，好歹也还是**名义上的至高王**，他也还能指挥巴旦尼亚的封臣，**改成专制**"；
  库赛特"我认为目前是**寡头状态，其他部族容忍蒙楚格只是因为蒙楚格够强**"；斯特吉亚"专制没问题，朗瓦德对封臣的控制还是不错的"；
  瓦兰迪亚"走**寡头**没问题，德泰尔自己**一辈子都在控制寡头**"；阿塞莱"改成**联邦**好点，阿塞莱是个**非常松散的散装国家**，
  温吉德其实和国内家族的关系不算好"；诺德"维持"。**三个帝国维持 10-04 定案，不动。**

| 王国 | 原 | **现** | 依据 |
|---|---|---|---|
| **巴旦尼亚** | 联邦 | **专制** | 至高王名义统领、仍能指挥封臣（"部族联盟"那条读法作废） |
| **库赛特** | 联邦 | **寡头** | 部族容忍可汗只因他够强 ⇒ 强者说了算；望族分碾压 30 天 ⇒ 大族逼宫正对味 |
| **瓦兰迪亚** | 专制 | **寡头** | 德泰尔一辈子在控制寡头：弱王仲裁、男爵伯爵坐大、宗族互斗 |
| **阿塞莱** | 寡头 | **联邦** | 散装国家 ＋ 苏丹与国内家族关系差 ⇒ 各邦自治＋私盟织网 |
| 斯特吉亚 / 诺德 / 三帝国 | —— | **维持** | 朗瓦德控制封臣不错；雅尔不甘愿成为王国；帝国按"统治者出身" |

- **改后分布**：**专制 3**（南帝国／巴旦尼亚／斯特吉亚）·**寡头 3**（西帝国／库赛特／瓦兰迪亚）·**共和 1**（北帝国）·**联邦 2**（阿塞莱／诺德）。
- ⚠️ **边界（2026-10-05 用户提点后写明）**：本表是**开局/未改革**的政体，**不是"全游戏的政体"** ——
  君主在御前会议**改革**后，政体存 `KingdomState.Government`（随存档），**改革值优先**；
  全 MOD 唯一入口 `GetGovernment` 解析顺序 = **① 改革值 → ② 本表 → ③ MCM 关则中性**
  （`RoundtableEngine.Government.cs`）。⇒ **改过政体的存档不受本次改动影响**；未改革的老档**即时**按新开局表生效。
- **连带自动生效（无需另改代码）**：档案自带 `Type` ⇒ 招牌机制／增减表／**退位模式**随归属整体切换：
  巴旦尼亚＝**皇室吸纳**＋极压政变（mode 4）；库赛特／瓦兰迪亚＝**三族共治**＋大族逼宫（mode 1）；
  阿塞莱＝**私盟网络**（3 份／皇室 4／同类 2）＋邦联推举（mode 3，1/4 启动）＋**私盟门槛 −15**
  （`Pacts.cs` 按 `Type == Federation` 读）。⚠️ **战略文化表不动**（战争行为：矛头/规模/议和，与政体归属无关）。
- **全文复核**：`GovernmentType.*` 的枚举分流点**仅三处**（排序键／`Pacts.cs` 联邦门槛／档案赋值），**无写死的王国名**；
  九个王国逐一点过 ✓。
- **新增回归测试**（`tests/CalradiaRoundtable.Tests/GovernmentAssignmentTests.cs`，**11 条**）：把**九国键 → 四档归属**钉死
  （`[Theory]` 九条 ＋ "九键全覆盖" ＋ **反证**：未知键与**两次写错的旧键**（`southern_empire`／`empire_south` 等）
  **必须**落进 `Neutral` —— 这类"键写错 ⇒ 静默失效"已踩两次，以后改表写错，`dotnet test` 直接红。
  ⚠️ 只测"键→档案"这一层（纯字典查表，不需游戏运行）；真实 id 真值仍以实机日志为准。
- 验证：编译 **0/0**（0 警告）；测试 **148 → 159**（155 通过／4 跳过）；门禁 **7/7 PASS**；
  ✅ **已部署**（启动器退出后执行）：**835,072 B** / SHA256 `B48058671C585C572545D9BA65A35B0752AEE783057A6C125E38946C012E66C0`
  （游戏目录与构建目录**逐位一致**；此前 13:49 那次"部署被拒（启动器占用 DLL）"至此闭环）。
- 文档同步：`蓝图.md` §4.6 归属表（＋定案依据注）／实测清单 §二十二（新增六国归属行）／`政体现状盘点` §开局固定／项目报告。

---

## [Unreleased] - 2026-10-05（一〇七）（**订正：AI 选轨判据 —— "处境 → 性格"两级筛（旧"在战⇒军事"是死分支）**）

- **用户订正**（原话）："你这个判断逻辑不对，**结党营私都是和平时期干的活**，你要求战争时期再结军事私盟，那逻辑不合啊。"
- **旧判据错在哪（承认）**：`TryFormPacts` 开头就有 `if (StrategicCulture.IsKingdomAtWar(kingdom)) return;`（"交战期不结新盟"）
  ⇒ （一〇六）写的"本国在战 ⇒ 军事"是**不可达分支**：这一路永远选不出军事，"三轨"在 AI 主动路径上实际是两轨。
  **教训**：写判据前先读调用点的**前置条件**（不可达分支 ＝ 逻辑自相矛盾）—— 已沉淀 `代码规范.md` §二十五。
- **新判据（用户拍板：A、B 结合）**：原话"**先筛选是不是有这个需求，再根据性格去筛选容易和己方结所需盟约的家族**"。
  · **① 处境定需求**（先筛）：两家**望族分都低于全国均值** ⇒ **军事**（弱势求庇护）；否则**同派系**或两家**都在全国前三**
    ⇒ **政治**（议会求势）；其余 ⇒ **经济**（图实惠：角逐让位与繁荣）。
  · **② 性格定意愿**（后筛）：候选轨须**两家都谈得拢** —— 新增 `ConsentEngine.StanceOfPactKind(kind)`（三轨各自的事由画像，
    取数口径**全部沿用既有那一份**：军事＝勇武＋荣誉〔与协防同源〕／经济＝算计＋慷慨〔与泛指 Pact 同源〕／
    政治＝荣誉＋仁慈＋慷慨〔与赐婚同源〕）＋ `PactKindWilling(profile, kind)`（画像点积 ≥ 中性）。
    首选谈不拢**或该轨满员** ⇒ 按需求次序退下一轨；三轨都不成 ⇒ 本对不结。
  · **判据进留痕**：落表行与**求盟确认页**都带 `需求：…｜性格：两家都谈得拢（…）`（读数可验；玩家能看到对方的盘算）。
- **同批收缩口径**：接收方婉拒判据也按轨画像（`ConsentEngine.Ask(..., stanceOverride)`；
  玩家亲缔走 `StanceOfPactKind(PendingPactKind)`）⇒ "愿不愿意"全 MOD **一把尺**，不再一处按轨、一处按泛指。
- ⚠️ **登记（未做）**：用户选项里的"**旁边有强邻** ⇒ 求庇护"**暂未实现** —— 本仓没有现成、廉价的"邻接威胁"读数
  （需地理邻接＋外邦实力两张表组合）；先以"两家实力都低于全国均值"代表"弱势求庇护"这一动机。要加时说一声。
- 验证：编译 **0/0**（含 `--no-incremental` 全量复验；过程修掉一处 CS0219 未用变量）；测试 **148**；门禁 **7/7 PASS**；
  已部署 **835,072 B** / SHA256 `BA5344351518E4B71D5D2F1C0983012D76E198C87BCFDE5DF8B5B5D7DC1B3FA9`；
  标记验真：`StanceOfPactKind`／`PactKindWilling`／`NeedOrderWeak`／`NeedOrderPolitical`／`弱势求庇护`／`议会求势`／
  `图实惠`／`两家都谈得拢`／`三轨皆满员` 全 True；`强邻` False（**未实现，已登记**）。

---

## [Unreleased] - 2026-10-06（一〇九）（**重构批 1 · 底层字段闭合**：死代码清零 ＋ 双源消除 ＋ 清理点补齐）

- **用户指令**：「我想要重构一下底层字段……有哪些可以闭合统一的，我们来做一下这个工作」→
  「**按照收益最大的方法来做**……**之后的更新也不用考虑之前的存档问题**（mod 也就二十几个人在玩）……
  这次重构正好**更新到 1.3.0 的版本号**」。方案与批次见
  **`docs/design/变更案-2026-10-06-底层字段闭合与镜像自动化.md`**（三条前提 ＋ 四批计划 ＋ 刻意不做）。

### 一、死代码清零（**11 个字段 ＋ 1 个类 ＋ 2 个方法**，全部经 `search_content` 实证"零引用/只写不读"）

| 位置 | 删除项 | 实证 |
|---|---|---|
| `FiefContestant` | `YieldOffer` | 仅 1 处写入，零读取；界面用引擎的 `PlayerYieldOfferV2` 现算 |
| `FiefAuctionState` | `ProposalBuilt` | **连写入点都没有**（仅声明） |
| `FiefAuctionState` | `BidHistory` ＋ 类 `FiefBidEntry` | 只写不读；密封出价口径落地后真源＝`Contestants[].BidAmount` |
| `FiefLoanRecord` | `Remaining`（派生属性） | 全仓零读取（镜像 DTO 也刻意不带它） |
| `ClanFoundationRecord` | `LeaderHeroId`／`Tier`／`MotionId`／`AdultCountAtFounding`（号 3/8/9/10） | 只有写入点、**零读取**（"事后查回归"从未接线）⇒ 号段作废不重排（便于人眼确认删过） |
| `GovernmentProfile` | `MarriageTierPenaltyScale`／`FoundationVoteRequired`／`ReliefToNeighbors` | 三个"批二接线"字段自落字段起零读取 ⇒ 删（要接线时按新变更案重新加） |
| `GraceCooldown` | `IsReward`／`IsSeize` | 两个"载体归属"分类函数零调用 |

⚠️ **`CountAdults` 保留**（后订正）：它是"立族·成立"日志的当场读数（成年 ≥3 的验收口径），**字段删了、日志不能删**；
本轮先误删、由**编译器**当场抓回（`error CS0103`），已恢复并注明"只供日志"。

### 二、双源与重复判据收口

- **盟约有效性**：`today - StartDay < DurationDays` 这条表达式原在 **5 处各写一遍**
  （缓存装载／`HasPact`／`PactKindCountOf`／`ActivePacts`／`TryBreakPacts` 的到期跳过）⇒ 收口为
  **`RoundtableEngine.PactIsActive(pact, today)`**（唯一口径），5 处全部改调它。
- **动议时效双源**：`ClanFoundationEngine.Propose.cs` 私藏 `const MotionExpiryDays = 10` 与
  `GovernmentProfile.MotionExpiryDays`（档案，共和 14）构成**双源** ⇒ 现值只留档案一处
  （新增 `GovernmentProfile.DefaultMotionExpiryDays` 常量作唯一默认；回落改读它；日志不再打印第二份数字）。

### 三、静态清理点补齐（都是"存在但从不清理"）

| 集合 | 原状 | 处置 |
|---|---|---|
| `MatchmakingEngine.PlannedPairs` | `HashSet`**从不清理**（登记后不成婚/不被抢亲即永留）—— 本批清点里唯一"可能无界"的运行期集合 | 改 `key → 登记日` 字典 ＋ **180 天惰性裁剪** ＋ **换局清空**（新增 `ResetSessionStatics`） |
| `ArmyPactCostPatch.LoggedPairs` | 键含日期却从不删除 ⇒ 跨天累积 | 改走共享节流器 `PatchHelpers.LogOncePerDay`（日切清表 ⇒ 有界）；顺带补 **总开关快路径** |
| `FactionRelations._distCache` | 3 日缓存，**不在会话重置** | 新增 `ResetSessionStatics()` 并由 `RoundtableSessionReset` 调用 |
| `RoundtableEngine.PendingPactKind` | UI 待签类别，**不在任何重置** | 并入 `ResetSessionStatics`（防跨局带着上一局的类别进"选对象"页） |

`RoundtableSessionReset` 的清理项计数 9 → **11**（新增作媒登记、派系距离缓存两项）。

### 四、口径冲突登记 → **已裁决（删口径）**

- **方针到期复核**：注释写"骚扰 42 天／袭击 84／远征 168"，而实现**只有大远征 252**、其余档 **0（无期限）**
  （`RoundtableEngine.ResolutionTermDays`，该处 2026-09-28 已写明"42/84/168 **已按用户口径撤回**"）。
  ✅ **2026-10-06 用户拍板「删口径」**：原话「**就按照现在的大远征（252），其他无限期来**」⇒
  两处过时注释（`RoundtableReason.TargetExpired`、`RoundtableBehavior` 到期分支）已改为**与实现同源的口径**，
  冲突**关闭**；并把 `GreatExpeditionMaxDurationYears`（3 年＝252 天）**纳入 `audit-tables` 门禁**（值域 1~10），
  防"改一处漏一处"漂回 42/84/168。
  （旁注：用户原话把天数写作 "525"，实现与历史口径均为 **252 ＝ 84×3**，按"照现在的来"处理。）

- 验证：编译 **0/0**；测试 **160**；门禁 **7/7 PASS**；已部署 **838,656 B** / SHA256 `8C20035056F983784A5D96D58E83301927D8A2E2C8C5503F111451435FE3E4F8`；
  标记验真：`PactIsActive`／`DefaultMotionExpiryDays`／`PlannedPairTtlDays` 全 True。
  ⚠️ 仍未实机验证（前置退订中）；**批 1 剩余项**（私盟三轨元数据表／原因键常量类／会期四表示／玩家身份闸／`FiefAuctionState` 阶段化）
  登记为 **批 1b**，随后进 **批 2 镜像自动化**。

### 五、**订正（2026-10-06 · 本批"删口径"提交 `67583cd` 的自我纠错）**

- 提交信息里写了"DLL 逐位不变 ＝ 零行为改动"，**该断言被实测推翻**：同一份源码在不同构建事件里得到
  **三个不同 hash**（`8C200350…` → `9F6896B5…` → `5E719FA4…`）⇒ 本项目的 DLL **不是跨次可重现**的
  （连续两次同命令 `-t:Rebuild` 稳定，但**跨构建事件不稳**，embed PDB/MVID 所致）。
  ⇒ **"逐位比对"在本项目不能充当"零行为改动"的证据**（该结论已写入《代码规范》§二十八）。
- **真正的证据是源码 diff**：本批代码侧改动共 **25 行、100% 是注释行**
  （`RoundtableBehavior.cs` 8 行、`RoundtableReason.cs` 17 行，全部以 `//` 或 `///` 开头；另 3 行为门禁脚本新条目）
  ⇒ 零行为改动成立，但**依据是 diff，不是二进制**。
- 处置：重新部署使部署件与构建目录一致；并在《代码规范》立"反证纪律：二进制比对的使用边界"。

- **第二处订正（同日 · 针对 `4841615`「批 1b-3 恩典键空间收口」）**：该提交信息写"**残留 KindXxx=0**" —— **不成立**：
  旧名仍留在**解释性注释**里（那正是要写明沿革的地方）；更糟的是那次用**裸标识符**做 `replace_all`，
  **把注释自己也替换了**，`GraceUI` 顶部那段说明当场变成自我指涉的乱码（**代码无误、注释坏**，
  编译与门禁都不会报）。处置：改清注释；立《代码规范》§二十八第 5 条
  （**全局替换前先数命中、只换带上下文的长表达式、替换后回读注释区**）。
  ⇒ 两处订正合起来说明一件事：**"我声称的验证"必须是我真跑过的那个命令的输出** ——
  第一处（DLL 逐位）是拿旧证据当新结论，第二处是拿"意图"当"结果"。

### 六、批 1b 结果（**同日完成 4/5**）

| 项 | 提交 | 做法（要点） | 验证 |
|---|---|---|---|
| 玩家身份闸收口 | `b31ab11` | `WarObjectiveEngine.IsPlayerRulerOf` 原是**同一语义的第二套实现**（在"玩家本人是领袖而统治家族另有其人"的过渡态上与该判据**答案相反**）⇒ 统一委派 `RoundtableEngine.IsPlayerRuler`，本名留兼容别名 | 编译 0/0、测试 160、门禁 7/7 |
| 私盟三轨元数据表 | `17af6d7` | 三张候选顺序表 → 「**基准次序 ＋ 首选轨**」派生（`PreferFirst`，与原三表**逐项等价**）；名/效两处 switch 合一为 `PactKindTable`（**一轨一行**；未知 `kind` 仍落"政治"） | 同上；DLL 839,680 B |
| 恩典键空间收口 | `4841615`＋`f94ab51` | `GraceKinds` 补齐两个**组前缀**（明确"非合法 Kind 值"）；删掉 `GraceUI` 三个私有常量（一个是 `GraceKinds.Pardon` 的**重复定义**），12 处引用归位；登记 `dowry` 的**同名多义** | 同上 ＋ 残留**逐文件**核过 |
| 会期四表示收口 | `19a624e` | `CouncilYear/Term/Label` → 一个**运行期快照** `CouncilSession`（唯一赋值点一次写好）＋ 三个**派生只读属性** ⇒ **读取侧零改动**（引擎 ×4／界面 ×1）；顺带**订正旧口径**（`CouncilTerm` 并非"不参与任何判定"——它是**同日去重**的伴随判据） | 同上；DLL 840,192 B |

**第 5 项拆为批 1c**：`FiefAuctionState` 阶段化的波及面**实测 15 个文件**（UI ×7／Core ×5／Models ×2／`Save\RoundtableSaveDefiner`），
远大于变更案原估的"`PhaseOf` 与 8 处守卫"；且当前**游戏跑不起来**（四前置退订待更新）⇒ 改完**无法实机验证**。
按"批次过大 ＋ 无法验证不许上"的纪律**延后**，并把 `PrivyCouncilUI` 的界面选择 ID 常量登记并进批 1c
（本轮已先把**同名多义**登记在该文件里：`"pardon"`/`"seize"` 与 `GraceKinds.Pardon`/`SeizeGroup` 同值不同域，**刻意不共用常量**）。

### 七、新增门禁 `audit-mirror`（**批 2 的前置**，也是 P0-1/2/4 那一族的疫苗）

- **为什么必须有**：`BuildSnapshot()`／`ApplySnapshot()` 这对**人手写**的镜像方法，漏一行既不会编译报错、
  也不落在既有门禁的视野里（`[A]/[C]` 只看"类型与容器有没有注册"，不看"字段有没有真的往返"）。
  2026-10-06 审出的两处 P0（`ClanPactRecord.Kind`／`GraceRecord`·`AiActionRecord` 成员）正是它的产物，
  症状统一是"**读档后静默失效**"——游戏里只表现为"功能偶尔不管用"。
- **判什么**（`tools/audit/audit-mirror.ps1`，已接入 `audit-all`，现为**第 8 道门禁**）：
  [H-a] DTO **写了、读档侧通篇不提**（存了不还）｜[H-b] DTO **读了、Build 从不写**（无源之水）｜
  [H-c] 运行期字段 **Build 读了、Apply 从不写**（存了不还的另一半）｜[H-d] **仅供参考**（读档侧派生值，不判失败）｜
  [I] DTO 的每个 `[SaveableProperty]` 都必须被写入，或有**登记理由**的例外。
- **首轮读数**：`dtoProps=31  exceptions=1  failed=0  infoOnly=7`
  —— 例外＝`KingdomId`（由 `GetOrCreateState` 构造时设置，镜像无需写回：**如实登记理由，而不是加一行冗余赋值**）。
- **过程中两次自纠（均已写入《代码规范》）**：
  ① 切块用 `Substring(1)` 削行首缩进 ⇒ 仍留 7 个空格满足 `^\s{2,}keyword`，Apply 块被切成长度 1（**假读数**）；
  ② 前置断言写成 `(?<![\w.])` ⇒ **把自己要抓的 `snap.X =` 整类排除**，误报 46 处（改 `(?<![\w])` 后归零）。
- **同时新增 `audit-all` 的 BOM 预检**（见下节）：新建脚本没带 UTF-8 BOM ⇒ PS 5.1 按 GBK 解码、中文注释吃掉引号 ⇒
  **37 个语法错误**，而脚本"看起来"完全正常。现由预检直接拦下，规矩写入《代码规范》**§二十九**。
- 门禁总况：**9 过 0 败 1 警**（`release` 的 `staleDll=1` 是作者机本地的既有 WARN，非回归）。

### 八、用户实测四项（**2026-10-06~07**）＋ 君主裁决流程（**批 4a/4b**）

> 起因：用户跑完"过天／存档／读档"后报四项。**硬切核验通过**（日志实证：22:34 那次旧 key 档只恢复生态/账目/动议/立族、
> **不含"关键状态"** ⇒ 关键状态确实不读入；23:01 起新 key 档**有"已恢复 9 个王国的关键状态"** ⇒ 写入＋读回闭环）。

| 项 | 提交 | 根因 → 做法 |
|---|---|---|
| **① 训示派系加回议程** | `d4bd464` | 训示**本体一直在**（`ClanFaction.Directive` 已落盘＋`PlayerIssueDirective`/收回/建议裁决四方法齐备），**缺的只是入口**（12 个文案键全仓零引用）⇒ 议程菜单加项 ＋ `Route: case IdDirective` → `PoliticalEcologyUI.OpenDirectiveChain`（新对外门）。**不限政体**（引擎判据无政体条件）✓ 用户实机验证通过 |
| **② 待分封据点持久化** | `e7f6686` | 攻下城在 `ActiveAuctions` 排期分封圆桌，而它**刻意不落盘** ⇒ 读档后排期丢 ⇒ **圆桌永不再开 ⇒ 城事实上永久归王室**。⇒ 新 `PendingFiefSnapshot`（类 18 ＋容器）＋ DTO **追加** `[SaveableProperty(25)] PendingFiefs`；Build 导出未结算排期、Apply 重建（**校验"仍归王室"**，否则已分封的城会变回待分配） |
| **③ 骚扰档候选改城/堡** | `02f7047` | 候选原为村庄（一屏几十个、且与既有口径矛盾）⇒ 候选层改 `IsCastle \|\| IsTown`；**账本层**（`MergeWarObjective` 加 `level` 参数）把城/堡**展开为其属村** ⇒ 选择层/执行层分开，"预定村镇全被掠夺"判定**一字未改**；无属村则记账落回据点自身 |
| **逐行标签修复** | `bd62360` | 用户截图：目标列表**七行右列全写"城堡与城市"** —— 那是 `TargetKindOf(level)`＝**档位级**矛头文案被误用成逐行标签 ⇒ 新增 `KindLabelOf(Settlement)`（据点级：城→城市／堡→城堡／其余→村镇），逐行改用它；标题与说明仍用档位级（正确） |
| **④a 会前预案引擎** | `ec96e9b` | 现状：提案摘要已显示但**各家方向逐字相同**（共用 `FindWeakestEnemy`）⇒ 裁决无意义。新 `Core/CouncilPlanEngine`：**政体分流定席位**（专制=君主+头号重臣／寡头=Top2／共和=Top3／联邦=各派系 1 条）＋ **方向差异化**（地理＝封地重心最近的敌国；胆略＝用"自家主张档位"反推，在最近两敌国取强/弱）＋ **会前预算**（开会即 Reset，定完档位立刻能列）；跨战局 `ResetAll` 接入 `SessionReset`（**11→12 项**） |
| **④b 各家之议裁决屏** | `5065149` | 插入点＝`ContinueProposal` 进攻档原先"支付代价后**直接**去目标选择"（玩家看不到任何家族意向＝用户报的"逻辑不对"）⇒ 君主走新屏 `ShowPlanAdjudication`：各家一条（谁提的＋主张档位＋主张打哪国＋理由）＋"自行决定"项；**采纳 ⇒ 以该国为方向盖棺定论**（目标＝该国全部符合本档矛头的据点；骚扰档城/堡仍由账本层展开属村）；**封臣逐字保持原路径**（零回归）；两条安全阀（无提案／该国无匹配据点 ⇒ 退回目标选择屏，绝不落空目标） |

**未做／待办**：`游说拉票页`（用户截图 3 报"逻辑不对"，其自述＝**4b 缺失所致**）⇒ 待用户以 4b 复验后再定；
**批 1c**（`FiefAuctionState` 阶段化 ＋ 界面 ID 常量化）仍延后（15 文件＋无法实机验）。

**自称的瑕疵（如实登记）**：提交 `ec96e9b`、`bd62360` 的**标题首字符各多一个 `\`**（作者拼命令时的转义问题）；
按"不改已发布历史"留着 ⇒ **下一批起 `git commit -m` 改单引号包裹**（`5065149` 已按此写，标题干净）。

### 十、**全 MOD 文本语义归一 ＋ 页面内容与分类对齐**（2026-10-07）

> 起因：用户提出"重制一轮后语义会有问题"，且"页面内容不符目前讨论的分类"，要求统一调整 UI 文本 —— 做完即 1.3.0 收官。
> **分类口径**（权威表述在 `ClanMeetingEngine.cs:15`）：**御前会议管国是**（决议／封地／协防／政体／**训示**／催办／立族动议**审核**）；
> **家族会议管家事**（私盟／派系／立族动议**发起**）。

| 项 | 提交／结论 | 内容 |
|---|---|---|
| **① 训示两处文案分开** | `df78ed0` | 用户裁决：两处**都留**（政治生态＝**派系领袖号令本派**；议程＝**君主过问朝中派系**）⇒ 原先**两处共用同一个键**、玩家会误以为是重复功能 ⇒ 新增 `politics_act_directive_own`＝"训示（号令本派）"，政治生态那条改用它 |
| **② 立族动议跨两层** | **无需改** | 国是侧文案原话已写明"**族内已定要分家，这里定的是国事那一半**"—— 跨层关系已在文案里 |
| **③a 逼宫开关 ＋ 限领袖** | `dc13096` | 新增 `RoundtableSettings.FactionCoupEnabled`（**默认开**）；逼宫项**仅派系领袖可点**（非领袖置灰并写明原因）；关掉开关即隐藏该入口（唯一入口 ⇒ 等于关闭玩家侧逼宫；AI 侧不受影响） |
| **③b 退位入口撤下** | `61446c2` | 用户裁决：**退位交给游戏原生**；只撤**玩家可见入口**，`case "abd"` 与 `PickAbdicationHeir` **保留**（互相引用 ⇒ 非孤儿、`dead-private` 不红；接回只需恢复那一项） |
| **⑥ `dr_*` 合并进 `defense_*`** | `e1409e8` | 真·同域两前缀（协防域）⇒ 21 键、**3 文件 63 处**改写（含 docs），残留 0 |
| **④ `politics_*` 命名域拆分** | **暂无该拆的** | 逐键筛查：`politics_directive_*`（11）**两层共用**（国是议程 ＋ 家事政治生态都用同一批文案）⇒ **不可迁**；`politics_absorb_*`（6）实为"**派系控制 · 吸收家族**"＝**家事**（此前判断有误，已纠正）；其余零星键全是家事 ⇒ 按用户口径"**通用的部分留着**"，**不拆** |
| **⑤ 同概念多前缀归一** | **无需归** | 三组经核查**都不是同概念两前缀**：`pact_*`（机制原因）vs `politics_act_pact*`（界面动作项）＝**不同层次**；`faction_*` vs `politics_act_faction*` 同理；⚠️ **`politics_sta_*` 的 `sta` 是 `status`（现状屏）而**不是** `stance`（立场）**—— 此前把它当"stance 的两种写法"是**误判**，已纠正 |

⇒ **分类对齐六项全部结案** ✓（含两次**自我纠正**：`absorb_` 不是恩典而是派系吸纳；`sta` 不是 stance 而是 status ⇒ 先查定义再改，别按名字猜）。

### 十一、**各家之议 → AI 裁决**（中型工程）＋ 专制席位四条（2026-10-07）

> 用户三问三答：①"各个政体不同，这是玩家最容易感觉到差距的地方"（保持各政体不同）②"专制给四条建议，玩家是君主的时候
> 看到排名一二三四名的**派系及家族**的提案"③"**直接上你说的中型工程**"（让 AI 世界也跑提案机制）。

**前置取证（回答"不同政体下 AI 的决定是否有区别"）**：**有，且是系统性的** ——
政体档案 50+ 字段里 `WarAppetiteDelta`（战争胃口）/`PeaceScoreDelta`/`IdBonus`/`EgoBonus`/`SuperBonus`（五特质画像加成）
直接改 AI 决策打分；通过条件分政体（寡头 `OligarchyRule` 三席门、共和 `FactionVoteDecides`）；
成本与否决分政体（`PassThreshold`/`ProposalCostScale`/`PeaceVetoCostScale`）；**读政体的文件有 27 个**
（`DraftGenerator`/`WarObjectiveEngine`/`StrategicCulture`/`ResolutionCost`/`MobilizationPatches`…）⇒ 不是摆设。
唯一空白：**AI 不生成"提案"**（该机制原只在玩家侧）—— 本轮补上。

| 部件 | 改动 |
|---|---|
| **甲 `CouncilPlanEngine`** | ① **专制席位：２条 → 四条** —— 影响力前四的「**派系及家族**」（派系优先、每派一条取派内最高者；不足由**未入榜独立家族**按影响力补齐；**统治家族不进榜**＝君主是裁决者，不给自己提案）；② **联邦席位按派系份量（派内影响力之和）降序**；③ 新增常量 `AutocracySeats=4` ＋ 辅助 `FactionInfluence`；④ 新增 **`AiVerdict(kingdom, state, level)`**：**寡头＝三席之首之议／共和＝最大派系之议／联邦＝最强派系之议／专制＝`null`**（用户口径："专制如果是 AI 应该是君主视档位代价等自定，**复用老逻辑，不用动**"） |
| **乙 `DraftGenerator`** | `PickAiTargets` / `ApplyAiNamedTargets` / `GenerateResolutionWithProposal` 各加**可选参数** `preferred`（被采纳之议的目标国）⇒ 传入且该国有本档候选据点时**优先它**；未传/不命中 ⇒ **逐字**走原逻辑（族性：就近／算计者取最肥）＝**零回归** |
| **丙 `RoundtableEngine.Council`** | AI 分支接线：档位定下后先 `AiVerdict`，再把 `verdict?.Target` 传给决议生成；留痕 `[AI 裁决] 王国 采纳 某家之议 ⇒ 方向 …` |

**设计约束（写进注释防漂移）**：`AiVerdict` 取 `plans[0]` 依赖"**席位按份量降序**"这一口径 ⇒
联邦/专制的派系排序即为此设；专制 AI 返回 `null` ＝ 安全阀（旧自选目标逻辑逐字保留）。
编译 0/0；部署后待**用户实机验证**（AI 世界的行为变化只在战局里看得见）。

### 十二、界面调整（六张截图批 · 2026-10-07，`de47dc5`）

| # | 位置 | 改动 |
|---|---|---|
| ① | 议程菜单 | 训示派系**删"（君主过问）"**与右列"本国 N 个派系"（项名不带注解、不带读数） |
| ② | 训示·抽调系页 | 行标题改 **"{首领名}派系，该派系为 政治·军事·经济"**（`politics_row_faction` 值改三占位；取值 `AxisName(0/1/2, StancePol/Mil/Eco)` ＝ 与"定位调整"页**同一把尺**） |
| ③ | 家族会议 | 右列说明**下移**左下角详情框（`Hint` 置空、`Detail` ＝ hint ＋ detail）；原**家族成员表态**（`DescribeStances`）**删除**（用户："成员对条目的意见现在没用了"） |
| ④ | 盟约页 | **他族私盟行移入新建只读页「他族私盟」**（新方法 `ShowOtherPacts` ＋ 入口项 `pactall` ＋ `Route` case）；盟约页原 `if (_page == 0)` 铺行块**整体移除**；行格式复用 `politics_row_pact*` 三键 ＝ **一处改、两页同步** |
| ⑤ | 盟约页／派系页 | 删三处括号：`（亲自出手）`／`（撕毁）`／`（本家看板）`（中英两表同步） |
| ⑥ | 派系页 | `IdControl`/`IdOrder`/`IdStatus` 三项右列说明**下移**左下角详情框；**「私盟现状」项只留盟约页**（`_page != 0` 时过滤 `pactst`）—— 用户原话"不应该出现在盟约页面里"是**笔误**，实指派系页 |

**门禁拦下的一次（如实记录，这是它该有的样子）**：本批首次验证 **`code` 道 `dead-key=1`** ⇒ 定位为
`politics_row_mine`（"（你）"）—— 盟约页铺行块移除后**引用数归零**（已核实为 0）⇒ 按键纪律**删键**
（中英各一，原地留注释说明为何删）⇒ 复验 **9 道 0 败**后才提交。另顺手清掉删块后残留的未用局部变量 `readOnlyReason`。

**同日第二次反馈（`3f87905`）**：
- **盟约页两个看板项**（私盟现状 / 他族私盟）的**右列说明下移左下角详情框**（`Hint` 置空，`Detail` ＝ 原 Hint ＋ 原 Detail）。
- ⚠️ **返工一处（如实）**：派系页**仍**露出这两个看板项 —— 根因是上一批的过滤**写在 `pactst` 项 `Add` 之前**
  （过滤时该项还不存在 ⇒ **等于没生效**），且漏过滤新加的 `pactall`。修法：过滤**移到两项 `Add` 之后**并**一并过滤两者**。
  ⇒ 💡 **方法论（已记入记忆）**：**"过滤 / 遍历 / 统计某集合"的代码，必须确认它跑在该集合被填充之后** ——
  "东西都在、就是位置不对"是这类 bug 的典型面孔；**编译 0/0、门禁 9 道全过都查不出来，只有跑界面才现形**
  （所以界面改动一律请用户实机过一眼）。

**同日追加（用户二次反馈 · `da4b48e`）**：
- **君主不做游说**（用户口径："我都当君主了还游说什么游说"）⇒ 游说是**封臣**买票的工具，君主**一言九鼎、只做裁决** ⇒
  `OnPropose` 里君主**直进 `ShowCostConfirmation`**（与游说页的「不游说，直接提案」**同一去处**，不另开路径）；
  封臣路径**不动**（仍见游说）。⇒ 君主流程定为 **会议开启 → 定档 → 各家提议定方向／自定 → 盖棺定论**（中间无游说）。
- **各家之议改报"具体进攻哪里"**（用户口径："都不说明白怎么选"＋"这里怎么还能有建设的"）⇒
  ① 标题**去掉"主张X 档位"**（档位已定，屏上出现"主张建设"与"袭击已定"打架）；
  ② `ReasonOf` 改为列**目标国内符合本档矛头、且离该家封地最近的前 3 处据点**（带类型标注：
  "建议先取：X（城堡）、Y（城市）"），新增 `HomesOf` / `NearestHomeDistance` 两个私有辅助。

**同日二次重写（用户给的格式口径 · `fb9ccff`）**：
- **标题＝家族名 · 族长名**；**右列＝目标国 · 目标领地（≤ `MaxPoints`＝3 个，按国分组，多国用 `｜` 分隔）**；
  **详情＝为什么打这几处**（地理依据 ＋ 胆略两种措辞 ＋ **明写本档矛头**，让"类型随档位"在界面上自证）。
- **单国/多国由战局定**（用户口径）：建议点从**所有宣战国的、符合本档矛头的**据点里按"**国就近 → 组内就近**"取，
  **主国不足由次国补** ⇒ 复数宣战国时"多国目标"自然出现；只有一个宣战国时自然只出一国。
- **目标类型严格随档位**（袭击=城堡／远征=城市／骚扰=城·堡；`IsSettlementMatchingKind` 仍是**唯一尺子**）。
- **寡头席位 Top 2 → Top 3**（用户口径：**"二选一容易出现同分 BUG"**）；共和/联邦确认没问题；
  专制＝君主＋头号重臣，且**AI 国家的档位决策仍走老逻辑、不走本引擎**（用户："复用老逻辑，不用动"）。
- **采纳＝就用他提议的那几处**（原为"该国全部符合矛头的据点"），空则回退。

**同日翻车与修正（`88345d2`）—— "双入口改一漏一"**：
- **症状**：君主**仍见"游说拉票"页**（用户实测截图）。
- **根因**：本 MOD 有**两条**提案入口 —— 原生链 `OnPropose` 与 **M2 自绘屏交接点 `ProposeFromExternal`**
  （**玩家实际走的是后者**，其注释本就写着"与 `OnPropose` 同口径进入游说 → 代价确认 → 落定"）；
  上一批只改了 `OnPropose` ⇒ 玩家路径未变。**编译、测试、九道门禁全不报**（两条路都合法，只是其中之一没改）。
- **修法**：抽出 `BeginProposalDownstream(...)` **单一数据源**（君主 ⇒ 直进 `ShowCostConfirmation`；
  封臣 ⇒ `ShowLobby`），两条入口共用；并在注释里写明教训：
  **凡"玩家可见的流程分叉"，先找齐入口、再抽共用**，勿在单条路径上就地加判断。

**同日 · 自绘页面**全量去字体特效**（用户口径："阴影、勾边之类…看起来比较模糊费眼" · `84c3bd6`）**：
- **病根**：M2 三个自绘界面原先直接复用**原生文本 brush**，而原生样式普遍带
  `TextBlur`（柔化）＋`TextGlowRadius`（光晕）＋`TextOutlineAmount`（描边）＋`TextShadow`（阴影）；
  简体中文字体又被 `NativeLanguages.xml` 映射为**楷体 simkai**（笔画密）⇒ 叠加后**整屏发糊**。
- **做法**（`GUI/Brushes/M2Roundtable.xml`）：新建"**只归零四项特效、Font/字号/对齐照原生**"的档 ——
  `ParagraphCrisp`（FiraSans 20 居中 ← `Kingdom.DecisionParagraph.Text`，用量最大 52 处）、
  `TupleCrisp`（20 ← `Kingdom.Voter.Tuple`）、`ButtonTextCrisp`（24 ＋ 保留 `Disabled` 半透明 ← `Popup.Button.Text`）；
  次级标题**直接复用既有** `TitleCrisp`（与 `Kingdom.DecisionTitleMedium.Text` 规格完全一致：Galahad 28 居中）。
- **替换面**：三个 prefab 共 **104 处** `Brush` 引用（41＋55＋8）；**残留仅 `WideButton.Flat`**
  （纯底图 sprite、**无文字样式** ⇒ 不动）。
- **验证**：三份 XML `XmlDocument` 解析全过；GUI 已部署到游戏模块且**与源 hash 一致**；
  ⚠️ **此类改动需重启游戏**（brush/prefab 在 UI 初始化时加载，不是读档）。
- 口径：**只归零特效、不改字号/对齐**；日后要微调某处字号 ⇒ 改 `M2Roundtable.xml` **一处**即可。

- ⚠️⚠️ **同批翻车与修正：卡片羊皮纸底被一起换掉**（**血泪，判据必记**）
  - **症状**：`M2CouncilSelect` 六张卡片（建设/防御/骚扰/袭击/远征/大远征）的**羊皮纸卷轴底全没了**（用户实测截图）。
  - **根因**：同批把 `Kingdom.Voter.Tuple` 当成"两列文本 brush"一并换掉 —— 它**其实是卡片底图**：
    `<Layers>` 里是 `SPKingdom\Decision\option` / `option_selected` 两个 **sprite**，**通篇没有文字属性、
    本身也不需要"去特效"**。而且 prefab 里原本就写着注释：`<!-- 羊皮纸卡片＝Brush(Kingdom.Voter.Tuple) 自绘卷轴底 -->`
    —— **注释就在眼前，我却按名字猜了**。
  - **修法**：卡片 6 处引用**改回 `Kingdom.Voter.Tuple`**；误建的 `M2.Roundtable.TupleCrisp.Text` **删除**（零引用，避免"死 brush"误导）。
  - **判据（写入 brush 文件头部）**：**带 `<Layers>`／`<BrushLayer>` 的 brush 一律别当文字档动**；
    替换前**必须看定义**，不能按名字猜（`Tuple` 这名字骗了我：它管的是"选项/卡片"，不是"两列数值"）。
  - 其余三处替换经定义核对**确为纯文字**：`Kingdom.DecisionParagraph.Text`（FiraSans 20，带阴影）、
    `Kingdom.DecisionTitleMedium.Text`（Galahad 28）、`Popup.Button.Text`（Galahad 24，本就无特效）✓

### 九、**议会政治格局**（用户口径 · 派系游说 · 王室位置 · 共和裁决位 · 强推）

> 设计定稿见 `docs/design/变更案-2026-10-07-议会政治格局（派系游说与王室位置）.md`（`5e4b65f`）。
> 起因：用户提出"御前会议阶段**私盟不参与、派系参与**"，参政者分**两类**（有派系／无派系），
> 且**四政体下王室的位置与政治光谱不同** ⇒ 据此决定"王室能否被游说"。

| 批 | 提交 | 内容（要点） |
|---|---|---|
| 第 1 步 | `dc02ac6` | **政治格局显形**：游说名单**派系组 ＋ 独立家族组同屏**（同一列表、一次多选、一次付费）；**派系组由共和专属升为四政体通用**（只摘启用条件，判定逻辑一字未动）；家族组**排除有派系者**；确认时 `f:` 前缀**展开为整派成员** |
| 第 2a | `07bb2b3` | **王室位置表**：把王室**纳入可游说名单** —— **专制除外**（定调者）；寡头／共和／联邦均可；联邦的"须经其派系"是**自然结果**（属某派 ⇒ 已被派系组覆盖） |
| 第 2b | `179c56a` | **王室费用更高**：`LobbyGoldCost(总数, 王室数)` ＋ `RoyalLobbyCostScale = 1.5f`；计费**线性可拆** ⇒ 与旧口径**逐字等价**（无王室时零回归）；界面王室行标注 `×1.5` |
| 第 3.1 | `3e95cc5`＋`1a2909e` | **共和·无派系皇室的平票裁决位**：无派系皇室**不投普通票**（从散户票里剔除），**平票时由它拍板**（押满／被游说 ⇒ 判过；否则判不过，留痕写清）；皇室**有**派系时不适用；无平票／无该情形时**零回归** |
| 第 3.2 | `e714984` | **散户站队**（"加入自己中意的派系提案"）：押满的散户先找**支持本案的派中影响力之和最大者**站队 ⇒ 影响力按 `AlignBonusScale = 1.25f` **合流加成**计入并留痕（"并入 X 派·×1.25"）；站不上 ⇒ 走原独立票口径。⚠️ **先讲清数学**：票裁按"影响力之和"计 ⇒ 并入与单干**本就等价**，故**必须给抱团一点红利**，否则该口径没有手感；**加成值待用户拍板**（一处即改） |
| 第 3.3 | `f65c861` | **强推（硬过）**：`ForcePassInfluenceScale = 2f`（用户口径"至少翻倍"）；付费确认屏新增"**强推（跳过裁定）**"项（**仅封臣** —— 君主本就一言九鼎，给他摆等于多收一倍钱）；**可负担性按加倍后判定**；**不走"钱替代"支路**（那条会把加倍数值换算丢掉 ⇒ 退回原价）；代价**算一次沿参数链带下去** ⇒ 落定处**不再乘**（否则 4×）；跳过裁定用运行期标志 `_forcePassArmed`，`FinalizeResolution` **读即清**（中途退出不残留白送） |

**过程中自纠三条（均已入代码注释）**：① 游说名单改造时**多写一个右花括号**致方法提前闭合（编译 `CS1519` 当场抓到）；
② 一次替换的 `old_str` **顺序记反**（匹配失败 ⇒ 重读实际内容再改）；③ **`int` 声明插进对象初始化器内部**（`CS1525`，初始化器里不能声明局部变量）。
**判据一条（写入记忆）**：验证脚本的"通过判断"必须**锚定整行** `^RESULT: passed=…failed=0…` —— 用"-match 任意含 PASS 的片段"曾导致**编译不过的提交被推上去**（`3e95cc5`，已由 `1a2909e` 追加修复，**不改已发布历史**）。

### 八、批 2 推进（**镜像自动化：蓝图 → 助手 → 接线 → 豁免**，2026-10-06 同日）

| 步 | 提交 | 做了什么 | 关键读数 / 安全点 |
|---|---|---|---|
| 蓝图 | `e2b153c` | [`镜像字段清单.md`](镜像字段清单.md)：31 个 DTO 字段的**两侧来去**逐条摆出（证据＝源码原样片段） | **A 直拷 14**（可自动）／**B1 真扁平 8**（`StrategicResolution`）／**B2 已嵌套 8**（贷款：改名 ＋ 记录字段）／**C 例外 1**（`KingdomId`） |
| 容器结论 | `c37892c` | 回答"**为什么不顺手注册容器**" | **该注册的都已注册**（本 MOD 型号一律"嵌套 ＋ 注册容器"）；剩下的**注册不了**（成员指向游戏对象 ⇒ 撞定义 ＋ 牵出整张战局对象图）⇒ 扁平是**被迫**；并订正上一版把贷款误归"展平" |
| 类型级门禁 | `142f249` | `audit-mirror` 新增 **[J]**：按"同名 ＋ 同型 ＋ 类型白名单"算自动覆盖面 | **15 个**（＝蓝图 A 14 ＋ `KingdomId`）；**无同名异型**；白名单取自实证（基元／`string`／`List<基元\|string>`／`List<本 MOD 已注册模型>`），state 侧只认 `{ get; set; }` |
| 反射助手 | `af4e4d1` | `Core/Save/SnapshotMirror.cs` ＋ **5 个单测**（**只加不接线**） | 测试 **160 → 165**；三条边界进类注释（只认同名同型／列表永不为 null／不新增注册不碰编号）；单字段取写失败只跳过该字段 |
| 接线（并行搬运） | `f0d8d53` | `BuildSnapshot` 插 `CopyToDto`／`ApplySnapshot` 插 `CopyToState`，**手写行暂留**（值相同 ⇒ **零行为变化**） | 自检"两个接线点命中＝**2**"；**关键安全点**：`AbdicationDay`／`AbdicationSucceeded` 因**零值二义**登记进 `NoMirror`，**不参与自动** |
| 豁免接线 | `081a85c` | [J] 的 `autoActive` 接进四个文本检查；门禁**直接读助手的 `NoMirror` 名单**（单一来源，不各维护一份） | [J] **13** 个／NoMirror **2** 个／豁免 **12** 个（`KingdomId` 原已在例外）⇒ `exceptions 1→13`；`[H-a][H-b][H-c][I]` 仍全 `(none)` |
| 摘手写 · 第一批 | `4f31e67` | `BuildSnapshot` 初始化器里 **7 行**摘除（`KingdomId`／`WarFatigue`／`DiplomaticEnmity`／`FiscalOverdraft`／`PublicWeariness`／`CouncilDay`／`ObedienceRecords`） | 自检：这 7 个模式命中**全 0**；`Loans` **保留**（运行期叫 `ActiveLoans` ＝ 改名映射） |
| 摘手写 · 第二批 | `e68088e` | `BuildSnapshot` 后段 **6 行**（账本／和平三槽／游说／`DominanceDays`）＋ `ApplySnapshot` **11 行**摘除 | 自检：自动字段的手写行**只剩 4 处** ＝ `AbdicationDay`／`AbdicationSucceeded` 的**双向守卫**（**必须保留**）；口径注释强化为"**账本/停战复核/表态窗口必须在 `if (!snap.HasResolution) continue;` 之前恢复**"（助手在循环体开头调用 ⇒ 位置更靠前，约束保持成立） |

> **批 2 核心至此完成**：13 个"同名同型"字段由 `SnapshotMirror` 自动往返（**双向**），2 个"零值二义"字段保留手写守卫，
> 门禁按**类型级**判据盯着（改 Build 忘 Apply 会当场红）。摘手写分两批、且**都在接线之后**做 —— 所以**每一步的中间状态都是正确的**。

**批 2 剩余（下一步清单，防断档）**：

1. ✅ **摘手写行** —— **已完成**（`4f31e67` 第一批 7 行、`e68088e` 第二批 17 行）；**保留**的只有
   `AbdicationDay`／`AbdicationSucceeded` 的**四行双向守卫**（`SnapshotMirror.NoMirror` 在案，门禁**不豁免**它们）；
1b. ⚠️ **DTO 编号重排（`[SaveableProperty(n)]`）同样识别为"兼容性破坏"动作 ⇒ 与下面第 2 项一起移到批 4**：
    **编号就是存档契约本身** —— `RoundtableSaveDefiner` 的原话是"编号**只追加、绝不复用**：复用会让旧档里的数字
    指向另一个类型（静默错读）"。重排编号 ＝ 让**所有老档**的字段对位错乱（**静默错读，比报错更难查**）。
    ⇒ 必须与"公开宣布不兼容老档"**同批**，而且**同批只做一次**：编号重排 ＋ 删 legacy 注册 ＋ `<Version>` 落 `v1.3.0.0`
    ＋ README／项目介绍／工坊正文口径同步（一次说清，不让玩家撞两次）；
2. **删死注册**（⚠️ **已识别为"兼容性破坏"动作 ⇒ 改期到批 4**）：`Dictionary<string, KingdomState>`（`RoundtableSaveDefiner.cs:67`）
   ＋ legacy 类定义 `KingdomState`（:32）／`StrategicResolution`（:33）—— 依据见本卷 §七。
   **为什么不能现在删**：这两类"legacy"是给 **P4 之前的老档**留的读档入口（`RoundtableSaveDefiner` 头部原话：
   "仅保留以备旧档消费式读取"）；一旦从定义表里摘掉，而玩家读的是**含这些类型的旧档**，保存系统就会遇到
   "定义表里没有的类型" ⇒ 正是 v1.1.2（读档死循环）／2026-09-28（创建存档失败）那一族的失败形状。
   ⇒ **删它必须与"公开宣布不兼容老档"同批**（批 4 的 README／项目介绍／工坊正文同步），否则等于在用户毫无预告时弄坏旧档；
3. 摘完复跑：`audit-mirror`（应仍 PASS —— 此时靠 [J] 豁免兜着）＋ 测试 **165** ＋ 全门禁 **9 道**；
4. ~~之后才进批 2 的**编号重排**与 `audit-save [C]` allowlist 清空~~ ⇒ **已改期**：编号重排与"删 legacy 注册"同属
   **兼容性破坏**动作，一并移入**批 4**（见本节第 1b／2 项）；`audit-save [C]` 的 allowlist 清空随"删 legacy 注册"一起做。

### 九、批 3 结果（**"兼容安全组"3/3 完成**，2026-10-06 同日）

| 项 | 提交 | 做法 | 关键安全点 |
|---|---|---|---|
| **政体去 `-1` 哨兵** | `d57d7e9` | 新增 `[SaveableProperty(10)] HasGovernment`（追加型）＋ 读侧判据 `HasGovernment \|\| Government >= 0` | **顺手修掉一个静默降级真隐患**：原校验写死 `<= 3` ⇒ **新增一种政体**就会被新旧档一律读成"无政体"（**不报错、查不出原因**）；改用 `Enum.IsDefined`。写出侧仍写 `-1`（老版本读新档的退路） |
| **逼宫结果三态** | `99ea483` | 新增 `[SaveableProperty(25)] AbdicationOutcome`（0 从未／1 失败／2 成功），写出侧**三样都写** | **双读迁移**：老档没有新字段 ⇒ 退回旧判据，否则**老档逼宫记录静默丢失**（冷却被当"从未"⇒ **可立即再逼宫**）；脏档（结果非零但拿不到日期）按"**今天**"起算 |
| **决议档位校验** | `bd1841a` | `Enum.IsDefined` 校验 ＋ 非法值落 **`Build`**（六级最保守档） | 原先**裸强转** ⇒ 未定义枚举值会让后续 `level == X` **一律为假**（"哪个档都不是"，症状诡异、极难查）；并**留痕**（`RoundtableDiagnostics.Log`）—— **静默修复比不修更危险** |

**批 3 剩余（全部并入批 4）**：`PlayerPeaceLobby`（`string` → 枚举：**字段类型变更**）、`WithdrawReason`（成品文本 → 键＋参数：**显示格式变更**，需双读）、
`PactKinds`／`ClanMotionStatus` 的类型包装（落盘本就是 `int`，**低值**，随编号批次一起做）。
⇒ 批 3 的**"兼容安全组"已收尾**；剩下的都碰存档契约，与批 4 的"**一次说清**"合并执行。

**门禁读数变化（证明新字段真被镜像、不是白加）**：`roundtable dtoProps 31 → 32`、`social dtoProps 9 → 10`，两对均 `failed=0`；
9 道门禁 **0 败**、测试 **165**。

## [1.3.0] 存档契约硬切（2026-10-06）

> **定位**：本版是**代码质量重构版**（批 1–4），**不动玩法数值**。唯一"能感觉到"的变化是**存档侧**，见下。

### 一、存档侧：**本版起与旧档不兼容**（用户 2026-10-06 拍板"硬切"）

与既有对外口径**一致**（`SubModule.xml` 注释所述四处口径：**各版本存档互不兼容，请预留纯净存档**；`<Version>` 字段本身**保持冻结不动**，变化记录在本节）。

| 变了什么 | 后果 |
|---|---|
| **主快照换存 key**：`calradia_roundtable_states_v1` → **`_v2`**（`RoundtableBehavior.SaveKey`） | 旧档里那一支数据**不再读入**：**国民度／当前决议／开会计时／停战复核／逼宫状态／战争目标账本／军功贷款／不忠记录**会**重置**（新 key 从头记） |
| **`RoundtableSaveState` 编号按域重排**（24 字段：标识 1／国民度 2-5／决议 6-13／会期 14／停战复核 15-18／逼宫 19-21／账本 22-24），并**删掉 `AbdicationSucceeded`**（结果由 `AbdicationOutcome` 三态直说） | ⚠️ **编号即字段身份**：重排后若仍读旧 key 就是**静默错读** —— 这正是**必须换 key** 的原因（铁律：**编号重排必须与换 key 同批**） |
| **删 legacy 注册**：`KingdomState`（号 1）／`StrategicResolution`（号 2）的类定义 ＋ `Dictionary<string,KingdomState>` 容器 | 这是"给 P4 之前老档留的消费式读取入口"，硬切后**纯负债**（留着＝给"`KingdomState` 被卷进对象图⇒读档死循环"留入口）。🚫 **编号 1／2 作废，绝不复用** |
| **只换这一个 key**：`SpiritKey`／`SocialKey`／`ClanMotionKey`／`ClanFoundKey` **布局未动 ⇒ 保持原 key** | ✅ **玩家的私盟／派系／人情账本／立族记录／立族动议／国家精神照旧保留** —— 硬切 ≠ 无谓多丢 |

### 二、本版一并落地的重构（明细见各批次节：本卷 §六/§八/§九）

- **批 1／1b**：字段闭合（删死字段／判据收口／清理点补齐）＋ 身份闸、私盟三轨元数据表、恩典键空间、会期快照收口；
- **批 2**：**镜像自动化**（`SnapshotMirror` 同名同型双向往返 ＋ 第 8 道门禁 `audit-mirror` 两对镜像全部对称；**13 个字段**由助手搬运，写档/读档两侧不再"记得改两处"）；
- **批 3**：存档编码统一（政体去 `-1` 哨兵 ＋ **顺手修掉"新增一种政体会被静默读成无政体"的隐患**；逼宫三态；决议档位 `Enum.IsDefined` 校验 ＋ 留痕）；
- **批 1c**：界面选择 ID 常量化；**`FiefAuctionState` 阶段化判定为"已达成、刻意不做"**（v1.4.0 已把阶段做成**派生值**，类注释原话"顺带消灭了'阶段没推进'这类卡死 bug"；改成存字段会把卡死请回来）。

### 三、实机验证（2026-10-06 22:2x，1.5.4 ＋ 四前置订回后）

MCM 加载 `MCMv5.dll`（5.12.3）**零报错**、引擎补丁失败 **0 处**；读档实证 **私盟三类都在**（军事 4／经济 5／政治 6）、`[会话] 跨战局残留清理 11/11`、`[档位生效] 9 行且兜底降级 0 次`、`[政体·逼宫]` 判定链路跑通；存读档往返成功（`saveauto3.sav`）。
**未触发待验**：`[人情账]` 每日清理（需过一天）、逼宫冷却（本局未真发生逼宫）。

---

## [Unreleased] - 2026-10-06（一〇八）（**全量审核所出问题"一次全修"：性能 A/B ＋ 语义 6 条 ＋ 登记 4 条**）

- **用户指令**：「反正都要改了……这次找出来的问题**都列个任务一次全修了**吧」⇒ 本批把（一〇七）审核报告里的
  P1（性能）与 P2（语义）与登记项**一并落地**；**未做项在文末列出并附理由**（刻意未做，不是漏做）。

### 一、性能 A（日志与补丁：用户手感的直接来源）

- **日志改缓冲写**（`RoundtableDiagnostics`）：原先**每行一次 `File.AppendAllText`**＝每行开/关一次文件
  （实机 `council_debug.log` 已 12.7 MB／72,618 行）⇒ 改**常开 `StreamWriter` ＋ 批量 flush**
  （攒 16 行或超 2 秒落盘；`LogError` 与新增的 `Flush()` **立即落盘**；写失败丢句柄下次重开，绝不影响游戏）。
- **循环内逐条日志 → 收口成每日一行**：私盟"污点门槛／名节之士拒签"两处原在 **n² 对循环里逐对打印** ⇒
  改计数并并入 `[私盟] … 本日小结`（同日同类的 2026-10-03 治噪做法）。
- **补丁层统一开关快路径**（`PatchHelpers.GetResolution`）：`ModEnabled == false` ⇒ 直接返回 null，
  于是**所有注数值的补丁**（AI 接战/回避、外交三法、队伍规模、募兵/补员/刷新）**整体退回原版数值**；
  不再出现旧行为里"开关关了、每日行为停了、**补丁却仍按旧决议改写 AI 与经济**"的割裂。
  （加固类补丁不过此处 ⇒ 仍常开：它们修的是原生 NRE，关掉只会把崩溃放回来。）
- **`new TextObject` → 单例**：`PatchHelpers.ExplanationSource`（ExplainNumber 的来源标签，只读可复用）。
- **议和否决日志节流**：`LogOncePerDay`（每国每日一行；表在日切时清空 ⇒ 结构上有界）——原先一次议和评估就一行。

### 二、性能 B（每日缓存与去重，判据全部登记）

- **望族榜每日缓存**（`ClanRankEngine`）：新增 `PowerScoreCached`／`TopClans`／`RankOf` 的**日切缓存**
  （`TryFormPacts` 的 n² 对里每对要 2 次 `RankOf`；政治生态页一次打开要 ≥3 次全排序）。
  ⚠️ 取舍：**一天内的成员/封地变动不重算**（望族榜本就是日榜，与 `NoteReshuffle` 每日留痕同频）；
  无战役环境（单测）自动退化为不缓存。
- **私盟计数每日缓存**（`HasPact`／`HasPactOfKind`／`PactCountOf`／`PactKindCountOf`）：一次遍历建
  `Total／ByKind／Pairs／PairKinds` 四张表，**失效判据 ＝ 日切 或 `state.Pacts.Count` 变**（本项目所有落账/撕约都走 add/remove）。
  已知边界（登记）：将来若有"**不改条数的原地改写**"，需在改写处调 `InvalidatePactCaches()`。
- **换局清缓存**：`RoundtableEngine.ResetSessionStatics` ⇒ `InvalidatePactCaches()`；`ClanRankEngine.ResetSessionStatics` 一并清日缓存。

### 三、语义修复 6 条（对应审核 §五 对账表）

| 案文 | 本批处置 |
|---|---|
| 案二 §七「**桌下私盟让位**记账」 | **补上**：私盟让位也走 `NoteYield`（与同派系/关系型让位同一入口，不另造第二套） |
| 案一 §六 撮合门槛 **≥ −10** | **改正**：`BrokerMinRelation` **−30 → −10**（注释与实现同源）；并**纳入 `audit-tables` 门禁**（值域 + 单一数据源） |
| 案一 §九「**君主视角**：我给谁施过恩」 | **补上**：政治生态页君主身份时多两行"君恩（我施）／结怨（我夺）"（与"我受"同源同一窗口） |
| 案二 §六「关系 <0 **持续** ≥30 天」 | **近似改真实现**：`ClanPactRecord.NegativeSinceDay`（**新字段 6**）逐日维护（唯一维护点 `TryBreakPacts`）；老档读出 0 ⇒ **当日起算**（不会"读档即撕盟友"） |
| 案一 §四.5 红线 8「对玩家家族的褫夺走**既有播报**」 | **补上**：目标为玩家家族时额外一次**游戏内强提示**（既有机制，不新造通道）——"不豁免玩家"与"玩家看得见"同时成立 |
| 案一 §四.4「**战后赏功臣**」 | **补上**：停战 ≤30 天内且本次"战后赏功"未用过（`AiActionLedger.RewardMerit`，**随档防刷穿**）⇒ 优先赏**军功榜首**；否则沿用旧口径（影响力最高）。窗口 30 天／间隔 720 天由实现拍板（案文未给，已登记） |

### 四、登记项 4 条

- **动议 Id 撞号**（`ClanMotionRegistry._seq` 不随档）：改"**生成即去重**"（撞了就继续自增）⇒ 唯一性由唯一出口保证，**不动号段**。
- **`AiActionLedger.Prune` 零调用**：接在**读档**（`ApplySocialSnapshot` 之后）清一次空行（幂等）。
- **`MaxRecordsPerClan` → `MaxRecordsPerLedger`**：原名说的是"单一家族上限"、实现是**整张表上限**（名实不符）⇒ 改名同步到调用点与测试，`audit-tables` 门禁名单同批更新。
- **`audit-save.ps1` 的 [C]**：原把"注册但零标注"的类一律印成 `legacy/unused（保留即可）` 的 **INFO**
  （P0-2 的两个类就藏在那行绿字里）⇒ 改 **允许清单**（`KingdomState`／`StrategicResolution`）＋ **清单外即 FAIL**。
  另修 `audit-tables.ps1` 一处**门禁自身缺陷**：常量值域正则 `[\d.]+` **不支持负值** ⇒ 任何负常量都会被误报"无定义"，已加 `-?`。

### 五、刻意未做（**登记，附理由** —— 不是漏做）

1. **派系距离缓存扩展到"判定"**（案二 §十 原写缓存 3 日）：现为"**显示走缓存、敌对判定走实时**"（代码注释在案）。
   改成判定也吃缓存会让"敌对"最多**滞后 3 天**，直接影响协防直拒与角逐让位 ⇒ **待用户裁决**再动。
2. **AI 做媒"敌对派弥合"偏好**（案一 §六）：需要"偏好强度"口径（现有机制无此旋钮）⇒ 待拍板；实现位置已定（`TryAutoMatchmake` 候选排序）。
3. **三处既有噪音/重复**：`DefenseRequestEngine` 的全据点×全图部队扫描、读档自愈的逐英雄日志、交战矩阵每日两遍 ——
   审核已量化：**绝对量小**（K≈10 ⇒ 90 次比较/日；N≈15 ⇒ 105 对/日），**收益低于改动风险**，登记为后续候选。

- 验证：编译 **0/0**；测试 **160**（156 通过／4 跳过）；门禁 **7/7 PASS**；
  已部署 **840,704 B** / SHA256 `45A3C13E05965072E2D4787CCF43B1C4B68B682154A23A2060FE45C5062ADC7C`（与构建目录逐位一致）；
  标记验真：`每日清理`／`NegativeSinceDay`／`RewardMerit`／`战后赏功`／`ExplanationSource` 全 True。
  ⚠️ **未实机验证**（前置退订中，构建走本地引用缓存，见（一〇七）§七）。

---

## [Unreleased] - 2026-10-06（一〇七）（**全量代码审核（149 提交范围）—— 四条 P0 存档级缺陷 ＋ 门禁补强**）

- **用户起意**：「我们已经有**至少三个版本没审核过代码**了」＋「之前我就感觉**读取存档和进入游戏有明显额外耗时**」。
  范围＝**上次代码审查（`代码审查报告-2026-10-01.md`）之后的全部提交**：`git log --since='2026-10-01 22:00'` ＝
  **149 提交／169 文件／+29890 −10025**（两案完整版 → 政体大修四批 → 三类私盟 → 读日志五处 → 六国政体定案）。
  报告见 **`docs/reviews/全量代码审核-2026-10-06.md`**。

### 一、P0：四条"存档级"缺陷（本批修，全部带定点反证测试）

| # | 缺陷 | 根因 | 实证 |
|---|---|---|---|
| **P0-1** | **三类私盟读档全变"军事"** | `ClanPactRecord.Kind` 是裸字段、**无 `[SaveableProperty]`**（引入提交 `14e6da2`） | `Models\FiefAuction.cs:141`；注释还把"永久失效"写成"老档例外" |
| **P0-2** | **恩典频控／AI 动作频控读档即复位** | `GraceRecord`／`AiActionRecord` **全体成员零标注**（`d24328c`／`30ed88b`），`git log -S` 零命中 ⇒ 引入即漏 | 读档 `[自检]` 每国都回"恩典流水 1 条／AI 动作频控 13~28 条"——**条数回、字段空**（保存系统只序列化条数） |
| **P0-3** | **人情/背盟/君恩三本账只增不减** | `FavorLedger.PruneExpired` 三个重载**零调用点**（注释却写"读取侧惰性清理"） | 唯一命中＝定义处 `FavorLedger.cs:165/182/189`；实机档已有 **369 条**账目 |
| **P0-4** | **逼宫冷却／连续碾压天数可读档刷穿** | `KingdomState.AbdicationDay/AbdicationSucceeded/DominanceDays` 未进任何 DTO | `Models\KingdomState.cs:70/73/80`（批三 `b71b699` 引入） |

- 修法：P0-1 补 `[SaveableProperty(5)]`（转属性）；P0-2 补 1~4／1~3；P0-3 **改每日 tick 收口**
  （`StateManager.DailyUpdate` ＋ `[人情账] … 每日清理：清掉窗口外/超限记录 N 条` 留痕；并订正 `FavorLedger` 注释里的原设计＝读侧清理**弃用**，理由记档）；
  P0-4 `RoundtableSaveState` 追加 **22/23/24** ＋ 成对读写。
- **零值二义处理**：`AbdicationDay` 哨兵 −9999、老档读回 0 ⇒ 读档侧**只在非 0 时覆盖**（照《AI 开发指北》§1.6-3）。
- 老档行为：三条均"读回默认 ⇒ 与旧行为逐字一致"，**不追溯清算**。

### 二、P0-5：门禁补强（本次的账：三条 P0 全从旧门禁眼皮下过）

- **旧门禁为什么看不见**：`audit-save.ps1` 的 [A] 以"**带标注的类型**"为起点 ⇒ **整类漏标**不在扫描集；
  [C] 还把这类注册类型当 `legacy/unused（保留即可）` 的 **INFO** 打印（P0-2 的两个类就藏在那行绿字里）。
- 新增 **[F]**（被"已使用容器"引用的元素类型必须自身有 ≥1 标注）＋ **[G]**（有标注的存档类，公开实例成员必须带标注）；
  **坑中坑**：[G] 首版被**文档注释里出现的 `[SaveableProperty(15)]`** 骗到 ⇒ 误报 44 处（`KingdomState`/`StrategicResolution`）
  ⇒ 修法＝跳过注释行 ＋ "本类须真有标注"护栏。
- **C# 侧同源护栏**：新增 `tests\...\SaveAnnotationTests.cs` 5 条（成员全标注／每类至少一条／三类定点反证），
  让 `dotnet test` 也能拦住复发 —— **同一个坑（2026-09-13 与本次）踩了第二次**，故这次把它变成**可执行门禁**而不是又一条文字约定。

### 三、性能：**只确诊、未改一行**（报告 §四）

- **取证**：慢**不在**读档恢复本身（369 条账目 ＋ 64 动议 ＋ 34 立族记录在**同一秒内**恢复完），
  而在**常驻开销**：本 MOD 日志 **12.7 MB／72,618 行**、`File.AppendAllText` **每行一次开/关文件**；
  24 个 `[HarmonyPatch]` 类里 **17 个无条件执行**（只 3 处有 MCM 开关）；
  `TryFormPacts` 每和平国 **N(N−1)/2 对**、每对 3 次全表扫、过门槛者再 2 次**全排序** ＋ 最多 6 次全表扫；
  交战矩阵**每日算两遍**；多处循环内 `Clan.All.FirstOrDefault`；`DefenseRequestEngine` 一次遍历"全据点 × 全图部队"。
- **建议批次顺序**：性能 B（日志形态）→ 性能 A（补丁开关快路径）→ 缓存与去重（望族排名按日缓存、交战矩阵每日一次、id→对象字典）。
- 另登记：`ModEnabled=false` **只停每日行为、不停补丁**（`PatchHelpers` 无开关判定）⇒ 开关语义待裁决。

### 四、审核附带的环境事实（与代码无关）

- 审核中途用户**主动清空工坊全部订阅**（等四前置适配 1.5.4）⇒ `csproj` 的前置目录校验失败 ⇒ **无法编译**。
  处置：用 `tests\...\bin` 里**同版本**前置程序集建本地引用缓存 `D:\crbuildrefs\261550` ＋
  `Directory.Build.props`（**`.gitignore` 已忽略、不入库**）；前置订回后删除即回到默认路径。
- ⚠️ 因此本批**未做实机验证**（游戏加载不了本 MOD）：P0 修复的行为层证据要等前置订回后**读一次档**
  （判据见 `docs/reviews/两案完整版实测清单-2026-10-03.md` §二十五）。

- 验证：编译 **0/0**；测试 **160**（156 通过／4 跳过，新增 5 条）；门禁 **7/7 PASS**（含新 [F]/[G]）；
  已部署 **836,096 B** / SHA256 `455F06D7A73923F4E9284F8919796703331AAC7AD746D06E04B4FBAB86E3740C`；
  标记验真：`每日清理`／`DominanceDays`／`AbdicationDay`／`人情账` 全 True。

---

## [Unreleased] - 2026-10-05（一〇六）（**三类私盟补全：AI 也认类别 ＋ 本家私盟现状页 ＋ 同类排他补齐**）

- **用户两条**：① "**AI 主动结盟怎么没说明白结的是什么私盟？**" ② "少了个**本家族的私盟看板**，现在是在私盟页面里面列表，表达很差，和派系一样**整合一下搞个现状页面**"。

### 一、AI 三类私盟（此前只对玩家成立）

- **根因**：AI 主动缔结**从不写 `Kind`** ⇒ 一律吃 `ClanPactRecord.Kind` 默认值 ＝ **军事**
  ⇒ "军事／经济／政治三轨"对 AI 形同不存在（求盟页自然也说不清结的是哪一类）。
- 修：新增 `RoundtableEngine.PickPactKind(kingdom, state, a, b)`（**AI 选轨**）——
  本国在战 ⇒ **军事**；否则**同属一个派系**或**双方都在全国前三** ⇒ **政治**；其余 ⇒ **经济**。
  ⚠️ **这条规则已于同日订正**（"在战 ⇒ 军事"是**死分支**）—— 见（一〇七）：改为**处境定需求 → 性格定意愿**两级筛。
- **同类余量纳入选轨**（同日追加）：首选轨**任一方已满**（基准 1 份/轨、联邦 2 份/轨）⇒ 依序退到有余量的轨；
  **三轨皆满 ⇒ 返回 -1、本对不结**（新增每日一次留痕"**三轨皆满 N 组**"）。
- `FormPactRow`（AI-AI 即时 与 "玩家应允"回调**共用落点**）**必写 Kind** ＋ **落表前终态复核**
  （等答复期间额度可能被别家签走）＋ 留痕写明"**哪一轨 ＋ 该轨给什么**"。

### 二、求盟确认页写清"结的是哪一类"

- `ConsentAsk.AskPact` 增参 `kind`：标题行写明 **类别 ＋ 期限（90 天）＋ 该轨给什么**
  （走单一数据源 `PactKindEffectLine`，**数值读政体档案** ⇒ 联邦的增强自动出现在文案里）。
- 玩家侧**选轨页与选人页**同批接上同一数据源：原先三行**静态小字**（如"军团影响力 ×0.5"）
  在**联邦**（档案 `PactArmyCostFactor = 0`）是**错的**，且从不写期限 ⇒ 改为按档案现算。

### 三、本家私盟现状页（新）

- 政治生态页新增入口「**私盟现状（本家看板）**」→ `ShowPactStatus`：
  对方 / 哪一轨 / 剩几天 / 该轨给什么（逐条）＋ **容量读数**（N/上限、同类上限、三轨各几份）＋ 撕毁代价说明。
  与「③ 派系现状」同构，一屏看完"**我家有什么、为什么签不了新的**"。
- **同批**：私盟页原有的**全国盟约列表**行标题补"**哪一轨**"、详注补"**该轨给什么**"（用户原话"在私盟页面里面列表，表达很差"）
  —— 类别与效果**同一数据源**（联邦增强自动出现）。

### 四、**按类型排他补齐到另两条路径**（**基线登记**）

- **登记**：2026-10-04 定的"按类型排他"（基准 1 份/轨、联邦 2 份/轨）此前**只有 `CanSignPact` 一条路**
  （AI 私人行为）真正在核 ⇒ **AI 主动结盟**与**玩家亲缔**两条路**都没核** ⇒ 非联邦下也可能签出**两份军事盟**。本批补齐：
  · 新增 `PactKindHasRoom(state, clan, kind)`（**三处创建点共用**，单一数据源）；
  · **AI 主动**：选轨避开满员轨（见上）；
  · **玩家侧**：`PlayerPactBlockReason` 加同类两项（界面置灰 ＋ `PlayerForgePact` 执行前拦截，**同一方法两道闸**）；
  · **落表**：`FormPactRow` 终态复核。
- ⚠️ **行为变化**：非联邦存档里若**已存在**"两份同类"（旧口径漏网产物），**不追溯清算**，只是此后**不可再签**该类
  （沿"只拦新结、不清算旧账"口径）。

- 验证：编译 **0/0**；测试 **148**（144 通过／4 跳过）；门禁 **7/7 PASS**；已部署 **833,536 B** / SHA256 `5BCCACE3BCC81C0B738B04A8B1D4072BF1CE86F178BDCF40791F88DE671C1F7F`
  （**含（一〇五）的 P1~P5** —— 该批当时因游戏在跑未能部署，本轮一并落盘）；标记验真：
  `PickPactKind`／`PactKindHasRoom`／`PactKindEffectLine`／`ShowPactStatus`／`私盟现状`／`三轨皆满`／`同类已达上限` 全 True。
  ＊两类私盟批次先以 `59F45BB6…` 落盘（833,536 B），随后**同尺寸**追加"全国盟约列表补类别/效果"一处 ⇒ 现值为 `5BCCACE3…`。

---

## [Unreleased] - 2026-10-05（一〇五）（**读日志揪出的五处问题（用户："你自己读一下看看有什么问题"）**）

> 用户玩了一段时间后让我自查日志（67,514 行，跨 10-01～10-05）。以下五处全部**由日志实证定位**，不是推测。

### P1 **帝国三家的 Kingdom.StringId 又被写错了（第二次）** —— 且文化表根本没有诺德

- 日志实证：`[政体·分配] 南帝国（id=empire_s）…改按统治家族前缀 empire_south 命中「专制」`、
  `北帝国（id=empire）`、`西帝国（id=empire_w）`、`[战略文化·分配] ⚠️ 诺德（id=nord）不在文化表内`。
- ⇒ **真实 id 是 `empire`（北）／`empire_s`（南）／`empire_w`（西）** —— 我上一轮写的 `empire_south/north/west`
  **也不对**，只是被"统治家族前缀"兜底救了回来；**战略文化侧没有兜底** ⇒ 三国文化仍为中立（日志 `文化 100.0`）。
- 修：两表键**改为真键**；**文化表补 `nord`**（原表只有 8 国，诺德从未被收录 ⇒ 诺德一直没有行为规则）；
  **文化表的 `Get` 也加"统治家族前缀兜底"**（与政体同一手法 ⇒ 键再写错也不会静默变中立）。
- 教训升级：写进 `代码规范.md` §十三·D —— **"真实 id 只能从日志读，不能靠拼写推"**，同一条错已犯**两次**。

### P2 **联邦逼宫 15/15 全失败，且每次 −100 血仇**（违反用户#5"代价要进 AI 判断"）

- 日志：15 条全是 `[政体·逼宫·失败] …邦联推举：N/M 家不满（≥1/4 启动）⇒ 票 N／需 X` ⇒ **启动线 1/4 过了、过半没过**
  ⇒ 每次都按"刺王杀驾失败"重罚（−100 血仇 ＋ 不忠 +3）。
- 修：**票不够就不发动手** ⇒ 只打一条观察留痕（`未发动手（不记代价、不记冷却）`），**不罚、不记冷却**。
  ⇒ 用户#2 的"1/4 启动罢免流程"保留（启动＝成气候、可留痕），但**真动手仍要过半**；
  联邦的"易"体现在**各邦 1 票**（小家族也顶一票），不在"1/4 就能成"。

### P3 **AI 撮合刷屏 3407 条**（同族反复"复核未过"）

- 根因两条：① `TryAskPlayerClan`（AI 向玩家家族求配）排在**冷却闸之前** ⇒ 每天跑一遍；
  ② `Broker` 只按"先 A 后 B"取一次 ⇒ A 家只剩女性、B 家没男丁时天天落空。
- 修：① 求配也过 `AiActionLedger.Matchmake` 同一把冷却；② 撮合**双向都试**（先 B 后 A 再试一次），
  两边都凑不出异性对子才算不成（日志文案同步改为"两家凑不出异性对子"）。

### P4 **皇室吸纳失败刷屏 536 条**（同一对反复"成婚未成"）

- 根因：被原生拒绝（原生 `MarriageAction` 静默不成）后**没记冷却** ⇒ 天天重试同一对（"瓦拉 × 拉塔戈斯特" 73 次）。
- 修：**成婚未成也记冷却**（`AiActionLedger.RoyalIntake` 同一把尺）⇒ 84 天后再试（那时该对多半已失效）。

### P5 **劫匪等非贵族家族每天触发 NullReferenceException**

- 日志：`[族·唯一化] 「劫匪」族长异常（空），但族内无活人可立（成员 0）` 与 `[族·自愈] 异常（已吞）：NullReferenceException`
  **一一配对**（05:34～05:46 十余条）。劫匪家族本就没有族长与成员，不该进"族长唯一化"流程。
- 修：`EnsureLeaderUnique` 循环内跳过 **`IsBanditFaction`** 与 **成员为空** 的家族（留痕去重照旧）。

- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；构建件 **827,904 B** / SHA256 `AD9D7B8C0A238AAD13564A344E26A7A0AE3121CC78794E8AC6ED562A8BEDF3EB`。
  ⚠️ **部署被拒（游戏在跑）** ⇒ 需**退出游戏后**再部署（跑着换 DLL 无效，老规矩）。
  ✅ **已解决**：退出游戏后随（一〇六）一并部署（**833,536 B**，见上节 —— 即 P1~P5 已落盘）。

---

## [Unreleased] - 2026-10-04（一〇四）（**热修三 · 族长不得联姻（双层钳位）**）

- **用户报**："AI 联姻的时候提示发生了**家族族长和其他家族联姻**……联姻不能是家族族长联姻，必须是除族长之外的人员，看一下，**加个钳位**。"
- **根因**（不是"提示"问题，是**真成了**）：`MatchmakingEngine.FindEligible` 只筛「存活 ＋ 未婚 ＋ 适龄 ＋ 性别」，
  **没有排除 `clan.Leader`** ⇒ AI 求配（`TryAutoDowry`）／玩家撮合（`CanBroker`＋`FindEligible`）都会把族长挑出来；
  而 `Marry` 的"迁人"那一步有 `h.Clan?.Leader == h ⇒ continue` ⇒ **人没走，婚却成了**
  ⇒ 出现"**族长娶了别家女、自己家族却没变**"的怪相（本仓迁人通道的既有正确做法：迁移族长会掏空源家族，故只能跳过 ⇒
  问题必须在上游拦，而不是在迁人处绕）。
- **修法（双层钳位 · 单一数据源）**：
  ① **候选层**：新增 `MatchmakingEngine.IsLeaderOfHisClan(h)`（`h.Clan.Leader == h`），
     并接入 **`FindEligible`**（嫁女的女婿、撮合的两家、玩家选人列表全走它）与 **`StillEligible`**（原子复核 ＋
     `RoyalBridesByAge` 靠它 ⇒ **女君也不会被嫁出去**）。⇒ **一处改，UI 与 AI 同时生效**，
     界面上"可婚 N 人"的计数也不再把族长算进去。
  ② **执行层**：`Marry` 在同性校验之后加**硬拒 ＋ 留痕**（`[赐婚] **拒绝族长联姻**…本桩不办`）——
     候选层是主闸，执行层防的是"将来有人新加一条调用路径又漏出去"。
- **覆盖自查**：`MarriageAction.Apply` **全仓只在 `Marry` 一处**被调 ⇒ 执行层这一道足够；
  皇室吸纳侧的 `PickRoyal` 原本就已排除 `ruling.Leader`（复核通过，无需改）。
- **不静默**：硬拒会打 `LogError`；界面上族长**直接不出现**（不会被点到再报错）。
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **826,880 B** / SHA256 `5760825403C1CE4F5C909FBFF196D265E1925C5FBBB35C458DE0F55E8380769E`；
  标记验真：`IsLeaderOfHisClan`／`拒绝族长联姻`／`联姻必须是非族长成员` 全 True。

---

## [Unreleased] - 2026-10-04（一〇三）（**热修二 · 三个帝国的初始政体归属按"统治者出身"订正**）

- **用户订正**（原话）："初始政体分配错了，**南帝国是专制，北帝国是共和对了，西帝国是寡头**才对，
  **拉盖亚是前任皇帝遗孀，天然就是专制倾向**的，**加里俄斯本身就是军头起家，所以他的西帝国应该是寡头**。"
- **改动**：`GovernmentTypes.FixedTable` 两行对调 ——
  **`empire_south`＝南帝国·专制**（遗孀摄政，君主一言九鼎）、**`empire_west`＝西帝国·寡头**（军头世家，大族共治），
  **`empire_north`＝北帝国·共和**（元老院议事）**不变**。
  ⇒ 三国仍构成"**同文化、三种政体**"的对照，但**按统治者出身**对齐，而不是按地理/传统印象。
  文档同批跟改：蓝图 §4.6 归属表 ＋ 键口径注、实测清单 §二十二、`政体现状盘点-2026-10-04.md` §开局固定、（一〇二）节的两处表述。
- **⚠️ 战略文化表不受影响**（它管的是战争行为：矛头类型／军团规模／议和倾向，与政体归属无关 ⇒ 三国条目原样保留）。
- **⚠️ 对既有存档的影响**：政体是**按王国固定**的，玩家可在御前会议**改革**⇒ 想要另一种归属的玩家自行改革即可；
  未改革的王国会立刻按新归属生效（北/南/西三国各自的首领性格与玩法差异随之改变，属**订正**不是新增平衡）。
- 验证：编译 0/0；测试 148；门禁 7/7 PASS；部署与读数见下条。

---

## [Unreleased] - 2026-10-04（一〇二）（**热修 · 三个帝国的政体与战略文化一直"静默失效"**）

- **用户报**："南帝国圆桌会议提示没有启用政体，政体开关是打开的。"
- **日志证据**（用户实机日志 `council_debug.log` 52,859 行）：**北帝国 / 南帝国 / 西帝国** 全程显示 `政体 无（未启用）`
  （各 32~35 条，**从 2026-10-01 第一条日志起就如此** ⇒ **不是政体大修的回归**）；其余六国正常
  （巴旦尼亚/库赛特/诺德＝联邦、瓦兰迪亚/斯特吉亚＝专制、阿塞莱＝寡头）。
- **根因**：`GovernmentTypes.FixedTable` 与 `StrategicCultureFactory.Table` 里三个帝国的**键写错了** ——
  写成 `southern_empire` / `northern_empire` / `western_empire`，而**原版 Kingdom.StringId 是
  `empire_south` / `empire_north` / `empire_west`**（判据：日志里原版家族 id 形如 `clan_empire_south_3`；
  六个王国键与家族前缀同构，所以只有帝国三家落空）。查不到 ⇒ **静默**回落"未启用"／中立值 ⇒
  **MCM 开关开着也没用**，界面只写"无（未启用）"，日志只写 `文化 100.0`。
- **影响面比报出来的更大**：同源错键让**八国"战略文化"对帝国三家也一直没生效**
  （西帝国的军团 1.5 倍／北帝国打到 120 天愿谈／南帝国偏好打城镇等规则全部没跑）。
  ⇒ CHANGELOG 里"八国各有行为规则"此前**只对六国成立**，现补正。
- **修法**（两层）：
  ① **改键**：`empire_south`＝南帝国·专制／`empire_north`＝北帝国·共和／`empire_west`＝西帝国·寡头（**归属已于同日按用户口径订正，见（一〇三）**）
  （政体与战略文化两表同步改，旧键清零 ⇒ DLL 级已验旧键 0 命中）。
  ② **不静默兜底**（同类永不再犯）：政体侧 `Of(Kingdom)` 增加"**按统治家族 id 前缀**再查一次"
  （`clan_empire_south_1` ⇒ `empire_south`）；两侧各加**每王国每次运行只记一次**的告警留痕
  （`[政体·分配]`／`[战略文化·分配]`）—— 查不到就**一定会在日志里点名**，不会再让玩家去猜开关。
- **⚠️ 行为变化提醒**：修好后**老档即时生效**（无需重开档）——北帝国开始按**共和**（派系表决／立族上桌／新族 Tier 3／
  成本 ×1.5）、南帝国按**专制**（皇室吸纳可用）、西帝国按**寡头**（三族共治：提案要三席、分封只在三席之间）；
  三国也同时拿到各自战略文化 ⇒ **这三国在既有存档里的表现会明显变化**，属"补回本该有的差异"，不是新加平衡。
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **826,368 B** / SHA256 `249333F2DE4D739907BEBBA87D5CF12ABCB17055BCDF581FFEBF5B3F529C7BFA`；
  两偏移法验真：新键 3/3 True、**旧键 3/3 False**、`政体·分配`／`战略文化·分配` 留痕键 True。

---

## [v1.3.0] - 2026-10-04（**政体大修 · 大型重置更新 · 对外发版**）

- **对外版本**：`v1.2.4` → **`v1.3.0`**（用户 2026-10-04 指示："这次算是一个大型重置更新，版本号更新到 1.3.0 吧"）。
- **⚠️ `SubModule.xml` 的 `<Version>` 仍冻结 `v1.2.0.0`** —— 它是**存档兼容开关**（2026-09-25 实测「一改就坏档」），
  对外版本与它**继续解耦**（2026-09-25 起的既有做法）。要动它请明确下指令。
- **⚠️ 撞名登记**：内部变更案编号历史上有过 `v1.3.0`（决策模块，2026-09-16）——**与本处对外版本不同义**，
  读文档时别混（`v1.4.0` 分封角逐／`v1.5.0` 五特质／`v1.6.0` 新家族成立 同理，都是历史内部编号）。
- **本版内容 ＝ 政体大修四批全量**（详见本文件（九十二）~（一百））：
  批一改名（议院 → **共和**）＋ 档案新增列；批二四档招牌（**专制·皇室吸纳**／**寡头·三族共治**／**共和·派系表决**／**联邦·私盟网络**）；
  批三**君主退位机制**（四模式：寡头·大族逼宫／共和·表决／联邦·邦联推举／专制·极压政变；失败 −100 血仇、成功 420 天＝五年）。
- **对外文案同批更新**（参照用户润色后的 `docs\core\项目介绍.md`）：
  · **包内 `README.txt`**（22,823 B / 中英双语）：首行升 `v1.3.0`；「一、这是什么」改为**动机＋Slogan**版；
    核心玩法重排为 **4 分封/游说/援军/界面 · 5 政治生活（私盟三轨/派系/君臣恩仇/立族联姻）· 6 全局动态 · 7 国家政体四档＋退位 · 8 本版新增**；英文段同步。
  · **工坊 `ItemDescription`**（`tools\WorkshopUpdate.xml`）：正文**按项目说明重写并压缩**（删旧「v1.2.0 新增」长段，
    为政体大修腾体积）—— **实测 7,011 B ＜ 7804 B 上限**（余量 793 B，项目里记过的第 5 个坑）；`ChangeNotes` 一行双语 543 B；
    注释里的「ItemDescription 刻意不动」旧口径**已更新**为本次口径。
  · **`docs\core\项目介绍.md`**：宣传版（Slogan/动机/功能/目标/愿景）**由用户亲自润色**（旧讲稿底稿归档至 `docs\archive\`）。
  · 版本口径同步：`蓝图`（当前版本/渠道/版本状态）、`代码规范`（§对外版本）、`四件套时效检测`、`项目报告`。
- **✅ 打包完成**：`release\CalradiaRoundtable_v1.3.0.0_20261004.zip` —— **469,938 B** ／ **13 条目** ／ 顶层 `CalradiaRoundtable\`
  ／ SHA256 `48DB815CAF92A5D6D736F2D42C0698889D50DF821675C90D95C80B861E0FB231`。
  **包内 DLL 与游戏目录那份逐位一致**（`6DC0AD09…`）—— 有意**不从 `bin\` 取**：跑 `dotnet test` 会连带重编主项目，
  dev 那份体积一字不差但 SHA256 已变（MVID 每次编译都变）⇒ **发包取"游戏目录那份"**（= 实机验证过的那份）。
  ⚠️ 打包坑留证：直接对仓库根调 `ZipFile.CreateFromDirectory` 会把 `.git`／`docs`／旧 zip 全打进去（实测 3,149 条目 / 48 MB），**必须先复制发布目录到临时目录再压并核对条目清单**。
- **待办（发版动作尚未执行）**：① ~~打包~~ **已完成** ② 跑 `tools\WorkshopUpdate.xml` 上传 ③ **上传后必须回查线上**（历史坑：`Uploading done!` 不是成功判据）。
- 验证：门禁 7/7 PASS（含 `docs` 引用检查）；`release\` 被 `.gitignore` 忽略 ⇒ **包内 README.txt 的改动是本机侧的**，打包时才会进包。

---

## [v1.2.4] - 2026-10-02（**工坊定版发版**）

> **发布元数据**：`tools\WorkshopUpdate.xml`（创意工坊 Item `3800890935`，ManifestID `4231650995733128549`）与 `release-notes\steam_20261002.md` 同版更新。

| 项 | 值 |
|---|---|
| 对外版本 | **v1.2.4**（`SubModule.xml` 的 `<Version>` **仍为 `v1.2.0.0`，刻意不动**——存档兼容开关） |
| 上传源 | `release\CalradiaRoundtable\`（**干净构建**：本机 `_local_*.cs` 已在构建前移出） |
| 干净构建 DLL | **568,832** B / SHA256 `0197DAA2F60E6D87…` |
| 本机自用 DLL | 570,880 B（含本机 RTS 布阵加固，**不进包**，已部署游戏） |
| 发布包 | `release\CalradiaRoundtable_v1.2.4.0_20261002.zip`（352,869 B / 13 条目 / 顶层 `CalradiaRoundtable\`） |
| 上传 | `TaleWorlds.MountAndBlade.SteamWorkshop.exe tools\WorkshopUpdate.xml` ⇒ 客户端日志 `Upload finished … : OK` |
| 只改 | `ItemDescription` 两条首行（中英各升 `v1.2.4`）＋ `ChangeNotes`；`Visibility`／`Image` 仍刻意不写（沿用线上） |

**本版内容（对外口径）**：协防请求选「稍后」后**不再次日重复弹出**；定制 NPC 的**性格不再被读档重置**（保留事件带来的变化）；**换局/读档清理上一战局残留**（旧局引用与界面挂起）。内部：`ClanFoundationEngine` 拆 partial、**交叉审核 P0/P1/P2/P3 全部闭环**。

---
## [Unreleased] - 2026-10-02（十九）（**顶千行类**：`Localizer` 与 `FiefAuctionEngine` 各拆一刀）

> 来源：评价报告 §五 第 3 件（"顶掉千行类"）。做法沿用 `ClanFoundationEngine.SelfHeal.cs` 先例：**纯搬移**、逻辑与注释一字不改、公共 API 与调用点零改动。

| 类 | 前 → 后 | 新文件 | 说明 |
|---|---|---|---|
| `Localizer` | **1602 → 867 行** | `Localizer.En.cs`（754 行） | **英文（En）字典**整体搬出（737 行键值一字未动）；主文件留语言判定/取值逻辑/中文字典。类改 `partial` |
| `FiefAuctionEngine` | **1817 → 605 行** | `FiefAuctionEngine.Auction.cs`（1236 行） | 切口在 v1.4.0 §4.4 段标记处 ⇒ 实际搬走的是**整个拍卖与角逐段**（`PhaseOf`/`TickAuctionV2`/密封出价/公开揭示/加速/免费分封/封臣请求/荣誉型判定/买断价/桌下交易）；主文件只管**分封流程**（触发/择主/易主/快照） |

**⚠️ 拆 `Localizer` 连带修了门禁的硬依赖**（不同步就会**静默瞎掉**）：`audit-keys.ps1` 与 `audit-code.ps1` 原先硬编码读 `src\Core\Localizer.cs` **单文件**，且死键语料的排除式是 `Localizer\.cs$` —— 拆出 `Localizer.En.cs` 后该式**不匹配**它 ⇒ En 键会被当成"有引用"，**死键判据直接失效**（正是 2026-10-01 修过的同一类错误）。现改为：按 **`Localizer*.cs` 通配**聚合读取 ＋ 排除式改 `[\\/]Localizer[^\\/]*\.cs$`。
**验证**：拆分前后读数**逐一相同** —— `Localizer Zh=671 En=671`、`dead-key=0`、`orphan=43`（后者说明搬移没制造新的死码）。

**产物**：`CalradiaRoundtable.dll`（本次构建 `-c Release` 0 警告 0 错误）；⚠️ **部署未完成**：游戏当时**正在运行**，模块目录 DLL 被占用 ⇒ 拷贝失败（本机产物已就绪，退出游戏后重跑部署即可）。
**门禁**：`audit-all` ⇒ `passed=4 failed=0 warned=1(release 设计使然) skipped=1` ⇒ **RESULT: PASS**。

**未闭环**：评价报告 §五 第 4 件（**数值表最小测试种子**，计划做成 `tools/audit/audit-tables.ps1`：档位表覆盖完整性 / 中轴全零 / 跷跷板单调性）；第 5 件（第三方 compat 子模块）**待用户定口径**（牵涉对外发布，不擅自做）。此刻 >900 行的类剩：`ClanFoundationEngine.cs` 3595（已拆两块）、`RoundtableEngine.ClanPolitics.cs` 1629、`DraftGenerator.cs` 1171、`RoundtableEngine.cs` 953。

---
## [Unreleased] - 2026-10-02（二十）（**数值表不变量门禁** · 第 7 道）

> 来源：评价报告 §五 第 4 件"数值表最小测试种子"。做法：不去造跑不起来的 xUnit（MOD 依赖游戏程序集，CI 上没有），
> 而是**读 C# 表本身做不变量断言** —— 这类错误（漏一档、符号翻转、多打一个零、中轴漂移、阶梯断档）**编译全绿、玩一小时才可能察觉**。

**新门禁 `tools/audit/audit-tables.ps1`**（对 `src\Core\StanceBalance.cs`，7 张表 × 6 档）：
- **[A] 覆盖完整**：每张表 6 档一个不落（漏档是手工编辑最常见的形态）；
- **[B] 中轴全零**：`Harass` 在五张每日表恒为 0、`Tick` 为 0、`ArmySizeFactor` 为 1.0；
- **[C] 跷跷板方向**：建设/防御端 > 0、远征端 ≤ 0；**例外必须显式登记**（现登记 1 条：`MilitiaPerDay(GreatExpedition) = +10` 是大远征故意加民兵）——门禁会把例外**打印出来**，让"刻意"与"回归"一眼可分；
- **[D] `Tick` 阶梯**：严格 `−2,−1,0,+1,+2,+3`（步长 1）；
- **[E] 量级合理**：每日表 `|值| ≤ 100`（防"多一个零"）、`ArmySizeFactor ∈ (0,3]`。

**⚠️ 反证抓到门禁自己的 bug（值得记一笔）**：首版 `Fail()` **只打印不计数** ⇒ 把中轴改坏后**照旧 `RESULT: PASS`** ——
"看着会红、其实永远不会红"的门禁，与 2026-10-01 修掉的 `_audit_code` 死键判据（结构性永不成立）、以及当天发现的两道"信息型门禁从不 exit 非零"是**同一类病**。改为 `$script:fail++` 后反证通过：
中轴 `0 → 1` ⇒ `violations=5`、`RESULT: FAIL`；真源码 ⇒ `violations=0`、`RESULT: PASS`。

**接入**：`audit-all.ps1` 的清单 ＋ `tools/audit/README.md` 表格（六道 → **七道**）＋ `docs/README.md` §六。
**门禁总览**：`audit-all` ⇒ `passed=5 failed=0 warned=1(release 设计使然) skipped=1` ⇒ **RESULT: PASS**（CI 覆盖其中五道）。

**未闭环**：评价报告 §五 第 5 件（第三方 compat 子模块）**待用户定口径**（牵涉对外发布物，不擅自做）。

---
## [Unreleased] - 2026-10-02（二十一）（**顶千行类 · 第二刀**：`RoundtableEngine.ClanPolitics`）

| 前 → 后 | 新文件 | 内容 |
|---|---|---|
| **1629 → 660 行** | `RoundtableEngine.ClanPolitics.Pacts.cs`（393 行） | **派系与私盟**：`TryFormPacts` / `UpdateFactions` / `RefreshFactionLeader` / 私盟查询与限额 |
| | `RoundtableEngine.ClanPolitics.Player.cs`（631 行） | **「玩家亲自经营人脉」＋「君主训示」** —— 作者原有两个 `#region` 原样保留 |

手法同前：**纯搬移**、逻辑与注释一字不改、公共 API 与调用点零改动（类早已 `partial`）。主文件保留：贵族个人评分（性格权重）／立场与派系标识／政体改革准入／提议轴等。

**⚠️ 两个真踩到的坑（留痕备查）**
1. **切点不能只看方法行**：切口选在 `TryFormPacts` 的 doc 注释处，但**「贵族个人评分」region 的 `#endregion` 落在被切走的区间里** ⇒ 主文件报 `CS1038 应输入 #endregion`、新文件多出一个**孤儿 `#endregion`**。修法：主文件在该处**补收口**（并注明 region 正文已跨文件）＋ 新文件的孤儿改为说明注释。
2. **超长内联命令会被折断**：我用长命令生成新文件的包头，结果命令被折行 ⇒ 注释块断成三行、`CS0116/CS1056`。**教训：生成文件头这类事用编辑器工具（`write_to_file` / `replace_in_file`），不要塞进长 shell 命令**（与 `tools/audit/README.md` §四 记的同类坑）。

**验证**：全量重建 **0 警告 0 错误**；门禁 `passed=5 failed=0 warned=1 skipped=1` ⇒ **PASS**（`orphan=43` 未变 ⇒ 无新死码）；**已部署** `570,880 B / 110B011329C0EA6D`。
**此刻 >900 行**：`ClanFoundationEngine` 3595（已拆两块）、`DraftGenerator` 1171、`RoundtableEngine` 953。

---
## [Unreleased] - 2026-10-02（二十二）（**顶千行类 · 第三刀**：`DraftGenerator` ＋ `RoundtableEngine`）

| 类 | 前 → 后 | 新文件 | 内容 |
|---|---|---|---|
| `DraftGenerator` | **1171 → 743 行** | `DraftGenerator.Targets.cs`（444 行） | 敌方候选遴选 / 可用档位 / 目标据点匹配 / 王国中心 / 国家倾向 / 描述与战意文案 |
| `RoundtableEngine` | **953 → 529 行** | `RoundtableEngine.Council.cs`（443 行） | 指数刷新（`RefreshNationalIndices`）/ 会期文案 / 待办与手动会议处理 / 诊断行 |

手法同前：纯搬移；`DraftGenerator` 顺带把类声明改为 `partial`。

**坑（第 3 条，已留痕）**：脚本里用 `if ($line -eq $decl)` 去改类声明**匹配不到** —— 实际行有**前导缩进** ⇒ 编译报 `CS0260 缺少 partial 修饰符`。改用编辑器工具按**整行含缩进**替换即可。

**验证**：全量重建 **0 警告 0 错误**；门禁 `passed=5 failed=0 warned=1 skipped=1` ⇒ **PASS**（`orphan=43` 未变）；**已部署** `570,880 B / 81864DC260ECFC3D`。

**当前 >1000 行**：`ClanFoundationEngine.cs` 3595（已拆两块，报告点名还有 5 块可拆）、`FiefAuctionEngine.Auction.cs` 1236（今日第一刀产出的新文件，仍偏大 ⇒ 可按"密封出价 / 桌下交易 / 荣誉判定"再切）。

---
## [Unreleased] - 2026-10-02（二十三）（**修：新家族被「同源动议」掏空** —— 只剩 3 名注入 NPC）

**取证（用户实机 · `council_debug.log`）**
| 时刻 | 事件 |
|---|---|
| 01:05:41 / 01:07:57 | 两条**同源动议**（主家 奥米多夫、**同一对夫妻 伊斯凡 × 瓦尔卡娃**、随迁 4 人）先后产出 ⇒ **并存待裁** |
| 01:12:32 | #1 落地 ⇒ **鲁汉诺夫**成立（随迁 4 ＋ 注入 3 NPC、成年 6） |
| 01:14:28 | #2 落地 ⇒ **苏拉托夫**成立（**还是同一个伊斯凡**）；鲁汉诺夫**两秒内换两任族长**、成员 6 → 5 |
| 01:20:30 | 鲁汉诺夫 **成员=3**（只剩注入的定制 NPC）＝ 用户看到的现象 |
| 15:09:28 | 苏拉托夫 成员=7（人全跑到第二条那边去了） |

**根因**：动议在**提出时**就把随迁名单缓存进 `ClanMotionRecord.MemberIds`，落地时**照单执行、不复检** ⇒ 第二条落地时名单里的人**早已随第一条迁进新家族**，却被再次迁走。
三道防线为何都没拦住：① 同日去重只管**会议**，管不到"两条动议各自落地"；② 立族限速**只在提议时**算（两条动议提出时都合规）；③ 随迁取人虽要求 `h.Clan == source`，但那也是**提出时**的检查。

**修法（三处，均已落地）**
1. **落地复检（两道闸 · 执行之前）** —— `ClanFoundationEngine` 受理段：① **名单复检**：每个随迁者必须**仍属于动议指定的源家族**（不等于 ⇒ 作废，并把"现在在哪个家族"写进日志）；② **限速复检**：同王国 `FoundRateLimitDays` 天内已成立过 ⇒ 作废。作废走 `Decide(m,false,…)` ＋ `LogError` 留痕；玩家家族所提则**弹窗告知**。
2. **限速正向留痕**：提议时**通过也写一行**（原先只有"被限"才写 ⇒ 事后无法判断这道闸跑没跑）。
3. **族观测事后兜底**：新建家族若「成员数 ＝ 注入 NPC 数」（随迁者全走光）⇒ 当场 `LogError` 报警并写出典型成因。
4. 新增文案键 `motion_reason_invalidated`（Zh/En 各 1 行）—— 不再复用"君主无地"的理由。

**验证**：全量重建 **0 警告 0 错误**；七道门禁 `passed=5 failed=0 warned=1 skipped=1` ⇒ **PASS**（`silent-catch` 46 → **48**：新增两处**故意**的兜底 `catch`，在此说明）；**已部署** `572,928 B / 91B17EEA22941957`。
**待实机确认**：下一条同源动议落地时应出现 `[立族·落地复检] … 不予执行 ⇒ 作废：随迁名单已过期 …`；若某家族仍掉到只剩注入 NPC，会出现 `[族观测] ⚠️ 只剩注入的定制 NPC …`。

---
## [Unreleased] - 2026-10-02（十九）（**结构债清理（一）**：`ClanFoundationEngine` 拆为 8 个文件）

- **依据**：交叉审核 P3 §6.5「千行类一律拆 partial」的**后续清理**（硬要求已在十八批满足：当时 3,908 → 3,595 行）；本次把**剩余部分**按文件内**已有的十条职责横幅**切干净 —— 3,666 行 → **主 825 ＋ 7 个新文件**（最大 883，全部 < 1,000 行）。
- **切法（纯搬移，照 `.SelfHeal.cs` / `FiefAuctionEngine.Auction.cs` 先例）**：**逻辑与注释一字不改、公共 API 与调用点零改动**；只按"行号切片 ＋ 锚点断言"搬移，失配即中止**不落盘**。连续范围整段搬；同一职责**被主流程夹断**的（提议组、NPC 组）搬两段，**唯一新增内容**是拼接处一条分隔带注释。

| 文件 | 行数 | 归组 |
|---|---|---|
| `ClanFoundationEngine.cs`（主） | **825** | P3b 统一装配序列 ⓪~⑭（`Found` / `MigrateHero` / `IndependentizeClanLeader`）＋ 整段回滚组 ＋ `GenerateClanName` |
| `.Propose.cs` | 653 | §4.10 B 阈值 ＋ 候选/随迁判据 ＋ `ProduceAiMotions`/`ProduceAiPropose` ＋ §4.11 降触发面 |
| `.Relations.cs` | 281 | §4.12 初始关系生成（三遍奖惩 ＋ 亲缘与家族间散布） |
| `.Motion.cs` | 356 | 两级链第二级：受理待批动议（含落地复检两道闸）＋ `ExecuteMotion` ＋ 封地挑选 |
| `.Npc.cs` | 883 | 定制 NPC：构成（职业档/预算/技能表/perk 授予/技能合成）＋ 交付（注入/特质/落点/改名） |
| `.ClanIdentity.cs` | 212 | 族名 / `Clan.Tier` / 家族旗（反射取原生 API ＋ 避重挑图标） |
| `.Appearance.cs` | 197 | 外貌绑文化（按文化重设脸与毛发） |
| `.Equipment.cs` | 477 | 装备挑选（三层回落 ＋ 兵种/装备挑选与读数） |

- **验证（纯搬移三件套）**：① 全量重建 **0 警告 0 错误**；② **成员数不变量** = **123**（七新文件 ＋ 主文件，与原文件成员数一致）；③ **多重集逐行比对**：被搬走的 **2,841 行**与新文件实收**一字不差、无增无减**（脚本全量比对，非抽样）。
- **踩坑留痕（PowerShell 集合拍平）**：数组子表达式 `@( … )` 会**拍平集合** —— `@((Seg a b))` 把函数返回的行列表拆成"每行一段"（表现为分隔带插进每行之间、单段文件行数 ×4）；`@(@(a,b))` 又把"端点对"拍平成 `@(a,b)`（段为空 ⇒ 只写出包裹）。改用**平铺端点数组**（`@(起,止,起,止…)`）后一次通过。**教训：别用 `@()` 包单元素集合再传参；写盘前后都要断言行数。**

**产物（本追加）**：`CalradiaRoundtable.dll` **572928** B / SHA256 `013D7F527B43527987223775B740246F4F2D7928261F76EBA4DEDBFE6123B8A2`（`.pdb` **149244** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2] 全 none（`[3]` 只列运行期日志）｜keys `Zh=En=672`｜code `dead-key=0`／`dead-save=0`｜save **PASS**｜release **STALE —— 属预期**（包＝**已发布的 v1.2.4 干净构建、冻结不刷**；仓库构建＝本机含 `_local` 加固版；下次发版再以干净构建刷新）。
> ⚠️ 本次**不动发布包与工坊**：纯内部搬移，对外行为零变化。

**下一批（结构债清理（二））**：`FiefAuctionEngine.Auction.cs`（1,236 行）继续拆；其后是"D 项第二件：补测试种子"（需先定测试工程与门禁口径）。

---
## [Unreleased] - 2026-10-02（二十）（**结构债清理（二）**：`FiefAuctionEngine.Auction.cs` 拆为 4 个文件）

- **依据**：同上一批 —— §五「顶千行类」的续拆。该文件 **1,236 行**（`FiefAuctionEngine` 承载"拍卖与角逐段"的 partial 文件）。
- **做法（纯搬移）**：按职责切为 **4 个文件**（主 592 ／ `.Backroom.cs` 326 ／ `.Request.cs` 172 ／ `.Closing.cs` 223，**全部 < 1,000**）；**逻辑与注释一字不改**。唯一非搬移改动：**宿主文件头部的文件级 doc 追加 3 行订正注记**（原文保留不动 —— 照"决策沿革可审计"：旧文不删、追加注记 ＋ 指向新文件）。

| 文件 | 行数 | 归组 |
|---|---|---|
| `FiefAuctionEngine.Auction.cs`（主） | **592** | 拍卖主段：出价阈值 / 阶段 / 逐日 tick / 密封竞标与揭标 / 加速与无偿授予 / 展开与裁定角逐 / 定夺 ＋ 三个查找助手 |
| `.Backroom.cs` | 326 | 桌下交易（P2）：私盟让位 / 双向收买 / 提价 ＋ 判据常量（让位关系、收买价比、竞争者上限、荣誉画像与收买价） |
| `.Request.cs` | 172 | 申领与谋地：可申领时点 / 关系门槛 / 申领流程 / 谋地倾向 / 价估与贡献榜 / 支付能力 |
| `.Closing.cs` | 223 | 贷款与收尾：军功贷款发放与逐日还款 / 落槌与裁定收尾 / 收尾后果（怨恨计数与不忠累积） |

- **验证**：① 全量重建 **0 警告 0 错误**；② **成员数不变量 49 = 49**；③ **多重集逐行比对**：被搬走的 **647 行**与三个新文件实收**一字不差**；主文件保留段 **589 行**同样逐行一致（另有 3 行注记 = 全部新增）。
- **踩坑留痕（包裹 usings 不能照抄别的文件）**：首个编译三个新文件齐报 `CS1513 应输入 }` —— 根因是我给新文件套的 usings 取了 **1..17 行**（照 `ClanFoundationEngine` 的 17 个 using），而本文件只有 **8 个 using**，多套进去的 9 行里含 `namespace … {` 与类头 ⇒ 括号失衡。
  **教训：新文件的包裹头一律按宿主文件"最后一个 using 所在行"取，并在写入前断言其下一行是空行、再下一行是 `namespace`。**

**产物（本追加）**：`CalradiaRoundtable.dll` **572928** B / SHA256 `5A4C8329E343812CD8B3FF0F4C4D226DD5E894D75978439986A8D147EE1A1AAD`（`.pdb` **149488** B）；`-c Release`、**0 警告 0 错误**；已部署（逐位一致）。
**门禁**：deploy 期望 23／[1][2] 全 none（`[3]` 只列运行期日志）｜keys `Zh=En=672`｜code `dead-key=0`／`dead-save=0`｜save **PASS**｜release **STALE —— 属预期**（包＝已发布 v1.2.4 干净构建，**冻结不刷**）。
> ⚠️ 本次**不动发布包与工坊**：纯内部搬移，对外行为零变化。

**结构债现状（收工读数）**：全仓 >800 行的 `.cs` 仅剩 `DefenseRequestEngine`(897)／`StateManager`(887)／`ClanFoundationEngine.Npc`(883)／`Localizer`(868)／`RoundtableUI`(861)／`ClanFoundationEngine`(825)／`RoundtableBehavior`(802) —— **全部 < 1,000 行，"千行类"红线已无违例**。
**下一件（D 项第二件）**：补测试种子 —— 需先定"测试工程 ＋ 门禁口径"（最小可编译的测试工程？只测纯函数数值表？是否进门禁/CI？），定后开工。

---
## [Unreleased] - 2026-10-02（二十一）（**测试种子（一）**：`audit-tables` 扩到 `[F]~[I]` —— 纯数值不变量）

- **背景（D 项第二件）**：七道门禁里 `audit-tables` 就是"数值表不变量"门禁（档位表覆盖 / 中轴 / 跷跷板方向 / Tick 阶梯 / 量级）。本批把**同类失效**的两处**手工数字**也纳入它 —— 它们此前**只在运行期**才可能被发现。

| 检查 | 判据 | 为什么（此前靠什么兜） |
|---|---|---|
| **[F][G] 立族 NPC 加点表预算** | `CombatTable` **4 档 × 8 技能**，每档 Σ == `CombatBudget`；`CivilTable` **3 档 × 10 技能**，每档 Σ == `CivilBudget` | 原先只有**运行期**日志（`Found()` 打"技能表预算不符"）—— 那时家族**已经建出来了** |
| **[H] 两表互斥 ＋ 全覆盖** | 战斗表与内政表**无交集**，并集 == **18 项原版技能** | 表头注释写着"两张表无交集"，却**没人检查**；同一技能两边都写＝静默双倍加点 |
| **[I] MCM 兜底漂移** | 每个 `RoundtableSettings.Instance?.X ?? N` 的 **N == `RoundtableSettings.cs` 声明的默认值** | 兜底值在 MCM 未就绪时**胜出**，MCM 读档后又会用默认值覆盖一次 ⇒ 两处不一致＝"关掉面板后口径悄悄变了" |

- **判据来源（单一数据源）**：预算取**源码常量**（`CombatBudget` / `CivilBudget`），默认值取**设置类初始化器** ⇒ 门禁**跟着源码走**，不自己造第二份数字。
- **反证已做（门禁必须能红）**：临时假仓库里故意把 `OneHanded 110→120`（坏表）＋ `NationalFitInfluence ?? 200→?? 999`（坏兜底）⇒ 门禁按预期报
  `FAIL CombatTable(Cavalry): sum 550 (expected 540 …)` 与 `FAIL fallback drift: … declared default is 200`，**退出码 1**；正本仓库 `violations=0`、`RESULT: PASS`。
  （本仓库首版 `audit-tables` 就踩过"只打印不计数 ⇒ 看着会红其实永远 PASS"，故此步是硬要求。）
- **取证现状**：`SUMMARY: tables=7  exceptions=1  violations=0  npcProfiles=7  fallbacks=15  source=StanceBalance+Npc+Settings`（**15 个数值兜底**当前全部与默认值一致 ✓）。
- **CI 无需改动**：CI 跑的就是 `audit-all.ps1`，已含 `audit-tables` ⇒ 新检查**自动进门禁链**，且**不需要游戏程序集**。

**产物**：本批**不改 C# 代码**（本机自用 DLL 与发布包均不变，无新指纹）；改动仅 `tools/audit/audit-tables.ps1`（153 → 285 行）＋ `tools/audit/README.md` 的表述。
- **同批小修（留痕）**：门禁头部检查清单首版把 `[F]~[I]` **写了两遍**（短版 ＋ 插入块自带的长版）⇒ 已删短版去重；正文无改动。**下一步（D 项第二件的两个选项）**：① 按同一模式继续扩不变量（性格池"三正两负"、节流常量单点定义等）；② 在仓库里立**独立测试工程**（xunit，**只能本机跑**：需要游戏程序集），把纯函数（`AttitudeKeyOf` / `RequiredRelation` / `BuyoutPriceOf` / `EstimatePrice`）纳入回归 —— **待定**。

---
## [Unreleased] - 2026-10-02（二十二）（**测试种子（二）**：`audit-tables` 加 `[J][L]`、`audit-save` 加 `[E]`）

- **[J] 性格池"三正两负"**（`audit-tables`）：`FounderTraitPool` 条目数必须 == `FounderPositiveTraitCount`(3) **+ 2**、条目互不重复、幅度 ≥ 1。
  为什么：池里多写一个特质**不会报错**，只会让每个定制 NPC **多一项阴性**（静默改掉所有人的性格）；重复项则双计数。
- **[L] 节奏常量单点定义**（`audit-tables`）：`DefenseCooldownDays`／`FoundRateLimitDays`／`LeaveProtectionDays`／`MotionApprovalDelayDays`／`MotionExpiryDays`
  各自**只允许一处 `const int` 定义**（并打印值 ＋ 引用次数）。正是十六批"协防重问降频"要防的那类病：**同一行为两套时钟**。
- **[E] 存档序号唯一**（`audit-save`）：每个类型内 `[SaveableProperty(n)]`/`[SaveableField(n)]` **不得重号**，并打印"各类型已用号段"总览。
  为什么：重号会**静默毁档**（后写覆盖先写）；序号纪律本就是红线 9 —— 这条对**即将到来的大改动**（会新增存档字段）尤其关键。
- **反证（门禁必须能红）**：假仓库 ① 池加第 6 项（含重复项）⇒ `FAIL trait pool has 6 entries but 3 positive + 2 negative = 5` ＋ `FAIL … duplicate entries`；
  ② 复制一份 `DefenseRequestEngine.cs`（第二套时钟）⇒ `FAIL DefenseCooldownDays: defined 2 times … a second clock will drift`；
  ③ 一个类里两个 `[SaveableProperty(1)]`⇒ `DUPLICATE: Foo #1 at Dup.cs:2 and Dup.cs:3`、`RESULT: FAIL`、退出码 1。正本两条门禁：`RESULT: PASS`。
- **现状读数**：`audit-tables` → `tables=7 exceptions=1 violations=0 npcProfiles=7 fallbacks=15 rhythm=5`；
  `audit-save` → 12 个存档类型、**无重号**（`ClanFoundationRecord=12`／`RoundtableSaveState=21`／…）。
- **踩坑留痕（脚本自伤，值得记）**：给 `audit-tables` 插入 [J]/[L] 时，我**先用 CRLF 文本算插入点、再做行尾归一化**（CRLF→LF 每行少 1 字符）⇒ 插入点整体偏后，
  把 SUMMARY 之后的 `if ($fail -eq 0) { … }` 切开（症状：`}# ---- [J] …` 粘成一行、`rhythm=0`、RESULT 逻辑断裂）。
  **修正法**：① 锚点索引必须**在行尾归一化之后**再取；② 重建时按**行锚点**（SUMMARY / `if ($fail -eq 0) {` / `else {`）重新拼装并逐条断言；
  ③ 改完立刻按"段头/段尾/SUMMARY/RESULT"四点复检结构。**教训：文本类脚本改动，先归一化、后取索引，最后复检结构。**

**产物**：本批**不改 C# 代码**（无新 DLL）；改动仅 `tools/audit/audit-tables.ps1`（282 → 337 行）、`tools/audit/audit-save.ps1`（112 → 137 行）与 `tools/audit/README.md`。
**下一步（D 项第二件 · 第二片）**：立 **xunit 测试工程**（仅本机可跑：需要游戏程序集），从**纯函数数值表**开跑。

---
## [Unreleased] - 2026-10-02（二十三）（**D 项收口**：本机回归测试工程 `tests\CalradiaRoundtable.Tests`）

- **D 项第二件第二片落地**：仓库根新增 xunit 测试工程（4 个源文件 / **45 项用例**），并给 `tools/audit/audit-all.ps1` 加 **`-Tests`** 开关（**CI 不传 ⇒ CI 契约不变**）。
- **为什么放仓库根**：MOD 工程是 SDK 风格、默认包含 `**/*.cs` ⇒ 测试代码放 `StrategicCouncil/` 下会被编进 MOD 的 DLL。
- **为什么需要游戏程序集（且 `Private=true`）**：被测类型的签名/静态字段含 `TaleWorlds.*`，测试进程没有游戏宿主 ⇒ 把同一批程序集（含四前置）复制进测试输出目录。**`-c Release` 是必须的**：MOD 的 `OutputPath` 不含配置名，用 Debug 跑测试会覆盖已部署的 Release DLL。
- **分工**：静态门禁读**源码文本**，测试读**编译产物** ⇒ 同一份口径两层守（`switch` 漏档、枚举与表脱节、实现与自己的注释不一致，都只有编译层才看得见）。

### 三条实测发现（"测试种子"的价值所在）

1. ⚠️ **游戏外不可构造的类型（约束，非缺陷）**：`ClanFoundationEngine` 的静态初始化器读 `DefaultTraits` / `DefaultSkills` —— 这些**只有游戏进程初始化后才非 null** ⇒ 测试进程里 `.cctor` 抛 NRE（堆栈可见 `DefaultTraits.get_Valor()`），整个类型不可用。故 4 项数值表用例标 `Skip` 并写明原因（源码层同口径由 `audit-tables` **[F]~[J]** 守）；不碰静态字段的静态方法（`AttitudeKeyOf`）不受影响（`beforefieldinit` 语义 ✓ 实测通过）。
2. ⚠️ **`MilitaryWeight` 实现与注释不符（**待用户裁定**）**：实现 `t = clamp(Tick,0,2); return t/2f;` ⇒ **Build / Defend / Harass 三档全塌成 0**（只有 Raid 0.5 / Expedition 1.0 / GreatExpedition 1.0），注释却写「中轴 0.5，建设端 0，远征端 1」（按注释应是 `(Tick+2)/4f`）。它是 **AI 判分**在用的量 ⇒ 改它是**行为变更**，**没有擅自改**：留 `Skip` 用例当判据 `Military_weight_follows_its_documented_mapping` —— 用户拍板后 ① 改实现（去掉 Skip 即成验收）或 ② 改注释（删用例）。已登记进项目报告「卡点 / 风险」。
3. 📌 **哈希只在同一构建会话内可比（方法学）**：本批实测 —— 同源两次 clean build 哈希一致 ✓（确定性成立）；`_local` 补丁**进/出**会改产物（**572,928 B ↔ 570,880 B** ✓）；而**跨会话**的旧记录值与本批不同（同尺寸）⇒ **判"部署一致"一律用 deploy 门禁的逐文件比对**，哈希只当"这一版"的指纹。顺带**再次确认**本机补丁确实进产物 ⇒ 「发布包＝干净构建」纪律照旧。

**产物**：本批**不改 C# 语义**（新增测试工程 ＋ 工具改动；发布件与新 DLL 指纹均不受影响）；改动 = `tests\CalradiaRoundtable.Tests\`（新）、`tools/audit/audit-all.ps1`（+`-Tests`）、`tools/audit/README.md`（+§五：本机回归测试）。
**门禁**：`audit-all -Tests` ⇒ **passed=6 / failed=0 / warned=1（release `STALE` 属预期）/ skipped=1（deploy 无 `-Dest`）**；测试 **45 项：40 过 / 5 跳过 / 0 挂**；deploy 逐文件一致 ✓。

---
## [Unreleased] - 2026-10-02（二十四）（**两案第 0 批 · 地基**：人情经济账本 ＋ 派系距离）

> **本批是"两案"的第 0 批**（《王恩与皇室赐婚》《私盟与派系玩法补全》），落地顺序与 7 条拍板口径见
> `docs/reviews/两案落地评审-2026-10-02.md`。用户 2026-10-02 拍板：**① 死分支＝(A) 并存分工**、**② 物品价值＝交易价**、
> **③ 分批顺序＝采纳**、**④ 关态＝现版逐行为一致＝硬验收**、**⑤ `MilitaryWeight` 动评分层前先定**、
> **⑥ 数值常量进门禁**、**⑦ 可见度＝先全透明、之后再分层**。

**本批内容（零 UI、零 patch、零新机制）**

| 新增 | 说明 |
|---|---|
| `Models/FavorRecords.cs` | 三个账本记录：`PactFavorRecord`（封臣↔封臣人情）、`PactBetrayalRecord`（背盟）、`RoyalFavorRecord`（君主→封臣君恩）。**跟人走不跟约走** |
| `Core/FavorLedger.cs` | 账本服务（**纯函数**：`today` 由调用方传入）：有向查询 / 净头寸 / 记账 / 背盟计数 / 君恩净额 / **惰性清理＋上限**（`FavorWindowDays=720`、`MaxRecordsPerClan=200`） |
| `Core/FactionRelations.cs` | **派系距离**（三轴曼哈顿，0~6，推导不存储）：`Distance` / `AreHostile`(≥4) / `AreClose`(≤1) —— 案二 §十 的**唯一实现处**（协防与角逐将来共用） |
| `KingdomSocialSnapshot` 5/6/7 | 三个账本随 `calradia_roundtable_social_v1` 同容器落档（**只追加、不复用**） |
| `RoundtableSaveDefiner` 13/14/15 | 三个类定义 ＋ **三个 `List<T>` 容器定义**（⚠️ 2026-09-28 事故同源：注册类 ≠ 注册容器，缺一存不了） |
| `KingdomState.PactFavors` 等 | **运行期字段**（刻意**不加** `[SaveableProperty]`：`KingdomState` 只作旧档消费式读取，不动它的布局） |
| 读回日志 | `[存档] 已恢复 N 条人情/背盟/君恩账目`（**存了没存、读没读，必须看得见**；同时满足 `audit-code` 的 dead-save 判据"字段须有读写点"） |

**验证**：全量重建 **0 警告 0 错误**；七道门禁全绿（`dead-save=0` ✓ 新字段带读写点；新增门禁 **[M]** 守 4 个常量：单点定义 ＋ 值域 ＋ `close<hostile`）；**测试 57 项：52 过 / 5 跳过 / 0 挂**（新增 15 项：窗口边界/有向账/净头寸/上限/背盟窗口/带符号君恩/距离穷举 0~6/阈值边界/空值中立）；deploy 逐文件一致。
**关态＝现版**：本批**没有任何消费点**（机制在第 1~7 批），唯一可见变化是读档多一行日志 ⇒ 关态行为逐字不变 ✓（第 4 条拍板口径的硬验收已满足）。
⚠️ **待用户实机验收（本批唯一的待验项）**：读一次老档 ⇒ 应出现 `[存档] 已恢复 0 条人情/背盟/君恩账目`（老档不含新字段 ⇒ 读出空列表，**不丢数据**；同源先例：`ClanFaction` 加字段时"老档读出即中庸"）；随后**存一次再读**（round-trip）判据不变。判据见基线文档 §七。
**踩坑留痕（两处自伤）**：① 编辑脚本的 here-string 收尾写成 `'@ 1); …`（**收尾符后不许有别的字符**）⇒ 命令尾巴被写进 C# 源文件（症状：编译报 L436 转义序列 + `PactFavors` 落进 `BuildSocialSnapshot`）⇒ 按行锚点外科修复；**教训：here-string 收尾独占一行**。② 测试期望值算错窗口（"后一条记录仍在窗内"）⇒ 实现没错、修正期望并补了边界断言。

---
## [Unreleased] - 2026-10-02（二十五）（**第 1 批**：协防关系层 —— 盟约 ×1.5 / 同派 ×1.2 / 敌对直拒 + 人情账开张）

- **依据**：案二《私盟与派系玩法补全》§四（机制一 协防意愿分层"品性即通道"）＋ §七 记账事件 ③；**落地顺序**见 `docs/reviews/两案落地评审-2026-10-02.md` §五（用户 2026-10-02 拍板采纳）。
- **新增**：`Core/ReliefRelationLayer.cs`（**纯函数**：布尔 → 倍率/罚则，可单测）＋ 8 项测试；`RoundtableSettings.PactFactionDepthEnabled`（**默认关 ＝ 既有行为**）＋ 4 个本地化键（CNs/EN 各 4，Zh=En 对等）。
- **接线**：`DefenseRequestEngine`
  - `ReliefWillingnessScale(provider)` → `(provider, requester)`，追加**第三层**关系层（前两层＝性格核、军事轴立场）；**关态恒 1.0 ⇒ 逐字同旧**；
  - **敌对派系 ⇒ 意愿 ×0（直拒）**：`goal=0` ＋ 专属文案（不再复用"请求方付不起"）；
  - **驰援记人情**（`sent>0` 且有盟约）：**方向口径＝驰援方记功**（`creditor=出兵方`、`debtor=请求方`）；
  - **拒绝的代价按关系分层**：盟友关系 −10（不改既有值）＋ **负账 +1**（方向＝请求方记债权 ⇒ 出兵方欠；负账 ≥2 触发破裂 ＋ 背盟污点留给**第 5 批**）／同派 −5（轻罚、不接凝聚力）／**敌对派系全免（道义账）**／无关沿用既有 `DenyRelationPenalty`（用 `null` 表示"不覆盖"，不复制常量值）。
- **优先级裁定落地**：**私盟 > 派系** —— 有盟约者即使同属敌对派系也走盟约档（测试 `Pact_beats_faction_even_when_factions_are_hostile` 固定此语义）。
- **门禁**：`audit-tables` **[M]** 扩到 8 个常量（新 4 个：`PactReliefBonus`／`SameFactionReliefBonus`／`AllyRefusalRelationPenalty`／`SameFactionRefusalRelationPenalty`），并修好 [M] 的正则（原先只认 `const int`，现兼容 `const float`）。
- **验证**：全量重建 **0 警告 0 错误**；七道门禁 **全绿**（keys Zh=En=674；code `dead-key=0`／`dead-save=0`；tables `violations=0`）；**测试 63 项：58 过 / 5 跳过 / 0 挂**；deploy 逐文件一致。
- ⚠️ **两处口径留痕（待你确认）**：① "负账"的方向解读为"请求方记债权 ⇒ 拒绝方欠"（案二原文只说"负账 −1"未写方向）；② 盟友拒绝的 关系 −10 与既有 `DenyRelationPenalty` 同值但**另立常量**（显式登记在 `ReliefRelationLayer`，门禁守单点定义）。

---
## [Unreleased] - 2026-10-02（二十六）（**第 2 批**：派系正式表态 —— 立族动议的受理门槛层）

- **依据**：案二 §八（机制五"君主也要看大贵族脸色"）；先例＝政体改革的 `ReformBlockReason`（**该先例向立族动议的推广**，不是新造）。
- **新增**：`Core/FactionVote.cs`（**纯计票**：`stances × direction` 定支持/反对/弃权 ＋ 君主分流线）＋ `Core/RoundtableEngine.TwoCase.cs`（引擎侧助手：`FactionInfluenceSum` / `FactionLabel` / `TallyFactionVote`）；＋ 8 项测试（空派系／中庸弃权／**平票不拦**／严格多数拦／方向取反／长度不齐容忍／谨慎-强硬分流线）。
- **接线**：`ClanFoundationEngine.Motion.cs` 的 AI 受理裁决处 —— 作为**第三道闸**并入既有 `why` 链（前两道＝落地复检的名单复检与限速复检）：
  - **反对派合计影响力 > 支持派**（严格多数；平票不拦）⇒ 门槛层生效；
  - **谨慎型君主（荣誉＋仁慈 ≥ 勇武＋算计）⇒ 搁置**（动议驳回、留痕 `[派系表态]` 逐派读数）；
  - **强硬型 ⇒ 照推**（不驳回，只留痕）——其"付派系成员不忠"的代价属**数值口径未定**，本期**不发明数字**（留待后续批次）。
- **红线 8**：本闸只作用于 **AI 君主**（方法开头对玩家君主已提前返回）；玩家侧将来走"UI 预告代价"。
- **单一数据源**：派系影响力口径与 `ReformBlockReason` **逐字相同**，已抽成 `FactionInfluenceSum` 共用；`ReformBlockReason` 自己那份内联实现**本期刻意不动**（夜里不碰既有机制）⇒ **下一批顺手收口**（已登记）。
- **验证**：全量重建 0 警告 0 错误；七道门禁全绿；**测试 71 项：66 过 / 5 跳过 / 0 挂**；deploy 逐文件一致。
- 踩坑留痕：跨命名空间引用要写限定名（`Settings.RoundtableSettings`）—— 该 partial 文件没有 `using CalradiaRoundtable.Core.Settings`。

---
## [Unreleased] - 2026-10-02（二十七）（**口径回填（四件）**：用户拍板后的落地）

- **① `MilitaryWeight` 改线性（方案 A）**：`clamp(Tick,0,2)/2` → `(clamp(Tick,−2,2)+2)/4` ⇒ **Build 0 / Defend 0.25 / Harass 0.5 / Raid 0.75 / Expedition 1 / GreatExpedition 1**，与它自己的注释（"中轴 0.5、建设端 0、远征端 1"）终于一致。原实现把 **Build/Defend/Harass 三档全塌成 0**（测试网里那条被 `Skip` 的"已知差距"用例发现）。⚠️ **该函数目前没有生产调用点**（AI 判分尚未接线）⇒ 本次改实现**不改变任何既有行为**；那条用例已**去掉 `Skip` 转正**为验收判据。
- **② "负账"方向确认**（用户："可以"）：盟友拒援记 `creditor=请求方 / debtor=出兵方`＝"请求方记债权 ⇒ 拒绝方欠"，**与第 1 批实现一致**，无需改码，仅登记口径。
- **③ "照推的代价"三档落地**（用户拍板：**强硬 2~3 ／ 中等 1~2 ／ 软弱 0~1**）：新增 `FactionVote.PushThroughDisloyalty(勇武,算计,荣誉,仁慈)`（三档取区间**中点** 2.5/1.5/0.5；带宽 `RulerTierBand = 0.1`，差 ≤ 带宽归中等）；接入第 2 批的"强硬型照推"分支 ⇒ **反对派系的成员家族各记不忠**（唯一入口 `StateManager.AddDisloyalty`）；新增本地化键 `obedience_reason_faction_pushthrough`（CN/EN 字典 ＋ XML 各 1 条）。
- **④ 口径收口**（用户："动吧"）：`ReformBlockReason` 的内联影响力聚合改为调用共享的 `RoundtableEngine.FactionInfluenceSum` ⇒ 派系影响力口径**从此只有一处实现**（行为逐字不变）。
- **门禁**：`[M]` 新增 4 常量（`PushThroughDisloyaltyHard/Moderate/Soft` ＋ `RulerTierBand`，各带拍板区间作 Min/Max）；keys 门禁 Zh=En 对等。
- **测试**：`FactionVoteTests` 扩到含"照推代价"三档；**踩坑留痕**：测试数据一开始把画像之差写成**正好压带宽边界**（0.6−0.5，浮点误差 0.100000024 > 0.1 ⇒ 归强硬档）⇒ 改为明确落在带宽内的 0.06。**教训：门限类用例的数据别压在边界上（浮点会让"正好等于"落到哪一侧不可预期）。**

---
## [Unreleased] - 2026-10-02（二十八）（**第 5 批（AI 侧）**：背盟污点 —— 规则层 ＋ AI 门槛 ＋ **对称破盟**）

- **依据**：案二《私盟与派系玩法补全》§六（"盟约的分量"）＋ §四 表（负账 ≥2 破裂）；**用户 2026-10-02 授权自主推进**（"我没给意见的你自己拿主意"）。
- **新增**：`Core/PactTaint.cs`（**纯函数规则层**）＋ 8 项测试；`[M]` 门禁 +5 常量（`WindowDays 720` / `ThresholdBonus 15` / `CostMultiplier 1.5` / `DebtBreakThreshold 2` / `AiBreakMinPactAgeDays 30`）。
- **接线**：
  - **AI 候选闸门**（`TryFormPacts`）：任一方有污点 ⇒ 关系门槛 **+15**（不足则不结、逐对留痕）；另一方**荣誉主导**（名节之士，严格最高档）且对方有污点 ⇒ **拒签**；
  - **每日检视**（新增 `TryBreakPacts`，接在 `StateManager` 的 `TryFormPacts` 之后）：**负账触发**（一方对另一方的方向账 ≥2 ⇒ 立即破裂，**不看盟龄**，破裂方＝**欠债方**）／**关系恶化**（关系 <0 且盟龄 ≥30 天 ⇒ 破裂，破裂方＝**影响力较大者**）⇒ 移出盟约表 ＋ 记一笔污点（**只记破裂方**）＋ `LogError` 留痕 ＋ 本国播报；
  - `TaintOf(state, clan)`：污点读数的**唯一入口**（窗口 720 天滚动，与 `FavorLedger` 同窗）。
- **⚠️ 未加罚关系**：两条触发路径本身都以"关系已经很差／已经欠账"为前提，再扣一遍即重复惩罚；案二 §六 的"关系 −10"是**玩家主动撕约**的既有代价，AI 路径不叠加（口径已写进方法注释）。
- **⚠️ 口径近似（登记）**：案二原话"关系 <0 **持续** ≥30 天"需要**新存档字段**逐日计数 ⇒ 本批用"**盟龄 ≥30 天 ∧ 当前关系 <0**"近似（不新增字段、不动号段）；若你要求严格"持续"，下一批加 `PactRelationSinceDay` 即可（号段尚有空号）。
- **⚠️ 本批只做了"三处同源"的第 1 处**：AI 候选闸门 ✓；**玩家侧**（`PlayerPactBlockReason` 界面禁批 ＋ `PlayerForgePact` 执行前拦截 ＋ 费用 ×1.5 ＋ 荣誉拒签文案 ＋ 玩家撕约留痕）**未做** ⇒ 列为**第 5 批·续**（下一批第一件）。
- **验证**：全量重建 0 警告 0 错误；七道门禁全 PASS；**测试 82 项：78 过 / 4 跳过 / 0 挂**；deploy 逐文件一致。
- **踩坑留痕（PowerShell 变量名大小写不敏感）**：`$I`（读入的行数组）被 `$i`（锚点下标）**当成同一个变量**覆盖 ⇒ 拼接时把**行数数字**写进了代码（三处报 `CS1002`／`CS1519`）。**教训：PowerShell 里不要用只差大小写的变量名；行数组叫 `$lines`、下标叫 `$at`。**
- ⚠️ **另一个流程教训（重要）**：本批有一条第 5 次命令**在"自动运行"下仍弹了确认并超时取消**（含 `Remove-Item` 的那条）⇒ 已改为**命令里不带删除动作**（临时文件留到最后统一清）。**结论：自动运行不等于零确认；把删除类动作从命令里拿掉能显著减少弹窗。**

---
## [Unreleased] - 2026-10-02（二十九）（**第 5 批·玩家侧完成** ⇒ 背盟污点"三处同源"齐活）

- **依据**：案二 §六（三处同源：AI 候选闸门／界面禁批／执行前拦截）＋ 用户 2026-10-02"把剩下部分的做完吧"。
- **接线（`RoundtableEngine.ClanPolitics.Player.cs`）**：
  - `PlayerPactBlockReason`：新增**污点门槛**（对方有污点 ⇒ 关系门槛 +15，专属文案 `politics_block_pact_taint_relation`）＋ **名节之士拒签**（我背过盟 ∧ 对方荣誉主导 ⇒ 拒签，`politics_block_pact_taint_honor`）＋ **费用 ×1.5**（影响力与第纳尔同倍率）；
  - `PlayerForgePact`：按同一倍率**实扣**，且日志打印**实付数额**（不再是常量）；
  - `PlayerBreakPact`：**盟期中主动撕毁 ⇒ 记背盟污点 +1 ＋ LogError 留痕**（到期自然消散**不记**；既有 −10 关系与既有播报保持不动）。
- **本地化**：3 键 ×4 文件（CN/EN 字典 ＋ CN/EN XML）——含 AI 侧撕盟播报用的 `notify_pact_broken`（3 参）。
- **口径**：全部新判据都以 `RoundtableSettings.PactFactionDepthEnabled == true` 为前提 ⇒ **关态逐字同旧**（含"污点按 0 读"）。
- **验证**：全量重建 0 警告 0 错误；七道门禁全 PASS；**测试 82 项：78 过 / 4 跳过 / 0 挂**；deploy 逐文件一致（DLL 587,264 B）。
- **踩坑留痕（英文文案里的直引号）**：英文译文写成 `"{0}" carries…` 直接截断了 C# 字符串（XML 属性同理）⇒ 三处 `CS1003`。**教训：往 C# 字符串/XML 属性里写英文时用单引号 `'…'`，别用直引号。**
- **未做（明确留单）**：第 3 批（恩典，含议事单 UI）／第 4 批（赐婚，原生 patch）／第 6 批（军团协同，原生 patch：反射取真实签名时**该类型未找到**，需换命名空间候选或改用法，属"必须实机在场"的一类）／第 7 批（角逐人情账引擎链 ＋ 劝退 UI）。入口见 `docs/reviews/自主批次续报-2026-10-02.md` §三。

---
## [Unreleased] - 2026-10-02（三十）（**读档自检行**：让"挂机 15 分钟"的最小实测能直接出结论）

- **动机**：用户问"是不是开游戏、读老档、挂机 15 分钟出 log 就行" ⇒ 最小实测最该验的是**"哪个构建 ＋ 开关状态 ＋ 账本读回"三件事**，而它们不依赖任何事件发生。
- **做法**：在 `RoundtableBehavior` 的**读档账本恢复点**（`ledgerRecords += …` 之后）加一行 `[自检]`：
  `[自检] 两案账本：人情 N 条 / 背盟 N 条 / 君恩 N 条｜私盟与派系深化=开/关｜详细日志=开/关｜MOD=开/关`
  用 `LogError` ⇒ **不受「详细日志」开关控制，永远可见**。
- **验证**：重建 0 警告 0 错误；七道门禁全 PASS；测试 82 项（78/4/0）。
- ⚠️ **部署受阻（登记）**：执行部署时 `Modules\CalradiaRoundtable\bin\…\CalradiaRoundtable.dll` **正被另一进程占用** ⇒ 判定**游戏正在运行**，本次复制失败。**待用户关闭游戏后重跑部署**（`deploy` 门禁目前按"文件清单/大小"比较，未捕获"内容是否为本构建" ⇒ 已在下一批的加固清单里）。
- **未做**：第 3 批（恩典）／第 4 批（赐婚）／第 6 批（军团协同）／第 7 批（角逐人情账＋劝退）—— 见 `docs/reviews/自主批次续报-2026-10-02.md` §三。

---
## [Unreleased] - 2026-10-02（三十一）（**第 7 批（引擎侧）**：角逐人情账 —— 让位记账 ＋ 清账）

- **依据**：案二 §七 记账事件①②（让位／应邀退出）＋"让位是改变封地归属的重人情"；用户 2026-10-02"继续第七批"。
- **新增**：
  - `FavorLedger.Settle(ledger, creditor, debtor, today)`：**清账**（只销**窗口内**、**同方向**的一笔；销不到返回 false）；
  - `RoundtableEngine.NoteYield(state, beneficiary, yielder)`：让位记账的**唯一入口** —— ① 让位者**本就欠**受益人 ⇒ `Settle` 抵一笔（日志写"清账一笔"）；② 否则 ⇒ `RecordFavor` 记 +1（日志写"记 +1（受益人欠让位者一次）"）；
  - 接线：`FiefAuctionEngine.Auction.ResolveContest` 的**同派让位**与**关系型让位**两处。
- **口径（刻意留痕）**：
  - **付费收买不记人情**（`fief_withdraw_buyout` 那支不动）—— 钱账两清，记了就重复计价；
  - **"应邀退出"（玩家劝退）**属**第 7 批·UI 侧**，与劝退界面一起做（本期只做让位这条引擎链）；
  - 开关关闭 ⇒ 不记账（**关态逐字同旧**）。
- **验证**：全量重建 0 警告 0 错误；七道门禁（见上）；新增 4 项 `FavorSettleTests`（方向正确／只销一笔／出窗不销／与 `RecordFavor` 互逆）。
- **过程留痕（两条命令解析教训）**：① 中文与 C# 混写进**内联单引号数组**会被 PowerShell 解析器截断 ⇒ **一律改写插入文件**（`_ins*.txt`）再由短命令拼接；② 命令里出现 **cmd 变量风格的占位符**（百分号包起来的写法）会让整条命令被当批处理执行 ⇒ 占位符改用字符码构造，或**直接写成最终文本**。
  **加固**：拼接脚本新增**大括号平衡自检**（写盘前比较 `{`/`}` 差额，不平衡即放弃写盘、不留半成品）—— 上一轮曾因插错位置把类提前闭合。

---
## [Unreleased] - 2026-10-03（三十二）（**实机取证后的两处调优**：盟约档解钳 ＋ 破盟性格钳位）

- **依据**：2026-10-02 夜实机日志（21,594 行）＋ 用户 2026-10-03 裁决（"搞"／"加强性格钳位"）。
- **① 关系层移到钳位之外**（`DefenseRequestEngine.ReliefWillingnessScale`）：实机显示 `意愿 ×1.20`（同派）7 次、`意愿 ×1.50`（盟约）**0 次** —— 关系层被 `ClampWillingness` 上限吃掉。治法：`Clamp(性格核 × 立场) × 关系层`：钳位只管前两层的"性情区间"，**关系加成不受钳**。
- **② AI 破盟加"性格钳位"**（`TryBreakPacts`）：实机一晚 **85 次破盟** ⇒ 密度过高。治法：**名节之士（荣誉主导，严格最高档）不撕约** —— **两侧都是 ⇒ 该盟不撕**（`Log` 留痕"宁可忍着"）；**仅一侧是 ⇒ 由不重诺的那一侧动手**；非名节画像之间照旧"欠债方掀桌子／强势方先动手"。判据复用 `PactTaint.IsHonorDominant`（与"名节之士拒签污点者"同一套）。
- **验证**：全量重建 0 警告 0 错误；七道门禁（见上）。
- **过程留痕（拼接三件套已固化 + 一条新教训）**：① 多行精确替换在含中文/注释的段上**两次失配** ⇒ 改用**行区间/片段截取**（ASCII 锚点定位、不在命令里重打中文）；② **`{`/`}` 差额护栏**（不平衡即放弃写盘）；③ **提交前 ASCII 标记自检**。
  ⚠️ **新教训**：校验词**用中文全句**会误判（本次 `名节之士不会撕毁盟约` 未命中，而实际文本是 `名节之士（荣誉主导）不会撕毁盟约` ⇒ 误以为"没插上"、又插了一遍 ⇒ **重复变量 CS0128**）⇒ **校验标记一律用 ASCII 片段**（如 `if (honorA && honorB)`）。重复块已按结构定位删除（括号平衡 0）。

---
## [Unreleased] - 2026-10-03（三十三）（**第 3 批：恩典 —— 引擎 ＋ 恩典屏（可玩第一版）**）

- **依据**：《王恩与皇室赐婚》§四 机制一（恩典三选项 赏·平·罚）＋ 用户 2026-10-03"开始恩典"；数值**全部取自草稿**（见 `docs/design/三块UI装配方案-2026-10-03.md` §七）。
- **新增**：
  - `Core/GraceEngine.cs`：**赦免**（影响力 150 ＋ 2000×不忠值 ⇒ 不忠清零走 `StateManager.ReduceDisloyalty`、关系 +10、君恩 +1）／**赏金**（君主金库→族长、关系按金额线性封顶 +10、君恩 +1）／君恩查询与可行性判据（含置灰理由）；赏金关系收益＝把草稿端点 [1000,50000] **线性**映到 [+1,+10]（不自创曲线）。
  - `UI/GraceUI.cs`：**一屏装配**（每行 = 一家 × 一个档位，代价写右列；置灰行仍可点、点开给原因）——把草稿的"列表→选家→选档"三步**压成一屏**，落实用户"**三跳内完成**"（议事单 → 恩典屏 → 确认）。
  - 议事单：`PrivyCouncilUI` 新增议题「**恩典**」（**开态 ＋ 仅君主** 才出现）＋ `Route` 分发到 `GraceUI.Show`。
  - 本地化：新增 **22 个键**（CN/EN 字典 ＋ CN/EN XML 各 22 条）。
- **本版置灰（下一版接）**：**赏·封地 / 夺·封地**（需原生封地划拨链路）、**赏·物品**（需库存选件屏）、**夺·资金**（草稿未给前置与数值 ⇒ 按"不发明数字"纪律暂缓）。
- **验证**：重建 0 错误（1 警告：见下）；七道门禁 PASS；测试 86 项（82/4/0）；已部署。
- **已知小瑕疵（登记）**：`GraceUI` 与两处文档有 1 条编译警告（未使用变量/字段级），下一批顺手清；另：本地化首轮因 PowerShell **嵌套数组拍平**只插进 1 键，已改用**文件表**（`_gracekeys.txt`）重插并逐文件打印条数。

---
## [Unreleased] - 2026-10-03（三十四）（**第 6 批：军团协同（盟约双方消耗 ×0.5）**）

- **依据**：案二 §九 军事项（"盟约双方军团消耗 ×0.5"）。
- **签名来源（关键）**：**离线反射读出**（上一轮"类型未找到"是因为按旧命名空间猜）——
  真实签名 `DefaultArmyManagementCalculationModel.CalculatePartyInfluenceCost(MobileParty armyLeaderParty, MobileParty party)`；
  另有 `CalculateTotalInfluenceCost(Army, float)`、`GetCohesionBoostInfluenceCost(Army, int)` 备选。
- **新增**：`HarmonyPatches/ArmyPactCostPatch.cs` —— **Postfix**（绝不重写原体）：两人所属家族**互有私盟**（且同王国）⇒ 影响力消耗 **×0.5**（`PactCostFactor`），并写一行 `[军团协同] …` 日志。
- **三条安全护栏**：① 只加 Postfix；② **开关关闭 ⇒ 首行即返回**（关态＝原版行为）；③ 全程 `try/catch`，任何失败都不影响军团管理。
- **⚠️ 实机判据**：若始终看不到 `[军团协同]` 行，说明运行期模型被别的 MOD 覆盖 ⇒ 改打接口 `ArmyManagementCalculationModel`（已写在文件注释里）。
- **验证**：重建 0 错误（1 警告）；七道门禁 PASS；测试 86 项（82/4/0）；已部署。
- **遗留（下一批）**：`PactCostFactor` 未进 `[M]` 门禁（与那 1 条编译警告一起清）；**劝退屏**插入点已探明（`FiefContestUI` 的 `TryShow/TryShowBackroom/OnConfirm` ＋ Id 前缀 `accept:`/`buy:` ⇒ 加 `dismiss:`）。

---
## [Unreleased] - 2026-10-03（三十五）（**第 7 批 UI 侧：劝退** —— 角逐桌上一键请对手让路）

- **依据**：案二 §七 记账事件②"应邀退出"；用户"三跳以内"愿景。
- **做法（比预案更好）**：**不另开一屏** —— `dismiss:<clanId>` 行**直接嵌进角逐屏的选项列表**（`FiefContestUI.Show` 的 items），勾选＋确认即生效 ⇒ **总跳数仍是 3**。
- **同意判据（零自创数字）**：**同派** 或 **关系 ≥ 既有 `YieldRelation`(30)** ⇒ 免费答应；否则若影响力 ≥ 该家既有 `BuyoutPrice` ⇒ **付费买退**（付费不记人情）；付不起 ⇒ 婉拒并留痕（不扣费、不改状态）。
- **记账**：复用第 7 批引擎侧 `RoundtableEngine.NoteYield`（欠 ⇒ 清账一笔；否则 ⇒ 记 +1）。日志 `[劝退] … ⇒ 该家退出本次角逐`。
- **文案**：全走 `Localizer.Pick(zh, en)` ⇒ **零新增键**。
- **验证**：重建 0 错误（1 警告）；code 门禁 `dead-private=0 dead-save=0 dead-key=0`；已部署。
- **两案流水线现状**：**只剩"赐婚"未开工**（原生婚姻 patch ＋ `MarriageOfferCampaignBehavior` 抢亲行为，需实机在场确认）。

---
## [Unreleased] - 2026-10-03（三十六）（**第 4 批：皇室赐婚** —— 两入口一套引擎）

- **依据**：《王恩与皇室赐婚》§六；数值全取草稿（嫁女 关系 +20／君恩 +2，门槛与君主关系 ≥ 0；撮合 两家 +15／君主与两家各 +5、各记君恩 +1，门槛两家关系 ≥ −30（用户 2026-10-03 订正，原 −10））。
- **婚姻唯一出口**：`MarriageAction.Apply(Hero, Hero, bool)` —— **离线反射核实签名**（与草稿"P0 求证后定为唯一出口"一致）。
- **执行原子性**（草稿点名的最大冲突面＝原生自动婚姻抢亲）：执行前一刻复核**存活／未婚／适龄**；复核不过 ⇒ **不执行并留痕**（`[赐婚] …复核未过…`），绝不半途。
- **新增**：`Core/MatchmakingEngine.cs` ＋ `UI/RoyalMarriageUI.cs`（一屏两档：`嫁女:` / `撮合:` 行，置灰可点给理由）＋ 议事单「赐婚」项（开态＋仅君主）⇒ **三跳**（议事单 → 赐婚屏 → 确认）；文案走 `Localizer.Pick` ⇒ 零新增键。

## [Unreleased] - 2026-10-03（三十七）（**AI 君主对称做媒** ＋ 撮合门槛订正）

- **三级判据（用户口径：实力 → 关系 → 性格，全过才撮合）**：
  ① **实力**：用原生 `Clan.Tier`（不自造权重）——**Δ≤1 ＝近似搭配**｜**Δ≥3 ＝大配小**｜**Δ=2 ＝中间态 ⇒ pass**；
  ② **关系** ≥ 撮合门槛；③ **性格**："不硬凑对立"（荣誉主导 × 算计主导 ⇒ pass）。
- **节奏**：每国 **90 天 ≤1 次**（草稿 §六）；本版用**进程内日期表**（不新增存档字段；读档重置最坏多做一次媒）。
- **红线 8**：**玩家所在的国不代决**（AI 向玩家求配必须弹确认——本期只跑 AI 之间）。
- **门槛订正**：`BrokerMinRelation` **−10 → −30**（用户 2026-10-03），玩家屏与 AI 判据**共用同一常量** ⇒ 一处改、两处生效。

## [Unreleased] - 2026-10-03（三十八）（**收尾**：0 警告 ＋ 门禁补登 ＋ 桌面清理）

- **修掉唯一一条警告**：`PrivyCouncilUI` 的**两处路由分支错位**（我插入 `case "marriage"` / `case "grace"` 时插进了 `case "defense":` 与它自己的函数体之间，把该 case 拆开 ⇒ `CS0162 不可达代码`）⇒ 已重建该段；**重建后 0 错误 0 警告**。
- **`[M]` 门禁 +18 常量**：赐婚（`AdultAge`／`DowryRelationGain`／`DowryRoyalFavor`／`BrokerRelationGain`／`BrokerRulerRelationGain`／`BrokerRoyalFavor`／`AutoMatchIntervalDays`／`TierNearGap`／`TierWideGap`）、恩典（`PardonInfluenceCost`／`PardonGoldPerDisloyalty`／`PardonRelationGain`／`RewardGoldMin`／`RewardGoldMax`／`RewardGoldRelationCap`／`RewardGoldTier`／`RoyalFavorPerGrace`）、军团 patch（`PactCostFactor`）⇒ 这批数值**全部进闸**（`violations=0`）。
- **桌面清理**：临时拼接文本 **13 个已删**（`_ins*`／`_fix*`／`_gracekeys.txt`）；本机工具脚本（`_rts_*.ps1` 等）**保留不动**。
- ⚠️ **本批只在本地提交、未推 git**：按用户 2026-10-03 指示"先实测 → 有问题修完再回填 → 最后一起推"。

---
## [Unreleased] - 2026-10-03（三十九）（**UI 逻辑重构：三层操作流** ＋ 放空纪律）

- **依据**：用户 2026-10-03 逐字口径 —— "**每个档位的菜单里只有三个选项，从三选项进入不同的二级菜单，二级确认后是三级最终条件确认，流程结束**"，并已确认我画的**操作逻辑图**（"对了"）。
- **两屏重构**（`GraceUI` / `RoyalMarriageUI`）：**议事单 → L1 主菜单 → L2 选对象 → L3 最终条件确认 ⇒ 执行结束**；
  - 恩典 L1＝**赦免／赏赐**；L2＝选对象（右列写**该家在该档下的真实代价**）；L3＝赦免为单行"就这样办"、赏赐为**额度档位**（1000/5000/10000/20000/50000，全部落在草稿区间内）选中即执行；
  - 赐婚 L1＝**嫁女／撮合**；L2＝目标家列表／**候选配对**（一行＝一对）；L3＝列出新娘新郎（或两家新人）后确认。
- **放空纪律（用户原话："现在如果没确定具体做什么就不做，放空"）**：**褫夺**、**赏·封地／赏·物品**、赐婚第 3 项 **本版一律不出现**（不占位、不置灰）；口径定妥后再加。
- **键名残留一并消灭**：新屏文案**全部改走 `Localizer.Pick(中, 英)`** ⇒ 不再依赖字典键（此前截图里 `grace_confirm` 与 3 个 `match_reason_*` 会显示键名，这条路径已彻底移除）。
- **军团日志节流**：`ArmyPactCostPatch` 的日志改为**每对家族每天一行**（该模型会被 UI 循环反复调用；上一轮实测刷了 1111 行）。
- **验证**：重建 **0 错误 0 警告**；七道门禁 PASS；测试 86 项（82/4/0）；已部署（见下 DLL）。
- **本批已推 git**（承接本地 `0fd5452` 与其前的收尾提交）。

---
## [Unreleased] - 2026-10-03（四十）（**修正：恩典恢复 3×3 —— 褫夺上线（资金档）**）

- **用户纠正**："变更案不是已经定好了 3×3，怎么到你这君主变成 2 了，不应该是赦免一个选项、赏赐一个选项、褫夺一个选项么？"
  ⇒ **我误读了**：把"**载体**（封地/物品）没实现"当成了"**档位**没定"，按"没定就不做"把**褫夺整条**从一级菜单删了。二者不是一回事。
- **修正**：一级菜单**恢复恒三选项**（赦免＝平／赏赐＝赏／褫夺＝罚，依据《王恩与皇室赐婚》§三 表行 1）；三层结构不变；
  并把"每屏恒三选项"贯彻到最后一层 —— **L3 额度收成三档（1000／10000／50000）**（原五档）。
- **褫夺上线（资金档）**：前置 **不忠 ≥ 5**；效果 = 君主收没该家资金 ＋ **关系 −20 ／ 不忠 +3（记恨，`AddDisloyalty`，键 `violation_royal_forfeiture`）／ 君恩 −2**。
- ⚠️ **口径借用登记**：草稿 §四 只给了「褫夺·**封地**」一整行（上述数值即它那行）；**资金档沿用同一罚则**（§三 的 Amount 注释只写"罚金/装备夺 −1"，未给前提与幅度）⇒ 你补一行即可替换（三值已单列常量）。
- **仍未出现**（口径/实现未定，按放空纪律**不占位**）：赏·封地／赏·物品／褫夺·封地／褫夺·物品 —— 待**原生封地划拨链路**与**库存选件屏**。
- **门禁**：`[M]` +3 常量（褫夺三值）。**验证**：重建 0 警告 0 错误；门禁 PASS；测试 86 项（82/4/0）；已部署。
- **踩坑留痕**：`StateManager.AddDisloyalty` 的第二参是 **`string clanId`**（不是 `Clan`）、末参是 `params string[]`（不该显式传 `null`）—— 我按 `ReduceDisloyalty` 的形参猜错了。**教训：同名前缀的一对方法，签名未必镜像；调用前先 grep 既有正确调用点照抄。**

---
## [Unreleased] - 2026-10-03（四十一）（**案一·恩典完整版**：三档 × 三载体全通 ＋ 频控 ＋ AI 恩典 ＋ 君恩两个消费点）

- **载体补全（此前"功能不完整"的主体）**，数值**逐字取自案一 §四表**：
  - 赏赐：**资金**（1000~50000 三档）／**封地**（王室自有 ≥3 且赏出后余 ≥2；`ChangeOwnerOfSettlementAction.ApplyByDefault` 原生划拨；关系 +20、君恩 +2）／**物品**（库存选件；关系 +f(基价) 封顶 +5、君恩 +1）；
  - 褫夺：**罚金**（不忠 ≥3；金库 **25%**；关系 −10、不忠 +1、君恩 −1）／**封地**（不忠 ≥5；收回**最值钱**一座归王室；关系 −20、不忠 +3、君恩 −2）／**装备**（不忠 ≥3；缴其**最贵 1 件**并清槽；关系 −8、不忠 +1、君恩 −1）。
  - ⚠️ **删除自造口径**：旧版"褫夺·资金 自选 1000~50000"是我早先自造的（案里"夺"只有上述三档）——已删，改为罚金档。
- **频控（§四.3）**：新增 `Models/GraceRecord`（**存档号段 8**，`KingdomState.Graces` ＋ 快照 `SaveableProperty(8)`）＋ `Core/GraceCooldown` 纯函数：**同对象同选项 180 天**、**赏金每周 ≤1**、**物品封顶 +5**；窗口外惰性清理。
- **君恩两个消费点（§五）**：① `DraftGenerator.BuildClanSupport` 支持度 ×(1＋君恩×2%)（负则反向）；② `TallyFactionVote` 中**君恩 ≥2 的成员家族不随本派反对**（从反对权重里扣其影响力，扣到 0 则该派按弃权计），逐条留痕 `[派系表态·君恩]`。
- **AI 君主的恩典（§四要点4/§十一③）**：`GraceEngine.TryAutoGrace` 挂每日 tick —— **勇武＋算计占优 ⇒ 罚**／**荣誉＋仁慈占优 ⇒ 赦**／**均衡 ⇒ 赏**（分流档位由我拍、已登记）；**每国每 7 天 ≤1 次**；逐条播报。
- **播报（§九）**：每次恩典一条 `RoundtableDiagnostics.Notify`（`[王恩] …`）＋ 既有 `[恩典]` 日志；UI 四层（档 → 载体 → 对象 → 最终确认），每层灰行写原因（含频控）。
- **门禁**：`[M]` +16 常量（载体全量，取案一原值当 Min/Max）。**测试**：新增 `GraceLayerTests`（频控 8 项 ＋ 君恩 2 组）。
- **踩坑留痕（三条）**：① `Clan.Fiefs` 的元素是 **`Town`**、要 `.Settlement` 壳，**`Prosperity` 也在 `Town` 上**（仓内 `ClanFoundationEngine.Propose.cs:239` 早有 ⚠️ 注，我没先查）；② PowerShell **`$K` 与 `$k` 是同一变量**（大小写不敏感）⇒ 列表与下标撞车；③ here-string 是 `\n`、源码是 `\r\n` ⇒ 匹配前必须先归一化。

---
## [Unreleased] - 2026-10-03（四十二）（**案一·赐婚补全**：意愿与被拒 ＋ AI 求配弹框 ＋ 成婚钩子 ＋ 做媒和解）

- **① 婚配意愿（§六）**：新增纯函数 `Core/MatchWillingness`（`意愿 = 基础值 ＋ f(两家关系) ＋ g(年龄匹配) − h(家族等级差) ＋ k(与君主关系)`；**系数案里未给 ⇒ 本版拍定并登记**）；
  **不过 ⇒ 被拒**：关系 −2（面子）＋ 留痕 `婉拒`，婚事不办、不占账。嫁女门套在 `Dowry`（f＝两家关系、k＝0 不重复计），
  撮合门套在 `Broker`（**两家各自**的意愿都要过，任一方不过即成不了）。
- **② AI 向玩家家族求配 ⇒ 弹确认框（§六 · 红线 8）**：新增 `TryAskPlayerClan` ＋ `UI/RoyalMarriageAsk`（走 `M2ChoiceScreen` 排队弹屏，tick 里调用安全）；
  **原来那一行 `if (kingdom == Clan.PlayerClan?.Kingdom) return;` 把"求配"整条挡掉了**（旧注释也写着"本期先不做"）——现改为：玩家当君主才直接返回，玩家当**臣属**时 AI 可献女求配，**应允/婉拒由玩家拍板**（婉拒 关系 −2）。频率与 AI 做媒同源（每国每 90 天 ≤1），不骚扰。
- **③ 成婚钩子（§六"抢亲冲突面"）**：新增 `HarmonyPatches/MarriageRecordPatch` —— **只挂 `MarriageAction.Apply` 的 Postfix**，
  且**签名不猜**（用 `object[] __args` 取参，故本机版本参数名不可考也不影响）；登记表在 `MatchmakingEngine.PlannedPairs`：
  **本府作媒 ⇒ `[赐婚·成婚]` 销账**；**登记过的人被别人娶走 ⇒ `[赐婚·抢先]` 留痕**（求配 ≠ 抢亲：我们不抢，但要让玩家查得出"人为什么没娶上"）。全程 try/catch。
- **④ 做媒促成派系敌对缓解（§六 ＋ 案二 §十）**：`RoundtableEngine.EaseHostileFactions` —— 敌对两派做媒成功后，
  把**差距最大的那一轴**各挪一步（双方各 ±1，只朝对方走，不越原有档位）⇒ **距离 −2**，`[赐婚·和解]` 留痕。**零新字段**（只用既有三轴）。
  一并**删掉**了 `Broker` 里那条"机制七尚未实施、只留接口位"的注释。
- **门禁**：`[M]` +8（意愿系数，`RefusalRelationPenalty` 锁死 2 ＝ 案一原值）。**测试**：新增 `MatchWillingnessTests`（7 项，含"0 分算愿意"与上下限封顶）。
- **踩坑留痕**：`MatchmakingEngine.cs` 没有 `using System;`（旧代码没直接用 `Math`）——新代码一用就编译错；**跨文件搬公式前先看该文件的 using**。

---
## [Unreleased] - 2026-10-03（四十三）（**案二·角逐与劝退补齐**：盟友置顶 ＋ 敌对不让 ＋ 劝退判据 ＋ AI 请让弹框）

- **① 盟友候选置顶（§四）**：协防的"可出兵家族"排序改为 **私盟 > 同派 > 其余**，组内仍按可出兵数降序（原来只看兵数 ⇒ 盟友可能排在同派之后）。
- **② 敌对派系不让（§十）**：桌下让位规则链插入第三类"不让" —— 与"死对头"同性质但更公共：**阵营对着干 ⇒ 不搞桌下交易**，留痕 `分属**敌对派系** ⇒ 不让`。
- **③ 劝退判据补齐（§七）**：原来只看"同派 或 关系 ≥30"，现按草稿 **账值 ＋ 关系 ＋ 城池估值 vs 自身出价** ——
  新增共享判据 `FiefDismissUI.WouldYield`（**三处调用点共用一份口径**：展示行／列表行／真正执行 ⇒ 界面说的与落地的一致）：
  · **账值**：他本就欠你（`FavorLedger.FavorBetween`）⇒ 这一让是还账，免费；· **私盟／同派**：免费；
  · **关系 ＋ 估值**：**穷地**（≤ `CheapFiefValue` 4000 繁荣度）讲人情就能让，**好地须谈钱**；· **出价**：`YieldPrice` 按估值放大（封顶 ×2）。
- **④ AI 主动退出的"请求—确认"流（§七 · 红线 8）**：对方（荣誉型、关系够好）愿**免费让位给你**时不再自动生效 ——
  这要**记你一笔人情**（花的是玩家的信用）⇒ 新增 `UI/FiefYieldAsk` 弹框：**接受（记债、他退出）／谢绝（继续角逐）**；
  接受后走 `FiefAuctionEngine.ApplyYieldAccepted`（二次调用安全）。面板写明：人情 720 天窗口内可被讨还。
- **门禁**：`[M]` +2（`CheapFiefValue`／`MaxYieldPriceRatio`）。
- **踩坑留痕（三条，这次踩得很齐）**：① `[IO.File]::ReadAllLines` 返回**定长数组**（不是 List）⇒ `Insert` 全部静默失败，那 7 行"敌对不让"根本没落盘（我打的"✓"是假的：**返回码没检查**）；② 同一位置**顺序 Insert 会把整块倒序**（FiefDismissUI 语法炸 31 错）⇒ 必须 `InsertRange` 或倒序插入；③ **锚点撞多处**：同一句文案在 `Show`／`BuildItems`／`ApplyOne` 各有一份 ⇒ `Contains` 命中第一处、改错方法；**改多义锚点前先数命中数**。

---
## [Unreleased] - 2026-10-03（四十四）（**补齐收尾**：军事权重 ＋ 玩家侧代价预告 ＋ 政治生态账目 ＋ 独立开关）

- **① 派系军事权重（案二 §九）**：`FactionVote.MilStanceFactor`（主战 ×1.2／主和 ×0.8／中庸 ×1.0）＋ `RoundtableEngine.MilitaryStanceBoost`（按**派系影响力加权**合成一个系数）⇒ 乘进 AI 选目标打分（`GetResolutionTargetBoost`，与政体系数同层）。开关关闭或无效派系 ⇒ 恒 1.0。
- **② 玩家君主侧"代价预告"（案二 §八 红线 8）**：立族动议**裁决屏底部**追加 `【派系表态】` 逐派读数 ＋ **强推代价警告**（反对派影响力占优时写明"你可以强推，但反对派系的 N 家会各记不忠 +X"）。AI 侧仍是"谨慎搁置／强硬照推"，玩家侧一律**可强推但要先看账**。
- **③ 政治生态页"账与污点"（案一 §九 ＋ 案二 §十二）**：`PoliticalEcologyUI.LedgerSummary` —— 一屏读出 **君恩（我受）／人情（他欠我·我欠他）／背盟污点（含门槛与费用后果）／敌对派系（含距离）**。
- **④ 协防意愿读数（案二 §十二）**：意愿行开态追加 `（关系层 ×K）`（盟约 1.50／同派 1.20／敌对 0.00 一眼可见）；**关态不追加 ⇒ 逐字同旧**。
- **⑤ 派系距离 3 日缓存（案二 §十）**：`FactionRelations.DistanceCached`（**只给显示用**）；**敌对判定仍走实时**——否则做媒和解改完立场，玩家要等 3 天才看见。
- **⑥ 案一独立开关（案一 §十）**：新增 `RoyalFavorEnabled`（默认关）＋ 中英各 2 个本地化键；`GraceEngine.Enabled`／`MatchmakingEngine.Enabled` 改为 **两开关取 OR**（案一那套挂它、案二那套仍挂原开关）。
- **门禁**：`[M]` +2（军事权重）。**踩坑留痕**：UI 命名空间下 `Settings.X` 解析不到（要写全限定名 `CalradiaRoundtable.Core.Settings.X`）—— `Settings` 是 `CalradiaRoundtable.Core.Settings`，只在 Core 内部才好简写。

---
## [Unreleased] - 2026-10-03（四十五）（**AI 皇室嫁女上线** —— 用户 2026-10-03 拍板四条）

- **开**：`MatchmakingEngine.TryAutoDowry`（挂 `StateManager.DailyUpdate` 的每日 tick，与 AI 做媒同处），完成案一 §六最后一块"AI 按政治需要嫁女拉拢"。
- **四条口径（用户原话落地）**：
  1. **频率 ≈ 2 年一次**：`AiDowryIntervalDays = 720`（每国 ≤1 次；表 `LastAutoDowry`，与 `LastAutoMatch` 同为会话级）；
  2. **先出嫁老的，再出嫁小的**：`RoyalBridesByAge` 按**年龄降序**取人（不是按政治价值挑人）；
  3. **30 岁前必须出嫁**：`AiDowryUrgentAge = 28`（软线 ⇒ **不再等窗口**）／`AiDowryHardAge = 30`（硬线 ⇒ 日志明写"已破 30 岁硬线，当天赶办"）；
  4. **40 岁及以上不参与**：`AiDowryMaxAge = 40`（"四十岁以上"按 **≥40** 取，宁严不宽 ⇒ 参与区间 **18 ≤ 岁 < 40**）。
- **选女婿家（我拍、已登记）**：**高影响力 ＋ 关系冷 ＋ 君恩少 ＋ 门当户对** 加权 —— "拉拢最该拉的那一家"。被拒走 `Dowry` 的婉拒分支（关系 −2、留痕）；**非急件**记窗口免得天天试，**急件不记** ⇒ 次日继续（可换一家）。
- **红线 8 双保险**：**玩家当君主** ⇒ 不代决（他自己在赐婚 UI 里定）；**玩家是臣属** ⇒ 不直嫁，走既有的**求配弹框**（`TryAskPlayerClan` ＋ `UI.RoyalMarriageAsk`，同源 `Dowry`）。
- **门禁**：`[M]` +4（四条口径锁死：720／28／30／40）。**测试**：新增 `AiDowryBandTests`（年龄带 7 项 ＋ 急件线 5 项 ＋ 两条常量断言）⇒ **125 项：121 过／4 跳过／0 挂**。
- **实测清单已同步**：`docs/reviews/两案完整版实测清单-2026-10-03.md` 的"君主行"加上 AI 嫁女判据行、"未做"清单移出该项、"口径登记"补两行。

---
## [Unreleased] - 2026-10-03（四十六）（**AI 动作频控持久化** —— 用户："这个需要持久化"）

- **问题**：AI 嫁女（约 2 年一次）与 AI 做媒（90 天一次）的频控原先放在**会话级静态字典**里 ⇒ **读档即重置**，反复读档就能刷穿"2 年一次"。
- **修法**：新增 **存档号段 9** —— `Models/AiActionRecord`（`KingdomId` / `Action` / `Day`，**同一 (国, 动作) 只留一行**，执行时覆盖）＋
  `Core/AiActionLedger`（**纯函数**：`IsDue` / `Note` / `LastDay` / `Prune`，可单测）＋ 快照 `SaveableProperty(9)` ＋ `KingdomState.AiActions` ＋
  `RoundtableBehavior` 存/读各一行 ＋ definer（**class 17** ＋ `List<AiActionRecord>` 容器）。
- **接线**：`MatchmakingEngine` 的 6 处用法全部改写（AI 嫁女窗口、AI 做媒窗口、向玩家求配窗口、3 处写入），并**删除两个旧静态字典**（不留两份实现）。
  **AI 求配与 AI 做媒仍共用 `matchmake` 键** ⇒ 口径不变（一国 90 天 ≤1 次）。
- **老档兼容**：读出为空 ⇒ 无记录 ⇒ **第一个动作即刻可办**，其后再计时（不锁死、不报错）；表大小恒定 ≤ 国家数 × 2。
- **门禁/测试**：save 门禁复跑 **PASS**（class 17 ＋ 容器已注册）；新增 `AiActionLedgerTests`（8 项：无记录即到期／界内拦／**恰好到期放行**／国与动作互相隔离／覆盖不新增行／缺记录返回 −1／清空行／null 容忍）⇒ **133 项：129 过／4 跳过／0 挂**。
- **实测清单同步**：AI 嫁女那一行由"频控为会话级"改记为"**已持久化（号段 9）**"。

---
## [Unreleased] - 2026-10-03（四十七）（**文档回填** —— 用户点名核查后补齐三处 + 一处结案）

- **用户提问**："文档回填做完没？" ⇒ 核查后如实报告：**CHANGELOG／README 索引／完整版实测清单是补好的，但三处漏了、一处过期**，现已补齐：
  1. **两案变更案的「推进状态」表**（案一 §十六 / 案二 §十九）原先仍停在"⏳ 待讨论 / 未开工" ⇒ 改为 **①~④／①~⑥ 全部落地 ✅**（列明每格做了什么、指向 CHANGELOG（二十五）~（四十六）），并新增一行 **⑤/⑦「玩家实机实测 ⏳ 待你实测」**指向判据表与两个开关的位置；
  2. **`docs/core/项目报告.md`** 的「最新 DLL」行停在 `6435165`（623104 B）⇒ 更新为 **685,568 B / `F61529DB…`**（两案完整版 ＋ 频控持久化），并把上一版改记为"恩典恢复三选项"；
     顶部新增 **「本轮（2026-10-03 · 两案完整版）」** 摘要（十件事 ＋ 指向实测清单）；
  3. **`docs/reviews/自主批次交接-2026-10-02.md`** 通篇还在说"第 3~7 批未开工" ⇒ 顶部加 **⚠️ 已过期横幅**（指向完整版实测清单与 CHANGELOG），本文降级为过程记录。
  4. **结案**：项目报告里那条 **「`StanceBalance.MilitaryWeight` 实现与注释不符 · 待用户裁定」** 已标注 **✅ 2026-10-03 用户拍板方案 A（线性）并落地**（附最终口径与"已知差距用例已转正"）。
- **门禁**：`audit-docs` **PASS**（文档引用锚点全通）。

---
## [Unreleased] - 2026-10-03（四十八）（**可诊断性**：启动自报 ＋ 自检补两张新表；附"版本错位"排查实录）

- **用户提问**："你 DLL 部署了没有？我怎么感觉还是不对" ⇒ **核查结论：部署无误，是"版本错位"＋"没按下确认"**（不是漏部署）：
  1. 游戏日志实证加载的是我们的副本：`[13:44:10] Loading assembly: ..\..\Modules\CalradiaRoundtable\bin\Win64_Shipping_Client\CalradiaRoundtable.dll`；
  2. 该文件与构建产物**同哈希**（685568 B / `F61529DB…`），且**全盘只有这一个副本**（无工坊/第二模块争用）；DLL 内含 `AiActionRecord`／`AiActionLedger`／`FiefYieldAsk` 等**仅最新代码才有的标记**；
  3. 但 **02:20 那次用户打开的恩典屏是旧构建**（日志：`[恩典] 选择界面已打开：共 27 项`，且出现 `点击不可选项「… · 赏/夺封地」：本版暂未开放（下一版）` —— 那是**载体完成之前**的文案）；而 **13:43 那次**虽然加载了新 DLL，但日志里**只有"选中"没有"提交选择"** ⇒ 二级界面根本没被打开过。
- **新增 `启动自报`**（`RoundtableSubModule.OnSubModuleLoad`）：一行写明 **载入的 DLL 完整路径 ＋ 文件构建时间 ＋ 进程号** —— 以后"跑的是哪一份"一眼可见，不必再靠时间线推断。
- **`[自检]` 行补齐**：新增一行 **案一新表**（恩典流水条数 ＋ AI 动作频控条数 ＋ **王恩与皇室赐婚=开/关**）；上面那条"人情/背盟/君恩"文案**刻意不动**（实测清单里的判据原样有效）。
- **踩坑留痕**：我核查 DLL 内容时先用 UTF-8 搜中文串（如"AI 嫁女"）⇒ **假阴性**（.NET 字符串字面量以 **UTF-16** 存于 `#US` 堆）—— 查 DLL 里有没有某段文案，要么按 ASCII 符号名查，要么用 UTF-16 编码查。

---
## [Unreleased] - 2026-10-03（四十九）（**御前会议结构按用户口径重排**：一级恒四项 ＋ 恩典三项各走 L1-L2-L3 ＋ 既有议程下移）

- **用户口径（2026-10-03 · 三改定稿）**："君主身份下，点击对话召开御前会议，可选项列表里应该是**四个选项**，分别是**赦免、恩典、褫夺、议程**，
  赦免／恩典／褫夺三项用 **L1-L2-L3** 的页面逻辑，**把之前所做的所有的御前会议内容都放到议程里**。"
- **落位**：
  1. `PrivyCouncilUI.ShowAgenda` 重写为**一级四项**（`pardon` / `grace` / `seize` / `agenda`）；**非君主或关态 ⇒ 直接进议事单**（与旧版逐字一致，零回归）；
  2. 新增 `ShowAgendaList` ＝ **原一级列表整体下移为二级「议程」**（`BuildAgenda` 与 `Route` 的既有分支**一字未改**，只把「恩典」这一项摘出——它已升到一级）；
  3. `Route` 新增四分支：`pardon` → `GraceUI.ShowPardon`、`grace` → `ShowReward`、`seize` → `ShowSeize`、`agenda` → `ShowAgendaList`。
- **`GraceUI` 重写为"三入口 × L2-L3"**（旧的四层「档→载体→对象→确认」作废）：
  - **L2 ＝ 选对象**（封臣家族列表；右列＝真实读数；灰行写明原因含频控）；
  - **L3 ＝ 选方式**（**选中即执行**），每屏**正好三行**：
    · **赦免**：单行「就这样办」；· **恩典**：**资金（自定额度，同屏数字键盘 1000~50000）／封地（一座）／物品（库存选件）**；
    · **褫夺**：**罚金（金库 25%）／封地（最值钱一座）／装备（最贵一件）**。
  - 「物品」点进去是**库存选件清单**（**数据列表**，不是又一层选项）；每项都带关系增益与君恩读数，选中即送。
- **门禁/测试**：重建 **0 警告 0 错误**；七道门禁 **PASS**；测试 **133 项（129 过 / 4 跳过 / 0 挂）**；已部署。
- **踩坑留痕（复发）**：又把 **ASCII 双引号当中文引号**写进 C# 字符串（`进入"选方式"。`）⇒ 编译错；
  **教训**：中文行文里引号一律用 `「」`，别用 `"`；自查用"**紧贴中文的 ASCII 引号**"正则扫一遍（注意正则要覆盖"后随标点"的写法）。

---
## [Unreleased] - 2026-10-03（五十）（**恩典 ＝ 皇家私恩**：婚事移入恩典，议程摘掉赐婚，删旧两入口实现）

- **用户口径**："结婚相关的应该放在恩典啊，这个是皇家私人行为，又不是要开会过的事情"。
- **落位**：
  1. **`GraceUI.ShowReward` 升为"恩典 · 皇家私恩"的 L2 枢纽，恒三行**：**① 赏赐（资金／封地／物品）② 嫁女（皇室女入其家）③ 撮合（两家联姻）**；
     各自进 **L3 ＝ 选对象／选配对**（**选中即执行**；赏赐的资金用数字键盘、物品用库存清单 —— 数据/输入子步，不算一层选项）。
  2. **嫁女 L3**（新 `ShowDowryTargets`）：每行显示**将嫁哪位皇室女（含年龄）→ 哪位男丁**、关系 +20／君恩 +2；**先老后小**（永远先嫁最年长的可婚皇室女）；
     不满足门槛或被**意愿判负**的家**置灰**并写明"会婉拒（关系 −2）—— 不白费这家的人情"（意愿值直接上屏）。
  3. **撮合 L3**（新 `ShowBrokerPairs`）：**一行一对**，**只列两情相愿的配对**（两家意愿都 ≥0），按"两家意愿之和"降序 ⇒ 最该办的排第一页（上限 14 对）；卡片注明"敌对派系成婚还会促成派系回摆（距离 −2）"。
  4. **「议程」摘掉赐婚**（`PrivyCouncilUI.BuildAgenda` 删 10 行、`Route` 删 3 行）；**删除 `UI/RoyalMarriageUI.cs`** —— 旧的"两入口一套引擎"UI 已被"恩典 · 皇家私恩"取代，**同一件事不留两份实现**（`RoyalMarriageAsk` 的"求配弹框"独立保留）。
- **门禁/测试**：重建 **0 警告 0 错误**；七道门禁 **PASS**；已部署。**踩坑留痕**：删块时**范围少算 1 行**（把外层 `}` 吃掉 ⇒ 40 个语法错）—— 教训：**删块前先打印"块后第一行"，确认它正是你期待的收尾**（本次改为断言"第 N+1 行必须是外层 `}`"通过后才动手）。

---
## [Unreleased] - 2026-10-03（五十一）（**界面按用户逐张截图意见修**：说明瘦身 ＋ 褫夺三读数 ＋ 撮合改四步向导）

- **用户五条意见（逐条落地）**：
  1. **一级四项的右列改短**（"说明这个页面干嘛的"）：赦免＝**宽赦封臣**／恩典＝**赏赐封臣**／褫夺＝**惩处封臣**／议程＝**其余国是**（原来堆了半屏数字与清单）。
  2. **议程条目删掉说明**：标题去括注（重议国是／分配领地·申领领地／议协防／催办分封／议政体／待批动议），**右列一律清空**。
  3. **恩典枢纽同理**：三项标题去括注（赏赐／嫁女／撮合），右列改短（赏赐封臣／皇室女嫁给封臣／为两家封臣做媒）。
  4. **撮合改四步向导**（用户原话："先选 A 家族，然后选 A 家族的具体人物，再选 B 家族，再选 B 家族人物，选定人物确定就直接撮合"）：
     `① 选 A 家 → ② 选 A 家人物 → ③ 选 B 家 → ④ 选 B 家人物 ⇒ 选定即撮合`；第四步对**每个人**预算两家意愿并置灰不合者。
     引擎新增 **`MatchmakingEngine.BrokerWithHeroes`**（指定人物的撮合；意愿／成婚／关系／君恩／和解／日志**只此一份实现**），`Broker` 改为"替调用方挑人后委派"。
  5. **褫夺右列只要三个数**：**资金 ／ 封地 ／ 装备**（新增 `GraceEngine.WornGearCount` 数装备件数）；不忠与门槛改在灰行原因里说。
- 另外清掉 UI 文案里所有 `**`（界面上会原样显示星号）。
- **门禁/测试**：重建 0 警告 0 错误；七道门禁 PASS；测试 133 项；已部署。
- **踩坑留痕（本轮最重）**：**别再用 PowerShell 做大文本手术** —— 一连三次写坏文件（`PrivyCouncilUI` 整文件被写成空串、`GraceUI` 尾部断裂、`ReadAllLines` 定长数组）。
  **结论**：整文件用 `write_to_file` 重写、局部改动用 `replace_in_file`；PowerShell 只用于"读、算、编译、部署"。
  另：**同名临时文件的二次写入会 0 字节**（工具按路径去重）⇒ 每次换新文件名。

---
## [Unreleased] - 2026-10-03（五十二）（**嫁女三处修正**：补本地化键 ＋ 方向归位 ＋ 改"先 A 后 B"三步入导）

- **① 用户截图：灰行显示 `match_reason_relation`** —— 根因**不是"参数漏了"**，而是**这个键根本没进字典**（`Localizer.Get` 找不到 ⇒ 回退显示键名）。
  顺带发现 `match_reason_no_bride`／`match_reason_no_groom` **也都缺**（同一批漏登记）⇒ **三个键一次性补齐**（`Localizer.cs`／`Localizer.En.cs`／CNs／EN 四处）。
- **② 方向反了（用户实测）**："嫁女是皇室的人加入对方家族，不是对方家族加入皇室家族" —— 根因在 `Marry`：
  原生 `MarriageAction.Apply(first, second, …)` 是**第二参加入第一参**的家族，而旧调用把**皇室女放在第一参** ⇒ 变成对方男丁加入皇室。
  修法：`Marry` 内**按性别归位**（groom 在前、bride 在后）——**调用方怎么传都不会再反**（撮合同样受益）。
- **③ 嫁女复用撮合的结构（用户口径"先选 A，后选 B"）**：原"一屏列完所有 B 家"改成**三步向导**
  **① 选皇室女（A，按年龄降序＝先老后小）→ ② 选 B 家（右列＝两家关系＋可婚男丁数）→ ③ 选 B 家男丁（逐人意愿）⇒ 选定即嫁**。
  引擎侧：`Dowry` 改为"替调用方挑人后委派"，新增 **`DowryWithHeroes`**（指定人物；意愿门与旧实现**逐字同源**，方向仍由 `Marry` 归位）——同一件事**只留一份实现**。
- **踩坑留痕（复发）**：`bool ok = n > 0 && Can(…, out var why);` ⇒ 短路时不进 `out` ⇒ **CS0165**（这个坑今天第三次踩）——
  **规矩：凡 `A && B(out var x)` 的写法，`x` 必须先声明**。

---
## [Unreleased] - 2026-10-03（五十三）（**实测纠错：嫁女成功后皇室女没迁出** ⇒ `Marry` 补"显式迁家族"）

- **用户实测（附日志）**："嫁女成功，但是出嫁的皇室女还留在本家族，没有加入对方家族。"
  **日志证据**（`council_debug.log` L25748-25749）：`[赐婚·成婚] 乌赛伊尔 × "捷影"豁鲁真 完婚（本府作媒）` ＋ `[赐婚] 皇室嫁女：… 嫁入 巴努·吉勒德（乌赛伊尔）`
  ⇒ **婚姻本身成立**（成婚钩子触发、无 `Apply 失败` 行），问题**只在"没换家族"**（三步入导 ①②③ 也都跑通了）。
- **根因（反编译 `TaleWorlds.CampaignSystem.dll` 得到，非猜测）**：`MarriageAction.Apply(Hero firstHero, Hero secondHero, bool showNotification)` → `ApplyInternal`，
  内部确实有换家族链路：`MarriageModel.GetClanAfterMarriage` ＋ `MarriageAction.HandleClanChangeAfterMarriageForHero`
  —— 但对**统治家族（皇室）出身的成员会保留在原家族** ⇒ 与案一"**皇室女加入对方家**"的口径不符。
- **修法**：`Marry` 在 `Apply` 之后**补一次显式迁移**（入口与原生同款：`Hero.Clan` 的 setter 是 **public**，`HandleClanChangeAfterMarriageForHero` 内部用的就是它）：
  迁完留痕 `[赐婚] 迁家族：X A ⇒ B（原生对统治家族不搬，本府补齐）`；**族长不能迁出**（原生限制）⇒ 只留痕、婚事仍成立；全程 try/catch，迁移失败不影响婚姻。
  因 `Marry` 是**嫁女与撮合共用的唯一出口** ⇒ 两条线一起修正。
- **留痕（这次不是坑，是方法）**：**"界面报成功"不等于"生效"** —— 判定要用**日志里的原生钩子行**（`[赐婚·成婚]`）＋**现场事实**（她在哪个家族）；再用**反编译**（反射读 IL 的 `ResolveMember`）把原生行为查清，而不是靠猜参数名。

---
## [Unreleased] - 2026-10-03（五十四）（**"没成功"复盘**：跑的是旧程序集 ＋ 婚姻"假成功"两件事）

- **用户报"没成功"，读 log 定位到两件不同的事**（都要记）：
  1. **操作层**：新 DLL 于 **14:56:26** 部署到游戏目录，而用户的实测在 **14:59:41**，日志里**一条新代码的行都没有**（`迁家族` 命中 **0** 次）
     ⇒ **跑的是旧程序集** —— DLL 是**游戏启动时**载入内存的，跑着游戏替换文件**不生效**（这次部署本身是成功的：仓库/游戏两份逐位一致）。
     **规矩**：改完代码要让玩家实测，**必须"关游戏 → 部署 → 重开游戏"**；看日志判定"是否新版"的方法 = **找新版才有的那行**（本次是 `[赐婚·复核]`／`迁家族`）。
  2. **真 bug（借这次挑出来了）**：原生 `MarriageAction.Apply` 在 `IsCoupleSuitableForMarriage` 为假时**只 `Debug.Print` 一句就 return（不抛异常）**
     ⇒ 我的 `Apply` Postfix（成婚钩子）**假报"完婚"**，调用方照样记关系与君恩 ✗。
     证据：**14:53 与 14:59 同一对（乌赛伊尔 × 豁鲁真）被"完婚"两次** —— 婚姻状态根本没变。
- **修法**：`Marry` 改为**返回 bool**，**成功判据只有一个：配偶是否真的互指**（`bride.Spouse == groom && groom.Spouse == bride`）；
  每次婚配写一行 **`[赐婚·复核] 原生判定=…｜配偶互指=…｜A（家族） × B（家族）`**（下次谁在拦，日志里一眼看得出）；
  **复核不过 ⇒ 不搬家族、不记关系/君恩**，调用方（嫁女／撮合）如实返回失败。
- **两条通用教训**（已写进规矩）：① **"命令报成功"要核对"谁在什么时候读了它"** —— 部署成功 ≠ 生效；
  ② **"钩子触发" ≠ "业务成立"** —— 原生方法可能**静默返回**，判据要用**最终状态**（实体字段）而不是"我调过了"。

---
## [Unreleased] - 2026-10-03（五十五）（**嫁女方向最终定案：以"新郎婚前的家族"为接收方**）

- **实测日志（15:04:46）定案**：`[赐婚·复核] 原生判定=False｜配偶互指=True｜“捷影”豁鲁真（巴努·西尔桑） × 哈坎（巴努·西尔桑）`
  ⇒ 婚姻**成立**，但**新郎也被并进了皇室** ⇒ 两人同族 ⇒ 我"两家不同才迁"的判断**条件不成立、整段跳过** ✗。
- **根因（原生规则，双向证据）**：`MarriageAction.Apply` 的换家族规则是 **"统治家族不丢人、外人并入"** —— 皇室嫁女时它把**新郎拉进皇室**（与案一"皇室女加入对方家"正相反）。
- **最终口径**：以 **`groomClanBefore`（婚前的新郎家＝向导第二步选的那家）为唯一接收方** ⇒ **新娘迁进去、新郎放回去**（`[赐婚] 迁家族：…` / `[赐婚] 回迁新郎：…` 各留痕）；
  族长不可迁出（原生限制，只留痕）。判定取值时机也修正为**婚后不查**（婚后 `CanMarry` 必假，旧写法每次都打印 False、误导排查）。
- **部署验真（新规矩，已生效）**：不再用"大小/时间一致"当成功，而是**在游戏目录那份 DLL 里找本次新增的字符串标记**（本次：`回迁新郎`）✓。

---
## [Unreleased] - 2026-10-03（五十六）（**用户点破：出嫁的皇室女是"流浪者"** ⇒ 补"流浪者转职业"＋终态复核）

- **用户提示**："你是不是没注意到我出嫁的皇室女是流浪者？" ⇒ 一次点中要害。
- **15:11 日志证明"改家族"其实执行成功**：`[赐婚] 迁家族：“捷影”豁鲁真 巴努·西尔桑 ⇒ 巴努·吉勒德` ＋ `[赐婚] 回迁新郎：哈坎 … ⇒ 巴努·吉勒德`
  —— 但仍"看不到她入族" ⇒ 症结在**职业**：`Hero.IsWanderer`（＝`Occupation == Wanderer`）的人在**家族/家谱界面里不算成员**，光改 `Clan` 不显形。
- **修法**：`Marry` 收尾补两步 —— ① 新娘若是流浪者 ⇒ **`SetNewOccupation(Occupation.Lord)`**（原生"流浪者入族"同款，编译验证 API 存在）；
  ② 每次婚配写一行 **`[赐婚·终态] 新娘 X（家族 / 职业）｜新郎 Y（家族 / 职业）`** ⇒ 下次一句日志就能判定成败，不用再靠猜。
- **① 步（选皇室女）也把"（流浪者）"标出来**，避免玩家选到才发现性质不同。
- **又一课**：**"字段改了" ≠ "界面认了"** —— 判定要用**界面据以渲染的那个量**（此处是 `Occupation`），而不是我以为的那个（`Clan`）。

---
## [Unreleased] - 2026-10-03（五十七）（**流浪者入族的最后一步：先转职业、后迁家族** ＋ 迁完读回验证）

- **15:16:51 那条日志把因果钉死了**（她那次，五行俱全）：
  `[赐婚] 迁家族：“捷影”豁鲁真 巴努·西尔桑 ⇒ 巴努·吉勒德` → `（无报错）` → `由**流浪者**转为家族成员（Occupation=Lord）` → **`[赐婚·终态] 新娘 …（巴努·西尔桑 / Lord）`** ⇒
  **赋值打印成功、状态却没变** ⇒ `Hero.set_Clan` 对**仍是流浪者**的她是**静默无效**的（不抛异常）。
- **修法**：**顺序对调** —— **先 `SetNewOccupation(Occupation.Lord)`、再迁家族**（原先先迁后转 = 白改）。
  两条迁移日志同时加 **"读回"**（`（读回：{bride.Clan?.Name}）`）：**下次一句日志就能证明有没有生效**，不必再进游戏核对。
- **部署状态**：本次**未部署** —— `Copy-Item` 报"文件正由另一进程使用"（**游戏正开着**，日志 15:17:25 仍在写）。
  规矩重申：**关游戏 → 部署 → 重开游戏**；跑着游戏时部署**必然失败**，而失败会明确报出来（不再靠"大小一致"糊过去）。

---
## [Unreleased] - 2026-10-03（五十八）（**君主身份实机验收回填**：嫁女链条定案，褫夺待造条件）

- **用户验收**："这次成功了；除**褫夺**因关系原因没法测，其他**君主身份**可用功能都已**确认完毕**。"
- **回填位置**：`docs/reviews/两案完整版实测清单-2026-10-03.md` **新增 §六（实测结果表）**；`docs/core/项目报告.md` 新增"当前状态（2026-10-03）"＋换新 DLL 行。
- **嫁女链条最终四要点**（本轮 4 次实测逼出来的，详见清单 §六）：① 三步入导；② **新娘加入新郎家**；
  ③ 原生"统治家族不丢人、外人并入"⇒ 以**新郎婚前家族**为接收方并**回迁新郎**；④ **`CompanionOf` 掩盖 `Clan`**（getter ＝ `CompanionOf?.Clan ?? _clan`）⇒ 入族前**卸伴侣槽**＋**转职业 Lord**。
- **褫夺未测**：前置 = 目标家**不忠 ≥3**（罚金/装备）／**≥5**（封地）；给用户留了造条件法（连续撕约推不忠，或调试台改值后重进存档）。
- **三条铁律（本轮代价换来的，已写进报告）**：判据要**读回值**；部署要**二进制标记验证**（两偏移法）；**"日志打印成功"不等于"状态变了"**。

---
## [Unreleased] - 2026-10-03（五十九）（**封臣身份实测三问**：AI 不再直娶玩家家 ＋ 异性配对 ＋ 接收方＝封臣家）

- **用户实测（封臣身份）**：① 皇室赐婚**封臣没有感知、直接跳结婚提示**（应"先通知、要确认、不可强制"）；② **没管性别**（皇室男 加尔登 赐婚给了**男性**玩家角色）；③ **家族成员没有加入玩家家族**。
- **根因（逐条定位）**：
  1. `TryAutoMatchmake` 的候选家族只排除了统治家族 ⇒ **玩家家族会被 AI 直接拉去撮合**（`TryAskPlayerClan` 的弹框根本没轮到）；
  2. `Broker` 两侧都用 `FindEligible(x, null)`（**不限性别**）⇒ 出过"男配男"；`Marry` 里也没有异性校验；
  3. `Marry` 的接收方写死"**新郎婚前家族**" ⇒ 皇室**男**当新郎时接收方＝皇室自己 ⇒ 谁也没进封臣家（正确口径：**皇室赐婚＝皇室那位入对方家**，与性别无关）。
- **修法**：
  1. `TryAutoMatchmake` 候选加 `&& c != Clan.PlayerClan` —— 玩家家**只走求配弹框**（红线 8）；`TryAutoDowry` 本来就有这条线（已核对）。
  2. `Broker` 先取 A 侧一人、再取 **B 侧异性**；`Marry` 增异性校验（同性直接拒绝并留痕）。
  3. **`Marry(Hero a, Hero b, Clan receiver = null)`**：谁入谁家**由 `receiver` 决定**（嫁女/求配＝封臣家；撮合＝传统"新娘入新郎婚前家"）；迁移逻辑改为"**两位都落在接收方**"，不再按性别猜。
  4. 求配改为**按性别配对**（皇室男 ⇒ 配封臣家女性）：`TryAskPlayerClan` 取"皇室任一可婚者 + 玩家家异性成员"，且**只弹框不代办**；
     新增引擎入口 **`RoyalJoinClan`**（皇室那位入对方家）；`UI/RoyalMarriageAsk` 重写为**应允／婉拒**两项（应允才办、婉拒只 −2 面子）。
- **顺带**：`Marry` 现把"卸伴侣槽 / 流浪者转职业 / 婚前判定 / 配偶互指复核 / 迁家族读回 / 终态"收进一处，两口（嫁女、求配）与撮合共用。

---
## [Unreleased] - 2026-10-03（六十二）（**私盟限额口径修订**：每家最多 **2 份**、同一对只留一份 —— 撤销"每家 1 份"）

- **用户修订口径**（截图纠正）："一次可以有两份私盟，并且**每个种类互斥** …… 一个家族可以与另外两个家族**各一份**（经济/政治/军事三选一），**总共不超过两份**；
  例如与家族 A 有军事私盟、与家族 B 有政治私盟，之后**不能再与任何家族签任何类型**。"
- **改法**：`MaxPactsPerClan` **1 ⇒ 2**（回到"≤2"）；新增 `PactCountOfClan` ⇒ `CanSignPact` 的判定由"已有 1 份即满"改为"**已有 2 份才满**"；
  **同一对家族之间只有一份**（这条不变＝用户说的"互斥"）；`NormalizePacts` 迁移口径同步（同对唯一 ＋ 每家 ≤2）。
- **文案**：① 类别选择屏标题去掉括号说明（**第一步：选缔结哪一类**）；② `pact_reason_full` 改为 `（2/2）`；③ `pact_reason_exists` 改为"两家已有私盟（同一对只留一份）"（中英字典＋中英 XML 共 4 处）。
- **验证**：编译 0 错误 0 警告；测试 133（129 过／4 跳过／0 挂）；门禁 PASS。

---
## [Unreleased] - 2026-10-03（六十三）（**三入口拆分 ＋ 派系领袖可训示**）

- **三入口拆分（用户口径：私盟/派系/立族各自独立，别挤在一页）**：
  家族会议议程由两项（私盟与派系／立族动议）改为**三项**：**私盟**（`ClanMeetingEngine.AgendaPact`，新）／**派系**（原 `AgendaPolitics`）／**立族动议**（不变）；
  `PoliticalEcologyUI` 支持**分页**（`Request(kingdom, page)` ＋ `_page`），并按页**过滤动作行**：私盟页只留 `act_pact`/`act_break`、派系页只留 `act_faction`/`act_directive`（现状与只读行两页都看得到）⇒ 操作不再繁琐。
- **封臣训示权限（用户口径：领袖可直接训示；成员提建议由领袖裁决）**：`PlayerDirectiveActionBlockReason` 的硬闸由"**必须君主**"松为"**君主，或我正是该派系领袖**"
  （优先级：**君主 > 领袖 > 成员建议**；`PlayerIssueDirective` 内已有的领袖分支与此一致）。
- ⚠️ **仍未做**：**成员"提建议 → 领袖裁决"** 的完整流程（需要新增一条待裁决记录 ＋ 领袖侧裁决入口），属下一批。
- **验证**：编译 0 错误 0 警告；测试 133（129 过／4 跳过／0 挂）；门禁 PASS。
- **踩坑留痕**：PowerShell 中 `@($a+'x',$a+'y')` 这类"数组字面量 + 字符串拼接"会被解析成**单个字符串**（`,` 与 `+` 的优先级坑）⇒ 把多行代码压成一行；
  **规矩**：多行新代码一律**先写 .txt 再按行区间插入**，或**整方法重写**，不再在脚本里拼多行字面量。

---
## [Unreleased] - 2026-10-03（六十四）（成员建议流：成员提建议 → 领袖裁决）

- 用户口径：领袖可直接训示；**一员提建议，由派系领袖决定是否通过**（优先级：君主 > 领袖 > 成员建议）。
- 存档：ClanFaction 增 PendingAdviceFromClanId/Kind/Day（**SaveableProperty 12/13/14**；与既有 9/10 撞号已改，save 门禁 PASS）。
- 引擎：PlayerAdviceActionBlockReason / PlayerProposeAdvice（写待裁决位，不直接改立场）/ PlayerAdviceResolveBlockReason / PlayerResolveAdvice（通过⇒复用 PlayerIssueDirective 正式生效；驳回⇒清位留痕）。
- UI（派系页）：新增两行动作「提建议（成员）」「裁决建议（领袖，通过-驳回）」；提建议复用训示同一条三级选择链（_adviceMode 决定落点）。
- 本地化：中英字典各 18 键。
- 验证：编译 0/0；测试 133（129 过/4 跳/0 挂）；门禁 7/7 PASS；已部署。

---
## [Unreleased] - 2026-10-03（六十五）（文档回填：三类私盟批）

- 变更案 变更案-2026-10-03-三类私盟.md 增 **§八 实现状态**（逐项落点＋提交号＋口径修订记录＋验证读数）。
- 实测清单 两案完整版实测清单-2026-10-03.md 增 **§七**（三类私盟 8 条 ＋ 三入口 3 条 ＋ 地位分流 3 条判据）。
- 项目报告：换 **最新 DLL 行**（699,392 B）＋新增 **当前状态（2026-10-03 夜 · 封臣身份批）**。

---
## [Unreleased] - 2026-10-03（六十六）（派系指挥第 1 批：三入口收窄 ＋ 派系命令 ＋ 派系现状）

- 派系页：有派系 ⇒ 三入口（派系控制／派系命令／派系现状）；无派系 ⇒ 只留 **组建派系／训示派系**（用户截图要求）。
- 派系命令：领袖**直接下达**（SetMoveBesiegeSettlement／SetMoveDefendSettlement＋影响力 50＋部队闸）；成员复用同一链但落点为**建议**（含目标定居点）。
- 派系现状：成员状态列表／他派态度（FactionRelations）／待裁决※**仅领袖可见**。
- 门禁：keys 复绿（真因：XML 键集 EN/CN 差 1 —— politics_block_next_version 只进了 EN）⇒ **7/7 PASS**。
- 验证：编译 0/0；测试 133；已部署 **'+714752+' B**。

---
## [Unreleased] - 2026-10-03（六十七）（派系控制收尾：缩小＝踢出家族 ＋ 定位调整＝三标签可改）

- **缩小**：PickShrinkTarget 列本派系成员家族（排除领袖）⇒ 选定即踢（引擎 ExpelFromFaction：关系 -25 ＋ 双向留痕，不记背盟污点）。
- **定位调整**：PickAlignTags 三标签各一行（政治/军事/经济），点一下沿 -1/0/+1 循环，**即改即生效并重开本页**（引擎 ReAlignFaction）。
- 两行的置灰原因具名：无人可踢＝派系里只有领袖家族；不在派系里＝定位调整不可点。
- 本地化：中英字典各 8 键，XML 由字典自动生成同步（EN/CN 对称）。
- 验证：编译 0/0；门禁 7/7 PASS；已部署 **719,360 B**（标记验真：缩小标题/定位行/PickShrinkTarget/PickAlignTags/ExpelFromFaction 全 True）。

---
## [Unreleased] - 2026-10-03（六十八）（文档回填：派系指挥批）

- 变更案 `变更案-2026-10-03-派系指挥.md` 增 **§九 实现状态**（三入口/派系控制三项/三命令/建议流/现状三块 逐项落点＋提交链）。
- 实测清单增 **§八 派系指挥**（入口收窄 2 条 ＋ 派系控制 3 条 ＋ 派系命令 5 条 ＋ 派系现状 4 条判据）。
- 项目报告：换 **最新 DLL 行**（719,360 B）。

---

## [Unreleased] - 2026-10-03（六十九）（**派系页去杂 ＋ 定位调整重做 ＋ 命令回执**：按用户四点实测意见）

- **① 派系页的只读现状行整体移除**（用户："派系里面怎么还有私盟的内容？"、"建立派系以后……这些没必要的东西，去掉"）：
  派系行（`faction_*`）**两页都不再显示**；私盟行（`pact_*`）只留**私盟页**（`_page == 0`）。原先它们靠"`act_*` 以外不过滤"混进了派系页 ⇒ 现在按页显式过滤。
- **② 派系信息移入「③ 派系现状」**：本派系（立场 · 纪律 · 训示 · 待裁决建议）＋ 成员 ＋ 他派态度（**新增立场标签**）——原先挂在只读行上的信息不丢。
- **③ "待裁决建议"点不进去**：根因＝**非领袖也看到"仅领袖可见此条目"的灰行**（领袖且无建议时也落在这一行）⇒ 改为：**领袖且真有待裁决**＝可点进裁决屏；**领袖但无人提建议**＝灰行写明"暂无待裁决建议（成员提建议后由你拍板）"；**非领袖＝整行不显示**；右下按钮由"关闭"改为**返回派系页**（原先一按就关掉整个界面 ⇒ "点不进去"的错觉）。
- **④ 定位调整重做**（用户："操作不顺手，也不知道每个挡位对应的反应是什么"）：由"点一下循环"改为**点行 → 选挡位**（−1／0／+1 三行，**每挡写明含义与反应**：集权/中庸/分权＝立族动议立场 · 守成/中庸/主战＝防务支援减/无/加 · 功绩/中庸/出价＝角逐可否被收买），并附"三轴与他派距离越大越易敌对"的通用说明。
- **⑤ 派系命令补回执**（用户："派系命令下达以后没有反馈"）：引擎 `IssueFactionOrder` 增 `out int moved`；领袖 ⇒ **命令回执**（已下达：{命令} → {据点}｜调动 N 支部队｜影响力 −50）；成员 ⇒ **建议回执**（已提交待领袖裁决）；无可调动部队／条件不满足 ⇒ 如实说明；回执页右下＝返回派系页。
- 门禁 `code` 曾因**死键 3 个**（`politics_row_faction_hint`／`politics_stance_title`／`politics_stance_hint` 随只读行作废）挂红 ⇒ 一并删除（键四份同步 ＋ 重新部署）。
- **踩坑三则**（都属"命令报成功但没做成"）：
  ① **PowerShell**：`@($pad + 'a', $pad + 'b')` 会被解析成**字符串拼接**（数组缩成一行）⇒ 多行插入必须**逐条 `Insert`**；
  ② **函数名别用单字母 `h`／`H`**：`h` 是 `Get-History` 的别名，**别名优先级高于函数** ⇒ 校验函数被换壳（报"无法绑定参数 Id"，真相是没调用）；
  ③ **改签名先看全文**：`bool raid = false)` 是**可选参数**，按 `bool raid)` 替换必然失配 —— 而脚本只打印"OK"就放过 ⇒ **必须验证替换结果**（改成"前后不等才算成功"）。

---

## [Unreleased] - 2026-10-03（七十）（**派系现状改满铺全表 ＋ 命令反馈改左下角通知** · 用户二改）

- **① 派系现状不再挤在左下角小框**（用户："就放在左下角这一小块能不能看清楚嘛。就不能让我点选项进去，然后给我个满铺的页面说清楚状况么"）：
  正文改**逐行文本**（新 `FactionStatusLines`：本派系 · 成员 · 他派态度），新增 **`ShowFactionReport`＝满铺全表页**
  —— **每行当一个列表项**铺满整屏（本 UI 体系没有自由文本控件，正文只能用列表承载），末行"← 返回派系现状"回菜单 ✓
- **② 命令不再给回执页**（用户："为什么会有个回执？不是应该在左下角的通知里给我一句通知，这个命令下达了，哪个家族遵从命令哪个家族没遵从命令么？"）：
  **删回执页**（`ShowOrderReceipt` ＋ 8 个 `politics_ord_receipt_*` 键）⇒ 改为**就地发左下角通知**：
  `[派系命令] 机动攻击 → 某某城｜遵从：A、B｜未动：C`；成员提建议 ⇒ `[派系建议] 已提交：… 待领袖裁决` ✓
  引擎 `IssueFactionOrder` 再补 **`out string obeyed` / `out string refused`**（**逐家点名**；未动原因写日志：无部伍／在主队／在军团／部队正忙／下令失败）✓
- 键四份同步：**新增 10**（`politics_rep_*`／`politics_ord_notify_*`／`politics_list_sep`／`politics_word_none`）、**更新 1**（`politics_sta_read_hint`）、**删 8**（回执行）。
- 验证：编译 0/0；测试 133；门禁 **7/7 PASS**（dead-key=0／dead-private=0）；已部署 **727,040 B**（标记验真：通知行／全表标题／`ShowFactionReport` 全 True，且**回执行已不在 DLL 里** ✓）。

---

## [Unreleased] - 2026-10-03（七十一）（**现状页改纯文本弹窗 ＋ 按钮文案纠正** · 用户三改）

- **① "全是选项" ⇒ 改独立文本**（用户："你这个现状页面写的一坨，怎么全是选项？改独立文本，不要搞选项"）：
  `ShowFactionReport` 由"逐行做成列表项"改走原生 **`InformationManager.ShowInquiry(InquiryData)`**
  —— **真正的文本弹窗**：正文满铺、只有一个按钮，**无选项、无分页、无选中框**（`pauseGameActiveState: true`，读的时候世界暂停）；
  `sta:read` 的路由改 **`return false`**（选择器正常收尾 ⇒ 弹窗顶上来，不留悬挂状态）。
- **② 按钮文案与实际功能不符**（用户："这里框出来的文本内容写错了，这里不是应该是确认么？实际功能也是确认"）：
  `politics_sta_ok` 原写"返回派系页"⇒ **改"确认"**（它本就是确认键）；顺带 `politics_rep_ok` ⇒ "关闭"（文本弹窗的按钮）。
- 键：**更新 2**（`politics_sta_ok`／`politics_rep_ok`）、**删 2**（`politics_rep_back`／`politics_rep_head` —— 选项式页面专用，随载体更换作废）。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0）；已部署 **726,528 B**（标记验真：`ShowInquiry`／`InquiryData`／关闭键／全表标题 全 True）。

---

## [Unreleased] - 2026-10-03（七十二）（**纯文本页回归自绘：新增 M2Text 通用文本页** · 用户四改）

- **用户点名**："你怎么直接用原生界面了，自绘没办法做？……纯文本界面是最简单的界面，干嘛非得用原生界面？" ⇒ **回自绘**（上一轮图快走原生 `ShowInquiry`，被否）。
- **新增自绘纯文本页（三件套）**：
  · `GUI/Prefabs/M2Text.xml` —— 由 `M2Choice.xml` **派生**（外壳/包边/会议头/牌匾/按钮**同一套 token**，不引入新色新样式），
    把原「7 行列表 ＋ 键盘输入区」共 432 行**整段换成**一个 `TextWidget Id="M2Body"`（1280×400，`Kingdom.DecisionParagraph.Text` ＝ 20 正文档）；
  · `src/UI/Gauntlet/M2TextViewModel.cs` —— 12 个绑定（Title/HeadLine/SubLine/SubRight/**Body**/Detail/PrimaryLabel ＋ 次按钮与分页**恒隐藏**）＋ `CloseRequested` 事件；
  · `src/UI/Gauntlet/M2TextScreen.cs` —— **三段式生命周期与选择屏逐条同源**（`Request` 登记 → `ProcessPending` 落地 → `ProcessPendingHandoff` 轮询 ESC/宿主脱落），
    **独立单例 ＋ 独立挂层名 `M2TextLayer`**（不与选择屏共用状态）。
- **注册**：`RoundtableSubModule` tick 增三行（`BeginFrame`／`ProcessPending`／`ProcessPendingHandoff`）；`RoundtableSessionReset` 增复位（计数 6→7）。
- **接线**：`PoliticalEcologyUI.ShowFactionReport` 由原生弹窗**改回自绘** `M2TextScreen.Request(…)`。
- 键 **+2**：`m2text_close`（关闭）／`m2text_foot`（按「关闭」或 ESC 返回）。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0／dead-private=0）；部署 **DLL 731,136 B ＋ prefab 37,392 B**（逐位一致）；
  标记验真：`M2TextScreen`／`M2TextViewModel`／`m2text_close` 全 True（**prefab 进游戏目录是硬要求** —— 影片按文件名加载）。
- **踩坑两则**（同一类：**命令报成功 ≠ 真做成**）：
  ① `$r` **覆盖** `$R` —— PowerShell **变量名不区分大小写** ⇒ 列表被整型覆盖（报"Int32 不含 Contains"）；与上一轮 `h`/`H` 被 `Get-History` 别名抢同源；
  ② `Split-Path -Extension` **无此参数** ⇒ 判后缀请用 `$f.EndsWith('.xml')`。

---

## [Unreleased] - 2026-10-03（七十三）（**M2Text 视觉三修：字号 26 档 ＋ 正文左对齐 ＋ □ 根因＝全角空格** · 用户实测）

- 用户实测反馈："页面可用了，但要调整字体大小和内容排列……为什么内容里会有框？看一下是什么东西没有读取成功"。三件事各有明确根因：
- **① 字号偏小** ⇒ **不就地写 `FontSize`**（本项目口径：零处显式 FontSize，字号由画刷决定）——
  按纪律**回画刷文件加"第二套"**：`GUI/Brushes/M2Roundtable.xml` 新增 **`M2.Roundtable.BodyText.Text`**
  （`Font="Galahad" FontSize="26" TextHorizontalAlignment="Left"`，无描边/光晕，颜色＝次要色 `#644644`），
  `M2Text` 正文改用它（20 → **26**，介于 24 按钮档与 28 标题档之间；语义＝**长文正文档**）。
- **② 内容居中、排列不对** ⇒ 根因是漏了 **`Brush.TextHorizontalAlignment="Left"`**（Gauntlet 的文字对齐写在**画刷属性**上，
  页头 `M2HeadLine` / 详情 `M2Detail` 都有，唯独新正文块漏写 ⇒ 默认居中）。同时补 `WidthSizePolicy/HeightSizePolicy="Fixed"`，
  让正文块是**定尺寸**、自顶部起排（原先不定尺寸会撑开并垂直居中）。
- **③ 内容里的"框"不是"没读取成功"** —— 是 **全角空格 U+3000 在画刷字体里没有字形**（渲染成 □）。
  清理 **5 处**：`politics_sta_member_row`（`影响力 {0}　{1}　与我关系 {2}` → `影响力 {0}{1}｜与我关系 {2}`，领袖标记自带括号）、
  `politics_sta_attitude_row`（→ `距离 {0}｜{1}`）、`privy_agenda_desc_full`（→ 去空格直接连句）、
  以及 `PoliticalEcologyUI` 里两处 `名字 + "　" + …`（→ `名字 + " · " + …`）；中英字典与 CN XML 同步，全仓复扫**只剩 1 处且位于代码注释**。
  **新规矩**：**自绘界面文案禁用全角空格**，分隔一律 ` · ` / `｜`（这两个字形在案）。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0）；部署 **DLL 731,136 B ＋ `M2Text.xml` ＋ `M2Roundtable.xml`（画刷）**，三件逐位一致 ✓。

---

## [Unreleased] - 2026-10-03（七十四）（**现状正文改整句 ＋ 扩大派系=吸收新家族专用页** · 用户五改）

- **① 派系现状正文改成"一句话说清"**（用户："为什么要分出来一段一段的，用一句话进行描述不行？本派系目前政治立场为集权……
  最后说明领袖家族是哪个，家族领袖是谁"）：
  · 新增整句键 `politics_sta_line_stance`（政治「集权」、军事「主战」、经济「功绩」；纪律「各凭本心」（凝聚力 x／从属 y））、
    `politics_sta_line_leader`（**领袖家族是「X」，家族领袖是「Y」**）、`politics_sta_line_directive`（**有训示才占行**）、`politics_sta_no_others`（本国暂无其他派系）；
  · 挡位名**复用定位调整页的 `AxisName`**（同一份口径，不再另写）；
  · **成员行：领袖家族不写"与我关系"**（自己跟自己无意义）—— 新增 `politics_sta_member_row_leader`（"影响力 {0}（领袖）"），
    `politics_sta_member_row` 改为两参（"影响力 {0}｜与我关系 {1}"）；
  · 旧键清 4 个（`politics_sta_self_head`／`_self_row`／`_self_leader`／`politics_row_faction_directive`）。
- **② "扩大派系"改走吸收专用页**（用户："为什么我扩大派系的界面点进去以后复用的是结成派系的页面？这里不是应该是一个吸收新家族加入派系的页面吗？"）：
  · 根因：旧路径把"扩大"接到 **`PlayerForgeFaction` 的"与谁结派"页**，而那一页的闸门把"**我已入派**"整体判为禁行
    （"你已在某个派系之中，先退出再说"）⇒ 点"扩大"只会看到**一屏全灰**（用户截图即此）；且它的语义（结新派／我入伙）与"把无派家族拉进我派"**正相反**；
  · **引擎新增**：`AbsorbBlockReason`（我是本派领袖/君主；目标**不在任何派系**；在本王国、有家主、非统治家族；关系 ≥ `PlayerFactionRelation`；派未满 `MaxFactionSize`）
    ＋ `AbsorbIntoFaction`（成员 +1、领袖仍按影响力最高者 `RefreshFactionLeader`、关系 +`FactionAbsorbRelationGain`(10)、双向留痕 + 左下角通知）；
  · **UI 新增 `PickAbsorbTarget`**：只列**无派**贵族家族（已在派中的不列 —— 那是"结派/入伙"的事），逐家给"可吸收／不可吸收（具名理由）"，**选定即吸收**，结果走左下角通知；
  · 新增键 12 个（`politics_absorb_*`／`politics_block_absorb_*`／`notify_faction_absorb` 等）。
- **踩坑两则**：① 英文文案里误用 `"` ⇒ 同时破坏 C# 字面量与 XML 属性（改用 `'`）；
  ② EN XML 里有一处**历史裸 `&`**（`crt_set_royal_favor`，该文件此前从未做过 XML 解析校验）⇒ 一并转义 `&amp;` 并**加了 XML 解析校验**（两端都过）。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0）；已部署 **736,256 B**（标记：`AbsorbIntoFaction`／`PickAbsorbTarget`／`politics_sta_line_stance`／`politics_absorb_title` 全 True）。

---

## [Unreleased] - 2026-10-03（七十五）（**定位调整加第四项：派系纪律** · 用户六改）

- 用户："给派系控制页面加一个派系纪律的调整项，就是进出派系纪律那个" ⇒ 定位调整页由**三标签**扩为 **四行**：政治／军事／经济／**派系纪律**。
- **语义（先查清再动手）**：纪律只有一个可感差异（`TryDraftStanceBonus`）—— **动员加成用谁的立场**：
  ≥`CohesionStrict`(70) **强制**＝按派系立场（个人不计）；40~69 **半强制**＝派系与个人取平均；<40 **自由**＝按个人立场。
  UI 三档**每档都写明这条**，不写空话。
- **实现要点（为什么不直接把 `Cohesion` 写成某个值）**：`Cohesion` 是**每日平滑量**（`(旧×3＋从属度)/4`，见 `UpdateFactionStances`），
  直接写值**次日就被拉回去** ⇒ 玩家会认为"不生效"。故玩家定的是**纪律方针 ＝ 凝聚力下限**：
  · **新存档字段** `ClanFaction.DisciplineFloor`（`[SaveableProperty(11)]`，1–10／12–15 已占用 ⇒ 取 11；老档读出即 0＝各凭本心，存档安全）；
  · **每日结算托底**：`if (f.DisciplineFloor > 0 && f.Cohesion < f.DisciplineFloor) f.Cohesion = f.DisciplineFloor;`（只往上托，不阻止自然上升）；
  · **引擎接口** `SetFactionDiscipline(kingdom, state, faction, tierIndex)`：权限＝本派系领袖或君主（与 `ReAlignFaction` 同口径），
    当场把凝聚力托到下限 ＋ 留痕 `[派系·纪律] … 定为「强制纪律」（凝聚力下限 70）` ＋ 左下角通知；
  · 每日留痕行（`[派系·立场]`）也带上 `(下限 N)`，便于核对。
- 键：新增 8（`politics_align_disc`／`_note`／`_eff_strict|half|free`／`_floor`／`_floor_free`／`politics_disc_notify`）、更新 3（定位调整页的标题行/提示/详情改口到"三标签 ＋ 纪律"）。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0／**dead-save=0**：新字段确被读取）；已部署 **739,840 B**（标记：`SetFactionDiscipline`／`DisciplineFloor`／`politics_align_disc`／效果键 全 True）。
- **踩坑（同类第二次，升级为纪律）**：`@($pad + 'a', $pad + 'b', …)` 会被 PowerShell 解析成**字符串拼接** ⇒ 整段代码被压成**一行**；
  更阴的是那行以 `//` 开头 ⇒ **整段变注释、编译照样 0 错**（静默空操作 ✗）。**规矩：多行代码一律先落 `.txt` 再整段插入**，不再用 `+` 拼数组。

---

## [Unreleased] - 2026-10-03（七十六）（**用户实测通过 ＋ 日志复盘**：修"领袖改任"假报）

- 用户："可以了，你看一下 log" ⇒ 逐项核对**实际落盘证据**（不是看界面报什么）：
  · `[文本页] 已挂层：宿主=NavalGauntletClanScreen，层=M2TextLayer，movie=M2Text` ＋ `关闭按钮` ⇒ **自绘文本页真的挂上了**（宿主是家族界面 —— 属允许宿主）✓
  · `[派系·扩大] 福廖罗夫 吸收 托加罗夫 入派｜现在 3 家｜关系 +10`、`…瓦吉罗夫…｜现在 4 家` ⇒ **吸收真的执行了**（现为 4 家＝满员 `MaxFactionSize=4`，再吸收会被"已满"具名挡住）✓
  · `[派系·纪律] … 把派系纪律定为「强制纪律」（凝聚力下限 70）｜当前凝聚力 70` ⇒ **纪律方针真的写进去了** ✓
  · 次日结算 `[派系·立场] 斯特吉亚：福廖罗夫【集权·主战·功绩】(政-1/军+1/经-1 凝聚70(下限70) 强制纪律)`
    对照 `[派系·立场] 瓦兰迪亚：戴·阿罗曼克【中庸·守成·中庸】(政0/军-1/经0 凝聚42(下限0) 半强制)`
    ⇒ **托底机制实证**：设了下限的压在下限上、没设下限的靠自然值走 ✓
  · 无 `失败／异常／被拒／挂层失败`（唯一"异常"字样来自既有 `[族·唯一化]` 对**匪帮家族**的例行报告，与本批无关）✓
- **被日志揪出的真 bug**：吸收那两行都挂着 `⚠ 领袖改由 X 担任（影响力更高）`，可领袖**并未改变** ——
  根因：`leaderBefore` 存的是**家族名**（`ClanNameOf`）却拿去和 `LeaderClanId`（**ID**）比 ⇒ `leaderChanged` **恒真**、每次都假报。
  修法：改记 `leaderIdBefore`（ID 对 ID）✓。
- **两条方法论（都来自这一轮）**：
  ① **"日志里每次都出现的那半句"就是恒真条件** —— 判据必须拿**同一个量**比（名字比 ID、旧值比新值都算跨量比较）；
  ② **部署验真不能拿局部变量名去 DLL 里找** —— 局部变量名只进 PDB、不进 IL（本次 `leaderIdBefore` 检查假阴性即此）；
     凡验真必须挑**会进二进制**的东西：字符串常量（UTF‑16，且注意字符串堆不对齐 ⇒ 两偏移法）或**方法名**。
- 验证：编译 0/0；门禁 **7/7 PASS**；已部署 **739,840 B**；修复点已按**源码核对**（`leaderIdBefore` ＋ `!= leaderIdBefore`）。

---

## [Unreleased] - 2026-10-03（七十七）（**日志复盘三项修复**：立族死循环 · 赐婚空转 · 日志噪音）

- 用户："现在积累了一些 log，看一下有没有什么问题" ⇒ 过完 36,213 行（6.2 MB／三天），**真异常 0**（`异常` 5357 命中全是 `[族·唯一化]` 对匪帮家族的例行报告；`失败` 5 命中全是文案里的词），但揪出三处：
- **① 立族动议死循环（最严重）**：实证同一条 `clan_khuzait_1_91217_5` 被"自批 → 中止（地轨拟拆的 阿格尔特堡 已不在主家手里）→ 退回待批"**滚了 8 轮**（末段 20 秒一轮），每轮还附赠 `[派系表态]` 若干行。
  · **根因**：`Found` 中止后 `ExecuteMotion` 一律 `Revert`（退回待批），而 AI 君主下一轮**又拿同一条已失效的地轨**重新自批 —— 中止处注释写的"须由审批方**重新裁决**"从未真正发生。
  · **修法**：在 AI 自批处补**当场重新裁决**：地轨失效 ⇒ 钱轨可行就**改走钱轨**（并落定 `OfferedSettlementId` 清空），不可行就**当场作废**（不再退回待批）；
    另加**兜底**：同一动议**连续执行失败 2 次**即当场作废（内存计数 `MotionFailCounts`，不落档；成功即清）。
- **② 赐婚空转 ＋ 钩子假报**：实证 `[赐婚·复核] 原生判定=False｜配偶互指=False` **1131 次 / 仅 183 个不同对**（最多一对试 31 次）。
  · **根因**：这些对在**原生眼里根本不该婚配**，而我们每次都照样调一次原生 `Apply`（它静默早退）⇒ 白跑 + 连带把**成婚钩子点着**、报出一句**假"完婚"**（`L36131` 报完婚、`L36132` 复核 False）。
  · **修法**：把已取在前面的 `IsCoupleSuitableForMarriage` 当**预筛** —— **不认可就当场跳过**（不调用 `Apply`、不触发钩子、不留假日志）；
    并把 `[赐婚] …复核未过` 三处由 `LogError` **降级为 `Log`**（详略交给"详细日志"开关）。
- **③ 日志噪音**：`[族·唯一化] … 本日不动` 三天 **5844 行**（单小时最高 **1788 行**）⇒ 加"**每天每族只写一次**"闸（内存 `StuckReportDay`）＋ 降级为 `Log`；`stuck` 计数与"本日小结"照旧（每天一行，不丢信息）。
- **踩坑（新类型，值得记）**：① 的改动里我**一次性删多了** —— 把 `ExecuteMotion` 尾部的**玩家回报**（`if (!motion.IsFromPlayerClan) return;` ＋ `Notify(motion_ruler_approved_gold/_fief/motion_exec_failed)`）连注释一起删了 ✗；
  而补回一个 `}` 就让**编译照过** ⇒ **静默丢功能**。是**门禁 `dead-key=1`（`motion_ruler_approved_gold` 没人用了）**把它抓出来的 ⇒ **大段删除后必须专门核对被删区间边界；编译过 ≠ 没删错**。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0）；已部署 **741,376 B**；标记验真：`改走钱轨重新裁决`／`MotionFailRetryLimit`／`原生不认可此对`／`StuckReportDay` 全 True。

---

## [Unreleased] - 2026-10-03（七十八）（文档回填：**崩溃排查记录** ＋ **蓝图第三部·介绍片脚本**）

- **崩溃排查（原版 DLC 问题，非本 MOD）**：用户提供 `Modules/ExceptionSentry/Log/Crash_Report_20261003_230448.html`（`NullReferenceException`，23:04:48）。
  · **栈**（全是 `[CORE]`）：`PatrolPartyComponent.CreatePatrolParty` ← `NavalPatrolPartiesCampaignBehavior.SpawnPatrolParty(Settlement)` ← `DailyTickSettlement` ← `PeriodicDailyTick`；
  · **本地反编译实证**（反射读 IL）：`SpawnPatrolParty` 的模板来自 `SettlementPatrolModel.GetPartyTemplateForPatrolParty(settlement)`，而 `CreatePatrolParty` 第一件事就是读 **`模板.ShipHulls.Count`** ⇒ **模板为空即 NRE**（原版缺判空）；
  · **与我们的边界**：栈里**无** `CalradiaRoundtable.*` 帧；崩前 13 秒（23:04:35→23:04:48）本 MOD **一条日志都没有** ⇒ 排除在场；
  · 报告旁证：`Attribution Confidence: 低`、`疑似问题 Mod：TaleWorlds.CampaignSystem（游戏核心）`、反编译段因缺 `ICSharpCode.Decompiler` 加载失败；
  · 附带可疑数字：报告记 `活动部队=1775`（异常多）⇒ 疑似同类巡逻队反复生成不回收（**未完全坐实**）。
- **蓝图更新**：`docs/core/蓝图.md` 增 **第三部 · 介绍片脚本（核心说明文本）**（分镜式、可直接朗读，含"桌上摆制度／桌下做人情／幕后技术底座／现状与边界"五节与演示路径）；§三 模块总览补 **2026-10-03 落地四项**；头部加更新说明。
- 说明：本轮回填覆盖本日全部交付（派系指挥三批、吸收、纪律、现状整句、日志三修、崩溃排查）。

---

## [Unreleased] - 2026-10-03（七十九）（文档调整：蓝图**撤第三部** ＋ 新立 **`项目介绍.md`**）

- 用户口径："蓝图的介绍片脚本删掉，单独写一个项目的具体介绍，从 slogan、立项、功能、实现、成果、愿景来顺"。
- **`docs/core/蓝图.md`**：撤掉 2026-10-03 夜临时并入的「第三部 · 介绍片脚本」（90 行）；头部说明改为**指向 `项目介绍.md`**；§五 权威文档节**登记新文件**。
  （**保留**同日对 §三 模块总览补充的 10-03 落地四项 —— 那是事实更新，不是文案。）
- **`docs/core/项目介绍.md`（新立）**：对外的讲稿底稿，六节顺着读即可——
  **① slogan**（主口号"桌上摆制度，桌下做人情"+ 四句备选）｜**② 立项**（原版两个痛点：看不见/插不上手；三条边界：不动功能语义、不代行外交、不动经济底盘）｜
  **③ 功能**（十条：圆桌/议事单/分封角逐/协防/私盟/派系全套/赐婚/立族/家族会议/政治生态，每条给"能做什么 + 亮点"）｜
  **④ 实现**（自绘三件套、决策单一出口、存档策略、可核对日志、门禁与部署验真、原版加固）｜
  **⑤ 成果**（可演示链路、133 测试/7 门禁、20+ 篇文档、可复用子系统、最近稳定性成果与那次原版崩溃的结论）｜
  **⑥ 愿景**（五条下一步 + 四条"不做"边界 + 一句话长期目标）。
- 说明：本文件**只写已做出来的东西**（在制/未发版显式标注），进度仍以 `项目报告.md`／`CHANGELOG.md` 为准。

---

## [Unreleased] - 2026-10-04（八十）（**第二次日志复盘**：三修全部生效 ＋ 新揪出"整趟被打断"并修）

- 用户："又有不少 log 了，看看比对一下" ⇒ 以 **10-03 22:15**（三修部署点）为界切开，新窗口 **11,847 行**（10-03 23:00 → 10-04 04:21）：

| 指标 | 修复前（截至 22:15） | 修复后（新窗口） | 结论 |
|---|---|---|---|
| `[族·唯一化]` | 5844 行（峰值 1788/小时） | **174**（峰值 89/小时） | ✅ 生效（−97%） |
| `[赐婚·复核]` | 1190（其中 `配偶互指=False` **1131**） | **34** | ✅ 生效（−97%） |
| `[赐婚] 跳过`（新预筛） | — | **321** | ✅ 新逻辑在干活 |
| `[立族·成立] 中止` | 9（**同一动议滚 8 轮**） | **1**，且是 `**地轨已失效** … ⇒ **改走钱轨重新裁决**：主家出 50000 金｜执行建族` | ✅ **死循环止住** |
| `[文本页]` / `空引用` / `挂层失败` | 16 / 5 / 0 | 4 / 2 / 0 | ✅ 正常 |
| 派系新功能（扩大/纪律/命令…） | — | **0** | 说明这段时间**没测**这些（非故障） |

- **新问题（本轮已修）**：`[族·自愈] 异常（已吞）：NullReferenceException` 出现 **174 次**（修复前为 0），且与 `[族·唯一化] … 本日不动` **一一配对**（每小时数量完全相同），同时 **`[族·唯一化] 本日小结` 在该窗口一次都没出现** ✗
  ⇒ 定位：`RoundtableBehavior.cs:577` 的 `try { ClanFoundationEngine.UniqueizeClanLeaders(); } catch` 吞下了异常 ⇒ **异常抛在唯一化流程内部**，且发生在"本日不动"那行**之后**（即 `ChangeClanLeaderAction.ApplyWithSelectedNewLeader` 一带）⇒ **整趟被中断，排在后面的家族整天没被处理**。
  · **修法**（不改判据、只加韧性）：把**逐家的原版改立调用**包进 `try/catch` —— 失败则 `failed++` ＋ 留痕 `[族·唯一化] 「X」改立 **Y** 失败（已吞）：…｜已跳过本家，继续下一家`；`本日小结` 增列 **"改立失败 N 家"**。
  · 下一轮日志即可**直接点名**是哪个族、选了谁、原族长什么状态。
- 验证：编译 0/0；门禁 **7/7 PASS**（dead-key=0）；已部署 **741,888 B**（标记验真：`已跳过本家，继续下一家` ✓）。

---

## [Unreleased] - 2026-10-04（八十一）（**否决权 · 批次一**：立总纲 ＋ 统一裁决层 ＋ 吸收/结派/征调三闸）

- **用户点名**（制度级缺口）："现在所有机制，都是玩家发起后 AI 只能被动接受，没有说不的权利，包括玩家也一样……这在这个 mod 的设计上是不符的。"
- **总纲**：新增 `docs/design/变更案-2026-10-04-否决权.md` —— 三条原则（施加必过闸／处分除外但要反应／一套裁决两种界面）、**10 项清单**（现状→要加什么）、性格函数口径、后果表、界面口径、四批计划、实测判据。
- **统一裁决层**：新增 `src/Core/ConsentEngine.cs`（**2026-10-04 立**）——
  · **加法式、可查规律**（对齐 `MatchWillingness` 的口径：不做概率判定，免得查不出规律）：
    `基础 + 关系 + 实力 + 性格 + 同派 + 私盟 − 代价` ⇒ `≥0` 答应；**每一项都写进留痕**（`基础+12 关系+8 实力-3 性格+11 同派+10 私盟+7 代价-12 ⇒ 33`）；
  · **性格用现成设施**：`RoundtableEngine.GetClanTraitProfile` 取画像，与**事由画像**（按事由取五特质子集）做 `TraitProfile.Dot`，按"与中性线 1/5 的离差"缩放成整数分——不新造性格体系；
  · **硬闸与评分分离**：对方无主、关系低于 `-30`（反目者不谈）等**规则性拒绝**不进评分、另行留痕，免得"愿不愿意"与"能不能"混成一个数字。
- **批次一接线（三闸）**：
  · **吸收**（派系·扩大）：被吸收家族可否决 ⇒ 婉拒则**关系 −10** ＋ `[否决·吸收]` 留痕 ＋ 左下角通知；
  · **结派**：对方可否决 ⇒ 婉拒则**关系 −5**；
  · **征调**（派系命令）：**逐家问一次** ⇒ 婉拒则**归入"未动"名单**（沿用既有回执通知）＋ **关系 −5** —— 部队不是领袖的私产。
- **门禁教训（tables [M]）**：新层的调参常量**必须唯一命名**（本轮 `Base/RelationDivisor/RelationCap` 与 `MatchWillingness` 撞名 ⇒ 门禁判"常量定义了 2 次"✗）
  ⇒ 已统一加 **`Consent` 前缀**（25 处改名），**violations=0** 复绿。
- 验证：编译 0/0；门禁 **7/7 PASS**（tables 复绿）；已部署 **745,984 B**（与仓库逐位一致；标记：`ConsentEngine`／`Ask`／`veto_absorb_refused`／`否决·` 全 True）。
- **下一步**：批次二（私盟缔结、赐婚两家）、批次三（协防统一进来、立族随迁）、批次四（玩家侧自绘确认页＋待表态队列）。

---

## [Unreleased] - 2026-10-04（八十二）（**否决权 · 批次二**：私盟缔结闸 ＋ 赐婚"被婉拒要说一声"）

- **私盟缔结（#3）**：`PlayerForgePact` 在**付费之前**加否决闸 —— 对方家族**有权说不**；婉拒 ⇒ **关系 −3**、`[否决·私盟]` 留痕（逐项账）、左下角通知 `[否决] X 婉拒与您缔结私盟（关系 −3）`、**费用一分不扣**（闸在扣费之前）。
- **赐婚（#4/#5）复核后的结论（重要，避免误改）**：`BrokerWithBrokerWithHeroes` 路径**早已是"两家各自同意"** ——
  `MatchWillingness.Score` 对 A/B 两家各算一次，任一不过即婉拒（关系 −2，案一 §六 原值）⇒ **该条需求已具备**；
  故本轮**不改数值**（守住"既有口径逐字不变"），只补**"被婉拒要说一声"**：两处婉拒各加一行 `Notify(veto_marriage_refused)` ——
  玩家作为发起方时能立刻看到"谁拒了、关系扣了多少"（信息对等，此前只有日志）。
- 键 **+2**：`veto_pact_refused`、`veto_marriage_refused`（中英字典与 XML 同步）。
- 常量 **+1**：`PactRefusedRelationPenalty = 3`。
- 验证：编译 0/0；门禁 **7/7 PASS**；已部署 **746,496 B**（标记：`veto_pact_refused`／`veto_marriage_refused` 均 True）。
- **下一步**：批次三（协防留痕统一 ＋ 立族随迁"成员本人同意"）、批次四（玩家侧自绘确认页 ＋ 待表态队列）。

---

## [Unreleased] - 2026-10-04（八十三）（**否决权 · 批次三**：协防留痕统一 ＋ 随迁"冲突登记"）

- **协防（#7）复核结论（避免误改）**：协防的"说不"模型**早已齐备且很细** ——
  关系 −10；**仅"帮得上却拒绝"才记不忠 +0.5**（无兵可出/对方付不起属"帮不了"，不冤枉）；道义账按关系分层；性格（五特质）参与"批准/驳回"。
  ⇒ 按"既有口径逐字不变"，**只统一留痕标签**：结论行 `[协防] … 驳回 …` → **`[协防·否决] …`**（与 `[否决·…]` 可一并检索），**数值与判据不动**。
- **随迁（#8）——冲突登记（本轮不改行为，请裁决）**：用户本轮要"成员本人可否决（成年拒绝随迁）"，但它与**既有用户口径"整户不可分"**冲突：
  · `BuildMigrateSet` 的设计是"**主候选本人 ＋ 同族配偶 ＋ 子女（成年与未成年一律随迁）**"，且另有硬闸"**族长永不随迁**"（2026-09-26，缺它会让源家族当场失去族长 ⇒ 原版空首领 NRE）；
  · 若允许**成年子女婉拒**，被迁家庭会被**拆开**，与"整户不可分"正相反 ⇒ **这是两条用户口径的正面冲突**，不该由实现层私自选择。
  · **方案 A（保守，默认维持现状）**：整户不可分不变，随迁不设否决闸；只在**提议日志**里逐名列出随迁成员（可见性 ✓，不动结构）。
  · **方案 B（本轮口径）**：成年成员可婉拒（未成年随父母），婉拒者留在原族 ⇒ **明确允许拆户**（需同时放宽 `PickCouple` 的"整户"前提与相关判据）。
  ⇒ **请裁决 A/B**（B 需同步改设计文档与既有判据）；本轮**未动代码**，避免悄悄推翻旧口径。
- 验证：编译 0/0；门禁 **7/7 PASS**；已部署（标记：`[协防·否决]` ✓）。
- **下一步**：批次四（玩家侧自绘确认页 ＋ 待表态队列）——届时玩家点"婉拒"走与 AI 同一条路径（`[否决·…]` 留痕一致）。

---

## [Unreleased] - 2026-10-04（八十四）（**否决权 · #8 随迁裁决：维持现状**）

- **用户裁决**："随迁这个问题，就不考虑被分家家庭的是否同意了，就用现在的逻辑就行。"
- **落地动作：代码零改动** —— `BuildMigrateSet`／`PickCouple` 与其判据原样；`ConsentEngine` 不为随迁接线。
- **文档登记**（`变更案-2026-10-04-否决权.md`）：
  · 清单第 8 行由"要加成员本人同意"改为 **"无否决 —— 已裁决：维持现状"**，并标注"与 #9/#10 同属**已知不做**，非遗漏"；
  · 附录改为 **裁决记录**：两选项（A 维持整户不可分／B 成年可婉拒需允许拆户）＋ **用户选 A** ＋ 保留的三道既有闸门（一律随迁／族长永不随迁／外嫁入赘天然排除）＋ 可见性说明（`[立族·提案] … 夫妻 X × Y｜随迁 N 人`）；
  · 进度表"三·协防＋随迁"行由"部分落地"改为 **"已收口"**。
- **口径备注**（写进附录）：随迁属"**血缘家庭不参与谈判**"——本 MOD 把"整户"当一个决策单位，随迁是家族内部事务（与"踢出／收回"同类），不适用《否决权》§一"施加必过闸"。
- 验证：无代码改动（无需重编／重部署）；工作区仅文档变更。

---

## [Unreleased] - 2026-10-04（八十五）（**否决权 · 批次四：玩家侧"待表态"确认页 ＋ 队列**）

- **用户原话**（立本变更案的动机）："现在所有机制，都是玩家发起后 AI 只能被动接受，没有说不的权利，包括玩家也一样……玩家直接弹确认框。"
  批次一~三补的是 **AI 有权说不**；本批补的是**玩家有权说不**（AI 主动改变玩家处境时）。
- **新增统一闸口 `src/UI/ConsentAsk.cs`**（否决权 · 玩家侧）：
  · **队列**（一次性防互踩）：`M2ChoiceScreen.Request` 在"屏已开／已有挂起请求"时**静默拒收**，而每日政治 tick
    可能同帧抛出多条请求（私盟＋结派＋求配）⇒ 本类**一次只放一条**，闭环后再放下一条；
  · **两种"不消耗"的等待**：① 选择界面被别的入口占用；② **宿主屏不可挂**（战斗／对话／攻城结算／菜单）
    —— 新增 `M2LayerHost.IsHostAllowedNow()`（判据与 `Open` **完全同源**）⇒ 战斗中收到的请求**原地等**，回到地图屏再弹；
  · **三种答复分开落账**：**同意** ⇒ 走调用方交来的 `OnAccept`（照原路）；**婉拒** ⇒ 与 AI **同一条路径**
    （同表 `ConsentEngine.RefusalRelationOf` ＋ 同留痕 `[否决·…]` ＋ `ApplyRefusalRelation`）；
    **ESC／关闭 ＝ 未表态** ⇒ 事不成、**不扣关系**（与"婉拒"区分），本次作废并进冷却。
  · **冷却**：`AiActionLedger.PactAsk` / `FactionAsk`，同国同事由 **30 天**内不追问（防每日刷屏：拒绝后关系掉一档，往往仍够门槛）。
- **接线（三条 AI 主动路径；已核查"玩家被施加"的现存路径只有这三条）**：
  · `TryFormPacts`（**私盟**）：任一方是玩家家 ⇒ 先问玩家 ⇒ 应允才结（`ApplyPlayerPact` 复核后落账）；
  · `UpdateFactions`（**结派**）：**拉玩家入伙**与**与玩家合立新派**两条分支 ⇒ 先问玩家；
  · `RoyalMarriageAsk`（**赐婚·求配**）：改走统一队列 —— 顺带修掉一个真 bug：原先直接 `M2ChoiceScreen.Request`，
    屏被占用时**被静默拒收** ⇒ 求配白丢（弹都弹不出来）。
  · 诚实备注：**吸收（#1）与征调（#2）没有 AI→玩家的路径**（这两条只有"玩家发起"方向）⇒ 本批无需接线，
    待将来出现 AI 主动方向时，直接调 `ConsentAsk` 即可（闸口已通用）。
- **两个"唯一落点"抽出来（防数值漂移）**：私盟 `FormPactRow`／派系 `JoinFactionNow` / `FormFactionPair`
  —— **AI-AI 即时落账**与**"玩家应允"回调**共用同一段（含留痕与播报原文）；另配复核入口
  （`ApplyPlayerPact`／`ApplyPlayerJoin`：等答复期间局面会变 ⇒ 先复核再落，未过则如实留痕不落账）。
- **婉拒后果表进引擎**（单一数据源）：`ConsentEngine.RefusalRelationOf(kind)`（吸收 10／征调 5／结派 5／私盟 3／赐婚 2／协防 10）
  ＋ `ApplyRefusalRelation`（两族长关系 −N，失败只留痕）。既有调用点的内联写法**保留原样**（不回归）。
- **注册**：`RoundtableSubModule` tick 增 `ConsentAsk.Tick()`（在选择屏 handoff 之后，避免同帧抢屏）；换局复位 7 → **8** 项。
- 验证：编译 **0/0**；测试 **133**（129 过／4 跳过／0 挂）；门禁 **7/7 PASS**（dead-key=0／dead-private=0）；
  已部署 **756,224 B**（标记验真 8 项全 True：`ConsentAsk`／`AskPact`／`AskFactionJoin`／`AskFactionForm`／
  `IsHostAllowedNow`／`RefusalRelationOf`／`ApplyPlayerPact`／`FormFactionPair`）。

---

## [Unreleased] - 2026-10-04（八十六）（**国策异议（#9）＋ 派系主张异议（#10）** · 另立变更案后一次做全）

- **变更案**：`docs/design/变更案-2026-10-04-国策与派系异议.md`（由《否决权》§二 登记的"另立"两项升格而来）。
- **用户口径**（原话）：① "国策……这个是大战略，**只需要知道谁表态不同意就行了**，但是……是**某几个家族**还是**某个派系**，
  这个要**告知决策者**"；② 派系侧 **认同一览 ＋ 退派抗议 ＋ 异议过半改回定位**（三条全上）；③ **一次做全**。
- **#9 国策异议（纯告知 · 不扣代价）**：
  · `DraftGenerator.ReportOpposition`：判据＝**自家最优提案 ≠ 落定档位**（`GetClanProposal`，与"投票支持度"同源）；
  · **归类**：某派**过半成员**不同意 ⇒ 记**派系级异议**（报"派系（N/M 家）"，其成员不再单列）；其余逐家记**家族级**；
  · 留痕 `[国策·异议] {国}「{档位}」表态不同意 N 家｜派系级：…｜家族级：…` ＋ 决策者**左下角通知**一行；
  · **钩子有意偏离 §四**：不在 `Council.cs` 落定瞬间，而在 `StateManager.DailyUpdate` 每日块（内存快照去重）——
    因为**玩家当君主**时那里的决议是**暂定**的（随后被 `RoundtableUI.FinalizeResolution` 覆盖）。
- **#10 派系主张异议（三条全上）**：
  · **① 认同一览**：派系现状（全表）成员行带**主张距离**，并加 **【离心】N/M 家点名**（判据 `DissentMembers`）；
  · **② 退派抗议**：成员在**离心带（距离 2~3）**可**当面退出**（关系 −5 ＋ 留痕 ＋ 本国播报）。
    AI 侧在 `UpdateFactions` 退出检视环内按 `ProtestWanted`（**荣誉/仁慈主导 ⇒ 抗议**，算计主导 ⇒ 忍）裁决，每派 30 天至多一次；
    玩家侧＝派系现状菜单新行「退派抗议」（判据 `PlayerFactionProtestBlockReason`，与执行入口同源两道闸）；
  · **③ 异议过半 ⇒ 定位被迫回退**：非领袖成员中离心者**过半** ⇒ 三标签**退回上次快照**（`ReAlignFaction` 调整前写入 `PrevStance*`）
    ＋ **纪律下限清零**（托底解除 ⇒ 凝聚力按实际从属度回落 ＝ 领袖"受罚"的具体形态）＋ 30 天冷却（兼防"回退→改回→再回退"死循环）。
  · **三级滞回**（防抖的设计核心）：进派 ≤1 ／ **离心（可抗议）≥2** ／ 自动退派 ≥4（既有，逐字不变）。
- **存档**：`ClanFaction` 新增 5 个 `SaveableProperty`（`PrevStancePol/Mil/Eco`、`LastReAlignDay`、`LastProtestDay`）——老档读入为 0（＝中庸/无冷却）安全。
- **不新造本地化键**：新文案一律 `Localizer.Pick(中, 英)`（与 `ConsentAsk` 同口径）。
- 验证：编译 **0/0**；测试 **133**（129 过／4 跳过／0 挂）；门禁 **7/7 PASS**（dead-private=0／**dead-save=0**）；
  已部署 **765,440 B**（标记验真 11 项全 True：`ReportOpposition`／`DissentMembers`／`ProtestWanted`／
  `PlayerLeaveFactionProtest`／`PlayerFactionProtestBlockReason`／`[国策·异议]`／`[派系·异议]`／`PrevStancePol`／
  `LastReAlignDay`／`LastProtestDay`／`【离心】`）。

---

## [Unreleased] - 2026-10-04（八十七）（**口径澄清：国策异议 ≠ 推行代价** · 用户追问后补）

- 用户问："国策异议不是原本就有惩罚么，我记得是要额外的影响力或者钱才能推行？" ⇒ **是两套机制，不是一套**：
  · **谁不同意** ＝ 本变更案 #9（`ReportOpposition`）：纯告知，**不叠加任何代价**；
  · **推行多贵** ＝ 既有 `ResolutionCost`（**2026-09-10 定策**）：**逆国情／逆国家精神**硬推 ⇒ 乘子 0.5~3.0，
    再乘**家族体量**（1~6）与**政体**（专制 0.85／寡头 1.15）；档位基础价 骚扰 30／袭击 50／远征 80／大远征 150（建设/防御 0）；
    远征可 50%、大远征可 **100%** 用第纳尔替代（默认 1000 金 = 1 影响力）。
  · **已废除**：旧"起手 100 ＋ **反对派影响力之和 × 对冲比例**"动态模型（见 `DraftGenerator.cs` 尾部注释）
    ⇒ "**反对派越多 ⇒ 推行越贵**"今天**不成立**；若要恢复需推翻 2026-09-10 定策（已登记在变更案 §附二，**暂不做**）。
- **实现同步**：`ReportOpposition` 的留痕与左下角通知**都带上代价参照**（`本次推行代价（基础影响力 X｜逆势乘子 ×M）`）
  —— 决策者一眼看全"**谁不服 ＋ 这次花了多少政治资本推的**"。
- 文档：变更案补 **§附二 · 与"推行代价"的分界**（对照表 ＋ 已废除项 ＋ 恢复条件）；后果表与实测清单 §十三 的"不扣代价"
  改为准确表述"**不叠加代价**"。
- 验证：编译 0/0；测试 133；门禁 7/7 PASS；已重新部署（读数见 `项目报告.md` 最新行）。

---

## [Unreleased] - 2026-10-04（八十八）（**四件套时效检测 ＋ 回填** · 用户："我估计里面有很多过时内容了"）

- **检测报告**：`docs/reviews/四件套时效检测-2026-10-04.md`（含**事实基线**、**已修逐条**、**待修 12 项**、方法论留痕）。
- **先核事实再动笔**：探查结论报"最新发版 v1.2.2"，**回原文核对后纠正** —— 对外包实为 **`v1.2.4`**（v1.2.2 只是 CHANGELOG 里最后一个 `## [x.y.z]` 节）；
  `<Version>` 冻结 **`v1.2.0.0`**（2026-09-25 起与对外解耦）；门禁 **七道**（`tools/audit/`）。
- **本轮已修（五份文档）**：
  · `蓝图.md`：版本／渠道校正；**四处"原生弹窗保留兜底／MCM 一键回退"作废**（→"2026-09-29 删除，挂层失败＝回调取消口"）；"三线在制／未发版"→**已随 v1.2.2 转正**；
    模块总览补 M2Text 与表态确认页；旧代价模型（起手 100＋对冲）→**四因子公式**；§4.7 补家族体量/政体乘子；战况追踪器类名统一 `RoundtableWarTracker`；
    `SubModule.xml`/目录树纠正；在制清单状态纠正；**新增 §4.9 否决权与玩家表态／§4.10 国策与派系异议／§4.11 自绘纯文本页**（此前完全缺项）。
  · `项目报告.md`：速览日期；`-c Debug` → **`-c Release`**；"原生兜底建议先留"→**已了结**；五特质/分封V2 的"双轨并行/开关默认关"→**已转正、开关与旧轨已删**；远征调参与游说余额两条待办 →**已闭环/已解决**。
  · `代码规范.md`：四道门禁 →**七道**；`<Version>` v1.1.0.0 →**v1.2.0.0**；"按开关走自绘/原生"→**唯一自绘入口**；挂层失败遗留项 →**已定案（取消口，不回退原生）**；重复文件名订正。
  · `文本规范.md`：铁律一改**两式并行**（`Get(key)` ＋ `Pick(中,英)`）；"先补表再落地"→补表是术语约定、**不为文案加键**；"由您定夺须统一"→**已统一**。
  · `项目介绍.md`：门禁清单 →**实测七道**。
- 登记：变更案《国策与派系异议》§附二注"**反对派加权：用户 2026-10-04 明确不急做**"。
- 剩余待修 12 项已全部落纸（报告 §三），下一轮按清单推进即可。

---

## [Unreleased] - 2026-10-04（八十九）（**四件套检测 · 第二轮：待修 11 项清零**）

- **蓝图.md**：① §4.2 触发表**补三行** —— `Manual`（御前会议·玩家主动召集）／`TargetExpired`（政策复核·目标超时未达成）／`ObjectiveReached`（停战复核·目标已达成），并把 `GreatExpeditionExpired` 一并列全（枚举现有 8 成员，与代码核对一致）；② 行为类名 `StrategicCouncilBehavior` → **`RoundtableBehavior`**；③ 三条"已发现"（用钱替代对玩家无效／`FinalizeAuction` 原子性／死分支）加 **2026-10-04 复核注**；④ "评议会仅由会期自动触发"加**历史限定**（现为战况驱动 ＋ `Manual` 正式入口）；⑤ 权威文档节删不存在的"成果"节。
- **项目报告.md**：① 起手式"五道门禁"→ **七道**，并补**新脚本名与一行跑法**（`audit-all.ps1 -Repo … -Tests -GameDir …`）；② L42 编译节**全行重写**（旧 DLL 数字只作追溯，判"是否编进去"一律看 `audit-deploy.ps1` 实跑）；③ 键数 690 → **以 `audit-keys.ps1` 实跑为准**；④ 历史留档指引：`v1.2.0.0/482a35a` → **现行 `v1.2.4`**、批次指针 `㉔~㊴` → **顶部**；⑤ `RoundtableReason` 枚举**补三入口**；⑥ **文档读法**刷新（`docs/design` 12 份在制 ＋ `docs/reviews` 复盘 ＋ `docs/core` 四件套）。
- **代码规范.md**：删代码专项规约前加两条**前置说明**（门禁改名七道；**改码一律编辑器工具**，脚本仅在编辑器做不到时用）。
- **文本规范.md**：新增 **§2.9 否决、表态与异议**术语表（否决权／有人要你表态／婉拒／未表态／国策异议／派系级·家族级异议／离心／退派抗议／领土防御·机动攻击，共 9 词）。
- **项目介绍.md**（对外讲稿）：功能节补 **§10 表态与异议**（有人要你表态 ＋ 国策异议告知决策者）与 **§11 派系里的异议**（认同一览／退派抗议／异议过半回退）。
- **归档决定**：已收官案件**不做文件移动**（`docs/design` 互相引用面广）——原地保留 ＋ 标注"已收官待归档"；真要归档须连带改引用（另立任务）。
- 验证：纯文档批次（无代码改动、无需重编/重部署）；工作区干净、已推送。

---

## [Unreleased] - 2026-10-04（九十）（**异议罢免领袖** · 批次二开工；复决按用户口径**不做**）

- **用户拍板（四条）**：① 触发线＝**人头过半**（照现有异议线，同一把尺）② 被罢免者 **90 天后可再当选** ③ **政体乘子现在就落字段** ④ 政体大修范围**还没定**（先把罢免做完）。
  另有明确口径：**不做"投票阶段复决"** —— 理由不是逻辑复杂，而是"**对玩家来说太复杂**"。
- **设计**：罢免门槛 ＝ **离心成员 ÷ 非领袖成员 ＞ 0.5 × 政体乘子**
  —— **联邦 0.8（＞40%）／议院 1.0（＞50%）／寡头 1.2（＞60%）／专制 1.5（＞75%）**；
  离心沿用 `DissentMembers`（与本批之前的"异议过半 ⇒ 定位回退"**同一把尺**）。
  **两件事分开**：回退管**主张**（改三标签）、罢免管**人**（换领袖），互不依赖、日志各写各的。
- **落地**：
  · `GovernmentProfile` 新增 `FactionRecallThresholdScale`（默认 1.0＝中立值，未启用政体时行为**逐字同旧**）；四政体各设 0.8/1.0/1.2/1.5。
  · `ClanFaction` 新增 3 个存档字段：`LastRecallDay`／`DeposedLeaderClanId`／`DeposedDay`。
  · 常量与判据（`ClanPolitics.cs`）：`FactionRecallBaseRatio`(0.5)／`ReElectionCooldown`(90)／`Cooldown`(90)／`RelationPenalty`(10) ＋ `FactionRecallThresholdRatio` ＋ `IsUnderRecallCooldown`。
  · **AI 三日检视**：`UpdateFactions` 末尾逐派 `TryRecallFactionLeader`；**唯一落点** `ExecuteRecall`（与玩家发起共用）。
  · **重选规则**：`RefreshFactionLeader` 增一行 —— **被罢免者 90 天内跳过**（否则"影响力最高者当选"会让他在下次成员变动时**原样复辟**）。
  · **玩家侧**：`FactionRecallBlockReason`（UI 判据）＋ `PlayerRecallFactionLeader`（**多数决，不走 `ConsentEngine`** —— 罢免不是谈判）；
    派系现状菜单新行「**发起罢免**」（可用/灰置两态，写明离心进度与门槛）；全表新增 **【罢免】** 状态行（门槛／冷却／前领袖重选中）。
- **与政体大修的关系**（用户："这块工作要和政体大修在一起"）：凡政体相关数值**只经 `GovernmentProfile` 读写**（不散落常量），
  且 `FactionRecallThresholdRatio` / `ExecuteRecall` 是**单一入口** ⇒ 大修时替换实现即可，不动调用点。
- 验证：编译 **0/0**；测试 **133**（129 过／4 跳过）；门禁 **7/7 PASS**（dead-private=0／**dead-save=0**）；
  已部署 **771,584 B**（标记验真 **13 项全 True**：`FactionRecallThresholdScale`／`FactionRecallThresholdRatio`／`IsUnderRecallCooldown`／
  `TryRecallFactionLeader`／`ExecuteRecall`／`FactionRecallBlockReason`／`PlayerRecallFactionLeader`／`LastRecallDay`／
  `DeposedLeaderClanId`／`DeposedDay`／`[派系·罢免]`／`【罢免】`／`发起罢免`）。

---

## [Unreleased] - 2026-10-04（九十一）（**政体大修 · 设计骨架成稿（未开工）**）

- **用户起意**："目前的政体基本上是**数值加成的原始方向**，实际完成的政体应该影响 MOD 的**方方面面**" ⇒ 先出《政体现状盘点》再讨论。
- **两轮讨论定框架（已拍板）**：
  ① **定性**：专制＝君主封建／寡头＝分封封建／**共和（原"议院"）**＝古典议会／联邦＝地方联合；
  ② **每档一个"招牌玩法"**（用户原话："把每个政体定一个核心优势玩法，然后我们就在这个核心优势玩法上做强化"）——
     **专制＝褫夺·君恩／寡头＝联姻／共和＝立族／联邦＝协防**（四块**恰好都是今天"零政体参与"的机制**：一人一个、谁也不抢）；
  ③ **一强 ＋ 一弱 ＋ 其余中性**（不逐格优化/劣化）；
  ④ **改名只改显示名**：**议院 → 共和**（其余三档名字不动）；**枚举名一个字不动** ⇒ 老存档/改革界面/日志全兼容。
- **新增需求（用户点名必须做）**：**君主退位机制** —— 理由："除了专制政体的君主稳固性很高外，其余三个制度的君主**可变换性都很高**"。
  草案：触发按政体（专制**几乎不能被逼退**／寡头**大族逼宫**／共和**表决**（与 `ReformBlockReason` 同尺）／联邦**邦联推举**），
  新君按政体（同族世袭／大族推举／表决第一／各邦推举）。
- **关键技术结论（已核对依赖面）**：原生 `RulingClan` 全仓被引用 **176 处**（联姻 37／君恩 35＋UI 18／分封 18／…）⇒
  **走"制度侧自建 ＋ 执行时调一次 `ChangeRulingClanAction`"**（176 行不改，读到的就是新君），**必配 MCM 一键开关**兜底（原生换君有崩档风险）；
  仓里**零先例**（无换君/执政家族代码）。
- **产物**：`docs/design/政体现状盘点-2026-10-04.md`（21 维字段 × 四档取值 × 消费点 ＋ 未接入模块清单）＋
  `docs/design/变更案-2026-10-04-政体大修.md`（总纲／四档招牌表／退位机制／落点清单／**四批计划**：①改名＋档案列 ②四块招牌规则改造 ③退位机制（高风险）④硬编码收口）。
- **状态**：**设计成稿、未写代码**（等批次开工）。

---

## [Unreleased] - 2026-10-04（九十二）（**政体大修 · 批一：改名（议院→共和）＋ 档案新增列**）

- **用户口径**（本轮）："先做1，然后我们讨论2"（＝先做改名与档案列，再逐块谈招牌机制）。
- **改名（只改显示名，成本最低的一条路）**：
  · `GovernmentTypes.Senate`：`Name` **议院 → 共和**、`NameEn` **Senate → Republic**；摘要改 **"贵族共和：…"／"A republic of nobles: …"**；
  · **枚举名 `GovernmentType.Senate` 一个字未动** ⇒ 老存档、改革界面、日志**全兼容**；
  · **MCM 提示键 `crt_hint_enable_gov` 四份同步**：CNs XML／EN XML（`Oligarchy / Senate /` → `Oligarchy / Republic /`）＋ `RoundtableSettings` 内的回退文案；
  · **全仓"议院"清零**：另含 6 个源文件的注释（`DraftGenerator`／`ClanPolitics`／`Pacts`／`StateManager`／`StrategicCulture`／`PoliticalEcologyUI`）。
- **档案新增 5 列（批一纪律：只落字段、全默认中性、零读取点）**：
  `GraceClosureScale`（专制·褫夺君恩闭环）／`MarriageTierPenaltyScale`（寡头·门第）／`FoundationVoteRequired`（共和·立族表决）／
  `ReliefToNeighbors`（联邦·协防邻邦）／`AbdicationMode`（**批三**·退位模式 0/1/2/3）。
  ⇒ **行为与改动前逐字一致**（代码规范 §六：新增机制不得改变既有行为）；批二/批三接线时才赋四档取值。
- **文档同批**：`政体现状盘点`／`变更案-异议罢免领袖`／`蓝图`／`文本规范`／`项目报告` 里的"议院"统一为"共和"；
  `变更案-政体大修` 落点清单的字段名与实际实现对齐（`ReliefNeighborMode` → **`ReliefToNeighbors`**）＋ 批一进度行收口。
- 验证：编译 **0/0**；测试 **133**；门禁 **7/7 PASS**（`tables` 亦过；唯一 warn ＝ 发布包旧 DLL，与本次改动无关）；
  已部署 **772,608 B**；验真 6 项全 True（`共和`／`贵族共和`／`Republic`／5 个新字段），且**旧名 `议院` 在 DLL 里已绝迹**（反证）。

---

## [Unreleased] - 2026-10-04（九十三）（**政体大修 · 批二 · 专制块：皇室吸纳 ＋ 君恩数值层**）

- **用户设计**（"专制政体的赐婚效果反过来"）：皇室不再只把女性嫁出去（丢人），**也把封臣家的人吸进来**
  —— 用户原话："专制政体不止可以让其他封臣家族的男性入赘，也可以外娶，**走入赘的同一个通道**。"
- **落点：`MatchmakingEngine` 的 partial 新文件 `Core/MatchmakingEngine.Intake.cs`**（不新建独立引擎）：
  · 候选＝`FindEligible`／`StillEligible`；**成婚＋归宗＝`Marry(a, b, receiver: RulingClan)`**
    —— 它自带"两位都落在接收方"＋跳过族长 ⇒ **原计划的"抽 `MigrateHero` 共用"经核对不必要**
    （`MigrateHero` 一字未动；吸纳与嫁女走**同一个** `Marry`）；
  · 意愿＝`MatchWillingness.Score`（与嫁女同式，界面与 AI 共用 ⇒ 界面上写的意愿就是 AI 用的那个数）。
- **数值（用户六条裁决）**：关系 **+30**／君恩 **+3**（高于嫁女的 +20/+2，"皇室血脉中从此有对方家族血脉"）；
  被选者本人 ↔ 君主 **+10**；**婉拒 ⇒ 关系 −30 ＋ 不忠 +2**（"回绝皇室赐婚＝宣告不忠"）；
  **冷却 84 天（＝一年一次）**；门第闸 **Tier ≥ 2**；非族长／非唯一成年男丁／未婚 ≥18／关系 ≥0。
- **只存在于专制**：档案新增 `GovernmentProfile.RoyalIntakeEnabled`（默认 false，**只专制为 true**）——
  机制开关落在**档案**上，不按枚举名写死（单一数据源）。
- **君恩数值层**（用户口径："只做数值调整不做机制调整"）：`RoyalFavorLayer` 加**按政体缩放**的重载
  （旧单参 API 原样保留 ⇒ 其余三档与既有测试零回归）：专制 `GraceClosureScale = 1.5`
  ⇒ 君恩 **2%→3%/点**、派系豁免门槛 **2→1**；两处调用点（投票支持度／派系豁免）传档案值。
  ✗ 明确不做：协防处新读君恩、褫夺"震慑"外溢、上下限 clamp。
- **接线**：① 玩家君主入口＝**「恩典」L2 第四行「吸纳」**（专制专属；**一级"御前会议"恒四项未动**）
  ＋三步向导（方向 → 家 → 人；不合闸的行置灰写明原因；③ 写明意愿与"会婉拒"）；
  ② AI 君主走 `StateManager` 每日管线（选家＝门第高＞影响力高＞关系冷；挑人＝等级高者优先；**成事与婉拒都记冷却**）；
  ③ 目标是玩家家族 ⇒ 入 `ConsentAsk` 队列（事由 `RequestKind.RoyalIntake`；婉拒 **−30** 读同一张后果表，
  不忠 +2 走 `OnRefuse` 的唯一落点 `NoteRefusal`；**ESC ＝ 未表态不扣关系**，同批次四口径）。
- **留痕**：`[吸纳] {国} 君主 {君} 收纳 {家} 的 {人}（入赘／外娶，与皇室 {皇} 成婚）｜关系 +30｜君恩 +3`；
  婉拒：`[吸纳] {家} 婉拒皇室吸纳：关系 −30、不忠 +2`（新 Localizer 键 `obedience_reason_royal_intake_refused`，中英各一份）。
- 验证：编译 **0/0**；测试 **142（138 过／4 跳过／0 挂；+9 新断言）**；门禁 **7/7 PASS**；
  已部署 **788,480 B**；标记验真全 True（`吸纳`／`入赘`／`外娶`／`TryAutoIntake`／`ApplyIntake`／`NoteRefusal`／
  `RoyalIntakeEnabled`／`ExemptThreshold`／`IntakeDirection`／`RoyalForIntake`／`royalintake`／不忠事由键）。
- **诚实清单**（待实测）：① "**男丁进皇室**"是首次上线的方向（嫁女是反向）——进游戏看家族界面／部队归属／原家族状态；
  ② 玩家被选方弹页三种答复的完整回路；③ 与"立族随迁"撞同一天的边界。

---

## [Unreleased] - 2026-10-04（九十四）（**政体大修 · 批二 · 寡头步①：望族榜 ＋ 全链路可见性**）

- **用户设计**（原话）："寡头重要的是让玩家不论是在封臣状态还是君主状态，都能感觉到自己提议的**分量**
  （前提是玩家是望族）……我认为寡头的特殊机制应该是**三族共治**。"
  ⇒ **寡头独有机制由"联姻织网"改为「三族共治」**；**联姻回基线**（不做门第 −8、不做倾向生成）。
- **望族分**（用户公式，`ClanRankEngine`）：
  **存活成员总数 ×3 ＋ 可调用人数 ×2 ＋ 可用部队数（`Clan.Tier`）×1 ＋ 当前影响力 ÷500**；
  可调用人数 ＝ 成员总数 − 封地数（下限 0；封地＝城镇＋城堡）；
  影响力项＝**抗原生"家族成员补充"造成的权重失稳**（用户点名，归一为每 500 影响力 1 分）。
  三席＝降序前 3（不足 3 家有几家算几家；同分按 StringId 定序**防每日抖动**）；**皇室不特殊**。
- **可见性**（"分量感"的落点）：
  · **会议头**诊断行加 `｜望族 A(34.2)／B(28.9)／C(25.0)｜你家第 N`（**非寡头一个字符都不加** ⇒ 关态逐字同旧）；
  · **政治生态页**追加 `【望族三席】…｜你家第 N（{分}，差 X 分进三席）`（接在 `LedgerSummary` **之外** ⇒
    不受案一/案二开关影响；非寡头 ⇒ 空串）；
  · **易席点名**：`[寡头] 望族易席：进 …｜出 …｜新三席 …`（**内存态基线** ⇒ 不新增存档字段；换局/读档后首日静默）。
- **档案**：新增 `GovernmentProfile.ThreeClanRule`（默认 false；**只寡头为 true**）⇒ 机制开关落在档案上，不按枚举名写死。
- **注册**：`StateManager` 每日管线加 `ClanRankEngine.NoteReshuffle(kingdom)`（非寡头直接返回，零动静）；
  换局复位 8 → **9** 项（"望族榜"）。
- **本步不改议事行为**（只多显示）—— 三族共治本体（提案权／表决"投入分胜负"／附议搁置／君恩两段锁 A＝3·B＝8／
  分封裁定）是**步②**。
- 验证：编译 **0/0**；测试 **148（144 过／4 跳过／0 挂；+6 新断言：公式／权重次序／可调用下限／三席与门槛常量）**；
  门禁 **7/7 PASS**；已部署 **794,112 B**；标记验真全 True（`望族三席`／`易席`／`ClanRankEngine`／`ThreeClanRule`／
  `PowerScore`／`NoteReshuffle`／`OligarchySummaryForPlayer`）。

---

## [Unreleased] - 2026-10-04（九十五）（**政体大修 · 批二 · 寡头步②：三族共治本体**）

- **用户设计**（原话）："所有的国家相关讨论都由实力排名第一二三名的家族来决定，如果皇室的家族实力不足，
  那么自然会退化为**盖章机器**……一个望族**亏欠**了君恩，那么在提案的时候就只能**跟随皇室的决定**并且不能做出拒绝；
  而当望族**持有大量君恩**的时候，**皇室也不能违背望族的意愿强行推行国策**。"
- **新 `Core/OligarchyRule.cs`**（三族共治的**唯一判据**；只在寡头生效 ⇒ 其余政体一个比特不变）：
  · **只算三席**：判定只遍历 `ClanRankEngine.TopClans`（其他家族的支持**不参与**）；
  · **投入影响力分胜负**（用户裁决）：**支持方投入之和 ＞ 反对方投入之和 ⇒ 通过**；
    "支持"的判据＝**支持度押满**（≥ `ProposerSupport` —— 与代码自身的语义一致：提案者自持拉满、
    被游说者"等同押上影响力附议"、A 段跟随的望族也只在这一档押满）；
    ⚠️ 刻意**不按 `> 0` 判**（任何一家对任何档都可能有非零自然支持度，那会把中立误算成支持）；
  · **无人附议 ⇒ 搁置**（＝"非望族君主的案须望族附议"）；
  · **君恩两段锁**：**A 段（君恩 ≥3）** ⇒ 该望族**票跟随皇室**（`TryBoundSupport`：只支持皇室那一档、其余 0
    ⇒ "不能拒绝"）；**B 段（君恩 ≥8）** ⇒ **功高震主** ⇒ 它反对时**直接阻塞**，且**不再受 A 段约束**
    （欠太多 ⇒ 反成资本，与用户的两段口径一致）。
- **改动面（三处判据统一，**预览＝结果**）**：
  · `DraftGenerator.BuildClanSupport`：A 段锁（读 `OligarchyRule.TryBoundSupport`，**唯一落点**）；
  · `DraftGenerator.Adjudicate` ＋ **新 `Adoptable(kingdom, state, res, out why)`**：寡头走三席判定、
    其余政体走档案阈值（未启用政体 ⇒ 回落常量 ⇒ 行为不变）；AI 裁定与**君主提案**都过同一道闸；
  · `M2CouncilSelectScreen`：**预览用同一个 `Adoptable` ＋ 同一条 A 段规则**；政体行在寡头下**不显示阈值**，
    改显示"寡头 · 三族共治：三席榜｜三席投入多者胜"。
- **君主提案也要过三席**（`GeneratePlayerResolution`）：被搁置 ⇒ 退回内政建设并**如实留痕**
  （`[搁置] … 君主提案「X」未过三席：{why}（退回内政建设）`）—— **只寡头走这一步**，其余政体"君主提案即决议"不变。
- **分封（用户裁决"覆盖圆桌决议、分封"）**：寡头下**地只在望族三席之间分配** ——
  玩家申领（`FiefAuctionEngine.Request`：非三席不受理 ＋ 通知）与 AI 申领候选（`FiefAuctionEngine.Auction`：非三席不进候选）
  同一个闸；**竞标与结算沿用既有规则**（三席之间拍价），皇室只盖章。
  *（口径登记：非三席**仍可提交动议**，但没有望族附议就会搁置 ⇒ 实质＝"必须去游说" —— 与用户"其余家族只能游说"一致。）*
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **797,184 B**；标记验真全 True
  （`OligarchyRule`／`TryBoundSupport`／`Verdict`／`Adoptable`／`RulerProposal`／`三族共治`／`搁置`／`功高震主`／`三席`）。
- **待实测（诚实清单）**：① 三席判定在真实会议里的手感（投入数值是否够直观 —— 日志已写 `支持投入 X ＞/≤ 反对 Y`）；
  ② A/B 两段锁的稀有度（A=3、B=8）；③ 分封"三席互拍"的频率（若长期只有一家够格，说明闸偏紧）。

---

## [Unreleased] - 2026-10-04（九十六）（**政体大修 · 批二 · 共和：派系表决（判据轮）**）

- **用户复议**（原话）："共和政治最出名的问题……是**拉帮结派的派系斗争**"、"着眼于**派系壮大及互相倾轧**"、
  "共和政体的立族出来的新家族要比其他家族更强" ⇒ 独有机制由"立族表决"扩为**派系表决**；
  原骨架的"代价＝流程慢"**降为配套**。
- **新 `Core/RepublicRule.cs`**（共和的唯一判据；只在共和生效）：
  · **圆桌决议按派系票裁**：**支持派系影响力之和 ＞ 反对派系**（复用 `FactionInfluenceSum`）；
    派系立场方向**复用 `TryDraftStanceBonus`**（一致⇒支持／中性⇒弃权／相悖⇒反对 —— 与改革、立族门槛**同一把尺**）；
    被游说/押满的派系**记支持**；**散户**（无派系家族）保留独立票、**押满才计入**（≥ `ProposerSupport`）；
    **无人附议 ⇒ 搁置**（与寡头同口径）；**无派系／开关关 ⇒ 退回基线**并留痕（`（… ⇒ 本档按基线裁决）`）。
  · **立族动议同法**：共和下**取消"谨慎驳回／强硬照推"分流** ⇒ 直接照票数裁（`[派系表态] … 交付共和·派系表决`）
    —— **君主不能独断**；**非共和的分流一字未动**。
- **档案（7 个新参数，默认＝现行 ⇒ 其余政体逐字同旧）**：`FactionVoteDecides`（只共和 true）、
  `ClanFoundCostScale 1.5`（**待接线**）、`ClanFoundRateLimitDays 10`、`MotionExpiryDays 14`、
  `FactionJoinRelation 15`、`FactionBreakRelation 10`、`NewClanTier 3`、`InjectNpcCount 4`。
- **新族更强（已落地）**：立族**唯一那处反射**改取档案 `NewClanTier`（共和 3；其他档仍 2）；
  注入 NPC 数改取档案 `InjectNpcCount`（共和 4；其他档仍 3）—— 注入方法加数量参（传 0 ⇒ 回落常量，老调用零改动）。
- **门槛按档案落地（判据与日志同源）**：成立限速（`FoundRateLimitDaysFor`：判据 ＋ 两条日志）、
  动议时效（判据 ＋ 两条日志 ＋ 玩家通知）、**入派门槛**（`FactionJoinRelationFor`：判据 ＋ 留痕）、
  **退派线**（`FactionBreakRelationFor`：自动退派 ＋ 玩家侧拦截提示）。
  ⚠️ **登记**：用户口径"门槛压到 15"指**入派**；退派线若也停 15（入＝出）会**每日反复进退抖动**，
  故共和档退派线同步下调到 **10**（保 5 点滞回带）。
- **皇室**：**无特权**（不额外加权、不额外否决）；皇室＝派系领袖时该派系票归它 ⇒ **涌现**（派系立场由成员影响力加权漂移）。
- **同批内仍待做（如实登记，见变更案 §10.3）**：① **游说派系化**（UI 列派系 ＋ 成败＝派系间关系 × 目标一致性）；
  ② **立族成本 ×1.5**（`SourceSupportGold` 有 30 余处使用，含 6 处界面文案/置灰判据 ⇒ 必须一并改，否则出现
  "界面说 50000、实际收 75000"的**文案/行为漂移**）。
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **801,792 B**；标记验真全 True
  （`RepublicRule`／`TryVerdict`／`FactionVoteDecides`／`NewClanTier`／`InjectNpcCount`／`FactionJoinRelationFor`／
  `FoundRateLimitDaysFor`／`派系表决`／`君主不能独断`）。

---

## [Unreleased] - 2026-10-04（九十七）（**政体大修 · 批二 · 共和：游说派系化 ＋ 立族成本 ×1.5**）

- **游说派系化**（用户口径："共和政体下的表决……包括游说也不用家族，直接用派系"）：
  · `RoundtableUI.ShowLobby` 在共和下**列派系**（不再列家族）；列旁写明 `{N} 家｜合力 {影响力}`；
  · **能不能拉得动 = `RepublicRule.CanLobbyFaction`**：**目标一致性**（该派立场对本案档位——
    相悖（`TryDraftStanceBonus` ×0.6）即"谈不拢"）＋ **派系间关系**（`FactionRelations.Distance` 三轴距离
    ≤ `LobbyMaxFactionDistance`(1) —— 散户无派系则无此项）；
  · **已支持（立场一致 ×1.5）／谈不拢 ⇒ 置灰并写明原因** —— 避免"付了钱没效果"这种最坏体验；
  · 选中 ⇒ **展开为该派全体成员**交给既有 `_lobbiedClans` 链路（**下游零改动**，拉就拉整派）；
    费用＝成员数 × 单价（界面明码）。
- **立族成本 ×1.5（共和）** —— 新 `ClanFoundationEngine.SourceSupportGoldFor(kingdom)`（读档案 `ClanFoundCostScale`）：
  · 作为**唯一入口**贯穿：**判据**（`SourceCanAffordSupport` 加可选 `kingdom` 参；`Motion` 的钱轨可行性）
    ＋ **扣费**（`PaySourceSupport` 加金额参，应付/实付日志同步）＋ **留痕**（提案/裁决/成立/资金支援各日志）
    ＋ **界面**（`ClanMotionUI`／`ClanMeetingUI` 全部文案与按钮置灰判据）；
  · ⇒ **不会再出现"界面说 50000、实际收 75000"**的文案/行为漂移（本项目明令禁止的那一类）。
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **805,888 B**；标记验真全 True
  （`SourceSupportGoldFor`／`CanLobbyFaction`／`LobbyMaxFactionDistance`／`游说 · 派系`／`谈不拢`／`本来就支持本案`）。
- **共和块至此全部落地**（判据 ＋ 游说 ＋ 新族 ＋ 门槛 ＋ 成本）；**批二只剩联邦**。

---

## [Unreleased] - 2026-10-04（九十八）（**政体大修 · 批二 · 联邦：私盟网络**）

- **用户裁决**（原话）："联邦的游玩风味应该着落在**私盟**上"；"私盟是排他的……**联邦体制下可以签订两份相同类型的私盟**"；
  "**联邦状态下政治动荡会更频繁（离心力更强），派系会更难维持**"；"**皇室是最大的私盟头子**"。
  ⇒ 骨架里的"独有机制＝协防邻邦"**改为「私盟网络」**（协防版搁置留档）；"皇室地位更易受冲击"⇒ **留到批三**。
- **网络层**（档案 9 个新参数，默认＝现行 ⇒ 其余档逐字同旧）：
  · `MaxPactsPerClan 3`（现行 2）＋ `MaxPactsPerRulingClan 4`（"皇室是最大的私盟头子"）；
  · `MaxPactsPerKind 2` —— **基准为 1 ＝ 按类型排他**（"有一份军事私盟不能再签军事私盟"）；
  · **离心更高**：`DisloyaltyScale` **0.70 → 0.875**（×1.25）、叛国阈值 **+3 → 0**（收回宽容）；
  · **派系更难维持**：`FactionCohesionDecayPerDay 1.0`（⑤ 凝聚力每日额外衰减，放在**纪律托底之前**）；
  · 缔结门槛 30 → 15（已有）、弱项不动（`ArmyBoost 0.85`／孤家寡人减半）。
- **三轨增强**（联邦）：
  · **军事**：① 拉军团影响力**清零**（`PactArmyCostFactor 0`，`ArmyPactCostPatch` 改读档案；非零折扣仍保底 1）
    ② 每份军事盟 **部队规模 +10%**（政治盟取半 ⇒ +5%）。**⚠️ 兜底登记**：原计划的"家族部队**栏位** +1"
    **未落地** —— 原生 `Clan.PartyLimit` 无可 patch 模型（DLL 扫描证实）⇒ 按事先登记的兜底退为**部队规模**，**不静默**；
  · **经济**：**繁荣 +20/日/封地**（硬数值）⇒ 一张抵普通远征 −15 还剩 5，**三张全抵大远征 −60**（与上限 3 成对）；
  · **政治**：**忠诚 签约即 +2**（一次性）＋ **每日 +0.2**（对齐繁荣比例）。
- **新增落点**：`PactCapOf`／`PactKindCapOf`／`PactKindCountOf`／`PactDailyFiefBonus`／`ApplySigningLoyalty`
  ＋ 档案键 `pact_reason_same_kind`（中英各一份）＋ `StateManager.ApplyFiefStance` 加"盟约每日封地加成"
  ＋ `PartySizeLimitPatch` 加"盟约部队规模"（先判档案 > 0 ⇒ 其余档整段不进，热路径零开销）。
- **两处基线登记**（诚实）：
  · **按类型排他＝基线补齐** —— 这条规则**此前代码里没有**（只有"每家 ≤2 份"与"同一对唯一"）⇒ 按用户口径补上，**有意的基线修正、非回归**；
  · **文案/行为漂移＝修掉** —— `SignPact` 留痕原写"（每家限 1 份）"而实际上限是 2 ⇒ 改为按真实口径输出。
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **809,984 B**；标记验真全 True
  （`PactCapOf`／`PactKindCapOf`／`PactKindCountOf`／`MaxPactsPerKind`／`PactDailyFiefBonus`／`ApplySigningLoyalty`／
  `FactionCohesionDecayPerDay`／`PactMilitarySizeBonus`／`签约即时忠诚`／`按类型排他`）。
- **批二（四档招牌）至此全部落地**；**剩批三：君主退位机制**（含联邦"皇室地位更易受冲击"）。

---

## [Unreleased] - 2026-10-04（九十九）（**批三 · 君主退位机制**）

- **用户八条裁决**：① 寡头逼宫**不看不满**（"皇室可以用皇恩来强行控制，反而没那个味了"）而看**实力碾压持续**；
  ② **联邦最易**（1/4 家族即启动）；③ AI/玩家都能发起；④ 玩家被逼可抗拒（**内战留作后续批次**）；
  ⑤ 失败 **−100 进血仇**、代价要进 AI 判断、成功**至少五年**；⑥ 新君加门第闸；⑦ 旧君**私盟当场清零、无背盟惩罚**；
  ⑧ **专制也可被逼宫、阈值全档最高**。
- **四模式**（`AbdicationMode`）：**0** 不可被逼退（基线）／**1 寡头·大族逼宫**（望族分 ≥ 皇室 ×**1.5** 且连续 **30** 天）／
  **2 共和·表决**（影响力加权 ≥ **50%**）／**3 联邦·邦联推举**（不满家族 ≥ **1/4** 启动 ⇒ 各邦 1 票 ⇒ 过半）／
  **4 专制·极压政变**（不忠 ≥**8** ＋ 关系 ≤**−50** ＋ 派系覆盖 ≥**2/3**，**全档最高**）。
- **代价与冷却**（用户#5）：失败 **关系 −100（血仇）** ＋ 不忠 **+3** ＋ **90 天**；成功 **420 天 ＝ 五年**（84×5）不得再逼。
- **旧君私盟清算**（用户#7）：退位当场**全部解除、无背盟惩罚、不留污点** —— "你都不是皇室了，谁还理你"。
- **新落点**：`Core/AbdicationEngine.cs`（判定／推举／执行／失败重罚／玩家问询）＋ `RoundtableEngine.DissolveAllPactsOfClan`
  ＋ `KingdomState` 状态槽（`AbdicationDay`／`AbdicationSucceeded`／`DominanceDays`）＋ 档案 5 个新参数
  （`AbdicationMode` 四档赋值、`AbdicationDominanceRatio`／`Days`、`AbdicationSupportFraction`／`ClanFraction`）
  ＋ 政治生态页两个入口（**退位**／**逼宫**）。换君走**原生 `ChangeRulingClanAction.Apply`**（编译实证存在 ✓）。
- **两处登记（诚实）**：① DLL 里 `AbdicateTheThrone`／`IsPlayerKingdomAbdicationPossible` **不在 `Kingdom` 上**
  （宿主未定位）⇒ 玩家主动退位**改用同一条换君通道**；② 玩家侧「抗拒」＝**耗影响力硬顶**（过渡设计，
  **内战批次**接手后可能替换）。
- **零新增 MCM 开关**：回退路径＝政体总开关＋档案 `AbdicationMode = 0`（批三"必须给回退开关"由此满足 ✓）。
- 验证：编译 **0/0**；测试 **148**；门禁 **7/7 PASS**；已部署 **825,344 B**；标记验真全 True
  （`AbdicationEngine`／`DissolveAllPactsOfClan`／`SuccessCooldownDays`／`FailureRelationPenalty`／
  `AbdicationDominanceRatio`／`大族逼宫`／`邦联推举`／`极压政变`／`退位清算`／`逼宫失败`）。
- **⚠️ 待实测（头号）**：**首次换君后的一切**（能否开会/赐婚/褫夺/吸纳、旧君家族正常、界面资格一致性）——
  见变更案 §12.5。**政体大修至此四档齐活 ＋ 换君闭环**；剩"内战"与"硬编码收口"两个后续批次。

---

## [Unreleased] - 2026-10-04（一百）（**政体大修 · 批次收工 ＋ 全仓文本回填**）

- **用户裁决**："内战就暂时不做了，到此为止吧，批次结束，回填并且更新文本" ⇒ 政体大修**正式收工**（四批全落地）；
  **内战／军事政变**登记为**未排期的后续批次**（将来要做时"抗拒＝影响力硬顶"可能被替换）。
- **全仓「议院」复扫**（批一漏网的三处真残留，本批清掉）：`README.md`（批一只扫了 `docs\`）／
  **`release\CalradiaRoundtable\ModuleData\Languages\CNs\crt_strings.xml`**（发布包那份 XML）／
  两份旧变更案（`变更案-2026-09-27-派系立场体系`、`变更案-2026-09-30-停战复核参与感`）／实测清单门槛行。
  ⚠️ `docs\archive\项目报告-历史卷.md` 的"议院"**有意保留**（归档卷＝冻结历史，不改）。
- **四件套回填**：
  · **`蓝图.md` §4.6** 新增"**政体大修（三层结构 ＋ 四模式退位）**"小节（基线/增减/独有机制 ＋ 指向变更案与实测清单）；
  · **`文本规范.md`** 新增 **§2.4.1 政体大修新增术语**（皇室吸纳／入赘／外娶／三族共治／望族分／派系表决／私盟网络／按类型排他／逼宫／抗拒／血仇…中英对照）；
  · **`项目报告.md`** 交接说明**置顶"本轮（2026-10-04 · 政体大修）"**（四批一览 ＋ 读法 ＋ 头号待实测 ＋ 验证链 DLL 772608→825344）；
  · **`变更案-2026-10-04-政体大修.md`** 顶部加**收工状态**（四批全落地 ＋ 两个未排期后续批次 ＋ 文档索引 §七～§十三），内战行改为"**用户裁决：暂不做（批次收工）**"。
- **给交叉审核／实测的入口**：`docs\design\变更案-2026-10-04-政体大修.md`（§七～§十三）＋
  `docs\reviews\两案完整版实测清单-2026-10-03.md`（**§十五 批一／§二十 联邦／§二十一 退位**；§十九 共和等）。
- 验证：门禁 **7/7 PASS**（含 `docs` 引用检查：unresolved=0）。

---


---

## 【旧版批次索引 · 2026-10-19 自 CHANGELOG 头部移入】

> 它们是 `v1.1.0`（12 批次）与 `v1.2.0`（26 条 ⑮~㊴）发布时的索引表；对应批次原文见本卷【收录 A】【收录 B】。
> **只读·勿据此改码**。

> ⚠️ **未发版批次索引（2026-09-13 梳理补加；2026-09-15 v1.3.0 落地后更新为八个）**：本文 append-only，**同日多节并列**是"一天多次交付"的正常记录，**不是重复条目，勿合并、勿删改**。
> **以下 12 个批次已于 2026-09-16 随 `v1.1.0` 一并发布**（汇总说明见下方 `## [1.1.0]` 节（本文件内）；各批次原文一字未动）：4 条 `[Unreleased] - 2026-09-16`，1 条 `[Unreleased] - 2026-09-15`，7 条 `[Unreleased] - 2026-09-13`。
>
> | # | 批次 | 部署 DLL |
> |---|---|---|
> | 1 | **不忠死亡循环·治本**（2026-09-16 玩家反馈修复·续）：真实战功账本（挂 `MapEventEnded` 取 `ContributionToBattle`）+ 立功降不忠 + 失格者不再记「未获城」+ **参战信用**免缴国家层面加压 | **400384**（交付时为最新，**已由下方 ⑬ 的 422400 取代**，`25502F84…354F3B7C`） |
> | 2 | **不忠越线即失申领 / 竞标资格**（2026-09-16 玩家反馈修复）：门槛与褫夺同源；封住御前会议申领 / 房内申领 / AI 封臣申领 / 论功行赏 / 角逐裁决 / 竞标**六条口子**；不忠者只能受君主恩赐，且**只给王室评估价最低的一座** | 396288（`51EDC077…31D1AEC7`） |
> | 3 | **v1.4.0 分封角逐 V2 · P0/P1/P2**：密封出价轮（资金 × 10%）+ 桌下交易（双向收买 / 私盟让位 / 提价）+ 玩家桌下确认端口；门槛换锚 `FiefBidMinGold`；**双轨并行、总开关默认关** | 412160（`1DEA16DC…B02`） |
> | 4 | 决策模块 v1.3.0 第二轮「意愿 → 数量」：协防驰援规模随性格浮动 | 379904（`0A7E2592…D8AC`） |
> | 5 | **决策模块 v1.3.0（双轨并行）**：决策收拢为单一出口 `Core/DecisionModule` + 协防/荣誉两处接开关 **+ 实机埋点**（`[决策·协防]` / `[决策·荣誉]` / `[决策模块]` 开关行） | 399872（`D4ADD294…FF39`） |
> | 6 | 文本归一化 批次 2e：**语言轨四位一体**——MCM 面板也听 MOD 旋钮（`GameTextOverride`），**推翻**批次 2d 方案 B | 376832（`0B2A2B0F…`） |
> | 7 | 文本归一化 批次 2d：MCM 面板**标题**改走游戏语言（**方案 B，已被 2e 推翻，只读存档**） | 372736（`CB4E1C9A…`） |
> | 8 | 文本归一化 批次 2b 收尾：MCM 面板 `{=key}` 本地化 + 违规条目键化 + 死文件清理 | 372736（同尺寸、不同内容） |
> | 9 | 文本归一化 批次 0–2a：立项 + `Localizer` 归一 + 模型层显示名双语化 | 306688 |
> | 10 | 君主「只见不能做」补口：御下训示 + 结党归和平期 | 301056 |
> | 11 | 玩家参与政治生态：私盟与派系「看得见、做得了」 | 287744 |
> | 12 | 存档持久化失守修复 + 派系震荡修复 | 265728 |
>
> 索引表中 12 个批次交付时，对外版本号**当时均仍为 `v1.0.0.0`**（`SubModule.xml` 当时刻意未动，避免读档「模组不匹配」）——**已于 2026-09-16 随 `[1.1.0]` 定版一并升为 `v1.1.0.0` 并冻结**（见下方 `[1.1.0]` 节）；历史 `[1.0.0] - 2026-09-12` 等多节同理。

> **以下 26 条已于 2026-09-21 随 `v1.2.0` 一并发布**（汇总说明见 `archive/CHANGELOG-历史卷.md`【收录 C】段（原 `[1.2.0]` 收敛节））。索引口径：编号 **⑮~㊴**，其中 **⑰ 分两次交付**（加固 ＋ 验收回填），故 25 个编号对应 **26 条**。⚠️ **各条原文已于 2026-09-21 按「定版即归档」一字未改切出**——见 `archive\CHANGELOG-历史卷.md`「v1.2.0 批次原文（⑮~㊴，2026-09-21 对外发布）」节；本表保留作索引，**正文一律以历史卷为准**。
>
> | # | 批次 | 面向玩家的一句话 |
> |---|---|---|
> | 1 | **⑮ 新家族成立 `v1.6.0` · P1 ＋ P1.5** | 会议能替有功英雄**立族**（走**原生路径**、原生 Tier 2）；定制 NPC 模板落地 **10 套**（7 主 ＋ 3 后备）——**总开关 `crt_set_clan_foundation` 默认关** |
> | 2 | **⑯ P1.5 两处静默故障订正** | 修"模板装了却**从没被读过**"的静默失败（`<Xmls>` 注册结构 ＋ 诺德装备集跨 DLC 硬引用） |
> | 3 | **⑰ 御前会议开屏崩溃 · 硬伤加固** | 会议开屏全链补护栏（五处）＋ 终于真的判断"宿主屏是不是地图屏"——点了没反应也不再崩 |
> | 4 | **⑰ 实机验收回填** | 21 次开屏全绿，`登记 21 ＝ 打开 20 ＋ 数字输入 1`；"同帧登记 → 下一帧挂层"实证成立 |
> | 5 | **⑱ 崩溃报告 → 原版缺陷** | 点英雄百科崩溃**不是**本 MOD 造成，而是原版 `Helpers.HeroHelper.GetLastSeenText` 少判一层 |
> | 6 | **⑲ 两级会议体系 · P2** | 会议拆成**国家（御前）/ 家族**两级；家族会议可自开；**雇佣军不再误得国事提案资格** |
> | 7 | **⑳ 对话选项"结束对话"崩溃** | 修"点完选项就崩"（`outputToken` 改 `close_window` ＋ 家族会议"等大地图"闸门） |
> | 8 | **㉑ 家族会议自动退场** | 在家族界面开完会，不再需要玩家自己手动退一层 |
> | 9 | **㉒ P3a · 立族动议链** | 家族会议（家事）产出**动议** → 御前会议（国事）批准 / 否决 |
> | 10 | **㉓ 代退被推翻** | 改为界面**直接叠在家族界面上**（不再替玩家关掉界面） |
> | 11 | **㉔ P3b · 立族装配序列** | **批准即建族**：迁移成员 → 注入 3 名定制 NPC → Tier 2 → 划封地，**全链可回滚** |
> | 12 | **㉕ 家族没有名字 · 连锁崩溃** | 新家族名为空导致相关页面卡死 / 崩溃，根因订正 |
> | 13 | **㉖ 立族注入顺序订正** | "3 名定制 NPC 一个都造不出来"的第一轮归因订正 |
> | 14 | **㉗ 「空名英雄」自引用** | 注入失败的**真正根因**订正（推翻 ㉖ 的归因） |
> | 15 | **㉘ 立族三件套** | 族长军队卡在城中心 / 定制 NPC 技能同质 / 无落脚点 / 装备不对，四件一并修 |
> | 16 | **㉙ 装备改「复刻本文化顶级兵」＋ 名字跟文化走** | 三人战装不再参差；名字不再跟错文化 |
> | 17 | **㉚ 脸 / 技能档 / 家族旗** | 三人不再**共用同一张脸**；家族旗自动生成 |
> | 18 | **㉛ 家族旗「图标上下颠倒」** | 根因是"**建旗抛异常后退回随机旗**"（不是定位问题）；总管补基础战斗技能 |
> | 19 | **㉜ 模板 A 重平衡 ＋ 家族详情页头像空白** | 「均衡领主」只挪分配（Σ 仍 1920）；头像空白根因 ＋ **老档自愈** |
> | 20 | **㉝ 王国页家族「成员」只算族长** | 注入的定制 NPC 停在 `NotSpawned` 根因 ＋ **老档自愈补激活** |
> | 21 | **㉞ 技能取向 vs 装备取向** | "挂 200 弓术却抱斧头" ＋ "三人性格一模一样"，两件一并修 |
> | 22 | **㉟ 「空手分家」堵漏** | 主家须输纳 **5 万第纳尔**"立族钱"（不能只把成员与战功分出去、自己一分不出） |
> | 23 | **㊱ 「立族支援」双轨制** | 代价改**二择一**：**地轨**（拆自家一块封地）/ **钱轨**（出 5 万） |
> | 24 | **㊲ 陈年 BUG · 野外开完会掉进"战斗确认界面"** | 开完会不再被原版判成"谈完不走"而**直接开战**（只野外犯、据点内不犯） |
> | 25 | **㊳ 百科英雄页「最后出现位置」空引用加固** | 点英雄百科即崩 → **读取侧**兜底 ＋ `[百科加固]` 一行**点名**缺口 |
> | 26 | **㊴ 「空队长缺口」被动观测探针 ＋ 对外定版 `v1.2.0.0`** | 每天替玩家看一眼那个缺口还在不在（**不依赖崩溃复现**）；对外版本升 `v1.2.0.0` |
> | — | **`482a35a` 界面一致性收敛与文案精简**（**随本版一并发布，不另编号**——见 `archive/CHANGELOG-历史卷.md`【收录 C】段（原 `[1.2.0]` 收敛节）订正清单末句） | 两块详情带的对齐口径合一（`M2Detail` 统一 `VerticalAlignment=Top` ＋ 左对齐，原 `Bottom` 会让首行随行数漂移）、两套 prefab 补**权威字号阶梯表**（全 MOD 零处显式 `FontSize`）、`Localizer` 清除 Markdown `**` 泄露 4 处 / `⚠` 缺字方块 6 处 / 开发黑话 2 组，并把中文侧 >150 字符的长文案由 201 条压到 2 条 |
>
> **⑬ 决策修复（2026-09-16 15:24，未发版，不在上表 12 个之列）**：`DefenseWillingnessGain` 误置 `180f`（**大 100 倍**）→ **`1.8f`**，修复「意愿 → 数量」全部撞钳位、退化成二元开关的缺陷。**取代 #1 的 400384 成为当前最新 DLL**：**422400** B / `A806F052…9873`。详见下方 `## [Unreleased] - 2026-09-16（决策修复…）`。
>
> **⑭ 五特质性格画像 v1.5.0（2026-09-16 21:38，未发版，不在上表 12 个之列；实验轨、总开关默认关）**：把**领主决策线**由 3 维（本我/自我/超我）升为 **5 维五特质**（勇武/算计/荣誉/仁慈/慷慨）——3 维把 荣誉/仁慈/慷慨 **压成一个标量「超我」**，「重名节者」与「滥好人」被判成同一种人。**国情线一字不改**。新增 MCM「**五特质性格画像（实验）**」`TraitProfileEnabled`（默认 `false`，开启时才走新轨）。**取代 ⑬ 的 422400 成为当前最新 DLL**：**429568** B / `D4791017…E1BDD`。详见下方 `## [Unreleased] - 2026-09-16（五特质性格画像 v1.5.0…）`。
>
> **2026-09-16 定版收口（三条在制变更案 · 已定稿、未实机验收）**：`v1.1.0.0` 冻结**之后**另立的三条——**① `v1.3.0` 决策模块 / ② `v1.4.0` 分封角逐 V2 / ③ `v1.5.0` 五特质性格画像**——均已**定稿并部署**，当前总包 DLL **429568** B / `D4791017…E1BDD`（dev / 运行目录**逐位一致**）；三条一律**双轨并行、总开关默认关**（关闭即既有行为，旧实现一行未删），`SubModule.xml` **一字未动**（三条都属"新功能另立变更案"，不属"修 BUG"）。**验收口径见 `项目报告.md`「下一步建议」**；通过之前**不追加发版节**——本文 append-only，`## [x.y.z]` 只在真正发版时追加。


