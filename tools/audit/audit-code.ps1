# Canonical copy (committed, used by CI). Ported from _audit_code.ps1 on 2026-10-02; see tools/audit/README.md.
# _audit_code.ps1 -- mechanical code audit (2026-09-29, "full audit" after the 6 promotions).
#
# Pure ASCII by design (PowerShell 5.1 reads BOM-less files as ANSI -> Chinese in this file would mojibake).
#
# Checks (all text/heuristic based; the compiler is the authority for syntax/type errors, not this):
#   [A] private members (consts / fields / methods) whose name appears exactly once in the whole
#       source tree -- i.e. only at their own declaration => dead code.
#   [B] [SaveableProperty] members whose name appears exactly once => a persisted field nobody
#       reads or writes (dead save weight) -- EXCEPT the ones the snapshot layer sets via object
#       initializer / direct assignment (that counts as a reference, so those never show up here).
#   [C] public/private static members referenced ONLY inside their own file => orphan candidate
#       (the V1 leftovers live in this bucket; a human decides, per the 2026-09-29 agreement).
#   [D] leftover markers (TODO / FIXME / XXX / HACK and the Chinese 临时/暂时/先这样/待办).
#   [E] empty catch blocks `catch { }` / `catch { /* */ }` -- inventory only (some are deliberate).
#   [F] Localizer keys defined but never referenced by literal (whitelists the dynamically built
#       `attitude_*` family, which is composed at runtime and therefore always looks "dead").
#
# Usage:  .\_audit_code.ps1 -Repo <project dir containing \src>

param(
    [string]$Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path
)

$ErrorActionPreference = 'Stop'
$src = Join-Path $Repo 'src'
if (-not (Test-Path $src)) { $src = $Repo }

$files = Get-ChildItem -LiteralPath $src -Recurse -File -Include *.cs | Sort-Object FullName
$texts = @{}
foreach ($f in $files) { $texts[$f.FullName] = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8) }
$all = ($texts.Values -join "`n")

function Count-Word([string]$name) {
    if ([string]::IsNullOrEmpty($name)) { return 0 }
    return ([regex]::Matches($all, ('\b' + [regex]::Escape($name) + '\b'))).Count
}
function Count-WordIn([string]$text, [string]$name) {
    if ([string]::IsNullOrEmpty($name)) { return 0 }
    return ([regex]::Matches($text, ('\b' + [regex]::Escape($name) + '\b'))).Count
}

$nFile = 0; $nLine = 0
foreach ($f in $files) { $nFile++; $nLine += ($texts[$f.FullName] -split "`n").Count }
Write-Output ("scanned: {0} files / {1} lines" -f $nFile, $nLine)
Write-Output ''

# ---- [A] dead private members -------------------------------------------------
Write-Output '--- [A] private members with no reference other than their own declaration ---'
$deadA = 0
foreach ($f in $files) {
    $lines = [System.IO.File]::ReadAllLines($f.FullName, [System.Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $l = $lines[$i]
        if ($l -notmatch '^\s*private\s') { continue }
        if ($l -match '^\s*private\s+const\s+[\w<>\[\],\.\?]+\s+(\w+)\s*=') { $name = $Matches[1] }
        elseif ($l -match '^\s*private\s+(?:static\s+)?(?:readonly\s+)?[\w<>\[\],\.\?]+\s+(\w+)\s*(?:=|;)') { $name = $Matches[1] }
        elseif ($l -match '^\s*private\s+(?:static\s+)?[\w<>\[\],\.\?]+\s+(\w+)\s*\(') { $name = $Matches[1] }
        else { continue }
        if ((Count-Word $name) -le 1) {
            Write-Output ("  UNUSED  {0}:{1}  {2}" -f $f.Name, ($i + 1), $name)
            $deadA++
        }
    }
}
if ($deadA -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [B] dead saveable members ------------------------------------------------
Write-Output '--- [B] [SaveableProperty] members with no reference other than their own declaration ---'
$deadB = 0
foreach ($f in $files) {
    $lines = [System.IO.File]::ReadAllLines($f.FullName, [System.Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -notmatch '\[Saveable(Property|Field)\(') { continue }
        if ($lines[$i] -match '\b(\w+)\s*\{\s*get;\s*set;\s*\}') { $name = $Matches[1] }
        elseif ($lines[$i] -match '\b(\w+)\s*;') { $name = $Matches[1] }
        else { continue }
        if ((Count-Word $name) -le 1) {
            Write-Output ("  DEAD-SAVE  {0}:{1}  {2}" -f $f.Name, ($i + 1), $name)
            $deadB++
        }
    }
}
if ($deadB -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [C] true orphans: any member (any visibility) named exactly once in the whole tree -------
# (The 1st version asked "referenced only inside its own file", which flags every ordinary private
#  helper -- 58 lines of noise on 2026-09-29. A real orphan is: declaration only, nowhere else.)
Write-Output '--- [C] members declared but referenced NOWHERE else (true orphans) ---'
$deadC = 0
foreach ($f in $files) {
    $lines = [System.IO.File]::ReadAllLines($f.FullName, [System.Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $l = $lines[$i]
        if ($l -notmatch '^\s*(?:public|internal|private|protected)\s+(?:static\s+)?[\w<>\[\],\.\?]+\s+(\w+)\s*\(') { continue }
        $name = $Matches[1]
        if ($name -in @('get', 'set', 'add', 'remove')) { continue }
        if ((Count-Word $name) -le 1) {
            Write-Output ("  ORPHAN  {0}:{1}  {2}" -f $f.Name, ($i + 1), $name)
            $deadC++
        }
    }
}
if ($deadC -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [D] leftover markers -----------------------------------------------------
Write-Output '--- [D] leftover markers (TODO/FIXME/XXX/HACK/临时/暂时/先这样/待办) ---'
$mark = 0
foreach ($f in $files) {
    $lines = [System.IO.File]::ReadAllLines($f.FullName, [System.Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '\b(TODO|FIXME|XXX|HACK)\b|临时|暂时|先这样|待办') {
            Write-Output ("  MARKER  {0}:{1}  {2}" -f $f.Name, ($i + 1), $lines[$i].Trim().Substring(0, [Math]::Min(88, $lines[$i].Trim().Length)))
            $mark++
        }
    }
}
if ($mark -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [E] empty-ish catch blocks ----------------------------------------------
Write-Output '--- [E] catch blocks that swallow silently (inventory) ---'
$swallow = 0
foreach ($f in $files) {
    $lines = [System.IO.File]::ReadAllLines($f.FullName, [System.Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match 'catch\s*(\([^)]*\))?\s*\{\s*(/\*.*\*/)?\s*\}') {
            Write-Output ("  SILENT  {0}:{1}  {2}" -f $f.Name, ($i + 1), $lines[$i].Trim().Substring(0, [Math]::Min(88, $lines[$i].Trim().Length)))
            $swallow++
        }
    }
}
if ($swallow -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [F] Localizer keys never referenced by literal ---------------------------
Write-Output '--- [F] Localizer keys never referenced by literal (attitude_* whitelisted: built at runtime) ---'
# 2026-10-01（交叉审核报告 §七 缺口 3）：**死键语料必须排除 Localizer.cs 自己**，并覆盖模块 XML/TXT。
# 旧判据用 `Count-Word`（全仓 .cs 的字面量计数、含 Localizer.cs）——而 Localizer 有 Zh/En **两份**字典
# ⇒ 每个键至少出现 2 次 ⇒ `-le 1` **结构性永不成立**（实测输出 (none)），35 个真死键全部漏掉。
$deadCorpus = (($texts.Keys | Where-Object { $_ -notmatch '[\\/]Localizer[^\\/]*\.cs$' } |
    ForEach-Object { $texts[$_] }) -join "`n")
$xmlRoot = Split-Path -Parent $src
if (Test-Path $xmlRoot) {
    Get-ChildItem $xmlRoot -Recurse -File -Include *.xml, *.txt -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -notmatch '\\bin\\|\\obj\\|\\release\\' } |
        ForEach-Object { $deadCorpus += [System.IO.File]::ReadAllText($_.FullName, [System.Text.Encoding]::UTF8) }
}
$locFiles = @(Get-ChildItem (Join-Path $src 'Core') -Filter 'Localizer*.cs' -ErrorAction SilentlyContinue)   # partial split
$deadF = 0
if ($locFiles.Count -gt 0) {
    $lines = @($locFiles | ForEach-Object { [System.IO.File]::ReadAllLines($_.FullName, [System.Text.Encoding]::UTF8) })
    $inZh = $false
    foreach ($line in $lines) {
        if ($line -match '^\s*(private|public|internal)?.*Dictionary<string,\s*string>\s+\w*[Zz]h') { $inZh = $true; continue }
        if ($inZh -and $line -match '^\s*\};') { $inZh = $false; continue }
        if (-not $inZh) { continue }
        if ($line -match '^\s*\["([\w\.]+)"\]\s*=') {
            $k = $Matches[1]
            if ($k -like 'attitude_*') { continue }
            if ($deadCorpus.IndexOf($k, [StringComparison]::Ordinal) -lt 0) { Write-Output ("  DEAD-KEY  {0}" -f $k); $deadF++ }
        }
    }
}
if ($deadF -eq 0) { Write-Output '  (none)' }
Write-Output ''

Write-Output ("SUMMARY: dead-private={0}  dead-save={1}  orphan={2}  markers={3}  silent-catch={4}  dead-key={5}" -f $deadA, $deadB, $deadC, $mark, $swallow, $deadF)
