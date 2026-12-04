#Requires -Version 7.4
<#
.SYNOPSIS
    Runs footprint.ps1 on the sample codebase in tests/shop and checks the results against values worked out by hand.

.DESCRIPTION
    Copies tests/shop and tests/shop.json into a temporary folder and makes the copy a git repository with this history:
      Initial commit                           (not a merged change)
      Merge pull request #1  - OrderService.cs, ProductService.cs and a test file
      Merge pull request #2  - OrdersController.cs and a new README.md at the root
      Fix a typo                               (direct commit, not a merged change)
    Then runs footprint.ps1 in a separate pwsh process and checks graph.json. Exits with 1 if a check fails.

.EXAMPLE
    pwsh ./tests/run.ps1
    pwsh ./tests/run.ps1 -Keep    # keep the temporary folder to look at the snapshot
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
function Tokens([string[]]$paths) {
    $chars = 0
    foreach ($p in $paths) { $chars += [IO.File]::ReadAllText((Join-Path $shop $p)).Length }
    [Math]::Floor($chars / 4)
}
function Invoke-Git {
    git -C $shop -c user.name=footprint-test -c user.email=test@example.invalid -c commit.gpgsign=false -c core.autocrlf=false @args | Out-Null
    if ($LASTEXITCODE) { throw "git $args failed" }
}
function Touch([string[]]$paths) {
    foreach ($p in $paths) { [IO.File]::AppendAllText((Join-Path $shop $p), "// changed`n") }
}

try {
    # --- a git repository with two merged changes ---
    New-Item -ItemType Directory $work | Out-Null
    Copy-Item (Join-Path $PSScriptRoot 'shop') $shop -Recurse
    Copy-Item (Join-Path $PSScriptRoot 'shop.json') (Join-Path $work 'shop.json')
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

    # --- run ---
    $out = Join-Path $work 'out'
    $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'shop.json') -OutDir $out 2>&1
    if ($LASTEXITCODE) { throw "footprint.ps1 failed:`n$($log -join "`n")" }
    $data = Get-Content (Join-Path $out 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    $g = $data.graph
    $meta = $data.meta
    foreach ($f in 'index.html', 'report.md', 'config.json') { Check "$f written" (Test-Path (Join-Path $out $f)) $true }
    Check 'config.json is the config used' (Get-Content (Join-Path $out 'config.json') -Raw) (Get-Content (Join-Path $work 'shop.json') -Raw)

    # --- totals ---
    $t = $g.totals
    Check 'files' $t.files 19
    Check 'types' $t.types 19
    Check 'interfaces' $t.interfaces 5
    Check 'classes in the dependency graph' $t.nodes 10
    Check 'dependencies' $t.edges 12
    Check 'dependencies crossing modules' $t.crossModuleEdges 11
    Check 'entry points' $t.entryPoints 6
    Check 'ambiguous names' $t.ambiguousNames 0

    # --- classes, modules, dependencies ---
    $type = @{}
    foreach ($n in $g.types) { $type[$n.name] = $n }
    CheckSet 'graph classes' $type.Keys 'CatalogEndpoints', 'CleanupJob', 'ConsoleLogSink', 'OrderRepository', 'OrderService', 'OrdersController', 'ProductEndpoints', 'ProductService', 'ShopDbContext', 'SystemClock'
    Check 'module of ShopDbContext (rule by name)' $type.ShopDbContext.module 'data'
    Check 'module of OrderService (rule by project)' $type.OrderService.module 'ordering'
    Check 'ShopDbContext is a DbContext' $type.ShopDbContext.isDbContext $true
    Check 'OrderService fan-out (Lazy<IClock> unwrapped, project-file global using)' $type.OrderService.fanOut 4
    Check 'ProductService fan-in (constructor and two endpoint lambdas)' $type.ProductService.fanIn 3
    Check 'ShopDbContext fan-in (one through a global using in code)' $type.ShopDbContext.fanIn 2
    Check 'CleanupJob fan-out' $type.CleanupJob.fanOut 2

    $edgeKinds = @($g.edges | Where-Object { $_.from -eq 'Shop.Api.Endpoints.CatalogEndpoints' } | ForEach-Object { "$($_.to) via $($_.via) ($($_.kind))" })
    Check 'endpoint lambda dependency' $edgeKinds 'Shop.Catalog.ProductService via Shop.Catalog.IProductService (lambda)'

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
    CheckSet 'matrix rows' $m.PSObject.Properties.Name 'api', 'catalog', 'ordering'

    $counter = @{}
    foreach ($c in $g.counters) { $counter[$c.label] = $c }
    Check 'counter Repositories' $counter['Repositories'].items 'OrderRepository'
    Check 'counter Repositories that call SaveChanges' $counter['Repositories that call SaveChanges'].count 1
    CheckSet 'counter Classes that depend on ILogSink' $counter['Classes that depend on ILogSink'].items 'CleanupJob', 'OrderService'
    CheckSet 'counter Service interfaces' $counter['Service interfaces'].items 'IOrderService', 'IProductService'

    # --- entry points ---
    $entry = @{}
    foreach ($e in $g.entries) { $entry[$e.id] = $e }
    # OrdersController.Version is static, next to instance methods: not an entry point
    CheckSet 'entry point ids' $entry.Keys 'CatalogEndpoints', 'CleanupJob', 'OrdersController.Archive', 'OrdersController.Ping', 'OrdersController.Post', 'ProductEndpoints'

    $S = 'src/Shop.Shared/'; $D = 'src/Shop.Data/'; $Ca = 'src/Shop.Catalog/'; $O = 'src/Shop.Ordering/'; $Ap = 'src/Shop.Api/'

    # OrdersController.Post -> OrderService.Place -> ProductService.Find -> StringExtensions.Slug
    #                                             -> OrderRepository.Save
    #                                             -> OrderService.Log -> ConsoleLogSink.Write
    $e = $entry['OrdersController.Post']
    Check 'Post: kind' $e.kind 'controller'
    Check 'Post: depth' $e.depth 4
    Check 'Post: methods' $e.methods 7
    Check 'Post: classes' $e.classes 6
    CheckSet 'Post: interfaces crossed' $e.interfaces 'Shop.Catalog.IProductService', 'Shop.Ordering.IOrderRepository', 'Shop.Ordering.IOrderService', 'Shop.Shared.ILogSink'
    CheckSet 'Post: modules' $e.modules 'api', 'catalog', 'ordering', 'shared'
    Check 'Post: DbContexts' $e.dbContexts 'ShopDbContext'
    CheckSet 'Post: types used' $e.refs 'Shop.Catalog.Product', 'Shop.Ordering.Order', 'Shop.Ordering.OrderStatus'
    CheckSet 'Post: calls' $e.calls @(
        'Shop.Api.Controllers.OrdersController::Post|Shop.Ordering.OrderService::Place',
        'Shop.Ordering.OrderService::Place|Shop.Catalog.ProductService::Find',
        'Shop.Ordering.OrderService::Place|Shop.Ordering.OrderRepository::Save',
        'Shop.Ordering.OrderService::Place|Shop.Ordering.OrderService::Log',
        'Shop.Catalog.ProductService::Find|Shop.Shared.StringExtensions::Slug',
        'Shop.Ordering.OrderService::Log|Shop.Shared.ConsoleLogSink::Write')
    $bPost = "${Ap}Controllers/OrdersController.cs", "${O}OrderService.cs", "${O}OrderRepository.cs", "${Ca}ProductService.cs",
        "${S}StringExtensions.cs", "${S}Logging.cs", "${O}IOrderService.cs", "${O}IOrderRepository.cs", "${Ca}IProductService.cs",
        "${O}Order.cs", "${O}OrderStatus.cs", "${Ca}Product.cs"
    CheckSet 'Post: B files' $e.b.files $bPost
    Check 'Post: B tokens' $e.b.tokens (Tokens $bPost)
    $cController = "${Ap}Controllers/OrdersController.cs", "${O}OrderService.cs", "${O}OrderRepository.cs", "${Ca}ProductService.cs",
        "${S}SystemClock.cs", "${S}Logging.cs", "${D}ShopDbContext.cs", "${O}IOrderService.cs", "${O}IOrderRepository.cs",
        "${Ca}IProductService.cs", "${S}IClock.cs"
    Check 'Post: C files' $e.c.files $cController.Count
    Check 'Post: C tokens' $e.c.tokens (Tokens $cController)
    Check 'Post: C types' $e.c.types 7
    Check 'Post: C modules' $e.c.modules 5
    Check 'Post: A is less than B' ($e.a.tokens -gt 0 -and $e.a.tokens -lt $e.b.tokens) $true

    # OrdersController.Ping: no calls; A is exactly the method with its attribute
    $e = $entry['OrdersController.Ping']
    Check 'Ping: depth' $e.depth 1
    Check 'Ping: methods' $e.methods 1
    Check 'Ping: calls' $e.calls.Count 0
    Check 'Ping: B files' $e.b.files "${Ap}Controllers/OrdersController.cs"
    $src = [IO.File]::ReadAllText((Join-Path $shop "${Ap}Controllers/OrdersController.cs"))
    $start = $src.IndexOf('[HttpGet("ping")]')
    $end = $src.IndexOf('"pong";') + '"pong";'.Length
    Check 'Ping: A tokens' $e.a.tokens ([Math]::Floor(($end - $start) / 4))
    Check 'Ping: A lines' $e.a.lines 2
    Check 'Ping: C tokens (same class as Post)' $e.c.tokens (Tokens $cController)

    # CatalogEndpoints: Map -> (lambda) ProductService.Find -> StringExtensions.Slug
    $e = $entry['CatalogEndpoints']
    Check 'Endpoints: kind' $e.kind 'endpoint'
    Check 'Endpoints: depth' $e.depth 3
    Check 'Endpoints: methods' $e.methods 3
    Check 'Endpoints: interfaces crossed' $e.interfaces 'Shop.Catalog.IProductService'
    CheckSet 'Endpoints: modules' $e.modules 'api', 'catalog', 'shared'
    Check 'Endpoints: types used' $e.refs 'Shop.Catalog.Product'
    $bEndpoints = "${Ap}Endpoints/CatalogEndpoints.cs", "${Ca}ProductService.cs", "${S}StringExtensions.cs", "${Ca}IProductService.cs", "${Ca}Product.cs"
    CheckSet 'Endpoints: B files' $e.b.files $bEndpoints
    $cEndpoints = "${Ap}Endpoints/CatalogEndpoints.cs", "${Ca}ProductService.cs", "${D}ShopDbContext.cs", "${S}SystemClock.cs", "${Ca}IProductService.cs", "${S}IClock.cs"
    Check 'Endpoints: C tokens' $e.c.tokens (Tokens $cEndpoints)
    Check 'Endpoints: C types' $e.c.types 4

    # OrdersController.Archive: Archive -> Sweep <-> Walk, Archive -> Prepare -> Walk. Visiting Sweep first used to give depth 3.
    $e = $entry['OrdersController.Archive']
    Check 'Archive: depth (call cycle)' $e.depth 4
    Check 'Archive: methods' $e.methods 4
    CheckSet 'Archive: calls' $e.calls @(
        'Shop.Api.Controllers.OrdersController::Archive|Shop.Api.Controllers.OrdersController::Sweep',
        'Shop.Api.Controllers.OrdersController::Archive|Shop.Api.Controllers.OrdersController::Prepare',
        'Shop.Api.Controllers.OrdersController::Prepare|Shop.Api.Controllers.OrdersController::Walk',
        'Shop.Api.Controllers.OrdersController::Walk|Shop.Api.Controllers.OrdersController::Sweep',
        'Shop.Api.Controllers.OrdersController::Sweep|Shop.Api.Controllers.OrdersController::Walk')

    # ProductEndpoints: a static class; its static MapProducts -> (lambda) ProductService.Find -> StringExtensions.Slug
    $e = $entry['ProductEndpoints']
    Check 'Static endpoints: kind' $e.kind 'endpoint'
    Check 'Static endpoints: roots' $e.roots 'Shop.Api.Endpoints.ProductEndpoints::MapProducts'
    Check 'Static endpoints: depth' $e.depth 3
    Check 'Static endpoints: interfaces crossed' $e.interfaces 'Shop.Catalog.IProductService'
    $edgeKinds = @($g.edges | Where-Object { $_.from -eq 'Shop.Api.Endpoints.ProductEndpoints' } | ForEach-Object { "$($_.to) via $($_.via) ($($_.kind))" })
    Check 'Static endpoints: lambda dependency' $edgeKinds 'Shop.Catalog.ProductService via Shop.Catalog.IProductService (lambda)'

    # CleanupJob: Execute -> Run -> ConsoleLogSink.Write; the repository is injected but never called
    $e = $entry['CleanupJob']
    Check 'Job: kind' $e.kind 'job'
    CheckSet 'Job: roots (non-public included)' $e.roots 'Shop.Api.Jobs.CleanupJob::Execute', 'Shop.Api.Jobs.CleanupJob::Run'
    Check 'Job: depth' $e.depth 3
    Check 'Job: methods' $e.methods 3
    Check 'Job: classes' $e.classes 2
    Check 'Job: DbContexts' $e.dbContexts.Count 0
    CheckSet 'Job: B files' $e.b.files "${Ap}Jobs/CleanupJob.cs", "${S}Logging.cs"
    $cJob = "${Ap}Jobs/CleanupJob.cs", "${O}OrderRepository.cs", "${D}ShopDbContext.cs", "${S}Logging.cs", "${O}IOrderRepository.cs"
    Check 'Job: C tokens' $e.c.tokens (Tokens $cJob)
    Check 'Job: C modules' $e.c.modules 4

    # --- reach per class and file sizes, for the findings ---
    Check 'ShopDbContext reached from (all six entry points)' $type.ShopDbContext.reachEntries 6
    Check 'ProductService reached from' $type.ProductService.reachEntries 5
    Check 'OrderRepository reached from' $type.OrderRepository.reachEntries 4
    Check 'OrderService reached from' $type.OrderService.reachEntries 3
    Check 'OrdersController is an entry point' $type.OrdersController.isEntryPoint $true
    Check 'OrderService is not an entry point' $type.OrderService.isEntryPoint $false
    $orderServiceReach = "${O}OrderService.cs", "${O}OrderRepository.cs", "${Ca}ProductService.cs", "${S}SystemClock.cs", "${S}Logging.cs",
        "${D}ShopDbContext.cs", "${O}IOrderRepository.cs", "${Ca}IProductService.cs", "${S}IClock.cs"
    Check 'OrderService reach tokens' $type.OrderService.reach.tokens (Tokens $orderServiceReach)
    Check 'file sizes listed' @($g.fileSizes.PSObject.Properties).Count 19
    Check 'file size of OrdersController.cs' $g.fileSizes."${Ap}Controllers/OrdersController.cs".tokens (Tokens "${Ap}Controllers/OrdersController.cs")

    # --- findings ---
    $fs = @($data.findings)
    $finding = @{}
    foreach ($f in $fs) { $finding[$f.id] = $f }
    Check 'findings, in order' ($fs.id) 'reading', 'cochange', 'hotspots', 'leverage', 'reach', 'modules', 'trust'
    Check 'reading: title' ($finding.reading.title -match '^To change one feature, a developer reads about [\d.]+× more code than the feature uses\.$') $true
    Check 'reading: rows' $finding.reading.rows.Count 3
    Check 'cochange: title' $finding.cochange.title 'A typical change touches 2 projects; 1 in 10 touches 2 or more.'
    Check 'cochange: widest change first' $finding.cochange.rows[0].cells[0] 'Merge pull request #1 from dev/feature1'
    Check 'hotspots: most expensive first' $finding.hotspots.rows[0].cells[0] 'OrdersController.Post'
    Check 'hotspots: link to the call tree' "$($finding.hotspots.rows[0].link.tab) $($finding.hotspots.rows[0].link.id)" 'entries OrdersController.Post'
    Check 'leverage: title' $finding.leverage.title 'OrdersController.cs is read for 3 of 6 entry points: making it smaller helps all of them.'
    Check 'leverage: Logging.cs is read for two' (@($finding.leverage.rows | Where-Object { $_.cells[0] -eq "${S}Logging.cs" }).cells[1]) '2 entry points'
    Check 'reach: no entry point classes among the shared classes' @($finding.reach.rows | Where-Object { $_.cells[0] -in 'OrdersController', 'CatalogEndpoints', 'ProductEndpoints', 'CleanupJob' }).Count 0
    Check 'reach: links to classes' (@($finding.reach.rows.link.tab | Sort-Object -Unique)) 'classes'
    Check 'modules: title' $finding.modules.title '92% of the dependencies between classes cross module boundaries.'
    Check 'modules: not one module per project' $finding.modules.byProject $false
    Check 'modules: largest flow first' ($finding.modules.rows[0].cells -join ' ') 'Ordering Shared 2'
    Check 'trust: nothing ambiguous or unassigned' ($finding.trust.text -match 'matched more than one|no module rule') $false
    Check 'report.md has the findings' ((Get-Content (Join-Path $out 'report.md') -Raw).Contains("### $($finding.leverage.title)")) $true

    # --- co-change ---
    Check 'merged changes' $meta.git.changes 2
    $change = @{}
    foreach ($c in $meta.changes) { $change[$c.subject] = $c }
    $c1 = $change['Merge pull request #1 from dev/feature1']
    Check 'change 1: files' $c1.fileCount 3
    CheckSet 'change 1: projects (nearest .csproj)' $c1.projects 'Shop.Catalog', 'Shop.Ordering', 'Shop.Tests'
    Check 'change 1: production files' $c1.prodFileCount 2
    Check 'change 1: production projects' $c1.prodProjectCount 2
    Check 'change 1: lines' $c1.lines 3
    $c2 = $change['Merge pull request #2 from dev/feature2']
    CheckSet 'change 2: projects (a root file has none)' $c2.projects '(root)', 'Shop.Api'
    Check 'change 2: production projects (outside src/ left out)' $c2.prodProjectCount 1
    Check 'change 2: lines' $c2.lines 2
    Check 'projects per change: max' $meta.git.projects.max 3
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
