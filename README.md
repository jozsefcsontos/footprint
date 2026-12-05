# Footprint

How much code do you have to read to change one thing?

Footprint measures that for a C# codebase. For every entry point (a controller action, a Minimal API endpoint, a job, a hosted service, a message handler) it follows the calls and the injected dependencies and reports how much code sits behind it, in lines and in AI tokens. It also computes the standard Visual Studio code metrics, module dependencies and cycles, and git churn hotspots, and it compares snapshots before and after a refactoring.

Use it to take a baseline before a refactoring (to a modular monolith, vertical slices, ...) and to track the snapshots after it. It also answers a newer question: how much context an AI coding agent, or a new team member, has to load before they can safely touch a feature.

- **Semantic analysis.** Loads your projects through Roslyn (`MSBuildWorkspace`, `SemanticModel`), so `var`, overloads, generics, extension methods, lambdas and external base classes resolve exactly.
- **Visual Studio Code Metrics.** Maintainability Index (0–100), Cyclomatic Complexity, Class Coupling, Depth of Inheritance, Source and Executable Lines from Microsoft's `CodeAnalysisMetricData`, the engine behind Visual Studio's Code Metrics window.
- **Single-file C# script + thin PowerShell wrapper.** The analyzer is [src/Footprint.cs](src/Footprint.cs) (a `.NET 10+` file-based app); [footprint.ps1](footprint.ps1) wraps it to write reports, git stats and comparisons.
- **Offline.** Writes a static HTML viewer (`index.html`), `report.md` and `graph.json`; nothing leaves your machine. See [Offline use](#offline-use) for the two places where NuGet is involved.

## What it measures

### How much code do you have to read to change one thing?

For every entry point (a feature's way in: controller action, endpoint, job, handler), Footprint follows the calls exactly and counts three things, in lines of code (and tokens):

| Measure | What it counts | Why it matters |
|---|---|---|
| **Code it runs** | The methods the feature executes, following calls through interfaces to the real implementation, plus the data types (DTOs, entities, enums) they use | The least you must understand. Mostly the size of the feature itself. |
| **Code you read** | The whole files those methods and types live in | You can't read one method of a 900-line service in isolation. This is what you actually read. |
| **Code it depends on** | The whole files of everything the feature is wired to through dependency injection, directly or indirectly, called or not | What a change elsewhere can break, and what a test has to set up. |

A small example:

```
OrdersController.Post
  file                 lines   what Post runs in it
  OrdersController.cs     60   Post()                 4 lines
  OrderService.cs        150   Place()               20 lines
  OrderRepository.cs      80   Save()                 6 lines
  Order.cs                30   the Order entity      30 lines
  -> Code you read: 320 lines        Code it runs: 60 lines
  OrderService also gets EmailSender, PricingService and AuditLog injected; Post never calls them,
  but it is wired to them -> Code it depends on: 690 lines
```

**Smaller is better for all three.** A large gap between *code you read* and *code it runs* means classes mix unrelated features. A large *code it depends on* means changes ripple far. The viewer's **Guide** tab explains every number with examples. It also reports the call depth, the modules on the path, and which classes are reached by the most entry points.

In `graph.json` the three are stored under the keys `needed`, `opened` and `reachable`.

Tokens are estimated offline from characters: about 3.1 characters per token for current Claude models, 4 for earlier Claude, OpenAI and Gemini models. Set `"model"` in the config or pass `-Model` (see `-ListModels`), or set `"charsPerToken"` yourself. With no model, 4 is used.

### Code Metrics (Visual Studio formulas)

| Metric | Level | Thresholds (Green / Yellow / Red) |
|---|---|---|
| **Maintainability Index (MI)** | Assembly, Module, Class, Method | `20–100` / `10–19` / `0–9` |
| **Cyclomatic Complexity (CC)** | Assembly, Module, Class, Method | Method: `1–10` / `11–20` / `21+` |
| **Class Coupling** | Assembly, Module, Class, Method | Class: `0–15` / `16–30` / `31+` |
| **Depth of Inheritance (DIT)** | Assembly, Module, Class | `0–3` / `4–5` / `6+` |
| **Source Lines / Executable Lines** | Assembly, Module, Class, Method | Exact Roslyn counts |

Class and method numbers are exactly what Visual Studio shows. Two roll-ups are Footprint's own: an assembly row marked **≈** belongs to a project whose files are only partly included by your `include`/`exclude` rules, so it is rolled up from the included types; and the codebase-wide MI is the average of the assemblies' MI.

### Architecture & Dependencies

- **Module Metrics (Robert C. Martin):** Afferent Coupling (`Ca`), Efferent Coupling (`Ce`), Instability (`I = Ce / (Ca + Ce)`), and cross-module crossings.
- **Circular Dependency Detection:** Finds exact module cycles and class cycles (flagged in red in the SVG graph, matrix, and report).
- **Entry Point Call Trees:** Traces controllers, Minimal API endpoints, jobs, hosted services, and message handlers with `Call Depth`, `Methods`, `Classes`, `Total CC`, `Lowest MI`, and `DbContexts`.

### Git History (optional)

- **Refactoring Hotspots:** Combines per-file commit frequency (churn) with Cyclomatic Complexity to rank files that are both complex and changed often.
- **Merged Changes Spread:** Median, p90, and max files and projects touched per merged PR.

## Example: layered vs. vertical slices

[`examples/`](examples/) holds the same small shop, with the same 13 endpoints and a nightly job, written in two styles. Both compile cleanly.
- [`layered`](examples/layered/): controllers call large `ProductManager`, `OrderManager` and `CustomerManager` classes, which call repositories and shared services.
- [`slices`](examples/slices/): vertical slices. Each feature is one file with its endpoint, request, response and handler, and the handler gets only what that feature uses.

**Which one is better? For this shop, vertical slices, clearly.** To change a typical feature you read 72% less code (138 instead of 501 lines), and each feature is wired to 77% less code. There are no dependencies between modules and no cycle, against a three-module cycle in the layered version. Complexity per feature halves.

Two numbers are slightly worse in the slices version, and both are small: the average Maintainability Index is 1 point lower, and average class coupling is higher (7.2 against 6.0), because each handler talks to the store and the domain types itself instead of going through a manager. Neither outweighs reading a quarter as much code per change. This is one small example, not proof for every codebase; that is what you run Footprint on your own code for.

| Metric | Layered | Vertical slices | Change |
|---|---:|---:|---:|
| **Code you read** per feature (median) | 501 lines, 5,438 tokens | 138 lines, 1,374 tokens | -72% / -75% |
| **Code it runs** per feature (median) | 103 lines | 55 lines | -47% |
| **Code it depends on** per feature (median) | 483 lines | 109 lines | -77% |
| Projects / Files | 3 / 44 | 1 / 26 | -41% files |
| Source / Executable lines | 951 / 358 | 774 / 307 | -19% / -14% |
| Maintainability Index (0–100) | 87 | 86 | -1% |
| Cyclomatic Complexity (total) | 299 | 224 | -25% |
| Max Class Coupling | 34 (1 Red) | 29 (0 Red) | -15% |
| Cross-module dependencies | 6 | 0 | -100% |
| Module dependency cycles | 1 (`Catalog ↔ Customers ↔ Ordering`) | 0 | -100% |
| Entry point total CC (median) | 23 | 12 | -48% |
| Entry point classes touched (median) | 10 | 5 | -50% |

See [`examples/layered/report/report.md`](examples/layered/report/report.md), [`examples/slices/report/report.md`](examples/slices/report/report.md), [`examples/compare/compare.md`](examples/compare/compare.md), or open `examples/compare/index.html`.

## Quick start

Run on any C# repository in one command:

```powershell
# Creates a starter config under out/my-app/my-app.json if none exists, runs analysis, and opens the viewer
pwsh ./footprint.ps1 -Repo C:/repos/my-app -Open
```

Or run on the built-in example:

```powershell
pwsh ./footprint.ps1 -Config examples/layered/layered.json -OutDir ./out/demo-layered -Open
```

Estimate tokens for another model, or list the built-in ones:

```powershell
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Model gpt-5
pwsh ./footprint.ps1 -ListModels
```

Or run the C# analyzer directly to get raw JSON:

```powershell
dotnet run src/Footprint.cs -- examples/layered/layered.json ./out/graph.json --chars-per-token 3.1
```

Split init and run if you want to edit module rules first:

```powershell
pwsh ./footprint.ps1 -Init C:/repos/my-app -Config ./out/my-app/my-app.json
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Open
```

Each run writes a snapshot folder `<date>-<commit>/` next to the config file containing `index.html`, `report.md`, `graph.json`, and `config.json`.

## Comparing snapshots

```powershell
# Terminal diff
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report

# Markdown diff + interactive comparison HTML viewer
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report -OutDir ./out/diff -Open
```

You can also click **Compare snapshot…** in the top bar of any `index.html` and select another snapshot's `graph.json`.

## The viewer

`index.html` opens on **Summary** and includes up to seven tabs:

- **Comparison** *(when comparing snapshots)*: Side-by-side paired bars, metric deltas, and class-level MI/CC/Coupling changes.
- **Summary:** One plain sentence on how much code a typical change means (code you read / code it runs / code it depends on), 5 KPI health cards (Green / Yellow / Red), a warning when the code did not compile, Visual Studio Assemblies table, Top 10 lowest MI methods, highest CC methods, highest coupling classes, dependency cycles, and git refactoring hotspots.
- **Code Metrics:** Expandable `Module → Class → Method` tree (plus flat `Classes` and `Methods` views), search (`/`), and health filter (`Red`, `Yellow`, `Green`).
- **Dependencies:** Layered module graph (read top to bottom; dependencies that point up close a cycle; click a module to focus on its arrows), Robert C. Martin module table (`Ca`, `Ce`, `Instability`), clickable module matrix, and class dependency inspector.
- **Entry Points:** Sortable list with code it runs / code you read / code it depends on (lines and tokens), and per entry point a bar of the code you read with the part that runs filled in, the share of the model's context window, the data types and files it needs, and the semantic call tree with per-method `CC` and `MI`.
- **Git History:** Refactoring hotspots (Churn × Complexity) and merged PR spread.
- **Guide:** What every number means, with worked examples and what good and bad look like. "What is this?" links throughout the viewer open the right section.

## Configuration

Config files are JSON (comments and trailing commas allowed). Relative paths resolve from the config folder. All patterns are .NET regular expressions. See [`examples/shop.json`](examples/shop.json) for a full example.

Key fields:
- `name`, `root`, optional `solution` (path to `.sln` / `.slnx` if you want to open a specific solution)
- `model` (a built-in model id, see `-ListModels`) or `charsPerToken`, for the token estimates
- `include` / `exclude`: regex patterns matched against relative `.cs` paths
- `modules` (`id`, `name`, optional `"shared": true`) and `moduleRules` (`project`, `path`, `name`, `namespace`; first match wins)
- `entryPoints` (`kind`, `name`, `project`, `baseList`, `contains`, `methods`, `nonPublic`, `granularity`)
- `dispatchMethods` and `handlerMethods`: message bus support (SlimMessageBus, MediatR, Wolverine and the like). A call like `bus.Send(new CreateOrderCommand(...))` whose method name matches `dispatchMethods` (default `^(Send|SendAsync|InvokeAsync|Request|RequestAsync)# Footprint

How much code do you have to read to change one thing?

Footprint measures that for a C# codebase. For every entry point (a controller action, a Minimal API endpoint, a job, a hosted service, a message handler) it follows the calls and the injected dependencies and reports how much code sits behind it, in lines and in AI tokens. It also computes the standard Visual Studio code metrics, module dependencies and cycles, and git churn hotspots, and it compares snapshots before and after a refactoring.

Use it to take a baseline before a refactoring (to a modular monolith, vertical slices, ...) and to track the snapshots after it. It also answers a newer question: how much context an AI coding agent, or a new team member, has to load before they can safely touch a feature.

- **Semantic analysis.** Loads your projects through Roslyn (`MSBuildWorkspace`, `SemanticModel`), so `var`, overloads, generics, extension methods, lambdas and external base classes resolve exactly.
- **Visual Studio Code Metrics.** Maintainability Index (0–100), Cyclomatic Complexity, Class Coupling, Depth of Inheritance, Source and Executable Lines from Microsoft's `CodeAnalysisMetricData`, the engine behind Visual Studio's Code Metrics window.
- **Single-file C# script + thin PowerShell wrapper.** The analyzer is [src/Footprint.cs](src/Footprint.cs) (a `.NET 10+` file-based app); [footprint.ps1](footprint.ps1) wraps it to write reports, git stats and comparisons.
- **Offline.** Writes a static HTML viewer (`index.html`), `report.md` and `graph.json`; nothing leaves your machine. See [Offline use](#offline-use) for the two places where NuGet is involved.

## What it measures

### How much code do you have to read to change one thing?

For every entry point (a feature's way in: controller action, endpoint, job, handler), Footprint follows the calls exactly and counts three things, in lines of code (and tokens):

| Measure | What it counts | Why it matters |
|---|---|---|
| **Code it runs** | The methods the feature executes, following calls through interfaces to the real implementation, plus the data types (DTOs, entities, enums) they use | The least you must understand. Mostly the size of the feature itself. |
| **Code you read** | The whole files those methods and types live in | You can't read one method of a 900-line service in isolation. This is what you actually read. |
| **Code it depends on** | The whole files of everything the feature is wired to through dependency injection, directly or indirectly, called or not | What a change elsewhere can break, and what a test has to set up. |

A small example:

```
OrdersController.Post
  file                 lines   what Post runs in it
  OrdersController.cs     60   Post()                 4 lines
  OrderService.cs        150   Place()               20 lines
  OrderRepository.cs      80   Save()                 6 lines
  Order.cs                30   the Order entity      30 lines
  -> Code you read: 320 lines        Code it runs: 60 lines
  OrderService also gets EmailSender, PricingService and AuditLog injected; Post never calls them,
  but it is wired to them -> Code it depends on: 690 lines
```

**Smaller is better for all three.** A large gap between *code you read* and *code it runs* means classes mix unrelated features. A large *code it depends on* means changes ripple far. The viewer's **Guide** tab explains every number with examples. It also reports the call depth, the modules on the path, and which classes are reached by the most entry points.

In `graph.json` the three are stored under the keys `needed`, `opened` and `reachable`.

Tokens are estimated offline from characters: about 3.1 characters per token for current Claude models, 4 for earlier Claude, OpenAI and Gemini models. Set `"model"` in the config or pass `-Model` (see `-ListModels`), or set `"charsPerToken"` yourself. With no model, 4 is used.

### Code Metrics (Visual Studio formulas)

| Metric | Level | Thresholds (Green / Yellow / Red) |
|---|---|---|
| **Maintainability Index (MI)** | Assembly, Module, Class, Method | `20–100` / `10–19` / `0–9` |
| **Cyclomatic Complexity (CC)** | Assembly, Module, Class, Method | Method: `1–10` / `11–20` / `21+` |
| **Class Coupling** | Assembly, Module, Class, Method | Class: `0–15` / `16–30` / `31+` |
| **Depth of Inheritance (DIT)** | Assembly, Module, Class | `0–3` / `4–5` / `6+` |
| **Source Lines / Executable Lines** | Assembly, Module, Class, Method | Exact Roslyn counts |

Class and method numbers are exactly what Visual Studio shows. Two roll-ups are Footprint's own: an assembly row marked **≈** belongs to a project whose files are only partly included by your `include`/`exclude` rules, so it is rolled up from the included types; and the codebase-wide MI is the average of the assemblies' MI.

### Architecture & Dependencies

- **Module Metrics (Robert C. Martin):** Afferent Coupling (`Ca`), Efferent Coupling (`Ce`), Instability (`I = Ce / (Ca + Ce)`), and cross-module crossings.
- **Circular Dependency Detection:** Finds exact module cycles and class cycles (flagged in red in the SVG graph, matrix, and report).
- **Entry Point Call Trees:** Traces controllers, Minimal API endpoints, jobs, hosted services, and message handlers with `Call Depth`, `Methods`, `Classes`, `Total CC`, `Lowest MI`, and `DbContexts`.

### Git History (optional)

- **Refactoring Hotspots:** Combines per-file commit frequency (churn) with Cyclomatic Complexity to rank files that are both complex and changed often.
- **Merged Changes Spread:** Median, p90, and max files and projects touched per merged PR.

## Example: layered vs. vertical slices

[`examples/`](examples/) holds the same small shop, with the same 13 endpoints and a nightly job, written in two styles. Both compile cleanly.
- [`layered`](examples/layered/): controllers call large `ProductManager`, `OrderManager` and `CustomerManager` classes, which call repositories and shared services.
- [`slices`](examples/slices/): vertical slices. Each feature is one file with its endpoint, request, response and handler, and the handler gets only what that feature uses.

**Which one is better? For this shop, vertical slices, clearly.** To change a typical feature you read 72% less code (138 instead of 501 lines), and each feature is wired to 77% less code. There are no dependencies between modules and no cycle, against a three-module cycle in the layered version. Complexity per feature halves.

Two numbers are slightly worse in the slices version, and both are small: the average Maintainability Index is 1 point lower, and average class coupling is higher (7.2 against 6.0), because each handler talks to the store and the domain types itself instead of going through a manager. Neither outweighs reading a quarter as much code per change. This is one small example, not proof for every codebase; that is what you run Footprint on your own code for.

| Metric | Layered | Vertical slices | Change |
|---|---:|---:|---:|
| **Code you read** per feature (median) | 501 lines, 5,438 tokens | 138 lines, 1,374 tokens | -72% / -75% |
| **Code it runs** per feature (median) | 103 lines | 55 lines | -47% |
| **Code it depends on** per feature (median) | 483 lines | 109 lines | -77% |
| Projects / Files | 3 / 44 | 1 / 26 | -41% files |
| Source / Executable lines | 951 / 358 | 774 / 307 | -19% / -14% |
| Maintainability Index (0–100) | 87 | 86 | -1% |
| Cyclomatic Complexity (total) | 299 | 224 | -25% |
| Max Class Coupling | 34 (1 Red) | 29 (0 Red) | -15% |
| Cross-module dependencies | 6 | 0 | -100% |
| Module dependency cycles | 1 (`Catalog ↔ Customers ↔ Ordering`) | 0 | -100% |
| Entry point total CC (median) | 23 | 12 | -48% |
| Entry point classes touched (median) | 10 | 5 | -50% |

See [`examples/layered/report/report.md`](examples/layered/report/report.md), [`examples/slices/report/report.md`](examples/slices/report/report.md), [`examples/compare/compare.md`](examples/compare/compare.md), or open `examples/compare/index.html`.

## Quick start

Run on any C# repository in one command:

```powershell
# Creates a starter config under out/my-app/my-app.json if none exists, runs analysis, and opens the viewer
pwsh ./footprint.ps1 -Repo C:/repos/my-app -Open
```

Or run on the built-in example:

```powershell
pwsh ./footprint.ps1 -Config examples/layered/layered.json -OutDir ./out/demo-layered -Open
```

Estimate tokens for another model, or list the built-in ones:

```powershell
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Model gpt-5
pwsh ./footprint.ps1 -ListModels
```

Or run the C# analyzer directly to get raw JSON:

```powershell
dotnet run src/Footprint.cs -- examples/layered/layered.json ./out/graph.json --chars-per-token 3.1
```

Split init and run if you want to edit module rules first:

```powershell
pwsh ./footprint.ps1 -Init C:/repos/my-app -Config ./out/my-app/my-app.json
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Open
```

Each run writes a snapshot folder `<date>-<commit>/` next to the config file containing `index.html`, `report.md`, `graph.json`, and `config.json`.

## Comparing snapshots

```powershell
# Terminal diff
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report

# Markdown diff + interactive comparison HTML viewer
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report -OutDir ./out/diff -Open
```

You can also click **Compare snapshot…** in the top bar of any `index.html` and select another snapshot's `graph.json`.

## The viewer

`index.html` opens on **Summary** and includes up to seven tabs:

- **Comparison** *(when comparing snapshots)*: Side-by-side paired bars, metric deltas, and class-level MI/CC/Coupling changes.
- **Summary:** One plain sentence on how much code a typical change means (code you read / code it runs / code it depends on), 5 KPI health cards (Green / Yellow / Red), a warning when the code did not compile, Visual Studio Assemblies table, Top 10 lowest MI methods, highest CC methods, highest coupling classes, dependency cycles, and git refactoring hotspots.
- **Code Metrics:** Expandable `Module → Class → Method` tree (plus flat `Classes` and `Methods` views), search (`/`), and health filter (`Red`, `Yellow`, `Green`).
- **Dependencies:** Layered module graph (read top to bottom; dependencies that point up close a cycle; click a module to focus on its arrows), Robert C. Martin module table (`Ca`, `Ce`, `Instability`), clickable module matrix, and class dependency inspector.
- **Entry Points:** Sortable list with code it runs / code you read / code it depends on (lines and tokens), and per entry point a bar of the code you read with the part that runs filled in, the share of the model's context window, the data types and files it needs, and the semantic call tree with per-method `CC` and `MI`.
- **Git History:** Refactoring hotspots (Churn × Complexity) and merged PR spread.
- **Guide:** What every number means, with worked examples and what good and bad look like. "What is this?" links throughout the viewer open the right section.

## Configuration

Config files are JSON (comments and trailing commas allowed). Relative paths resolve from the config folder. All patterns are .NET regular expressions. See [`examples/shop.json`](examples/shop.json) for a full example.

Key fields:
- `name`, `root`, optional `solution` (path to `.sln` / `.slnx` if you want to open a specific solution)
- `model` (a built-in model id, see `-ListModels`) or `charsPerToken`, for the token estimates
- `include` / `exclude`: regex patterns matched against relative `.cs` paths
- `modules` (`id`, `name`, optional `"shared": true`) and `moduleRules` (`project`, `path`, `name`, `namespace`; first match wins)
- `entryPoints` (`kind`, `name`, `project`, `baseList`, `contains`, `methods`, `nonPublic`, `granularity`)
) and resolves to no method in the codebase is followed to the handlers of the message type: methods matching `handlerMethods` (default `^(Handle|HandleAsync|OnHandle|Consume|ConsumeAsync)# Footprint

How much code do you have to read to change one thing?

Footprint measures that for a C# codebase. For every entry point (a controller action, a Minimal API endpoint, a job, a hosted service, a message handler) it follows the calls and the injected dependencies and reports how much code sits behind it, in lines and in AI tokens. It also computes the standard Visual Studio code metrics, module dependencies and cycles, and git churn hotspots, and it compares snapshots before and after a refactoring.

Use it to take a baseline before a refactoring (to a modular monolith, vertical slices, ...) and to track the snapshots after it. It also answers a newer question: how much context an AI coding agent, or a new team member, has to load before they can safely touch a feature.

- **Semantic analysis.** Loads your projects through Roslyn (`MSBuildWorkspace`, `SemanticModel`), so `var`, overloads, generics, extension methods, lambdas and external base classes resolve exactly.
- **Visual Studio Code Metrics.** Maintainability Index (0–100), Cyclomatic Complexity, Class Coupling, Depth of Inheritance, Source and Executable Lines from Microsoft's `CodeAnalysisMetricData`, the engine behind Visual Studio's Code Metrics window.
- **Single-file C# script + thin PowerShell wrapper.** The analyzer is [src/Footprint.cs](src/Footprint.cs) (a `.NET 10+` file-based app); [footprint.ps1](footprint.ps1) wraps it to write reports, git stats and comparisons.
- **Offline.** Writes a static HTML viewer (`index.html`), `report.md` and `graph.json`; nothing leaves your machine. See [Offline use](#offline-use) for the two places where NuGet is involved.

## What it measures

### How much code do you have to read to change one thing?

For every entry point (a feature's way in: controller action, endpoint, job, handler), Footprint follows the calls exactly and counts three things, in lines of code (and tokens):

| Measure | What it counts | Why it matters |
|---|---|---|
| **Code it runs** | The methods the feature executes, following calls through interfaces to the real implementation, plus the data types (DTOs, entities, enums) they use | The least you must understand. Mostly the size of the feature itself. |
| **Code you read** | The whole files those methods and types live in | You can't read one method of a 900-line service in isolation. This is what you actually read. |
| **Code it depends on** | The whole files of everything the feature is wired to through dependency injection, directly or indirectly, called or not | What a change elsewhere can break, and what a test has to set up. |

A small example:

```
OrdersController.Post
  file                 lines   what Post runs in it
  OrdersController.cs     60   Post()                 4 lines
  OrderService.cs        150   Place()               20 lines
  OrderRepository.cs      80   Save()                 6 lines
  Order.cs                30   the Order entity      30 lines
  -> Code you read: 320 lines        Code it runs: 60 lines
  OrderService also gets EmailSender, PricingService and AuditLog injected; Post never calls them,
  but it is wired to them -> Code it depends on: 690 lines
```

**Smaller is better for all three.** A large gap between *code you read* and *code it runs* means classes mix unrelated features. A large *code it depends on* means changes ripple far. The viewer's **Guide** tab explains every number with examples. It also reports the call depth, the modules on the path, and which classes are reached by the most entry points.

In `graph.json` the three are stored under the keys `needed`, `opened` and `reachable`.

Tokens are estimated offline from characters: about 3.1 characters per token for current Claude models, 4 for earlier Claude, OpenAI and Gemini models. Set `"model"` in the config or pass `-Model` (see `-ListModels`), or set `"charsPerToken"` yourself. With no model, 4 is used.

### Code Metrics (Visual Studio formulas)

| Metric | Level | Thresholds (Green / Yellow / Red) |
|---|---|---|
| **Maintainability Index (MI)** | Assembly, Module, Class, Method | `20–100` / `10–19` / `0–9` |
| **Cyclomatic Complexity (CC)** | Assembly, Module, Class, Method | Method: `1–10` / `11–20` / `21+` |
| **Class Coupling** | Assembly, Module, Class, Method | Class: `0–15` / `16–30` / `31+` |
| **Depth of Inheritance (DIT)** | Assembly, Module, Class | `0–3` / `4–5` / `6+` |
| **Source Lines / Executable Lines** | Assembly, Module, Class, Method | Exact Roslyn counts |

Class and method numbers are exactly what Visual Studio shows. Two roll-ups are Footprint's own: an assembly row marked **≈** belongs to a project whose files are only partly included by your `include`/`exclude` rules, so it is rolled up from the included types; and the codebase-wide MI is the average of the assemblies' MI.

### Architecture & Dependencies

- **Module Metrics (Robert C. Martin):** Afferent Coupling (`Ca`), Efferent Coupling (`Ce`), Instability (`I = Ce / (Ca + Ce)`), and cross-module crossings.
- **Circular Dependency Detection:** Finds exact module cycles and class cycles (flagged in red in the SVG graph, matrix, and report).
- **Entry Point Call Trees:** Traces controllers, Minimal API endpoints, jobs, hosted services, and message handlers with `Call Depth`, `Methods`, `Classes`, `Total CC`, `Lowest MI`, and `DbContexts`.

### Git History (optional)

- **Refactoring Hotspots:** Combines per-file commit frequency (churn) with Cyclomatic Complexity to rank files that are both complex and changed often.
- **Merged Changes Spread:** Median, p90, and max files and projects touched per merged PR.

## Example: layered vs. vertical slices

[`examples/`](examples/) holds the same small shop, with the same 13 endpoints and a nightly job, written in two styles. Both compile cleanly.
- [`layered`](examples/layered/): controllers call large `ProductManager`, `OrderManager` and `CustomerManager` classes, which call repositories and shared services.
- [`slices`](examples/slices/): vertical slices. Each feature is one file with its endpoint, request, response and handler, and the handler gets only what that feature uses.

**Which one is better? For this shop, vertical slices, clearly.** To change a typical feature you read 72% less code (138 instead of 501 lines), and each feature is wired to 77% less code. There are no dependencies between modules and no cycle, against a three-module cycle in the layered version. Complexity per feature halves.

Two numbers are slightly worse in the slices version, and both are small: the average Maintainability Index is 1 point lower, and average class coupling is higher (7.2 against 6.0), because each handler talks to the store and the domain types itself instead of going through a manager. Neither outweighs reading a quarter as much code per change. This is one small example, not proof for every codebase; that is what you run Footprint on your own code for.

| Metric | Layered | Vertical slices | Change |
|---|---:|---:|---:|
| **Code you read** per feature (median) | 501 lines, 5,438 tokens | 138 lines, 1,374 tokens | -72% / -75% |
| **Code it runs** per feature (median) | 103 lines | 55 lines | -47% |
| **Code it depends on** per feature (median) | 483 lines | 109 lines | -77% |
| Projects / Files | 3 / 44 | 1 / 26 | -41% files |
| Source / Executable lines | 951 / 358 | 774 / 307 | -19% / -14% |
| Maintainability Index (0–100) | 87 | 86 | -1% |
| Cyclomatic Complexity (total) | 299 | 224 | -25% |
| Max Class Coupling | 34 (1 Red) | 29 (0 Red) | -15% |
| Cross-module dependencies | 6 | 0 | -100% |
| Module dependency cycles | 1 (`Catalog ↔ Customers ↔ Ordering`) | 0 | -100% |
| Entry point total CC (median) | 23 | 12 | -48% |
| Entry point classes touched (median) | 10 | 5 | -50% |

See [`examples/layered/report/report.md`](examples/layered/report/report.md), [`examples/slices/report/report.md`](examples/slices/report/report.md), [`examples/compare/compare.md`](examples/compare/compare.md), or open `examples/compare/index.html`.

## Quick start

Run on any C# repository in one command:

```powershell
# Creates a starter config under out/my-app/my-app.json if none exists, runs analysis, and opens the viewer
pwsh ./footprint.ps1 -Repo C:/repos/my-app -Open
```

Or run on the built-in example:

```powershell
pwsh ./footprint.ps1 -Config examples/layered/layered.json -OutDir ./out/demo-layered -Open
```

Estimate tokens for another model, or list the built-in ones:

```powershell
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Model gpt-5
pwsh ./footprint.ps1 -ListModels
```

Or run the C# analyzer directly to get raw JSON:

```powershell
dotnet run src/Footprint.cs -- examples/layered/layered.json ./out/graph.json --chars-per-token 3.1
```

Split init and run if you want to edit module rules first:

```powershell
pwsh ./footprint.ps1 -Init C:/repos/my-app -Config ./out/my-app/my-app.json
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Open
```

Each run writes a snapshot folder `<date>-<commit>/` next to the config file containing `index.html`, `report.md`, `graph.json`, and `config.json`.

## Comparing snapshots

```powershell
# Terminal diff
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report

# Markdown diff + interactive comparison HTML viewer
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report -OutDir ./out/diff -Open
```

You can also click **Compare snapshot…** in the top bar of any `index.html` and select another snapshot's `graph.json`.

## The viewer

`index.html` opens on **Summary** and includes up to seven tabs:

- **Comparison** *(when comparing snapshots)*: Side-by-side paired bars, metric deltas, and class-level MI/CC/Coupling changes.
- **Summary:** One plain sentence on how much code a typical change means (code you read / code it runs / code it depends on), 5 KPI health cards (Green / Yellow / Red), a warning when the code did not compile, Visual Studio Assemblies table, Top 10 lowest MI methods, highest CC methods, highest coupling classes, dependency cycles, and git refactoring hotspots.
- **Code Metrics:** Expandable `Module → Class → Method` tree (plus flat `Classes` and `Methods` views), search (`/`), and health filter (`Red`, `Yellow`, `Green`).
- **Dependencies:** Layered module graph (read top to bottom; dependencies that point up close a cycle; click a module to focus on its arrows), Robert C. Martin module table (`Ca`, `Ce`, `Instability`), clickable module matrix, and class dependency inspector.
- **Entry Points:** Sortable list with code it runs / code you read / code it depends on (lines and tokens), and per entry point a bar of the code you read with the part that runs filled in, the share of the model's context window, the data types and files it needs, and the semantic call tree with per-method `CC` and `MI`.
- **Git History:** Refactoring hotspots (Churn × Complexity) and merged PR spread.
- **Guide:** What every number means, with worked examples and what good and bad look like. "What is this?" links throughout the viewer open the right section.

## Configuration

Config files are JSON (comments and trailing commas allowed). Relative paths resolve from the config folder. All patterns are .NET regular expressions. See [`examples/shop.json`](examples/shop.json) for a full example.

Key fields:
- `name`, `root`, optional `solution` (path to `.sln` / `.slnx` if you want to open a specific solution)
- `model` (a built-in model id, see `-ListModels`) or `charsPerToken`, for the token estimates
- `include` / `exclude`: regex patterns matched against relative `.cs` paths
- `modules` (`id`, `name`, optional `"shared": true`) and `moduleRules` (`project`, `path`, `name`, `namespace`; first match wins)
- `entryPoints` (`kind`, `name`, `project`, `baseList`, `contains`, `methods`, `nonPublic`, `granularity`)
) whose first parameter is that type. The handler joins the entry point's call tree and what the handler is wired to joins *code it depends on*; the module dependency graph is unchanged. `Publish` is left out by default: an event's consumers are not something the sender depends on. Set `"dispatchMethods": ""` to turn it off.
- `unwrapGenerics`, `lambdaDepsInvocation`, `counters`, and `git` (`since`, `messagePattern`, `testPathPattern`, `productionPathPattern`)

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later (for `dotnet run src/Footprint.cs` and `MSBuildWorkspace`).
- [PowerShell 7.4](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) or later (for the `footprint.ps1` wrapper).
- `git` on `PATH` (optional, for commit stamp, PR spread, and churn hotspots).

## Offline use

Footprint never sends your code anywhere. NuGet is involved in two places:

- **The analyzer's own packages.** The first `dotnet run src/Footprint.cs` downloads Roslyn and the MSBuild locator from NuGet once, like any .NET tool install. Later runs use the local cache.
- **Restoring your projects.** Footprint needs each project's `obj/project.assets.json` to compile it. A project that already has one (you built it before) is used as is. A project that has none is restored **from the local NuGet cache only** (`dotnet restore --source <global packages folder>`), so nothing goes over the network. If a package is not in the cache, the restore fails with a warning; then restore it yourself, or pass `-Restore` to let Footprint run `dotnet restore` against your configured package sources.

Code that does not compile is still analysed, but anything that did not resolve drops out of the call trees, dependencies and metrics. Footprint counts the compile errors and shows a warning in the console, `report.md` and the viewer, so you know the numbers are too low.

## Tests

```powershell
pwsh ./tests/run.ps1
```

Runs Footprint on [`tests/shop`](tests/shop) (with a generated git history) and both `examples/`, checking the context cost per entry point (exact files, lines and tokens), Visual Studio Code Metrics, dependencies, cycles, call trees, compile-error reporting, git churn, token models, `-Repo`, and `-Compare`. The fixture uses the real `Microsoft.EntityFrameworkCore` 9.0.20 package and is restored offline from your NuGet cache; on a machine that does not have it cached yet, run `pwsh ./tests/run.ps1 -Restore` once.

## License

[MIT](LICENSE)
