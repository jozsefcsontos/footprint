#Requires -Version 7.4
<#
.SYNOPSIS
    Footprint: how much code you have to read to change one thing in a C# codebase, plus standard code metrics.

.DESCRIPTION
    Thin PowerShell wrapper around src/Footprint.cs (single-file .NET 10+ C# script using Roslyn).

    How much code do you have to read to change one thing? Per entry point (controller action, Razor Page handler,
    Minimal API endpoint, job, hosted service, handler):
      Code it runs       - the methods it executes, plus the data types (DTOs, entities, enums) they use
      Code you read      - the whole files those methods and types live in
      Code it depends on - the whole files of everything it is wired to through dependency injection
    in lines and in tokens. Tokens are estimated offline from characters: about 3.1 characters per token for
    current Claude models (set "model" in the config, or -Model), 4 for earlier Claude, OpenAI and Gemini models or
    when no model is named, or "charsPerToken" to set it yourself. Pass -ListModels to see the built-in models.

    Also: Visual Studio Code Metrics via Roslyn CodeAnalysisMetricData (Maintainability Index, Cyclomatic
    Complexity, Class Coupling, Depth of Inheritance, Source and Executable Lines), module dependencies and
    cycles, and git churn hotspots and merged-change spread.

    Offline by default: projects that were never restored are restored from the local NuGet cache only.
    Pass -Restore to let `dotnet restore` use your configured package sources (network).

    Writes a snapshot folder (<date>-<commit> next to the config file, or -OutDir):
      graph.json  - raw metrics, dependencies, cycles, call trees and git data
      report.md   - Markdown report
      index.html  - local interactive viewer (no server, nothing leaves the machine)
      config.json - copy of the config used for this run

.EXAMPLE
    pwsh ./footprint.ps1 -Repo C:/repos/my-app -Open
    pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Model gpt-5
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$Config,
    [string]$Repo,
    [string]$OutDir,
    [string]$Init,
    [string]$Name,
    [string]$Model,
    [switch]$Open,
    [switch]$ListModels,
    [switch]$Restore,
    [switch]$Force,
    [Parameter(Position = 0, ValueFromRemainingArguments)][string[]]$ArgsRest
)

$ErrorActionPreference = 'Stop'

# shown in the viewer and report.md, and written to graph.json; keep it in step with CHANGELOG.md
$FootprintVersion = '2.3.0'
$FootprintUrl = 'https://github.com/jozsefcsontos/footprint'
$Inv = [Globalization.CultureInfo]::InvariantCulture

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
        @('claude-haiku-5-5', 'Claude Haiku 5.5', 3.1, 1000000), @('claude-haiku-4-5', 'Claude Haiku 4.5', 4.0, 200000),
        @('gpt-5', 'GPT-5', 4.0, 400000), @('gpt-4.1', 'GPT-4.1', 4.0, 1000000), @('o3', 'OpenAI o3', 4.0, 200000),
        @('gemini-2.5-pro', 'Gemini 2.5 Pro', 4.0, 1000000), @('gemini-2.5-flash', 'Gemini 2.5 Flash', 4.0, 1000000))) {
    $Models[$m[0]] = [ordered]@{ id = $m[0]; name = $m[1]; charsPerToken = $m[2]; context = $m[3] }
}

if ($ListModels) {
    $Models.Values | ForEach-Object {
        $win = if ($_.context -ge 1000000) { "$([int]($_.context / 1000000))M" } else { "$([int]($_.context / 1000))K" }
        [pscustomobject]@{ Id = $_.id; Model = $_.name; CharsPerToken = $_.charsPerToken; ContextWindow = $win }
    } | Format-Table -AutoSize
    return
}

# The three context cost measures in plain words; graph.json keeps the keys needed / opened / reachable
$CostLabel = @{ needed = 'Code it runs'; opened = 'Code you read'; reachable = 'Code it depends on' }

function N($v) { if ($null -eq $v) { '' } else { [string]::Format($Inv, '{0:N0}', [double]$v) } }
function F1($v) { if ($null -eq $v) { '' } else { [string]::Format($Inv, '{0:0.0}', [double]$v) } }
function F2($v) { if ($null -eq $v) { '—' } else { [string]::Format($Inv, '{0:0.00}', [double]$v) } }

function Open-Viewer([string]$HtmlPath) {
    if ($IsWindows) { Invoke-Item $HtmlPath }
    elseif ($IsMacOS) { & open $HtmlPath }
    else { & xdg-open $HtmlPath }
}

function Get-Stats([double[]]$values) {
    if (-not $values -or $values.Count -eq 0) { return $null }
    $s = $values | Sort-Object
    $pick = { param($q) $s[[Math]::Min($s.Count - 1, [int][Math]::Floor($q * ($s.Count - 1) + 0.5))] }
    [ordered]@{ count = $s.Count; median = & $pick 0.5; p90 = & $pick 0.9; max = $s[-1] }
}

if (-not $Config -and -not $Repo -and -not $Init -and $ArgsRest.Count -eq 1) {
    if (Test-Path $ArgsRest[0] -PathType Container) { $Repo = $ArgsRest[0] }
    else { $Config = $ArgsRest[0] }
}

function New-StarterConfig([string]$RepoRoot, [string]$ConfigName, [string]$Path) {
    $repo = (Resolve-Path $RepoRoot).Path
    if (-not $ConfigName) { $ConfigName = (Split-Path $repo -Leaf).ToLowerInvariant() }
    $notes = [Collections.Generic.List[string]]::new()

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
    $notes.Add('One module per project. Edit "modules" and "moduleRules" (first match wins) to group by business module.')

    $files = foreach ($p in $code) {
        $dir = if ($p.Dir -eq '.') { $repo } else { Join-Path $repo $p.Dir }
        Get-ChildItem $dir -Recurse -Filter *.cs -File | Where-Object { $_.FullName -notmatch '[\\/](bin|obj|Migrations)[\\/]' }
    }
    function Count-Matches($pattern) { @($files | Select-String -Pattern $pattern -List).Count }
    $entries = [Collections.Generic.List[object]]::new()
    $lambdaDeps = $null
    $n = Count-Matches '\bclass\s+\w+Controller\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'controller'; name = 'Controller$'; methods = '.*' }); $notes.Add("Controllers: $n files.") }
    $n = Count-Matches ':\s*[^{]*PageModel\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'razor page'; baseList = 'PageModel\b'; methods = '^On(Get|Post|Put|Patch|Delete)\w*$' }); $notes.Add("Razor Pages: $n files.") }
    $mapCall = '\.Map(Get|Post|Put|Patch|Delete|Methods)\s*\('
    $n = @($files | Select-String -Pattern $mapCall -List | Where-Object { (Get-Content $_.Path -Raw) -match '\bclass\s+\w+' }).Count
    if ($n) {
        $entries.Add([ordered]@{ kind = 'endpoint'; contains = $mapCall; methods = '.*'; nonPublic = $true; granularity = 'class' })
        $lambdaDeps = '^Map(Get|Post|Put|Patch|Delete|Methods)?$'
        $notes.Add("Minimal API endpoints in classes: $n files.")
    }
    $n = Count-Matches '\bclass\s+\w+Job\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'job'; name = 'Job$'; methods = '.*'; nonPublic = $true; granularity = 'class' }); $notes.Add("Jobs: $n files.") }
    $n = Count-Matches ':\s*[^{]*\b(BackgroundService|IHostedService)\b'
    if ($n) { $entries.Add([ordered]@{ kind = 'hosted service'; baseList = '\b(BackgroundService|IHostedService)\b'; methods = '.*'; nonPublic = $true; granularity = 'class' }); $notes.Add("Hosted services: $n files.") }
    $handlerBase = '\b(IConsumer|INotificationHandler|IRequestHandler|IHandleMessages|I\w*EventHandler)\b'
    $n = Count-Matches (':\s*[^{]*' + $handlerBase)
    if ($n) { $entries.Add([ordered]@{ kind = 'message handler'; baseList = $handlerBase; methods = '^(Handle|HandleAsync|OnHandle|Consume|ConsumeAsync)$'; granularity = 'class' }); $notes.Add("Message and event handlers: $n files.") }
    if ($entries.Count -eq 0) { $notes.Add('No entry points detected: add rules to "entryPoints".') }

    $git = $null
    $hasGitCmd = $null -ne (Get-Command git -ErrorAction SilentlyContinue)
    if ($hasGitCmd -and $null -ne (git -C $repo rev-parse --verify HEAD 2>$null) -and $LASTEXITCODE -eq 0) {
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
    $repoResolved = (Resolve-Path $Init).Path
    $cfgName = if ($Name) { $Name } else { (Split-Path $repoResolved -Leaf).ToLowerInvariant() }
    if (-not $Config) { $Config = Join-Path $PSScriptRoot "out/$cfgName/$cfgName.json" }
    $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Config)
    if ((Test-Path $target) -and -not $Force) { throw "$target exists; pass -Force to overwrite it." }
    New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
    New-StarterConfig $repoResolved $cfgName $target
    return
}

if ($Repo) {
    $repoResolved = (Resolve-Path $Repo).Path
    $cfgName = if ($Name) { $Name } else { (Split-Path $repoResolved -Leaf).ToLowerInvariant() }
    if (-not $Config) { $Config = Join-Path $PSScriptRoot "out/$cfgName/$cfgName.json" }
    $target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Config)
    if ((-not (Test-Path $target)) -or $Force) {
        New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
        New-StarterConfig $repoResolved $cfgName $target
    }
    $Config = $target
}

if (-not $Config) {
    throw 'Pass -Repo <folder>, -Config <file>, or -Init <folder>.'
}

$configPath = (Resolve-Path $Config).Path
$cfg = Get-Content $configPath -Raw | ConvertFrom-Json
$cfgRoot = if ($cfg.root) { $cfg.root } else { '.' }
$root = [IO.Path]::GetFullPath($cfgRoot, (Split-Path $configPath))

# --- tokens: which model they are estimated for ---
$modelId = if ($Model) { $Model } else { $cfg.model }
$tokens = [ordered]@{ model = $null; modelName = $null; context = $null; charsPerToken = 4.0 }
if ($modelId) {
    if (-not $Models.Contains($modelId)) {
        throw "Unknown model '$modelId'. Pass -ListModels to see built-in models ($($Models.Keys -join ', ')), or leave out the model and set charsPerToken in the config."
    }
    $mi = $Models[$modelId]
    $tokens.model = $mi.id; $tokens.modelName = $mi.name; $tokens.context = $mi.context; $tokens.charsPerToken = $mi.charsPerToken
}
if (-not $Model -and $cfg.charsPerToken) {
    if ([double]$cfg.charsPerToken -le 0) { throw "charsPerToken must be greater than 0." }
    $tokens.charsPerToken = [double]$cfg.charsPerToken
}
$cpt = [string]::Format($Inv, '{0:0.##}', $tokens.charsPerToken)
$tokens.note = if ($tokens.model) { "estimated for $($tokens.modelName) at $cpt characters per token" } else { "estimated at $cpt characters per token" }

# --- verify .NET 10+ SDK ---
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet SDK 10.0 or later is required to run src/Footprint.cs.'
}

# --- run single-file C# analyzer (Roslyn MSBuildWorkspace + CodeAnalysisMetricData) ---
# The first run downloads the analyzer's own NuGet packages (Roslyn, MSBuild locator) once; later runs use the cache.
$sw = [Diagnostics.Stopwatch]::StartNew()
$tmpGraph = Join-Path ([IO.Path]::GetTempPath()) ("footprint-" + [guid]::NewGuid().ToString('n').Substring(0, 8) + '.json')
$analyzerCs = Join-Path $PSScriptRoot 'src/Footprint.cs'
$analyzerArgs = @($configPath, $tmpGraph, '--chars-per-token', $cpt)
if ($Restore) { $analyzerArgs += '--restore' }
try {
    & dotnet run $analyzerCs -- @analyzerArgs
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $tmpGraph)) {
        throw "Footprint.cs failed with exit code $LASTEXITCODE"
    }
    $graphJson = [IO.File]::ReadAllText($tmpGraph)
}
finally {
    if (Test-Path $tmpGraph) { Remove-Item $tmpGraph -Force }
}
$graph = $graphJson | ConvertFrom-Json -Depth 64
$t = $graph.totals
Write-Host "Analysed $($t.projects) project(s), $($t.files) files, $($t.types) types, $($t.methods) methods in $([int]$sw.Elapsed.TotalSeconds)s"
Write-Host "  MI: $($t.mi) (min method $($t.minMethodMi)) | CC: $($t.cc) (max method $($t.maxMethodCc)) | Coupling: avg $($t.avgCoupling), max $($t.maxCoupling) | Cycles: $($t.moduleCycles) module, $($t.classCycles) class"
$allEntries = @($graph.entries)
if ($allEntries.Count -gt 0) {
    $med = { param($k, $u) (Get-Stats ($allEntries | ForEach-Object { $_.$k.$u })).median }
    $mfiles = (Get-Stats ($allEntries | ForEach-Object { $_.opened.files.Count })).median
    Write-Host "  To change a typical feature you read $(N (& $med opened lines)) lines in $(N $mfiles) files; $(N (& $med needed lines)) of them run; it depends on $(N (& $med reachable lines)) lines. (median of $($allEntries.Count) entry points)"
}
if ($t.unassigned -gt 0) { Write-Host "  Unassigned types: $($t.unassigned)" }
if ($t.compileErrors -gt 0) {
    Write-Warning "$($t.compileErrors) compile error(s) in $(@($graph.diagnostics).Count) project(s): call trees, dependencies and metrics miss whatever did not resolve. See report.md. Projects that were never restored need -Restore or ``dotnet restore``."
}
if (@($graph.warnings).Count -gt 0) { Write-Host "  Workspace warnings: $(@($graph.warnings).Count) (see graph.json)" }

# --- git: commit identity, PR spread, and per-file churn hotspots ---
$hasGit = $null -ne (Get-Command git -ErrorAction SilentlyContinue)
$isGit = $hasGit -and $null -ne (git -C $root rev-parse --verify HEAD 2>$null) -and $LASTEXITCODE -eq 0
$commit = if ($isGit) { git -C $root rev-parse --short HEAD } else { 'n/a' }
$commitDate = if ($isGit) { git -C $root log -1 --format=%ad --date=short } else { $null }

$changes = @()
$hotspots = @()
if ($isGit -and $cfg.git) {
    $since = $cfg.git.since
    $msg = if ($cfg.git.messagePattern) { $cfg.git.messagePattern } else { '.' }
    $testPattern = $cfg.git.testPathPattern
    $prodPattern = $cfg.git.productionPathPattern

    $gitTop = (git -C $root rev-parse --show-toplevel).Replace('\', '/').TrimEnd('/')
    $rootNorm = $root.Replace('\', '/').TrimEnd('/')
    $rootPrefix = if ($rootNorm.Length -gt $gitTop.Length -and $rootNorm.StartsWith($gitTop + '/', [StringComparison]::OrdinalIgnoreCase)) {
        $rootNorm.Substring($gitTop.Length + 1) + '/'
    } else { '' }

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

    # 1. Merged changes / PR spread
    $gitChangesArgs = @('-C', $root, 'log', '--first-parent', '-m')
    if ($since) { $gitChangesArgs += "--since=$since" }
    $gitChangesArgs += @('--numstat', '--format=@@@%h|%ad|%s', '--date=short', 'HEAD')
    $current = $null
    $lines = git @gitChangesArgs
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
        if ($path -match '=>') { $path = ((($path -replace '\{[^}]*=> ([^}]*)\}', '$1') -replace '^.* => ', '') -replace '//+', '/').TrimStart('/') }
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

    # 2. Per-file code churn (combined with complexity for standard Refactoring Hotspots)
    $churnCommits = @{}
    $churnLines = @{}
    $gitChurnArgs = @('-C', $root, 'log', '--no-merges')
    if ($since) { $gitChurnArgs += "--since=$since" }
    $gitChurnArgs += @('--numstat', '--format=@@@%h', 'HEAD')
    $churnLog = git @gitChurnArgs
    $seenInCommit = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($line in $churnLog) {
        if ($line.StartsWith('@@@')) { $seenInCommit.Clear(); continue }
        if (-not $line) { continue }
        $parts = $line -split "`t"
        if ($parts.Count -lt 3) { continue }
        $p = $parts[2]
        if ($p -match '=>') { $p = ((($p -replace '\{[^}]*=> ([^}]*)\}', '$1') -replace '^.* => ', '') -replace '//+', '/').TrimStart('/') }
        if ($rootPrefix) {
            if (-not $p.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) { continue }
            $p = $p.Substring($rootPrefix.Length)
        }
        if ($seenInCommit.Add($p)) { $churnCommits[$p] = 1 + [int]$churnCommits[$p] }
        if ($parts[0] -match '^\d+$') { $churnLines[$p] = [int]$churnLines[$p] + [int]$parts[0] + [int]$parts[1] }
    }

    $hotspots = @($graph.files | Where-Object { $churnCommits.ContainsKey($_.path) } | ForEach-Object {
            $cm = [int]$churnCommits[$_.path]
            $cl = [int]$churnLines[$_.path]
            $score = $cm * [Math]::Max(1, [int]$_.sumCc)
            [ordered]@{
                path         = $_.path
                project      = $_.project
                module       = $_.module
                commits      = $cm
                linesChanged = $cl
                sourceLines  = $_.sourceLines
                sumCc        = $_.sumCc
                maxCc        = $_.maxCc
                minMi        = $_.minMi
                score        = $score
            }
        } | Sort-Object { $_.score }, { $_.commits }, { $_.maxCc } -Descending)
}

$gitStats = $null
if ($changes.Count -gt 0 -or $hotspots.Count -gt 0) {
    $gitStats = [ordered]@{
        since        = $cfg.git.since
        changes      = $changes.Count
        files        = Get-Stats ($changes | ForEach-Object fileCount)
        projects     = Get-Stats ($changes | ForEach-Object projectCount)
        prodFiles    = Get-Stats ($changes | ForEach-Object prodFileCount)
        prodProjects = Get-Stats ($changes | ForEach-Object prodProjectCount)
        linesChanged = Get-Stats ($changes | ForEach-Object lines)
        hotspots     = $hotspots.Count
    }
}

# --- output folder ---
if (-not $OutDir) {
    $stamp = (Get-Date -Format 'yyyy-MM-dd') + "-$commit"
    $OutDir = Join-Path (Split-Path $configPath) $stamp
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Copy-Item $configPath (Join-Path $OutDir 'config.json') -Force

$meta = [ordered]@{
    name        = $cfg.name
    root        = $cfg.root
    commit      = $commit
    commitDate  = $commitDate
    generatedAt = (Get-Date -Format 'yyyy-MM-dd HH:mm')
    version     = $FootprintVersion
    url         = $FootprintUrl
    config      = Split-Path $configPath -Leaf
    tokens      = $tokens
    git         = $gitStats
    changes     = $changes
    hotspots    = $hotspots
}
$metaJson = $meta | ConvertTo-Json -Depth 10 -Compress
$data = '{"meta":' + $metaJson + ',"graph":' + $graphJson + '}'
[IO.File]::WriteAllText((Join-Path $OutDir 'graph.json'), $data)

$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src/viewer.html'))
$safeData = $data.Replace('</', '<\/')
[IO.File]::WriteAllText((Join-Path $OutDir 'index.html'), $template.Replace('/*__DATA__*/null', $safeData))

# --- report.md (clean standard engineering tables, no prose essays) ---
$moduleName = @{}
foreach ($m in $graph.modules) { $moduleName[$m.id] = $m.name }
$moduleName['unassigned'] = 'Unassigned'
function ModName($id) { if ($moduleName.ContainsKey($id)) { $moduleName[$id] } else { $id } }
function MiBadge($mi) { if ($mi -lt 10) { "$mi (Red)" } elseif ($mi -lt 20) { "$mi (Yellow)" } else { "$mi (Green)" } }
function CcBadge($cc) { if ($cc -gt 20) { "$cc (Red)" } elseif ($cc -gt 10) { "$cc (Yellow)" } else { "$cc" } }

$sb = [Text.StringBuilder]::new()
function Add([string]$s = '') { [void]$sb.AppendLine($s) }

Add "# Footprint: $($cfg.name)"
Add
$commitDateNote = if ($commitDate) { " ($commitDate)" } else { '' }
Add "Commit ``$commit``$commitDateNote, generated $($meta.generatedAt) by [Footprint $FootprintVersion]($FootprintUrl) from ``$($meta.config)``."
Add "Code metrics: Roslyn ``CodeAnalysisMetricData`` (Visual Studio formulas). Tokens: $($tokens.note)."
Add

if ($t.compileErrors -gt 0) {
    Add '> [!WARNING]'
    Add "> **The code did not compile: $(N $t.compileErrors) error(s).** Calls, dependencies and types that did not resolve are missing, so the numbers below are lower than they should be. Restore and build the solution (or run with ``-Restore``) and run again."
    Add '>'
    foreach ($d in $graph.diagnostics) {
        Add "> - **$($d.project)**: $(N $d.errors) error(s), e.g. ``$(($d.samples | Select-Object -First 1) -replace '`', "'")``"
    }
    Add
}

Add '## Summary'
Add
Add '| Metric | Value | Status / Detail |'
Add '|---|---:|---|'
Add "| Projects / Files | $(N $t.projects) / $(N $t.files) | $(N $t.types) types ($(N $t.publicTypes) public), $(N $t.methods) methods |"
Add "| Source / Executable lines | $(N $t.sourceLines) / $(N $t.executableLines) | $(N $t.lines) physical lines, $(N $t.tokens) tokens |"
Add "| Maintainability Index (0-100) | $(N $t.mi) | Lowest method: $(MiBadge $t.minMethodMi); Red (<10): $($t.miRed), Yellow (10-19): $($t.miYellow), Green (20+): $($t.miGreen) |"
Add "| Cyclomatic Complexity | $(N $t.cc) | Max method: $(CcBadge $t.maxMethodCc); Red (>20): $($t.ccRed), Yellow (11-20): $($t.ccYellow) |"
Add "| Class Coupling | avg $(F1 $t.avgCoupling) / max $(N $t.maxCoupling) | Red (>30): $($t.couplingRed), Yellow (16-30): $($t.couplingYellow) |"
Add "| Max Depth of Inheritance | $(N $t.maxDit) | Red (6+): $($t.ditRed) |"
Add "| Dependencies (DI / endpoint) | $(N $t.edges) | Cross-module: $(N $t.crossModuleEdges) |"
Add "| Dependency cycles | $($t.moduleCycles) module / $($t.classCycles) class | $(if ($t.moduleCycles -eq 0 -and $t.classCycles -eq 0) { 'None' } else { 'Circular dependencies found' }) |"
Add "| Entry points | $(N $t.entryPoints) | |"
foreach ($c in $graph.counters) { Add "| $($c.label) | $(N $c.count) | |" }
Add

$entries = @($graph.entries)
if ($entries.Count -gt 0) {
    $ml = { param($k) (Get-Stats ($entries | ForEach-Object { $_.$k.lines })).median }
    $mf = (Get-Stats ($entries | ForEach-Object { $_.opened.files.Count })).median
    Add '## How much code do you have to read to change one thing?'
    Add
    Add "To change a typical feature you read **$(N (& $ml opened)) lines in $(N $mf) files**. Only **$(N (& $ml needed)) lines** of that actually run for the feature. Through its dependencies it is wired to **$(N (& $ml reachable)) lines** that a change could affect. Smaller is better."
    Add
    Add '- **Code it runs**: the methods the feature executes (following calls through interfaces) plus the data types they use.'
    Add '- **Code you read**: the whole files those methods and types live in: what you open to follow the feature.'
    Add '- **Code it depends on**: the whole files of everything the feature is wired to through dependency injection, called or not.'
    Add
    Add '"Typical" is the median of all entry points (controller actions, endpoints, jobs, handlers). The viewer''s Guide tab explains the measures with an example.'
    Add
    Add '| Measure | Typical (median) | Worst 10% (p90) | Largest |'
    Add '|---|---:|---:|---:|'
    foreach ($k in 'needed', 'opened', 'reachable') {
        $sl = Get-Stats ($entries | ForEach-Object { $_.$k.lines })
        $st = Get-Stats ($entries | ForEach-Object { $_.$k.tokens })
        Add "| $($CostLabel[$k]) | $(N $sl.median) lines, $(N $st.median) tokens | $(N $sl.p90) lines, $(N $st.p90) tokens | $(N $sl.max) lines, $(N $st.max) tokens |"
    }
    $st = Get-Stats ($entries | ForEach-Object { $_.opened.files.Count })
    Add "| Files you read | $($st.median) | $($st.p90) | $($st.max) |"
    $st = Get-Stats ($entries | ForEach-Object depth)
    Add "| Call depth | $($st.median) | $($st.p90) | $($st.max) |"
    $st = Get-Stats ($entries | ForEach-Object { $_.modules.Count })
    Add "| Modules on the call path | $($st.median) | $($st.p90) | $($st.max) |"
    Add
    if ($tokens.context) {
        $maxOpened = ($entries | Measure-Object { $_.opened.tokens } -Maximum).Maximum
        Add "For an AI coding agent: the largest amount of code you read is $(F1 (100.0 * $maxOpened / $tokens.context))% of the $(N $tokens.context)-token context window of $($tokens.modelName)."
        Add
    }
    Add '### The most expensive entry points'
    Add
    Add '| Entry point | Module | Code it runs | Code you read | Code it depends on | Files you read | Depth | Classes | Modules |'
    Add '|---|---|---:|---:|---:|---:|---:|---:|---:|'
    foreach ($e in ($entries | Sort-Object { $_.opened.tokens } -Descending | Select-Object -First 20)) {
        Add "| ``$($e.id)`` | $(ModName $e.module) | $(N $e.needed.lines) lines / $(N $e.needed.tokens) tk | $(N $e.opened.lines) / $(N $e.opened.tokens) tk | $(N $e.reachable.lines) / $(N $e.reachable.tokens) tk | $($e.opened.files.Count) | $($e.depth) | $($e.classes) | $($e.modules.Count) |"
    }
    Add
    $leverage = @($graph.types | Where-Object { $_.reachEntries -gt 0 -and -not $_.isEntryPoint } | Sort-Object { -$_.reachEntries }, { -$_.lines } | Select-Object -First 10)
    if ($leverage.Count -gt 0) {
        Add '### Classes reached by the most entry points'
        Add
        Add 'A change to one of these classes can affect every entry point that reaches it through its dependencies.'
        Add
        Add '| Class | Module | Entry points | Lines | MI | CC |'
        Add '|---|---|---:|---:|---:|---:|'
        foreach ($c in $leverage) { Add "| ``$($c.name)`` | $(ModName $c.module) | $($c.reachEntries) of $($entries.Count) | $(N $c.lines) | $($c.mi) | $($c.cc) |" }
        Add
    }
}

if (@($graph.assemblies).Count -gt 0) {
    Add '## Assemblies'
    Add
    Add '| Project | MI (0-100) | Cyclomatic Complexity | Class Coupling | Depth of Inheritance | Source Lines | Executable Lines |'
    Add '|---|---:|---:|---:|---:|---:|---:|'
    foreach ($a in $graph.assemblies) {
        $mark = if ($a.approximate) { ' ≈' } else { '' }
        Add "| $($a.project)$mark | $($a.mi) | $(N $a.cc) | $(N $a.coupling) | $($a.dit) | $(N $a.sourceLines) | $(N $a.executableLines) |"
    }
    Add
    if (@($graph.assemblies | Where-Object approximate).Count -gt 0) {
        Add '≈ Some of this project''s files are left out by the include/exclude rules, so its row is rolled up from the included types (MI averaged, coupling as the union of coupled types). Visual Studio would show different numbers for the whole assembly.'
        Add
    }
    Add 'The overall Maintainability Index in the summary is the average of the assemblies'' MI.'
    Add
}

if (@($graph.modules).Count -gt 0) {
    Add '## Modules'
    Add
    Add '| Module | Types | Methods | MI | CC | Max Method CC | Coupling | Ca | Ce | Instability | Crossings Out | Cycle |'
    Add '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|'
    foreach ($m in $graph.modules) {
        $lbl = if ($m.shared) { "$($m.name) *(shared)*" } else { $m.name }
        Add "| $lbl | $($m.types) | $($m.methods) | $($m.mi) | $(N $m.cc) | $($m.maxMethodCc) | $($m.coupling) | $($m.ca) | $($m.ce) | $(F2 $m.instability) | $($m.crossOut) | $(if ($m.inCycle) { 'Yes' } else { 'No' }) |"
    }
    Add
}

$methods = @($graph.methods | Where-Object { $_.kind -ne 'property' })
if ($methods.Count -gt 0) {
    Add '## Lowest Maintainability Index (Methods)'
    Add
    Add '| Method | Module | MI | CC | Coupling | Exec Lines | Location |'
    Add '|---|---|---:|---:|---:|---:|---|'
    foreach ($m in ($methods | Sort-Object mi, { -$_.cc } | Select-Object -First 20)) {
        Add "| ``$($m.typeName).$($m.name)`` | $(ModName $m.module) | $(MiBadge $m.mi) | $($m.cc) | $($m.coupling) | $($m.executableLines) | $($m.file):$($m.line) |"
    }
    Add

    Add '## Highest Cyclomatic Complexity (Methods)'
    Add
    Add '| Method | Module | CC | MI | Coupling | Exec Lines | Location |'
    Add '|---|---|---:|---:|---:|---:|---|'
    foreach ($m in ($methods | Sort-Object { -$_.cc }, mi | Select-Object -First 20)) {
        Add "| ``$($m.typeName).$($m.name)`` | $(ModName $m.module) | $(CcBadge $m.cc) | $($m.mi) | $($m.coupling) | $($m.executableLines) | $($m.file):$($m.line) |"
    }
    Add
}

$classes = @($graph.types | Where-Object { $_.kind -ne 'enum' })
if ($classes.Count -gt 0) {
    Add '## Highest Class Coupling (Classes)'
    Add
    Add '| Class | Module | Coupling | MI | CC | DIT | Fan-Out | Fan-In | Exec Lines |'
    Add '|---|---|---:|---:|---:|---:|---:|---:|---:|'
    foreach ($c in ($classes | Sort-Object { -$_.coupling }, { -$_.fanOut } | Select-Object -First 20)) {
        Add "| ``$($c.name)`` | $(ModName $c.module) | $($c.coupling) | $($c.mi) | $($c.cc) | $($c.dit) | $($c.fanOut) | $($c.fanIn) | $($c.executableLines) |"
    }
    Add
}

Add '## Dependency Cycles'
Add
$modCycles = @($graph.cycles.modules)
$clsCycles = @($graph.cycles.classes)
if ($modCycles.Count -eq 0 -and $clsCycles.Count -eq 0) {
    Add 'None.'
    Add
} else {
    if ($modCycles.Count -gt 0) {
        Add '### Module cycles'
        Add
        foreach ($cyc in $modCycles) { Add "- $(($cyc | ForEach-Object { ModName $_ }) -join ' <-> ')" }
        Add
    }
    if ($clsCycles.Count -gt 0) {
        Add '### Class cycles'
        Add
        foreach ($cyc in $clsCycles) { Add "- $($cyc -join ' <-> ')" }
        Add
    }
}

Add '## Module Dependency Matrix'
Add
$sharedIds = @($graph.modules | Where-Object shared | ForEach-Object id)
$matrixNote = 'Rows depend on columns; each cell counts class-to-class dependencies.'
if ($sharedIds.Count -gt 0) { $matrixNote += ' Columns marked *(shared)* do not count as module crossings.' }
Add $matrixNote
Add
$ids = @($graph.modules | ForEach-Object id)
$matrixIds = @($ids | Where-Object {
        $id = $_
        ($null -ne $graph.matrix.$id) -or ($graph.matrix.PSObject.Properties | Where-Object { $null -ne $_.Value.$id }).Count -gt 0
    })
if ($matrixIds.Count -eq 0) { $matrixIds = $ids }
$colHdr = { param($id) if ($id -in $sharedIds) { "$(ModName $id) *(shared)*" } else { ModName $id } }
Add ('| | ' + (($matrixIds | ForEach-Object { & $colHdr $_ }) -join ' | ') + ' |')
Add ('|---' * ($matrixIds.Count + 1) + '|')
foreach ($r in $matrixIds) {
    $row = $graph.matrix.$r
    $cells = foreach ($c in $matrixIds) { $v = if ($row) { $row.$c } else { $null }; if ($v) { if ($r -eq $c) { "($v)" } else { "$v" } } else { '' } }
    Add ("| **$(ModName $r)** | " + ($cells -join ' | ') + ' |')
}
Add

if ($entries.Count -gt 0) {
    Add '## Entry Points (complexity)'
    Add
    Add '| Entry point | Kind | Module | Depth | Methods | Classes | Modules | Total CC | Lowest MI | Exec Lines |'
    Add '|---|---|---|---:|---:|---:|---:|---:|---:|---:|'
    foreach ($e in ($entries | Sort-Object { -$_.totalCc }, { -$_.depth } | Select-Object -First 25)) {
        Add "| ``$($e.id)`` | $($e.kind) | $(ModName $e.module) | $($e.depth) | $($e.methods) | $($e.classes) | $($e.modules.Count) | $($e.totalCc) | $($e.minMi) | $($e.executableLines) |"
    }
    Add
}

function Get-CodeList($items) { @($items | ForEach-Object { '`' + ($_ -replace '`\d+', '') + '`' }) -join ', ' }
$entities = @($graph.entities)
if ($entities.Count -gt 0 -and $entries.Count -gt 0) {
    $usedBy = @{}
    foreach ($e in $entries) {
        foreach ($x in @($e.entities)) {
            if (-not $usedBy.ContainsKey($x.id)) { $usedBy[$x.id] = [Collections.Generic.List[object]]::new() }
            $usedBy[$x.id].Add([pscustomobject]@{ entry = $e.id; ops = $x.ops })
        }
    }
    Add '## Entities (EF Core)'
    Add
    Add 'How many entry points create, read, update and delete each entity, and which ones write it. The full entity × entry point matrix is in the viewer (Data tab) and in `graph.json` (`entries[].entities`).'
    Add
    Add '| Entity | Module | DbContext | Create | Read | Update | Delete | Written by |'
    Add '|---|---|---|---:|---:|---:|---:|---|'
    foreach ($x in ($entities | Where-Object { $usedBy.ContainsKey($_.id) } | Sort-Object { -$_.writers }, { -$_.reads }, id)) {
        $writers = @($usedBy[$x.id] | Where-Object ops -ne 'R' | ForEach-Object { "``$($_.entry)`` ($($_.ops))" })
        $by = if ($writers.Count -eq 0) { 'only read' } else { (@($writers | Select-Object -First 8) -join ', ') + $(if ($writers.Count -gt 8) { " and $($writers.Count - 8) more" }) }
        Add "| ``$($x.name)`` | $(ModName $x.module) | $($x.dbContexts -join ', ') | $($x.creates) | $($x.reads) | $($x.updates) | $($x.deletes) | $by |"
    }
    Add
    $unused = @($entities | Where-Object { -not $usedBy.ContainsKey($_.id) })
    if ($unused.Count -gt 0) { Add "Not used by any entry point: $(Get-CodeList $unused.name)."; Add }
    $rawSql = @($entries | ForEach-Object { $_.rawSql } | Where-Object { $_ } | Sort-Object -Unique)
    if ($rawSql.Count -gt 0) { Add "These methods run SQL text, which Footprint does not read, so the table can miss what they touch: $(Get-CodeList $rawSql)."; Add }
    $openSets = @($entries | ForEach-Object { $_.openSets } | Where-Object { $_ } | Sort-Object -Unique)
    if ($openSets.Count -gt 0) { Add "These generic methods work on an entity type Footprint could not determine: $(Get-CodeList $openSets)."; Add }
    $wide = @($entries | Where-Object { @($_.wideCalls).Count -gt 0 })
    if ($wide.Count -gt 0) {
        $uncertain = @($entries | Where-Object { @($_.uncertainEntities | Where-Object ops -ne 'R').Count -gt 0 }).Count
        $sites = @($wide | ForEach-Object { $_.wideCalls } | Group-Object call | ForEach-Object { [pscustomobject]@{ call = $_.Name; targets = ($_.Group | Measure-Object targets -Maximum).Maximum; entries = $_.Count } } | Sort-Object { -$_.entries }, call)
        Add "$($wide.Count) entry point(s) reach a call that can land in more than $($graph.wideDispatch) classes. What is found only behind such a call may or may not run: $uncertain entry point(s) have writes that are uncertain for this reason, and the table leaves them out (``uncertainEntities`` in ``graph.json``). The most common:"
        Add
        Add '| Call | Possible classes | Entry points |'
        Add '|---|---:|---:|'
        foreach ($s in ($sites | Select-Object -First 10)) { Add "| ``$(($s.call -replace '`\d+', ''))`` | $($s.targets) | $($s.entries) |" }
        Add
    }
}

if ($gitStats) {
    Add "## Git History (since $($gitStats.since))"
    Add
    if ($gitStats.changes -gt 0) {
        Add "### Merged changes ($($gitStats.changes))"
        Add
        Add '| Per change | Median | p90 | Max |'
        Add '|---|---:|---:|---:|'
        Add "| Files | $($gitStats.files.median) | $($gitStats.files.p90) | $($gitStats.files.max) |"
        Add "| Projects | $($gitStats.projects.median) | $($gitStats.projects.p90) | $($gitStats.projects.max) |"
        Add "| Production files | $($gitStats.prodFiles.median) | $($gitStats.prodFiles.p90) | $($gitStats.prodFiles.max) |"
        Add "| Production projects | $($gitStats.prodProjects.median) | $($gitStats.prodProjects.p90) | $($gitStats.prodProjects.max) |"
        Add "| Lines changed | $($gitStats.linesChanged.median) | $($gitStats.linesChanged.p90) | $($gitStats.linesChanged.max) |"
        Add
    }
    if ($hotspots.Count -gt 0) {
        Add '### Refactoring Hotspots (Churn x Complexity)'
        Add
        Add '| File | Commits | Lines Changed | Sum CC | Max CC | Lowest MI | Score |'
        Add '|---|---:|---:|---:|---:|---:|---:|'
        foreach ($h in ($hotspots | Select-Object -First 15)) {
            Add "| ``$($h.path)`` | $($h.commits) | $(N $h.linesChanged) | $($h.sumCc) | $($h.maxCc) | $($h.minMi) | $(N $h.score) |"
        }
        Add
    }
}

[IO.File]::WriteAllText((Join-Path $OutDir 'report.md'), $sb.ToString())
$viewerPath = Join-Path $OutDir 'index.html'
Write-Host "Wrote $OutDir"
Write-Host "  Viewer: $viewerPath"
if ($Open) { Open-Viewer $viewerPath }
