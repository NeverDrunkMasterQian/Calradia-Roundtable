# audit-mirror.ps1 -- 镜像（BuildSnapshot / ApplySnapshot）逐字段对称门禁
#
# WHY（2026-10-06 全量审核 P0-1/P0-2/P0-4 那一族的"疫苗"）：
#   本 MOD 用"选择性持久化"——`BuildSnapshot()` 把运行期状态抄进 DTO，`ApplySnapshot()` 读档时抄回来。
#   这一对方法全靠人手写：漏一行既不会编译报错，也不会被既有门禁抓住
#   （`[A]/[C]` 只看"类型与容器有没有注册"，不看"字段有没有真的往返"）。
#   2026-10-06 审出的 P0 正是它的产物：`ClanPactRecord.Kind` 没标注 ⇒ 三类私盟读档全回落军事；
#   `GraceRecord`/`AiActionRecord` 成员零标注 ⇒ 频控读档即复位。症状统一是"**读档后静默失效**"。
#   ⇒ 本门禁只问一件事：**这条线接上了没有**（不检查值算得对不对——那是测试的事）。
#
# 判定用"**字段名锚定**"，两处形式都算数：
#   · 直写      `snap.X = ...`
#   · 初始化器  `new RoundtableSaveState { X = ... }`（**第一版漏了这种**，导致 15 处误报，2026-10-06 修正）
#
#   [H-a] DTO 有写无读 ⇒ **存了不还**（读档后该状态静默丢失）——P0-4 形状
#   [H-b] DTO 有读无写 ⇒ **无源之水**（读回恒为默认值）
#   [H-c] 运行期字段在 Build 被读、Apply 却从不写 ⇒ **存了不还**（P0-4 的另一半）
#   [H-d] Apply 写了、Build 从不读 —— **仅供参考**（读档侧算出的派生值属正常，故不判失败）
#   [I]   DTO 里每个 `[SaveableProperty]` 字段都必须被写，或在 $exceptions 里**写明理由**
#
# ⚠️ 本脚本必须存为 **UTF-8 with BOM**（`EF BB BF`）：Windows PowerShell 5.1 对**无 BOM** 的 .ps1
#    按 ANSI/GBK 解码 ⇒ 中文注释的字节会把引号"吃掉" ⇒ 整份脚本解析失败（37 个语法错误）。
#    `audit-all.ps1` 有 pre-flight 检查，会把没 BOM 的脚本直接拦下。
#
# 用法： pwsh -File tools/audit/audit-mirror.ps1 -Repo <StrategicCouncil 路径>
param(
    [string]$Repo,
    [string]$Pair = 'ALL',      # ALL / roundtable / social（见下方登记表）
    [switch]$AsChild            # 子调用（由 ALL 委托）：只印 PAIR-RESULT，不印 RESULT（避免上层抓到"第一个子结果"）
)
$ErrorActionPreference = 'Continue'
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path }

# ── **镜像对登记表**（**新增镜像必须登记在这里**，否则不会被检查）────────────────────────────
# 现状：① 主快照（`RoundtableSaveState ⇄ KingdomState`）② 政治生态快照（`KingdomSocialSnapshot`，social_v1 同容器同 key）。
# ⚠️ **尚未纳入**（已登记为待办，见 CHANGELOG（一〇九）§八）：`ClanMotionRegistry.ApplySnapshot`／
#    `ClanFoundationRegistry.ApplySnapshot`（Build 侧在 `RoundtableBehavior`，Apply 侧在各自 registry，**跨文件**）、
#    `ApplySpiritSnapshot`（`Dictionary<string,float>`）。纳入方式：照抄本表加一行（跨文件的要另加一对路径参数）。
$pairs = @{
    'roundtable' = @{
        Label = 'RoundtableSaveState ⇄ KingdomState'
        File  = 'src\Core\RoundtableBehavior.cs'
        Build = 'BuildSnapshot'; Apply = 'ApplySnapshot'
        Model = 'src\Models\RoundtableSaveState.cs'
    }
    'social'     = @{
        Label = 'KingdomSocialSnapshot ⇄ KingdomState（social_v1）'
        File  = 'src\Core\RoundtableBehavior.cs'
        Build = 'BuildSocialSnapshot'; Apply = 'ApplySocialSnapshot'
        Model = 'src\Models\KingdomSocialSnapshot.cs'
    }
}

if ($Pair -eq 'ALL') {
    $bad = @()
    foreach ($k in ($pairs.Keys | Sort-Object)) {
        $sub = & $PSCommandPath -Repo $Repo -Pair $k -AsChild 2>&1
        $sub | ForEach-Object { Write-Output $_.ToString() }
        if (($sub | Out-String) -match 'PAIR-RESULT:\s*FAIL') { $bad += $k }
    }
    if ($bad.Count -gt 0) {
        Write-Output ('RESULT: FAIL  (mirror pairs failed: ' + ($bad -join ', ') + ')')
        exit 1
    }
    Write-Output ('RESULT: PASS  (all registered mirror pairs: ' + (($pairs.Keys | Sort-Object) -join ', ') + ')')
    exit 0
}
if (-not $pairs.ContainsKey($Pair)) { Write-Output ('ERROR: unknown pair: ' + $Pair); exit 2 }
$P = $pairs[$Pair]

$behaviorPath = Join-Path $Repo $P.File
$dtoPath      = Join-Path $Repo $P.Model
# ⚠️ **别用 `$p` 当循环变量**：PowerShell 变量**大小写不敏感** ⇒ `$p` 与上面的 `$P`（镜像对配置）是**同一个变量**，
#    循环一跑就把配置覆盖成"路径字符串"，症状是 `$P.Build` 取到空、报"找不到 ()/() 签名"（2026-10-06 实测踩到）。
foreach ($probe in @($behaviorPath, $dtoPath)) {
    if (-not (Test-Path $probe)) { Write-Output ('ERROR: not found: ' + $probe); exit 2 }
}

# ── 显式例外（每条都必须写明理由；加一条 ＝ 承认"这里故意不对称"）──────────────
# 例：$exceptions = @{ 'SomeField' = '理由：只作存档留痕，读档时不还原（XX 需要）' }
#      'ResolutionRestored' = '理由：读档完成标记，只在 Apply 里置真、Build 不读（设计如此）'
$exceptions = @{
    # `KingdomState.KingdomId` **不由镜像写回**，且这不是漏：ApplySnapshot 走 `GetOrCreateState(kingdom)`，
    # 该工厂在 `RoundtableEngine.cs:145` 就是 `new KingdomState { KingdomId = kingdom.StringId }`
    # ⇒ 状态对象**出生即带 Id**，镜像再写一遍属冗余。真去加那一行只会掩盖"谁的职责"（构造 vs 镜像）。
    'KingdomId' = '由 GetOrCreateState 构造时设置（RoundtableEngine.cs:145），镜像无需写回'
}

$text = [System.IO.File]::ReadAllText($behaviorPath, [System.Text.Encoding]::UTF8)
$dtoText = [System.IO.File]::ReadAllText($dtoPath, [System.Text.Encoding]::UTF8)

$buildDef = [regex]::Match($text, '(?m)^\s*(?:private|public|internal)\s+static\s+[\w<>\[\],\.\?]+\s+' + [regex]::Escape($P.Build) + '\s*\(')
$applyDef = [regex]::Match($text, '(?m)^\s*(?:private|public|internal)\s+static\s+[\w<>\[\],\.\?]+\s+' + [regex]::Escape($P.Apply) + '\s*\(')
function Fail-Anchor([string]$msg) {
    Write-Output ('ERROR: ' + $msg)
    # 子调用时**也必须印 PAIR-RESULT**：否则上层聚合只认 PAIR-RESULT ⇒ 会把"子脚本报错"当通过（假绿）。
    if ($AsChild) { Write-Output ('PAIR-RESULT: FAIL  [' + $P.Label + ']') } else { Write-Output ('RESULT: FAIL  (' + $msg + ')') }
    exit 1
}
if (-not $buildDef.Success -or -not $applyDef.Success) {
    Fail-Anchor ('找不到 ' + $P.Build + '()/' + $P.Apply + '() 签名 —— 本门禁的定位失效，请先修脚本')
}
if ($buildDef.Index -gt $applyDef.Index) {
    Fail-Anchor ('两个方法先后顺序变了（Build 应在 Apply 之前）—— 请先修脚本')
}

$buildBlock = $text.Substring($buildDef.Index, $applyDef.Index - $buildDef.Index)
# 注意：$applyDef.Index 指向**行首缩进**（模式以 ^\s* 开头）⇒ 必须从"签名匹配的末尾"往后找下一个成员。
$rest = $text.Substring($applyDef.Index + $applyDef.Length)
$nextMember = [regex]::Match($rest, '(?m)^\s{2,}(private|public|internal|protected)\s')
if ($nextMember.Success) { $applyBlock = $rest.Substring(0, $nextMember.Index) } else { $applyBlock = $rest }

function Has-Pattern([string]$body, [string]$name, [string]$shape) {
    # shape: 'assign' = "名字 = 某值"（排除 == / != / <= / >=）；'snapread' = "snap.名字"；'stateread' = "state.名字"
    # ⚠️ 前置断言只能是 (?<![\w]) —— 不能写 (?<![\w.])：`snap.X = ...` 里名字前面**就是**一个点，
    #    带上点会把自己要抓的形式整类排除（2026-10-06 实测：46 处"不对称"里大半是这条造成的误报）。
    if ($shape -eq 'assign')   { return [regex]::IsMatch($body, '(?<![\w])' + [regex]::Escape($name) + '\s*=\s*[^=]') }
    if ($shape -eq 'snapread') { return [regex]::IsMatch($body, 'snap\.' + [regex]::Escape($name) + '(?![\w])') }
    return [regex]::IsMatch($body, 'state\.' + [regex]::Escape($name) + '(?![\w])')
}

# DTO 字段：**记名字也记类型**（类型级分析要用）
$dtoNames = @{}
foreach ($m in [regex]::Matches($dtoText, '\[SaveableProperty\(\s*\d+\s*\)\]\s*public\s+([\w<>\[\],\.\?]+)\s+([A-Za-z_]\w*)\s*\{\s*get;\s*set;\s*\}')) {
    $dtoNames[$m.Groups[2].Value] = ($m.Groups[1].Value -replace '\s', '')
}

Write-Output ('== audit-mirror ==  Build/Apply 逐字段对称  |  DTO 存档字段 {0} 个  |  例外登记 {1} 条' -f $dtoNames.Count, $exceptions.Count)
Write-Output ''

# ── [J] 类型级分析：哪些 DTO 字段可以交给"同名 ＋ 同型"的自动往返（批 2 的适用面）────────
# WHY：批 2 要把 A 类（同名同型）交给反射助手；一旦改成那样，**文本级**判据会把那些字段全报成
#      "没人写"（假红）⇒ 先把"按类型能覆盖哪些"算出来：① 现在就验"蓝图里的 A 类 14 个"是否真的同型；
#      ② 助手落地后（两方法里出现 `SnapshotMirror.` 调用＝$autoActive），这些字段直接豁免文本检查。
$stateTypes = @{}
$statePath = Join-Path $Repo 'src\Models\KingdomState.cs'
if (Test-Path $statePath) {
    $stateText = [System.IO.File]::ReadAllText($statePath, [System.Text.Encoding]::UTF8)
    # 只认**可写**属性（`{ get; set; }`）；`=>` 形式的派生只读属性**不算**（写了也没地方存）
    foreach ($m in [regex]::Matches($stateText, 'public\s+([\w<>\[\],\.\?]+)\s+([A-Za-z_]\w*)\s*\{\s*get;\s*set;\s*\}')) {
        $stateTypes[$m.Groups[2].Value] = ($m.Groups[1].Value -replace '\s', '')
    }
}
$regTypes = @{}
$definerPath = Join-Path $Repo 'src\Core\Save\RoundtableSaveDefiner.cs'
if (Test-Path $definerPath) {
    $definerText = [System.IO.File]::ReadAllText($definerPath, [System.Text.Encoding]::UTF8)
    foreach ($m in [regex]::Matches($definerText, 'AddClassDefinition\(typeof\(([\w\.]+)\)')) {
        $regTypes[($m.Groups[1].Value -split '\.')[-1]] = $true     # 取末段（`Models.WarObjective` → `WarObjective`）
    }
}
function Test-AutoType([string]$t) {
    if ($t -match '^(int|bool|float|double|long|string)$') { return $true }
    $m = [regex]::Match($t, '^List<([^>]+)>$')
    if (-not $m.Success) { return $false }
    $inner = $m.Groups[1].Value
    if ($inner -match '^(int|bool|float|double|long|string)$') { return $true }
    return $regTypes.ContainsKey($inner)      # 我们自己的模型类（其容器必须已注册 —— 由 audit-save 管）
}
$autoSet = @{}
$typeMismatch = New-Object System.Collections.Generic.List[string]
foreach ($name in $dtoNames.Keys) {
    if (-not $stateTypes.ContainsKey($name)) { continue }
    $dt = $dtoNames[$name]; $st = $stateTypes[$name]
    if ($dt -ne $st) { $typeMismatch.Add($name + ' [DTO ' + $dt + ' ⇄ state ' + $st + ']') | Out-Null; continue }
    if (Test-AutoType $dt) { $autoSet[$name] = $true }
}
# 助手是否已在场：两个镜像方法里出现 `SnapshotMirror.` 调用 ⇒ 是
$autoActive = (([regex]::IsMatch($buildBlock, 'SnapshotMirror\.')) -or ([regex]::IsMatch($applyBlock, 'SnapshotMirror\.')))

# ── 与助手**对齐同一份例外名单**（`SnapshotMirror.NoMirror`）────────────────────────────
# WHY：类型级判据（同名同型）会把 `AbdicationDay`/`AbdicationSucceeded` 也算成"可自动"，
#      但助手**刻意不碰**它们（零值二义：老档读回 0 会冲掉 -9999 哨兵）⇒ 若门禁照旧认为"自动接管了"，
#      就会把它们的手写行（那段 `if (snap.AbdicationDay != 0)`）失守也报不出来 —— **门禁必须读助手的名单**，
#      而不是各维护一份（这也是"例外两处都登记"的落地：代码一处、门禁一处，且门禁自动对齐）。
$noMirror = @{}
$mirrorPath = Join-Path $Repo 'src\Core\Save\SnapshotMirror.cs'
if (Test-Path $mirrorPath) {
    $mirrorText = [System.IO.File]::ReadAllText($mirrorPath, [System.Text.Encoding]::UTF8)
    $blk = [regex]::Match($mirrorText, 'NoMirror\s*=\s*new\s+HashSet<string>\s*\([^)]*\)\s*\{(?<body>.*?)\}\s*;', 'Singleline')
    if ($blk.Success) {
        foreach ($m in [regex]::Matches($blk.Groups['body'].Value, '"([A-Za-z_]\w*)"')) { $noMirror[$m.Groups[1].Value] = $true }
    }
}
foreach ($n in @($noMirror.Keys)) { if ($autoSet.ContainsKey($n)) { $autoSet.Remove($n) } }

# ── 豁免接线：助手在场时，把"自动覆盖"的字段并入例外表 ──────────────────────────────
# 四个文本级检查（[H-a]/[H-b]/[H-c]/[I]）都以 `$exceptions.ContainsKey(...)` 为准 ⇒ 并入即豁免，
# 不需要改四处循环。⚠️ 只在 `$autoActive` 为真时并入：助手还没接线就豁免＝白送一道口子。
$autoExempt = 0
if ($autoActive) {
    foreach ($n in @($autoSet.Keys)) {
        if (-not $exceptions.ContainsKey($n)) { $exceptions[$n] = '自动覆盖（同名同型，由 SnapshotMirror 搬运；[J] 段）'; $autoExempt++ }
    }
}

Write-Output ('--- [J] 类型级：同名同型、可自动往返的字段 {0} 个｜自动助手是否已在场：{1} ---' -f $autoSet.Count, $autoActive)
Write-Output ('  ' + (($autoSet.Keys | Sort-Object) -join ', '))
# 只列**本对 DTO 里真实存在**的 NoMirror 名字：`NoMirror` 是全局名单，换对以后可能一个都不沾
# （否则会印出"与本节无关的字段"，让人以为它们在这一对里也被排除了 —— 2026-10-06 修）。
$noMirrorHere = @($noMirror.Keys | Where-Object { $dtoNames.ContainsKey($_) } | Sort-Object)
if ($noMirrorHere.Count -gt 0) { Write-Output ('  助手 NoMirror 排除（不参与自动，必须手写）：' + ($noMirrorHere -join ', ')) }
if ($autoActive) { Write-Output ('  **豁免生效**：{0} 个字段并入例外表 ⇒ 它们不再要求"文本级镜像"（由助手搬）—— 故 SUMMARY 的 exceptions 含它们' -f $autoExempt) }
if ($typeMismatch.Count -gt 0) { Write-Output ('  同名但类型不同（**不能**自动，必须手工）：' + (($typeMismatch | Sort-Object) -join '；')) }
Write-Output ''

$fail = 0
$infoOnly = New-Object System.Collections.Generic.List[string]

Write-Output '--- [H-a] DTO 有写无读（读档侧完全不提 ⇒ 存了不还）---'
$n = 0
foreach ($name in ($dtoNames.Keys | Sort-Object)) {
    if ($exceptions.ContainsKey($name)) { continue }
    # 判据用"**Apply 里通篇不提**"而不是"没有 snap.X"：
    #   嵌套类（如贷款记录）的属性是靠**父对象**读回来的（`loan.ClanId`），不是 `snap.ClanId`
    #   ⇒ 若用后者判定，会把这 7 个嵌套属性全报成漏（2026-10-06 实测的误报来源）。
    if ((Has-Pattern $buildBlock $name 'assign') -and -not [regex]::IsMatch($applyBlock, '(?<![\w])' + [regex]::Escape($name) + '(?![\w])')) {
        Write-Output ('  STORED-BUT-NOT-RESTORED: ' + $name)
        $fail++; $n++
    }
}
if ($n -eq 0) { Write-Output '  (none)' }

Write-Output ''
Write-Output '--- [H-b] DTO 有读无写（无源之水：读回恒为默认值）---'
$n = 0
foreach ($name in ($dtoNames.Keys | Sort-Object)) {
    if ($exceptions.ContainsKey($name)) { continue }
    if ((Has-Pattern $applyBlock $name 'snapread') -and -not (Has-Pattern $buildBlock $name 'assign')) {
        Write-Output ('  READ-BUT-NEVER-WRITTEN: ' + $name)
        $fail++; $n++
    }
}
if ($n -eq 0) { Write-Output '  (none)' }

Write-Output ''
Write-Output '--- [H-c] 运行期字段：Build 读了、Apply 从不写（存了不还的另一半）---'
$n = 0
foreach ($name in ($dtoNames.Keys | Sort-Object)) {
    if ($exceptions.ContainsKey($name)) { continue }
    if (-not (Has-Pattern $buildBlock $name 'assign')) { continue }     # 只在「确被保存」的前提下查还原
    $stateReadInBuild = Has-Pattern $buildBlock $name 'stateread'
    if ($stateReadInBuild -and -not (Has-Pattern $applyBlock $name 'assign')) {
        Write-Output ('  SAVED-BUT-NOT-APPLIED: ' + $name)
        $fail++; $n++
    }
    if ((Has-Pattern $applyBlock $name 'assign') -and -not $stateReadInBuild) {
        $infoOnly.Add($name) | Out-Null
    }
}
if ($n -eq 0) { Write-Output '  (none)' }

Write-Output ''
Write-Output '--- [I] DTO 每个 [SaveableProperty] 都必须被写入（或有登记理由）---'
$n = 0
foreach ($name in ($dtoNames.Keys | Sort-Object)) {
    if (((Has-Pattern $buildBlock $name 'assign') -or $exceptions.ContainsKey($name))) { continue }
    Write-Output ('  NEVER-BUILT: ' + $name + '  —— 是存档字段但 BuildSnapshot 从不写它（白存/写漏）')
    $fail++; $n++
}
if ($n -eq 0) { Write-Output '  (none)' }

Write-Output ''
Write-Output ('--- 仅供参考：Apply 里被写、Build 里从不读的运行期字段 {0} 个（读档侧派生值属正常，不判失败）---' -f $infoOnly.Count)
if ($infoOnly.Count -gt 0) { Write-Output ('  ' + (($infoOnly | Sort-Object) -join ', ')) }

Write-Output ''
Write-Output ('SUMMARY: pair={0} dtoProps={1} exceptions={2} failed={3} infoOnly={4}' -f $Pair, $dtoNames.Count, $exceptions.Count, $fail, $infoOnly.Count)
if ($AsChild) {
    # 子调用（ALL 委托）：只印 PAIR-RESULT，避免上层抓到"第一个子结果"造成假绿/假红
    Write-Output ('PAIR-RESULT: ' + $(if ($fail -gt 0) { 'FAIL' } else { 'PASS' }) + '  [' + $P.Label + ']')
    if ($fail -gt 0) { exit 1 } else { exit 0 }
}
if ($fail -gt 0) {
    Write-Output ('RESULT: FAIL  ([' + $P.Label + '] mirror asymmetries=' + $fail + ')')
    exit 1
}
Write-Output ('RESULT: PASS  ([' + $P.Label + '] 镜像两侧逐字段对称：存档字段全部有来源、也全部被还原)')
exit 0
