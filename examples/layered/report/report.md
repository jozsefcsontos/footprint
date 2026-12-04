# Footprint: Shop, layered

Commit `0549c7c` (2026-12-04), generated 2026-12-04 12:02 by [Footprint 0.4.0](https://github.com/jozsefcsontos/footprint) from `layered.json`.
Syntax-only analysis of constructor dependencies and calls; tokens are estimated for Claude Opus 5.5 at 3.1 characters per token.

## Findings

### To change one entry point, a developer reads about 4× more code than it uses.

A typical entry point (an API action, a job, a message handler) runs about 101 lines of code. Following it means opening 18 files with about 444 lines. For the worst 10% of entry points it is 595 lines or more.

*Why it matters:* Every change starts with reading, so this gap is paid on every change, by people and by AI coding assistants, which have to load the same code. It closes when large classes are split so that each entry point opens only what it uses.

| Per entry point | Typical | Worst 10% | Largest |
|---|---|---|---|
| Needed: the code the entry point runs | 101 lines | 138 lines | 182 lines |
| Opened: the files you read to follow it | 444 lines | 595 lines | 698 lines |
| Reachable: injected services and interfaces wired in | 483 lines | 628 lines | 628 lines |

### To change a typical entry point, an AI agent such as Claude Opus 5.5 loads about 5,023 tokens of code; 2 of 14 entry points load 6,577 or more.

That is what the files on its call path weigh; the code the entry point runs is only about 1,523 tokens of it. The largest, OrdersController.Place, takes less than 1% of the model's 1M-token context window. Tokens are estimated for Claude Opus 5.5 at 3.1 characters per token.

*Why it matters:* An agent pays for every token it loads, in time and money, and code the change does not need crowds out what it does: the more it has to hold, the easier it is to miss something. Splitting large classes cuts this as much as it cuts reading for people.

| Per entry point | Typical | Worst 10% | Largest |
|---|---|---|---|
| Needed: the code the entry point runs | 1,523 tokens | 2,241 tokens | 2,684 tokens |
| Opened: what an agent loads to follow it | 5,023 tokens | 6,577 tokens | 7,505 tokens |
| Reachable: everything an agent could follow | 4,996 tokens | 6,589 tokens | 6,589 tokens |

### The most expensive entry point to change, OrdersController.Place, means reading 698 lines in 30 files.

These entry points need the most reading. The table shows how many classes and modules each one passes through; open one to see its call tree.

*Why it matters:* These are where changes are slowest and riskiest, and the first candidates to split.

| Entry point | Opened | Classes | Modules |
|---|---|---|---|
| OrdersController.Place | 698 lines | 15 | 4 |
| OrdersController.Cancel | 595 lines | 11 | 4 |
| ProductsController.ChangePrice | 561 lines | 12 | 4 |
| AbandonedOrdersJob | 549 lines | 10 | 4 |
| OrdersController.Ship | 484 lines | 9 | 3 |

### OrderManager.cs is read for 6 of 14 entry points: making it smaller helps all of them.

These files are on the path of many entry points. Cutting them down, or splitting them so that each entry point opens only its own part, reduces reading for every one of those entry points at once.

*Why it matters:* This is where refactoring pays off most: one change to the code, many entry points easier to change.

| File | Read for | Size | Read in total |
|---|---|---|---|
| src/Shop.Business/Managers/OrderManager.cs | 6 entry points | 127 lines | 762 lines |
| src/Shop.Business/Managers/ProductManager.cs | 5 entry points | 93 lines | 465 lines |
| src/Shop.Data/Repositories/OrderRepository.cs | 10 entry points | 40 lines | 400 lines |
| src/Shop.Business/Services/NotificationService.cs | 7 entry points | 54 lines | 378 lines |
| src/Shop.Web/Controllers/ShopControllerBase.cs | 13 entry points | 27 lines | 351 lines |

### 5 of 14 entry points are wired to 58% or more of the codebase.

Through the dependencies injected into their constructors, those entry points can reach 628 lines or more, out of 1,079 lines of C# in all. Most of it flows through a few shared classes.

*Why it matters:* Everything an entry point can reach is something a change might affect, and something a reader or an AI assistant may have to check. Shared classes that many entry points depend on, and that pull in a lot behind them, are the main knots to untie.

| Shared class | Reached from | Pulls in | Depends on |
|---|---|---|---|
| NotificationService | 14 entry points | 87 lines | 2 classes |
| OrderManager | 6 entry points | 554 lines | 10 classes |
| InventoryService | 6 entry points | 152 lines | 2 classes |
| ProductManager | 5 entry points | 409 lines | 7 classes |
| CustomerManager | 3 entry points | 318 lines | 5 classes |

### 17% of the dependencies between classes cross module boundaries.

Each crossing is a dependency that needs a stable, public contract if the modules are to be separated or owned by different teams. The largest flows are below. Dependencies on Shared are not counted: every module may use it.

*Why it matters:* The module view is the basis for planning a modular monolith or team ownership: fewer crossings mean parts that can change independently.

| From | To | Dependencies |
|---|---|---|
| Ordering | Catalog | 2 |
| Ordering | Customers | 1 |
| Customers | Ordering | 1 |
| Catalog | Ordering | 1 |
| Catalog | Customers | 1 |

### How far to trust these numbers

Read from the source without building it. Calls through events, reflection and chains like a.B.C() are not followed, so the numbers are a lower bound: compare snapshots over time. Tokens are estimated for Claude Opus 5.5 at 3.1 characters per token, without a tokenizer: close enough to compare, not an exact count.

## Totals

| Measure | Value |
|---|---|
| C# files / lines | 44 / 1079 |
| Top-level types (public / not public) | 60 (60 / 0) |
| Classes in the dependency graph | 20 |
| Dependencies (constructor and endpoint) | 36 |
| ... crossing modules | 6 |
| Entry points | 14 |
| Names that resolved to more than one type | 0 |
| Interfaces | 15 |

## Context cost per entry point

*Needed* = the methods the entry point runs, plus the types they use. *Opened* = the whole files on its call path: what you read to follow it. *Reachable* = the whole files of injected services and interfaces reachable through constructor dependencies (not data types or static helpers).

| Measure (tokens) | Typical (median) | Worst 10% (p90) | Largest |
|---|---|---|---|
| Needed | 1523 | 2241 | 2684 |
| Opened | 5023 | 6577 | 7505 |
| Reachable | 4996 | 6589 | 6589 |
| Call depth | 4 | 6 | 6 |
| Modules on the call path | 3 | 4 | 4 |

### Most expensive entry points (by Opened)

| Entry point | Module | Needed | Opened | Reachable | Depth | Classes | Modules on path |
|---|---|---|---|---|---|---|---|
| OrdersController.Place | Ordering | 2684 | 7505 | 6589 | 5 | 15 | 4 |
| OrdersController.Cancel | Ordering | 1740 | 6577 | 6589 | 6 | 11 | 4 |
| ProductsController.ChangePrice | Catalog | 1702 | 6094 | 4996 | 4 | 12 | 4 |
| AbandonedOrdersJob | Ordering | 1575 | 5998 | 6275 | 6 | 10 | 4 |
| OrdersController.Ship | Ordering | 1322 | 5497 | 6589 | 4 | 9 | 3 |
| CustomersController.ChangeAddress | Customers | 2241 | 5440 | 3949 | 4 | 10 | 3 |
| CustomersController.Register | Customers | 2208 | 5023 | 3949 | 4 | 10 | 2 |
| OrdersController.Get | Ordering | 1436 | 4664 | 6589 | 4 | 6 | 2 |
| OrdersController.ForCustomer | Ordering | 887 | 4168 | 6589 | 3 | 6 | 3 |
| CustomersController.Get | Customers | 1523 | 4111 | 3949 | 4 | 7 | 3 |
| ProductsController.Create | Catalog | 1189 | 3834 | 4996 | 4 | 9 | 2 |
| ProductsController.Discontinue | Catalog | 1110 | 3728 | 4996 | 4 | 7 | 3 |
| ProductsController.Get | Catalog | 647 | 3214 | 4996 | 4 | 6 | 2 |
| ProductsController.List | Catalog | 660 | 2761 | 4996 | 3 | 4 | 2 |

## Classes with the most dependencies

| Class | Module | Dependencies | Used by | Lines |
|---|---|---|---|---|
| OrderManager | Ordering | 10 | 2 | 119 |
| ProductManager | Catalog | 7 | 1 | 85 |
| CustomerManager | Customers | 5 | 1 | 68 |
| DiscountService | Ordering | 2 | 1 | 21 |
| InventoryService | Ordering | 2 | 1 | 32 |
| NotificationService | Shared | 2 | 3 | 46 |
| ProductRepository | Catalog | 1 | 3 | 33 |
| ProductsController | Catalog | 1 | 0 | 27 |
| CustomerRepository | Customers | 1 | 3 | 26 |
| CustomersController | Customers | 1 | 0 | 20 |
| OrderRepository | Ordering | 1 | 4 | 35 |
| OrdersController | Ordering | 1 | 0 | 26 |
| AbandonedOrdersJob | Ordering | 1 | 0 | 20 |
| AuditLog | Shared | 1 | 4 | 20 |
| SystemClock | Shared | 0 | 5 | 4 |
| PricingService | Shared | 0 | 3 | 9 |
| ShippingCalculator | Ordering | 0 | 1 | 9 |
| ShopStore | Shared | 0 | 3 | 10 |
| ConsoleEmailSender | Shared | 0 | 1 | 5 |
| ShopControllerBase | Shared | 0 | 3 | 21 |

## Module dependency matrix

Rows depend on columns; each cell counts class-to-class dependencies. Columns marked *(shared)* are shared modules and do not count as module crossings.

| | Catalog | Ordering | Customers | Shared *(shared)* |
|---|---|---|---|---|
| **Catalog** | (2) | 1 | 1 | 5 |
| **Ordering** | 2 | (7) | 1 | 7 |
| **Customers** |  | 1 | (2) | 4 |
| **Shared** |  |  |  | (3) |

## Module mapping (for review)

Classes in the dependency graph, by module. Types without dependencies (DTOs, entities, enums) are left out.

### Catalog (3)

- **Shop.Business:** ProductManager
- **Shop.Data:** ProductRepository
- **Shop.Web:** ProductsController

### Ordering (7)

- **Shop.Business:** DiscountService, InventoryService, OrderManager, ShippingCalculator
- **Shop.Data:** OrderRepository
- **Shop.Web:** AbandonedOrdersJob, OrdersController

### Customers (3)

- **Shop.Business:** CustomerManager
- **Shop.Data:** CustomerRepository
- **Shop.Web:** CustomersController

### Shared (7)

- **Shop.Business:** AuditLog, ConsoleEmailSender, NotificationService, PricingService, SystemClock
- **Shop.Data:** ShopStore
- **Shop.Web:** ShopControllerBase

