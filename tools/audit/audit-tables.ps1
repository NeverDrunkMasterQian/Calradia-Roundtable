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

# ---- [F]-[I] (added 2026-10-02) ------------------------------------------------
# WHY: same failure class as [A]-[E] -- hand-edited numbers that drift silently. Two more tables
# are hand-edited and were previously checked only at RUNTIME (Found() logs "skill table budget
# mismatch" only AFTER a clan already exists), and every MCM fallback (`Instance?.X ?? N`) can
# silently diverge from the declared default in RoundtableSettings.cs -- the fallback wins whenever
# MCM is not ready, and MCM re-applies its own default on load. Both are pure data: assert them here.
#
#   [F] ClanFoundationEngine.Npc.cs: CombatTable -> 4 profiles x 8 skills, each sum == CombatBudget
#   [G]                              CivilTable  -> 3 profiles x 10 skills, each sum == CivilBudget
#   [H] the two tables are disjoint and together cover the 18 vanilla skills (no skill in both)
#   [I] `... Instance?.Prop ?? N`  ==>  N equals the declared default of Prop (numeric props only)
#   [J] (2026-10-02) trait pool = 3 positive + 2 negative, entries distinct, magnitude >= 1
#   [L] (2026-10-02) rhythm day-counts (defence / found-rate / leave / motion) are defined exactly once
#   [M] (2026-10-02) favour-ledger window & faction-distance thresholds: one definition, sane range, close < hostile

function Get-ConstInt([string]$text, [string]$name) {
    $m = [regex]::Match($text, 'const\s+(?:int|float)\s+' + $name + '\s*=\s*([\d.]+)f?')
    if ($m.Success) { return [double]$m.Groups[1].Value }
    return $null
}

function Get-NpcTable([string]$text, [string]$signature) {
    # returns @{ profile = @{ skill = value } }; the switch default lands under the key 'default'
    $start = $text.IndexOf($signature)
    if ($start -lt 0) { return $null }
    $rest = $text.Substring($start)
    $next = [regex]::Match($rest.Substring(10), '(?m)^\s*(public|private|internal)\s')
    $body = $rest
    if ($next.Success) { $body = $rest.Substring(0, $next.Index + 10) }
    $out = @{}
    $cur = $null
    foreach ($line in ($body -split "`n")) {
        $mc = [regex]::Match($line, 'case\s+(?:CombatProfile|CivilProfile)\.(\w+)')
        if ($mc.Success) { $cur = $mc.Groups[1].Value; $out[$cur] = @{}; continue }
        if ($line -match '^\s*default\s*:') { $cur = 'default'; $out[$cur] = @{}; continue }
        foreach ($m in [regex]::Matches($line, 't\[DefaultSkills\.(\w+)\]\s*=\s*(\d+)')) {
            if ($cur) { $out[$cur][$m.Groups[1].Value] = [int]$m.Groups[2].Value }
        }
    }
    return $out
}

function Test-NpcTable([string]$label, $profiles, $budget, [int]$wantSkills) {
    if ($null -eq $profiles) { Fail ($label + ': table not found (renamed?)'); return }
    if ($null -eq $budget) { Fail ($label + ': budget constant not found (renamed?)'); return }
    foreach ($p in ($profiles.Keys | Sort-Object)) {
        $sum = 0
        foreach ($k in $profiles[$p].Keys) { $sum += $profiles[$p][$k] }
        if ($profiles[$p].Count -ne $wantSkills) {
            Fail ($label + '(' + $p + '): ' + $profiles[$p].Count + ' skills (expected ' + $wantSkills + ')')
        }
        if ($sum -ne $budget) {
            Fail ($label + '(' + $p + '): sum ' + $sum + ' (expected ' + $budget + ' -- table edited without the budget?)')
        }
    }
    if (-not $profiles.ContainsKey('default')) { Fail ($label + ': no default case (the last profile must be the fallback)') }
    Write-Output ('  OK    ' + $label + ': ' + $profiles.Count + ' profiles, every sum == ' + $budget)
}

$script:npcProfiles = 0
$script:fallbackChecked = 0
$script:npcFile = Join-Path $Repo 'src\Core\ClanFoundationEngine.Npc.cs'
Write-Output ''
Write-Output '--- [F][G] clan-foundation NPC skill tables sum to their budgets ---'
if (Test-Path $script:npcFile) {
    $npcText = [IO.File]::ReadAllText($script:npcFile, [Text.Encoding]::UTF8)
    $combat = Get-NpcTable $npcText 'CombatTable(CombatProfile profile)'
    $civil = Get-NpcTable $npcText 'CivilTable(CivilProfile profile)'
    Test-NpcTable 'CombatTable' $combat (Get-ConstInt $npcText 'CombatBudget') 8
    Test-NpcTable 'CivilTable' $civil (Get-ConstInt $npcText 'CivilBudget') 10
    if ($combat) { $script:npcProfiles += $combat.Count }
    if ($civil) { $script:npcProfiles += $civil.Count }

    function Get-TableSkillSet($table) {
    # skill names used anywhere in one table (profiles of the same table repeat the same 8/10 skills)
    $s = @{}
    if ($null -ne $table) {
        foreach ($p in $table.Keys) { foreach ($k in $table[$p].Keys) { $s[$k] = $true } }
    }
    return ,@($s.Keys)
}
# ---- [H] disjoint + full coverage ------------------------------------------
    Write-Output ''
    Write-Output '--- [H] the two tables are disjoint and cover all 18 vanilla skills ---'
    $setA = @{}
    $setB = @{}
    foreach ($k in (Get-TableSkillSet $combat)) { $setA[$k] = $true }
    foreach ($k in (Get-TableSkillSet $civil)) { $setB[$k] = $true }
    $both = @($setA.Keys | Where-Object { $setB.ContainsKey($_) })
    if ($both.Count -gt 0) { Fail ('a skill appears in BOTH tables: ' + ($both -join ', ')) }
    $union = @{}
    foreach ($k in $setA.Keys) { $union[$k] = $true }
    foreach ($k in $setB.Keys) { $union[$k] = $true }
    if ($union.Count -ne 18) { Fail ('combat + civil cover ' + $union.Count + ' skills (expected the 18 vanilla ones)') }
    if ($both.Count -eq 0 -and $union.Count -eq 18) { Write-Output '  OK    disjoint, union = 18 skills' }
} else {
    Fail ('NPC table source not found: ' + $script:npcFile)
}

# ---- [I] MCM fallback drift ----------------------------------------------------
Write-Output ''
Write-Output '--- [I] MCM fallbacks (Instance?.X ?? N) match the declared defaults ---'
$settingsFile = Join-Path $Repo 'src\Core\Settings\RoundtableSettings.cs'
if (Test-Path $settingsFile) {
    $setText = [IO.File]::ReadAllText($settingsFile, [Text.Encoding]::UTF8)
    $defaults = @{}
    foreach ($m in [regex]::Matches($setText, 'public\s+(?:int|float|double|bool)\s+(\w+)\s*\{[^}]*\}\s*=\s*([\w.]+)\s*;')) {
        $defaults[$m.Groups[1].Value] = $m.Groups[2].Value
    }
    $checked = 0
    $skipped = 0
    foreach ($srcF in (Get-ChildItem (Join-Path $Repo 'src') -Recurse -File -Filter *.cs)) {
        $srcT = [IO.File]::ReadAllText($srcF.FullName, [Text.Encoding]::UTF8)
        foreach ($m in [regex]::Matches($srcT, 'Instance\?\.(\w+)\s*\?\?\s*(-?\d+(?:\.\d+)?)f?')) {
            $prop = $m.Groups[1].Value
            if (-not $defaults.ContainsKey($prop)) { $skipped++; continue }
            $raw = $defaults[$prop]
            if ($raw -eq 'true' -or $raw -eq 'false') { $skipped++; continue }
            $num = 0.0
            if (-not [double]::TryParse($raw, [ref]$num)) { $skipped++; continue }
            $checked++
            if ($num -ne [double]$m.Groups[2].Value) {
                Fail ('fallback drift: ' + $prop + ' ?? ' + $m.Groups[2].Value + ' but the declared default is ' + $raw + '  (' + $srcF.Name + ')')
            }
        }
    }
    $script:fallbackChecked = $checked
    Write-Output ('  OK    ' + $checked + ' numeric fallbacks match declared defaults (' + $skipped + ' non-numeric/undeclared skipped)')
} else {
    Fail ('settings source not found: ' + $settingsFile)
}

# ---- [J] trait pool: "3 positive / 2 negative" ---------------------------------
# WHY: every custom NPC gets `FounderPositiveTraitCount` positive traits and the REST of the pool
# negative (FounderTraitPool order is also the combo-signature order, so it must stay stable). The
# numbers are hand-written and the failure is silent: a 6th trait in the pool would silently become a
# THIRD negative (changing every NPC's personality), and a duplicated entry would double-count.
#   [J] pool entries == FounderPositiveTraitCount + 2  (the "3 positive / 2 negative" rule)
#       FounderPositiveTraitCount == 3 (the declared rule) | pool entries distinct | magnitude >= 1
Write-Output ''
Write-Output '--- [J] custom-NPC trait pool: 3 positive / 2 negative ---'
if (Test-Path $script:npcFile) {
    $poolMatch = [regex]::Match($npcText, 'TraitObject\[\]\s+FounderTraitPool\s*=\s*\{(.*?)\}\s*;', 'Singleline')
    if (-not $poolMatch.Success) {
        Fail 'FounderTraitPool not found (renamed?)'
    } else {
        $traits = @([regex]::Matches($poolMatch.Groups[1].Value, 'DefaultTraits\.(\w+)') | ForEach-Object { $_.Groups[1].Value })
        $posCount = Get-ConstInt $npcText 'FounderPositiveTraitCount'
        $magnitude = Get-ConstInt $npcText 'FounderTraitMagnitude'
        $distinct = @($traits | Sort-Object -Unique).Count
        if ($posCount -ne 3) { Fail ('FounderPositiveTraitCount = ' + $posCount + ' (the declared rule is 3 positive / 2 negative)') }
        if ($traits.Count -ne $posCount + 2) {
            Fail ('trait pool has ' + $traits.Count + ' entries but ' + $posCount + ' positive + 2 negative = ' + ($posCount + 2) + ' (a new trait silently becomes another NEGATIVE)')
        }
        if ($distinct -ne $traits.Count) { Fail ('trait pool has duplicate entries (' + ($traits -join ', ') + ')') }
        if ($null -eq $magnitude -or $magnitude -lt 1) { Fail ('FounderTraitMagnitude = ' + $magnitude + ' (expected >= 1)') }
        Write-Output ('  OK    pool = ' + $traits.Count + ' traits [' + ($traits -join ', ') + '] = ' + $posCount + ' positive + 2 negative, magnitude ' + $magnitude)
    }
}

# ---- [L] rhythm constants: one definition each --------------------------------
# WHY: the interesting day-counts (defence re-ask / found rate limit / leave protection / motion
# delay+expiry) are the ones the player feels, and the 2026-10-02 review found exactly this failure
# mode: a SECOND clock for the same behaviour (re-ask had its own cadence next to the create-side
# cooldown). One definition per constant is what keeps review from having to hunt for the other copy.
Write-Output ''
Write-Output '--- [L] rhythm constants are defined exactly once ---'
$rhythm = @('DefenseCooldownDays', 'FoundRateLimitDays', 'LeaveProtectionDays', 'MotionApprovalDelayDays', 'MotionExpiryDays')
$srcAll = @{}
foreach ($f2 in (Get-ChildItem (Join-Path $Repo 'src') -Recurse -File -Filter *.cs)) {
    $srcAll[$f2.Name] = [IO.File]::ReadAllText($f2.FullName, [Text.Encoding]::UTF8)
}
foreach ($name in $rhythm) {
    $defs = @()
    $uses = 0
    foreach ($k in $srcAll.Keys) {
        $d = [regex]::Matches($srcAll[$k], 'const\s+int\s+' + $name + '\s*=\s*(\d+)')
        foreach ($m in $d) { $defs += ($k + ' = ' + $m.Groups[1].Value) }
        $uses += [regex]::Matches($srcAll[$k], '\b' + $name + '\b').Count
    }
    if ($defs.Count -eq 0) { Fail ($name + ': no `const int` definition found') }
    elseif ($defs.Count -gt 1) { Fail ($name + ': defined ' + $defs.Count + ' times (' + ($defs -join ' | ') + ') -- a second clock will drift') }
    else { Write-Output ('  OK    ' + $defs[0] + '   (' + ($uses - 1) + ' use(s))') }
}
# ---- [M] favour ledgers & faction distance (added 2026-10-02) -------------------
# WHY: the two change proposals (私盟与派系 / 王恩与赐婚) put the SAME numbers at the centre of the new
# gameplay: the ledger window (720 in-game days) and the faction-distance thresholds (hostile / close).
# They are hand-written constants that several mechanisms will read (defence, contest, faction stance),
# and the 2026-10-02 review established this failure mode twice already (a second clock for the same
# behaviour; a fallback drifting from its declared default). So: one definition each, plus a sanity range
# and the ordering invariant (close < hostile).
#
#   [M] FavorWindowDays / MaxRecordsPerLedger / HostileDistance / CloseDistance: defined exactly once,
#       inside their sane range, and close < hostile.
#       (2026-10-06: MaxRecordsPerClan -> MaxRecordsPerLedger -- the constant caps the WHOLE ledger list,
#        not a per-clan count; the old name stated semantics the implementation never had.)
Write-Output ''
Write-Output '--- [M] favour-ledger & faction-distance constants ---'
$favorConstants = @(
    @{ Name = 'FavorWindowDays';  File = 'src\Core\FavorLedger.cs';       Min = 30; Max = 7200 },
    @{ Name = 'MaxRecordsPerLedger'; File = 'src\Core\FavorLedger.cs';    Min = 20; Max = 5000 },
    # 撮合门槛（**2026-10-06 立**）：曾出现"注释写 −10、代码是 −30"的口径漂移（全量审核 P2-3）
    # ⇒ 纳入本门禁（单一数据源 ＋ 值域），防再次改一处漏一处。
    @{ Name = 'BrokerMinRelation'; File = 'src\Core\MatchmakingEngine.cs'; Min = -50; Max = 0 },
    # 大远征期限（**2026-10-06 用户拍板"删口径"**：**只有大远征有期限、其余档无期限**；值＝DaysPerYear(84)×本值）。
    # 纳入门禁的理由与 BrokerMinRelation 同：口径一旦拍板，就不允许"改一处漏一处"地漂回 42/84/168。
    @{ Name = 'GreatExpeditionMaxDurationYears'; File = 'src\Core\RoundtableEngine.cs'; Min = 1; Max = 10 },
    @{ Name = 'HostileDistance';  File = 'src\Core\FactionRelations.cs';  Min = 1;  Max = 6 },
    @{ Name = 'CloseDistance';    File = 'src\Core\FactionRelations.cs';  Min = 0;  Max = 5 },
    @{ Name = 'PactReliefBonus';                 File = 'src\Core\ReliefRelationLayer.cs'; Min = 1; Max = 3 },
    @{ Name = 'SameFactionReliefBonus';          File = 'src\Core\ReliefRelationLayer.cs'; Min = 1; Max = 3 },
    @{ Name = 'AllyRefusalRelationPenalty';      File = 'src\Core\ReliefRelationLayer.cs'; Min = 0; Max = 50 },
    @{ Name = 'SameFactionRefusalRelationPenalty'; File = 'src\Core\ReliefRelationLayer.cs'; Min = 0; Max = 50 },
    @{ Name = 'PushThroughDisloyaltyHard';     File = 'src\Core\FactionVote.cs'; Min = 2; Max = 3 },
    @{ Name = 'PushThroughDisloyaltyModerate'; File = 'src\Core\FactionVote.cs'; Min = 1; Max = 2 },
    @{ Name = 'PushThroughDisloyaltySoft';     File = 'src\Core\FactionVote.cs'; Min = 0; Max = 1 },
    @{ Name = 'RulerTierBand';                 File = 'src\Core\FactionVote.cs'; Min = 0; Max = 0.5 },
    @{ Name = 'WindowDays';               File = 'src\Core\PactTaint.cs'; Min = 600; Max = 900 },
    @{ Name = 'ThresholdBonus';           File = 'src\Core\PactTaint.cs'; Min = 1; Max = 50 },
    @{ Name = 'CostMultiplier';           File = 'src\Core\PactTaint.cs'; Min = 1; Max = 3 },
    @{ Name = 'DebtBreakThreshold';       File = 'src\Core\PactTaint.cs'; Min = 1; Max = 10 },
    @{ Name = 'AiBreakMinPactAgeDays';    File = 'src\Core\PactTaint.cs'; Min = 1; Max = 180 },
    @{ Name = 'PactCostFactor';            File = 'src\HarmonyPatches\ArmyPactCostPatch.cs'; Min = 0.1; Max = 1 },
    @{ Name = 'PardonInfluenceCost';       File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 2000 },
    @{ Name = 'PardonGoldPerDisloyalty';   File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 20000 },
    @{ Name = 'PardonRelationGain';        File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 50 },
    @{ Name = 'RewardGoldMin';             File = 'src\Core\GraceEngine.cs'; Min = 100; Max = 100000 },
    @{ Name = 'RewardGoldMax';             File = 'src\Core\GraceEngine.cs'; Min = 100; Max = 1000000 },
    @{ Name = 'RewardGoldRelationCap';     File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 50 },
    @{ Name = 'RewardGoldTier';            File = 'src\Core\GraceEngine.cs'; Min = 100; Max = 100000 },
    @{ Name = 'RoyalFavorPerGrace';        File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 5 },
    @{ Name = 'AdultAge';                  File = 'src\Core\MatchmakingEngine.cs'; Min = 14; Max = 25 },
    @{ Name = 'DowryRelationGain';         File = 'src\Core\MatchmakingEngine.cs'; Min = 0; Max = 50 },
    @{ Name = 'DowryRoyalFavor';           File = 'src\Core\MatchmakingEngine.cs'; Min = 0; Max = 5 },
    @{ Name = 'BrokerRelationGain';        File = 'src\Core\MatchmakingEngine.cs'; Min = 0; Max = 50 },
    @{ Name = 'BrokerRulerRelationGain';   File = 'src\Core\MatchmakingEngine.cs'; Min = 0; Max = 50 },
    @{ Name = 'BrokerRoyalFavor';          File = 'src\Core\MatchmakingEngine.cs'; Min = 0; Max = 5 },
    @{ Name = 'AutoMatchIntervalDays';     File = 'src\Core\MatchmakingEngine.cs'; Min = 1; Max = 365 },
    @{ Name = 'TierNearGap';               File = 'src\Core\MatchmakingEngine.cs'; Min = 0; Max = 3 },
    @{ Name = 'TierWideGap';               File = 'src\Core\MatchmakingEngine.cs'; Min = 1; Max = 6 },
    @{ Name = 'SeizeMinDisloyalty';   File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 10 },
    @{ Name = 'SeizeRelationPenalty';   File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 50 },
    @{ Name = 'SeizeDisloyaltyGain';    File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 10 },
    @{ Name = 'SeizeRoyalFavorMagnitude';  File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 5 },
    @{ Name = 'FineMinDisloyalty';        File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 10 },
    @{ Name = 'FineRatePercent';          File = 'src\Core\GraceEngine.cs'; Min = 25; Max = 25 },
    @{ Name = 'FineRelationPenalty';      File = 'src\Core\GraceEngine.cs'; Min = 10; Max = 10 },
    @{ Name = 'FineDisloyaltyGain';       File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 10 },
    @{ Name = 'FineRoyalFavorMagnitude';  File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 5 },
    @{ Name = 'GearMinDisloyalty';        File = 'src\Core\GraceEngine.cs'; Min = 3; Max = 3 },
    @{ Name = 'GearRelationPenalty';      File = 'src\Core\GraceEngine.cs'; Min = 8; Max = 8 },
    @{ Name = 'GearDisloyaltyGain';       File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 10 },
    @{ Name = 'GearRoyalFavorMagnitude';  File = 'src\Core\GraceEngine.cs'; Min = 0; Max = 5 },
    @{ Name = 'RewardFiefOwnMin';         File = 'src\Core\GraceEngine.cs'; Min = 3; Max = 3 },
    @{ Name = 'RewardFiefKeepMin';        File = 'src\Core\GraceEngine.cs'; Min = 2; Max = 2 },
    @{ Name = 'RewardFiefRelationGain';   File = 'src\Core\GraceEngine.cs'; Min = 20; Max = 20 },
    @{ Name = 'RewardFiefRoyalFavor';     File = 'src\Core\GraceEngine.cs'; Min = 2; Max = 2 },
    @{ Name = 'RewardItemRoyalFavor';     File = 'src\Core\GraceEngine.cs'; Min = 1; Max = 1 },
    @{ Name = 'ItemValuePerRelation';     File = 'src\Core\GraceEngine.cs'; Min = 100; Max = 100000 },
    @{ Name = 'Base';                  File = 'src\Core\MatchWillingness.cs'; Min = 0; Max = 50 },
    @{ Name = 'RelationDivisor';       File = 'src\Core\MatchWillingness.cs'; Min = 1; Max = 10 },
    @{ Name = 'RelationCap';           File = 'src\Core\MatchWillingness.cs'; Min = 0; Max = 50 },
    @{ Name = 'AgeBonus';              File = 'src\Core\MatchWillingness.cs'; Min = 0; Max = 30 },
    @{ Name = 'AgeGapLimit';           File = 'src\Core\MatchWillingness.cs'; Min = 0; Max = 20 },
    @{ Name = 'TierPenaltyPerStep';    File = 'src\Core\MatchWillingness.cs'; Min = 0; Max = 20 },
    @{ Name = 'RulerRelationDivisor';  File = 'src\Core\MatchWillingness.cs'; Min = 1; Max = 10 },
    @{ Name = 'RefusalRelationPenalty'; File = 'src\Core\MatchWillingness.cs'; Min = 2; Max = 2 },
    @{ Name = 'CheapFiefValue';        File = 'src\UI\FiefDismissUI.cs'; Min = 0; Max = 20000 },
    @{ Name = 'MaxYieldPriceRatio';    File = 'src\UI\FiefDismissUI.cs'; Min = 1; Max = 5 },
    @{ Name = 'MilStanceBoost';        File = 'src\Core\FactionVote.cs';  Min = 1; Max = 2 },
    @{ Name = 'MilStancePenalty';      File = 'src\Core\FactionVote.cs';  Min = 0.5; Max = 1 },
    @{ Name = 'AiDowryIntervalDays';  File = 'src\Core\MatchmakingEngine.cs'; Min = 720; Max = 720 },
    @{ Name = 'AiDowryUrgentAge';     File = 'src\Core\MatchmakingEngine.cs'; Min = 28; Max = 28 },
    @{ Name = 'AiDowryHardAge';       File = 'src\Core\MatchmakingEngine.cs'; Min = 30; Max = 30 },
    @{ Name = 'AiDowryMaxAge';        File = 'src\Core\MatchmakingEngine.cs'; Min = 40; Max = 40 }
)
$favorValues = @{}
foreach ($c in $favorConstants) {
    $defs = @()
    foreach ($k in $srcAll.Keys) {
        # 2026-10-06: allow a leading minus -- BrokerMinRelation is legitimately negative (-10);
        # the old class [\d.]+ silently reported "no definition found" for ANY negative constant.
        foreach ($m in [regex]::Matches($srcAll[$k], 'const\s+(?:int|float)\s+' + $c.Name + '\s*=\s*(-?[\d.]+)f?')) {
            $defs += ($k + ' = ' + $m.Groups[1].Value)
            $favorValues[$c.Name] = [double]$m.Groups[1].Value
        }
    }
    $where = Join-Path $Repo $c.File
    if (-not (Test-Path $where)) { Fail ($c.Name + ': expected file missing: ' + $c.File); continue }
    if ($defs.Count -eq 0) { Fail ($c.Name + ': no `const int` definition found') }
    elseif ($defs.Count -gt 1) { Fail ($c.Name + ': defined ' + $defs.Count + ' times (' + ($defs -join ' | ') + ')') }
    else {
        $v = $favorValues[$c.Name]
        if ($v -lt $c.Min -or $v -gt $c.Max) { Fail ($c.Name + ' = ' + $v + ' (outside the sane range ' + $c.Min + '..' + $c.Max + ')') }
        else { Write-Output ('  OK    ' + $defs[0]) }
    }
}
if ($favorValues.ContainsKey('CloseDistance') -and $favorValues.ContainsKey('HostileDistance')) {
    if ($favorValues['CloseDistance'] -ge $favorValues['HostileDistance']) {
        Fail ('CloseDistance (' + $favorValues['CloseDistance'] + ') must be < HostileDistance (' + $favorValues['HostileDistance'] + ')')
    } else {
        Write-Output ('  OK    close(' + $favorValues['CloseDistance'] + ') < hostile(' + $favorValues['HostileDistance'] + ')')
    }
}

Write-Output ("SUMMARY: tables={0}  exceptions={1}  violations={2}  npcProfiles={3}  fallbacks={4}  rhythm={5}  source=StanceBalance+Npc+Settings+Favor+Faction" -f $tables.Count, $exceptions.Count, $fail, $npcProfiles, $fallbackChecked, $rhythm.Count)
if ($fail -eq 0) {
    Write-Output 'RESULT: PASS'
    exit 0
}# ---- [J] trait pool: "3 positive / 2 negative" ---------------------------------
 else {
    Write-Output 'RESULT: FAIL (see sections above)'
    exit 1
}
