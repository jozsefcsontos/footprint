# Footprint: Shop, vertical slices

Commit `0549c7c` (2026-12-04), generated 2026-12-04 12:02 by [Footprint 0.4.0](https://github.com/jozsefcsontos/footprint) from `slices.json`.
Syntax-only analysis of constructor dependencies and calls; tokens are estimated for Claude Opus 5.5 at 3.1 characters per token.

## Findings

### To change one entry point, a developer reads about 3× more code than it uses.

A typical entry point (an API action, a job, a message handler) runs about 40 lines of code. Following it means opening 5 files with about 122 lines. For the worst 10% of entry points it is 187 lines or more. Reachable counts injected service classes and their interfaces only, not data types or static helpers, so in small slices Opened can be slightly larger than Reachable.

*Why it matters:* Every change starts with reading, so this gap is paid on every change, by people and by AI coding assistants, which have to load the same code. It closes when large classes are split so that each entry point opens only what it uses.

| Per entry point | Typical | Worst 10% | Largest |
|---|---|---|---|
| Needed: the code the entry point runs | 40 lines | 77 lines | 122 lines |
| Opened: the files you read to follow it | 122 lines | 187 lines | 239 lines |
| Reachable: injected services and interfaces wired in | 109 lines | 185 lines | 198 lines |

### To change a typical entry point, an AI agent such as Claude Opus 5.5 loads about 1,279 tokens of code; 2 of 14 entry points load 1,912 or more.

That is what the files on its call path weigh; the code the entry point runs is only about 740 tokens of it. The largest, PlaceOrderEndpoint, takes less than 1% of the model's 1M-token context window. Tokens are estimated for Claude Opus 5.5 at 3.1 characters per token.

*Why it matters:* An agent pays for every token it loads, in time and money, and code the change does not need crowds out what it does: the more it has to hold, the easier it is to miss something. Splitting large classes cuts this as much as it cuts reading for people.

| Per entry point | Typical | Worst 10% | Largest |
|---|---|---|---|
| Needed: the code the entry point runs | 740 tokens | 1,294 tokens | 1,954 tokens |
| Opened: what an agent loads to follow it | 1,279 tokens | 1,912 tokens | 2,695 tokens |
| Reachable: everything an agent could follow | 1,018 tokens | 1,786 tokens | 2,242 tokens |

### The most expensive entry point to change, PlaceOrderEndpoint, means reading 239 lines in 8 files.

These entry points need the most reading. The table shows how many classes and modules each one passes through; open one to see its call tree.

*Why it matters:* These are where changes are slowest and riskiest, and the first candidates to split.

| Entry point | Opened | Classes | Modules |
|---|---|---|---|
| PlaceOrderEndpoint | 239 lines | 7 | 2 |
| AbandonedOrdersJob | 187 lines | 5 | 2 |
| RegisterCustomerEndpoint | 177 lines | 6 | 2 |
| ChangeCustomerAddressEndpoint | 174 lines | 5 | 2 |
| CancelOrderEndpoint | 153 lines | 5 | 2 |

### Order.cs is read for 8 of 14 entry points: making it smaller helps all of them.

These files are on the path of many entry points. Cutting them down, or splitting them so that each entry point opens only its own part, reduces reading for every one of those entry points at once.

*Why it matters:* This is where refactoring pays off most: one change to the code, many entry points easier to change.

| File | Read for | Size | Read in total |
|---|---|---|---|
| src/Shop.Web/Domain/Order.cs | 8 entry points | 30 lines | 240 lines |
| src/Shop.Web/Common/AuditLog.cs | 9 entry points | 23 lines | 207 lines |
| src/Shop.Web/Features/Ordering/CancelOrder.cs | 2 entry points | 54 lines | 108 lines |
| src/Shop.Web/Features/Ordering/Stock.cs | 3 entry points | 33 lines | 99 lines |
| src/Shop.Web/Common/EmailSender.cs | 7 entry points | 13 lines | 91 lines |

### 2 of 14 entry points are wired to 22% or more of the codebase.

Through the dependencies injected into their constructors, those entry points can reach 185 lines or more, out of 853 lines of C# in all. Most of it flows through a few shared classes.

*Why it matters:* Everything an entry point can reach is something a change might affect, and something a reader or an AI assistant may have to check. Shared classes that many entry points depend on, and that pull in a lot behind them, are the main knots to untie.

| Shared class | Reached from | Pulls in | Depends on |
|---|---|---|---|
| ShopStore | 14 entry points | 16 lines | 0 classes |
| SystemClock | 9 entry points | 12 lines | 0 classes |
| AuditLog | 9 entry points | 35 lines | 1 class |
| Stock | 3 entry points | 84 lines | 2 classes |
| CancelOrderHandler | 2 entry points | 151 lines | 5 classes |

### 0% of the dependencies between classes cross module boundaries.

No class depends on a class in another module, so each module can change, and be owned, on its own. Dependencies on Shared are not counted: every module may use it.

*Why it matters:* The module view is the basis for planning a modular monolith or team ownership: fewer crossings mean parts that can change independently.

### How far to trust these numbers

Read from the source without building it. Calls through events, reflection and chains like a.B.C() are not followed, so the numbers are a lower bound: compare snapshots over time. Tokens are estimated for Claude Opus 5.5 at 3.1 characters per token, without a tokenizer: close enough to compare, not an exact count.

## Totals

| Measure | Value |
|---|---|
| C# files / lines | 26 / 853 |
| Top-level types (public / not public) | 57 (57 / 0) |
| Classes in the dependency graph | 32 |
| Dependencies (constructor and endpoint) | 53 |
| ... crossing modules | 0 |
| Entry points | 14 |
| Names that resolved to more than one type | 0 |
| Interfaces | 2 |

## Context cost per entry point

*Needed* = the methods the entry point runs, plus the types they use. *Opened* = the whole files on its call path: what you read to follow it. *Reachable* = the whole files of injected services and interfaces reachable through constructor dependencies (not data types or static helpers).

| Measure (tokens) | Typical (median) | Worst 10% (p90) | Largest |
|---|---|---|---|
| Needed | 740 | 1294 | 1954 |
| Opened | 1279 | 1912 | 2695 |
| Reachable | 1018 | 1786 | 2242 |
| Call depth | 3 | 5 | 6 |
| Modules on the call path | 2 | 2 | 2 |

### Most expensive entry points (by Opened)

| Entry point | Module | Needed | Opened | Reachable | Depth | Classes | Modules on path |
|---|---|---|---|---|---|---|---|
| PlaceOrderEndpoint | Ordering | 1954 | 2695 | 2242 | 5 | 7 | 2 |
| RegisterCustomerEndpoint | Customers | 1294 | 1912 | 1109 | 3 | 6 | 2 |
| AbandonedOrdersJob | Ordering | 939 | 1901 | 1786 | 5 | 5 | 2 |
| ChangeCustomerAddressEndpoint | Customers | 1164 | 1839 | 1035 | 3 | 5 | 2 |
| CancelOrderEndpoint | Ordering | 995 | 1518 | 1403 | 6 | 5 | 2 |
| CreateProductEndpoint | Catalog | 765 | 1374 | 995 | 3 | 5 | 2 |
| ChangeProductPriceEndpoint | Catalog | 740 | 1279 | 1146 | 3 | 5 | 2 |
| ShipOrderEndpoint | Ordering | 533 | 1133 | 1018 | 3 | 4 | 2 |
| GetCustomerEndpoint | Customers | 582 | 998 | 350 | 3 | 3 | 1 |
| DiscontinueProductEndpoint | Catalog | 343 | 847 | 732 | 3 | 3 | 2 |
| GetOrderEndpoint | Ordering | 338 | 424 | 560 | 2 | 2 | 1 |
| ListProductsEndpoint | Catalog | 253 | 342 | 479 | 2 | 2 | 1 |
| ListCustomerOrdersEndpoint | Ordering | 236 | 330 | 467 | 2 | 2 | 1 |
| GetProductEndpoint | Catalog | 183 | 270 | 407 | 2 | 2 | 1 |

## Classes with the most dependencies

| Class | Module | Dependencies | Used by | Lines |
|---|---|---|---|---|
| PlaceOrderHandler | Ordering | 5 | 1 | 83 |
| CancelOrderHandler | Ordering | 5 | 2 | 39 |
| ShipOrderHandler | Ordering | 4 | 1 | 31 |
| RegisterCustomerHandler | Customers | 4 | 1 | 33 |
| ChangeProductPriceHandler | Catalog | 3 | 1 | 37 |
| ChangeCustomerAddressHandler | Customers | 3 | 1 | 29 |
| CreateProductHandler | Catalog | 3 | 1 | 37 |
| AbandonedOrdersJob | Ordering | 3 | 0 | 26 |
| Stock | Ordering | 2 | 2 | 25 |
| DiscontinueProductHandler | Catalog | 2 | 1 | 23 |
| AuditLog | Shared | 1 | 9 | 20 |
| ShipOrderEndpoint | Ordering | 1 | 0 | 5 |
| PlaceOrderEndpoint | Ordering | 1 | 0 | 5 |
| ListCustomerOrdersHandler | Ordering | 1 | 1 | 19 |
| ListCustomerOrdersEndpoint | Ordering | 1 | 0 | 5 |
| GetOrderHandler | Ordering | 1 | 1 | 17 |
| GetOrderEndpoint | Ordering | 1 | 0 | 5 |
| ChangeProductPriceEndpoint | Catalog | 1 | 0 | 6 |
| RegisterCustomerEndpoint | Customers | 1 | 0 | 5 |
| GetCustomerHandler | Customers | 1 | 1 | 14 |

## Module dependency matrix

Rows depend on columns; each cell counts class-to-class dependencies. Columns marked *(shared)* are shared modules and do not count as module crossings.

| | Catalog | Ordering | Customers | Shared *(shared)* |
|---|---|---|---|---|
| **Catalog** | (5) |  |  | 10 |
| **Ordering** |  | (8) |  | 18 |
| **Customers** |  |  | (3) | 8 |
| **Shared** |  |  |  | (1) |

## Module mapping (for review)

Classes in the dependency graph, by module. Types without dependencies (DTOs, entities, enums) are left out.

### Catalog (10)

- **Shop.Web:** ChangeProductPriceEndpoint, ChangeProductPriceHandler, CreateProductEndpoint, CreateProductHandler, DiscontinueProductEndpoint, DiscontinueProductHandler, GetProductEndpoint, GetProductHandler, ListProductsEndpoint, ListProductsHandler

### Ordering (12)

- **Shop.Web:** AbandonedOrdersJob, CancelOrderEndpoint, CancelOrderHandler, GetOrderEndpoint, GetOrderHandler, ListCustomerOrdersEndpoint, ListCustomerOrdersHandler, PlaceOrderEndpoint, PlaceOrderHandler, ShipOrderEndpoint, ShipOrderHandler, Stock

### Customers (6)

- **Shop.Web:** ChangeCustomerAddressEndpoint, ChangeCustomerAddressHandler, GetCustomerEndpoint, GetCustomerHandler, RegisterCustomerEndpoint, RegisterCustomerHandler

### Shared (4)

- **Shop.Web:** AuditLog, ConsoleEmailSender, ShopStore, SystemClock

