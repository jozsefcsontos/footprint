#Requires -Version 7.4
<#
.SYNOPSIS
    Runs footprint.ps1 (2.3.1) on tests/shop, tests/desk, tests/relay and examples/ and verifies the context cost per entry point
    (Needed / Opened / Reachable, lines and tokens), Visual Studio Code Metrics, semantic dependencies, cycle
    detection, call trees, compile-error reporting, git churn/PR spread, -Repo and -ListModels.

    By default footprint.ps1 restores the fixture offline, from the local NuGet cache. On a machine whose cache
    does not have the fixture's packages yet (Microsoft.EntityFrameworkCore 9.0.20), pass -Restore once.

.EXAMPLE
    pwsh ./tests/run.ps1
    pwsh ./tests/run.ps1 -Keep
    pwsh ./tests/run.ps1 -Restore
#>
param([switch]$Keep, [switch]$Restore)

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
function Tokens([string[]]$paths, [double]$charsPerToken = 4) {
    $chars = 0
    foreach ($p in $paths) { $chars += [IO.File]::ReadAllText((Join-Path $shop $p)).Length }
    [Math]::Floor($chars / $charsPerToken)
}
function Lines([string[]]$paths) {
    $n = 0
    foreach ($p in $paths) { $n += ([IO.File]::ReadAllText((Join-Path $shop $p)) -split "`n").Count }
    $n
}
$restoreArg = if ($Restore) { @('-Restore') } else { @() }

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
    $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'shop.json') -OutDir $out @restoreArg 2>&1
    if ($LASTEXITCODE) { throw "footprint.ps1 failed:`n$($log -join "`n")" }
    $logText = $log -join "`n"
    $data = Get-Content (Join-Path $out 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    $g = $data.graph
    $meta = $data.meta
    $md = Get-Content (Join-Path $out 'report.md') -Raw

    foreach ($f in 'index.html', 'report.md', 'config.json', 'graph.json') {
        Check "$f written" (Test-Path (Join-Path $out $f)) $true
    }
    $version = [regex]::Match((Get-Content (Join-Path $repo 'footprint.ps1') -Raw), "\`$FootprintVersion = '([^']+)'").Groups[1].Value
    Check 'version is 2.3.1' $version '2.3.1'
    Check 'version in graph.json' $meta.version $version
    Check 'version in report.md' ($md.Contains("by [Footprint $version](https://github.com/jozsefcsontos/footprint)")) $true
    Check 'report.md has the context cost section in plain words' ($md.Contains('## How much code do you have to read to change one thing?') -and $md.Contains('| Code it runs |') -and $md.Contains('| Code it depends on |') -and -not ($md -match 'Needed|Reachable')) $true
    Check 'report.md has no generated prose findings' ($md -match 'Why it matters') $false
    Check 'config.json matches input config' (Get-Content (Join-Path $out 'config.json') -Raw) (Get-Content (Join-Path $work 'shop.json') -Raw)

    # --- offline restore and compile errors ---
    if (-not $Restore) { Check 'fixture restored offline from the local NuGet cache' ($logText -match 'from the local NuGet cache \(offline\)') $true }
    Check 'fixture compiles (real EF Core package, no stub)' $g.totals.compileErrors 0
    Check 'no diagnostics' @($g.diagnostics).Count 0
    Check 'no approximate assembly rows' @($g.assemblies | Where-Object approximate).Count 0

    # --- tokens: no model means 4 characters per token ---
    Check 'tokens: no model means 4 characters per token' "$($meta.tokens.model)|$($meta.tokens.charsPerToken)|$($meta.tokens.note)" '|4|estimated at 4 characters per token'
    Check 'codebase tokens are the included files at 4 characters per token' $g.totals.tokens (Tokens @($g.files.path))
    Check 'codebase lines' $g.totals.lines (Lines @($g.files.path))

    # --- totals & Visual Studio Code Metrics ---
    $t = $g.totals
    Check 'projects' $t.projects 5
    Check 'files' $t.files 24
    Check 'types' $t.types 26
    Check 'interfaces' $t.interfaces 7
    Check 'classes in dependency graph' $t.nodes 15
    Check 'dependencies' $t.edges 15
    Check 'cross-module dependencies' $t.crossModuleEdges 12
    Check 'entry points' $t.entryPoints 7
    Check 'unassigned types' $t.unassigned 0
    Check 'no module cycles in tests/shop' $t.moduleCycles 0
    Check 'no class cycles in tests/shop' $t.classCycles 0
    Check 'MI in valid 0-100 range' ($t.mi -ge 0 -and $t.mi -le 100) $true
    Check 'CC > 0' ($t.cc -gt 0) $true
    Check 'sourceLines > executableLines > 0' ($t.sourceLines -gt $t.executableLines -and $t.executableLines -gt 0) $true
    Check 'assemblies count' @($g.assemblies).Count 5
    Check 'module method counts sum to totals.methods' (($g.modules | Measure-Object methods -Sum).Sum) $t.methods

    # --- per-type exact VS metrics & semantic dependencies ---
    $type = @{}
    foreach ($n in $g.types) { $type[$n.name] = $n }
    $depClasses = @($g.types | Where-Object inDepGraph | ForEach-Object name)
    CheckSet 'dependency graph classes' $depClasses 'Auditor', 'CatalogEndpoints', 'CleanupJob', 'ConsoleLogSink', 'IMessageBus', 'OrderAuditTrail', 'OrderRepository', 'OrderService', 'OrdersController', 'ProductEndpoints', 'ProductService', 'RefundOrderHandler', 'RefundsController', 'ShopDbContext', 'SystemClock'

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
    Check 'matrix api -> shared' $m.api.shared 2
    Check 'matrix ordering -> ordering' $m.ordering.ordering 2
    # Dependency inversion: Auditor (Shared) gets IAuditTrail (Shared), implemented by OrderAuditTrail (Ordering).
    # The class graph wires Auditor to OrderAuditTrail; the module graph follows the source: Shared -> Shared only.
    Check 'inversion: class edge goes to the implementation, via the interface' (@($g.edges | Where-Object { $_.from -eq 'Shop.Shared.Auditor' -and $_.to -eq 'Shop.Ordering.OrderAuditTrail' -and $_.via -eq 'Shop.Shared.IAuditTrail' }).Count) 1
    Check 'inversion: no module dependency Shared -> Ordering' ([int]$m.shared.ordering) 0
    Check 'inversion: counted inside Shared' ($m.shared.shared -ge 1) $true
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
    CheckSet 'entry point ids' $entry.Keys 'CatalogEndpoints', 'CleanupJob', 'OrdersController.Archive', 'OrdersController.Ping', 'OrdersController.Post', 'ProductEndpoints', 'RefundsController.Post'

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

    Check 'Post: entities' @($e.entities | ForEach-Object { "$($_.id) $($_.ops)" }) 'Shop.Ordering.Order C'

    # Context cost of Post: Needed < Opened; Opened = files of the call path, interfaces crossed and data types used;
    # Reachable = files of everything wired in from OrdersController through dependencies.
    $S = 'src/Shop.Shared/'; $D = 'src/Shop.Data/'; $Ca = 'src/Shop.Catalog/'; $O = 'src/Shop.Ordering/'; $Ap = 'src/Shop.Api/'
    CheckSet 'Post: data types used' $e.refs 'Shop.Catalog.Product', 'Shop.Ordering.Order', 'Shop.Ordering.OrderStatus'
    $openedPost = "${Ap}Controllers/OrdersController.cs", "${O}OrderService.cs", "${O}OrderRepository.cs", "${Ca}ProductService.cs",
        "${S}StringExtensions.cs", "${S}Logging.cs", "${O}IOrderService.cs", "${O}IOrderRepository.cs", "${Ca}IProductService.cs",
        "${O}Order.cs", "${O}OrderStatus.cs", "${Ca}Product.cs"
    CheckSet 'Post: Opened files' $e.opened.files $openedPost
    Check 'Post: Opened tokens' $e.opened.tokens (Tokens $openedPost)
    Check 'Post: Opened lines' $e.opened.lines (Lines $openedPost)
    $reachController = "${Ap}Controllers/OrdersController.cs", "${O}OrderService.cs", "${O}OrderRepository.cs", "${Ca}ProductService.cs",
        "${S}SystemClock.cs", "${S}Logging.cs", "${D}ShopDbContext.cs", "${O}IOrderService.cs", "${O}IOrderRepository.cs",
        "${Ca}IProductService.cs", "${S}IClock.cs"
    Check 'Post: Reachable files' $e.reachable.files $reachController.Count
    Check 'Post: Reachable tokens' $e.reachable.tokens (Tokens $reachController)
    Check 'Post: Reachable classes' $e.reachable.types 7
    Check 'Post: Reachable modules' $e.reachable.modules 5
    Check 'Post: Needed is more than 0 and less than Opened' ($e.needed.tokens -gt 0 -and $e.needed.tokens -lt $e.opened.tokens -and $e.needed.lines -lt $e.opened.lines) $true

    $e = $entry['OrdersController.Ping']
    Check 'Ping: depth' $e.depth 1
    Check 'Ping: methods' $e.methods 1
    Check 'Ping: totalCc' $e.totalCc 1
    # Needed is exactly the method with its attribute, not its leading comment
    $src = [IO.File]::ReadAllText((Join-Path $shop "${Ap}Controllers/OrdersController.cs"))
    $start = $src.IndexOf('[HttpGet("ping")]')
    $end = $src.IndexOf('"pong";') + '"pong";'.Length
    Check 'Ping: Needed tokens' $e.needed.tokens ([Math]::Floor(($end - $start) / 4))
    Check 'Ping: Needed lines' $e.needed.lines 2
    Check 'Ping: Opened is its own file' $e.opened.files "${Ap}Controllers/OrdersController.cs"
    Check 'Ping: Reachable tokens (same class as Post)' $e.reachable.tokens (Tokens $reachController)

    # Message bus: bus.Send(new RefundOrderCommand(id)) resolves to no method in the codebase, so it is followed to
    # RefundOrderHandler.Handle(RefundOrderCommand, ...). The handler joins the call tree, and what it is wired to joins
    # code it depends on, though the controller only gets IMessageBus injected.
    $e = $entry['RefundsController.Post']
    Check 'bus: one dispatch' $e.dispatches 1
    CheckSet 'bus: calls go through the handler' $e.calls @(
        'Shop.Api.Controllers.RefundsController::Post|Shop.Ordering.RefundOrderHandler::Handle',
        'Shop.Ordering.RefundOrderHandler::Handle|Shop.Ordering.OrderRepository::Save')
    Check 'bus: depth' $e.depth 3
    CheckSet 'bus: modules' $e.modules 'api', 'ordering'
    Check 'bus: DbContexts' $e.dbContexts 'ShopDbContext'
    Check 'bus: handler file is read' ($e.opened.files -contains "${O}RefundOrder.cs") $true
    Check 'bus: depends on the handler, the repository and the DbContext' ((Lines "${O}RefundOrder.cs", "${O}OrderRepository.cs", "${D}ShopDbContext.cs") -le $e.reachable.lines -and $e.reachable.types -ge 4) $true
    Check 'OrdersController.Post: no dispatches' $entry['OrdersController.Post'].dispatches 0

    $e = $entry['OrdersController.Archive']
    Check 'Archive: depth (call cycle)' $e.depth 4
    Check 'Archive: methods' $e.methods 4
    Check 'Archive: totalCc (Archive=1 + Prepare=1 + Walk=1 + Sweep=2)' $e.totalCc 5

    $e = $entry['CatalogEndpoints']
    Check 'CatalogEndpoints: depth' $e.depth 3
    Check 'CatalogEndpoints: interfaces' $e.interfaces 'Shop.Catalog.IProductService'
    Check 'CatalogEndpoints: data types used' $e.refs 'Shop.Catalog.Product'
    CheckSet 'CatalogEndpoints: Opened files' $e.opened.files "${Ap}Endpoints/CatalogEndpoints.cs", "${Ca}ProductService.cs", "${S}StringExtensions.cs", "${Ca}IProductService.cs", "${Ca}Product.cs"
    $reachEndpoints = "${Ap}Endpoints/CatalogEndpoints.cs", "${Ca}ProductService.cs", "${D}ShopDbContext.cs", "${S}SystemClock.cs", "${Ca}IProductService.cs", "${S}IClock.cs"
    Check 'CatalogEndpoints: Reachable tokens' $e.reachable.tokens (Tokens $reachEndpoints)
    Check 'CatalogEndpoints: Reachable classes' $e.reachable.types 4

    $e = $entry['ProductEndpoints']
    Check 'ProductEndpoints: roots' $e.roots 'Shop.Api.Endpoints.ProductEndpoints::MapProducts'
    Check 'ProductEndpoints: depth' $e.depth 3

    $e = $entry['CleanupJob']
    Check 'CleanupJob: depth' $e.depth 3
    Check 'CleanupJob: DbContexts empty' $e.dbContexts.Count 0
    # the repository is injected but never called: Opened leaves it out, Reachable counts it
    CheckSet 'CleanupJob: Opened files' $e.opened.files "${Ap}Jobs/CleanupJob.cs", "${S}Logging.cs"
    $reachJob = "${Ap}Jobs/CleanupJob.cs", "${O}OrderRepository.cs", "${D}ShopDbContext.cs", "${S}Logging.cs", "${O}IOrderRepository.cs"
    Check 'CleanupJob: Reachable tokens' $e.reachable.tokens (Tokens $reachJob)
    Check 'CleanupJob: Reachable modules' $e.reachable.modules 4

    # --- classes reached per entry point ---
    Check 'ShopDbContext reached from all seven entry points' $type.ShopDbContext.reachEntries 7
    Check 'ProductService reached from' $type.ProductService.reachEntries 5
    Check 'OrderRepository reached from (RefundsController through the bus)' $type.OrderRepository.reachEntries 5
    Check 'OrderService reached from' $type.OrderService.reachEntries 3
    Check 'OrdersController is an entry point' $type.OrdersController.isEntryPoint $true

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

    # --- tests/desk: abstract handlers, generic repositories, entity x feature matrix ---
    Copy-Item (Join-Path $PSScriptRoot 'desk') (Join-Path $work 'desk') -Recurse
    Get-ChildItem (Join-Path $work 'desk') -Recurse -Directory | Where-Object { $_.Name -in 'bin', 'obj' } | Remove-Item -Recurse -Force
    Copy-Item (Join-Path $PSScriptRoot 'desk.json') (Join-Path $work 'desk.json')
    $deskOut = Join-Path $work 'desk-out'
    $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'desk.json') -OutDir $deskOut @restoreArg 2>&1
    if ($LASTEXITCODE) { throw "footprint.ps1 failed on tests/desk:`n$($log -join "`n")" }
    $desk = (Get-Content (Join-Path $deskOut 'graph.json') -Raw | ConvertFrom-Json -Depth 64).graph
    Check 'desk: compiles' $desk.totals.compileErrors 0
    $de = @{}
    foreach ($e in $desk.entries) { $de[$e.id] = $e }
    $ops = { param($id) @($de[$id].entities | ForEach-Object { "$($_.id.Split('.')[-1]):$($_.ops)" }) }

    # RequestHandler<TicketDto> is abstract: its Save() calls Validate() and Add() of TicketHandler, not of InvoiceHandler
    CheckSet 'desk: calls go through the abstract handler to the right override' $de['TicketsController.Create'].calls @(
        'Desk.TicketsController::Create|Desk.RequestHandler`1::Save',
        'Desk.RequestHandler`1::Save|Desk.TicketHandler::Validate',
        'Desk.TicketHandler::Validate|Desk.RequestHandler`1::Validate',
        'Desk.RequestHandler`1::Save|Desk.TicketHandler::Add',
        'Desk.TicketHandler::Add|Desk.Repository`1::Add',
        'Desk.RequestHandler`1::Save|Desk.RequestHandler`1::Commit')
    CheckSet 'desk: the other handler uses the inherited virtual method' $de['InvoicesController.Create'].calls @(
        'Desk.InvoicesController::Create|Desk.RequestHandler`1::Save',
        'Desk.RequestHandler`1::Save|Desk.RequestHandler`1::Validate',
        'Desk.RequestHandler`1::Save|Desk.InvoiceHandler::Add',
        'Desk.InvoiceHandler::Add|Desk.Repository`1::Add',
        'Desk.RequestHandler`1::Save|Desk.RequestHandler`1::Commit')
    CheckSet 'desk: an injected abstract class is wired to the matching subclass' @($desk.edges | Where-Object from -eq 'Desk.TicketsController' | ForEach-Object { "$($_.to) via $($_.via)" }) 'Desk.TicketHandler via Desk.RequestHandler`1', 'Desk.DeskDbContext via '

    CheckSet 'desk: entities (DbSet, Entity<T>(), Set<T>())' $desk.entities.name 'Archive', 'Customer', 'Invoice', 'Note', 'Ticket'
    Check 'desk: Create adds through a generic repository' (& $ops 'TicketsController.Create') 'Ticket:C'
    Check 'desk: the same repository for another entity' (& $ops 'InvoicesController.Create') 'Invoice:C'
    CheckSet 'desk: AsTracking() and Include() only read' (& $ops 'TicketsController.Get') 'Customer:R', 'Ticket:R'
    Check 'desk: an entity that changes itself, then SaveChanges' (& $ops 'TicketsController.Close') 'Ticket:RU'
    Check 'desk: a change that is never saved is not a write' (& $ops 'TicketsController.Preview') 'Ticket:R'
    CheckSet 'desk: adding to a navigation collection' (& $ops 'TicketsController.AddNote') 'Note:C', 'Ticket:RU'
    CheckSet 'desk: found ?? new Customer()' (& $ops 'TicketsController.Assign') 'Customer:CR', 'Ticket:RU'
    Check 'desk: Entry(x).State = Modified' (& $ops 'TicketsController.Replace') 'Ticket:U'
    Check 'desk: ExecuteDelete' (& $ops 'TicketsController.Delete') 'Ticket:RD'
    Check 'desk: SQL text is reported, not guessed' "$(& $ops 'InvoicesController.Recount')|$($de['InvoicesController.Recount'].rawSql)" '|Desk.InvoicesController::Recount'
    Check 'desk: a type argument known at the call site is followed' "$(& $ops 'InvoicesController.Purge')|$($de['InvoicesController.Purge'].openSets)" 'Invoice:RD|'
    Check 'desk: an unknown entity type is reported' $de['InvoicesController.PurgeAny'].openSets 'Desk.InvoicesController::Wipe'
    $ticket = $desk.entities | Where-Object name -eq 'Ticket'
    Check 'desk: Ticket counts (create, read, update, delete, writers)' "$($ticket.creates) $($ticket.reads) $($ticket.updates) $($ticket.deletes) $($ticket.writers)" '1 6 4 1 6'
    $deskMd = Get-Content (Join-Path $deskOut 'report.md') -Raw
    Check 'desk: report.md lists writers and unused entities' ($deskMd.Contains('## Entities (EF Core)') -and $deskMd.Contains('`InvoicesController.Create` (C)') -and $deskMd.Contains('Not used by any entry point: `Archive`')) $true
    $second = Join-Path $work 'desk-out2'
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'desk.json') -OutDir $second 2>&1
    $graphText = { param($dir) (Get-Content (Join-Path $dir 'graph.json') -Raw) -replace '^.*?,"graph":', '' }
    Check 'desk: the same code gives the same graph' ((& $graphText $deskOut) -ceq (& $graphText $second)) $true

    # --- tests/relay: concrete types through forwarding methods, a repository from a package, wide calls ---
    Copy-Item (Join-Path $PSScriptRoot 'relay') (Join-Path $work 'relay') -Recurse
    Get-ChildItem (Join-Path $work 'relay') -Recurse -Directory | Where-Object { $_.Name -in 'bin', 'obj' } | Remove-Item -Recurse -Force
    Copy-Item (Join-Path $PSScriptRoot 'relay.json') (Join-Path $work 'relay.json')
    $relayOut = Join-Path $work 'relay-out'
    $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'relay.json') -OutDir $relayOut @restoreArg 2>&1
    if ($LASTEXITCODE) { throw "footprint.ps1 failed on tests/relay:`n$($log -join "`n")" }
    $relay = (Get-Content (Join-Path $relayOut 'graph.json') -Raw | ConvertFrom-Json -Depth 64).graph
    $re = @{}
    foreach ($e in $relay.entries) { $re[$e.id] = $e }
    $rops = { param($id, $key = 'entities') @($re[$id].$key | ForEach-Object { "$($_.id.Split('.')[-1]):$($_.ops)" }) }
    Check 'relay: compiles' $relay.totals.compileErrors 0
    CheckSet 'relay: the package types are not part of the codebase' $relay.entities.name 'Account', 'Audit', 'Note'
    CheckSet 'relay: a command passed on as ICommand still reaches its own handler' $re['AccountsController.Open'].calls @(
        'Relay.AccountsController::Open|Relay.AccountsModule::Execute',
        'Relay.AccountsModule::Execute|Relay.Executor::Run',
        'Relay.Executor::Run|Relay.OpenAccountHandler::Handle')
    Check 'relay: ... and what the handler writes' (& $rops 'AccountsController.Open') 'Account:C'
    Check 'relay: the other command, the other handler' (& $rops 'AccountsController.Close') 'Account:RD'
    CheckSet 'relay: a generic extension method on IMapper<Account, AccountModel> reaches that mapper only' $re['ReportsController.Show'].calls @(
        'Relay.ReportsController::Show|Relay.MapperExtensions::MapTo',
        'Relay.MapperExtensions::MapTo|Relay.AccountMapper::Map')
    Check 'relay: ... so the other mapper''s write is not counted' (& $rops 'ReportsController.Show') 'Account:R'
    Check 'relay: AddAsync of a package repository creates' (& $rops 'NotesController.Add') 'Note:C'
    Check 'relay: ListAsync reads' (& $rops 'NotesController.All') 'Note:R'
    Check 'relay: DeleteAsync deletes' (& $rops 'NotesController.Drop') 'Note:D'
    Check 'relay: a call to more classes than wideDispatch is reported' "$($re['ExportController.Run'].wideCalls.call)|$($re['ExportController.Run'].wideCalls.targets)" 'Relay.ExportController::Run -> Export|3'
    Check 'relay: what only the wide call writes is uncertain' "$(& $rops 'ExportController.Run')|$(& $rops 'ExportController.Run' 'uncertainEntities')" 'Audit:C|Account:C Note:C'
    Check 'relay: a change in a handler saved by a decorator around it is a write' "$(& $rops 'RenameController.Rename')|$($re['RenameController.Rename'].savedBy)" 'Account:RU|Relay.UnitOfWorkDecorator`1'
    Check 'relay: a handler that saves itself names no wrapper' "$($re['AccountsController.Close'].savedBy)" ''
    Check 'relay: Razor Page handlers are entry points' "$(& $rops 'AccountPage.OnPostAsync')|$(@($re['Relay.AccountPage.OnGet'].entities).Count)" 'Account:C|0'
    $pageIds = @($relay.entries | Where-Object { $_.type -like '*AccountPage' } | ForEach-Object { "$($_.id)=$($_.type)" } | Sort-Object)
    Check 'relay: entry points that would share an id get the part of their namespace that tells them apart' ($pageIds -join ' ') 'AccountPage.OnPostAsync=Relay.AccountPage Legacy.Admin.AccountPage.OnGet=Relay.Legacy.Admin.AccountPage Relay.AccountPage.OnGet=Relay.AccountPage Relay.Admin.AccountPage.OnGet=Relay.Admin.AccountPage'
    Check 'relay: every entry point id is unique' (@($relay.entries.id | Group-Object | Where-Object Count -gt 1).Count) 0
    $relayRepoCfg = Join-Path $work 'relay-auto/relay-auto.json'
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Repo (Join-Path $work 'relay') -Config $relayRepoCfg -OutDir (Join-Path $work 'relay-auto-out') @restoreArg 2>&1
    Check '-Repo: the starter config finds Razor Pages' (@((Get-Content $relayRepoCfg -Raw | ConvertFrom-Json).entryPoints.kind) -contains 'razor page') $true
    Check 'relay: an entity that changes its own collection field, then SaveChanges' (& $rops 'TagsController.Tag') 'Account:RU'
    Check 'relay: a type that is a collection of itself does not stop the run' "$($re.ContainsKey('TreeController.Rename'))|$(@($re['TreeController.Rename'].entities).Count)" 'True|0'
    Check 'relay: uncertain writers are counted apart' "$(($relay.entities | Where-Object name -eq 'Account').writers) $(($relay.entities | Where-Object name -eq 'Account').uncertainWriters)" '5 1'

    # --- examples: layered vs. vertical slices ---
    $example = @{}
    foreach ($x in 'layered', 'slices') {
        $exOut = Join-Path $work "example-$x"
        $log = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $repo "examples/$x/$x.json") -OutDir $exOut @restoreArg 2>&1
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
    Check 'examples: both compile' "$($L.totals.compileErrors) $($V.totals.compileErrors)" '0 0'
    Check 'examples: module method counts sum to totals.methods' "$(($L.modules | Measure-Object methods -Sum).Sum) $(($V.modules | Measure-Object methods -Sum).Sum)" "$($L.totals.methods) $($V.totals.methods)"
    Check 'examples: tokens estimated for Claude Opus 5.5' "$($example.layered.meta.tokens.model)|$($example.layered.meta.tokens.charsPerToken)" 'claude-opus-5-5|3.1'
    CheckSet 'examples: IOrderRepository.Find, declared in IRepository<T>, leads to OrderRepository only' @(($L.entries | Where-Object id -eq 'OrdersController.Get').calls | Where-Object { $_ -match 'Repository::Find$' } | ForEach-Object { $_.Split('|')[1] } | Sort-Object -Unique) 'Shop.Data.Repositories.OrderRepository::Find'
    $cpp = $V.entries | Where-Object id -eq 'ChangeProductPriceEndpoint'
    CheckSet 'examples: Needed data types follow var and lambdas, and leave out the injected ShopStore' $cpp.refs @(
        'Shop.Web.Domain.Customer', 'Shop.Web.Domain.Order', 'Shop.Web.Domain.OrderLine', 'Shop.Web.Domain.Product',
        'Shop.Web.Features.Catalog.ChangeProductPriceRequest', 'Shop.Web.Features.Catalog.ProductDetails')
    $medianOf = { param($g, $k) [double](@($g.entries | ForEach-Object { $_.$k.lines } | Sort-Object))[[Math]::Floor(($g.entries.Count - 1) / 2 + 0.5)] }
    foreach ($k in 'needed', 'opened', 'reachable') {
        Check "examples: slices need less $k code per entry point (median lines)" ((& $medianOf $V $k) -lt (& $medianOf $L $k)) $true
    }

    # --- tokens per model ---
    $outModel = Join-Path $work 'out-model'
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'shop.json') -OutDir $outModel -Model claude-opus-5-5 2>&1
    $withModel = Get-Content (Join-Path $outModel 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    Check 'tokens: model from -Model' "$($withModel.meta.tokens.model)|$($withModel.meta.tokens.charsPerToken)|$($withModel.meta.tokens.context)" 'claude-opus-5-5|3.1|1000000'
    Check 'tokens: the model counts more tokens' ($withModel.graph.totals.tokens -gt $g.totals.tokens) $true
    Check 'tokens: Opened at 3.1 characters per token' ($withModel.graph.entries | Where-Object id -eq 'OrdersController.Post').opened.tokens (Tokens $openedPost 3.1)
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config (Join-Path $work 'shop.json') -OutDir (Join-Path $work 'out-bad') -Model no-such-model 2>&1
    Check 'tokens: an unknown model stops the run' ($LASTEXITCODE -ne 0) $true
    $modelsOut = (pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -ListModels 2>&1) -join "`n"
    Check '-ListModels: includes Claude, OpenAI and Gemini models' ($modelsOut.Contains('claude-opus-5-5') -and $modelsOut.Contains('gpt-5') -and $modelsOut.Contains('gemini-2.5-pro')) $true
    # -Model overrides charsPerToken in the config
    $cptCfg = Join-Path $work 'shop-cpt.json'
    $shopJsonObj = Get-Content (Join-Path $work 'shop.json') -Raw | ConvertFrom-Json
    $shopJsonObj | Add-Member -NotePropertyName charsPerToken -NotePropertyValue 3.5
    [IO.File]::WriteAllText($cptCfg, ($shopJsonObj | ConvertTo-Json -Depth 10))
    $outOverride = Join-Path $work 'out-model-override'
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Config $cptCfg -OutDir $outOverride -Model gpt-5 2>&1
    $withOverride = Get-Content (Join-Path $outOverride 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    Check 'tokens: -Model overrides charsPerToken from config' "$($withOverride.meta.tokens.model)|$($withOverride.meta.tokens.charsPerToken)" 'gpt-5|4'

    # --- -Repo one-command flow, on code that no longer compiles ---
    [IO.File]::WriteAllText((Join-Path $shop 'src/Shop.Catalog/Broken.cs'), "namespace Shop.Catalog;`npublic class Broken { public void Go() => new MissingType().Run(); }`n")
    # a nullable warning promoted by TreatWarningsAsErrors is not a compile error that breaks the analysis
    [IO.File]::WriteAllText((Join-Path $shop 'Directory.Build.props'), "<Project><PropertyGroup><TreatWarningsAsErrors>true</TreatWarningsAsErrors><Nullable>enable</Nullable></PropertyGroup></Project>`n")
    [IO.File]::WriteAllText((Join-Path $shop 'src/Shop.Catalog/NullableWarning.cs'), "namespace Shop.Catalog;`npublic class NullableWarning { public string Name { get; set; } }`n")
    $repoCfg = Join-Path $work 'auto/shop-auto.json'
    $repoOut = Join-Path $work 'auto-out'
    $null = pwsh -NoProfile -File (Join-Path $repo 'footprint.ps1') -Repo $shop -Config $repoCfg -OutDir $repoOut @restoreArg 2>&1
    Check '-Repo: exit 0 and creates config + snapshot' ($LASTEXITCODE -eq 0 -and (Test-Path $repoCfg) -and (Test-Path (Join-Path $repoOut 'index.html'))) $true
    Check '-Repo: starter config names the default model' (Get-Content $repoCfg -Raw | ConvertFrom-Json).model 'claude-opus-5-5'
    $broken = Get-Content (Join-Path $repoOut 'graph.json') -Raw | ConvertFrom-Json -Depth 64
    Check 'compile errors: the one real error counted, not warnings-as-errors' $broken.graph.totals.compileErrors 1
    Check 'compile errors: reported per project' (@($broken.graph.diagnostics | Where-Object project -eq 'Shop.Catalog').Count) 1
    Check 'compile errors: sample names the file' (@($broken.graph.diagnostics)[0].samples[0] -match '^src/Shop\.Catalog/Broken\.cs:2: CS0246') $true
    Check 'compile errors: report.md warns' ((Get-Content (Join-Path $repoOut 'report.md') -Raw).Contains('The code did not compile')) $true

    # --- viewer HTML checks ---
    $viewerHtml = Get-Content (Join-Path $out 'index.html') -Raw
    Check 'viewer: embeds snapshot data' (-not $viewerHtml.Contains('/*__DATA__*/null')) $true
    Check 'viewer: has a Guide tab and no tooltips or compare UI' ($viewerHtml.Contains("['guide', 'Guide']") -and $viewerHtml.Contains('id="guide-cost"') -and -not $viewerHtml.Contains('data-tip') -and -not $viewerHtml.Contains('btn-compare') -and -not $viewerHtml.Contains('s-compare')) $true
    Check 'viewer: has a Data tab' ($viewerHtml.Contains("['data', 'Data']") -and $viewerHtml.Contains('id="guide-data"')) $true
    $typeDetailFn = [regex]::Match($viewerHtml, 'function showTypeDetail\(t\) \{[\s\S]*?\n    \}').Value
    $edgeDetailFn = [regex]::Match($viewerHtml, 'function showEdgeDetail\(r, c\) \{[\s\S]*?\n    \}').Value
    Check 'viewer: showTypeDetail uses e.via (not e.impls) and showEdgeDetail uses e.impls' ($typeDetailFn.Contains('e.via') -and -not $typeDetailFn.Contains('e.impls') -and $edgeDetailFn.Contains('e.impls.length')) $true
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
