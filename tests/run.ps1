#Requires -Version 7.4
<#
.SYNOPSIS
    Runs footprint.ps1 (1.0.0) on tests/shop and examples/ and verifies standard Visual Studio Code Metrics,
    semantic dependencies, cycle detection, entry point call trees, git churn/PR spread, -Repo and -Compare.

.EXAMPLE
    pwsh ./tests/run.ps1
    pwsh ./tests/run.ps1 -Keep
#>
param([switch]$Keep)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ('footprint-test-' + [guid]::NewGuid().ToString('n').Substring(0, 8))
$shop = Join-Path $work 'shop'

$script:failures = [Collections.Generic.List[string]]::new()
$script:checks = 0
function Check([string]$what, $actual, $expected) {
    $script:checks++
    $a = @($actual | ForEach-Object { "$_" }) -join ', '
    $e = @($expected | ForEach-Object { "$_" }) -join ', '
    if ($a -cne $e) { $script:failures.Add("$what`n    expected: $e`n    actual:   $a") }
}
function CheckSet([string]$what, $actual, $expected) {
    Check $what @($actual | Sort-Object) @($expected | Sort-Object)
}
function Invoke-Git {
    git -C $shop -c user.name=footprint-test -c user.email=test@example.invalid -c commit.gpgsign=false -c core.autocrlf=false @args | Out-Null
    if ($LASTEXITCODE) { throw "git $args failed" }
}
function Touch([string[]]$paths) {
    foreach ($p in $paths) { [IO.File]::AppendAllText((Join-Path $shop $p), "// changed`n") }
}

try {
    # --- build a temp git repo from tests/shop (skipping any bin/obj folders) ---
    New-Item -ItemType Directory $work | Out-Null
    Copy-Item (Join-Path $PSScriptRoot 'shop') $shop -Recurse
    Get-ChildItem $shop -Recurse -Directory | Where-Object { $_.Name -in 'bin', 'obj' } | Remove-Item -Recurse -Force
    Copy-Item (Join-Path $PSScriptRoot 'shop.json') (Join-Path $work 'shop.json')
    [IO.File]::WriteAllText((Join-Path $shop '.gitignore'), "bin/`nobj/`n")

    Invoke-Git init -q -b main
    Invoke-Git add -A
    Invoke-Git commit -q -m 'Initial commit'

    Invoke-Git switch -q -c feature1
    Touch 'src/Shop.Ordering/OrderService.cs', 'src/Shop.Catalog/ProductService.cs', 'tests/Shop.Tests/OrderServiceTests.cs'
    Invoke-Git commit -q -am 'Place orders'
    Invoke-Git switch -q main
    Invoke-Git merge -q --no-ff -m 'Merge pull request #1 from dev/feature1' feature1

    Invoke-Git switch -q -c feature2
    Touch 'src/Shop.Api/Controllers/OrdersController.cs'
    [IO.File]::WriteAllText((Join-Path $shop 'README.md'), "# Shop`n")
    Invoke-Git add -A
    Invoke-Git commit -q -m 'Ping'
    Invoke-Git switch -q main
    Invoke-Git merge -q --no-ff -m 'Merge pull request #2 from dev/feature2' feature2

    Touch 'src/Shop.Shared/IClock.cs'
    Invoke-Git commit -q -am 'Fix a typo'

    # --- run footprint.ps1 ---
    $out = Join-Path $work 'out'
    $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'shop.json') -OutDir $out 2>&1
    if ($LASTEXITCODE) { throw "footprint.ps1 failed:`n$($log -join "`n")" }
    $data = Get-Content (Join-Path $out 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    $g = $data.graph
    $meta = $data.meta
    $md = Get-Content (Join-Path $out 'report.md') -Raw

    foreach ($f in 'index.html', 'report.md', 'config.json', 'graph.json') {
        Check "$f written" (Test-Path (Join-Path $out $f)) $true
    }
    $version = [regex]::Match((Get-Content (Join-Path $repo 'footprint.ps1') -Raw), "\`$FootprintVersion = '([^']+)'").Groups[1].Value
    Check 'version is 1.0.0' $version '1.0.0'
    Check 'version in graph.json' $meta.version $version
    Check 'version in report.md' ($md.Contains("by [Footprint $version](https://github.com/jozsefcsontos/footprint)")) $true
    Check 'no invented AI tokens or Needed/Opened/Reachable in report.md' ($md -match '\btokens\b|Needed|Reachable|Why it matters') $false
    Check 'config.json matches input config' (Get-Content (Join-Path $out 'config.json') -Raw) (Get-Content (Join-Path $work 'shop.json') -Raw)

    # --- totals & Visual Studio Code Metrics ---
    $t = $g.totals
    Check 'projects' $t.projects 5
    Check 'files' $t.files 19
    Check 'types' $t.types 19
    Check 'interfaces' $t.interfaces 5
    Check 'classes in dependency graph' $t.nodes 10
    Check 'dependencies' $t.edges 12
    Check 'cross-module dependencies' $t.crossModuleEdges 11
    Check 'entry points' $t.entryPoints 6
    Check 'unassigned types' $t.unassigned 0
    Check 'no module cycles in tests/shop' $t.moduleCycles 0
    Check 'no class cycles in tests/shop' $t.classCycles 0
    Check 'MI in valid 0-100 range' ($t.mi -ge 0 -and $t.mi -le 100) $true
    Check 'CC > 0' ($t.cc -gt 0) $true
    Check 'sourceLines > executableLines > 0' ($t.sourceLines -gt $t.executableLines -and $t.executableLines -gt 0) $true
    Check 'assemblies count' @($g.assemblies).Count 5

    # --- per-type exact VS metrics & semantic dependencies ---
    $type = @{}
    foreach ($n in $g.types) { $type[$n.name] = $n }
    $depClasses = @($g.types | Where-Object inDepGraph | ForEach-Object name)
    CheckSet 'dependency graph classes' $depClasses 'CatalogEndpoints', 'CleanupJob', 'ConsoleLogSink', 'OrderRepository', 'OrderService', 'OrdersController', 'ProductEndpoints', 'ProductService', 'ShopDbContext', 'SystemClock'

    Check 'ShopDbContext module (rule by name)' $type.ShopDbContext.module 'data'
    Check 'ShopDbContext isDbContext' $type.ShopDbContext.isDbContext $true
    Check 'ShopDbContext DIT (ShopDbContext -> DbContext -> object)' $type.ShopDbContext.dit 2
    Check 'OrdersController DIT (OrdersController -> ControllerBase -> object)' $type.OrdersController.dit 2
    Check 'OrderService module (rule by project)' $type.OrderService.module 'ordering'
    Check 'OrderService fan-out (Lazy<IClock> unwrapped + project global using)' $type.OrderService.fanOut 4
    Check 'ProductService fan-in (ctor + 2 Minimal API lambdas)' $type.ProductService.fanIn 3
    Check 'ShopDbContext fan-in' $type.ShopDbContext.fanIn 2
    Check 'CleanupJob fan-out' $type.CleanupJob.fanOut 2
    Check 'OrderService MI in 0-100' ($type.OrderService.mi -ge 50 -and $type.OrderService.mi -le 100) $true
    Check 'OrderService coupling > 0' ($type.OrderService.coupling -ge 4) $true

    # Cyclomatic complexity of OrdersController.Sweep (has 1 if branch -> CC = 2)
    $sweep = @($g.methods | Where-Object { $_.typeName -eq 'OrdersController' -and $_.name -eq 'Sweep' })[0]
    Check 'OrdersController.Sweep exact CC = 2 (1 if branch)' $sweep.cc 2
    $ping = @($g.methods | Where-Object { $_.typeName -eq 'OrdersController' -and $_.name -eq 'Ping' })[0]
    Check 'OrdersController.Ping exact CC = 1 (no branches)' $ping.cc 1

    # Lambda dependency edge
    $edgeKinds = @($g.edges | Where-Object { $_.from -eq 'Shop.Api.Endpoints.CatalogEndpoints' } | ForEach-Object { "$($_.to) via $($_.via) ($($_.kind))" })
    Check 'endpoint lambda dependency' $edgeKinds 'Shop.Catalog.ProductService via Shop.Catalog.IProductService (lambda)'

    # Module matrix & Robert C. Martin metrics
    $m = $g.matrix
    Check 'matrix api -> ordering' $m.api.ordering 2
    Check 'matrix api -> catalog' $m.api.catalog 2
    Check 'matrix api -> shared' $m.api.shared 1
    Check 'matrix ordering -> ordering' $m.ordering.ordering 1
    Check 'matrix ordering -> catalog' $m.ordering.catalog 1
    Check 'matrix ordering -> shared' $m.ordering.shared 2
    Check 'matrix ordering -> data' $m.ordering.data 1
    Check 'matrix catalog -> data' $m.catalog.data 1
    Check 'matrix catalog -> shared' $m.catalog.shared 1

    $modById = @{}
    foreach ($mo in $g.modules) { $modById[$mo.id] = $mo }
    Check 'shared module instability = 0 (only incoming deps)' $modById.shared.instability 0
    Check 'api module instability = 1 (only outgoing deps)' $modById.api.instability 1

    # Counters
    $counter = @{}
    foreach ($c in $g.counters) { $counter[$c.label] = $c }
    Check 'counter Repositories' $counter['Repositories'].items 'OrderRepository'
    Check 'counter Repositories that call SaveChanges' $counter['Repositories that call SaveChanges'].count 1
    CheckSet 'counter Classes that depend on ILogSink' $counter['Classes that depend on ILogSink'].items 'CleanupJob', 'OrderService'
    CheckSet 'counter Service interfaces' $counter['Service interfaces'].items 'IOrderService', 'IProductService'

    # --- semantic entry points ---
    $entry = @{}
    foreach ($e in $g.entries) { $entry[$e.id] = $e }
    CheckSet 'entry point ids' $entry.Keys 'CatalogEndpoints', 'CleanupJob', 'OrdersController.Archive', 'OrdersController.Ping', 'OrdersController.Post', 'ProductEndpoints'

    $e = $entry['OrdersController.Post']
    Check 'Post: kind' $e.kind 'controller'
    Check 'Post: depth' $e.depth 4
    Check 'Post: methods' $e.methods 7
    Check 'Post: classes' $e.classes 6
    Check 'Post: totalCc = 7 (7 linear methods)' $e.totalCc 7
    Check 'Post: minMi valid' ($e.minMi -ge 50 -and $e.minMi -le 100) $true
    CheckSet 'Post: interfaces crossed' $e.interfaces 'Shop.Catalog.IProductService', 'Shop.Ordering.IOrderRepository', 'Shop.Ordering.IOrderService', 'Shop.Shared.ILogSink'
    CheckSet 'Post: modules' $e.modules 'api', 'catalog', 'ordering', 'shared'
    Check 'Post: DbContexts' $e.dbContexts 'ShopDbContext'
    CheckSet 'Post: calls' $e.calls @(
        'Shop.Api.Controllers.OrdersController::Post|Shop.Ordering.OrderService::Place',
        'Shop.Ordering.OrderService::Place|Shop.Catalog.ProductService::Find',
        'Shop.Ordering.OrderService::Place|Shop.Ordering.OrderRepository::Save',
        'Shop.Ordering.OrderService::Place|Shop.Ordering.OrderService::Log',
        'Shop.Catalog.ProductService::Find|Shop.Shared.StringExtensions::Slug',
        'Shop.Ordering.OrderService::Log|Shop.Shared.ConsoleLogSink::Write')

    $e = $entry['OrdersController.Ping']
    Check 'Ping: depth' $e.depth 1
    Check 'Ping: methods' $e.methods 1
    Check 'Ping: totalCc' $e.totalCc 1

    $e = $entry['OrdersController.Archive']
    Check 'Archive: depth (call cycle)' $e.depth 4
    Check 'Archive: methods' $e.methods 4
    Check 'Archive: totalCc (Archive=1 + Prepare=1 + Walk=1 + Sweep=2)' $e.totalCc 5

    $e = $entry['CatalogEndpoints']
    Check 'CatalogEndpoints: depth' $e.depth 3
    Check 'CatalogEndpoints: interfaces' $e.interfaces 'Shop.Catalog.IProductService'

    $e = $entry['ProductEndpoints']
    Check 'ProductEndpoints: roots' $e.roots 'Shop.Api.Endpoints.ProductEndpoints::MapProducts'
    Check 'ProductEndpoints: depth' $e.depth 3

    $e = $entry['CleanupJob']
    Check 'CleanupJob: depth' $e.depth 3
    Check 'CleanupJob: DbContexts empty' $e.dbContexts.Count 0

    # --- git PR spread + code churn hotspots ---
    Check 'merged changes' $meta.git.changes 2
    $change = @{}
    foreach ($c in $meta.changes) { $change[$c.subject] = $c }
    $c1 = $change['Merge pull request #1 from dev/feature1']
    Check 'change 1: files' $c1.fileCount 3
    CheckSet 'change 1: projects' $c1.projects 'Shop.Catalog', 'Shop.Ordering', 'Shop.Tests'
    Check 'change 1: production files' $c1.prodFileCount 2
    Check 'change 1: production projects' $c1.prodProjectCount 2
    Check 'hotspots computed' ($meta.hotspots.Count -ge 4) $true
    $osHot = @($meta.hotspots | Where-Object { $_.path -eq 'src/Shop.Ordering/OrderService.cs' })[0]
    Check 'OrderService.cs churn commits >= 2 (initial + feature1)' ($osHot.commits -ge 2) $true
    Check 'OrderService.cs hotspot score > 0' ($osHot.score -gt 0) $true

    # --- examples: layered vs. vertical slices ---
    $example = @{}
    foreach ($x in 'layered', 'slices') {
        $exOut = Join-Path $work "example-$x"
        $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $repo "examples/$x/$x.json") -OutDir $exOut 2>&1
        if ($LASTEXITCODE) { throw "footprint.ps1 failed on examples/$($x):`n$($log -join "`n")" }
        $example[$x] = Get-Content (Join-Path $exOut 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    }
    $L = $example.layered.graph; $V = $example.slices.graph
    Check 'examples: both have 14 entry points' "$($L.totals.entryPoints) $($V.totals.entryPoints)" '14 14'
    Check 'examples: no unassigned types' "$($L.totals.unassigned) $($V.totals.unassigned)" '0 0'
    Check 'examples: layered has module cycle [catalog, customers, ordering]' ($L.cycles.modules[0] -join ',') 'catalog,customers,ordering'
    Check 'examples: slices has 0 module cycles and 0 cross-module deps' "$($V.totals.moduleCycles) $($V.totals.crossModuleEdges)" '0 0'
    Check 'examples: slices has lower total CC than layered' ($V.totals.cc -lt $L.totals.cc) $true
    Check 'examples: slices has lower max class coupling than layered' ($V.totals.maxCoupling -lt $L.totals.maxCoupling) $true
    Check 'examples: no absolute root in metadata' $example.slices.meta.root '.'

    # --- -Repo one-command flow ---
    $repoCfg = Join-Path $work 'auto/shop-auto.json'
    $repoOut = Join-Path $work 'auto-out'
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Repo $shop -Config $repoCfg -OutDir $repoOut 2>&1
    Check '-Repo: exit 0 and creates config + snapshot' ($LASTEXITCODE -eq 0 -and (Test-Path $repoCfg) -and (Test-Path (Join-Path $repoOut 'index.html'))) $true
    Check '-Repo: starter config has no model field' ((Get-Content $repoCfg -Raw) -match '"model"') $false

    # --- -Compare flow ---
    $cmpDir = Join-Path $work 'cmp-out'
    $cmpMd = (pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Compare (Join-Path $work 'example-layered') (Join-Path $work 'example-slices') -OutDir $cmpDir 2>&1) -join "`n"
    Check '-Compare: exit 0' $LASTEXITCODE 0
    Check '-Compare: markdown diff includes MI, CC, Coupling, Cycles' ($cmpMd.Contains('Maintainability Index (0-100)') -and $cmpMd.Contains('Cyclomatic Complexity (total)') -and $cmpMd.Contains('Module dependency cycles')) $true
    Check '-Compare: writes compare.md and comparison index.html' ((Test-Path (Join-Path $cmpDir 'compare.md')) -and (Test-Path (Join-Path $cmpDir 'index.html'))) $true
    $cmpHtml = Get-Content (Join-Path $cmpDir 'index.html') -Raw
    Check '-Compare: embeds both snapshots in index.html' (-not $cmpHtml.Contains('/*__COMPARE__*/null') -and $cmpHtml.Contains('Shop, layered') -and $cmpHtml.Contains('Shop, vertical slices')) $true
}
finally {
    if ($Keep) { Write-Host "Kept $work" }
    elseif (Test-Path $work) { Remove-Item $work -Recurse -Force }
}

if ($script:failures.Count) {
    $script:failures | ForEach-Object { Write-Host "FAIL $_" -ForegroundColor Red }
    Write-Host "$($script:failures.Count) of $($script:checks) checks failed." -ForegroundColor Red
    exit 1
}
Write-Host "All $($script:checks) checks passed." -ForegroundColor Green
