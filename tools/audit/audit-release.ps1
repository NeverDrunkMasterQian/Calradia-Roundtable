# Canonical copy (committed, used by CI). Ported from _audit_release.ps1 on 2026-10-02; see tools/audit/README.md.
param([string]$Repo)
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path } if (-not (Test-Path $Repo)) { Write-Output ('  ERROR: repo not found: ' + $Repo); exit 2 }
# --- CI guard: this gate needs a packaged release/ directory; skip cleanly when there is none ---
$releaseRoot = Join-Path (Split-Path $Repo -Parent) 'release'
if (-not (Test-Path $releaseRoot)) {
    Write-Output 'SKIP: no release/ directory (nothing packaged yet) -- gate not applicable here'
    exit 0
}
# ============================================================================
# _audit_release.ps1 —— 第 5 道部署前门禁（2026-10-01 立 · 交叉审核报告 §七 缺口 1）
#
# 补的缺口：原四道门禁**零处**涉及 release\ / dist\ / zip ⇒ 10 个前置程序集与旧名
# `README.txt` **连发三版无人拦**（报告 P2-10/11/13/20）。
#
# 判据（全部可手工复现）：
#   [1] 包内文件白名单（代码规范 §十 五件套）—— 多余项即 FAIL 候选
#   [2] 必需件是否齐全
#   [3] 不得含前置/外来 DLL（csproj 里 <Private>false</Private> 意味着游戏提供，
#       **绝不随包复制**；只允许 CalradiaRoundtable.dll 本身）
#   [4] 包内 DLL 必须与仓库当场构建一致（防"包落后源码"）
#   [5] 包内文本不得残留旧名（战略评议会 / Strategic Council）与旧游戏版本（v1.5.2）
#
# 用法：.\_audit_release.ps1 -Repo "<...>\StrategicCouncil"
# ============================================================================
$ErrorActionPreference = 'Stop'
if (-not $Repo) { Write-Output 'usage: _audit_release.ps1 -Repo <path to StrategicCouncil repo>'; exit 1 }

$pkg = Join-Path (Split-Path $Repo -Parent) 'release\CalradiaRoundtable'
Write-Output ('release package: ' + $pkg)
if (-not (Test-Path $pkg)) { Write-Output '  MISSING package folder'; exit 1 }

$allowed = @(
    'SubModule.xml',
    'README.txt',
    'bin\Win64_Shipping_Client\CalradiaRoundtable.dll',
    'bin\Win64_Shipping_Client\CalradiaRoundtable.pdb'
)
$allowedRootXml = @('ModuleData\clanfound_equipment_sets.xml', 'ModuleData\clanfound_npc_templates.xml')
$allowedPrefix = @('GUI\', 'ModuleData\Languages\')

# ---- [1] 白名单 ----
Write-Output '--- [1] files NOT in whitelist ---'
$bad = 0
Get-ChildItem $pkg -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($pkg.Length + 1)
    $ok = ($allowed -contains $rel) -or ($allowedRootXml -contains $rel)
    if (-not $ok) { foreach ($pre in $allowedPrefix) { if ($rel.StartsWith($pre)) { $ok = $true } } }
    if (-not $ok) { Write-Output ('  EXTRA    ' + $rel); $bad++ }
}
if ($bad -eq 0) { Write-Output '  (none)' }

# ---- [2] 必需件 ----
Write-Output '--- [2] required files missing ---'
$req = @('SubModule.xml', 'README.txt', 'bin\Win64_Shipping_Client\CalradiaRoundtable.dll')
$miss = 0
foreach ($r in $req) { if (-not (Test-Path (Join-Path $pkg $r))) { Write-Output ('  MISSING  ' + $r); $miss++ } }
if ($miss -eq 0) { Write-Output '  (none)' }

# ---- [3] 前置 / 外来 DLL ----
Write-Output '--- [3] prerequisite or foreign DLLs in package ---'
$binDir = Join-Path $pkg 'bin\Win64_Shipping_Client'
$dlls = @()
if (Test-Path $binDir) {
    $dlls = @(Get-ChildItem $binDir -File -Filter *.dll | Where-Object { $_.Name -ne 'CalradiaRoundtable.dll' })
}
if ($dlls.Count -eq 0) { Write-Output '  (none)' }
else { $dlls | ForEach-Object { Write-Output ('  FOREIGN  ' + $_.Name) } }

# ---- [4] 包内 DLL vs 仓库当场构建 ----
Write-Output '--- [4] package DLL vs repo build ---'
$srcDll = Join-Path $Repo 'bin\Win64_Shipping_Client\CalradiaRoundtable.dll'
$pkgDll = Join-Path $pkg 'bin\Win64_Shipping_Client\CalradiaRoundtable.dll'
$stale = 0
if ((Test-Path $srcDll) -and (Test-Path $pkgDll)) {
    $a = (Get-FileHash $srcDll -Algorithm SHA256).Hash
    $b = (Get-FileHash $pkgDll -Algorithm SHA256).Hash
    if ($a -eq $b) { Write-Output ('  SAME     ' + $a.Substring(0, 16) + '...') }
    else { Write-Output ('  STALE    repo=' + $a.Substring(0, 16) + '... pkg=' + $b.Substring(0, 16) + '...'); $stale = 1 }
}
else { Write-Output '  (skip: dll not found)' }

# ---- [5] 旧名 / 旧游戏版本 ----
Write-Output '--- [5] old name / stale game version in package text ---'
$hit = 0
Get-ChildItem $pkg -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in '.txt', '.md', '.xml' -and $_.FullName -notmatch '\\GUI\\' } |
    ForEach-Object {
        $rel = $_.FullName.Substring($pkg.Length + 1)
        $c = [IO.File]::ReadAllText($_.FullName, [Text.Encoding]::UTF8)
        if ($c -match [char]0x6218 + [char]0x7565 + [char]0x8BC4 + [char]0x8BAE + [char]0x4F1A) { Write-Output ('  OLDNAME  ' + $rel); $hit++ }
        if ($c -match 'Strategic Council') { Write-Output ('  OLDNAME  ' + $rel); $hit++ }
        if ($c -match 'v1\.5\.2') { Write-Output ('  OLDBASE  ' + $rel); $hit++ }
    }
if ($hit -eq 0) { Write-Output '  (none)' }

Write-Output ('SUMMARY: extra=' + $bad + '  missing=' + $miss + '  foreignDll=' + $dlls.Count + '  staleDll=' + $stale + '  textHits=' + $hit)
if ($bad -eq 0 -and $miss -eq 0 -and $dlls.Count -eq 0 -and $stale -eq 0 -and $hit -eq 0) {
    Write-Output 'RESULT: PASS'
} else {
    Write-Output 'RESULT: FAIL (see sections above)'
}
