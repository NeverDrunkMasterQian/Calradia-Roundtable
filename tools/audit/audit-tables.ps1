# audit-tables.ps1 -- 7th gate (2026-10-02): the numeric tables must stay self-consistent.
#
# WHY: `StanceBalance` (the "see-saw": 6 mobilisation levels x 6 daily effects) is the single source of
# truth for every number the player feels, and it is edited by hand. Its known failure modes are
# silent: a level left out of one `switch`, a sign flipped, an extra zero typed (6f -> 60f), the
# neutral axis drifting off zero, or the ticks losing their -2..+3 ladder. None of those break the
# build, and none of them are visible until somebody plays for an hour -- so they were previously
# caught (or not) by eye. This gate reads the C# tables and asserts the invariants instead.
#
# Checks (all against `src\Core\StanceBalance.cs` + the MobilizationLevel order):
#   [A] every table defines all six levels (no level silently missing)
#   [B] the neutral axis (Harass) is exactly zero on all five daily tables, 1.0 on ArmySizeFactor
#   [C] see-saw direction: Build/Defend positive (civic), Raid/Expedition/GreatExpedition negative
#       (military) -- with every known exception DECLARED below (currently: MilitiaPerDay(GreatExpedition))
#   [D] Tick is the documented ladder -2,-1,0,+1,+2,+3 (strictly increasing, step 1)
#   [E] magnitude sanity: |daily| <= 100, ArmySizeFactor in (0,3], Tick in [-3,3]
#
# Usage: pwsh -File tools/audit/audit-tables.ps1 [-Repo <path to StrategicCouncil>]
# ASCII-only source: PowerShell 5.1 decodes a BOM-less file as ANSI (see tools/audit/README.md).
param([string]$Repo)
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path }
if (-not (Test-Path $Repo)) { Write-Output ('  ERROR: repo not found: ' + $Repo); exit 2 }
$ErrorActionPreference = 'Stop'

$file = Join-Path $Repo 'src\Core\StanceBalance.cs'
if (-not (Test-Path $file)) { Write-Output ('  ERROR: table source not found: ' + $file); exit 2 }
$text = [IO.File]::ReadAllText($file, [Text.Encoding]::UTF8)

$levels = @('Build', 'Defend', 'Harass', 'Raid', 'Expedition', 'GreatExpedition')

# Declared exceptions to check [C] -- each one must carry its reason, and the gate prints them so the
# reader can tell "deliberate" from "regression". Adding a row here is a decision, not a fix.
$exceptions = @(
    @{ Table = 'MilitiaPerDay'; Level = 'GreatExpedition'; Value = 10.0; Reason = 'great expedition raises militia by design (v1.2.1 see-saw doc)' }
)

# ---- helpers -----------------------------------------------------------------
function Get-Table([string]$name) {
    # the method body runs from its declaration to the next member declaration
    $start = $text.IndexOf($name + '(MobilizationLevel level)')
    if ($start -lt 0) { return $null }
    $rest = $text.Substring($start)
    $next = [regex]::Match($rest.Substring(10), '(?m)^\s*(public|private|internal)\s')
    $body = $rest
    if ($next.Success) { $body = $rest.Substring(0, $next.Index + 10) }
    $values = @{}
    foreach ($m in [regex]::Matches($body, 'MobilizationLevel\.(\w+)\s*=>\s*(-?[\d.]+)f?')) {
        $values[$m.Groups[1].Value] = [double]$m.Groups[2].Value
    }
    return $values
}

$script:fail = 0
function Fail([string]$msg) { Write-Output ('  FAIL  ' + $msg); $script:fail++ }   # 计数必须在函数内累加（首版只打印 => 门禁'看着会红其实永远 PASS'，2026-10-02 反证抓到）

$daily = @('ProsperityPerDay', 'LoyaltyPerDay', 'SecurityPerDay', 'MilitiaPerDay', 'HearthPerDay')
$tables = @{}
foreach ($t in ($daily + @('Tick', 'ArmySizeFactor'))) { $tables[$t] = Get-Table $t }

# ---- [A] coverage ------------------------------------------------------------
Write-Output '--- [A] every table defines all six levels ---'
foreach ($t in $tables.Keys | Sort-Object) {
    $v = $tables[$t]
    if ($null -eq $v) { Fail ($t + ': table not found (renamed?)'); continue }
    $missing = @($levels | Where-Object { -not $v.ContainsKey($_) })
    if ($missing.Count -gt 0) { Fail ($t + ': missing level(s): ' + ($missing -join ', ')) }
}
if ($fail -eq 0) { Write-Output '  (all six levels present in all seven tables)' }
Write-Output ''

# ---- [B] neutral axis --------------------------------------------------------
Write-Output '--- [B] neutral axis (Harass) is zero / 1.0 ---'
foreach ($t in $daily) {
    $v = $tables[$t]
    if ($v -and $v['Harass'] -ne 0.0) { Fail ($t + '(Harass) = ' + $v['Harass'] + ' (expected 0)') }
}
if ($tables['Tick'] -and $tables['Tick']['Harass'] -ne 0.0) { Fail ('Tick(Harass) = ' + $tables['Tick']['Harass'] + ' (expected 0)') }
if ($tables['ArmySizeFactor'] -and $tables['ArmySizeFactor']['Harass'] -ne 1.0) { Fail ('ArmySizeFactor(Harass) = ' + $tables['ArmySizeFactor']['Harass'] + ' (expected 1.0)') }
if ($fail -eq 0) { Write-Output '  (five daily tables 0, Tick 0, ArmySizeFactor 1.0)' }
Write-Output ''

# ---- [C] see-saw direction (with declared exceptions) ------------------------
Write-Output '--- [C] see-saw direction (civic positive / military negative) ---'
$before = $fail
foreach ($t in $daily) {
    $v = $tables[$t]
    if (-not $v) { continue }
    foreach ($lv in @('Build', 'Defend')) {
        if ($v[$lv] -le 0.0) { Fail ($t + '(' + $lv + ') = ' + $v[$lv] + ' (civic end must be > 0)') }
    }
    foreach ($lv in @('Raid', 'Expedition', 'GreatExpedition')) {
        if ($v[$lv] -gt 0.0) {
            $ex = $exceptions | Where-Object { $_.Table -eq $t -and $_.Level -eq $lv -and $_.Value -eq $v[$lv] }
            if ($ex) {
                Write-Output ('  OK-EXC ' + $t + '(' + $lv + ') = +' + $v[$lv] + '  -- ' + $ex.Reason)
            } else {
                Fail ($t + '(' + $lv + ') = +' + $v[$lv] + ' (military end must be <= 0; if deliberate, declare it in $exceptions with a reason)')
            }
        }
    }
}
if ($tables['ArmySizeFactor']) {
    $a = $tables['ArmySizeFactor']
    if ($a['Build'] -ge 1.0 -or $a['Defend'] -ge 1.0) { Fail 'ArmySizeFactor(Build/Defend) must be < 1.0' }
    foreach ($lv in @('Raid', 'Expedition', 'GreatExpedition')) {
        if ($a[$lv] -le 1.0) { Fail ('ArmySizeFactor(' + $lv + ') must be > 1.0') }
    }
}
if ($fail -eq $before) { Write-Output '  (direction holds; declared exceptions kept)' }
Write-Output ''

# ---- [D] tick ladder ---------------------------------------------------------
Write-Output '--- [D] Tick ladder is -2,-1,0,+1,+2,+3 ---'
$tick = $tables['Tick']
if ($tick) {
    $expected = -2
    foreach ($lv in $levels) {
        if ($null -eq $tick[$lv]) { break }
        if ($tick[$lv] -ne $expected) { Fail ('Tick(' + $lv + ') = ' + $tick[$lv] + ' (expected ' + $expected + ')') }
        $expected++
    }
}
if ($fail -eq $before) { Write-Output '  (ladder intact -- strictly increasing, step 1)' }
Write-Output ''

# ---- [E] magnitude sanity ----------------------------------------------------
Write-Output '--- [E] magnitude sanity ---'
foreach ($t in $daily) {
    $v = $tables[$t]
    if (-not $v) { continue }
    foreach ($lv in $levels) {
        if ($v.ContainsKey($lv) -and [Math]::Abs($v[$lv]) -gt 100.0) {
            Fail ($t + '(' + $lv + ') = ' + $v[$lv] + ' (|value| > 100: an extra zero looks likely)')
        }
    }
}
if ($tables['ArmySizeFactor']) {
    foreach ($lv in $levels) {
        $x = $tables['ArmySizeFactor'][$lv]
        if ($x -ne $null -and ($x -le 0.0 -or $x -gt 3.0)) { Fail ('ArmySizeFactor(' + $lv + ') = ' + $x + ' (expected (0, 3])') }
    }
}
if ($fail -eq $before) { Write-Output '  (all values inside their sane range)' }
Write-Output ''

Write-Output ("SUMMARY: tables={0}  exceptions={1}  violations={2}  source=src\Core\StanceBalance.cs" -f $tables.Count, $exceptions.Count, $fail)
if ($fail -eq 0) {
    Write-Output 'RESULT: PASS'
    exit 0
} else {
    Write-Output 'RESULT: FAIL (see sections above)'
    exit 1
}
