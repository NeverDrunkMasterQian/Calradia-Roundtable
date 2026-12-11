# audit-docs.ps1 -- 6th gate (2026-10-02): documentation references must resolve.
#
# WHY (evidence): 2026-10-02 the docs tree was reorganised into core/design/reviews/archive and TWO
# rounds of stale references were found BY HAND:
#   - `docs/变更案-v1.x.md` had been missing the `archive/` prefix for weeks (the files had already
#     been moved, the references never were) -- nothing failed, the links just pointed nowhere;
#   - after merging the two blueprint files, every `docs/core/蓝图-详版.md` reference became stale.
# Manual greps do not scale, so this gate fails instead.
#
# Checks:
#   [A] every *.md reference inside markdown (link target / code span / bare path) resolves
#   [B] retired document names (renamed / merged / deleted) must not be referenced any more
#   [C] docs/ top level must be exactly the four zones + README.md
#   [D] anchors -- INFO ONLY (GitHub slugs are lossy for CJK; never fails the build)
#
# Usage: pwsh -File tools/audit/audit-docs.ps1 [-Repo <path to StrategicCouncil>]
# ASCII-only source on purpose: PowerShell 5.1 reads a BOM-less file as ANSI, so any non-ASCII
# literal here (or in the marker patterns of the other gates) would be silently mis-decoded.
param([string]$Repo)
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path }
if (-not (Test-Path $Repo)) { Write-Output ('  ERROR: repo not found: ' + $Repo); exit 2 }
$ErrorActionPreference = 'Stop'

$root     = Split-Path $Repo -Parent
$docsRoot = Join-Path $root 'docs'
$zones    = @('core', 'design', 'reviews', 'archive')

# Documents that no longer exist under their old name. Referencing them = stale link.
$retired = @('蓝图-详版.md', 'bannerlord-gauntlet-ui.zip')

# Documents that are allowed to name a retired document, because describing the merge/cleanup IS
# their job (keep this list explicit -- do not add files here to silence a real stale reference).
$retiredAllowed = @('docs/README.md', 'docs/core/蓝图.md')

# ---- scan set ----------------------------------------------------------------
$allMd = @(Get-ChildItem $root -Recurse -File -Filter *.md -ErrorAction SilentlyContinue | Where-Object {
    # 2026-12-11 修：分隔符必须跨平台（`[\\/]`）——原先只写 `\\`，Linux CI 上 `^docs\\archive\\` 不匹配，
    # 把冻结的 docs/archive/ 也扫进来，34 条历史旧引用被误报为 unresolved（本地 Windows 反而 PASS）。
    $_.FullName.Substring($root.Length + 1) -notmatch '^(bin|obj|\.git|release|dist|node_modules)[\\/]'
})
# archive/ is frozen history: its own references are never rewritten, so never audited either.
$mdFiles = @($allMd | Where-Object {
    $_.FullName.Substring($root.Length + 1) -notmatch '^docs[\\/]archive[\\/]'
})

# ---- collect references ------------------------------------------------------
$refs = New-Object 'System.Collections.Generic.List[object]'
foreach ($f in $mdFiles) {
    $rel = $f.FullName.Substring($root.Length + 1)
    $lines = [IO.File]::ReadAllLines($f.FullName, [Text.Encoding]::UTF8)
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $ln = $lines[$i]
        $found = New-Object 'System.Collections.Generic.List[string]'
        foreach ($rx in @(
                '\[[^\]]*\]\(([^)\s]+?\.md)(?:#[^)]*)?\)',       # [text](path.md#anchor)
                '`([^`\s]+?\.md)`',                                # `path.md`
                '(?:^|[\s(])(?:docs[\\/])[^\s`)\]]+?\.md'          # bare docs/...md
            )) {
            foreach ($mm in [regex]::Matches($ln, $rx)) {
                $v = $mm.Groups[1].Value
                if (-not $v) { $v = $mm.Value.TrimStart(' ', '(') }
                if ($v -and -not $found.Contains($v)) { $found.Add($v) }
            }
        }
        foreach ($v in $found) { $refs.Add([pscustomobject]@{ File = $rel; Line = $i + 1; Raw = $v }) }
    }
}

# ---- [A] resolution ----------------------------------------------------------
# Two severities, on purpose:
#   - PATHFUL references (contain a slash: `docs/core/代码规范.md`, `../x.md`) are resolved STRICTLY
#     against repo root / the referring file's dir / docs root. This is what catches the real bug
#     found on 2026-10-02: `docs/变更案-v1.5.0.md` -- the file had long been moved to
#     `docs/archive/`, the reference never was, and nothing failed.
#   - BARE file names (`代码审查报告-2026-10-01.md` mentioned in prose) are looked up by NAME
#     anywhere in the tree, archived documents included: they carry no path claim, so a hit
#     anywhere is enough. Keeps the gate free of false positives while still failing on a document
#     that no longer exists at all.
Write-Output '--- [A] unresolved *.md references ---'
$nameIndex = @{}
foreach ($f in $allMd) { $nameIndex[$f.Name] = $true }
$unresolved = 0
foreach ($r in $refs) {
    $raw = $r.Raw.Trim()
    # skip URLs; skip prose shorthand and placeholders (ranges `a~b`, globs `a/*.md`, `YYYY-MM-DD`, `<x>`)
    if ($raw -match '^(https?:|mailto:)' -or $raw -match '[<>{}~*?]' -or $raw -match 'YYYY') { continue }
    $c = $raw.Replace('\', '/') -replace '^\./', ''
    if ($c -match '^[-/]' -or $c -notmatch '\.md$') { continue }      # prose fragment, not a path
    if ($retired -contains (Split-Path $c -Leaf)) {
        if ($retiredAllowed -contains ($r.File.Replace('\', '/'))) { continue }
    }
    if ($c -match '/') {
        $hay = @(
            (Join-Path $root $c),
            (Join-Path (Join-Path $root (Split-Path $r.File -Parent)) $c),
            (Join-Path $docsRoot $c)
        )
        $ok = $false
        foreach ($h in $hay) {
            try { if (Test-Path -LiteralPath $h) { $ok = $true; break } } catch { }
        }
    } else {
        $ok = $nameIndex.ContainsKey($c)
    }
    if (-not $ok) {
        Write-Output ("  UNRESOLVED  {0}:{1}  ->  {2}" -f $r.File, $r.Line, $raw)
        $unresolved++
    }
}
if ($unresolved -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [B] retired names -------------------------------------------------------
Write-Output '--- [B] references to retired document names ---'
$retiredHits = 0
foreach ($r in $refs) {
    foreach ($n in $retired) {
        if ($r.Raw -like ('*' + $n + '*')) {
            if ($retiredAllowed -contains ($r.File.Replace('\', '/'))) { continue }
            Write-Output ("  RETIRED     {0}:{1}  ->  {2}" -f $r.File, $r.Line, $r.Raw)
            $retiredHits++
        }
    }
}
if ($retiredHits -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [C] docs/ tree shape ----------------------------------------------------
Write-Output '--- [C] docs/ top level (expect README.md + core/ design/ reviews/ archive/) ---'
$badTop = 0
if (Test-Path $docsRoot) {
    foreach ($e in Get-ChildItem $docsRoot -Force) {
        $nm = $e.Name
        if (-not (($zones -contains $nm) -or ($nm -eq 'README.md'))) {
            Write-Output ('  UNEXPECTED  ' + $nm)
            $badTop++
        }
    }
}
if ($badTop -eq 0) { Write-Output '  (none)' }
Write-Output ''

# ---- [D] anchors (info only) -------------------------------------------------
Write-Output '--- [D] anchors (info only -- never fails) ---'
$anchorRefs = 0
foreach ($f in $mdFiles) {
    $t = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
    $anchorRefs += @([regex]::Matches($t, '\]\([^)\s]+\.md#[^)]+\)')).Count
}
Write-Output ("  anchors referenced: {0} (not validated: GitHub slugs are lossy for CJK headings)" -f $anchorRefs)
Write-Output ''

Write-Output ("SUMMARY: unresolved={0}  retired={1}  badTop={2}  anchorsInfo={3}  scanned={4}" -f $unresolved, $retiredHits, $badTop, $anchorRefs, $mdFiles.Count)
if ($unresolved -eq 0 -and $retiredHits -eq 0 -and $badTop -eq 0) {
    Write-Output 'RESULT: PASS'
    exit 0
} else {
    Write-Output 'RESULT: FAIL (see sections above)'
    exit 1
}
