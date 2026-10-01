# Canonical copy (committed, used by CI). Ported from _audit_deploy.ps1 on 2026-10-02; see tools/audit/README.md.
param([string]$Repo, [string]$Dest)
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path } if (-not (Test-Path $Repo)) { Write-Output ('  ERROR: repo not found: ' + $Repo); exit 2 }
# --- CI guard: this gate needs a deploy target (the game's Modules dir); skip when not provided ---
if (-not $Dest -or -not (Test-Path $Dest)) {
    Write-Output 'SKIP: no -Dest (deployed module dir) given -- gate not applicable here'
    exit 0
}

$ErrorActionPreference = 'Stop'
$exclude = '\\(bin|obj|src|docs)\\'

function Get-Hash([string]$f) { (Get-FileHash $f -Algorithm SHA256).Hash }

# expected files taken from the repo (what SHOULD be deployed)
$expected = New-Object 'System.Collections.Generic.List[object]'
# 2026-10-01（交叉审核报告 P2-20 / §十）：部署目录**只应含运行时模块件**——
# 本机脚本（probe_/verify_）、工程文件（.csproj / .editorconfig）**不该**被部署，
# 故把它们从"期望清单"里剔除（原先它们在清单里，清理部署目录后 [1] 反报 MISSING）。
Get-ChildItem $Repo -Recurse -File | Where-Object {
    $_.FullName -notmatch $exclude -and $_.Name -notmatch '^_audit' -and $_.Extension -ne '.log' -and
    $_.Extension -notin '.ps1', '.csproj' -and $_.Name -ne '.editorconfig'
} | ForEach-Object {
    $rel = $_.FullName.Substring($Repo.Length + 1)
    $expected.Add([pscustomobject]@{ Rel = $rel; Src = $_.FullName })
}
# the compiled DLL/PDB live under bin
Get-ChildItem (Join-Path $Repo 'bin\Win64_Shipping_Client') -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -in '.dll', '.pdb' } | ForEach-Object {
        $expected.Add([pscustomobject]@{ Rel = 'bin\Win64_Shipping_Client\' + $_.Name; Src = $_.FullName })
    }

Write-Output ('expected files: ' + $expected.Count + '   dest: ' + $Dest)
Write-Output '--- [1] MISSING in deploy dir ---'
$missing = 0
foreach ($e in $expected) {
    if (-not (Test-Path (Join-Path $Dest $e.Rel))) { Write-Output ('  MISSING  ' + $e.Rel); $missing++ }
}
if ($missing -eq 0) { Write-Output '  (none)' }

Write-Output '--- [2] CONTENT DIFFERS (repo vs deployed) ---'
$diff = 0
foreach ($e in $expected) {
    $d = Join-Path $Dest $e.Rel
    if (-not (Test-Path $d)) { continue }
    if ((Get-Hash $e.Src) -ne (Get-Hash $d)) { Write-Output ('  DIFF     ' + $e.Rel); $diff++ }
}
if ($diff -eq 0) { Write-Output '  (none)' }

Write-Output '--- [3] EXTRA files in deploy dir (not in repo) ---'
$extra = 0
# 2026-10-01 修复（交叉审核报告 §七「_audit_deploy 有目录盲区」）：
# 原先只遍历 GUI / ModuleData / bin 三个子目录 ⇒ 部署模块**根目录**下的整棵 src\、
# .csproj、.editorconfig、探针与校验脚本**永远检不到**。改为**遍历整棵部署目录**。
Get-ChildItem $Dest -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($Dest.Length + 1)
    if (-not ($expected | Where-Object { $_.Rel -eq $rel })) { Write-Output ('  EXTRA    ' + $rel); $extra++ }
}
if ($extra -eq 0) { Write-Output '  (none)' }
