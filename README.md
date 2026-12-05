# Footprint

Standard C# code metrics and dependency analysis — **100% Visual Studio Enterprise Code Metrics** from a single C# script, with no Visual Studio license required.

Footprint loads your C# projects through Roslyn (`MSBuildWorkspace` + `Microsoft.CodeAnalysis.AnalyzerUtilities`) and computes the exact same code metrics Visual Studio Enterprise shows, plus module dependencies, circular dependency detection, semantic call trees, git churn hotspots, and before/after snapshot comparisons.

- **100% Visual Studio Enterprise formulas.** Uses Microsoft's official `CodeAnalysisMetricData.ComputeAsync` engine for Maintainability Index (0–100), Cyclomatic Complexity, Class Coupling, Depth of Inheritance, Source Lines, and Executable Lines.
- **Exact semantic analysis.** Uses Roslyn `SemanticModel` and `IOperation` — resolves `var`, overloads, generics, extension methods, and external base classes accurately.
- **Single-file C# script + thin PowerShell wrapper.** Core analyzer is [src/Footprint.cs](src/Footprint.cs) (`.NET 10+` file-based app); [footprint.ps1](footprint.ps1) wraps it to generate reports, git stats, and comparisons.
- **Local only.** Writes a static HTML dashboard (`index.html`), `report.md`, and `graph.json`. Nothing leaves your machine.

## What it measures

### Code Metrics (Visual Studio Enterprise standard)

| Metric | Level | Thresholds (Green / Yellow / Red) |
|---|---|---|
| **Maintainability Index (MI)** | Assembly, Module, Class, Method | `20–100` / `10–19` / `0–9` |
| **Cyclomatic Complexity (CC)** | Assembly, Module, Class, Method | Method: `1–10` / `11–20` / `21+` |
| **Class Coupling** | Assembly, Module, Class, Method | Class: `0–15` / `16–30` / `31+` |
| **Depth of Inheritance (DIT)** | Assembly, Module, Class | `0–3` / `4–5` / `6+` |
| **Source Lines / Executable Lines** | Assembly, Module, Class, Method | Exact Roslyn counts |

### Architecture & Dependencies

- **Module Metrics (Robert C. Martin):** Afferent Coupling (`Ca`), Efferent Coupling (`Ce`), Instability (`I = Ce / (Ca + Ce)`), and cross-module crossings.
- **Circular Dependency Detection:** Finds exact module cycles and class cycles (flagged in red in the SVG graph, matrix, and report).
- **Entry Point Call Trees:** Traces controllers, Minimal API endpoints, jobs, hosted services, and message handlers with `Call Depth`, `Methods`, `Classes`, `Total CC`, `Lowest MI`, and `DbContexts`.

### Git History (optional)

- **Refactoring Hotspots:** Combines per-file commit frequency (churn) with Cyclomatic Complexity to rank files that are both complex and changed often.
- **Merged Changes Spread:** Median, p90, and max files and projects touched per merged PR.

## Example: layered vs. vertical slices

[`examples/`](examples/) holds the same small shop written in two styles: [`layered`](examples/layered/) and [`slices`](examples/slices/). Both compile cleanly.

| Metric | Layered | Vertical slices | Change |
|---|---:|---:|---:|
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

Or run the C# analyzer directly to get raw JSON:

```powershell
dotnet run src/Footprint.cs -- examples/layered/layered.json ./out/graph.json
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

`index.html` opens on **Summary** and includes up to six tabs:

- **Comparison** *(when comparing snapshots)*: Side-by-side paired bars, metric deltas, and class-level MI/CC/Coupling changes.
- **Summary:** 5 KPI health cards (Green / Yellow / Red), Visual Studio Assemblies table, Top 10 lowest MI methods, highest CC methods, highest coupling classes, dependency cycles, and git refactoring hotspots.
- **Code Metrics:** Expandable `Module → Class → Method` tree (plus flat `Classes` and `Methods` views), search (`/`), and health filter (`Red`, `Yellow`, `Green`).
- **Dependencies:** Interactive SVG module dependency graph (with red cycle arrows), Robert C. Martin module table (`Ca`, `Ce`, `Instability`), clickable module matrix, and class dependency inspector.
- **Entry Points:** Sortable list and exact semantic call tree with per-method `CC` and `MI`.
- **Git History:** Refactoring hotspots (Churn × Complexity) and merged PR spread.

## Configuration

Config files are JSON (comments and trailing commas allowed). Relative paths resolve from the config folder. All patterns are .NET regular expressions. See [`examples/shop.json`](examples/shop.json) for a full example.

Key fields:
- `name`, `root`, optional `solution` (path to `.sln` / `.slnx` if you want to open a specific solution)
- `include` / `exclude`: regex patterns matched against relative `.cs` paths
- `modules` (`id`, `name`, optional `"shared": true`) and `moduleRules` (`project`, `path`, `name`, `namespace`; first match wins)
- `entryPoints` (`kind`, `name`, `project`, `baseList`, `contains`, `methods`, `nonPublic`, `granularity`)
- `unwrapGenerics`, `lambdaDepsInvocation`, `counters`, and `git` (`since`, `messagePattern`, `testPathPattern`, `productionPathPattern`)

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download) or later (for `dotnet run src/Footprint.cs` and `MSBuildWorkspace`).
- [PowerShell 7.4](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) or later (for the `footprint.ps1` wrapper).
- `git` on `PATH` (optional, for commit stamp, PR spread, and churn hotspots).

## Tests

```powershell
pwsh ./tests/run.ps1
```

Runs Footprint on [`tests/shop`](tests/shop) (with a generated git history) and both `examples/`, checking exact Visual Studio Code Metrics, dependencies, cycles, entry points, git churn, `-Repo`, and `-Compare`.

## License

[MIT](LICENSE)
