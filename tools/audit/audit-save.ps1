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
#   [F] element type of a USED container must itself carry >=1 saveable member
#       (WHY 2026-10-06 P0-2: GraceRecord / AiActionRecord were registered AND used but had ZERO
#        annotations -- the save system then round-trips the list COUNT only; every field
#        (cooldown key / day) silently vanished on load. [A] cannot see it, [C] called them "legacy".)
#   [G] public instance member of a saveable class lacking [Saveable...] on or above it
#       (WHY 2026-10-06 P0-1: ClanPactRecord.Kind was a bare `public int Kind = ...;` -- it never
#        persisted, so "three pact kinds" silently degraded to military after every load.)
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
        # comments mention attributes too (e.g. "KingdomState ... deliberately NOT annotated");
        # counting them would mark a runtime-only class as saveable and break [G]. Skip comment lines.
        $trimmed = $lines[$i].TrimStart()
        if ($trimmed.StartsWith('//') -or $trimmed.StartsWith('*') -or $trimmed.StartsWith('/*')) { continue }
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

Write-Output '--- [C] registered class type with NO saveable member (must be a KNOWN legacy type) ---'
# WHY the allowlist (2026-10-06 P0-2): a registered class with zero [Saveable...] members is either
#   (1) a LEGACY registration kept so old saves still load (KingdomState / StrategicResolution -- the
#       new flat snapshot projects them and never writes them back), or
#   (2) a BUG -- a class that is actually written but silently round-trips as empty shells.
# The old version printed both as "legacy/unused (keep it)" INFO, so case (2) hid inside green text
# (that is exactly how GraceRecord / AiActionRecord shipped broken). Now case (2) FAILS the gate.
$legacyAllow = @{ 'KingdomState' = $true; 'StrategicResolution' = $true }
$badC = 0
foreach ($t in $regClasses.Keys) {
    if ($saveableTypes.Contains($t)) { continue }
    if ($legacyAllow.ContainsKey($t)) {
        Write-Output ('  legacy/known: ' + $t + '   (keep it -- old saves may reference it)')
    } else {
        Write-Output ('  UNKNOWN-EMPTY: ' + $t + '   (registered but has ZERO saveable members and is not on the legacy allowlist)')
        $badC++
    }
}
if ($badC -eq 0) { Write-Output '  (none unknown)' }

Write-Output '--- [D] nested containers (unsupported) ---'
if ($nested.Count -eq 0) { Write-Output '  (none)' } else { $nested | ForEach-Object { Write-Output ('  NESTED: ' + $_) } }
Write-Output ''

Write-Output '--- [E] SaveableProperty/Field numbering unique inside each type ---'
if ($dupNums.Count -eq 0) { Write-Output '  (no duplicates)' } else { foreach ($d in $dupNums) { Write-Output ('  DUPLICATE: ' + $d) } }
$used = @()
foreach ($k in ($numbers.Keys | Sort-Object)) { $used += ($k + '=' + @($numbers[$k].Keys).Count) }
Write-Output ('  numbering in use: ' + ($used -join '  '))
Write-Output ''

# ---- [F] element type of a used container must be a real saveable class ------
$usedInner = New-Object System.Collections.Generic.List[string]
foreach ($c in $usedContainers) {
    $m = [regex]::Match($c, '^List<(.+)>$')
    if ($m.Success) {
        $t = Last-Segment $m.Groups[1].Value
        if (-not $usedInner.Contains($t)) { $usedInner.Add($t) }
    }
}
Write-Output '--- [F] element type of a used container must carry >=1 saveable member ---'
$badF = 0
foreach ($t in $usedInner) {
    if (-not $regClasses.ContainsKey($t)) { continue }      # primitives / strings: not registered, fine
    if (-not $saveableTypes.Contains($t)) { Write-Output ('  EMPTY-SHELL: ' + $t); $badF++ }
}
if ($badF -eq 0) { Write-Output '  (none)' }

# ---- [G] bare public instance member of a saveable class ---------------------
Write-Output '--- [G] public instance member of a saveable class lacking [Saveable...] ---'
$badG = 0
foreach ($f in $csFiles) {
    $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
    $lines = $text -split "`r?`n"
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $cm = [regex]::Match($lines[$i], 'class\s+([A-Za-z0-9_]+)')
        if (-not $cm.Success) { continue }
        $cls = $cm.Groups[1].Value
        if (-not $saveableTypes.Contains($cls)) { continue }
        $depth = 0; $started = $false; $j = $i
        $attrs = 0
        $pending = New-Object System.Collections.Generic.List[string]
        while ($j -lt $lines.Count) {
            $depth += ([regex]::Matches($lines[$j], '\{')).Count - ([regex]::Matches($lines[$j], '\}')).Count
            if ($lines[$j] -match '\{') { $started = $true }
            if ($started -and $depth -le 0) { break }
            if ($j -gt $i) {
                $ln = $lines[$j]
                $trim = $ln.TrimStart()
                $isComment = $trim.StartsWith('//') -or $trim.StartsWith('*') -or $trim.StartsWith('/*')
                if ((-not $isComment) -and $ln -match '\[Saveable(Property|Field)\(') { $attrs++ }
                if ($ln -notmatch '\[Saveable' -and $ln -notmatch '=>' -and
                    $ln -match '^\s*public\s+(?!const\b|static\b|readonly\b|override\b|virtual\b|abstract\b|event\b|class\b|enum\b|interface\b)[\w<>\[\],\.\?]+\s+\w+\s*(;|=|\{)') {
                    $k = $j - 1
                    while ($k -ge 0 -and [string]::IsNullOrWhiteSpace($lines[$k])) { $k-- }
                    if ($k -lt 0 -or $lines[$k] -notmatch '\[Saveable') {
                        $pending.Add('  BARE: ' + $cls + ' :: ' + $ln.Trim() + '   (' + $f.Name + ':' + ($j + 1) + ')')
                    }
                }
            }
            $j++
        }
        # guard: classes with ZERO attributes are runtime-only by design (KingdomState / StrategicResolution
        # are projected into the flat DTO), so their public members are expected to be bare -- skip them.
        if ($attrs -gt 0) { foreach ($p in $pending) { Write-Output $p; $badG++ } }
    }
}
if ($badG -eq 0) { Write-Output '  (none)' }
Write-Output ''

if ($badA + $badB + $badC + $nested.Count + $dupNums.Count + $badF + $badG -gt 0) {
    Write-Output ("RESULT: FAIL  (A=$badA B=$badB C=$badC D=$($nested.Count) E=$($dupNums.Count) F=$badF G=$badG)")
    exit 1
}
Write-Output ("RESULT: PASS  (types+containers registered | numbering unique | no empty-shell element types | no bare public members | only known legacy registrations)")
exit 0
