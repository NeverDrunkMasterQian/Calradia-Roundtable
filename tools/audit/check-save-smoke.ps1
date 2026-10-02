# check-save-smoke.ps1 -- 老档验收判据的自动检查器（2026-10-02 立）
#
# WHY: 玩法重构期的验收是"读一份冻结的老档，把读数与基线对照"（判据见
#      docs/reviews/重构前基线-2026-10-02.md §七）。每批都用眼睛比对，判据会悄悄腐化 ——
#      本脚本把 §七.3 的 S1~S3 / F1~F2 变成一条命令。
#
# ⚠️ 它**只读日志**：读档这件事必须有人在游戏里做（日志是证据，不是触发器）。
#    用法：
#      pwsh -File tools/audit/check-save-smoke.ps1 -Log "<council_debug.log>" [-MinMotions 18] [-MinFoundations 14]
#    不传 -Log 时用作者机上的默认路径（改了 -Log 就能在别处用）。
#
# 判据（照 §七.3）：
#   [S1] 本次会话**无**致命行：cannot create save data / TypeInitializationException / 保存失败 / [存档]…异常
#   [S2] 出现 `[OnGameStart] 已触发，王国数=N`
#   [S3] 出现 `[存档] 已恢复 N 个王国的政治生态（政体/私盟/派系）`（**私盟与派系都必须在这条恢复路径里**）
#   [F1] 三行恢复全在：关键状态 / 国家精神 / 政治生态
#   [F2] `立族动议` 与 `立族记录` 的条数 >= 基线（默认 18 / 14）
#
# 本文件含中文匹配字面量 ⇒ 必须是 UTF-8 **带 BOM**（PowerShell 5.1 读无 BOM 的 UTF-8 会按 ANSI 解码）。
param(
    [string]$Log = 'D:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\CalradiaRoundtable\bin\Win64_Shipping_Client\council_debug.log',
    [int]$MinMotions = 18,
    [int]$MinFoundations = 14,
    [int]$TailLines = 0
)

$ErrorActionPreference = 'Stop'

function Say([string]$s) { Write-Output $s }
$script:fail = 0
function Fail([string]$msg) { Write-Output ('  FAIL  ' + $msg); $script:fail++ }
function Ok([string]$msg) { Write-Output ('  OK    ' + $msg) }

if (-not (Test-Path $Log)) {
    Write-Output ('  ERROR: log not found: ' + $Log)
    Write-Output 'RESULT: FAIL (no log -- 先启动游戏读一次档，再跑本脚本)'
    exit 2
}

# 读日志（独占锁也要能读）
$fs = New-Object IO.FileStream($Log, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
$sr = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8)
$text = $sr.ReadToEnd()
$sr.Close(); $fs.Close()
$lines = @($text -split "`r?`n" | Where-Object { $_.Trim() -ne '' })

# 取**本次**会话：最后一条「已加载」往前退 3 行开始（该行之前紧邻的就是换局/读档清理行）
$start = 0
for ($i = $lines.Count - 1; $i -ge 0; $i--) {
    if ($lines[$i] -match '卡拉迪亚圆桌会议：已加载') { $start = [Math]::Max(0, $i - 3); break }
}
$session = @($lines[$start..($lines.Count - 1)])
if ($TailLines -gt 0 -and $session.Count -gt $TailLines) { $session = @($session[($session.Count - $TailLines)..($session.Count - 1)]) }

Say ('  log      : ' + $Log)
Say ('  lines    : ' + $lines.Count + ' total, ' + $session.Count + ' in the last load session')
Say ''

# ---- [S1] 致命行 --------------------------------------------------------------
Say '--- [S1] no fatal lines in this session ---'
$fatal = @($session | Where-Object {
    $_ -match 'cannot create save data|TypeInitializationException|保存失败|保存数据失败' -or
    ($_ -match '\[存档\]' -and $_ -match '异常|失败|Exception')
})
if ($fatal.Count -gt 0) { foreach ($l in $fatal) { Fail $l.Trim() } } else { Ok 'none' }

# ---- [S2] OnGameStart --------------------------------------------------------
Say '--- [S2] OnGameStart ---'
$og = @($session | Where-Object { $_ -match '\[OnGameStart\] 已触发' } | Select-Object -Last 1)
if ($og.Count -eq 0) { Fail 'missing `[OnGameStart] 已触发` (读档没走 OnGameStart？)' } else { Ok $og[0].Trim() }

# ---- [S3] 政治生态恢复（私盟 + 派系）-----------------------------------------
Say '--- [S3] political ecology restored (must include pacts + factions) ---'
$eco = @($session | Where-Object { $_ -match '\[存档\] 已恢复 .*个王国的政治生态' } | Select-Object -Last 1)
if ($eco.Count -eq 0) {
    Fail 'missing `[存档] 已恢复 N 个王国的政治生态（政体/私盟/派系）`'
} elseif ($eco[0] -notmatch '私盟' -or $eco[0] -notmatch '派系') {
    Fail ('政治生态恢复行未同时提到 私盟/派系: ' + $eco[0].Trim())
} else {
    Ok $eco[0].Trim()
}

# ---- [F1] 三行恢复 ------------------------------------------------------------
Say '--- [F1] the three restore lines ---'
foreach ($k in @('关键状态', '国家精神', '政治生态')) {
    $hit = @($session | Where-Object { $_ -match ('\[存档\] 已恢复 .*个王国的' + $k) })
    if ($hit.Count -eq 0) { Fail ('missing `' + $k + '` restore line') } else { Ok $hit[-1].Trim() }
}

# ---- [F2] 条数 >= 基线 --------------------------------------------------------
Say '--- [F2] motions / foundations >= baseline ---'
# NOTE: the number MUST be captured from the phrase, not from the line -- the line starts with a
# timestamp `[2026-10-02 15:20:58]`, so `(\d+)` would return "2026" and the check would pass for the
# wrong reason (found 2026-10-02 by actually running it against the real log; kept as a warning).
function NumOf([string]$pattern, [int]$min, [string]$label) {
    $hit = @($session | Where-Object { $_ -match $pattern } | Select-Object -Last 1)
    if ($hit.Count -eq 0) { Fail ('missing ' + $label + ' restore line'); return }
    $m = [regex]::Match($hit[0], $pattern)
    if (-not $m.Success -or -not $m.Groups[1].Success) { Fail ($label + ': cannot read the count from: ' + $hit[0].Trim()); return }
    $n = [int]$m.Groups[1].Value
    if ($n -lt $min) { Fail ($label + ' = ' + $n + ' < baseline ' + $min) } else { Ok ($label + ' = ' + $n + ' (baseline ' + $min + ')') }
}
NumOf '已恢复 (\d+) 条立族动议' $MinMotions '立族动议'
NumOf '已恢复 (\d+) 条立族记录' $MinFoundations '立族记录'

Say ''
$total = $session.Count
Write-Output ('SUMMARY: log=' + (Split-Path $Log -Leaf) + '  sessionLines=' + $total + '  violations=' + $script:fail + '  baseline=' + $MinMotions + '/' + $MinFoundations)
if ($script:fail -eq 0) {
    Write-Output 'RESULT: PASS  (老档按 §七.3 读档判据通过 ---- 仍请把日志片段贴进批次记录)'
    exit 0
} else {
    Write-Output 'RESULT: FAIL (see sections above)'
    exit 1
}
