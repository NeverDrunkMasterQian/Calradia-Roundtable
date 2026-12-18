# CHANGELOG — 卡拉迪亚圆桌会议（原 国家战略评议会）

> 发版时在**顶部**追加一节，append-only。版本号**三位**（`vX.Y.Z`，"小版本"＝第三位）。
> 📁 **已定版的批次原文与旧索引表在 `docs/archive/CHANGELOG-历史卷.md`**（【收录 A/B/C】＋【旧版批次索引】：v1.1.0 及更早 / v1.2.0 二十六条 / v1.2.1~v1.3.0）。
>
> **本文件只保留三样**：① 本节说明 → ② 已定版**收敛说明**（新到旧）→ ③ **未发版在制节**。
> 规则：一版**真正发版后**，其批次原文移入历史卷，本文件只留该版的收敛说明。

**版本一览（新到旧）**：**`v3.0.1` 2026-12-11** ｜ `v2.0.0` 2026-12-01 ｜ `v1.3.2` 2026-11-03 ｜ `v1.3.1` 2026-10-19 ｜ `v1.3.0` 2026-10-04 ｜ `v1.2.1` 2026-09-24 ｜ `v1.2.0` 2026-09-21 ｜ `v1.1.0` 2026-09-16

## [未发版] - 2026-12-18（**AI 封臣申领接线 + 免费分封硬上限死循环修复**）

**用户实证**："AI 领主对 AI 国王申请领地"从未出现（全文件日志 `申领` 0 条），对玩家倒是有。

**根因**：

1. `ProcessVassalRequests`（封臣申领：按性格 `WantsMoreLand` → 不忠/寡头过滤 → 战功第一/影响力排序 → 关系/影响力批准）**零调用点**——V2 角逐把 `KeepByRuler` 分支改成直接 `ResolveContest`，丢掉了"封臣申领"整条线；
2. 日志 837 条 `免费分封**未落定**`：`FirstLoyalCandidate` 选到已达硬上限的家族（如塔叙克斯 10 座 ≥ 硬上限 5），`GrantFree` 拒绝 → 未落定 → 次日重试，死循环。

**修复**：

1. `TickAuctionV2` 的 `KeepByRuler` 分支：先调 `ProcessVassalRequests`，`!Finalized && !RequestHandled` 再 `ResolveContest`（玩家封臣走 `RequestFiefContest` 不变；玩家君主只提醒不自动批不变）；
2. `FirstLoyalCandidate`：跳过 `!FiefLimitPolicy.CanBeGranted`（已达硬上限）的家族，顺延下一位；全不合格则改 `KeepByRuler` 暂持。

**验证**：编译 0/0；测试 190/0/4 Skip；门禁 9 PASS；DLL **988,160 B / `FA2262BF44E5…`**，dev＝module＝release 一致。

## [未发版] - 2026-12-18（**AI 君主超限自动分配 · 先弱小后强大**）

**用户口径**："当 AI 君主持有的城市超过他应该持有的数量后，开始进行分配，分配逻辑是先补充弱小家族，然后是强大家族。"

**实现**（`FiefAuctionEngine.DistributeExcessRoyalFiefs`，每日由 `StateManager.DailyUpdate` 调用）：

- 只对 **AI 君主**（`!IsPlayerRuler`）——玩家君主不自动分、由玩家拍板；
- 上限 = `FiefLimitPolicy.SoftCap(ruler)`（配额制软上限 + 政体修正）；
- 王室封地数 > 上限 ⇒ 每日最多分 1 座；
- **选城**：王室持有的城镇/城堡中评估价最低的一座（王室留好城）；
- **选人**：非统治家族、非雇佣兵、非玩家、未达硬上限、未因不忠失格；排序 **封地数升序 → 望族分升序 → 等级升序**（先补弱小、后强大）；
- 走 `GrantSettlementTo`（含硬上限/日志/待偿结算）；内存去重表 `LastRoyalDistributeDay`（`RoundtableSessionReset` 清理，14→15 项）。

**验证**：编译 0/0；测试 190/0/4 Skip；门禁 9 PASS；DLL **988,160 B / `486958FED477…`**，dev＝module＝release 一致。

## [未发版] - 2026-12-18（**战时也允许拉帮结派 · 私盟不再受战争限制**）

**用户口径**："让拉帮结派在战争时期也可以做，没办法，战争时期太长了，几乎没有完全和平的窗口期。"

**改动**：

- `RoundtableEngine.TryFormPacts`：移除 `if (StrategicCulture.IsKingdomAtWar(kingdom)) return;` —— AI 每日主动结盟战时照常运行；
- `RoundtableEngine.PlayerPactActionBlockReason`：移除 `IsKingdomAtWar` 拦截 —— 玩家亲缔私盟战时也可用（界面一级/二级同源闸自动放行）；
- 删除死键 `politics_block_at_war`（中英各一条，`audit-code` 复归 `dead-key=0`）；
- 派系（`UpdateFactions` / 玩家组建派系）原本就不受战争限制，本次不动。

**验证**：编译 0/0；测试 190/0/4 Skip；静态门禁 PASS（部署门禁待部署后跑）。

## [未发版] - 2026-12-11（**封地上限改总量配额 · 终局 20 家锚点**）

**用户口径（三次修订）**："完整征服所有定居点后大概 20 个家族" ⇒ 以 **20 家**为终局锚点；系数 **1.0（更紧）**；人手公式**降为下限**。

**模型**（`Core/FiefLimitPolicy`）：

- `Total` = `Settlement.All` 的城镇+城堡 = **253**（110 城 + 143 堡）；
- `N` = 全大陆家族数（含玩家王室/无地/新立族，**排除雇佣兵**）；
- `Quota = ceil(253 / max(N, 20))`；`SoftCap = max(3, Quota) + FiefCapBonus`；`HardCap = SoftCap + 1`。
- 人手公式 `L−(T−1)−1` **不再参与上限**（终局大族 6~10 < 12.65，会限制扩张），只保留 `HasManpowerSurplus`（立族）与 `FreeHands`（日志）。
- 政体修正保留：专制/联邦 +1，寡头/共和 0；`QuotaCap()` 日切缓存。

**数值**：N=20 ⇒ 软 13/硬 14；N=40 ⇒ 7/8；N=60 ⇒ 5/6；N=90 ⇒ 3/4；N=120 ⇒ 3/4。

**验证**：编译 0/0；测试 190/0/4 Skip；门禁 9 PASS（部署后回填 DLL 哈希）。

## [未发版] - 2026-12-11（**停战后旧战线仍下令围城/进攻 · 消费端缺交战校验**）

**用户实证**：德鲁伊莫尔堡卡了 3 队瓦兰迪亚部队；瓦兰迪亚在 12-10 23:07 会议已是「敌国 0 / 决议 建设」（与巴旦尼亚停战），但 `ClanFrontAssignments` 仍保留旧战线「巴旦尼亚」。

**根因**：`ClanFrontAssignments` 30 天才重算（`AssignmentRefreshDays`），停战后旧值仍在；`V2TacticalLayer` / `V2CommandEngine.Offense` 直接信任 `EnemyKingdomId`，**没有 `kingdom.IsAtWarWith(enemy)` 校验** ⇒ 继续 `SetMoveBesiegeSettlement` 打一个不再交战的目标，原版围城无效、部队原地卡住。（`V2ArmyCommand` 军团层已有校验，故没这问题。）

**修复（3 处消费端 + 1 处重算）**：

1. `V2TacticalLayer.Tick`：`!kingdom.IsAtWarWith(enemy)` ⇒ 跳过；
2. `V2CommandEngine.Offense.TickOffensive`：同上；
3. `V2CommandEngine.RebuildClanAssignments`：`FrontAllocations` 只保留当前仍交战的敌国。

**验证**：编译 0/0；测试 190/0/4 Skip；静态门禁 PASS（release `staleDll=1` 因游戏在跑暂未部署）。**待部署**：游戏退出后同步 DLL 并跑含 deploy 的门禁。

## [v3.0.1] - 2026-12-11（**封地上限曲线 · 人手需求 + 立族联动**）

> **本版同时包含 2026-12-07 的族长唯一化 NRE 修复与战术/战略日志去重**（见下方两个未发版节）。**对外版本与 `SubModule.xml <Version>` 统一为 `v3.0.1`**（2026-12-11 用户指示；旧档会提示「模组不匹配」）。

**用户口径**：家族等级 → 成员数 → 政体；新族 2 级（1 部队 ＋ 1 总督 ＋ 自由人手）；定居点 N 需 N 人、部队需 `T−1` 人；**保兵力比多占地重要**。拍板 `R_min=1`、`L` 取成年领主、硬顶 `+1`、政体 专制 +1 / 联邦 +1 / 寡头·共和 0。追加：**只有封地超过公式需求的家族才立族**。**二次澄清（同日）**：立族要"人力富余（`R ≥ 1`）**或**封地超限（`N > SoftCap`）"——两者公式上互斥，故取 OR。

### 公式（`Core/FiefLimitPolicy`，单一数据源）

- `L` = `AliveLords` 成年；`F` = `Tier − 1`；`N` = 城镇+城堡；
- `SoftCap = max(1, L − F − 1 + FiefCapBonus)`；`HardCap = SoftCap + 1`；
- `R = L − F − N`（自由人手）；
- `ExceedsNeed = N > SoftCap`（封地超限）；`HasManpowerSurplus = R ≥ 1`（人力富余，分出一户后不欠）；
- `AtHardCap = N ≥ HardCap`（拒绝新增）。

### 数值（默认政体修正 0）

| T | F | L | 软 | 硬 |
|---|---|---|---|---|
| 2 | 1 | 4 | 2 | 3 |
| 3 | 2 | 6 | 3 | 4 |
| 4 | 3 | 8 | 4 | 5 |
| 5 | 4 | 10 | 5 | 6 |
| 6 | 5 | 12 | 6 | 7 |
| 6 | 5 | 16 | 10 | 11 |

### 落点

- 4 处固定 5（`WantsMoreLand` / `ConsiderSealedBid` / `TryNotifyPlayer` / `GrantCandidates`）改读 `FiefLimitPolicy`；
- `GrantSettlementTo` / `GrantFree` 加硬上限检查；
- `AuctionAI` 出价按 `CostMultiplier`（`1.3^超出`）折减（软上限~硬顶之间仍可参拍、越囤越贵）；
- `ShouldClanFoundAsSource` 加"人力富余 **OR** 封地超限"硬条件；`EvaluateAiPropose` 有压力候选就提（`ByFiefLimit`，命中维"立族压力（人力/封地）"）；
- `ClanMeetingUI` 玩家入口拒绝 + 议事单置灰；
- 删除 `MaxFiefsForBid`（不再保留固定 5，避免新旧两套口径）。

### 验证

- 编译 **0/0**；测试 **190/0/4 Skip**；门禁 **9 PASS**；DLL **985,600 B / `B94ABC146E88…`** ＋ `SubModule.xml` **8,900 B / `76A8F739884D…` / `<Version v3.0.1>`**，dev＝module＝release 一致；
- **待实机**：新族（T2/L4）第 3 座起不参拍、第 4 座起拒受封；无压力家族（自由人手 <1 且封地未超限）不进立族候选；旧档已有超限不追溯。
- **工坊**：`ChangeNotes` 首行 v3.0.1 + 封地说明（2,698 B）；`ItemDescription` 首行 v3.0.1（7,754 B < 7,804）。**已上传（2026-12-11 19:30:01；ItemId 3800890935；ManifestID `3154041258789147340`；日志 `Upload finished … : OK`）**。

变更案：`docs/design/变更案-2026-12-11-封地上限曲线与立族联动.md`。

## [未发版] - 2026-12-07（**族长唯一化 ② 段空 pick 未跳过 · 每日 NRE 中断修复**）

**用户口径**：实测数小时未见崩溃，要求审阅最近 5 小时 `council_debug.log` 找逻辑 BUG；定位后「修吧」。

### 病 · 现象与证据

- `[族·唯一化] 「劫匪」族长异常（空），但族内无活人可立（成员 0）⇒ 本日不动` —— **61 次**；
- `[族·自愈] 异常（已吞）：NullReferenceException` —— **62 次**（与上条一一配对）；
- `[族·唯一化] 改立 … 成功` 与 `[族·唯一化] 本日小结` —— **0 次**。

小结只在 ② 循环走完后打印（条件 `stuck > 0`，劫匪必然命中）；从不出现 ⇒ **② 循环每次都在第一个"无活人可立"家族处被异常打断**，排在后面的家族整天不处理。外层 catch 兜住故不崩游戏，属**静默失效**。

### 根因

`ClanFoundationEngine.Rescue.cs · UniqueizeClanLeaders()` 第二段（残余补位）：

- `PickSuccessor` 返回 null 时只 `stuck++` + 打日志，**缺 `continue`** ⇒ 仍调 `ChangeClanLeaderAction.ApplyWithSelectedNewLeader(c, null)`，原版抛 NRE；
- catch 内插值 `pick.Name` 对 null **再抛 NRE 并冒出 catch** ⇒ 冒泡到 `RoundtableBehavior.cs` 的 `[族·自愈] 异常（已吞）`，整趟中断；
- ② 段还漏了 `if (c.IsBanditFaction) continue;`（① 段 `EnsureLeaderUnique` 已有）。

### 修复

1. ② 段循环开头加 `if (c.IsBanditFaction) continue;`（非贵族/劫匪家族本来无族长无成员，PickSuccessor 恒 null）；
2. `pick == null` 分支末加 `continue;` —— 本日不动，不再调 `Apply(c, null)`；
3. catch 内 `pick.Name` → `pick?.Name?.ToString() ?? "(null)"`（防御性，`TextObject` 先转字符串）。

### 验证

- 编译 **0 警告 0 错误**；测试 **190 通过 / 0 失败 / 4 Skip**；
- 门禁 `passed=9 failed=0 warned=0`（含 release/deploy，`staleDll=0`）；
- 最终 DLL **982,528 B / `5D0EA951142721A5…`**，dev＝module＝release 一致；
- **待实机**：重开/读档后预期 `[族·自愈]` NRE 归零、`[族·唯一化] 本日小结` 每天出现一次、劫匪不再刷"本日不动"。

### 同日追加：战术/战略日志去重（2026-12-07）

**用户实测反馈**：`[V2·战术]` 同一队伍同一目标每秒连刷（`库赛特：阿契特 局部比 999.00 ⇒ 聚集吃掉「瓦尔维克」` 单段 57 条）；`[V2·战略]` 同一家族同一秒重复 15+ 条。

- `V2TacticalLayer`：新增 `LastOrder`（`partyId → 模式|目标Id`）；「模式+目标未变且 `party.TargetSettlement == target`」时跳过 `SetMove*` 与打印；`Log` 改走 `PatchHelpers.LogOncePerDay`（同队同目标每日一条，目标变化重新打印）。最坏退化为改前行为，不影响执行。
- `V2CommandEngine.Strategy.cs`：`[V2·战略]` 改走 `PatchHelpers.LogOncePerDay`（每家族每档每日一条，档位变化重新打印）。
- **清空旧日志**：部署目录 `council_debug.log`（91.7 MB）与 `council_observe.log`（8.5 MB）已删除，下次启动从零积累。
- 验证：编译 **0/0**；测试 **190/0/4 Skip**；门禁 **9 PASS**；最终 DLL **983,040 B / `B7D638D1F4B7AE22…`**，dev＝module＝release 一致。

## [v2.0.0] - 2026-12-01（**圣王在朝 · 四批全部完成并实机验证**）

> **对外版本 `v2.0.0`。** `SubModule.xml` 的 `<Version>` **保守维持 `v1.3.2`**：该字段是存档兼容开关，v2 四批均为默认关实验轨/只追加字段，不为对外大版本号强行升位，避免旧档因版本号提示「模组不匹配」。对外版本只在 CHANGELOG、README 与工坊描述体现。
>
> **四批范围（全部默认关，总闸关＝既有行为）**
> - **一批 · 零风险**：防守只认 `IsUnderSiege`、AI 家族优先出兵；前锋劫掠/转守、后备守土、主力同指；周兵力快照、主战线 65%/≤3 线、兵力比定档。
> - **二批 · 台账与结算**：威胁台账、守土战令、完成回流、换家接力上限 3；历史账（失地/围城/多面/久战/背约）、旧仇 +1、大远征敌意阈值。
> - **三批 · 探针后**：P-LEAD 原生选将、P-ARMY 真军团 3 天缓冲解散/重提、P-TICK 小时级聚集/骚扰/诱敌；P-MERIT 未过不交付。
> - **四批 · 悬项闭环**：A1 军团影响力实付账（军团长家族实付、payerBefore→after、返还按实扣，无记录不伪造）；A2 统治家族军事契约∩主力层候选池（空则退回主力层）；B3 先手留空；B4 望族分另立接口；C P-MERIT/37 继续不交付。
>
> **实机验证**：15 分钟 18 开测试构建，`council_debug.log` **+132,190 B / 470 行 `[V2·]` / 11 层**；实付 70/70、余额 2149.6→2079.6；无 v2 异常。返还路径因军团刚排期（第 27644 天组建）未到 3 天缓冲后的解散时点，**未触发、不写成已验**；候选池仅触发“退回主力层”，交集非空待后续。
>
> **明确不交付**：P-MERIT/§8.4/37 号字段（`CasualtyStrength` 是 side 级单 float，不得用 `ContributionToBattle` 冒充）；`FirstWarDeclarerId` 留空（`WarDeclared` 无 declarer 字段，不猜）；望族分不改 `Clan.Influence` / 寡头排序尺，另立接口。
>
> **存档**：31 已被 `FiefClaims` 占用 ⇒ 32–41 顺延；已落 34/35/36/38/39/40/41；32/33 运行期重建，37 不落、不预占。
>
> **验证**：编译 0/0；测试 **190 通过 / 0 失败 / 4 Skip**；门禁 **passed=10 failed=0**（含 release/deploy；`staleDll=0`）；`audit-release` PASS。最终 DLL **982,528 B / `902800DE2C98…`**，dev＝module＝release 一致。
>
> **工坊**：`ChangeNotes` 747 字（中英双语标题 + 四批 + 15 分钟实机 + 六项待完善 + v2.1 约定）；`ItemDescription` 首行双语 v2.0.0、7,757 / 7,804 B。**已上传（2026-12-01 02:58:17 线上刷新；ItemId 3800890935；visibility=0；file_size=1,640,747）**。**git push 未执行**，待用户确认。

## [未发版] - 2026-12-01（**v2.0.0 四批**：悬项闭环 · 实付账 / 契约候选池 / 先手与望族分探针）

## [未发版] - 2026-12-01（**v2.0.0 四批**：悬项闭环 · 实付账 / 契约候选池 / 先手与望族分探针）

**用户口径**：`v2.0.0 第四批 · 悬项闭环 + 15分钟实机测试构建`；提交原则 **测试通过才提交**。D7 15 分钟实机已通过（+132190 B / 470 行 `[V2·]` / 11 层；无 v2 异常；详见 `docs/reviews/v2.0.0-15分钟实机验证记录.md`）。

### A1 · 影响力返还实付账

- 原生 IL 钉死：`Army.OnAddPartyInternal` 先 `CalculatePartyInfluenceCost(LeaderParty, party)`，再 `ChangeClanInfluenceAction.Apply(army.LeaderParty.LeaderHero.Clan, -cost)` —— **实付方是军团长家族**，不是加入方。
- `ArmyPactCostPatch` 在 postfix/finally 记录 **折前 `listPrice` / 折后实付 `__result`**；`ArmyInfluenceApplyPatch` 在真正 `ChangeClanInfluenceAction.Apply` 后补 **payerBefore→after**。
- `ArmyInfluenceLedger`（运行期，不落盘）按军团/付款家族聚合；`V2ArmyCommand` 解散时按**实扣记录**返还，无记录时明确“不返还，不用模型估算冒充”。
- 日志：
  ```text
  [V2·军团·实付] ... 应付 N / 实付 M｜余额 before→after｜军团 ...
  [V2·军团·返还] ... 实付 M｜余额 before→after｜军团 ...
  ```

### A2 · 契约圈 ∩ 主力层候选池

- `V2LeaderSelection.SelectForArmy`：以**统治家族**为锚，`ActivePacts` + `HasPactOfKind(Military)` 取直接军事伙伴，与 `ClanFrontAssignments` 主力层取交集；交集为空退回主力层；主力层为空退回全王国（排除玩家/雇佣兵）。
- 日志写 `契约∩主力 N/M` 或 `退回主力层 M 家`；不取 2 跳/连通分量。

### B3 · FirstWarDeclarerId

- 找到 `CampaignEvents.WarDeclared : IMbEvent<IFaction, IFaction, DeclareWarDetail>`；但参数只叫 `faction1/faction2`，`DeclareWarDetail` 只有原因，**没有 declare 方字段**。
- 结论：**不落账、不猜先手，继续留空**；不按参数顺序猜。

### B4 · 望族分

- `ClanRankEngine` 只有读入口，无写入口；原生 `Clan.Influence` 可写，但会改变 `Influence / 500` 的寡头排序尺，违反“不改寡头语义”。
- 结论：**不补写，另立接口**；完成回流继续只落不忠/君恩/关系。

### C · P-MERIT

- `CasualtyStrength` 是 side 级单 `float`，不能按家族拆；**不得用 `ContributionToBattle` 冒充**。
- 不交付 §8.4、不落 37、不预占、不新增 `OffensiveMeritShareEnabled`。

### D6 · 测试构建（未提交）

- 功能构建：**982528** B / `902800DE2C98…`；编译 0/0；测试 **190 通过 / 0 失败 / 4 Skip**；门禁 **passed=10 failed=0**；`audit-release` PASS。
- 18 开测试构建：**982528** B / `97873B5139FC…`，构建 **2026-12-01 02:11:25**；17 bool true + 阈值 80；**未提交**；D7 通过后已还原。
- D7：**+132190 B / 470 行 `[V2·]` / 11 层**；实付 1 条（应付 70 / 实付 70｜余额 2149.6→2079.6）；无 v2 异常/崩溃。返还路径本次未触发；候选池仅触发“退回主力层”路径。
- **本批无新增存档字段、无新增 MCM 开关、无新增词表键。**

### 验证记录

`docs/reviews/v2.0-第四批-验证记录.md`（含 A1 IL、B3/B4 探针、测试构建、D7 检查点）。

## [未发版] - 2026-12-01（**v2.0.0 三批**：探针后 · 带兵选型 / 真军团 / 战术层；P-MERIT 未过不交付）

**用户口径**：`开始第三批（探针后批次）`，严格按规格书 §十五 + SOP；五个阻塞探针先求证；未过不交付对应部分。

### 五探针结论

| 探针 | 结论 | 证据 |
|---|---|---|
| **P-LEAD** | **通过** | 1.5.7 shipped `HeroSpawnCampaignBehavior.GetBestAvailableCommander(Clan)` = **private Hero**，由 `ConsiderSpawningLordParties` 调用；已手动挂 prefix 换返回值 |
| **P-ARMY-CREATE** | **通过** | `Kingdom.CreateArmy(Hero armyLeader, Settlement targetSettlement, ArmyTypes selectedArmyType, MBReadOnlyList<MobileParty> partiesToCallToArmy)` 为 public；内部 `new Army(...)` + `Gather(...)` |
| **P-ARMY-DISBAND** | **通过** | `DisbandArmyAction.ApplyByUnknownReason(Army)` 为 public static；内部 `ApplyInternal(army, UnknownReason)` |
| **P-MERIT** | **未过（不交付）** | `MapEventSide.CasualtyStrength` 是**单个 `System.Single`**，没有按家族拆分；`Parties` 仅能取每队 `ContributionToBattle`/`HealthyManCountAtStart`，不是原口径的“按家族拆 CasualtyStrength” |
| **P-TICK** | **通过（签名）／性能按设计条件通过** | `CampaignEvents.HourlyTickEvent` = `IMbEvent`，`AddNonSerializedListener(Object, Action)`；实现只扫 `ClanFrontAssignments`（交战战区），不全地图轮询 |
| P-SIEGE | 复用一批 | `Settlement.IsUnderSiege` public get；战术诱敌深入用它 |

> 按用户铁律：**P-MERIT 未过 ⇒ §8.4 战功分摊不交付、不落 37 号字段**；不得用 `ContributionToBattle` 冒充 `CasualtyStrength` 口径。

### 交付范围

- **P-LEAD 带兵选型**：新增 `V2LeaderSelection`（家族/军团长两套权重；平局比单手/双手/长杆）；`V2LeaderSelectionPatch` 手动挂原生 private 入口；**玩家家族豁免**；只改“选谁”，不动“带多少兵/兵从哪来”。
- **P-ARMY 真军团**：新增 `V2ArmyCommand`：主战线 3 天缓冲 → 解散本国非玩家原生军团（按 `ArmyManagementCalculationModel.CalculatePartyInfluenceCost` 返还影响力）→ 以选中团长为 leaderParty 调 `Kingdom.CreateArmy` 重拉；**同一次 daily tick 原子完成**；玩家军团豁免。
- **P-TICK 战术层**：新增 `V2TacticalLayer`，`HourlyTickEvent` 触发；只在 `ClanFrontAssignments` 范围内计算 35 半径局部兵力比：≥1.3 聚集围攻 / 0.75–1.3 劫掠骚扰 / ≤0.75 诱敌深入（守腹地，P-SIEGE 支撑）。`AiAggressionPatches` 在战术层开时让位给局部兵力裁决，关时逐字旧行为。
- **P-MERIT**：不交付；不新增 `MeritShareLedger`、不新增 `OffensiveMeritShareEnabled`。

### 存档（只加 40，37 不预占）

| 实际号 | 字段 | 本批 |
|---|---|---|
| **40** | `ArmyLeaderSelection`（`List<ArmyLeaderSelectionRecord>`） | 落地（排期/团长/目标/缓冲/状态/成员） |
| **37** | `MeritShareLedger` | **不落**（P-MERIT 未过；也不预占） |
| 32/33 | `KingdomThreatLedger` / `DefenseOrderState` | 二批已决定运行期重建；三批不占用 |

- DTO 类号 **26**；`List<ArmyLeaderSelectionRecord>` 容器已注册。
- `ArmyLeaderSelection` 与运行时同名同型，`SnapshotMirror` 自动往返；`audit-save` / `audit-mirror` PASS。

### MCM（全部默认 false）

`ArmyLeaderSelectionEnabled`（P-LEAD）／`ArmyCreationEnabled`（P-ARMY）／`TacticalLayerEnabled`（P-TICK）。中英各新增 6 键，逐键对齐。

### 验证

- 编译 **0 警告 / 0 错误**；测试 **190 通过 / 0 失败 / 4 Skip**。
- 门禁 **passed=10 failed=0**（含 release/deploy；`staleDll=0`）；`audit-release` PASS。
- 部署 **976896** B / `20EA8EB7CD4D…`，dev＝module＝release 三方一致。
- 验证记录：`docs/reviews/v2.0-第三批-验证记录.md`（五探针命令、输出、失败边界）。

### 明确未做

- **战功分摊（§8.4）与 37 号字段**：P-MERIT 未过，按规则不交付；维持原生记功。
- 军团长契约候选池的“直接军事契约 ∩ 主战线主力层”目前**以主战线主力层为主**（契约交集留后续细化），但已按主战线选团长并重拉。
- 战术层仅覆盖 `ClanFrontAssignments` 内的家族；未覆盖无分层记录的新开战线（等每日分层）。
- 真军团解散/重拉只对主战线、且玩家家族豁免；不处理非主战线敌国。

## [未发版] - 2026-12-01（**v2.0.0 二批**：台账与结算 · 威胁台账 / 守土战令 / 历史账）

**用户口径**：`开始 v2.0.0 第二批（台账与结算：威胁台账+历史账+战令）`，严格只做该批；所有 MCM 双轨开关默认关；存档只追加 **34 / 41**（规格书原 33 / 40 因 31 已被 `FiefClaims` 占用而整体顺延），不预占其它空号。

### 范围

- **威胁台账**（运行期）：每日扫描本国城镇/城堡的围城/军团压境，记据点、敌方、起始日、最后见到日、通告状态；供协防/战令共读，读档重建。
- **守土战令**（运行期）：协防批准且真派兵 ⇒ 给守土家族下 `SetMoveDefendSettlement` 散兵令；结构含家族/方向/层/角色/目标/兵力份额/下达日/期限/状态/完成度。
- **完成度回流**：围城/威胁解除 ⇒ 完成：守土家族不忠 −1、君恩 +1、两家关系 +2、接力计数清零；丢城/到期 ⇒ 失败：不忠 +1、关系 −2、换家计数 +1（上限 3，到顶止损）。
- **历史账**：王国×王国敌意 0–100；失地 +18、被围城 +6、多面受敌每 7 天 +0.5、久战满 84 天后每 7 天 +1、30 天内背约复战 +25；和约后按日 −0.5 衰减。
- **战略修正**：敌意 50–阈值之间 ⇒ 兵力比档 +1；敌意 ≥ 阈值且大远征门槛放行 ⇒ 大远征（唯一钥匙）。`GreatExpeditionGate` 历史账开时改为“忠诚/繁荣红线 + 对该敌国敌意 ≥ 阈值”，旧三项择一仅在历史账关时保留。
- **换家接力**：`DefenseRelayCount` 实际号 **34**；同据点失败/换家上限 3，成功或围城解除清零。

### 存档偏移（只落 34 / 41）

| 实际号 | 字段 | 本批 |
|---|---|---|
| **34** | `DefenseRelayCount`（`List<DefenseRelayRecord>`） | 落地 |
| **41** | `KingdomBiasLedger`（`List<KingdomBiasRecord>`） | 落地 |
| 32–33 / 37 / 40 | 威胁台账 / 守土令 / 战功分摊 / 团长 | **不预占空字段**；台账/战令本批运行期，读档重建 |

- DTO 类号 **24 / 25**，两个 `List<T>` 容器已注册；运行时同名同型由 `SnapshotMirror` 自动往返。
- `DefenseOrder` / `ThreatLedgerEntry` **不落盘**（用户限定本批只加 34/41；避免用运行期临时状态污染存档）。
- **`FirstWarDeclarerId` 留空**：每日战况 diff 无法可靠判定“谁先开战”，不写猜测；字段已占位，待原生事件。

### MCM（全部默认 false）

`DefenseLedgerEnabled`（防守台账/战令）／`V2HistoricalBiasEnabled`（历史账）／`V2GreatExpeditionHatredThreshold`（默认 80）。

### 验证

- 编译 **0 警告 / 0 错误**；测试 **190 通过 / 0 失败 / 4 Skip**（新增 `ClampHatred` / `CanRelay` 用例）。
- 门禁 **passed=10 failed=0**（含 release/deploy；`staleDll=0`）；`audit-release` PASS。
- 部署 **962560** B / `15A747FA71CD…`，dev＝module＝release 三方一致；中英 MCM 词表同步。
- 验证记录：`docs/reviews/v2.0-第二批-验证记录.md`。

### 明确未做

真军团创建/解散（P-ARMY-*）、军团长（P-LEAD）、战功分摊（P-MERIT）、战术层（P-TICK）仍留三批；本批战令只走散兵层。**望族分**未单独写账（现有 `ClanRankEngine` 无直接加成入口），完成回流落在 **不忠 / 君恩 / 关系** 三项；若要把望族分也计入，需另立接口。

## [未发版] - 2026-11-30（**v2.0.0 一批**：圣王在朝 · 零风险落地）

**用户口径**：`主导推进 v2.0.0「圣王在朝」实施`；本批只做规格书 **第一批**，所有 MCM 双轨开关默认关闭。
**对外版本仍为 `v1.3.2`**：本批全部是默认关的实验轨，不占对外版本位（按代码规范 §四“默认关闭的实验轨＝零变化”）。

### 范围（严格第一批）

- 防守两改造：`DefenseUnderSiegeOnly`（只认 `Settlement.IsUnderSiege`）＋ `DefenseProviderAiFirst`（AI 家族优先、玩家家族垫底）。
- 前锋两令：平时劫掠敌村；本线被围/军团压境时转守边境据点。
- 后备散兵防御：按最近封地落 `SetMoveDefendSettlement`。
- 主力同指一目标：同方向中大族同时 `SetMoveBesiegeSettlement` 同一目标（**一期模拟集中，不创建真军团**）。
- 周快照（每 7 天，`NumberOfHealthyMembers`）＋ 主战线分配（玩家按会议目标、AI 按敌国最大兵力；主 65%，最多 3 线）。
- 战略层兵力比定档：AI 提案按 ≥2 远征／≥1.3 袭击／≥0.75 骚扰／否则防御，叠加性格 ±1；玩家君主/玩家家族豁免。
- P-SIEGE 随批离线求证：`Settlement.IsUnderSiege` 存在且 public get；`BesiegedBy` 在 1.5.4 shipped assembly 中**未找到**，本批不消费。

### 存档偏移（31 已被 `FiefClaims` 占用 ⇒ 整体 +1）

规格书原 31–40 ⇒ 实际 **32–41**；本批只落有读写点的四个字段：

| 实际号 | 字段 | 本批 |
|---|---|---|
| 35 | `OffensiveOrderState`（`OffensiveOrders`） | 落地 |
| 36 | `ClanFrontAssignment`（`ClanFrontAssignments`） | 落地 |
| 38 | `WeeklyForceSnapshot`（`WeeklyForceSnapshots`） | 落地 |
| 39 | `FrontAllocationState`（`FrontAllocations`） | 落地 |
| 32–34／37／40–41 | 威胁台账 / 守土令 / 接力 / 战功分摊 / 团长 / 历史账 | **不预占空字段**，对应批次追加 |

- 四个 DTO 类号 **20–23**，四个 `List<T>` 容器已注册；运行时字段与 DTO 同名同型，`SnapshotMirror` 自动往返。
- 缺省空表 ⇒ 旧档读入行为与字段不存在一致；`audit-save` / `audit-mirror` PASS。

### MCM（全部默认 false）

`V2CommandReworkEnabled`（总）／`DomesticDefenseReworkEnabled`／`DefenseUnderSiegeOnly`／`DefenseProviderAiFirst`／
`CampaignLayerReworkEnabled`／`WeeklyForceSnapshotEnabled`／`FrontAllocationEnabled`／
`V2StrategicDeliberationEnabled`／`OffensiveCommandReworkEnabled`／`OffensiveLayerEnabled`／
`OffensiveFrontOrdersEnabled`／`OffensiveMainForceEnabled`。中英词表 25 键逐键对齐。

### 验证

- 编译 **0 警告 / 0 错误**；测试 **189 通过 / 0 失败 / 4 Skip**（新增 11 项 `V2CommandMath` 用例）。
- 门禁 **passed=10 failed=0**（含 release/deploy；`staleDll=0`）；`audit-release` PASS。
- 部署 **941568** B / `2438BFBC70DD…`，dev＝module＝release 三方一致（语言表同步）。
- 验证记录：`docs/reviews/v2.0-第一批-验证记录.md`（含 P-SIEGE 命令与输出）。

### 明确未做

威胁台账/守土战令/换家接力（二批 32–34）／历史账与大远征门槛（二批 41）／真军团与团长、战功分摊（三批 36/37/40，P-ARMY-* / P-LEAD / P-MERIT）／战术层小时 tick（三批 P-TICK）。一期“敌国＝一条战线”为接触面近似（规格书 §6.1 允许）。

## [v1.3.2] - 2026-11-03（**BUG 修复小版本**：外敌攻占/代行褫夺/买地涨不忠/刷屏/派系/婚配）

> **本版 = `v1.3.1` 之后（2026-10-31 ~ 11-03）的全部修复。** 下方 11-03 / 11-01 / 10-31 各节为本版明细，
> 其 `[未发版]` 字样是批次记录，**均随本版发布**。
>
> **BUG 修复清单**：
> 1. **外敌攻占的城被本国过期排期抢回**（`阿弥塔堤斯` 被西帝国取得后又被拉回玩家 `布卢托斯`）；
> 2. **玩家是君主时 AI 仍代行恩典/褫夺**（未操作却收到“发生了一次褫夺”）；
> 3. **不忠 ≥8 自动抄地** ⇒ 改为玩家君主手动「是/否」，否后 30 天不再问；
> 4. **拍卖买地涨不忠**（旧“未参战拍得 +2”）⇒ 战功待偿：成交价 20% 分红 / 免费分封扣关系 / 君主保留满 5 年按季结算；
> 5. **读档刷屏“未分配领地/开始竞标”** ⇒ 大贵族纯通知静默、`PlayerNotified` 随档；
> 6. **主张相同的派系永久并立** ⇒ 新增 `MergeFactions`（立场 0／关系 ≥25／合计 ≤4／90 天冷却）；
> 7. **玩家君主国封臣几乎不结婚** ⇒ 自动媒官（30 天/国、同族 180 天）＋ 媒人台批量撮合；
> 8. **立族定制 NPC 全男** ⇒ 固定 2 男 2 女；立族选人池、赐婚半桩/卸伴侣 Clan=null 等一并修复。
>
> ⚠️ **`SubModule.xml` `<Version>` 已由 `v1.3.1` 升至 `v1.3.2`**（用户指示小版本）；老档会提示「模组不匹配」。
>
> **发布**：Steam 创意工坊 **已上传 v1.3.2**（2026-11-04 19:02:18 刷新；`file_size=1,537,763` / `visibility=0` 公开 / `subscriptions=35`）。
> 工坊 `ChangeNotes` 已写上方 8 条修复；`ItemDescription` 首行 v1.3.2（7,421 / 7,804 B）。

## [v1.3.2 明细] - 2026-11-03（修复：外敌攻占的城被本国过期分封排期抢回）

**用户实测**：`扫每天城市归属的时候，被敌方攻占的城市不知道怎么回事算回我头上了`。

**日志实证**（2026-11-03 23:43:23）：

```
[立族·保命] …「穆尼提德斯」…｜王国=西帝国…
[分封] 「阿弥塔堤斯」被原版裁决分给 穆尼提德斯，已拉回王室（布卢托斯）听候分封圆桌处置
```

- `穆尼提德斯` 是**西帝国**（敌国）的家族；
- `布卢托斯` 是玩家（阿斯嘉兰德）的统治家族；
- 该城在玩家国**还挂着一条过期待处分封排期**，于是被 `ReassertCrownOwnership` 当成“原版把城判给了本国封臣”，硬拉回玩家王室。

**根因**：`ReassertCrownOwnership` 旧判据只有 `settlement.OwnerClan != ruler`，没有区分：

| 漂移类型 | 旧行为 | 新行为 |
|---|---|---|
| **本国封臣**（原版异步裁决把城判给封臣） | 拉回王室 | **仍拉回**（原设计） |
| **外敌攻占 / 原版判给敌国封臣** | **也拉回** ⇒ 玩家凭空“收复”敌城 | **不拉回**；本国过期排期与待偿**作废** |
| **无主 / 叛军** | 也拉回 | **不拉回**；作废 |

**修法**（`FiefAuctionEngine.ReassertCrownOwnership`）：

- 遍历改 `state.ActiveAuctions.Values.ToList()`（允许安全移除）；
- 取 `driftedTo = settlement.OwnerClan` 后先判 `driftedTo?.Kingdom == kingdom`：
  - **不是本国** ⇒ `state.ActiveAuctions.Remove(...)` ＋ `FiefClaimLedger.VoidClaims(...)`，
    日志 `[分封] 「X」现属 …（国）⇒ **不拉回**；本国待处分封排期作废，待偿作废 N 条`；
  - 是本国 ⇒ 走原 `IsFoundingGrant` 豁免 / 拉回逻辑。
- 这条同时修了**反向**：敌国状态里的过期排期也不会再把玩家夺回的城拉回敌国。

**验证**：编译 0/0；测试 **178 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=0`）；部署 **914944** B / `8F7181D052B2…` 三方一致；DLL 标记 `不拉回` / `待偿作废` FOUND。**待实机复测**。

## [未发版] - 2026-11-01（婚配优先级：门第/民族/关系/年龄差/催婚 ＋ 自动媒官与媒人台）

**用户口径**：`各家领主不打算结婚…总不能我一家一家的去做媒吧，更别说你现在这个做媒的功能做的也是一坨`；
筛选顺序 `门第 → 民族 → 关系（越差越优先，靠联姻改善）→ 年龄差 → 催婚（25–35 最强）`；
拍板 **女性 >40 自动不排、手动仍可（标警告）**、**年龄差自动硬上限 15 岁**。

**根因（旧实现）**：
- `TryAutoMatchmake` 对玩家君主**整条 return** ⇒ 玩家所在王国的封臣几乎不结婚；
- 同国 **90 天 ≤1 桩**，只按 Tier 差 1/≥3 的家族对选人 ⇒ 17 家一年最多 4 桩；
- `MatchWillingness` 同时管“意愿”和“选谁”：关系越好越愿意 vs 关系越差越优先，直接改会打架；
- 手动做媒是四步向导（A 家 → A 人 → B 家 → B 人），一桩一桩点。

| 项 | 新口径 |
|---|---|
| **两层拆分** | `MatchWillingness` 只做**意愿门**（关系正向）；新增 `MatchPriority` 只做**优先级**（关系反向） |
| **硬门槛** | 女方 **18~39**、年龄差 **≤15**、双方可婚、无军团/战斗/订婚、族长迁出规则成立、关系 ≥−10、意愿 ≥0 |
| **门第 50** | 家族等级 25 ＋ 领地数 15 ＋ 家族总人数 10（全部“越接近越高”） |
| **民族 20** | 同文化 +20；帝国×巴旦尼亚 −25；帝国×斯特吉亚/库塞特、瓦兰迪亚×巴旦尼亚 −10；其它跨文化 −5 |
| **关系 20** | `clamp(20 − 关系/2, 0, 20)`；−10~0 拿满、+40 归 0（只用于排序，不改变意愿） |
| **年龄差 15** | ≤5 岁 15；10 岁 5；15 岁 0；>15 自动排除 |
| **催婚 10** | 25–35 每人 5；20–24/36–40 每人 3；18–19/41–45 每人 1；>45 0 |
| **自动媒官** | 玩家君主也开，**只替封臣**；同国 **30 天 ≤1 桩**；同族 **180 天**冷却；玩家家族仍走嫁女/求配确认 |
| **媒人台** | 御前会议→恩典→「媒官推荐」：Top 8 具体配对、显示五维评分、**多选一次撮合**；只含封臣 |
| **手动** | 四步向导保留；40+ 女性 / >15 岁年龄差仍可手动办，行内标“自动媒官不排”警告 |

**数据/频控**：`AiActionLedger.MatchmakeVassal`（30 天，与 `Matchmake` 90 天求配分开）；`matchmake_clan_<clanId>`（180 天/族）。无新增存档类/字段（`MarriagePair` 不落盘）。

**代码**：新增 `Core/MatchPriority`、`Core/MatchmakingEngine.Recommend`、`Models/MarriagePair`；重构 `TryAutoMatchmake`；`GraceUI` 新增「媒官推荐」批量屏与手动警告；5 项 `MatchPriority` 单测。

**验证**：编译 0/0；测试 **178 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=0`）；部署 **914432** B / `1A895EEE4120…` 三方一致；DLL 标记 `媒官推荐` / `MatchPriority` / `MatchmakeVassal` / `matchmake_clan_` / `BuildRecommendedPairs` FOUND。**待实机复测**。

## [未发版] - 2026-11-01（派系合并：立场趋同的两派收口 ＋ 竞标“不参拍”通知静默）

**用户实测/口径**：
- `撒余特和季希诺夫这两家的家主性格特质一样，关系也还不错，但是就是建立了两个主张一致的不同派系`；
- `可以，就照着你的建议来`（即上一轮建议的“两派合并”）；
- `进入游戏以后经常会刷频领地信息…就是什么地方还在我手上没有分配的那个信息`。

### 一、派系合并（`MergeFactions`）

**根因**：旧 `UpdateFactions` 只有“入派 / 立派 / 退派 / 解散”四条路，**没有“两派合并”**。日志实证：
- 10-29 00:55 `季希诺夫 加入以 撒余特 为首的派系` ⇒ 两家原本同派；
- 10-31 22:00 派系立场 `中庸·中庸·中庸`，撒余特个人 `集权·主战·中庸` ⇒ 距离 **2** 踩 `FactionStanceDisagree`；
- 22:02 `撒余特 退派抗议`（与季希诺夫关系 −5），转投 `忒律科斯` 派（距离 0、关系 95）；
- 11-01 两派立场各自漂回 `集权·中庸·中庸`，但**没有合并规则** ⇒ 永久并立（用户截图）。

**新判据**（`RoundtableEngine.MergeFactions`）：
1. 两派**立场距离 = 0**；
2. 两派**领袖关系 ≥ `FactionJoinRelation`(25)**；
3. 合并后人数 **≤ `MaxFactionSize`(4)**；
4. 两派各自不在 **90 天合并冷却**内（`ClanFaction.LastMergeDay`，`SaveableProperty(24)`）；
5. 小派并入大派；同规模按领袖影响力定接收方；合并后**按影响力重选领袖**；
6. **玩家所在派系不自动合并**（改变玩家归属/领袖须先问）；
7. 日志 `[派系·合并] … 立场距离 0、领袖关系 X ⇒ 合为 N 家（新领袖 Y）`，不额外弹通知（避免刷屏）。

**调用点**：`UpdateFactions` 在 `RefreshFactionStances` 之后调用；若发生合并再刷新一次立场/凝聚力，随后才做异议/罢免判定。

### 二、竞标“不参拍”通知静默

**症状**：进入游戏/读档后，对**每一座还在王室手里未分配**的城，都会弹一次
`「X」开始竞标…你现有封地 N 处，已达 5 座门槛…这是一条通知：依惯例你不参与本次竞标`。
根因：`FiefAuctionUI.TryNotifyPlayer` 的大贵族分支每次读档都会重弹，而
`FiefAuctionState.PlayerNotified` **没有进 `PendingFiefSnapshot`** ⇒ 读档后归零。

**修法**：
- `PendingFiefSnapshot` 新增 `[SaveableProperty(9)] PlayerNotified`，存档导出/重建排期时一并搬运；
- 大贵族（≥ `MaxFiefsForBid`）分支**不再弹屏**，只写一行详细日志（`Log`，不占正常日志）；
- 删除随之不再使用的 6 个文案键：`fief_auction_notice_head/sub/foot`、`fief_auction_not_bid`、`fief_auction_not_bid_detail`、`fief_auction_ok`；
- 玩家要看未分配领地，走御前会议「分配领地」（`FiefCouncilUI`），不再靠弹窗刷频。

**验证**：编译 0/0；测试 **173 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=0`）；部署 **903680** B / `F4CC2970…` 三方一致；DLL 标记 `[派系·合并]` / `LastMergeDay` / `PlayerNotified` FOUND，旧 `fief_auction_notice_head` 已不存在。**待实机复测**。

## [未发版] - 2026-11-01（战功待偿：拍卖分红 / 免费分封扣关系 / 5 年按季结算）

**用户口径**（原话）：`如果打下了城，被君主拿着，参战家族可以计一个临时或者隐性不忠，直到这个城被人获得（君主也算，暂时算五年时间，超过五年还在君主手上就结算），按照获得的方式计入不忠，如果是战功分红，那么清不忠，因为获得了补偿，如果是免费分的，那么就扣对应关系`。**用户拍板一次落实到位**。

**旧规则的问题**：`ApplyFiefAuctionConsequences` 的"未参战却拍得城池 **+2**"落在**买家**头上——买家付了钱、拿了地，反而涨不忠；卖地的王室不记，是单边受益。买 4 块地即 +8 ⇒ 触发褫夺，可能把刚买的地收回，直接打断"有钱-买地-更有钱"的循环。

| 项 | 新口径 |
|---|---|
| **挂账** | 攻下城当天，按该城上一场据点战的真实战功，给参战家族挂"待偿"；**每城合计 3.0**，最多 8 家，排除统治家族/雇佣兵/无族长；无战功记录（外交移交等）**不挂** |
| **拍卖** | 成交价的 **20%** 作战功分红，按待偿权重分给参战家族；钱从赢家已支付的全额里出（不凭空印钱）；**待偿清零、不记不忠** |
| **免费分封** | 无分红；未获地者与君主关系 **−6×份额**、与受封者关系 **−3×份额**；受封者本人不罚自己；**待偿清零、不记不忠** |
| **君主保留** | 满 **5 年（420 天）** 后按季转真实不忠；**每族每季 ≤2.0**，余账留到下季（防 10 块城同时到期一次爆表） |
| **作废** | 城丢 / 据点不存在 / 家族离国或无族长 / 重复攻下 ⇒ 待偿作废 |
| **旧规则** | 战功第一未获城 +3 / 前三 +1 / 未参战拍得 +2 **全部删除**；`MeritTopRelief`（战功第一 −2）**保留**（打仗本身的即时奖励） |

**数据与存档**：`KingdomState.FiefClaims` ＋ `RoundtableSaveState.FiefClaims`（`SaveableProperty(31)`，同名同型由 `SnapshotMirror` 自动搬运）；`FiefClaimRecord` 注册号 **19** ＋ 容器；`ClanObedienceRecord` 追加字段 **6/7** 做"每族每季 ≤2.0"跨据点共享闸。`ActiveAuctions` 仍不持久化，但待偿账独立持久化 ⇒ 读档不丢。

**代码**：新增 `Core/FiefClaimLedger`（挂账/结算/5 年 tick）、`Core/FiefClaimMath`（纯函数，5 项单测）、`Models/FiefClaim`；`WarMeritTracker.GetSiegeClaimShares` 读私有战功账并归一化；`FiefAuctionEngine.Schedule/Finalize/GrantFree/CancelPendingDistribution` 四处接线；`RoundtableBehavior` 每日 `FiefClaimLedger.Tick`；`StateManager.ApplyMatureFiefClaim` 做季闸；拍卖/分封页新增待偿、分红、免费分封关系罚说明。

**日志口径**：`[战功·待偿]` / `[战功·分红]` / `[战功·未偿]` / `[战功·逾期]` / `[战功·作废]`（逐条带数额与对象）。

**文档**：`docs/design/变更案-2026-11-01-战功待偿与封地取得.md`（状态机/参数/边界/验收）；实测清单第三十二节；蓝图分封层同步。

**验证**：编译 0/0；测试 **173 通过 / 0 失败 / 4 Skip**（新增 5 项待偿纯函数用例）；门禁 `passed=8 failed=0`（release `staleDll=1` 为部署前常规，部署后 0）；部署 **903168** B / `AD378487F0DC…` 三方一致；DLL 标记 `[战功·待偿]` / `[战功·分红]` / `[战功·未偿]` / `[战功·逾期]` / `fief_claim_pending_line` 均 FOUND。**待实机复测**。

## [未发版] - 2026-11-01（不忠越线的褫夺：玩家君主改为手动确认）

**用户口径**：`StateManager.ApplyTreasonConsequence：某族不忠 ≥ 8 时，自动抄没一处封地归王室（日志 [叛国] … 剥夺其…）。这个玩家侧也要改手动，弹一个提示，XX家族不忠到XX，是否褫夺封地，然后给个是/否选项，是就褫夺，否就取消`。

| 项 | 旧行为 | 新行为 |
|---|---|---|
| **玩家是君主** | 每日结算发现不忠 ≥8 ⇒ **自动**抄没一处封地（`[叛国] … 剥夺其…`） | **不自动**；入 `TreasonDecisionQueue`，由 `UI/TreasonAsk` 弹「是/否」；是 ⇒ 抄没，否/ESC ⇒ 取消 |
| **AI 君主** | 自动抄没 | **不变**（与玩家批准共用 `StateManager.ExecuteTreasonConfiscation`） |
| **玩家是封臣** | 被 AI 君主自动抄没（案一 §四.5） | **不变** |

- **弹出时机**：不忠值每日结算跨过/维持 ≥8 时入队；屏忙／战斗／对话／菜单时**原地等**（`M2LayerHost.IsHostAllowedNow`），回到地图屏再弹（与 `ConsentAsk` 同构）。
- **提示内容**：`{家族} 不忠已达 {X}（门槛 8）：是否褫夺其封地「{封地}」收归王室？` 两行：`褫夺封地` / `暂不褫夺`，详情各写后果。
- **是**：`ExecuteTreasonConfiscation` —— 易主 → 不忠回落 **3.0** → 记 `violation_confiscate` → `[叛国]` 留痕。**不另扣关系与君恩**（这是叛国后果，不是恩典档的「褫夺·封地」）。
- **否／ESC**：保留封地、不扣不忠；按家族在 `AiActionLedger` 记 **30 天**冷却（键 `treasonask_<clanId>`，随档），30 天内不再就同一家族追问。**不扣关系**。
- **执行前复核**：`settlement.OwnerClan == clan`；局面已变则中止并留痕，绝不"抄一块已经不是他的地"。
- **队列是内存态**：读档会丢掉未答条目（玩家没答就什么都没发生），下一日结算会重新入队。
- **分层**：Core 只登记 `TreasonDecisionQueue`（不依赖 UI，红线 6）；UI 的 `TreasonAsk.Tick` 由 `RoundtableSubModule.OnApplicationTick` 驱动；`RoundtableSessionReset` 换局清理队列与 UI 静态（12 → 14 项）。

**验证**：编译 0/0；测试 **168 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=1` 为部署前常规，部署后已 0）；部署 **890880** B / `2EBE475D…` 三方一致；DLL 标记 `褫夺·待裁` / `褫夺·裁决` / `是否褫夺其封地` 均 FOUND。**待实机复测**。

## [未发版] - 2026-11-01（玩家是君主时，AI 不得代行恩典/褫夺）

**用户实测**：`通知有个提示说阿斯嘉兰德发生了一次褫夺，但是我自己没有做过这个操作` ⇒ 怀疑"玩家的褫夺被 AI 代办"。

**日志实证**（15:45:17）：

```
[恩典] 布卢托斯 **褫夺·罚金（金库 25%）** 弗罗林 374443 第纳尔｜关系 -10｜不忠 +1.0（记恨）｜君恩 -1
[离心] clanfound_player_faction_26549 不忠 3.8 → 4.8（violation_royal_forfeiture）
```

- `布卢托斯` **就是玩家家族**（同日 `[立族·关系] … 对玩家家族（布卢托斯）关系 -9` 实证），且是该国统治家族；
- `弗罗林`（`clanfound_player_faction_26549`）是玩家分出去的支族；
- ⇒ **玩家君主本人没点任何按钮，AI 拿玩家的君权罚了玩家的封臣**。

**根因**：`GraceEngine.TryAutoGrace` 只判总开关，而 `RoundtableBehavior.OnDailyTick` 对**所有王国**每日调用
⇒ 玩家君主这一支也被"画像分流（罚/赦/赏）"接管。案一 §四.4 的既定口径是：
**玩家是君主 → 弹界面自决；AI 君主才走自动分流**。同源先例：`ResolvePendingMotions` 首行
「玩家是君主 ⇒ 审批权在玩家手上，AI 不代行」。

**修法**：`TryAutoGrace` 开头新增 `if (RoundtableEngine.IsPlayerRuler(kingdom)) return;`
——玩家君主的恩典/褫夺只能从御前会议 `GraceUI` 发起；AI 王国的自动分流一字未动。

**不在本次范围（另一条自动线）**：`StateManager.ApplyTreasonConsequence`（不忠 ≥ 8 时抄没一处封地）
仍是**规则后果**、不是 AI 代行；玩家君主若要阻止它，需另立口径（本轮未改；**后一批已改为手动确认**，
见上方 2026-11-01「不忠越线的褫夺：玩家君主改为手动确认」节）。

**验证**：编译 0/0；测试 **168 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=1` 常规）；
部署 DLL **885248** B / `44E9D557…`，dev＝module＝release 三方一致。**待实机复测**。

## [未发版] - 2026-10-31（立族定制 NPC 固定 4 名 ＝ 2 男 2 女）

**用户口径**：`立族以后三个NPC都是男性，这导致个问题，满地图的未婚男青年，这个感觉不太好，改成固定2男2女好了，属性用之前的老办法来处理，之前是战将一个、统帅一个、内政主管一个，我们新加的这个新的NPC就固定内政主管的模板好了`。

| 项 | 新口径 | 旧口径 |
|---|---|---|
| **人数** | **固定 4 名**（`CustomNpcCount = 4`；政体档案多传也按名额表封顶） | 3 名（共和国 4） |
| **性别** | **2 男 2 女**（前两男、后两女） | 3 名全男 |
| **档位** | NPC[1] 战将（男）／[2] 统帅（男）／[3] 内政主管（女）／**[4] 内政主管（女，新增）** | 战将／统帅／内政主管 |
| **属性** | **沿用老办法**：`CombatTable`（4 战斗面 Σ540）× `CivilTable`（3 内政面 Σ1380）正交合成 Σ1920；诺德另加海战 Σ≤350 | 同左（未动数值表） |
| **性别来源** | **模板 `is_female`**（`CreateSpecialHero` 没有性别参数）⇒ XML 新增 4 个女性壳 `clanfound_lord_shell_female_*` | 4 个男壳 |

- **为什么不是"造完改性别"**：`Hero.IsFemale` 即 `CharacterObject.IsFemale`，没有可写 setter；`HeroCreator.CreateSpecialHero` 也无性别参数 ⇒ 只能靠模板。
- **女性壳缺失时的降级**：回落同战斗面的男性壳并 `LogError`（禁止静默把 2 男 2 女变成男 3/女 1）；4 个女性壳齐备时不会走这条。
- **外貌 / 名字自动跟随**：`ApplyCultureAppearance` 按 `character.IsFemale` 取同性别参照模板；`RenameHeroByCulture` 走女性名字表 ⇒ 无需另写逻辑。
- **验收读数**：`[立族·成立] 定制 NPC[i] …｜性别 女/男｜档位 …` 逐条打印；族级汇总行追加 `（男 N / 女 M）`。
- **政体档案**：`GovernmentProfile.InjectNpcCount` 默认 3 → 4；共和原本就是 4，所有政体统一为 4。

**文档**：实测清单第二十九节新增判据；蓝图立族行同步。**验证**：编译 0/0；测试 **168 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=1` 常规）；部署 DLL **885248** B / `0A4F2D5D…`、XML **46590** B / `51A96E99…`，dev＝module＝release 三方一致。**待实机复测**。

## [未发版] - 2026-10-31（立族玩家选人扩池：同伴 ＋ 族人，子女可随迁）

**用户口径**：`还是立族的问题，我刚刚发现玩家的立族动议可选人物里没有自己的儿子女儿`
⇒ 拍板方案 A：`扩到同伴 ＋ 本族族人`；并确认 **"每族终身一次"对玩家无效（玩家可无限，AI 仍每族一次）**。

**为什么之前选不到**：玩家路径的选人池硬编码为 `Clan.PlayerClan.Companions`（流浪者同伴），
而子女属于 `Clan.AliveLords`（家族领主）——原版这两个集合互不相交（2026-10-31 读码实证：
`ClanMeetingUI.RouteFound` 只遍历 `Companions`；设计出处《变更案-2026-09-20-新家族成立》§4.3.1 B
"玩家提议 = 指定流浪者同伴"）。

**改动（四处同源）**：

| 位置 | 改动 |
|---|---|
| `ClanMeetingUI.RouteFound` 取人池 | `Companions` ＋ `AliveLords`（排除族长本人 / `IsChild` / **配偶是族长的人**） |
| `ClanMeetingUI.CreateFoundMotion` 回认池 | 同步同上——否则界面选中的子女会在回认时被**静默丢掉** |
| `ClanFoundationEngine.BuildMigrateSetForChosen`（**新，取代 `BuildMigrateSetForCompanions`**） | **按户归一**：选中已婚女性且配偶同族/成年/非族长 ⇒ **丈夫当户主**（新族长取家庭内男性，2026-09-26 口径）；**按户去重**：夫妻都点只展开一次。返回集合首位即新族长 |
| 选人屏与文案 | 两栏标注「同伴 / 族人」＋ 等级；已婚女性行明写"其丈夫将出任新族长"；标题改「指定分家人手」 |

**随迁语义（用户要求重点验的一条）**：选中夫妻中的任何一方 ⇒ `BuildMigrateSet` 把
**本人 ＋ 同族配偶 ＋ 全部子女**一并迁走；**选中妻子时丈夫出任新族长**（`members[0]`），她本人与子女随迁。
**族长的配偶整户不可分**——否则"把人迁走"等于把族长带出本家（2026-09-26 实机事故的同类）。

**约束不变**：

- **玩家家族不受"每族终身一次"上限**（2026-10-25 已改：`HasReachedFoundLimit` 对 `Clan.PlayerClan` 恒 false）；
  **AI 家族仍每族一次**。
- **同源待批不重复提**仍适用于玩家（防两条同源动议落地时互相掏空，2026-10-02 事故）。
- **分家后源家族至少留一个完整家庭**（`CountIntactFamilies` 闸门，AI 与玩家同源）。

**验证**：编译 0/0；测试 **168 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=1` 常规）；
部署 **884224** B / `ABC03E88413B…` 与源一致；DLL 标记 `指定分家人手` / `族人` 均 FOUND。**待实机复测**。

## [未发版] - 2026-10-25（赐婚"还是不行"的真因：卸掉伴侣后 `Clan` 读成 null）

**用户实测**：`结婚好像还是不行`（撮合：`豁鲁真` × 玩家家 `可逻特`）。

**日志**（`council_debug.log`，01:04:13 —— 上一轮的"判定前置＋回滚"已生效，所以这次**没有半桩**，只是**没成婚**）：

```
[赐婚] 卸下伴侣身份：豁鲁真（原雇主 布卢托斯）
[赐婚] 豁鲁真 由流浪者转为家族成员（Occupation=Lord）
[赐婚] 回滚身份：豁鲁真 ⇒ 职业 Wanderer、伴侣 布卢托斯
[赐婚] 回滚身份：可逻特 ⇒ 职业 Lord、伴侣 无
[赐婚] 跳过（原生不认可此对）：豁鲁真 × 可逻特｜已回滚身份改动
```

**根因（1.5.4 IL 实证，本轮新反汇编）**：

| 事实 | IL 依据 | 后果 |
|---|---|---|
| `Hero.Clan` 的 getter ＝ `CompanionOf ?? _clan` | `Hero::get_Clan` | 有伴侣身份时读到的永远是**雇主家族**，`_clan` 被完全遮住 |
| `Hero.Clan` 的 setter **只写 `_clan`**，不碰 `_companionOf` | `Hero::set_Clan` | 改归属与摘伴侣是两件事，可以且必须分开做 |
| `RemoveCompanionAction.*` **只清 `CompanionOf`**，**不写 `_clan`** | `ApplyInternal` 仅 `set_CompanionOf(null)` | 旧顺序"先卸伴侣 → 再判原生"下，**流浪者同伴的 `Clan` 读成 null** |
| `IsCoupleSuitableForMarriage` **第一句**就查双方家族 | `IsClanSuitableForMarriage(a.Clan) && …(b.Clan)`；`IsClanSuitableForMarriage(null)` 直接 false | 这一对必然被原生拒绝 |

`豁鲁真` 是 `Occupation.Wanderer`、`CompanionOf = 布卢托斯`、`_clan = null` 的同伴 ⇒ 旧顺序下必被拒。
同一个坑 TavernRecruiter（酒馆招募流浪者）的同伴成婚已经踩过，它的做法正是**先 `Clan = 目标家`、再摘同伴身份**。

**修法（都在 `Marry` 内）**：

- **先预写 `_clan` ＝ 接收方**（`h.Clan = destClan`，setter 自带"相同则早退"），**再**摘伴侣身份。卸掉 `CompanionOf` 之后 `Clan` 仍有值，原生第一关能过；中途任何一步抛异常，`Clan` 也不会掉成 null（婚礼过场取 `ClanBanner` 同理）。
- **摘伴侣改走原版通道** `RemoveCompanionAction.ApplyByByTurningToLord(destClan, h)`：内部 `CompanionOf = null` ＋ 派发 `OnCompanionRemoved`，`detail=3` 不动部队名册（脱队仍由 `DetachIfGuest` 统一处理）；订阅方在对话上下文抛异常时按**终态**判定，不因异常中止。
- **回滚补齐 `_clan`**：新增只读 `GetRawClan`（反射读 `_clan` 字段，避开 getter 的 `CompanionOf` 遮挡）。`RestoreMarriagePrep` 的顺序是 **职业 → 伴侣 → `_clan`**（先把 `CompanionOf` 挂回去，清 `_clan` 时 `Clan` 有兜底，不会短暂为 null）。

**验证**：编译 0/0；测试 **168 通过 / 0 失败 / 4 Skip**；门禁 `passed=8 failed=0`（release `staleDll=1` 常规 WARN，deploy 无 `-Dest` 已 SKIP）；部署哈希 **A0204C4F…** 与源一致；DLL 标记 `预写家族` / `回滚家族归属` 均 **True**。**待实机复测**。

**旁注**：本轮只补"能不能成婚"。若 `[赐婚·复核]` 仍报 `原生判定=False`，剩下的拦路者只可能是近亲／Romance 预约／其它 MOD 的 `CanHeroMarry` 事件（`MarriageBlockReasonKey` 已覆盖前者之外的所有硬条件），届时按该行读数定向排。

## [未发版] - 2026-10-25（立族次数上限：AI 每族一次，**玩家家族不受限**）

**用户口径**（两轮）：

1. `给立族加个限制，每个家族只允许一次立族，控制一下数量，要不然到大后期全是新家族`；
2. **2026-10-25 追加**：`让玩家家族可以不受立族次数限制`。

| 项 | 口径 |
|---|---|
| **上限** | **AI 家族**每族终身只能分出**一次**新家族（`MaxFoundingsPerSourceClan = 1`） |
| **玩家家族** | **不受次数限制**（`HasReachedFoundLimit` 对 `Clan.PlayerClan` 恒为 false）；仍受"源家族必须留下至少一户完整家庭"的既有资格判据 |
| **计数源** | `ClanFoundationRecord.SourceClanId`（既有成立记录，随存档）⇒ **对老档追溯生效**，无需重新立一次才生效；玩家家族同样计数，只是不参与上限判定 |
| **同源待批** | 已有待批立族动议的家族不再产第二条（**玩家也不豁免**：同源双动议会在落地时互相掏空，2026-10-02 事故的成因） |

**四道口，同一把尺**（玩家豁免只写在 `HasReachedFoundLimit` 一处，四道口自动一致）：

- **提议**：AI 走 `ShouldClanFoundAsSource`（候选池过滤）；玩家走 `ClanMeetingUI.RouteFound`，且家族会议议事单**变灰并写明原因**（`M2ChoiceItem.Enabled=false` 的既有语义就是"点了只显示原因"）。
- **受理复检**：`ResolvePendingMotions` 发现主家已达上限 ⇒ **当场作废**，不退回待批（那只会每轮重复撞闸并占掉当日裁决名额）。
- **执行**：`Found()` 在**动任何东西之前**拦下——这是唯一权威的一道，改版前已存在的待批动议、玩家手上的旧动议都绕不过它。
- **批准口**：`ClanMotionUI.DecideApprove`（玩家是君主时的唯一裁决点）当场作废并播报，不放它进 `Found()` 再 Revert。

**观测**：`[立族·AI 提议]` 行新增 `已达上限=N`。否则候选池被抽干时日志只显示"有候选=否"，事后分不清是**没人够格**还是**大家都立过了**。

**文档**：实测清单第二十七节新增判据与反证；`蓝图.md` 立族路线行同步注明该上限。

**验证**：编译 0/0；测试 **168 通过 / 0 失败 / 4 Skip**（计数用例覆盖 `ClanFoundationRegistry` / `ClanMotionRegistry`）；门禁 `passed=9 failed=0`（release `staleDll=1` 为常规 WARN）。**待实机复测**。

## [未发版] - 2026-10-25（赐婚半桩修复：判定前置 ＋ 迁出方脱队）

**用户实测**：`好像没成功……人虽然出去了，但进战斗还在我部队里`（嫁女：皇室女 `亦克楞` × 阿勒都速尼特家 `可逻特`）。

**日志实证**（`council_debug.log`，00:09:44）：

```
[赐婚] 卸下伴侣身份：亦克楞（原雇主 布卢托斯）
[赐婚] 亦克楞 由流浪者转为家族成员（Occupation=Lord）
[赐婚] 跳过（原生不认可此对）：亦克楞 × 可逻特
```

**根因两条**：

| 层 | 缺陷 | 后果 |
|---|---|---|
| **原子性** | `Marry` 把"卸伴侣 ＋ 转 Lord"排在原生 `IsCoupleSuitableForMarriage` **之前**，判定失败直接 `return`，副作用不回滚 | 人从流浪者变成家族成员（看起来"出去了"），却没成婚，仍留在玩家队伍里进战斗 |
| **脱队** | 原生 `MarriageAction.ApplyInternal` 只调 `HandleClanChangeAfterMarriageForHero` **改家族**，**完全不碰 `MemberRoster`** | 即便成婚，从玩家队伍里嫁出去的人仍按名册跟随玩家，进战斗照出场（与立族 ⑮ 同一课，2026-09-21 实机已证） |

**IL 实证**（`DefaultMarriageModel.IsSuitableForMarriage`，游戏 1.5.4，Mono.Cecil 只读反汇编）：
`IsActive` ＋ `Spouse == null` ＋ **`IsLord`** ＋ `!IsMinorFactionHero` ＋ `!IsNotable` ＋ `!IsTemplate`
＋ `PartyBelongedTo?.MapEvent == null` ＋ **`PartyBelongedTo?.Army == null`（不在军团中）**
＋ `IMarriageOfferCampaignBehavior.IsHeroEngaged` 为假 ＋ 年龄 ≥ 18。
`Hero.CanMarry()` ＝ 该判定 ＋ `CanHeroMarry` 事件；`MarriageAction.ApplyInternal` 第一步就是它，不认可时只 `Debug.Print` 一句就返回（不抛）。

**修法四条**：

- **判定前置**：新增 `MarriageBlockReasonKey` 复刻上述硬条件（`IsLord` 一项给流浪者开例外——`Marry` 会先转 Lord），**不通过即零改动返回**；日志写出 `此刻不可婚·<原因>` 与关键读数（IsLord/职业/军团/战斗/婚约）。
- **失败回滚**：原生复核仍不认可，或 `Apply` 后配偶未互指 ⇒ `RestoreMarriagePrep` 把 `Occupation` / `CompanionOf` 恢复原值（`SetNewOccupation` 与 `CompanionOf` setter 都走原生通道，可对称回滚）。
- **迁出方脱队**：新增 `DetachIfGuest`——成婚迁家族后，对寄居在别人队伍里的当事人执行 `MemberRoster.AddToCounts(-1)`，由原版 `OnHeroRemoved` 置空 `PartyBelongedTo`；只动"寄居"者（自己当队长的队伍与玩家本人不动），日志读回兵员数。
- **UI 同源预筛**：嫁女三步、撮合、吸纳的候选均按同一把尺置灰并写明原因（典型：`在军团中（先解散军团再办）`）。旧版全部可点，选完才被原生拒绝，玩家只看到"没成功"。

**验证**：编译 0/0；测试 **165 通过 / 0 失败**；门禁 `passed=7 failed=0`（release 的 `staleDll=1` 属发布目录未更新，常规）；部署哈希一致；DLL 标记 `赐婚·脱队` / `此刻不可婚` / `回滚身份` 全部 FOUND。**待实机复测**。

## [未发版] - 2026-10-24（族长联姻口径改向：男族长外娶 / 女族长招赘）

**用户拍板**：`赐婚怎么不能赐婚给未婚的家族族长？` ⇒ 取代 2026-10-04 的"族长一律不得联姻"。

| 情形 | 新口径 |
|---|---|
| **男族长** | **可外娶**：新娘迁入他家，族长本人不动 |
| **女族长** | **不外嫁，改招赘**：新郎迁入她家，女族长本人不动 |
| **双方都是族长** | **不办**（无论谁当接收方，另一方都要被迁出 ⇒ 必然半桩） |
| **吸纳** | **仍一律拒绝族长**（它要的正是"把人迁进皇室"） |

- **根因**：10-04 的半桩真正来自"**被迁出的那一方是族长**"；男族长当新郎时他家是接收方、无需迁出，当年把他一并禁掉属过度收窄。
- **判据三层同源**：`ResolveDestClan`（女族长 ⇒ 她家，否则男家，调用方 receiver 优先）＋ `CanPairByLeaderRule`（UI 预筛）＋ `Marry`（执行层只拒"迁出方是族长"）。
- **候选层放宽**：`StillEligible` 只判"存活／未婚／适龄"；`FindEligible` 新增 `mustMigrate`，吸纳／求配仍要求"要迁出的那位非族长"（`PickRoyal` 亦保留 `h != ruling.Leader`）。
- **取人改正**：`TryPickPair` / `TryPickDowryPair` 按配对规则枚举，取代"各取第一个异性"——旧法在"两家第一个都是族长"时会选出不可办的一对，白跑一次。
- **UI**：嫁女／撮合候选人标出族长身份与方向（"外娶：她入他家"／"招赘：他入她家"）；意愿之外再按配对规则置灰，避免"选了却点了没反应"。
- **文档**：`蓝图.md` §三 第 9 条 ＋ `reviews/两案完整版实测清单-2026-10-03.md` 第二十三节同步改向。

## [1.3.1] - 2026-10-19（对外正式发布 · 君主流程 / 封地三路封闭 / 议和三量纲 / 疲劳战损比 / 决策计时）

**本版涵盖（2026-10-07 ~ 10-19，按主题；每条都带提交号可回溯）**

| 主题 | 关键提交 | 一句话 |
|---|---|---|
| **君主流程去冗余** | `8b910fe` `58f290d` | 君主不进游说、不进「提案确认」屏；进攻档直接进各家之议，建设/防御档直接落定 |
| **雇佣兵不得持地（四条路）** | `ef56b84` `11f0f80` | 分封链五处 ＋ 战功链四道；含「读档后旧 `TopContributorClanId` 不作数」 |
| **退盟不得带走封地** | `bd4cbfb` `e6d805d` | 新增 `MercenaryFiefGuardPatch`；**只认雇佣兵** ＋ 开关 ＋ 取证日志（第一版一刀切被用户否决） |
| **君主分封必问 ＋ 自留城三路封闭** | `823d6c4` `645d0e5` `b9ccd1e` | `DecideGrantMode` / `ProcessVassalRequests` / `GrantToBest` 三处统一：玩家是君主 ⇒ 只提醒、不授地 |
| **意见模型改三态** | `6e2db96` `0f8896f` `f65e9e1` `f467ceb` | 支持（可多档）/ 中立（不降票）/ 反对（1~2 档）；君主家族不进各家之议 |
| **界面六项收口 ＋ 文本归一** | `de47dc5` 等 | 议程与盟约去括号、右列说明下移、他族私盟独立页、`pactst` 只留盟约页 |
| **议和量纲修正** | `3e0f150` `83ee7a2` `1cecf83` `ffebdf1` | 量出百万级门槛；战事进展（×5000）与战争疲劳（×180 万）**等权各半**接入议和；含一次被否决的自我纠正（84 天豁免回滚 `460d8cf`） |
| **战争疲劳吃战损比** | `10e8fd6` `89d95cb` | 我方损失∶对方 ≤1:3 ⇒ 1×；=3:1 ⇒ **10×**；只算比例；**统一到所有王国** |
| **决议计时不再重置** | `7d506ea` | 同档重议沿用原起点 ⇒ 252 天安全阀首次真正生效（新增存档字段 27/28） |
| **工程与发布** | `82dbd2d` `50619dd` `edba87a` `4662135` `ce383d2` `a5facef` `db2d5e2` | CHANGELOG 4668→326（历史卷 6207）、项目报告 493→105、版本号 `v1.3.0`⇒`v1.3.1`、工坊配置（ItemId 3800890935，变更说明 246/250 字节） |

> **对外版本**：`SubModule.xml` 的 `<Version>` 由 **`v1.2.2` ⇒ `v1.3.1`**（用户指示"往前推一个小版本号，最后一位"）。
> ⚠️ 该字段是**存档兼容开关** ⇒ **老档会弹「模组不匹配」**（定版固有代价，用户已确认）。

**甲 · 分封：君主自留的城不得被自动送走（三条独立路径，逐条封死）**

| 路径 | 代码 | 提交 |
|---|---|---|
| ① 定处置方式（AI 替玩家拍板） | `DecideGrantMode` | `823d6c4` |
| ② 封臣申领（满 10 天按关系/影响力自动批） | `ProcessVassalRequests` | `645d0e5` |
| ③ **角逐无人出价 ⇒ 判给战功第一** | **`GrantToBest`** | `b9ccd1e` |

⇒ 三条全部统一为：**玩家是君主 ⇒ 只提醒一次、不授地**，城留在君主名下，是否恩赐走「恩典 → 封地」。
⇒ **定位手段**：给 `GrantFree` 加**只读调用栈探针**（`[分封·栈]`），第三次实测一次命中 `GrantFree ← GrantToBest ← ResolveContest ← TickAuctionV2`。
⇒ **教训**：同一意图（"君主拍板"）散在**三个入口**时，逐条堵必然漏 —— 该找**唯一出口**（本轮三次才堵全）。

**乙 · 议和：量纲错配是"打 2:1 仍不肯和"的真因**

- **取证**（只读探针）：`[议和门槛]` / `[议和终审]` / `[战事进展]`（`GetDecisionMakingThreshold` / `IsPeaceSuitable` / `GetWarProgressScore`）。
- **实测数值**：门槛 22~36 万级；瓦兰迪亚综合分 **−1,410,026**（你侧 +569,258）；**原版评分本身是百万级尺度**。
- **结论**：MOD 的 `PeaceBias`（+400）、`PeaceWeight`（数百）合计不到 **0.1%**，**根本翻不动结论**（与"免费分封"那次量纲坑同类）。
- **修正**：
  - `WarProgressPeaceScale = 5000`：用**原版自带**的战事进展（界面上那个 659.9 : 300.0）加权，**只抬落后方**；
  - `FatiguePeaceScale = 1,800,000`：**战争疲劳接入议和**（此前只有立族/军心/代价三个消费点，议和一次没用过），与战局项**等权各半**。
- **参数语义订正**（反射实证）：`GetScoreOfDeclaringPeace(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace)` ⇒ `__0` 是**宣布和平方（发起者）**；旧注释写成"被评估是否接受的一方"**是错的**。

**丙 · 战争疲劳：战损比计入（用户口径）**

> "我方和对方战损比 **1:3**，于情于理战争疲劳都不应该有加权，只有时间积累；如果是 **3:1**，那么战争疲劳的积累就应该**极快**。"

- `WarFatigueMath.Multiplier`：`我方累计伤亡 / 对方累计伤亡` ⇒ `≤1/3` 返回 **1×**（仅时间）、`=3` 返回 **10×**、中间线性；**只算比例，绝对值不参与**。
- 数据源 `MapEventSide.CasualtyStrength`（**据点战与野战都记**；伤亡大头在野战）。
- **统一到所有王国**：攻守双方各国各记一次，AI 被打惨了也厌战（议和读的正是它自己的疲劳）。
- 新增存档字段 **29/30**（`SelfCasualtyStrength` / `FoeCasualtyStrength`，累积型状态必须存）；旧档默认 0 ⇒ 倍率 1×（行为与改前一致）。

**丁 · 决议计时：252 天安全阀此前从未生效**

- 根因：`CommitResolution` 每次落定都把 `StartDay` 刷成"本次召开日"，而战时会议频繁 ⇒ **倒计时不断归零** ⇒ `IsResolutionExpired` 永不成立（日志 `到期` 命中 0 次）。
- 修正：**同档重议沿用原起点**（计时连续）、换档才重新计时；新增存档字段 **27/28**，读档单独还原（否则反复读档可续期）。
- ⚠️ **自我纠正记录**：曾擅自加"大远征 84 天议和豁免"，被用户否决（"蓝图里早就有出口，你怎么又自己想办法"）⇒ **已回滚**（`460d8cf`）。蓝图既有出口是 **满 3 年（252 天）强制重议**。

**戊 · 意见三态**（`f467ceb`，详见下方同名节）与 **文本归一**（`e1409e8` 等）一并纳入本版。

---

> 以下各节按日期倒序，均为 `v1.3.1` 涵盖范围内的批次记录。


### 界面标题体系（三段式 · 三档字号）＋ 会议届数持久化（2026-10-07）

> 用户四轮实测反馈汇总。

| 项 | 提交 | 内容 |
|---|---|---|
| **标题规范** | `45f1c7d` | 用户定稿：**`御前会议（国是）／家族会议（家事）` · 二级标题 · 目标选择**，**最多三段**。第一批补齐 8 处缺首段的标题（议程／各家之议／私盟两页／退位／逼宫／训示抽调系／家族会议） |
| **字号三档自适应** | `869fb5c` | 牌匾固定宽 720 ＋ 标题 Brush 固定 28 号 ⇒ 三段式会顶框。prefab 内**叠放三个标题控件**（28／22／18），`TitleSizeL/M/S` 由 `M2ChoiceViewModel.ApplyTitleSize` 按字数切换（≤14／≤20／更长）。**不用 `Brush.FontSize` 绑定**：Gauntlet 的 Brush 是共享对象，写回会污染别处 |
| **会议届数持久化** | `79f29ba` | 根因：届数来自**静态** `RoundtableEngine._councilSeq`，读档被 `ResetStatics` 清零 ⇒ **从第 1 届重数**。改为 `KingdomState.CouncilSeqTotal` ＋ `RoundtableSaveState[26]` 持久化（Build/Apply 同步）；顺手删无消费点的 `_councilSeq`（复归 0 警告）。旧档缺字段 ⇒ 读 0，无回归 |
| **标题压缩（三段为限）** | `6cff2d5` | 恩典系全链路 26 处：步骤名并入二级（**恩典吸纳／恩典嫁女／恩典撮合**），三段为目标选择；赦免／恩典／褫夺入口补首段 |
| **界面批（六张截图）** | `de47dc5`＋`3f87905` | 议程删注解与读数；家族会议与派系页右列说明下移左下角（原成员表态删除）；**他族私盟新只读页**（`pactall`）；私盟两项只留盟约页；删三处括号；删死键 `politics_row_mine` |

**两次自纠（如实登记）**：① 派系页过滤写在项 `Add` **之前** ⇒ 等于没生效（"东西都在、就是位置不对"）；
② 批量替换的**通用规则回头命中已替换结果** ⇒ 造出双前缀（已修并全量排查）。

**部署口径更正（用户指出）**：**不得手写单文件 `Copy-Item`** ⇒ 按 `audit-deploy.ps1` 口径
**整体同步 `bin`＋`GUI`＋`ModuleData`**（`GUI\` 是模块发布物的一部分 —— `audit-release.ps1:40` 的 `allowedPrefix` 已确认；
玩家拿整个模块文件夹即可，**无需额外文件**）。

**四件套回填（本节同批）**：`CHANGELOG.md`（本节）／`项目报告.md`（本轮一批 ＋ 未闭环刷新）／
`代码规范.md`（**部署口径** ＋ **批量替换先长后短**两条）／`蓝图.md`（§4.7 标题规范与届数持久化）。

**第二轮（`c109789`／`22e2696`／`7abb8d8`）· 首段看入口**：

用户第二次反馈："**你家族会议的派系页面怎么还没改标题，还是御前会议？**" ⇒
**根因＝同一套页面被三个门复用，而首段写死**（`politics_title`＝"御前会议 · 政治生态"）。

- **机制**：`PoliticalEcologyUI` 新增 `_top`／`_mid`（**入口身份**）＋ **`RequestAs(kingdom, page, top, mid)`**；
  三个门各自传身份：**御前会议 → 政治生态** ／ **家族会议 → 私盟** ／ **家族会议 → 派系**
  （**每次进入显式设置**，不用静态默认兜底 —— 防"上次从家族会议进、这次从御前进"串标题）。
- **标题**：主列表 `{一级} · {二级}`；私盟两看板 `{一级} · 私盟 · 本家现状／他族全貌`；
  **派系页族全部子页** `{一级} · 派系 · 子项`（派系命令／选目标／现状／裁决建议／派系控制／缩小／定位调整／对齐轴）。
- **键值拆分**（避免拼出四段或重复）：`politics_ord_tgt_attack/defend_title` **只留命令类型**
  （主动出击／领土防御）；`politics_advice_title` **去掉自带"派系 · "**（中英同步）。
- **删键**：`politics_title`（写死标题的键；改动态后**零引用** ⇒ `dead-key` 风险 ⇒ 按键纪律删除）。

**发布（2026-10-07）**：**工坊已更新至 v1.3.0**（ItemId `3800890935`；线上上一版为 **v1.2.4**）。
包 `release\CalradiaRoundtable_v1.3.0.0_20261007.zip`（504,542 B，`audit-release` **PASS**）；
线上核验 `visibility=0`、`subscriptions=29`、`time_updated` 为上传后 1 分钟。
上传与两个坑（`steam_appid.txt`／`Console.ReadKey` 收尾异常）的**判据**见 `release-notes\steam_20261007.md`。
⚠️ `SubModule.xml` 的 `<Version>`（三处）**均保持 `v1.2.0.0`** —— 存档兼容开关，不随发布升。

### 承平判据修复 ＋ 雇佣兵边界（2026-10-08 ~ 10-09）

**① 承平判据**（`50a9ecc`）：`IsPeacetimeCouncilDue` 原先**只看天数**、签名里连 `Kingdom` 都没有 ⇒
交战国在"档位未到期"时会落进 `Peacetime` 兜底分支 ⇒ 播报出现"**承平已久**…直指 某国"的自相矛盾
（用户原话：*"如果是战时，那么不应该承平已久；如果是和平状态，那就不应该有远征"*）。
⇒ 签名加 `Kingdom` ＋ 前置 **`IsAtWarWithAnyone`**（只用原生 `IsAtWarWith`，**单一数据源**，不掺 MOD 目标账本；
取不到视为无战事，保守不掐死定期议事）。交战国的定期复核仍走 `TargetExpired`，不受影响。

**② 雇佣兵边界**（`95a0051`／`9a79a4f`／`69081ba`／本批）：用户口径
*"修正一下所有的逻辑，**除了国策都不应该对雇佣兵家族有关**……要不我当个雇佣兵还被国王褫夺，那我这雇佣兵不是白当了？"*

- **单一判据**：`RoundtableEngine.IsMercenaryClan`（原生 `IsUnderMercenaryService`，与 `IsPlayerProposer` 同源）。
- **国策（战略决议）保留** ✓ —— 雇佣兵要打仗，这是本职。
- **君权／国事：全排** —— 褫夺／恩典（资金·物品）／赐婚／**各家之议席位**／**逼宫**／**协防征调**。
- **家事：保留但三条限制** —— **立族不可**（既有：服役期内不得立族，"那是正式贵族才有的权利"）／
  **私盟只可军事与政治**（**经济不可**：给的是角逐让位与繁荣，属入国贵族的家底事）／
  **派系可被吸纳，但不可当领袖**（其一为雇佣兵⇒另一方领头；**双雇佣兵不许结派**；改选与重选均不计雇佣兵）。

### 新建国默认政体 ＋ 反对名单避让（2026-10-17，`6e2db96`）

用户实机两问（截图：议事页显示"阿斯加兰德 现行政体为「**无（未启用）**」"）。

**① 新建国默认政体 ＝ 联邦**

`GovernmentTypes.Of(kingdom)` 对"不在固定表内"的王国返回 `Neutral`（名"无（未启用）"）⇒
**玩家自建国的 `StringId` 必然不在表里** ⇒ 一上来**没有政体**。
⇒ 兜底改为 **`Federation`**（"松散联合"最贴近新立之国）；留痕文案同步改为"按**默认政体「联邦」**处理"；
玩家仍可在议事页**改制**到专制／寡头／共和（付影响力与第纳尔）。
⚠️ **固定表内的 8 个原版王国不受影响**（仍按表取，行为逐字未变）。

**② 提案者不再进自己的反对名单**

`GetOpposingClans` 原先只排除**玩家家族** ⇒ **AI 世界的提案者（统治家族，`proposer = kingdom.RulingClan`）
被列成反对者** ⇒ 出现"家族反对自己提出的国策"的荒谬播报。
⇒ 追加排除 **`kingdom.RulingClan`**；判据未变（仍是"自家最优提案 ≠ 落定档位"，与投票支持度同源），
只是把**提案者**从名单里去掉。

**部署**：`bin`＋`GUI`＋`ModuleData` 三目录整体同步；DLL **861,696 B** / `381DB6820DD9D07F…`（与仓库哈希一致）。
⚠️ 首次部署被 **`TaleWorlds.MountAndBlade.Launcher`（启动器）** 占用 DLL 而失败 ⇒ 关掉启动器后成功。
⇒ **教训（已入记忆）：部署前不仅要关游戏，也要关启动器。**

---

### 界面六项收口 ＋ 君主直决闸 ＋ 雇佣兵封地禁判（2026-10-07 ~ 10-18）

| 项 | 提交 | 内容 |
|---|---|---|
| **甲 界面六项**（用户六张截图） | `de47dc5` ＋ 后续批 | ① 议程"训示派系"删"（君主过问）" ② "缔结私盟"删"（亲自出手）" ③ "解除盟约"删"（撕毁）" ④ **家族会议**右列说明**下移**到左下角详情框，原详情里的"家族成员表态"**删除**（用户：现在没用了） ⑤ 新增**他族私盟独立页**（`ShowOtherPacts`／`pactall`／Route，套本家看板做法） ⑥ **派系页**三项右列说明下移；`pactst`（私盟现状）**只留盟约页**（用户："不应该出现在盟约页面里"——指的是派系页，本家看板讲的是盟约） |
| **乙 君主直决闸** | `8b910fe` | 用户实测："**我作为君主，怎么定决议还要走游说流程**" ⇒ 取证结果：`BeginProposalDownstream` **已**按 `isRuler` 分流、两条提案入口（`OnPropose`／`ProposeFromExternal`）**都已接**、`ShowLobby` 全库**唯一调用点**在封臣分支 ⇒ **上游路径是对的**；但历史上出过"**两条入口只改一条**、玩家照旧弹游说、日志编译都不报"的翻车，且"君主被要求游说"属**一眼可见的荒谬** ⇒ 在 `ShowLobby` **入口**加**幂等兜底闸**：`if (isRuler \|\| IsPlayerRuler(kingdom)) ⇒ ShowCostConfirmation; return;`（上游正确时该方法根本不被调用 ⇒ 无副作用）＋ 修 M2 选档屏那句把"游说"写死进日志的文案 |
| **丙 雇佣兵封地禁判** | `ef56b84` | 用户实测："**雇佣军家族莫名其妙有了一座城，被招募时城已被攻下、一点功劳都没有**" ⇒ 根因：游戏的 `Kingdom.Clans` **天然含雇佣兵家族**，而分封链**所有候选池只判 `Leader != null`**（`IsUnderMercenaryService` 全库仅 **3 处**，且都在玩家提案判据里）⇒ 雇佣兵**可申领／可竞标／AI 会给他们出价／可受恩典直授**，无功劳也能拿城。**五处统一堵口**：`WantsMoreLand`（统一入口，覆盖申领＋竞标）／`FiefCouncilUI.GrantCandidates`（受封名单）／`AuctionAI.RunSealedBidding`（AI 不出价）／`landlessIds`（"无地优先"，最易捡漏的一条）／`CanRewardFief`（恩典直授旁路，理由"雇佣兵不领封地"）。**用户裁决：不加每日巡检** —— "漏洞堵死就行，存档里的我读档解决" |

⇒ **方法论再记一条**（与 §十"名字相似 ≠ 同概念"并列）：**判据的"覆盖面"比"是否存在"更要紧**。
本项目早就有 `IsMercenaryClan`，但只在玩家提案判据里用了 3 次、**分封链一次都没用** ⇒ 漏洞不是"没写判据"，而是"**判据没铺到所有入口**"。
查这类问题的固定动作：先 `grep` **判据方法的定义**，再 `grep` **它的调用点**，**两边的差集就是漏洞面**。

---

### 君主流程 / 封地四条路 / 意见三态（2026-10-18）

**甲 · 君主流程去冗余**
| 提交 | 内容 |
|---|---|
| `8b910fe` | `ShowLobby` 入口加**幂等兜底闸**（君主绝不进游说）。取证结论：上游 `BeginProposalDownstream` 本已分流对、两条入口都已接 ⇒ 此闸是**第二道**（历史上出过"两条入口只改一条"的翻车） |
| `58f290d` | **君主不再进"提案确认"屏**（那是封臣屏："你提案…以下领主不同意"）。新增单一出口 `BeginRulerAdjudication`：**进攻档 ⇒ 各家之议**；**建设/防御档 ⇒ 直接落定**（不弹任何确认屏）。核实：`ShowCostConfirmation` 只剩 3 处调用，全在封臣游说链 |

**乙 · 雇佣兵不得领封地 —— 四条路全堵**（用户实机：奥曼法德堡落到「黄金野猪兵团」）
| 提交 | 堵点 |
|---|---|
| `ef56b84` | **分封链**：`WantsMoreLand`（统一入口）/ `GrantCandidates` / `AuctionAI.RunSealedBidding` / `landlessIds`（无地优先）/ `CanRewardFief`（恩典旁路） |
| `11f0f80` | **战功链**（日志实证的第四条路）：`RankByMerit`/`RankMeritClans` 源头排除 + `FirstLoyalCandidate` 跳过 + `ApplyGrantMode` 的 `grantTo` 兜底 + `FinalizeAuction` 的旧 `TopContributorClanId` 不作数（专治**读档后旧值复活**） |
| `e6d805d` | **退盟链**：`MercenaryFiefGuardPatch`（`ChangeKingdomAction.ApplyInternal` 的 prefix 收地）。⚠️ **本条含自我纠正**：第一版对所有 `LeaveKingdom` 一律收地，用户指出"**原版允许家族离开时带走财产（含定居地），不能一刀切**" ⇒ 收窄为**只认 `IsUnderMercenaryService`** ＋ **开关** `MercenaryFiefRecover`（默认开）＋ **取证日志** `[退盟取证]`（先记录再收紧，不盲猜时序） |

**丙 · 君主分封必问**（`823d6c4`）：`DecideGrantMode`（"定处置方式"的**唯一汇合点**）加总闸 —— 玩家是君主一律 `RequestFiefGrant` + `return`。根因：`TickAuctionV2` 判了 `IsPlayerRuler`，但 `Expedite`（催办）**没判**，注释还写着"能走到这里说明是 AI 君主"（**假设不是事实**）⇒ 玩家一点催办，城就被自动分掉。

**丁 · 意见模型改三态**（`f65e9e1` → `f467ceb`）
- 旧判据 `GetClanProposal(c) != level`（你的档不是我的首选 ⇒ 反对）⇒ 每家只有一个首选 ⇒ **任何档位都被其余全体反对**（用户："这不是弱智么""政治上撑死脚踩两只船"）；
- 新模型 `ClanStanceOn`：**支持**（`v ≥ max×0.85`，可为多档）/ **中立**（其余）/ **反对**（`v ≤ max×0.45`，只有 1~2 档）；
- 投票缩放：支持 ×1.15 / 中立 ×1.0（不降票）/ 反对 ×0.35，**提案者本人不缩放**（防门槛随性格漂移）；
- 同批：`CouncilPlanEngine.Seats` 加 `!(玩家是君主 && 该家族是玩家家族)` —— 专制分支早有、**寡头/共和/联邦三条漏了**。

**用户裁决**：界面**不加**支持/中立/反对标注（"顺着看就行了，不必写这么明确，写太多了看不清楚"）⇒ 三态只在计算层生效。

---


## [1.3.0] - 2026-10-04（对外正式发布 · 大型重置更新）

> ⚠️ **本节为 2026-10-19 补记**：`v1.3.0` 此前只在 README 与 tag 中出现，CHANGELOG 没有对应收敛节。
> **本版自身的批次原文**见 `archive/CHANGELOG-历史卷.md` 的【收录 C】段（2026-10-01 ~ 10-04 各节）。
> ⚠️ **原挂在本节下的 10-07 起各子节已上移** —— 它们晚于 `v1.3.0` 的发布日，实际属 **`v1.3.1`**（见上方各节）。

## [1.2.1] - 2026-09-24（对外正式发布 · 档位跷跷板）

> **本版是 `v1.2.0.0`（2026-09-21）之后的一版**，对外发布「档位跷跷板」三批（明细见 `archive/CHANGELOG-历史卷.md`【收录 C】段 三节）。
> ⚠️ **`SubModule.xml` 的 `<Version>` 刻意保持 `v1.2.0.0` 不动**（2026-09-25 订正，见下）。
> 本版**对外发布版本是 `v1.2.1`**，但该字段是**存档兼容开关**——用户实测「一改就坏档」。
> **为什么是 `v1.2.1.0` 而不是 `v1.3.0.0`**：对外版本号与内部变更案编号**解耦**（变更案已用到 `v1.6.0`），
> 且本版是**机制补正**而非新功能另立——沿用 `v1.3.0` 会与「变更案 v1.3.0 决策模块」**同名两义**。
> **存档兼容（对外口径）**：**各版本存档互不兼容**——如需使用请提前预留纯净存档
> （与包内 `README.txt` / 工坊 ItemDescription / 仓库根 `README.md` **四处一致**；此为 2026-09-21 既定口径，勿改）。
> **本版不新增任何存档字段**：全部改动都是"每日派生结算"与"判定"，读旧档不会因字段错位而炸
> ——但**对外仍统一表述为不兼容**。

> **⚠️ 订正记录（2026-09-25）**：本版初定版时曾把 `<Version>` 升为 `v1.2.1.0`，**已回退为 `v1.2.0.0`** ——
> 用户实测指出「这版标题定版是 1.2.1，但是实际操作，**DLL 的声明版本还要保持 1.2.0，因为会坏档**」。
> 因此本版**只有「对外发布版本」是 `v1.2.1`**；包内 `SubModule.xml` 的 `<Version>` **仍是 `v1.2.0.0`**。
> 两渠道已按此**重新打包并重传**（Steam 与 GitHub 的产物均已刷新，见 `release-notes\steam_20260925.md` / `github_20260925.md`）。
> **新规则（已写进 `SubModule.xml` 注释）**：**「对外发布版本」≠ `<Version>`** ——
> 前者随版本推进，后者**冻结在 `v1.2.0.0`**；升前者**不得**动后者（它是存档兼容开关，动了坏档）。

**本版玩家可见的变化**：

- **六个动员档位变成一根平衡木**（以**骚扰**为中轴，刻度 0）：
  **建设/防御**会**提升**繁荣、忠诚、治安、民兵与属村户数（建设：繁荣 +6 / 忠诚治安 +0.5 / 民兵 +2 / 属村户数 +3，每日每块封地）；
  **骚扰档各项归零**——既不增也不减，原生 +1~+6 的日增全额保留；
  **袭击/远征**才转为军事端（远征繁荣 **−15**，不再是旧版的 −20）；**大远征**繁荣 −60，但**民兵 +10**（总动员）。
- **大远征独立化**：它不再是"跷跷板更靠军事端的一格"，而要先过**硬性门槛**——
  **2 必须**（在战 ／ 忠诚 ≥35 且 繁荣水位 ≥1000）＋ **3 择一**（敌国 ≥2 ／ 敌军已入境 ／ 久战 ≥84 天）；
  门槛对**玩家与 AI 一视同仁**，且**国情倾向同样受它约束**。
- **展示层同步**：六档卡片「日耗」一栏改为**跷跷板双端读数**（如 `+6|0.80x`＝内政繁荣增量｜部队规模系数），
  详情带补上此前缺失的"战力端"，MCM「动员代价强度」说明改为按两端描述（旧说明"除建设外都收"已与实现相反）。
- **顺带订正**：忠诚/治安下限 **15 → 30**（原生在 ≤25 时给繁荣 −1、≤50 起贪腐，15 等于把城市永久钉在惩罚带）；
  协防"代价由被协防地区繁荣度承担"的**陈旧文案**（实现自 2026-09-10 起已不扣繁荣）。

**定版前实机实测（230 游戏日）**：档位分布 大远征 **46.6% → 10.2%**、远征 **0% → 16.2%**、
骚扰 12.1% → 25.9%、防御 4.6% → 13.0%、袭击 4.8% → 10.1% —— **跷跷板五格全部被用起来**；
门槛留痕 81 次（达标 14 / 未达标 67，原因含「无交战敌国」18、「单一敌国且敌军未入境、战事未满 84 天」12、「繁荣 <1000」6）；
**无叠加**（9 王国 × 230 日，每（王国,日）恰好 1 行）。
繁荣首→末：南帝国 **386→1636**、阿塞莱 662→1174、西帝国 391→781、瓦兰迪亚 408→781、
库赛特 1991→2330、诺德 1600→1978、斯特吉亚 449→663；唯一显著下滑者巴旦尼亚 1689→1125（209 天都在**袭击**档，符合设计）。

> ⚠️ **归档说明（本版与 `[1.2.0]` 做法不同，属已知偏差）**：`[1.2.0]` 定版时把 26 条批次原文按「定版即归档」
> 切入了 `archive\CHANGELOG-历史卷.md`；本版三批明细（合计约 70 行）**暂留本文件**，只重命名为
> `## [1.2.1·明细 A/B/C]`，**待下一版定版时一并切出**。理由：明细仍短，且需与历史卷「v1.2.1 批次原文」节
> 同名对应，一次切出更安全（避免中途切一半）。

---

## [1.2.0] - 2026-09-21（对外正式发布 · 涵盖索引表列出的全部 26 条批次）

> **本版是 `v1.1.0.0`（2026-09-16）之后的第三版**，把索引表"以下 26 条"中的全部未发版批次一次性收敛对外。
> `SubModule.xml` 的 `<Version>` 已由 `v1.1.0.0` 升为 **`v1.2.0.0`**，此后**冻结**——后续修 BUG 不再改动该字段，一律以本文新增节记录涵盖范围。
> **为什么是 `v1.2.0.0` 而不是 `v1.3.0`**：对外版本号与内部变更案编号**解耦**（内部已占用"决策模块 v1.3.0 / 分封角逐 v1.4.0 / 五特质 v1.5.0 / 新家族成立 v1.6.0"），对外若沿用 `v1.3.0` 会**一名两义**。详见 ㊴ 条目与 `SubModule.xml` 内注释。
> **存档兼容（对外口径：不兼容）**：对外一律表述为「各版本存档**互不兼容**，如需使用请提前预留一份纯净存档」。此口径以定版实际对外文案为准，**四处一致**：包内 `README.txt`（19:41:41 版）、工坊 `ItemDescription`、仓库根 `README.md`、本文件。⚠️ 内部曾记录「本版存档结构只有追加、既有字段未重排（如 `ClanMotionRecord` 新增 `[SaveableProperty(9)] OfferedSettlementId`）⇒ 旧档可继续读入，定制 NPC 的"已知晓"标记与激活状态由 **㉜ / ㉝ 的老档自愈**在读档首帧补上」，该结论**仅为开发参考、不得作为对外说法**，**勿据 `RoundtableSaveDefiner.cs` 的注释反推对外口径**（订正经过见 `release-notes\steam_20260921.md`「订正记录」）。
> **本版玩家可见的三件大事**：① **新家族成立**——御前会议可通过对有功英雄的"立族动议"，走**原生路径**建族（原生 Tier 2、正常参与政治），主家须**二择一**付代价：**地轨**（拆自家一块封地）/ **钱轨**（输纳 5 万第纳尔）；② **两级会议**——国家（御前）/ 家族分层召开，家族会议开完**自动退场**；③ **立族装配**——新家族自带 **3 名定制 NPC**（装备复刻**本文化顶级兵**、姓名与外貌随母家文化、性格随机不重样、家族旗自动生成，模板共 10 套）。
> **本版同时订正一批实机硬伤**：御前会议开屏崩溃、对话选项结束对话崩溃、野外开完御前会议掉进"战斗确认界面"、家族无名 / 空名英雄连锁崩溃、家族旗图标上下颠倒、家族详情页头像空白、王国页家族"成员"只算族长、百科英雄页"最后出现位置"空引用。
> **另含 `482a35a`「界面一致性收敛与文案精简」**（随本版一并发布、**不另编号**，已并入上列订正清单）：两块详情带的对齐口径合一（`M2Detail` 统一 `VerticalAlignment=Top` ＋ 左对齐——原 `Bottom` 在面板 820 下数值等价，但会让 1 行贴底、多行向上撑，**首行随行数漂移**）；两套 prefab 补**权威字号阶梯表**（`M2CouncilSelect` ⑬ 为唯一数据源，全 MOD 零处显式 `FontSize`）；`Localizer` 中英双语清除 **Markdown `**` 泄露 4 处**（Gauntlet 不解析，实机直接显示星号）、**`⚠` 6 处**（字库无 U+26A0，实机呈缺字方块，改「前线」纯文字标记）、**开发黑话 2 组**，界面可操作句式收敛为一套（点击选中 / 未选中态），长文案逐条压缩（中文侧 >150 字符由 201 条降至 2 条）。
> **产物（定版提交 `482a35a`）**：`CalradiaRoundtable.dll` **505856** B / SHA256 `0A58F927C1255663C3CB0E78470C48ACFCFEF1CBBC4017C61082D607E4C20084`（2026-09-21 19:03:03）——**源码构建产物 / `release\CalradiaRoundtable\` 发布包 / 游戏 `Modules\CalradiaRoundtable\` 三处 `dll` 逐位一致**；`.pdb` **126060** B / SHA256 `279503CAF407E7EDAB72BE18A0ED73BDC3CF528240BE67503D8B030FEFDB363F`（⚠️ 部署目录的 `.pdb` 仍是 17:55 版，与同目录 19:03 的 `dll` 不配套，见 `release-notes\steam_20260921.md` 待办）。发布包：`SubModule.xml` 6703 B、包内 `README.txt` 19123 B（19:41:41）；`release\CalradiaRoundtable_v1.2.0.0_20260921.zip` **1204724** B / 26 entries / 解压后 3303624 B / SHA256 `3265E40539B9F279A208E122D3E893EF30A54389B8D55744DA3082B57AB0AD2C`。
> ⚠️ **数字订正（2026-09-21）**：原稿（18:36 落笔）所记 `508416` B / `7D23445E…` / 包内 `README.txt` 16955 B / `zip` 1202735 B 均为 **17:55 的中间构建**，已被定版 `482a35a` 取代，**勿再引用**；`_audit_deploy.ps1` 的 `[2] CONTENT DIFFERS = none` 结论随之一并处撤销（`dll` 仍三方一致，但不含 `.pdb`）。
> **发布元数据**：`tools\WorkshopUpdate.xml`（创意工坊 Item `3800890935`）与 `release-notes\steam_20260921.md` 同版更新。
> **本版未闭环项**：㊴ 探针的实机留痕（开档跑若干游戏日后 grep `council_observe.log` 的 `[缺口探针]`）；㊲ / ㊳ 两条的实机复测若已跑通，回填时一并销项。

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

## 更早版本

> `v1.2.2` 及更早的批次原文与收敛说明，见 `archive/CHANGELOG-历史卷.md`（【收录 A/B/C】三段）。
> 本文件只保留：头部说明 → 已定版收敛说明 → 尚未收口的在制节。
