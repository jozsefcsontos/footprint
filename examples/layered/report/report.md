# Footprint: Shop, layered

Commit `e241f97` (2026-12-04), generated 2026-12-04 23:36 by [Footprint 1.0.0](https://github.com/jozsefcsontos/footprint) from `layered.json`.
Metrics: Roslyn `CodeAnalysisMetricData` (Visual Studio Enterprise standard formulas).

## Summary

| Metric | Value | Status / Detail |
|---|---:|---|
| Projects / Files | 3 / 44 | 61 types (61 public), 161 methods |
| Source / Executable lines | 951 / 358 | |
| Maintainability Index (0-100) | 87 | Lowest method: 50 (Green); Red (<10): 0, Yellow (10-19): 0, Green (20+): 161 |
| Cyclomatic Complexity | 299 | Max method: 10; Red (>20): 0, Yellow (11-20): 0 |
| Class Coupling | avg 6.0 / max 34 | Red (>30): 1, Yellow (16-30): 6 |
| Max Depth of Inheritance | 3 | Red (6+): 0 |
| Dependencies (DI / endpoint) | 36 | Cross-module: 6 |
| Dependency cycles | 1 module / 0 class | Circular dependencies found |
| Entry points | 14 | |
| Interfaces | 15 | |

## Assemblies

| Project | MI (0-100) | Cyclomatic Complexity | Class Coupling | Depth of Inheritance | Source Lines | Executable Lines |
|---|---:|---:|---:|---:|---:|---:|
| Shop.Business | 94 | 169 | 52 | 2 | 594 | 195 |
| Shop.Data | 95 | 107 | 26 | 1 | 198 | 55 |
| Shop.Web | 71 | 23 | 51 | 3 | 159 | 108 |

## Modules

| Module | Types | Methods | MI | CC | Max Method CC | Coupling | Ca | Ce | Instability | Crossings Out | Cycle |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Catalog | 9 | 38 | 92 | 64 | 10 | 43 | 2 | 7 | 0.78 | 2 | Yes |
| Ordering | 23 | 76 | 93 | 123 | 7 | 60 | 2 | 7 | 0.78 | 3 | Yes |
| Customers | 8 | 28 | 91 | 48 | 8 | 43 | 2 | 5 | 0.71 | 1 | Yes |
| Shared *(shared)* | 21 | 54 | 91 | 64 | 3 | 53 | 8 | 0 | 0.00 | 0 | No |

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

## Entry Points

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

