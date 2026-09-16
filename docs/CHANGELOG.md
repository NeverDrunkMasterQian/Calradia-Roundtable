# CHANGELOG — 卡拉迪亚圆桌会议（原 国家战略评议会）

> 发版时向本节追加，append-only。版本号随 Phase 推进。
> 2026-09-08 项目更名为「卡拉迪亚圆桌会议（Calradia Roundtable）」，Slogan「桌上的决议，桌下的利益」。

> ⚠️ **未发版批次索引（2026-09-13 梳理补加；2026-09-15 v1.3.0 落地后更新为八个）**：本文 append-only，**同日多节并列**是"一天多次交付"的正常记录，**不是重复条目，勿合并、勿删改**。
> **以下 12 个批次已于 2026-09-16 随 `v1.1.0` 一并发布**（汇总说明见下方 `## [1.1.0]` 节；各批次原文一字未动）：4 条 `[Unreleased] - 2026-09-16`，1 条 `[Unreleased] - 2026-09-15`，7 条 `[Unreleased] - 2026-09-13`。
>
> | # | 批次 | 部署 DLL |
> |---|---|---|
> | 1 | **不忠死亡循环·治本**（2026-09-16 玩家反馈修复·续）：真实战功账本（挂 `MapEventEnded` 取 `ContributionToBattle`）+ 立功降不忠 + 失格者不再记「未获城」+ **参战信用**免缴国家层面加压 | **400384**（当前最新，`25502F84…354F3B7C`） |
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
>
> **语言口径以最上方的批次 2e 为准**：MOD 输出语言（面板 / 自绘界面 / 对话 / 播报）**只看 `RoundtableSettings.ModLanguage` 旋钮**，与游戏语言无关。
> 批次 2d 的"面板跟游戏语言"**已作废**，勿据此改码。

## [1.1.0] - 2026-09-16（对外正式发布 · 涵盖索引表列出的全部 12 个批次）

> **本版是 `v1.0.0.0` 公测首发之后的第二版**，把索引表中全部 12 个未发版批次一次性收敛对外。
> `SubModule.xml` 的 `<Version>` 已由 `v1.0.0.0` 升为 **`v1.1.0.0`**，此后**冻结**——后续修 BUG 不再改动该字段，一律以本文新增节记录涵盖范围。
> **存档兼容**：本版**未改存档结构**。与记录 `v1.0.0.0` 的存档不一致时，读档会弹一次「模组不匹配」提示，**存档仍可继续读入**，无需新开档。

### 本版涵盖的批次（共 12 个，按索引表自上而下）

| # | 批次 | 面向玩家的一句话 |
|---|---|---|
| 1 | 不忠死亡循环·治本 | 打仗真的算数了：论功行赏记的是**实际战场贡献**，参战本身还降不忠 |
| 2 | 不忠越线即失申领 / 竞标资格 | 离心过线的家族不能再申领与竞标城池，只能等君主恩赐 |
| 3 | v1.4.0 分封角逐 V2 · P0/P1/P2 | 密封出价与桌下交易（**总开关默认关**，本轮对玩家默认不可见） |
| 4 | 决策模块 v1.3.0 第二轮 | 协防驰援规模随领主性格浮动 |
| 5 | 决策模块 v1.3.0 | 内部重构：决策收拢为单一出口（玩家不可见） |
| 6 | 文本归一化 2e | MCM 面板文案跟随游戏语言 |
| 7 | 文本归一化 2d | 已被 2e 推翻，仅存档留痕 |
| 8 | 文本归一化 2b | MCM 面板与违规条目本地化 |
| 9 | 文本归一化 0–2a | 模型层显示名双语化 |
| 10 | 君主「只见不能做」补口 | 君主可向派系首领递话；结党归和平期 |
| 11 | 玩家参与政治生态 | 私盟与派系「看得见、做得了」 |
| 12 | 存档持久化失守修复 + 派系震荡修复 | 修掉读档后状态**静默归零**的严重缺陷 |

### 玩家可见的变化

**分封与论功行赏**
- 攻城功劳按**实际战场贡献**记录（此前以家族影响力近似，导致"战功第一"永远是君主）——你带军团打下的城，功勋榜上终于是你。
- 参战即降不忠（每场 −1），战功第一再 −2；近期参战者 **60 天**内免缴每日的**国家层面**不忠加压（动员与交战两项），个人因素（与君主关系 / 小家族 / 低阶）照算。
- 不忠越线者不再"因失格而落选、又因落选而加罪"——与被褫夺封地的 −3 不再抵消，**死亡循环解除**，分数可自然回落。

**政治生态**
- 离心过线的家族不能再申领 / 竞标城池（御前会议申领、房内申领、AI 封臣申领、论功行赏、角逐裁决、竞标**六条口子**全部封住），只能受君主恩赐，且**只给王室评估价最低的一座**。
- 君主可向派系首领递话（**是建议不是命令**，关系够好才领命）；结党限定在和平期。

**本地化**
- MCM 面板、违规条目、模型层显示名全部走 `Localizer`（中英双语）。

### 内部改动（玩家不可见）

- 决策收拢为单一出口 `Core/DecisionModule`，协防与荣誉两处接开关并带实机埋点。
- 新增 `Core/WarMeritTracker`：挂原生 `CampaignEvents.MapEventEnded`，取 `ContributionToBattle` 记真实战功。
- 新增 `StateManager.ReduceDisloyalty`——不忠的第一个「功劳」下降通道。
- 修复五个类的成员级 `[SaveableProperty]` 缺失（此前**漏标不报错、读档静默归零**）。

### 已知问题（不阻塞发布）

- 引擎使用静态状态（`RoundtableEngine._states` 等），不利于隔离测试——已知架构债。
- 中间档「远征」在实机中仍极少出现（两端档位占压倒多数），属待调平衡项，可用 MCM「国情参与定档」调整。
- 游说不校验余额：第纳尔不足时仍会扣（`Hero.ChangeHeroGold` 可致负值）。
- `WarMeritTracker` 为**内存态，读档后清空**——读档后需再打一场才有战功与参战信用（「存档纯洁」的既定取舍）。

### 发布产物

| 项 | 值 |
|---|---|
| 模块版本 | `v1.1.0.0` |
| DLL 大小 | 400384 B |
| DLL SHA256 | `25502F84…354F3B7C` |
| 构建 | Release，**0 警告 0 错误** |
| 渠道 | GitHub tag `v1.1.0` / Steam 创意工坊 Item **3800890935** |
| 模块包 | `release\CalradiaRoundtable_v1.1.0.0_20260916.zip` |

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
