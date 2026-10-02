# tools/audit — 七道门禁（canonical, committed）

> **2026-10-02 入库**：这七道门禁原先只活在 `StrategicCouncil/_audit_*.ps1`（被 `.gitignore` 排除）⇒
> 别人 clone 出来既看不到、也跑不了。现在**正本在这里**，CI 跑的就是这一份；本机那五个是**转发壳**。

## 一、跑法

```powershell
# 只跑静态门禁（不需要游戏，CI 同款）
pwsh -File tools/audit/audit-all.ps1

# 加编译；再给上部署目录则可跑 deploy 门禁
pwsh -File tools/audit/audit-all.ps1 -Build -GameDir '<...>\Mount & Blade II Bannerlord\Modules\CalradiaRoundtable'
```

单个门禁（都不需要参数，仓库根自动定位）：

```powershell
pwsh -File tools/audit/audit-code.ps1
pwsh -File tools/audit/audit-deploy.ps1 -Dest '<...>\Modules\CalradiaRoundtable'
```

## 二、七道门禁各管什么

| 门禁 | 判据 | 需要游戏？ | CI |
|---|---|---|---|
| `audit-keys.ps1` | XML 语言键 ↔ `Localizer` 两份字典（**Zh＝En 对等**）；死键／未用键 | 否 | ✅ |
| `audit-code.ps1` | 死私有成员 / 死存档字段 / 孤儿静态 / 残留标记 / 空 catch / 死本地化键 | 否 | ✅ |
| `audit-save.ps1` | 每个 `[SaveableProperty]` 类型与**容器**都已注册（2026-09-28 真实事故的判据）；**（2026-10-02 加 [E]）** 每个类型内序号**不得重号**（并打印各类型已用号段） | 否 | ✅ |
| `audit-docs.ps1` | `*.md` 引用可解析、**已废弃文档名**、`docs/` 顶层分区形状（锚点只报告不阻断） | 否 | ✅ |
| `audit-tables.ps1` | **数值表不变量**：档位表覆盖完整性 / 中轴全零 / 跷跷板方向（例外须显式登记）/ `Tick` 阶梯 −2…+3 / 量级合理性；**（2026-10-02 加 [F]~[I]）** 立族 NPC 加点表每档 Σ＝预算 / 战斗表与内政表互斥且并集＝18 技能 / 每个 `Instance?.X ?? N` 的 N ＝ 设置类声明默认值 / **性格池三正两负** / **节奏常量只许一处定义** | 否 | ✅ |
| `audit-release.ps1` | 发布包含件白名单 / 无不许出现的 DLL / 包内 DLL 与仓库构建一致 / 无旧名与旧游戏版本 | 否（需 `release\`） | ⏭ 无包则 SKIP |
| `audit-deploy.ps1` | 部署目录与仓库逐文件一致（缺件 / 内容差异 / 多余件） | **是** | ⏭ 无 `-Dest` 则 SKIP |

判据细节写在各自脚本头部（每个都带"为什么立它"的来由与事故证据）。

## 三、CI（`.github/workflows/audit.yml`）

- 只跑**不需要游戏程序集**的四道 ＋ 两条 SKIP 分支 ⇒ 推 PR 就能拿到结论（"改坏引用/漏注册存档类型"这类问题当场红）。
- **为什么不编译**：骑砍 MOD 的 `csproj` 引用游戏自带的程序集（`<Private>false</Private>`），CI 上没有游戏安装 ⇒ 编译只能在本地跑（`-Build`）。
- 想让它更严格：把游戏目录做成自建 runner 的固定路径，然后给 workflow 开第二个 job 跑 `audit-all.ps1 -Build -GameDir <path>`。

## 四、两个坑（都真的踩过，勿再踩）

1. **脚本本体必须是 ASCII，或者带 UTF-8 BOM**。PowerShell 5.1 读**无 BOM** 的 UTF-8 脚本会按 ANSI 解码 ⇒
   中文字面量静默变乱码。2026-10-02 实测后果：`audit-code.ps1` 的**中文残留标记**（临时／暂时／先这样／待办）
   从未匹配过（读数恒为 2 而不是 12）——即**门禁自己静默漏检**。现在六份脚本一律带 BOM。
2. **迁移/改写脚本时别用 `.Replace(a,b,count)`**：.NET `String.Replace` 没有 3 参重载，报错且**静默不生效**；
   也别用 `-like '# ---- [A]*'` 去匹配标题（`[A]` 会被当成通配字符集）。改脚本后**务必跑一遍**再提交。

## 五、加一道新门禁

1. 放 `tools/audit/audit-<名字>.ps1`，头注释写清 **为什么立它（引事故/报告编号）＋ 判据 ＋ 用法**；
2. 输出守约定：分节 `--- [A] ... ---`、末行汇总 `SUMMARY: ...`、结论 `RESULT: PASS|FAIL`（需要跳过则 `SKIP: ...`）；
3. 默认 `$Repo` 用 `Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')` 自动定位，**不要写绝对路径**；
4. 加进 `audit-all.ps1` 的清单与 `.github/workflows/audit.yml`，并在上表补一行。
## 五、本机回归测试（`tests\CalradiaRoundtable.Tests`，2026-10-02 立）

```powershell
# 全部静态门禁 + 回归测试（需要游戏程序集；本机跑）
pwsh -File tools/audit/audit-all.ps1 -Tests
# 只跑测试
dotnet test -c Release tests\CalradiaRoundtable.Tests\CalradiaRoundtable.Tests.csproj
```

- **为什么 CI 不跑**：测试进程要**真的加载** MOD 程序集，而它的签名/静态字段含 `TaleWorlds.*`；
  GitHub runner 上没有骑砍2 安装 ⇒ 本工程只在**本机/自建 runner** 跑。CI 的契约仍是上面七道**静态**门禁。
- **分工**：静态门禁读**源码文本**（改写法就可能失效）；测试读**编译产物**（抓 `switch` 漏档、
  枚举与表脱节、实现与自己的注释不一致）。**同一份口径两层守**，任一层红了都值得看一眼。
- ⚠️ **顺序坑（2026-10-02 实测）**：`-Tests` 会经测试工程的 `ProjectReference` **重新编译 MOD** ⇒ 产物哈希会变（同源、同尺寸、不同哈希）。
  故 **`-Tests` 要放在 deploy 门禁之前**（或跑完测试后重新部署一次）；判"部署一致"永远以 deploy 门禁的逐文件比对为准。
- **`-c Release` 是必须的**：MOD 工程的 `OutputPath` 不含配置名 ⇒ 用 Debug 跑测试会**覆盖**
  `bin\Win64_Shipping_Client\` 里那份已部署的 Release DLL。
- ⚠️ **游戏外不可构造的类型**（2026-10-02 实测）：`ClanFoundationEngine` 的静态初始化器读
  `DefaultTraits` / `DefaultSkills`，这些**只有游戏进程初始化后才非 null** ⇒ 在测试进程里 `.cctor`
  直接抛 NRE，整个类型不可用（相关用例标 `Skip` 并写明原因；那批口径由静态门禁 `[F]~[J]` 守）。
  不碰静态字段的静态方法（如 `AttitudeKeyOf`）不受影响 —— `beforefieldinit` 语义。
## 六、老档验收检查器（`check-save-smoke.ps1`，2026-10-02 立）

```powershell
# 先启动游戏读一次老档（读档是"人"的动作），再跑：
pwsh -File tools/audit/check-save-smoke.ps1 `
  -Log "<ModulesCalradiaRoundtable\bin\Win64_Shipping_Client\council_debug.log>" -MinMotions 18 -MinFoundations 14
```

- 判据＝`docs/reviews/重构前基线-2026-10-02.md` **§七.3** 的 S1~S3 / F1~F2：本次会话无致命行 / 出现 `[OnGameStart]` / **政治生态恢复行必须同时含"私盟"与"派系"** / 三行恢复 / 立族动议与记录的条数 ≥ 基线。
- 它**只读日志**，不触发读档；验收样本与快照做法见基线文档 §七.1（**快照在 `_save_samples\`，已在 `.gitignore`**）。
- ⚠️ 首版踩的坑（留痕）：条数用 `(\d+)` 取到了**行首时间戳**（`2026-…`）⇒ "看着会过、其实没在查"。现改为**从短语内**捕获（`已恢复 (\d+) 条立族动议`），并用"注入低条数 ＋ 假失败行"反证过它会红。
- 用途：玩法重构期每批跑一次（轻量冒烟 S1~S3；每个碰存档的批次跑全量 F1~F2 ＋ 写回再读）。
