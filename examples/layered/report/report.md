# Footprint: Shop, layered

Commit `4d11cdb` (2026-12-05), generated 2026-12-06 22:29 by [Footprint 2.0.0](https://github.com/jozsefcsontos/footprint) from `layered.json`.
Code metrics: Roslyn `CodeAnalysisMetricData` (Visual Studio formulas). Tokens: estimated for Claude Opus 5.5 at 3.1 characters per token.

## Summary

| Metric | Value | Status / Detail |
|---|---:|---|
| Projects / Files | 3 / 44 | 61 types (61 public), 161 methods |
| Source / Executable lines | 951 / 358 | 1,079 physical lines, 12,030 tokens |
| Maintainability Index (0-100) | 87 | Lowest method: 50 (Green); Red (<10): 0, Yellow (10-19): 0, Green (20+): 161 |
| Cyclomatic Complexity | 299 | Max method: 10; Red (>20): 0, Yellow (11-20): 0 |
| Class Coupling | avg 6.0 / max 34 | Red (>30): 1, Yellow (16-30): 6 |
| Max Depth of Inheritance | 3 | Red (6+): 0 |
| Dependencies (DI / endpoint) | 36 | Cross-module: 6 |
| Dependency cycles | 1 module / 0 class | Circular dependencies found |
| Entry points | 14 | |
| Interfaces | 15 | |

## How much code do you have to read to change one thing?

To change a typical feature you read **501 lines in 20 files**. Only **103 lines** of that actually run for the feature. Through its dependencies it is wired to **483 lines** that a change could affect. Smaller is better.

- **Code it runs**: the methods the feature executes (following calls through interfaces) plus the data types they use.
- **Code you read**: the whole files those methods and types live in: what you open to follow the feature.
- **Code it depends on**: the whole files of everything the feature is wired to through dependency injection, called or not.

"Typical" is the median of all entry points (controller actions, endpoints, jobs, handlers). The viewer's Guide tab explains the measures with an example.

| Measure | Typical (median) | Worst 10% (p90) | Largest |
|---|---:|---:|---:|
| Code it runs | 103 lines, 1,393 tokens | 118 lines, 1,774 tokens | 183 lines, 2,679 tokens |
| Code you read | 501 lines, 5,438 tokens | 575 lines, 6,396 tokens | 690 lines, 7,441 tokens |
| Code it depends on | 483 lines, 4,996 tokens | 628 lines, 6,589 tokens | 628 lines, 6,589 tokens |
| Files you read | 20 | 23 | 29 |
| Call depth | 4 | 6 | 6 |
| Modules on the call path | 4 | 4 | 4 |

For an AI coding agent: the largest amount of code you read is 0.7% of the 1,000,000-token context window of Claude Opus 5.5.

### The most expensive entry points

| Entry point | Module | Code it runs | Code you read | Code it depends on | Files you read | Depth | Classes | Modules |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| `OrdersController.Place` | Ordering | 183 lines / 2,679 tk | 690 / 7,441 tk | 628 / 6,589 tk | 29 | 5 | 15 | 4 |
| `OrdersController.Cancel` | Ordering | 114 lines / 1,598 tk | 575 / 6,396 tk | 628 / 6,589 tk | 21 | 6 | 11 | 4 |
| `ProductsController.ChangePrice` | Catalog | 113 lines / 1,664 tk | 553 / 6,030 tk | 483 / 4,996 tk | 23 | 4 | 12 | 4 |
| `AbandonedOrdersJob` | Ordering | 103 lines / 1,453 tk | 541 / 5,934 tk | 594 / 6,275 tk | 20 | 6 | 10 | 4 |
| `OrdersController.Ship` | Ordering | 92 lines / 1,323 tk | 525 / 5,883 tk | 628 / 6,589 tk | 19 | 4 | 10 | 4 |
| `CustomersController.Register` | Customers | 118 lines / 1,748 tk | 514 / 5,511 tk | 383 / 3,949 tk | 22 | 4 | 12 | 4 |
| `CustomersController.ChangeAddress` | Customers | 112 lines / 1,774 tk | 501 / 5,438 tk | 383 / 3,949 tk | 21 | 4 | 11 | 4 |
| `OrdersController.Get` | Ordering | 77 lines / 1,091 tk | 443 / 5,136 tk | 628 / 6,589 tk | 15 | 4 | 8 | 4 |
| `ProductsController.Create` | Catalog | 107 lines / 1,393 tk | 482 / 5,037 tk | 483 / 4,996 tk | 20 | 4 | 11 | 4 |
| `OrdersController.ForCustomer` | Ordering | 66 lines / 865 tk | 419 / 4,671 tk | 628 / 6,589 tk | 14 | 3 | 7 | 4 |
| `ProductsController.Get` | Catalog | 63 lines / 821 tk | 397 / 4,340 tk | 483 / 4,996 tk | 14 | 4 | 8 | 4 |
| `ProductsController.Discontinue` | Catalog | 91 lines / 1,177 tk | 406 / 4,111 tk | 483 / 4,996 tk | 15 | 4 | 8 | 4 |
| `CustomersController.Get` | Customers | 74 lines / 1,034 tk | 383 / 4,109 tk | 383 / 3,949 tk | 15 | 4 | 8 | 4 |
| `ProductsController.List` | Catalog | 52 lines / 660 tk | 253 / 2,761 tk | 483 / 4,996 tk | 9 | 3 | 4 | 2 |

### Classes reached by the most entry points

A change to one of these classes can affect every entry point that reaches it through its dependencies.

| Class | Module | Entry points | Lines | MI | CC |
|---|---|---:|---:|---:|---:|
| `NotificationService` | Shared | 14 of 14 | 46 | 78 | 10 |
| `OrderRepository` | Ordering | 14 of 14 | 35 | 80 | 12 |
| `CustomerRepository` | Customers | 14 of 14 | 26 | 85 | 7 |
| `AuditLog` | Shared | 14 of 14 | 20 | 81 | 5 |
| `ShopStore` | Shared | 14 of 14 | 10 | 89 | 4 |
| `ConsoleEmailSender` | Shared | 14 of 14 | 5 | 94 | 1 |
| `SystemClock` | Shared | 14 of 14 | 4 | 100 | 2 |
| `ShopControllerBase` | Shared | 13 of 14 | 21 | 71 | 1 |
| `ProductRepository` | Catalog | 11 of 14 | 33 | 82 | 10 |
| `PricingService` | Shared | 11 of 14 | 9 | 87 | 3 |

## Assemblies

| Project | MI (0-100) | Cyclomatic Complexity | Class Coupling | Depth of Inheritance | Source Lines | Executable Lines |
|---|---:|---:|---:|---:|---:|---:|
| Shop.Business | 94 | 169 | 52 | 2 | 594 | 195 |
| Shop.Data | 95 | 107 | 26 | 1 | 198 | 55 |
| Shop.Web | 71 | 23 | 51 | 3 | 159 | 108 |

The overall Maintainability Index in the summary is the average of the assemblies' MI.

## Modules

| Module | Types | Methods | MI | CC | Max Method CC | Coupling | Ca | Ce | Instability | Crossings Out | Cycle |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Catalog | 9 | 31 | 92 | 64 | 10 | 43 | 2 | 7 | 0.78 | 2 | Yes |
| Ordering | 23 | 58 | 93 | 123 | 7 | 60 | 2 | 7 | 0.78 | 3 | Yes |
| Customers | 8 | 23 | 91 | 48 | 8 | 43 | 2 | 5 | 0.71 | 1 | Yes |
| Shared *(shared)* | 21 | 49 | 91 | 64 | 3 | 53 | 8 | 0 | 0.00 | 0 | No |

## Lowest Maintainability Index (Methods)

| Method | Module | MI | CC | Coupling | Exec Lines | Location |
|---|---|---:|---:|---:|---:|---|
| `OrderManager.Place` | Ordering | 50 (Green) | 7 | 25 | 17 | src/Shop.Business/Managers/OrderManager.cs:37 |
| `Program.<Main>$` | Shared | 52 (Green) | 1 | 10 | 21 | src/Shop.Web/Program.cs:1 |
| `ProductManager.ChangePrice` | Catalog | 55 (Green) | 6 | 18 | 14 | src/Shop.Business/Managers/ProductManager.cs:56 |
| `CustomerManager.Register` | Customers | 57 (Green) | 8 | 16 | 11 | src/Shop.Business/Managers/CustomerManager.cs:26 |
| `ProductManager.Create` | Catalog | 58 (Green) | 10 | 12 | 9 | src/Shop.Business/Managers/ProductManager.cs:35 |
| `CustomerManager.ChangeAddress` | Customers | 59 (Green) | 2 | 16 | 12 | src/Shop.Business/Managers/CustomerManager.cs:48 |
| `OrderManager.Ship` | Ordering | 60 (Green) | 4 | 12 | 10 | src/Shop.Business/Managers/OrderManager.cs:82 |
| `NotificationService.OrderPlaced` | Shared | 61 (Green) | 3 | 9 | 8 | src/Shop.Business/Services/NotificationService.cs:27 |
| `OrderManager.OrderManager` | Ordering | 62 (Green) | 1 | 10 | 10 | src/Shop.Business/Managers/OrderManager.cs:21 |
| `OrderManager.CancelOrder` | Ordering | 63 (Green) | 2 | 14 | 8 | src/Shop.Business/Managers/OrderManager.cs:113 |
| `ProductManager.Discontinue` | Catalog | 65 (Green) | 3 | 8 | 7 | src/Shop.Business/Managers/ProductManager.cs:79 |
| `DiscountService.DiscountFor` | Ordering | 66 (Green) | 4 | 12 | 6 | src/Shop.Business/Services/DiscountService.cs:19 |
| `ProductManager.ProductManager` | Catalog | 67 (Green) | 1 | 7 | 7 | src/Shop.Business/Managers/ProductManager.cs:18 |
| `InventoryService.Move` | Ordering | 68 (Green) | 3 | 7 | 5 | src/Shop.Business/Services/InventoryService.cs:28 |
| `ProductRepository.Search` | Catalog | 71 (Green) | 3 | 11 | 4 | src/Shop.Data/Repositories/ProductRepository.cs:28 |
| `OrderManager.Cancel` | Ordering | 72 (Green) | 3 | 4 | 4 | src/Shop.Business/Managers/OrderManager.cs:74 |
| `CustomerManager.CustomerManager` | Customers | 72 (Green) | 1 | 5 | 5 | src/Shop.Business/Managers/CustomerManager.cs:16 |
| `AbandonedOrdersJob.ExecuteAsync` | Ordering | 73 (Green) | 3 | 5 | 4 | src/Shop.Web/Jobs/AbandonedOrdersJob.cs:16 |
| `AuditLog.Record` | Shared | 73 (Green) | 2 | 3 | 3 | src/Shop.Business/Services/AuditLog.cs:17 |
| `DtoMapper.ToDto` | Shared | 74 (Green) | 1 | 12 | 3 | src/Shop.Business/Dtos/DtoMapper.cs:25 |

## Highest Cyclomatic Complexity (Methods)

| Method | Module | CC | MI | Coupling | Exec Lines | Location |
|---|---|---:|---:|---:|---:|---|
| `ProductManager.Create` | Catalog | 10 | 58 | 12 | 9 | src/Shop.Business/Managers/ProductManager.cs:35 |
| `CustomerManager.Register` | Customers | 8 | 57 | 16 | 11 | src/Shop.Business/Managers/CustomerManager.cs:26 |
| `OrderManager.Place` | Ordering | 7 | 50 | 25 | 17 | src/Shop.Business/Managers/OrderManager.cs:37 |
| `CustomerManager.ValidateAddress` | Customers | 7 | 84 | 4 | 1 | src/Shop.Business/Managers/CustomerManager.cs:67 |
| `ProductManager.ChangePrice` | Catalog | 6 | 55 | 18 | 14 | src/Shop.Business/Managers/ProductManager.cs:56 |
| `OrderManager.Ship` | Ordering | 4 | 60 | 12 | 10 | src/Shop.Business/Managers/OrderManager.cs:82 |
| `DiscountService.DiscountFor` | Ordering | 4 | 66 | 12 | 6 | src/Shop.Business/Services/DiscountService.cs:19 |
| `NotificationService.OrderPlaced` | Shared | 3 | 61 | 9 | 8 | src/Shop.Business/Services/NotificationService.cs:27 |
| `ProductManager.Discontinue` | Catalog | 3 | 65 | 8 | 7 | src/Shop.Business/Managers/ProductManager.cs:79 |
| `InventoryService.Move` | Ordering | 3 | 68 | 7 | 5 | src/Shop.Business/Services/InventoryService.cs:28 |
| `ProductRepository.Search` | Catalog | 3 | 71 | 11 | 4 | src/Shop.Data/Repositories/ProductRepository.cs:28 |
| `OrderManager.Cancel` | Ordering | 3 | 72 | 4 | 4 | src/Shop.Business/Managers/OrderManager.cs:74 |
| `AbandonedOrdersJob.ExecuteAsync` | Ordering | 3 | 73 | 5 | 4 | src/Shop.Web/Jobs/AbandonedOrdersJob.cs:16 |
| `InventoryService.EnsureAvailable` | Ordering | 3 | 80 | 3 | 2 | src/Shop.Business/Services/InventoryService.cs:18 |
| `ShippingCalculator.CostFor` | Ordering | 3 | 81 | 2 | 2 | src/Shop.Business/Services/ShippingCalculator.cs:9 |
| `CustomerManager.ChangeAddress` | Customers | 2 | 59 | 16 | 12 | src/Shop.Business/Managers/CustomerManager.cs:48 |
| `OrderManager.CancelOrder` | Ordering | 2 | 63 | 14 | 8 | src/Shop.Business/Managers/OrderManager.cs:113 |
| `AuditLog.Record` | Shared | 2 | 73 | 3 | 3 | src/Shop.Business/Services/AuditLog.cs:17 |
| `OrderRepository.OpenOrdersWithProduct` | Ordering | 2 | 75 | 11 | 3 | src/Shop.Data/Repositories/OrderRepository.cs:31 |
| `OrderManager.CancelAbandoned` | Ordering | 2 | 76 | 6 | 3 | src/Shop.Business/Managers/OrderManager.cs:105 |

## Highest Class Coupling (Classes)

| Class | Module | Coupling | MI | CC | DIT | Fan-Out | Fan-In | Exec Lines |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| `OrderManager` | Ordering | 34 | 64 | 24 | 1 | 10 | 2 | 56 |
| `ProductManager` | Catalog | 24 | 66 | 24 | 1 | 7 | 1 | 40 |
| `CustomerManager` | Customers | 24 | 67 | 21 | 1 | 5 | 1 | 32 |
| `DtoMapper` | Shared | 21 | 82 | 8 | 1 | 0 | 0 | 10 |
| `OrdersController` | Ordering | 17 | 76 | 6 | 3 | 1 | 0 | 21 |
| `ProductsController` | Catalog | 17 | 76 | 6 | 3 | 1 | 0 | 21 |
| `OrderRepository` | Ordering | 16 | 80 | 12 | 1 | 1 | 4 | 19 |
| `NotificationService` | Shared | 14 | 78 | 10 | 1 | 2 | 3 | 16 |
| `ProductRepository` | Catalog | 14 | 82 | 10 | 1 | 1 | 3 | 14 |
| `CustomersController` | Customers | 14 | 77 | 4 | 3 | 1 | 0 | 13 |
| `CustomerRepository` | Customers | 14 | 85 | 7 | 1 | 1 | 3 | 10 |
| `DiscountService` | Ordering | 13 | 71 | 5 | 1 | 2 | 1 | 8 |
| `Program` | Shared | 10 | 44 | 2 | 1 | 0 | 0 | 42 |
| `ShopControllerBase` | Shared | 9 | 71 | 1 | 2 | 0 | 0 | 5 |
| `InventoryService` | Ordering | 8 | 79 | 9 | 1 | 2 | 1 | 11 |
| `PricingService` | Shared | 8 | 87 | 3 | 1 | 0 | 3 | 4 |
| `Order` | Ordering | 7 | 100 | 28 | 1 | 0 | 0 | 2 |
| `AbandonedOrdersJob` | Ordering | 6 | 81 | 4 | 2 | 1 | 0 | 6 |
| `OrderDto` | Ordering | 6 | 100 | 1 | 1 | 0 | 0 | 0 |
| `IOrderManager` | Ordering | 6 | 100 | 6 | 0 | 0 | 0 | 0 |

## Dependency Cycles

### Module cycles

- Catalog <-> Customers <-> Ordering

## Module Dependency Matrix

Rows depend on columns; each cell counts class-to-class dependencies. Columns marked *(shared)* do not count as module crossings.

| | Catalog | Ordering | Customers | Shared *(shared)* |
|---|---|---|---|---|
| **Catalog** | (2) | 1 | 1 | 5 |
| **Ordering** | 2 | (7) | 1 | 7 |
| **Customers** |  | 1 | (2) | 4 |
| **Shared** |  |  |  | (3) |

## Entry Points (complexity)

| Entry point | Kind | Module | Depth | Methods | Classes | Modules | Total CC | Lowest MI | Exec Lines |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|
| `OrdersController.Place` | controller | Ordering | 5 | 28 | 15 | 4 | 46 | 50 | 75 |
| `CustomersController.Register` | controller | Customers | 4 | 16 | 12 | 4 | 31 | 57 | 40 |
| `CustomersController.ChangeAddress` | controller | Customers | 4 | 20 | 11 | 4 | 30 | 59 | 42 |
| `ProductsController.ChangePrice` | controller | Catalog | 4 | 20 | 12 | 4 | 27 | 55 | 41 |
| `OrdersController.Cancel` | controller | Ordering | 6 | 19 | 11 | 4 | 26 | 63 | 40 |
| `AbandonedOrdersJob` | job | Ordering | 6 | 16 | 10 | 4 | 24 | 63 | 35 |
| `ProductsController.Create` | controller | Catalog | 4 | 13 | 11 | 4 | 23 | 58 | 32 |
| `OrdersController.Ship` | controller | Ordering | 4 | 16 | 10 | 4 | 21 | 60 | 32 |
| `ProductsController.Discontinue` | controller | Catalog | 4 | 14 | 8 | 4 | 19 | 65 | 29 |
| `CustomersController.Get` | controller | Customers | 4 | 10 | 8 | 4 | 12 | 74 | 20 |
| `OrdersController.Get` | controller | Ordering | 4 | 9 | 8 | 4 | 11 | 76 | 14 |
| `ProductsController.Get` | controller | Catalog | 4 | 9 | 8 | 4 | 10 | 76 | 13 |
| `OrdersController.ForCustomer` | controller | Ordering | 3 | 8 | 7 | 4 | 9 | 76 | 15 |
| `ProductsController.List` | controller | Catalog | 3 | 4 | 4 | 2 | 6 | 71 | 12 |

