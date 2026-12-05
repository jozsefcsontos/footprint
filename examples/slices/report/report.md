# Footprint: Shop, vertical slices

Commit `c84dae6` (2026-12-05), generated 2026-12-05 23:18 by [Footprint 1.1.0](https://github.com/jozsefcsontos/footprint) from `slices.json`.
Code metrics: Roslyn `CodeAnalysisMetricData` (Visual Studio formulas). Tokens: estimated for Claude Opus 5.5 at 3.1 characters per token.

## Summary

| Metric | Value | Status / Detail |
|---|---:|---|
| Projects / Files | 1 / 26 | 58 types (58 public), 76 methods |
| Source / Executable lines | 774 / 307 | 853 physical lines, 9,915 tokens |
| Maintainability Index (0-100) | 86 | Lowest method: 47 (Green); Red (<10): 0, Yellow (10-19): 0, Green (20+): 76 |
| Cyclomatic Complexity | 224 | Max method: 10; Red (>20): 0, Yellow (11-20): 0 |
| Class Coupling | avg 7.2 / max 29 | Red (>30): 0, Yellow (16-30): 10 |
| Max Depth of Inheritance | 2 | Red (6+): 0 |
| Dependencies (DI / endpoint) | 53 | Cross-module: 0 |
| Dependency cycles | 0 module / 0 class | None |
| Entry points | 14 | |
| Interfaces | 2 | |

## How much code do you have to read to change one thing?

To change a typical feature you read **138 lines in 6 files**. Only **55 lines** of that actually run for the feature. Through its dependencies it is wired to **109 lines** that a change could affect. Smaller is better.

- **Code it runs**: the methods the feature executes (following calls through interfaces) plus the data types they use.
- **Code you read**: the whole files those methods and types live in: what you open to follow the feature.
- **Code it depends on**: the whole files of everything the feature is wired to through dependency injection, called or not.

"Typical" is the median of all entry points (controller actions, endpoints, jobs, handlers). The viewer's Guide tab explains the measures with an example.

| Measure | Typical (median) | Worst 10% (p90) | Largest |
|---|---:|---:|---:|
| Code it runs | 55 lines, 829 tokens | 84 lines, 1,199 tokens | 133 lines, 2,072 tokens |
| Code you read | 138 lines, 1,374 tokens | 216 lines, 2,159 tokens | 252 lines, 2,804 tokens |
| Code it depends on | 109 lines, 1,018 tokens | 185 lines, 1,786 tokens | 198 lines, 2,242 tokens |
| Files you read | 6 | 8 | 9 |
| Call depth | 3 | 5 | 6 |
| Modules on the call path | 2 | 2 | 2 |

For an AI coding agent: the largest amount of code you read is 0.3% of the 1,000,000-token context window of Claude Opus 5.5.

### The most expensive entry points

| Entry point | Module | Code it runs | Code you read | Code it depends on | Files you read | Depth | Classes | Modules |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| `PlaceOrderEndpoint` | Ordering | 133 lines / 2,072 tk | 252 / 2,804 tk | 198 / 2,242 tk | 9 | 5 | 7 | 2 |
| `AbandonedOrdersJob` | Ordering | 84 lines / 1,121 tk | 216 / 2,159 tk | 185 / 1,786 tk | 8 | 5 | 5 | 2 |
| `RegisterCustomerEndpoint` | Customers | 64 lines / 1,102 tk | 177 / 1,912 tk | 112 / 1,109 tk | 8 | 4 | 8 | 2 |
| `ChangeProductPriceEndpoint` | Catalog | 80 lines / 1,199 tk | 181 / 1,841 tk | 116 / 1,146 tk | 8 | 3 | 5 | 2 |
| `CancelOrderEndpoint` | Ordering | 84 lines / 1,177 tk | 182 / 1,775 tk | 151 / 1,403 tk | 7 | 6 | 5 | 2 |
| `ChangeCustomerAddressEndpoint` | Customers | 62 lines / 1,028 tk | 158 / 1,702 tk | 109 / 1,035 tk | 7 | 4 | 7 | 2 |
| `CreateProductEndpoint` | Catalog | 46 lines / 765 tk | 138 / 1,374 tk | 103 / 995 tk | 6 | 3 | 5 | 2 |
| `ShipOrderEndpoint` | Ordering | 53 lines / 829 tk | 128 / 1,281 tk | 110 / 1,018 tk | 5 | 3 | 4 | 2 |
| `DiscontinueProductEndpoint` | Catalog | 55 lines / 720 tk | 102 / 956 tk | 87 / 732 tk | 4 | 3 | 3 | 2 |
| `GetOrderEndpoint` | Ordering | 38 lines / 659 tk | 78 / 877 tk | 48 / 560 tk | 3 | 3 | 3 | 2 |
| `GetCustomerEndpoint` | Customers | 39 lines / 572 tk | 87 / 861 tk | 41 / 350 tk | 4 | 4 | 4 | 2 |
| `ListCustomerOrdersEndpoint` | Ordering | 38 lines / 549 tk | 78 / 784 tk | 48 / 467 tk | 3 | 2 | 2 | 1 |
| `ListProductsEndpoint` | Catalog | 21 lines / 353 tk | 44 / 451 tk | 47 / 479 tk | 2 | 2 | 2 | 1 |
| `GetProductEndpoint` | Catalog | 17 lines / 283 tk | 40 / 380 tk | 43 / 407 tk | 2 | 2 | 2 | 1 |

### Classes reached by the most entry points

A change to one of these classes can affect every entry point that reaches it through its dependencies.

| Class | Module | Entry points | Lines | MI | CC |
|---|---|---:|---:|---:|---:|
| `ShopStore` | Shared | 14 of 14 | 10 | 89 | 4 |
| `AuditLog` | Shared | 9 of 14 | 20 | 81 | 5 |
| `SystemClock` | Shared | 9 of 14 | 4 | 100 | 2 |
| `ConsoleEmailSender` | Shared | 7 of 14 | 5 | 94 | 1 |
| `Stock` | Ordering | 3 of 14 | 25 | 81 | 6 |
| `CancelOrderHandler` | Ordering | 2 of 14 | 39 | 67 | 7 |
| `PlaceOrderHandler` | Ordering | 1 of 14 | 83 | 60 | 20 |
| `CreateProductHandler` | Catalog | 1 of 14 | 37 | 63 | 11 |
| `ChangeProductPriceHandler` | Catalog | 1 of 14 | 37 | 60 | 8 |
| `RegisterCustomerHandler` | Customers | 1 of 14 | 33 | 61 | 10 |

## Assemblies

| Project | MI (0-100) | Cyclomatic Complexity | Class Coupling | Depth of Inheritance | Source Lines | Executable Lines |
|---|---:|---:|---:|---:|---:|---:|
| Shop.Web | 86 | 224 | 89 | 2 | 774 | 307 |

The overall Maintainability Index in the summary is the average of the assemblies' MI.

## Modules

| Module | Types | Methods | MI | CC | Max Method CC | Coupling | Ca | Ce | Instability | Crossings Out | Cycle |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Catalog | 14 | 19 | 83 | 42 | 10 | 38 | 0 | 4 | 1.00 | 0 | No |
| Ordering | 20 | 33 | 86 | 64 | 9 | 52 | 0 | 4 | 1.00 | 0 | No |
| Customers | 9 | 13 | 84 | 26 | 9 | 32 | 0 | 4 | 1.00 | 0 | No |
| Shared *(shared)* | 15 | 47 | 92 | 92 | 10 | 37 | 15 | 0 | 0.00 | 0 | No |

## Lowest Maintainability Index (Methods)

| Method | Module | MI | CC | Coupling | Exec Lines | Location |
|---|---|---:|---:|---:|---:|---|
| `Program.<Main>$` | Shared | 47 (Green) | 1 | 19 | 35 | src/Shop.Web/Program.cs:1 |
| `PlaceOrderHandler.Handle` | Ordering | 48 (Green) | 9 | 24 | 19 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:35 |
| `ChangeProductPriceHandler.Handle` | Catalog | 53 (Green) | 7 | 20 | 15 | src/Shop.Web/Features/Catalog/ChangeProductPrice.cs:28 |
| `RegisterCustomerHandler.Handle` | Customers | 55 (Green) | 9 | 18 | 12 | src/Shop.Web/Features/Customers/RegisterCustomer.cs:30 |
| `CreateProductHandler.Handle` | Catalog | 56 (Green) | 10 | 17 | 10 | src/Shop.Web/Features/Catalog/CreateProduct.cs:28 |
| `ChangeCustomerAddressHandler.Handle` | Customers | 59 (Green) | 5 | 18 | 9 | src/Shop.Web/Features/Customers/ChangeCustomerAddress.cs:29 |
| `ShipOrderHandler.Handle` | Ordering | 59 (Green) | 5 | 13 | 9 | src/Shop.Web/Features/Ordering/ShipOrder.cs:30 |
| `DiscontinueProductHandler.Handle` | Catalog | 61 (Green) | 5 | 14 | 9 | src/Shop.Web/Features/Catalog/DiscontinueProduct.cs:24 |
| `PlaceOrderHandler.Confirmation` | Ordering | 62 (Green) | 3 | 8 | 8 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:88 |
| `PlaceOrderHandler.Discount` | Ordering | 64 (Green) | 4 | 14 | 7 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:75 |
| `AbandonedOrdersJob.ExecuteAsync` | Ordering | 65 (Green) | 5 | 16 | 6 | src/Shop.Web/Features/Ordering/AbandonedOrdersJob.cs:22 |
| `CancelOrderHandler.Cancel` | Ordering | 65 (Green) | 2 | 14 | 6 | src/Shop.Web/Features/Ordering/CancelOrder.cs:42 |
| `CancelOrderHandler.Handle` | Ordering | 68 (Green) | 4 | 7 | 5 | src/Shop.Web/Features/Ordering/CancelOrder.cs:32 |
| `ListProductsHandler.Handle` | Catalog | 68 (Green) | 3 | 14 | 5 | src/Shop.Web/Features/Catalog/ListProducts.cs:23 |
| `ListCustomerOrdersHandler.Handle` | Ordering | 68 (Green) | 2 | 16 | 5 | src/Shop.Web/Features/Ordering/ListCustomerOrders.cs:22 |
| `CustomerDetails.For` | Customers | 68 (Green) | 1 | 13 | 5 | src/Shop.Web/Features/Customers/CustomerDetails.cs:9 |
| `Stock.Move` | Ordering | 71 (Green) | 3 | 6 | 4 | src/Shop.Web/Features/Ordering/Stock.cs:23 |
| `GetOrderHandler.Handle` | Ordering | 71 (Green) | 2 | 17 | 3 | src/Shop.Web/Features/Ordering/GetOrder.cs:24 |
| `CancelOrderHandler.CancelOrderHandler` | Ordering | 72 (Green) | 1 | 5 | 5 | src/Shop.Web/Features/Ordering/CancelOrder.cs:23 |
| `PlaceOrderHandler.PlaceOrderHandler` | Ordering | 72 (Green) | 1 | 5 | 5 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:26 |

## Highest Cyclomatic Complexity (Methods)

| Method | Module | CC | MI | Coupling | Exec Lines | Location |
|---|---|---:|---:|---:|---:|---|
| `CreateProductHandler.Handle` | Catalog | 10 | 56 | 17 | 10 | src/Shop.Web/Features/Catalog/CreateProduct.cs:28 |
| `PlaceOrderHandler.Handle` | Ordering | 9 | 48 | 24 | 19 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:35 |
| `RegisterCustomerHandler.Handle` | Customers | 9 | 55 | 18 | 12 | src/Shop.Web/Features/Customers/RegisterCustomer.cs:30 |
| `ChangeProductPriceHandler.Handle` | Catalog | 7 | 53 | 20 | 15 | src/Shop.Web/Features/Catalog/ChangeProductPrice.cs:28 |
| `ChangeCustomerAddressHandler.Handle` | Customers | 5 | 59 | 18 | 9 | src/Shop.Web/Features/Customers/ChangeCustomerAddress.cs:29 |
| `ShipOrderHandler.Handle` | Ordering | 5 | 59 | 13 | 9 | src/Shop.Web/Features/Ordering/ShipOrder.cs:30 |
| `DiscontinueProductHandler.Handle` | Catalog | 5 | 61 | 14 | 9 | src/Shop.Web/Features/Catalog/DiscontinueProduct.cs:24 |
| `AbandonedOrdersJob.ExecuteAsync` | Ordering | 5 | 65 | 16 | 6 | src/Shop.Web/Features/Ordering/AbandonedOrdersJob.cs:22 |
| `PlaceOrderHandler.Discount` | Ordering | 4 | 64 | 14 | 7 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:75 |
| `CancelOrderHandler.Handle` | Ordering | 4 | 68 | 7 | 5 | src/Shop.Web/Features/Ordering/CancelOrder.cs:32 |
| `PlaceOrderHandler.Confirmation` | Ordering | 3 | 62 | 8 | 8 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:88 |
| `ListProductsHandler.Handle` | Catalog | 3 | 68 | 14 | 5 | src/Shop.Web/Features/Catalog/ListProducts.cs:23 |
| `Stock.Move` | Ordering | 3 | 71 | 6 | 4 | src/Shop.Web/Features/Ordering/Stock.cs:23 |
| `PlaceOrderHandler.Shipping` | Ordering | 3 | 82 | 2 | 2 | src/Shop.Web/Features/Ordering/PlaceOrder.cs:85 |
| `CancelOrderHandler.Cancel` | Ordering | 2 | 65 | 14 | 6 | src/Shop.Web/Features/Ordering/CancelOrder.cs:42 |
| `ListCustomerOrdersHandler.Handle` | Ordering | 2 | 68 | 16 | 5 | src/Shop.Web/Features/Ordering/ListCustomerOrders.cs:22 |
| `GetOrderHandler.Handle` | Ordering | 2 | 71 | 17 | 3 | src/Shop.Web/Features/Ordering/GetOrder.cs:24 |
| `AuditLog.Record` | Shared | 2 | 73 | 3 | 3 | src/Shop.Web/Common/AuditLog.cs:15 |
| `ListProductsEndpoint.MapListProducts` | Catalog | 2 | 83 | 8 | 2 | src/Shop.Web/Features/Catalog/ListProducts.cs:7 |
| `GetProductHandler.Handle` | Catalog | 2 | 85 | 8 | 1 | src/Shop.Web/Features/Catalog/GetProduct.cs:22 |

## Highest Class Coupling (Classes)

| Class | Module | Coupling | MI | CC | DIT | Fan-Out | Fan-In | Exec Lines |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| `PlaceOrderHandler` | Ordering | 29 | 60 | 20 | 1 | 5 | 1 | 41 |
| `ChangeProductPriceHandler` | Catalog | 20 | 60 | 8 | 1 | 3 | 1 | 18 |
| `Program` | Shared | 19 | 38 | 2 | 1 | 0 | 0 | 70 |
| `RegisterCustomerHandler` | Customers | 18 | 61 | 10 | 1 | 4 | 1 | 16 |
| `ChangeCustomerAddressHandler` | Customers | 18 | 65 | 6 | 1 | 3 | 1 | 12 |
| `CancelOrderHandler` | Ordering | 17 | 67 | 7 | 1 | 5 | 2 | 16 |
| `AbandonedOrdersJob` | Ordering | 17 | 73 | 6 | 2 | 3 | 0 | 10 |
| `CreateProductHandler` | Catalog | 17 | 63 | 11 | 1 | 3 | 1 | 13 |
| `GetOrderHandler` | Ordering | 17 | 77 | 3 | 1 | 1 | 1 | 4 |
| `ListCustomerOrdersHandler` | Ordering | 16 | 75 | 3 | 1 | 1 | 1 | 6 |
| `DiscontinueProductHandler` | Catalog | 14 | 67 | 6 | 1 | 2 | 1 | 11 |
| `ListProductsHandler` | Catalog | 14 | 74 | 4 | 1 | 1 | 1 | 6 |
| `ShipOrderHandler` | Ordering | 13 | 64 | 6 | 1 | 4 | 1 | 13 |
| `CustomerDetails` | Customers | 13 | 90 | 2 | 1 | 0 | 0 | 5 |
| `PlaceOrderEndpoint` | Ordering | 8 | 84 | 1 | 1 | 1 | 0 | 2 |
| `ListProductsEndpoint` | Catalog | 8 | 83 | 2 | 1 | 1 | 0 | 2 |
| `ChangeCustomerAddressEndpoint` | Customers | 8 | 83 | 1 | 1 | 1 | 0 | 2 |
| `GetProductHandler` | Catalog | 8 | 86 | 3 | 1 | 1 | 1 | 2 |
| `ShipOrderEndpoint` | Ordering | 8 | 83 | 1 | 1 | 1 | 0 | 2 |
| `RegisterCustomerEndpoint` | Customers | 8 | 84 | 1 | 1 | 1 | 0 | 2 |

## Dependency Cycles

None.

## Module Dependency Matrix

Rows depend on columns; each cell counts class-to-class dependencies. Columns marked *(shared)* do not count as module crossings.

| | Catalog | Ordering | Customers | Shared *(shared)* |
|---|---|---|---|---|
| **Catalog** | (5) |  |  | 10 |
| **Ordering** |  | (8) |  | 18 |
| **Customers** |  |  | (3) | 8 |
| **Shared** |  |  |  | (1) |

## Entry Points (complexity)

| Entry point | Kind | Module | Depth | Methods | Classes | Modules | Total CC | Lowest MI | Exec Lines |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|
| `PlaceOrderEndpoint` | endpoint | Ordering | 5 | 11 | 7 | 2 | 29 | 48 | 49 |
| `RegisterCustomerEndpoint` | endpoint | Customers | 4 | 8 | 8 | 2 | 17 | 55 | 26 |
| `CreateProductEndpoint` | endpoint | Catalog | 3 | 5 | 5 | 2 | 15 | 56 | 17 |
| `CancelOrderEndpoint` | endpoint | Ordering | 6 | 7 | 5 | 2 | 14 | 65 | 22 |
| `AbandonedOrdersJob` | job | Ordering | 5 | 6 | 5 | 2 | 14 | 65 | 21 |
| `ChangeCustomerAddressEndpoint` | endpoint | Customers | 4 | 7 | 7 | 2 | 12 | 59 | 22 |
| `ChangeProductPriceEndpoint` | endpoint | Catalog | 3 | 5 | 5 | 2 | 12 | 53 | 22 |
| `ShipOrderEndpoint` | endpoint | Ordering | 3 | 4 | 4 | 2 | 9 | 59 | 15 |
| `DiscontinueProductEndpoint` | endpoint | Catalog | 3 | 3 | 3 | 2 | 8 | 61 | 14 |
| `GetCustomerEndpoint` | endpoint | Customers | 4 | 4 | 4 | 2 | 5 | 68 | 9 |
| `ListProductsEndpoint` | endpoint | Catalog | 2 | 2 | 2 | 1 | 5 | 68 | 7 |
| `GetOrderEndpoint` | endpoint | Ordering | 3 | 3 | 3 | 2 | 4 | 71 | 6 |
| `GetProductEndpoint` | endpoint | Catalog | 2 | 2 | 2 | 1 | 3 | 84 | 3 |
| `ListCustomerOrdersEndpoint` | endpoint | Ordering | 2 | 2 | 2 | 1 | 3 | 68 | 7 |

