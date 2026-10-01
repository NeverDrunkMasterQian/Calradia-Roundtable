# Canonical copy (committed, used by CI). Ported from _audit_keys.ps1 on 2026-10-02; see tools/audit/README.md.
param([string]$Repo)
if (-not $Repo) { $Repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\StrategicCouncil')).Path } if (-not (Test-Path $Repo)) { Write-Output ('  ERROR: repo not found: ' + $Repo); exit 2 }
$ErrorActionPreference = 'Stop'

$en  = Join-Path $Repo 'ModuleData\Languages\EN\crt_strings.xml'
$cn  = Join-Path $Repo 'ModuleData\Languages\CNs\crt_strings.xml'
$loc = @(Get-ChildItem (Join-Path $Repo 'src\Core') -Filter 'Localizer*.cs' | ForEach-Object { $_.FullName })   # Localizer split into partials (2026-10-02): read them all
$src = Join-Path $Repo 'src'

function Get-XmlIds([string]$f) {
    $t = [IO.File]::ReadAllText($f)
    @([regex]::Matches($t, '<string id="([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
}

$enIds = Get-XmlIds $en
$cnIds = Get-XmlIds $cn

$refs = New-Object 'System.Collections.Generic.HashSet[string]'
Get-ChildItem $src -Recurse -Filter *.cs | ForEach-Object {
    $t = [IO.File]::ReadAllText($_.FullName)
    [regex]::Matches($t, '\{=(crt_[A-Za-z0-9_]+)\}') | ForEach-Object { [void]$refs.Add($_.Groups[1].Value) }
}
$refArr = @($refs | Sort-Object)

Write-Output ('XML keys  EN=' + $enIds.Count + '  CNs=' + $cnIds.Count + '  referenced-unique=' + $refArr.Count)

Write-Output '--- [A] referenced in .cs but MISSING in EN xml ---'
@($refArr | Where-Object { $enIds -notcontains $_ }) | ForEach-Object { '  ' + $_ }
Write-Output '--- [B] referenced in .cs but MISSING in CNs xml ---'
@($refArr | Where-Object { $cnIds -notcontains $_ }) | ForEach-Object { '  ' + $_ }
Write-Output '--- [C] defined in EN xml but NOT referenced (dead) ---'
@($enIds | Where-Object { $refArr -notcontains $_ }) | ForEach-Object { '  ' + $_ }
Write-Output '--- [D] EN vs CNs key diff ---'
@(Compare-Object $enIds $cnIds) | ForEach-Object { '  ' + $_.SideIndicator + ' ' + $_.InputObject }

$t = (@($loc | ForEach-Object { [IO.File]::ReadAllText($_, [Text.Encoding]::UTF8) }) -join [char]10)
$zhStart = $t.IndexOf('Dictionary<string, string> Zh')
$enStart = $t.IndexOf('Dictionary<string, string> En')
$zhKeys = @([regex]::Matches($t.Substring($zhStart, $enStart - $zhStart), '\["([^"]+)"\]\s*=') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$enKeys = @([regex]::Matches($t.Substring($enStart), '\["([^"]+)"\]\s*=') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
Write-Output ('Localizer  Zh=' + $zhKeys.Count + '  En=' + $enKeys.Count)
Write-Output '--- [E] Localizer Zh vs En diff ---'
@(Compare-Object $zhKeys $enKeys) | ForEach-Object { '  ' + $_.SideIndicator + ' ' + $_.InputObject }

$used = New-Object 'System.Collections.Generic.HashSet[string]'
Get-ChildItem $src -Recurse -Filter *.cs | ForEach-Object {
    $x = [IO.File]::ReadAllText($_.FullName)
    [regex]::Matches($x, 'GetIn\(\s*(?:true|false)\s*,\s*"([^"]+)"') | ForEach-Object { [void]$used.Add($_.Groups[1].Value) }
    [regex]::Matches($x, 'Localizer\.Get\(\s*"([^"]+)"') | ForEach-Object { [void]$used.Add($_.Groups[1].Value) }
}
$usedArr = @($used | Sort-Object)
Write-Output '--- [F] keys passed to Localizer.Get/GetIn but NOT defined in Zh dict ---'
@($usedArr | Where-Object { $zhKeys -notcontains $_ }) | ForEach-Object { '  ' + $_ }
Write-Output '--- [G] Localizer keys defined but never referenced by literal ---'
@($zhKeys | Where-Object { $usedArr -notcontains $_ }) | ForEach-Object { '  ' + $_ }
