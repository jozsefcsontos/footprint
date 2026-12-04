# Findings: what the numbers say, in plain words, for the viewer and report.md.
# Dot-sourced by footprint.ps1, which defines Get-Stats (count, median, p90, max).
#
# A finding is an ordered dictionary:
#   id       stable name, for tests
#   title    one sentence that states the finding, readable without knowing the tool
#   text     the numbers behind it
#   why      why it matters
#   columns  optional evidence table: column headers
#   rows     optional evidence table: @{ cells = @(...); link = @{ tab = 'entries' | 'classes'; id = ... } }

$script:Inv = [Globalization.CultureInfo]::InvariantCulture
function N($n) { [string]::Format($script:Inv, '{0:N0}', [double]$n) }
function Lines($n) { "$(N $n) lines" }
function Pct($part, $whole) { if ($whole) { [int][Math]::Round(100.0 * $part / $whole) } else { 0 } }
function Times([double]$ratio) {
    if ($ratio -ge 3) { "$([int][Math]::Round($ratio))×" } else { [string]::Format($script:Inv, '{0:0.0}×', $ratio) }
}
function New-Finding([string]$id, [string]$title, [string]$text, [string]$why) {
    [ordered]@{ id = $id; title = $title; text = $text; why = $why; columns = @(); rows = @() }
}

function Get-Findings($graph, $gitStats, $changes, $cfg) {
    $findings = [Collections.Generic.List[object]]::new()
    $entries = @($graph.entries)
    $t = $graph.totals

    if ($entries.Count -gt 0) {
        # --- reading: needed (A) against opened (B) ---
        $aL = Get-Stats ($entries | ForEach-Object { $_.a.lines })
        $bL = Get-Stats ($entries | ForEach-Object { $_.b.lines })
        $bF = Get-Stats ($entries | ForEach-Object { $_.b.files.Count })
        $cL = Get-Stats ($entries | ForEach-Object { $_.c.lines })
        $ratio = $bL.median / [Math]::Max(1, $aL.median)
        $f = New-Finding 'reading' `
            "To change one feature, a developer reads about $(Times $ratio) more code than the feature uses." `
            ("A typical entry point (an API action, a job, a message handler) runs about $(Lines $aL.median) of code. " +
             "Following it means opening $(N $bF.median) files with about $(Lines $bL.median). " +
             "For the worst 10% of entry points it is $(Lines $bL.p90) or more.") `
            ("Every change starts with reading, so this gap is paid on every change, by people and by AI coding assistants, " +
             "which have to load the same code. It closes when large classes are split so that each feature opens only what it uses.")
        $f.columns = @('Per entry point', 'Typical', 'Worst 10%', 'Largest')
        $f.rows = @(
            @{ cells = @('Needed: the code the feature runs', (Lines $aL.median), (Lines $aL.p90), (Lines $aL.max)) },
            @{ cells = @('Opened: the files you read to follow it', (Lines $bL.median), (Lines $bL.p90), (Lines $bL.max)) },
            @{ cells = @('Reachable: everything wired in through its dependencies', (Lines $cL.median), (Lines $cL.p90), (Lines $cL.max)) }
        )
        $findings.Add($f)
    }

    # --- co-change ---
    if ($gitStats) {
        $prod = [bool]($cfg.git.testPathPattern -or $cfg.git.productionPathPattern)
        $p = if ($prod) { $gitStats.prodProjects } else { $gitStats.projects }
        $fl = if ($prod) { $gitStats.prodFiles } else { $gitStats.files }
        $what = if ($prod) { 'production code (tests left out)' } else { 'code' }
        $f = New-Finding 'cochange' `
            "A typical change touches $(N $p.median) project$(if ($p.median -ne 1) { 's' }); 1 in 10 touches $(N $p.p90) or more." `
            ("Over $(N $gitStats.changes) merged changes since $($gitStats.since), a typical change edited $(N $fl.median) files of $what " +
             "and $(Lines $gitStats.linesChanged.median) in all. The largest touched $(N $p.max) projects.") `
            ("A change that spreads over many projects is harder to review, test and release, and needs people who know all of them. " +
             "As the structure improves, these numbers should go down.")
        $countKey = if ($prod) { 'prodProjectCount' } else { 'projectCount' }
        $f.columns = @('Widest changes', 'Date', 'Projects', 'Files')
        $f.rows = @($changes | Sort-Object { $_.$countKey }, { $_.fileCount } -Descending | Select-Object -First 5 | ForEach-Object {
                @{ cells = @($_.subject, $_.date, (N $_.$countKey), (N $(if ($prod) { $_.prodFileCount } else { $_.fileCount }))) }
            })
        $findings.Add($f)
    }

    if ($entries.Count -gt 0) {
        # --- hotspots: the entry points with the most to read ---
        $top = @($entries | Sort-Object { $_.b.tokens } -Descending | Select-Object -First 5)
        $e = $top[0]
        $f = New-Finding 'hotspots' `
            "The most expensive feature to change, $($e.id), means reading $(Lines $e.b.lines) in $(N $e.b.files.Count) files." `
            ("These entry points need the most reading. The table shows how many classes and modules each one passes through; " +
             "open one to see its call tree.") `
            'These are where changes are slowest and riskiest, and the first candidates to split.'
        $f.columns = @('Entry point', 'Opened', 'Classes', 'Modules')
        $f.rows = @($top | ForEach-Object { @{ cells = @($_.id, (Lines $_.b.lines), (N $_.classes), (N $_.modules.Count)); link = @{ tab = 'entries'; id = $_.id } } })
        $findings.Add($f)

        # --- leverage: the files that many entry points open ---
        $openedBy = @{}
        foreach ($en in $entries) { foreach ($file in $en.b.files) { $openedBy[$file] = 1 + [int]$openedBy[$file] } }
        $sizes = $graph.fileSizes
        $lev = @($openedBy.Keys | Where-Object { $openedBy[$_] -ge 2 } | ForEach-Object {
                [pscustomobject]@{ file = $_; by = $openedBy[$_]; lines = $sizes.$_.lines; total = $openedBy[$_] * $sizes.$_.lines }
            } | Sort-Object total, file -Descending | Select-Object -First 5)
        if ($lev.Count) {
            $l = $lev[0]
            $f = New-Finding 'leverage' `
                "$(Split-Path $l.file -Leaf) is read for $(N $l.by) of $(N $entries.Count) entry points: making it smaller helps all of them." `
                ("These files are on the path of many entry points. Cutting them down, or splitting them so that each feature opens " +
                 "only its own part, reduces reading for every one of those features at once.") `
                'This is where refactoring pays off most: one change to the code, many features easier to change.'
            $f.columns = @('File', 'Read for', 'Size', 'Read in total')
            $f.rows = @($lev | ForEach-Object { @{ cells = @($_.file, "$(N $_.by) entry points", (Lines $_.lines), (Lines $_.total)) } })
            $findings.Add($f)
        }

        # --- reach: how much of the codebase an entry point is wired to, and the classes it flows through ---
        $codeLines = [Math]::Max(1, $t.lines)
        $hubs = @($graph.types | Where-Object { -not $_.isEntryPoint -and $_.reachEntries -ge 2 } |
            Sort-Object { $_.reachEntries * $_.reach.lines }, name -Descending | Select-Object -First 5)
        $f = New-Finding 'reach' `
            "1 in 10 entry points is wired to $(Pct $cL.p90 $codeLines)% or more of the codebase." `
            ("Through the dependencies injected into their constructors, those entry points can reach $(Lines $cL.p90) or more, " +
             "out of $(Lines $t.lines) of C# in all. Most of it flows through a few shared classes.") `
            ("Everything a feature can reach is something a change might affect, and something a reader or an AI assistant may have to check. " +
             "Shared classes that many features depend on, and that pull in a lot behind them, are the main knots to untie.")
        if ($hubs.Count) {
            $f.columns = @('Shared class', 'Reached from', 'Pulls in', 'Depends on')
            $f.rows = @($hubs | ForEach-Object { @{ cells = @($_.name, "$(N $_.reachEntries) entry points", (Lines $_.reach.lines), "$(N $_.fanOut) classes"); link = @{ tab = 'classes'; id = $_.id } } })
        }
        $findings.Add($f)
    }

    # --- modules ---
    if ($t.edges -gt 0) {
        $byProject = @($cfg.moduleRules).Count -gt 0 -and -not @($cfg.moduleRules | Where-Object {
                @($_.PSObject.Properties.Name | Where-Object { $_ -ne 'module' }) -join ',' -ne 'project' })
        $flows = foreach ($r in $graph.matrix.PSObject.Properties) {
            foreach ($c in $r.Value.PSObject.Properties) { if ($r.Name -ne $c.Name) { [pscustomobject]@{ from = $r.Name; to = $c.Name; n = $c.Value } } }
        }
        $name = @{}; foreach ($m in $graph.modules) { $name[$m.id] = $m.name }; $name['unassigned'] = 'Unassigned'
        $text = if ($byProject) {
            ("The modules here are the projects, so this mostly shows layering (for example API to business logic to data access), " +
             "where crossing is expected. To see how features depend on each other, map classes to features in the module rules of $($cfg.name).")
        } else { 'Each crossing is a dependency that needs a stable, public contract if the modules are to be separated or owned by different teams. The largest flows are below.' }
        $f = New-Finding 'modules' `
            "$(Pct $t.crossModuleEdges $t.edges)% of the dependencies between classes cross module boundaries." `
            $text `
            'The module view is the basis for planning a modular monolith or team ownership: fewer crossings mean parts that can change independently.'
        $f.columns = @('From', 'To', 'Dependencies')
        $f.rows = @($flows | Sort-Object n, from -Descending | Select-Object -First 5 | ForEach-Object { @{ cells = @(($name[$_.from] ?? $_.from), ($name[$_.to] ?? $_.to), (N $_.n)) } })
        $f.byProject = $byProject
        $findings.Add($f)
    }

    # --- how far to trust the numbers ---
    $notes = @('The analysis reads the source code without building it.',
        'It does not follow calls through events, delegates, reflection or chained calls such as a.B.C(), so the numbers are a lower bound.',
        'They are best used to compare snapshots of the same codebase over time.')
    if ($t.ambiguousNames) { $notes += "$(N $t.ambiguousNames) type name(s) matched more than one class and were counted for each (listed under Ambiguous names in report.md)." }
    if ($t.unassigned) { $notes += "$(N $t.unassigned) class(es) match no module rule and show as Unassigned." }
    $findings.Add((New-Finding 'trust' 'How far to trust these numbers' ($notes -join ' ') ''))

    , $findings
}
