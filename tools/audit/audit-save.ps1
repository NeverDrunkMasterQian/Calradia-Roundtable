# Canonical copy (committed, used by CI). Ported from _audit_save.ps1 on 2026-10-02; see tools/audit/README.md.
# _audit_save.ps1 -- mechanical audit of the save-system registration (pure ASCII on purpose:
# PowerShell 5.1 reads BOM-less files as ANSI, so keeping this file ASCII avoids mojibake entirely).
#
# WHY: 2026-09-28 a real, shipped bug -- `RoundtableSaveState.WarObjectives` is `List<WarObjective>`;
# the class was registered via AddClassDefinition but the CONTAINER (`List<WarObjective>`) was not.
# Result: "cannot create save data" in game. Registering a class and registering a container are two
# separate duties -- this script checks both so that mistake cannot ship again silently.
#
# Checks:
#   [A] every type carrying [SaveableProperty]/[SaveableField] is registered (AddClassDefinition)
#   [B] every container used by those properties is registered (ConstructContainerDefinition)
#   [C] registered class types that no longer appear in source (dead registrations)
#   [D] nested containers (List<List<...>>) -- not supported by this design, must be zero
#   [E] SaveableProperty/Field numbering unique inside each type (duplicates corrupt saves)
#
# Usage:  .\_audit_save.ps1 -Repo <project dir containing \src> [-DefinerFile <path to definer .cs>]

param(
    [string]$Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path,
    [string]$DefinerFile = ''
)

$ErrorActionPreference = 'Stop'
$srcDir = Join-Path $Repo 'src'
if (-not (Test-Path $srcDir)) { $srcDir = $Repo }
if ([string]::IsNullOrEmpty($DefinerFile)) {
    $DefinerFile = Join-Path $srcDir 'Core\Save\RoundtableSaveDefiner.cs'
}

$csFiles = Get-ChildItem -LiteralPath $srcDir -Recurse -File -Include *.cs
$definer = [System.IO.File]::ReadAllText($DefinerFile, [System.Text.Encoding]::UTF8)

function Last-Segment([string]$n) { ($n -split '\.')[-1].Trim() }

# ---- registered class types / containers -------------------------------------
$regClasses = @{}
foreach ($m in [regex]::Matches($definer, 'AddClassDefinition\(\s*typeof\(\s*([A-Za-z0-9_\.]+)\s*\)')) {
    $regClasses[(Last-Segment $m.Groups[1].Value)] = $true
}
$regContainers = @{}
foreach ($m in [regex]::Matches($definer, 'ConstructContainerDefinition\(\s*typeof\(\s*([^)]+)\)\s*\)')) {
    $regContainers[($m.Groups[1].Value -replace '\s', '')] = $true
}

# ---- scan source: saveable types and the containers their properties use -----
$numbers = @{}                     # class -> @{ number -> file:line }
$dupNums = New-Object System.Collections.Generic.List[string]
$saveableTypes = New-Object System.Collections.Generic.List[string]
$usedContainers = New-Object System.Collections.Generic.List[string]
$nested = New-Object System.Collections.Generic.List[string]

foreach ($f in $csFiles) {
    $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
    $lines = $text -split "`r?`n"
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '\[Saveable(Property|Field)\(') { continue }

        # enclosing class = nearest preceding `class X` (attributes live inside the body)
        $cls = ''
        for ($j = $i; $j -ge 0; $j--) {
            if ($lines[$j] -match 'class\s+([A-Za-z0-9_]+)') { $cls = $Matches[1]; break }
        }
        if ($cls -and -not $saveableTypes.Contains($cls)) { $saveableTypes.Add($cls) }
        # [E] numbering must be unique INSIDE one type (a duplicate silently corrupts saves)
        $nm = [regex]::Match($lines[$i], '\[Saveable(?:Property|Field)\((\d+)\)')
        if ($nm.Success -and $cls) {
            $n = [int]$nm.Groups[1].Value
            if (-not $numbers.ContainsKey($cls)) { $numbers[$cls] = @{} }
            if ($numbers[$cls].ContainsKey($n)) {
                $dupNums.Add("$cls #$n  at $($numbers[$cls][$n])  and  $($f.Name):$($i+1)")
            } else {
                $numbers[$cls][$n] = "$($f.Name):$($i+1)"
            }
        }

        # `List<T>` on this declaration (or the next 1 line, for declarations split by the attr)
        $decl = $lines[$i]
        if ($i + 1 -lt $lines.Count) { $decl += ' ' + $lines[$i + 1] }
        foreach ($m in [regex]::Matches($decl, 'List<([^<>]+)>')) {
            $inner = ($m.Groups[1].Value -replace '\s', '')
            if ($inner -match '^List<') { $nested.Add("$($f.Name):$($i+1) $inner"); continue }
            $key = "List<$inner>"
            if (-not $usedContainers.Contains($key)) { $usedContainers.Add($key) }
        }
        foreach ($m in [regex]::Matches($decl, 'Dictionary<([^<>]+),([^<>]+)>')) {
            $k = ($m.Groups[1].Value -replace '\s', '')
            $v = ($m.Groups[2].Value -replace '\s', '')
            $key = "Dictionary<$k,$v>"
            if (-not $usedContainers.Contains($key)) { $usedContainers.Add($key) }
        }
    }
}

Write-Output ("saveable types: {0}   containers used: {1}" -f $saveableTypes.Count, $usedContainers.Count)
Write-Output ''

Write-Output '--- [A] saveable type NOT registered (AddClassDefinition) ---'
$badA = 0
foreach ($t in $saveableTypes) { if (-not $regClasses.ContainsKey($t)) { Write-Output ("  MISSING: " + $t); $badA++ } }
if ($badA -eq 0) { Write-Output '  (none)' }

Write-Output '--- [B] container NOT registered (ConstructContainerDefinition) ---'
$badB = 0
foreach ($c in $usedContainers) { if (-not $regContainers.ContainsKey($c)) { Write-Output ("  MISSING: " + $c); $badB++ } }
if ($badB -eq 0) { Write-Output '  (none)' }

Write-Output '--- [C] registered class type not found in source (INFO ONLY, not a failure) ---'
# INFO ONLY: legacy registrations kept for OLD saves must never be removed.
# e.g. StrategicResolution / KingdomState are registered "so old saves can still be read"
# (see the definer header comment) even though the new flat snapshot no longer writes them.
# Removing such a registration would break loading old saves -- so this is a reminder, not an error.
$badC = 0
foreach ($t in $regClasses.Keys) { if (-not $saveableTypes.Contains($t)) { Write-Output ("  legacy/unused: " + $t + "   (keep it -- old saves may reference it)"); $badC++ } }
if ($badC -eq 0) { Write-Output '  (none)' }

Write-Output '--- [D] nested containers (unsupported) ---'
if ($nested.Count -eq 0) { Write-Output '  (none)' } else { $nested | ForEach-Object { Write-Output ('  NESTED: ' + $_) } }
Write-Output ''

Write-Output '--- [E] SaveableProperty/Field numbering unique inside each type ---'
if ($dupNums.Count -eq 0) { Write-Output '  (no duplicates)' } else { foreach ($d in $dupNums) { Write-Output ('  DUPLICATE: ' + $d) } }
$used = @()
foreach ($k in ($numbers.Keys | Sort-Object)) { $used += ($k + '=' + @($numbers[$k].Keys).Count) }
Write-Output ('  numbering in use: ' + ($used -join '  '))
Write-Output ''
if ($badA + $badB + $nested.Count + $dupNums.Count -gt 0) {
    Write-Output ("RESULT: FAIL  (A=$badA B=$badB D=$($nested.Count) E=$($dupNums.Count) | info: legacy=$badC)")
    exit 1
}
Write-Output ("RESULT: PASS  (all saveable types and containers are registered | numbering unique | info: legacy=$badC)")
exit 0
