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
#   figure   optional, for the viewer: @{ kind = 'nest' | 'bars'; caption; max; items = @(Bar ...) }
#            nest: one bar per measure, drawn inside each other to scale; bars: one bar per item, on one baseline

$script:Inv = [Globalization.CultureInfo]::InvariantCulture
function N($n) { [string]::Format($script:Inv, '{0:N0}', [double]$n) }
function Plural($n, [string]$one, [string]$many) { "$(N $n) $(if ([double]$n -eq 1) { $one } else { $many })" }
function Lines($n) { Plural $n 'line' 'lines' }
function Tokens($n) { Plural $n 'token' 'tokens' }
function Pct($part, $whole) { if ($whole) { [int][Math]::Round(100.0 * $part / $whole) } else { 0 } }
function Times([double]$ratio) {
    if ($ratio -ge 3) { "$([int][Math]::Round($ratio))×" } else { [string]::Format($script:Inv, '{0:0.0}×', $ratio) }
}
function Bar([string]$name, [double]$value, [string]$text, [string]$note = '', $link = $null, [string]$title = '') {
    $b = [ordered]@{ name = $name; value = $value; text = $text; note = $note }
    if ($link) { $b.link = $link }
    if ($title) { $b.title = $title }
    $b
}
function New-Finding([string]$id, [string]$title, [string]$text, [string]$why) {
    [ordered]@{ id = $id; title = $title; text = $text; why = $why; columns = @(); rows = @() }
}

# $tokens: model, modelName, context (window, in tokens), charsPerToken and note, as footprint.ps1 resolved them
function Get-Findings($graph, $gitStats, $changes, $cfg, $tokens) {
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
        $readingText = "A typical entry point (an API action, a job, a message handler) runs about $(Lines $aL.median) of code. " +
            "Following it means opening $(Plural $bF.median 'file' 'files') with about $(Lines $bL.median). " +
            "For the worst 10% of entry points it is $(Lines $bL.p90) or more."
        if ($bL.median -gt $cL.median) {
            $readingText += ' Reachable counts injected service classes and their interfaces only, not data types or static helpers, so in small slices Opened can be slightly larger than Reachable.'
        }
        $f = New-Finding 'reading' `
            "To change one entry point, a developer reads about $(Times $ratio) more code than it uses." `
            $readingText `
            ("Every change starts with reading, so this gap is paid on every change, by people and by AI coding assistants, " +
             "which have to load the same code. It closes when large classes are split so that each entry point opens only what it uses.")
        $f.columns = @('Per entry point', 'Typical', 'Worst 10%', 'Largest')
        $f.rows = @(
            @{ cells = @('Needed: the code the entry point runs', (Lines $aL.median), (Lines $aL.p90), (Lines $aL.max)) },
            @{ cells = @('Opened: the files you read to follow it', (Lines $bL.median), (Lines $bL.p90), (Lines $bL.max)) },
            @{ cells = @('Reachable: injected services and interfaces wired in', (Lines $cL.median), (Lines $cL.p90), (Lines $cL.max)) }
        )
        $f.figure = [ordered]@{ kind = 'nest'; caption = 'A typical entry point, in lines of code'; items = @(
                (Bar 'Reachable' $cL.median (Lines $cL.median) 'injected services and interfaces wired in'),
                (Bar 'Opened' $bL.median (Lines $bL.median) "the $(Plural $bF.median 'file' 'files') you read to follow it"),
                (Bar 'Needed' $aL.median (Lines $aL.median) 'the code it runs')) }
        $findings.Add($f)

        # --- agents: what an AI coding agent loads to change one entry point (Opened, in tokens) ---
        $aT = Get-Stats ($entries | ForEach-Object { $_.a.tokens })
        $bT = Get-Stats ($entries | ForEach-Object { $_.b.tokens })
        $cT = Get-Stats ($entries | ForEach-Object { $_.c.tokens })
        $who = if ($tokens.modelName) { "an AI agent such as $($tokens.modelName)" } else { 'an AI coding agent' }
        $over = @($entries | Where-Object { $_.b.tokens -gt 100000 }).Count
        $text = "That is what the files on its call path weigh; the code the entry point runs is only about $(Tokens $aT.median) of it. "
        if ($over) { $text += "$(N $over) of $(N $entries.Count) entry points load more than 100,000 tokens before the agent has written anything. " }
        $top = @($entries | Sort-Object { $_.b.tokens } -Descending | Select-Object -First 5)
        if ($tokens.context) {
            $text += "The largest, $($top[0].id), takes $(if (100 * $top[0].b.tokens -lt $tokens.context) { "less than 1" } else { Pct $top[0].b.tokens $tokens.context })% of the model's $(if ($tokens.context -ge 1000000) { "$($tokens.context / 1000000)M" } else { "$($tokens.context / 1000)K" })-token context window. "
        }
        $text += "Tokens are $($tokens.note)."
        $f = New-Finding 'agents' `
            "To change a typical entry point, $who loads about $(Tokens $bT.median) of code; $(N @($entries | Where-Object { $_.b.tokens -ge $bT.p90 }).Count) of $(N $entries.Count) entry points load $(N $bT.p90) or more." `
            $text `
            ("An agent pays for every token it loads, in time and money, and code the change does not need crowds out what it does: " +
             "the more it has to hold, the easier it is to miss something. Splitting large classes cuts this as much as it cuts reading for people.")
        $f.columns = @('Per entry point', 'Typical', 'Worst 10%', 'Largest')
        $f.rows = @(
            @{ cells = @('Needed: the code the entry point runs', (Tokens $aT.median), (Tokens $aT.p90), (Tokens $aT.max)) },
            @{ cells = @('Opened: what an agent loads to follow it', (Tokens $bT.median), (Tokens $bT.p90), (Tokens $bT.max)) },
            @{ cells = @('Reachable: everything an agent could follow', (Tokens $cT.median), (Tokens $cT.p90), (Tokens $cT.max)) }
        )
        $f.figure = [ordered]@{ kind = 'bars'; caption = 'Tokens an agent loads to follow each entry point'; items = @($top | ForEach-Object {
                    Bar $_.id $_.b.tokens (Tokens $_.b.tokens) "$(Tokens $_.a.tokens) of it needed" @{ tab = 'entries'; id = $_.id } }) }
        $findings.Add($f)
    }

    # --- co-change ---
    if ($gitStats) {
        $prod = [bool]($cfg.git.testPathPattern -or $cfg.git.productionPathPattern)
        $p = if ($prod) { $gitStats.prodProjects } else { $gitStats.projects }
        $fl = if ($prod) { $gitStats.prodFiles } else { $gitStats.files }
        $what = if ($prod) { 'production code (tests left out)' } else { 'code' }
        $countKey = if ($prod) { 'prodProjectCount' } else { 'projectCount' }
        $f = New-Finding 'cochange' `
            "A typical change touches $(N $p.median) project$(if ($p.median -ne 1) { 's' }); $(N @($changes | Where-Object { $_.$countKey -ge $p.p90 }).Count) of $(N $changes.Count) touched $(N $p.p90) or more." `
            ("Over $(N $gitStats.changes) merged changes since $($gitStats.since), a typical change edited $(N $fl.median) files of $what " +
             "and $(Lines $gitStats.linesChanged.median) in all. The largest touched $(N $p.max) projects.") `
            ("A change that spreads over many projects is harder to review, test and release, and needs people who know all of them. " +
             "As the structure improves, these numbers should go down.")
        $f.columns = @('Widest changes', 'Date', 'Projects', 'Files')
        $f.rows = @($changes | Sort-Object { $_.$countKey }, { $_.fileCount } -Descending | Select-Object -First 5 | ForEach-Object {
                @{ cells = @($_.subject, $_.date, (N $_.$countKey), (N $(if ($prod) { $_.prodFileCount } else { $_.fileCount }))) }
            })
        # how many changes touched 1, 2, 3 ... projects; the long tail folds into "10 or more"
        $byCount = @{}
        foreach ($c in $changes) { $k = [Math]::Min(10, [int]$c.$countKey); $byCount[$k] = 1 + [int]$byCount[$k] }
        $f.figure = [ordered]@{ kind = 'bars'; caption = 'Merged changes by the number of projects they touched'; items = @(
                foreach ($k in ($byCount.Keys | Sort-Object)) {
                    $label = if ($k -ge 10) { '10 or more' } elseif ($k -eq 0) { if ($prod) { 'tests or other files only' } else { 'no project' } } else { "$k project$(if ($k -ne 1) { 's' })" }
                    Bar $label $byCount[$k] "$(N $byCount[$k]) change$(if ($byCount[$k] -ne 1) { 's' })"
                }) }
        $findings.Add($f)
    }

    if ($entries.Count -gt 0) {
        # --- hotspots: the entry points with the most to read (sorted by lines, matching the displayed unit) ---
        $top = @($entries | Sort-Object { $_.b.lines }, { $_.b.tokens } -Descending | Select-Object -First 5)
        $e = $top[0]
        $f = New-Finding 'hotspots' `
            "The most expensive entry point to change, $($e.id), means reading $(Lines $e.b.lines) in $(Plural $e.b.files.Count 'file' 'files')." `
            ("These entry points need the most reading. The table shows how many classes and modules each one passes through; " +
             "open one to see its call tree.") `
            'These are where changes are slowest and riskiest, and the first candidates to split.'
        $f.columns = @('Entry point', 'Opened', 'Classes', 'Modules')
        $f.rows = @($top | ForEach-Object { @{ cells = @($_.id, (Lines $_.b.lines), (N $_.classes), (N $_.modules.Count)); link = @{ tab = 'entries'; id = $_.id } } })
        $f.figure = [ordered]@{ kind = 'bars'; caption = 'Lines opened to follow each entry point'; items = @($top | ForEach-Object {
                    Bar $_.id $_.b.lines (Lines $_.b.lines) "$(Plural $_.classes 'class' 'classes') in $(Plural $_.modules.Count 'module' 'modules')" @{ tab = 'entries'; id = $_.id } }) }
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
                ("These files are on the path of many entry points. Cutting them down, or splitting them so that each entry point opens " +
                 "only its own part, reduces reading for every one of those entry points at once.") `
                'This is where refactoring pays off most: one change to the code, many entry points easier to change.'
            $f.columns = @('File', 'Read for', 'Size', 'Read in total')
            $f.rows = @($lev | ForEach-Object { @{ cells = @($_.file, (Plural $_.by 'entry point' 'entry points'), (Lines $_.lines), (Lines $_.total)); link = @{ tab = 'entries'; file = $_.file } } })
            # a file name that appears twice gets its project, the project of the nearest .csproj
            $leafCount = @{}; foreach ($x in $lev) { $leafCount[(Split-Path $x.file -Leaf)]++ }
            $f.figure = [ordered]@{ kind = 'bars'; caption = 'Lines read in total: the size of the file times the entry points that read it'; items = @($lev | ForEach-Object {
                        $leaf = Split-Path $_.file -Leaf
                        $label = if ($leafCount[$leaf] -gt 1) { "$leaf in $($sizes.($_.file).project)" } else { $leaf }
                        Bar $label $_.total (Lines $_.total) "read for $(Plural $_.by 'entry point' 'entry points'), $(Lines $_.lines) each" @{ tab = 'entries'; file = $_.file } $_.file }) }
            $findings.Add($f)
        }

        # --- reach: how much of the codebase an entry point is wired to, and the classes it flows through ---
        $codeLines = [Math]::Max(1, $t.lines)
        $hubs = @($graph.types | Where-Object { -not $_.isEntryPoint -and $_.reachEntries -ge 2 } |
            Sort-Object { $_.reachEntries * $_.reach.lines }, name -Descending | Select-Object -First 5 |
            Sort-Object reachEntries, name -Descending)
        $f = New-Finding 'reach' `
            "$(N @($entries | Where-Object { $_.c.lines -ge $cL.p90 }).Count) of $(N $entries.Count) entry points are wired to $(Pct $cL.p90 $codeLines)% or more of the codebase." `
            ("Through the dependencies injected into their constructors, those entry points can reach $(Lines $cL.p90) or more, " +
             "out of $(Lines $t.lines) of C# in all. Most of it flows through a few shared classes.") `
            ("Everything an entry point can reach is something a change might affect, and something a reader or an AI assistant may have to check. " +
             "Shared classes that many entry points depend on, and that pull in a lot behind them, are the main knots to untie.")
        if ($hubs.Count) {
            $f.columns = @('Shared class', 'Reached from', 'Pulls in', 'Depends on')
            $f.rows = @($hubs | ForEach-Object { @{ cells = @($_.name, (Plural $_.reachEntries 'entry point' 'entry points'), (Lines $_.reach.lines), (Plural $_.fanOut 'class' 'classes')); link = @{ tab = 'classes'; id = $_.id } } })
            $f.figure = [ordered]@{ kind = 'bars'; caption = "Entry points, of $(N $entries.Count), that reach each shared class"; max = $entries.Count; items = @($hubs | ForEach-Object {
                        Bar $_.name $_.reachEntries "$(N $_.reachEntries) of $(N $entries.Count)" "pulls in $(Lines $_.reach.lines), depends on $(Plural $_.fanOut 'class' 'classes')" @{ tab = 'classes'; id = $_.id } }) }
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
        # a dependency on a shared module (infrastructure every module may use) is not a crossing
        $shared = @($graph.modules | Where-Object shared | ForEach-Object id)
        $flows = @($flows | Where-Object { $_.to -notin $shared })
        $text = if ($byProject) {
            ("The modules here are the projects, so this mostly shows layering (for example API to business logic to data access), " +
             "where crossing is expected. To see how business areas depend on each other, map classes to business areas in the module rules of $($cfg.name).")
        } elseif ($t.crossModuleEdges -eq 0) { 'No class depends on a class in another module, so each module can change, and be owned, on its own.' } else { 'Each crossing is a dependency that needs a stable, public contract if the modules are to be separated or owned by different teams. The largest flows are below.' }
        if ($shared.Count) { $text += " Dependencies on $(($shared | ForEach-Object { $name[$_] }) -join ', ') are not counted: every module may use $(if ($shared.Count -eq 1) { 'it' } else { 'them' })." }
        $f = New-Finding 'modules' `
            "$(Pct $t.crossModuleEdges $t.edges)% of the dependencies between classes cross module boundaries." `
            $text `
            'The module view is the basis for planning a modular monolith or team ownership: fewer crossings mean parts that can change independently.'
        $f.columns = @('From', 'To', 'Dependencies')
        $topFlows = @($flows | Sort-Object n, from -Descending | Select-Object -First 5)
        $f.rows = @($topFlows | ForEach-Object { @{ cells = @(($name[$_.from] ?? $_.from), ($name[$_.to] ?? $_.to), (N $_.n)) } })
        if ($topFlows.Count) {
            $f.figure = [ordered]@{ kind = 'bars'; caption = 'The largest flows of dependencies between modules'; items = @($topFlows | ForEach-Object {
                        Bar "$($name[$_.from] ?? $_.from) → $($name[$_.to] ?? $_.to)" $_.n (Plural $_.n 'dependency' 'dependencies') }) }
        }
        $f.byProject = $byProject
        $findings.Add($f)
    }

    # --- how far to trust the numbers ---
    # one short sentence per line: the limits of the analysis, then anything particular to this codebase
    $notes = @('Read from the source without building it. Calls through events, reflection and chains like a.B.C() are not followed, so the numbers are a lower bound: compare snapshots over time.',
        "Tokens are $($tokens.note), without a tokenizer: close enough to compare, not an exact count.")
    if ($entries.Count -gt 0) {
        $shallow = @($entries | Where-Object { $_.depth -le 1 }).Count
        if ($shallow -ge 2 -and (100 * $shallow / $entries.Count) -ge 20) {
            $notes += "$(N $shallow) of $(N $entries.Count) entry points have call depth 1 (no followed calls): check whether they use a pattern Footprint does not follow, such as MediatR Send() or chained var calls."
        }
    }
    if ($t.ambiguousNames) { $notes += "$(N $t.ambiguousNames) type name$(if ($t.ambiguousNames -ne 1) { 's' }) matched more than one class and counted for each; report.md lists them." }
    if ($t.unassigned) { $notes += "$(N $t.unassigned) class$(if ($t.unassigned -ne 1) { 'es' }) match no module rule and show as Unassigned." }
    $findings.Add((New-Finding 'trust' 'How far to trust these numbers' ($notes -join "`n") ''))

    , $findings
}
