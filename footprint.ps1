#Requires -Version 7.4
<#
.SYNOPSIS
    Footprint: how much code you have to read to change one thing in a C# codebase that uses constructor injection.

.DESCRIPTION
    Reads the C# sources named in a config file (syntax only, no build), and writes a snapshot folder
    (by default <date>-<commit> next to the config file, with a copy of the config as config.json):
      graph.json  - classes, dependencies, module matrix, entry points with their call trees, git co-change
      report.md   - the baseline numbers and the module mapping for review
      index.html  - a local viewer (open it from disk; no server, nothing leaves the machine)

    Context cost per entry point (controller action, job, endpoint, ...):
      A  needed    - the methods reached by following calls, plus the DTO/entity/enum types they use
      B  on path   - whole files of every class on the call path, interfaces crossed and types used
      C  closure   - whole files of everything reachable through constructor dependencies
    Tokens are estimated offline from characters: about 3.1 characters per token for current Claude models
    (set "model" in the config, or -Model), 4 when no model is named, or "charsPerToken" to set it yourself.

    With -Init, writes a starter config for a codebase instead: one module per project (a .PublicApi,
    .Contracts or .Abstractions project joins its module), test/host/build/WebAssembly projects left out,
    entry points and the git merge convention detected. Review the module rules before trusting the numbers.

.EXAMPLE
    pwsh ./footprint.ps1 -Init C:/repos/my-app -Config ./out/my-app/my-app.json
    pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json
#>
param(
    [Parameter(Mandatory)][string]$Config,
    [string]$OutDir,
    [string]$Init,
    [string]$Name,
    [string]$Model,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

# shown in the viewer and report.md, and written to graph.json; keep it in step with CHANGELOG.md
$FootprintVersion = '0.3.0-dev'
$FootprintUrl = 'https://github.com/jozsefcsontos/footprint'

# Token estimates per model, offline. Claude models from Opus 4.7, Sonnet 5 and Haiku 5.5 on use a tokenizer that
# counts the same text as about 30% more tokens than the earlier one, for which characters / 4 is the usual estimate.
# context: the model's context window in tokens.
$DefaultModel = 'claude-opus-5-5'
$Models = [ordered]@{}
foreach ($m in @(
        @('claude-fable-5-2', 'Claude Fable 5.2', 3.1, 1000000), @('claude-fable-5-1', 'Claude Fable 5.1', 3.1, 1000000),
        @('claude-fable-5', 'Claude Fable 5', 3.1, 1000000), @('claude-mythos-5-2', 'Claude Mythos 5.2', 3.1, 1000000),
        @('claude-opus-5-5', 'Claude Opus 5.5', 3.1, 1000000), @('claude-opus-5', 'Claude Opus 5', 3.1, 1000000),
        @('claude-opus-4-8', 'Claude Opus 4.8', 3.1, 1000000), @('claude-opus-4-7', 'Claude Opus 4.7', 3.1, 1000000),
        @('claude-opus-4-6', 'Claude Opus 4.6', 4.0, 1000000),
        @('claude-sonnet-5-5', 'Claude Sonnet 5.5', 3.1, 1000000), @('claude-sonnet-5', 'Claude Sonnet 5', 3.1, 1000000),
        @('claude-sonnet-4-6', 'Claude Sonnet 4.6', 4.0, 1000000),
        @('claude-haiku-5-5', 'Claude Haiku 5.5', 3.1, 1000000), @('claude-haiku-4-5', 'Claude Haiku 4.5', 4.0, 200000))) {
    $Models[$m[0]] = [ordered]@{ id = $m[0]; name = $m[1]; charsPerToken = $m[2]; context = $m[3] }
}

function New-StarterConfig([string]$RepoRoot, [string]$ConfigName, [string]$Path) {
    $repo = (Resolve-Path $RepoRoot).Path
    if (-not $ConfigName) { $ConfigName = (Split-Path $repo -Leaf).ToLowerInvariant() }
    $notes = [Collections.Generic.List[string]]::new()

    # projects and their roles
    $projects = foreach ($p in Get-ChildItem $repo -Recurse -Filter *.csproj -File |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj|node_modules)[\\/]' }) {
        $xml = Get-Content $p.FullName -Raw
        $dir = [IO.Path]::GetRelativePath($repo, $p.DirectoryName).Replace('\', '/')
        $role = 'code'
        if ($p.BaseName -match '(?i)(^|\.)(Unit|Integration|E2E|Architecture|Acceptance|Functional|Component)?Tests?$|\.Specs?$|Benchmarks?$' -or
            $xml -match '(?i)Include="(xunit[^"]*|NUnit|MSTest\.TestFramework|Microsoft\.NET\.Test\.Sdk)"') { $role = 'test' }
        elseif ($xml -match 'Aspire\.AppHost\.Sdk|<IsAspireHost>\s*true|Aspire\.Hosting\.AppHost' -or $p.BaseName -match '\.ServiceDefaults$') { $role = 'host' }
        elseif ($xml -match 'Microsoft\.NET\.Sdk\.BlazorWebAssembly') { $role = 'webassembly' }
        elseif ($xml -match 'Nuke\.Common|Cake\.Frosting' -or $p.BaseName -match '(^|\.)_?[Bb]uild$') { $role = 'build' }
        [pscustomobject]@{ Name = $p.BaseName; Dir = $dir; Role = $role }
    }
    $code = @($projects | Where-Object Role -eq 'code' | Sort-Object Name)
    if ($code.Count -eq 0) { throw "No C# projects found under $repo" }
    foreach ($grp in ($projects | Where-Object Role -ne 'code' | Group-Object Role)) {
        $notes.Add("Left out ($($grp.Name)): $(($grp.Group.Name | Sort-Object) -join ', ')")
    }

    # modules: one per project, named without the common prefix; contract projects join their module
    $segments = $code | ForEach-Object { , ($_.Name -split '\.') }
    $prefix = @()
    if ($code.Count -gt 1) {
        for ($i = 0; ; $i++) {
            $s = $segments | ForEach-Object { if ($_.Count -gt $i + 1) { $_[$i] } else { $null } }
            if (($s | Where-Object { $_ -eq $null }).Count -gt 0 -or ($s | Sort-Object -Unique).Count -ne 1) { break }
            $prefix += $s[0]
        }
    }
    $prefixText = if ($prefix.Count) { ($prefix -join '.') + '.' } else { '' }
    $names = @($code.Name)
    $modules = [ordered]@{}
    $rules = foreach ($p in $code) {
        $owner = $p.Name
        if ($owner -match '^(.+)\.(PublicApi|Contracts|Abstractions)$' -and $names -contains $Matches[1]) { $owner = $Matches[1] }
        $label = $owner.Substring([Math]::Min($prefixText.Length, $owner.Length))
        if (-not $label) { $label = $owner }
        $id = ($label -replace '[^A-Za-z0-9]+', '-').Trim('-').ToLowerInvariant()
        $modules[$id] = $label
        [ordered]@{ module = $id; project = '^' + [regex]::Escape($p.Name) + '$' }
    }
    $notes.Add('One module per project. Edit "modules" and "moduleRules" (first match wins; match on project, path, name or namespace) to model the modules you want.')

    # entry points, detected from the sources of the code projects
    $files = foreach ($p in $code) {
        $dir = if ($p.Dir -eq '.') { $repo } else { Join-Path $repo $p.Dir }
        Get-ChildItem $dir -Recurse -Filter *.cs -File | Where-Object { $_.FullName -notmatch '[\\/](bin|obj|Migrations)[\\/]' }
    }
    function Count-Matches($pattern) { @($files | Select-String -Pattern $pattern -List).Count }
    $entries = [Collections.Generic.List[object]]::new()
    $lambdaDeps = $null
    $n = Count-Matches '\bclass\s+\w+Controller\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'controller'; name = 'Controller$'; methods = '.*' }); $notes.Add("Controllers: $n files.") }
    $mapCall = '\.Map(Get|Post|Put|Patch|Delete|Methods)\s*\('
    $n = @($files | Select-String -Pattern $mapCall -List | Where-Object { (Get-Content $_.Path -Raw) -match '\bclass\s+\w+' }).Count
    if ($n) {
        $entries.Add([ordered]@{ kind = 'endpoint'; contains = $mapCall; methods = '.*'; nonPublic = $true; granularity = 'class' })
        $lambdaDeps = '^Map(Get|Post|Put|Patch|Delete|Methods)?$'
        $notes.Add("Minimal API endpoints in classes: $n files. Routes mapped outside a class (e.g. in Program.cs top-level statements) are not entry points.")
    }
    $n = Count-Matches '\bclass\s+\w+Job\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'job'; name = 'Job$'; methods = '.*'; nonPublic = $true; granularity = 'class' }); $notes.Add("Jobs: $n files.") }
    $n = Count-Matches ':\s*[^{]*\b(BackgroundService|IHostedService)\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'hosted service'; baseList = '\b(BackgroundService|IHostedService)\b'; methods = '.*'; nonPublic = $true; granularity = 'class' }); $notes.Add("Hosted services: $n files.") }
    $handlerBase = '\b(IConsumer|INotificationHandler|IRequestHandler|IHandleMessages|I\w*EventHandler)\b'
    $n = Count-Matches (':\s*[^{]*' + $handlerBase)
    if ($n) { $entries.Add([ordered]@{ kind = 'message handler'; baseList = $handlerBase; methods = '^(Handle|HandleAsync|OnHandle|Consume)$'; granularity = 'class' }); $notes.Add("Message and event handlers: $n files.") }
    if ($entries.Count -eq 0) { $notes.Add('No entry points detected: add rules to "entryPoints".') }

    # git: merge convention and test paths
    $git = $null
    if ($null -ne (git -C $repo rev-parse --git-dir 2>$null)) {
        $subjects = @(git -C $repo log --first-parent -n 200 --format=%s)
        $pattern = $null
        foreach ($candidate in '^Merged PR \d+', '^Merge pull request #', '\(#\d+\)$', '^Merge branch ') {
            if ($subjects.Count -and @($subjects | Where-Object { $_ -match $candidate }).Count -ge $subjects.Count / 2) { $pattern = $candidate; break }
        }
        $git = [ordered]@{ since = (Get-Date).AddMonths(-6).ToString('yyyy-MM-dd') }
        if ($pattern) { $git.messagePattern = $pattern; $notes.Add("Git: merged changes recognised by ""$pattern"".") }
        else { $notes.Add('Git: no merge convention found; every first-parent commit counts as a change.') }
        $tests = @($projects | Where-Object { $_.Role -eq 'test' -and $_.Dir -ne '.' })
        if ($tests.Count) { $git.testPathPattern = '^(' + (($tests.Dir | ForEach-Object { [regex]::Escape($_) }) -join '|') + ')/' }
    }

    $include = foreach ($p in $code) { if ($p.Dir -eq '.') { '^' } else { '^' + [regex]::Escape($p.Dir) + '/' } }
    $cfgOut = [ordered]@{
        name                 = $ConfigName
        root                 = $repo.Replace('\', '/')
        model                = $DefaultModel
        _notes               = $notes
        include              = @($include)
        exclude              = @('/Migrations/', '\.Designer\.cs$', '\.g\.cs$')
        unwrapGenerics       = @('Lazy', 'IEnumerable', 'IReadOnlyList', 'IReadOnlyCollection', 'IList', 'ICollection', 'List', 'Func')
        lambdaDepsInvocation = $lambdaDeps
        modules              = @($modules.Keys | ForEach-Object { [ordered]@{ id = $_; name = $modules[$_] } })
        moduleRules          = @($rules)
        entryPoints          = @($entries)
        counters             = @(
            [ordered]@{ label = 'Repositories'; typeName = 'Repository$' },
            [ordered]@{ label = 'Repositories that call SaveChanges'; typeName = 'Repository$'; textMatches = 'SaveChanges' },
            [ordered]@{ label = 'Handlers'; typeName = 'Handler$' }
        )
        git                  = $git
    }
    if (-not $lambdaDeps) { $cfgOut.Remove('lambdaDepsInvocation') }
    if (-not $git) { $cfgOut.Remove('git') }
    [IO.File]::WriteAllText($Path, ($cfgOut | ConvertTo-Json -Depth 10))
    Write-Host "Wrote $($Path): $($code.Count) projects in $($modules.Count) modules, $($entries.Count) entry point rule(s)."
    $notes | ForEach-Object { Write-Host "  - $_" }
}

if ($Init) {
    $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Config)
    if ((Test-Path $target) -and -not $Force) { throw "$target exists; pass -Force to overwrite it." }
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
    New-StarterConfig $Init $Name $target
    return
}

$configPath = (Resolve-Path $Config).Path
$cfg = Get-Content $configPath -Raw | ConvertFrom-Json
$root = [IO.Path]::GetFullPath($cfg.root, (Split-Path $configPath))

# --- tokens: which model they are estimated for ---
$modelId = if ($Model) { $Model } else { $cfg.model }
$tokens = [ordered]@{ model = $null; modelName = $null; context = $null; charsPerToken = 4.0 }
if ($modelId) {
    if (-not $Models.Contains($modelId)) {
        throw "Unknown model '$modelId'. Known models: $($Models.Keys -join ', '). Or leave out the model and set charsPerToken in the config."
    }
    $mi = $Models[$modelId]
    $tokens.model = $mi.id; $tokens.modelName = $mi.name; $tokens.context = $mi.context; $tokens.charsPerToken = $mi.charsPerToken
}
if ($cfg.charsPerToken) { $tokens.charsPerToken = [double]$cfg.charsPerToken }
$cpt = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:0.##}', $tokens.charsPerToken)
$tokens.note = if ($tokens.model) { "estimated for $($tokens.modelName) at $cpt characters per token" } else { "estimated at $cpt characters per token" }

# --- analysis (C#, compiled with the Roslyn that ships with PowerShell 7) ---
if (-not ('Footprint.Analyzer' -as [type])) {
    $psDir = Split-Path ([psobject].Assembly.Location)
    $roslyn = @("$psDir\Microsoft.CodeAnalysis.dll", "$psDir\Microsoft.CodeAnalysis.CSharp.dll")
    $refs = $roslyn + @('System.Text.Json', 'System.Text.RegularExpressions', 'System.Collections', 'System.Linq',
        'System.Runtime', 'System.Memory', 'System.Text.Encodings.Web', 'System.Collections.Immutable', 'netstandard')
    Add-Type -Path (Join-Path $PSScriptRoot 'src/Footprint.cs') -ReferencedAssemblies $refs -IgnoreWarnings -WarningAction SilentlyContinue
}

$sw = [Diagnostics.Stopwatch]::StartNew()
$graphJson = [Footprint.Analyzer]::Run($configPath, $tokens.charsPerToken)
$graph = $graphJson | ConvertFrom-Json -Depth 64
Write-Host "Analysed $($graph.totals.files) files in $([int]$sw.Elapsed.TotalSeconds)s"

# --- git: snapshot identity and co-change per merged change ---
$isGit = $null -ne (git -C $root rev-parse --git-dir 2>$null)
$commit = if ($isGit) { git -C $root rev-parse --short HEAD } else { 'n/a' }
$commitDate = if ($isGit) { git -C $root log -1 --format=%ad --date=short } else { $null }

$changes = @()
if ($isGit -and $cfg.git) {
    $since = $cfg.git.since
    $msg = if ($cfg.git.messagePattern) { $cfg.git.messagePattern } else { '.' }
    $testPattern = $cfg.git.testPathPattern
    $prodPattern = $cfg.git.productionPathPattern
    # a changed file belongs to the project of the nearest .csproj above it (paths are relative to the
    # repository top, like git's); projects deleted since are known only if their .csproj changed in a counted change
    $projectDirs = @{}
    function Add-ProjectPath([string]$p) {
        if ($p -notmatch '\.csproj$') { return }
        $dir = if ($p.Contains('/')) { $p.Substring(0, $p.LastIndexOf('/')) } else { '' }
        if (-not $projectDirs.ContainsKey($dir)) { $projectDirs[$dir] = [IO.Path]::GetFileNameWithoutExtension($p) }
    }
    function Get-ProjectOf([string]$path) {
        $dir = $path
        while ($dir.Contains('/')) {
            $dir = $dir.Substring(0, $dir.LastIndexOf('/'))
            if ($projectDirs.ContainsKey($dir)) { return $projectDirs[$dir] }
        }
        if ($projectDirs.ContainsKey('')) { return $projectDirs[''] }
        if ($path.Contains('/')) { ($path -split '/')[0] + '/' } else { '(root)' }
    }
    git -C $root ls-tree -r --full-tree --name-only HEAD | ForEach-Object { Add-ProjectPath $_ }

    $current = $null
    $lines = git -C $root log --first-parent -m --since=$since --numstat --format='@@@%h|%ad|%s' --date=short HEAD
    foreach ($line in $lines) {
        if ($line.StartsWith('@@@')) {
            $p = $line.Substring(3).Split('|', 3)
            $current = [ordered]@{ commit = $p[0]; date = $p[1]; subject = $p[2]; files = [Collections.Generic.List[string]]::new(); lines = 0 }
            if ($current.subject -match $msg) { $changes += $current }
            continue
        }
        if (-not $line -or -not $current) { continue }
        $parts = $line -split "`t"
        if ($parts.Count -lt 3) { continue }
        $path = $parts[2]
        if ($path -match '=>') { $path = ($path -replace '\{[^}]*=> ([^}]*)\}', '$1') -replace '^.* => ', '' }
        $current.files.Add($path)
        Add-ProjectPath $path
        if ($parts[0] -match '^\d+$') { $current.lines += [int]$parts[0] + [int]$parts[1] }
    }
    foreach ($c in $changes) {
        $all = $c.files
        $prod = @($all | Where-Object { (-not $testPattern -or $_ -notmatch $testPattern) -and (-not $prodPattern -or $_ -match $prodPattern) })
        $c.fileCount = $all.Count
        $c.projects = @($all | ForEach-Object { Get-ProjectOf $_ } | Sort-Object -Unique)
        $c.projectCount = $c.projects.Count
        $c.prodFileCount = $prod.Count
        $c.prodProjectCount = @($prod | ForEach-Object { Get-ProjectOf $_ } | Sort-Object -Unique).Count
        $c.Remove('files')
    }
}

function Get-Stats([double[]]$values) {
    if (-not $values -or $values.Count -eq 0) { return $null }
    $s = $values | Sort-Object
    $pick = { param($q) $s[[Math]::Min($s.Count - 1, [int][Math]::Floor($q * ($s.Count - 1) + 0.5))] }
    [ordered]@{ count = $s.Count; median = & $pick 0.5; p90 = & $pick 0.9; max = $s[-1] }
}

$gitStats = $null
if ($changes.Count -gt 0) {
    $gitStats = [ordered]@{
        since          = $cfg.git.since
        changes        = $changes.Count
        files          = Get-Stats ($changes | ForEach-Object fileCount)
        projects       = Get-Stats ($changes | ForEach-Object projectCount)
        prodFiles      = Get-Stats ($changes | ForEach-Object prodFileCount)
        prodProjects   = Get-Stats ($changes | ForEach-Object prodProjectCount)
        linesChanged   = Get-Stats ($changes | ForEach-Object lines)
    }
}

# --- output folder: one snapshot per run ---
if (-not $OutDir) {
    $stamp = (Get-Date -Format 'yyyy-MM-dd') + "-$commit"
    $OutDir = Join-Path (Split-Path $configPath) $stamp
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
# the config as it was for this run: the rules behind the numbers, for comparing snapshots later
Copy-Item $configPath (Join-Path $OutDir 'config.json') -Force

$meta = [ordered]@{
    name        = $cfg.name
    root        = $cfg.root
    commit      = $commit
    commitDate  = $commitDate
    generatedAt = (Get-Date -Format 'yyyy-MM-dd HH:mm')
    version     = $FootprintVersion
    url         = $FootprintUrl
    tokens      = $tokens
    config      = Split-Path $configPath -Leaf
    git         = $gitStats
    changes     = $changes
}
$metaJson = $meta | ConvertTo-Json -Depth 10 -Compress

. (Join-Path $PSScriptRoot 'src/findings.ps1')
$findings = Get-Findings $graph $gitStats $changes $cfg $tokens
$findingsJson = ConvertTo-Json @($findings) -Depth 10 -Compress
$data = '{"meta":' + $metaJson + ',"findings":' + $findingsJson + ',"graph":' + $graphJson + '}'
[IO.File]::WriteAllText((Join-Path $OutDir 'graph.json'), $data)

$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src/viewer.html'))
$safeData = $data.Replace('</', '<\/')
[IO.File]::WriteAllText((Join-Path $OutDir 'index.html'), $template.Replace('/*__DATA__*/null', $safeData))

# --- report.md ---
$moduleName = @{}
foreach ($m in $graph.modules) { $moduleName[$m.id] = $m.name }
$moduleName['unassigned'] = 'Unassigned'
function ModName($id) { if ($moduleName.ContainsKey($id)) { $moduleName[$id] } else { $id } }

$sb = [Text.StringBuilder]::new()
function Add([string]$s = '') { [void]$sb.AppendLine($s) }

$t = $graph.totals
Add "# Footprint: $($cfg.name)"
Add
Add "Commit ``$commit`` ($commitDate), generated $($meta.generatedAt) by [Footprint $FootprintVersion]($FootprintUrl) from ``$($meta.config)``."
Add "Syntax-only analysis of constructor dependencies and calls; tokens are $($tokens.note)."
Add
Add '## Findings'
Add
foreach ($f in $findings) {
    Add "### $($f.title)"
    Add
    Add ($f.text -replace "`n", ' ')
    Add
    if ($f.why) { Add "*Why it matters:* $($f.why)"; Add }
    if ($f.rows.Count) {
        Add ('| ' + ($f.columns -join ' | ') + ' |')
        Add ('|---' * $f.columns.Count + '|')
        foreach ($r in $f.rows) { Add ('| ' + (($r.cells | ForEach-Object { "$_".Replace('|', '\|') }) -join ' | ') + ' |') }
        Add
    }
}
Add '## Totals'
Add
Add '| Measure | Value |'
Add '|---|---|'
Add "| C# files / lines | $($t.files) / $($t.lines) |"
Add "| Top-level types (public / not public) | $($t.types) ($($t.publicTypes) / $($t.nonPublicTypes)) |"
Add "| Classes in the dependency graph | $($t.nodes) |"
Add "| Dependencies (constructor and endpoint) | $($t.edges) |"
Add "| ... crossing modules | $($t.crossModuleEdges) |"
Add "| Entry points | $($t.entryPoints) |"
Add "| Names that resolved to more than one type | $($t.ambiguousNames) |"
foreach ($c in $graph.counters) { Add "| $($c.label) | $($c.count) |" }
Add

$entries = @($graph.entries)
if ($entries.Count -gt 0) {
    Add '## Context cost per entry point'
    Add
    Add '*Needed* (A) = the methods the entry point runs, plus the types they use. *Opened* (B) = the whole files on its call path: what you read to follow it. *Reachable* (C) = the whole files reachable through constructor dependencies.'
    Add
    Add '| Tokens | Typical (median) | Worst 10% (p90) | Largest |'
    Add '|---|---|---|---|'
    foreach ($k in 'a', 'b', 'c') {
        $st = Get-Stats ($entries | ForEach-Object { $_.$k.tokens })
        Add "| $(@{ a = 'Needed (A)'; b = 'Opened (B)'; c = 'Reachable (C)' }[$k]) | $($st.median) | $($st.p90) | $($st.max) |"
    }
    $st = Get-Stats ($entries | ForEach-Object depth)
    Add "| Call depth | $($st.median) | $($st.p90) | $($st.max) |"
    $st = Get-Stats ($entries | ForEach-Object { $_.modules.Count })
    Add "| Modules on the call path | $($st.median) | $($st.p90) | $($st.max) |"
    Add
    Add '### Most expensive entry points (by Opened)'
    Add
    Add '| Entry point | Module | Needed | Opened | Reachable | Depth | Classes | Modules on path |'
    Add '|---|---|---|---|---|---|---|---|'
    foreach ($e in ($entries | Sort-Object { $_.b.tokens } -Descending | Select-Object -First 20)) {
        Add "| $($e.id) | $(ModName $e.module) | $($e.a.tokens) | $($e.b.tokens) | $($e.c.tokens) | $($e.depth) | $($e.classes) | $($e.modules.Count) |"
    }
    Add
}

Add '## Classes with the most dependencies'
Add
Add '| Class | Module | Dependencies | Used by | Lines |'
Add '|---|---|---|---|---|'
foreach ($n in ($graph.types | Sort-Object fanOut -Descending | Select-Object -First 20)) {
    Add "| $($n.name) | $(ModName $n.module) | $($n.fanOut) | $($n.fanIn) | $($n.lines) |"
}
Add

Add '## Module dependency matrix'
Add
Add 'Rows depend on columns; each cell counts class-to-class dependencies.'
Add
$ids = @($graph.modules | ForEach-Object id) + 'unassigned'
Add ('| | ' + (($ids | ForEach-Object { ModName $_ }) -join ' | ') + ' |')
Add ('|---' * ($ids.Count + 1) + '|')
foreach ($r in $ids) {
    $row = $graph.matrix.$r
    $cells = foreach ($c in $ids) { $v = if ($row) { $row.$c } else { $null }; if ($v) { if ($r -eq $c) { "($v)" } else { "$v" } } else { '' } }
    Add ("| **$(ModName $r)** | " + ($cells -join ' | ') + ' |')
}
Add

if ($gitStats) {
    Add "## Merged changes since $($gitStats.since)"
    Add
    Add "$($gitStats.changes) merged changes. Production excludes paths matching ``$($cfg.git.testPathPattern)``."
    Add
    Add '| Per change | Typical (median) | Worst 10% (p90) | Largest |'
    Add '|---|---|---|---|'
    Add "| Files | $($gitStats.files.median) | $($gitStats.files.p90) | $($gitStats.files.max) |"
    Add "| Projects | $($gitStats.projects.median) | $($gitStats.projects.p90) | $($gitStats.projects.max) |"
    Add "| Production files | $($gitStats.prodFiles.median) | $($gitStats.prodFiles.p90) | $($gitStats.prodFiles.max) |"
    Add "| Production projects | $($gitStats.prodProjects.median) | $($gitStats.prodProjects.p90) | $($gitStats.prodProjects.max) |"
    Add "| Lines changed | $($gitStats.linesChanged.median) | $($gitStats.linesChanged.p90) | $($gitStats.linesChanged.max) |"
    Add
}

Add '## Module mapping (for review)'
Add
Add 'Classes in the dependency graph, by module. Types without dependencies (DTOs, entities, enums) are left out.'
Add
foreach ($id in $ids) {
    $members = @($graph.types | Where-Object module -eq $id)
    if ($members.Count -eq 0) { continue }
    Add "### $(ModName $id) ($($members.Count))"
    Add
    foreach ($grp in ($members | Group-Object project | Sort-Object Name)) {
        Add "- **$($grp.Name):** $((($grp.Group | Sort-Object name | ForEach-Object name) | Select-Object -Unique) -join ', ')"
    }
    Add
}

if ($graph.ambiguities.Count -gt 0) {
    Add '## Ambiguous names'
    Add
    Add 'Each was counted as a dependency on every candidate.'
    Add
    foreach ($a in $graph.ambiguities) { Add "- $($a.name): $($a.candidates -join ', ')" }
    Add
}

[IO.File]::WriteAllText((Join-Path $OutDir 'report.md'), $sb.ToString())
Write-Host "Wrote $OutDir"
