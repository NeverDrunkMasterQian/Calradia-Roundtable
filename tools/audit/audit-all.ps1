# audit-all.ps1 -- local full run: all six gates, optionally the build and the deploy/release checks.
#
# WHY: the gates were always meant to be run as a set, but each one had to be typed by hand (and the
# five originals lived in `StrategicCouncil/_audit_*.ps1`, which is gitignored => a fresh clone could
# neither run nor even see them). The canonical copies now live here and are what CI runs.
#
# CI runs only the gates that need no game assemblies (keys / code / save / docs). The remaining two
# and the build need a Bannerlord installation, so they run here, locally:
#   release -> needs `release\` (a packaged build),        deploy -> needs -GameDir (the game's Modules)
#
# HARD CRITERIA: `audit-keys` and `audit-code` are informational by design (they print counters and
# never exit non-zero -- a human reads them). For CI to be able to fail, the two criteria that must
# never regress are enforced right here, explicitly:
#   keys -> Zh count == En count          code -> dead-private == 0, dead-save == 0, dead-key == 0
#
# NOTE: `-Tests` runs the local-only xunit regression net (tests\CalradiaRoundtable.Tests).
# It needs the game assemblies, so CI never passes it; the static gates above stay the CI contract.
# WARN: `release` reports `staleDll=1` when the repo's bin/ was built with the local-only `_local_*.cs`
# patches (that is the normal situation on the author's machine: the package holds the CLEAN build,
# bin/ holds the local build). Everything else being zero, that is a WARN, not a failure.
#
# Usage:
#   pwsh -File tools/audit/audit-all.ps1
#   pwsh -File tools/audit/audit-all.ps1 -Build
#   pwsh -File tools/audit/audit-all.ps1 -Build -GameDir 'D:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\CalradiaRoundtable'
param(
    [string]$Repo,
    [switch]$Build,
    [string]$GameDir = '',
    [switch]$Tests          # local-only regression net (xunit, needs the game assemblies -- CI never passes this)
)
$ErrorActionPreference = 'Continue'
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path }
if (-not (Test-Path $Repo)) { Write-Output ('ERROR: repo not found: ' + $Repo); exit 2 }

Write-Output ("== audit-all ==  repo: {0}" -f $Repo)
Write-Output ''

$failed = @()
$warned = @()
$skipped = @()
$passed = @()

if ($Build) {
    Write-Output '-- build (dotnet -c Release) --'
    Push-Location $Repo
    $bout = & dotnet build 'CalradiaRoundtable.csproj' -c Release --nologo -v m 2>&1
    Pop-Location
    @($bout | Select-String -Pattern 'error CS|个警告|个错误|Build succeeded|已成功') | Select-Object -First 4 |
        ForEach-Object { Write-Output ('  ' + $_.Line.Trim()) }
    if (@($bout | Select-String -Pattern 'error CS').Count -gt 0) {
        $failed += 'build'; Write-Output '  => BUILD FAILED'
    } else {
        $passed += 'build'
    }
    Write-Output ''
}

# ---- pre-flight: 每个脚本必须是 UTF-8 **with BOM** -------------------------------
# WHY（2026-10-06 实测事故）：Windows PowerShell 5.1 对**无 BOM** 的 .ps1 按 ANSI/GBK 解码 ⇒
# 中文注释的字节会把引号"吃掉" ⇒ 整份脚本解析失败（新建 audit-mirror.ps1 时吃了 37 个语法错误，
# 而它"看起来"完全正常）。写文件的工具（编辑器/AI）默认不写 BOM ⇒ 新建脚本**必须**补，故设此预检。
$bomBad = @()
foreach ($f in (Get-ChildItem $PSScriptRoot -Filter '*.ps1')) {
    $b = [System.IO.File]::ReadAllBytes($f.FullName)
    if ($b.Length -lt 3 -or $b[0] -ne 0xEF -or $b[1] -ne 0xBB -or $b[2] -ne 0xBF) { $bomBad += $f.Name }
}
if ($bomBad.Count -gt 0) {
    Write-Output ('  FAIL   bom       缺 UTF-8 BOM: ' + ($bomBad -join ', '))
    $failed += 'bom'
} else {
    Write-Output '  PASS   bom       所有门禁脚本均带 UTF-8 BOM'
    $passed += 'bom'
}
Write-Output ''

foreach ($g in @('audit-keys.ps1', 'audit-code.ps1', 'audit-save.ps1', 'audit-mirror.ps1', 'audit-docs.ps1', 'audit-tables.ps1', 'audit-release.ps1', 'audit-deploy.ps1')) {
    $file = Join-Path $PSScriptRoot $g
    # NOTE: splat with a HASHTABLE -- an array splat passes elements POSITIONALLY in PowerShell
    # (that bug made every gate receive the literal string '-Repo' as its -Repo value, 2026-10-02).
    $gateArgs = @{ Repo = $Repo }
    if ($g -eq 'audit-deploy.ps1') { if ($GameDir) { $gateArgs['Dest'] = $GameDir } else { $gateArgs = @{} } }
    $out = & $file @gateArgs 2>&1
    $text = ($out | ForEach-Object { $_.ToString() }) -join "`n"
    $name = $g -replace '^audit-|\.ps1$', ''
    $verdict = [regex]::Match($text, '(?m)^(RESULT|SKIP):[^\r\n]*')
    $summary = [regex]::Match($text, '(?m)^SUMMARY:[^\r\n]*')

    # ---- hard criteria (see the header note) --------------------------------
    $hardFail = $false
    if ($name -eq 'keys') {
        $m = [regex]::Match($text, 'Localizer\s+Zh=(\d+)\s+En=(\d+)')
        if (-not $m.Success -or $m.Groups[1].Value -ne $m.Groups[2].Value) { $hardFail = $true }
    }
    if ($name -eq 'code') {
        $m = [regex]::Match($text, 'dead-private=(\d+)\s+dead-save=(\d+)\s+orphan=(\d+)\s+markers=(\d+)\s+silent-catch=(\d+)\s+dead-key=(\d+)')
        if (-not $m.Success -or $m.Groups[1].Value -ne '0' -or $m.Groups[2].Value -ne '0' -or $m.Groups[6].Value -ne '0') { $hardFail = $true }
    }
    $isWarn = $false
    if ($name -eq 'release') {
        if ($text -match 'extra=0\s+missing=0\s+foreignDll=0\s+staleDll=\d+\s+textHits=0' -and
            $text -match 'staleDll=(?!0)\d') { $isWarn = $true }
    }

    if ($verdict.Success -and $verdict.Value -like 'SKIP*') {
        $skipped += $name
        Write-Output ("  SKIP   {0,-9} {1}" -f $name, $verdict.Value.Trim())
    } elseif (-not $hardFail -and ($isWarn -or (($verdict.Success -and $verdict.Value -like '*PASS*') -or (-not $verdict.Success)))) {
        if ($isWarn) { $warned += $name } else { $passed += $name }
        $label = 'PASS'; if ($isWarn) { $label = 'WARN' }
        $sumText = ''; if ($summary.Success) { $sumText = $summary.Value.Trim() }
        Write-Output ("  {0}   {1,-9} {2}" -f $label, $name, $sumText)
    } else {
        $failed += $name
        Write-Output ("  FAIL   {0,-9} {1}" -f $name, ($(if ($summary.Success) { $summary.Value.Trim() } else { '' })))
        $out | Where-Object { $_ -match '^(  [A-Z]|--- \[|UNRESOLVED|RETIRED|UNEXPECTED|DEAD|ORPHAN|STALE|MISSING|DIFFERS|EXTRA)' } |
            Select-Object -First 12 | ForEach-Object { Write-Output ('         ' + $_.ToString().Trim()) }
    }
}

Write-Output ''
if ($Tests) {
    Write-Output '-- tests (dotnet test -c Release, local-only: needs the game assemblies) --'
    $testsDir = Join-Path (Split-Path $Repo -Parent) 'tests\CalradiaRoundtable.Tests'
    if (-not (Test-Path $testsDir)) {
        $skipped += 'tests'
        Write-Output ('  SKIP   tests     (project not found: ' + $testsDir + ')')
    } else {
        Push-Location $testsDir
        $tout = & dotnet test -c Release --nologo -v m 2>&1
        $tcode = $LASTEXITCODE
        Pop-Location
        $tline = @($tout | Select-String -Pattern '失败:|通过:|总计|Passed!|Failed!|Total tests') | Select-Object -Last 1
        if ($tcode -eq 0) {
            $passed += 'tests'
            Write-Output ('  PASS   tests     ' + $(if ($tline) { $tline.Line.Trim() } else { '(green)' }))
        } else {
            $failed += 'tests'
            Write-Output '  FAIL   tests'
            @($tout | Select-String -Pattern '失败 |FAIL|错误消息|Assert|Exception') | Select-Object -First 10 |
                ForEach-Object { Write-Output ('         ' + $_.Line.Trim()) }
        }
    }
    Write-Output ''
}
Write-Output ("RESULT: passed={0}  failed={1}  warned={2}  skipped={3}" -f $passed.Count, $failed.Count, $warned.Count, $skipped.Count)
if ($failed.Count -gt 0) {
    Write-Output ('  failed: ' + ($failed -join ', '))
    exit 1
}
Write-Output 'RESULT: PASS'
exit 0
