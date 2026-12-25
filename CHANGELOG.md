# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [2.3.1] - 2026-12-25

### Fixed

- **Entry point ids are unique.** Two classes with the same name in different namespaces gave their entry points the same id (two `IndexModel.OnGet` in `Pages` and `Pages/Basket`), so tools reading `graph.json` mixed them up. Each of them now gets the nearest part of its namespace, or outer class, that tells them apart: `Basket.IndexModel.OnGet` and `Pages.IndexModel.OnGet`, or `Administration.ProcessInboxJob` and `Meetings.ProcessInboxJob` when the modules differ further up. If no single part does, it takes as many as needed. Ids that were unique do not change.
- `tests/relay`: two more Razor Pages with the name of the first, in other namespaces.

## [2.3.0] - 2026-12-22

### Fixed

- **Stack overflow** on a type that is a collection of itself (`JToken : IEnumerable<JToken>`, tree nodes): looking for the entities such a value stands for recursed without end and stopped the whole run. Footprint now stops at the type itself and after a few levels of nested collections.

### Added

- **Units of work around handlers:** when a decorator of a handler interface (a class that implements the interface and gets the same interface in its constructor) or a pipeline behavior (`IPipelineBehavior<,>`) calls `SaveChanges`, an entry point that reaches a handler it wraps saves too. Changes the handler makes to entities then count as writes. The wrappers are listed per entry point in `savedBy` in `graph.json`.
- **An entity that changes its own collection** (`AddAttendee() { _attendees.Add(...); }`, also `this._attendees`) is a change to that entity, like setting its own field: it counts as an update if the entry point saves. It counts in methods of the entity class only: a method of a base class that every entity derives from, such as one that records domain events, does not make every entity changed.
- `-Repo` adds Razor Pages to the starter config: classes deriving from `PageModel`, with their `OnGet…`, `OnPost…`, `OnPut…`, `OnPatch…` and `OnDelete…` handlers as entry points.
- `tests/relay`: a handler saved by a decorator, reached through a message bus, a Razor Page, an entity that changes its own collection, and a type that is a collection of itself.

## [2.2.0] - 2026-12-22

Tried on public .NET codebases, 2.1.0 lost the concrete type of a value when a method only passed it on, and then followed every implementation or none. The numbers per entry point change with this version: they go **down** where a generic helper or an extension method called every implementation of an interface, and the entity writes go **up** where commands reach their handlers through a facade. Run 2.2.0 on both revisions to compare.

### Added

- **Uncertain writes:** a call that can land in more classes than `wideDispatch` (default 8) is a *wide call*. Entity operations found only behind one are reported per entry point in `uncertainEntities`, the calls in `wideCalls`, and per entity in `uncertainWriters`; they do not count in `writers`.
- **Repositories from packages:** methods of generic classes and interfaces from packages whose name matches `externalRepositories` (default `"Repository"`, for Ardalis.Specification's `RepositoryBase<T>` and the like) count as entity operations by their names: `AddAsync` creates, `UpdateAsync` updates, `DeleteAsync` deletes, `ListAsync` reads.
- `tests/relay`: a fixture with a command passed on as an interface to a message bus, a generic extension method over a generic interface, a repository base class from a stand-in package, and a wide call.

### Fixed

- **Concrete types are carried through calls:** a method that gets an `ICommand`, an `object` or an `IMapper<TFrom, TTo>` from its caller now knows what the caller passed. A command passed on as `ICommand` through a module facade and an executor to `mediator.Send(command)` reaches its own handler instead of none, and `MapAsync<TFrom, TTo>(this IMapper<TFrom, TTo> m)` called on an `IMapper<Order, OrderModel>` reaches that mapper instead of every mapper. The same goes for the type parameters of generic methods and of generic classes reached through an interface.
- A generic method called with a type argument (`Wipe<Invoice>()`) works on that entity, and is no longer reported in `openSets`.

## [2.1.0] - 2026-12-17

The numbers per entry point change with this version. They go **up** where a feature runs through an abstract class or a virtual method, because 2.0.0 stopped there, and **down** where it calls a generic interface such as `IRepository<T>`, because 2.0.0 followed every implementation. Do not compare them with a 2.0.0 snapshot: run 2.1.0 on both revisions.

### Added

- **Entity × feature matrix** for EF Core: which entry point creates, reads, updates and deletes which entity. New **Data** tab in the viewer, "Entities (EF Core)" in `report.md`, and `entities`, `totals.entities` and per entry point `entities`, `saves`, `rawSql` and `openSets` in `graph.json`.
- Regenerated the example reports. In `examples/layered` the typical feature now reads 423 lines instead of 501, and the comparison in the README follows.
- `tests/desk`: a fixture with abstract generic handlers, a generic repository and EF Core reads and writes.
- README: a "Footprint vs. Visual Studio Code Metrics" table.

### Fixed

- **Call trees no longer stop at abstract and virtual methods**: calls are followed to the overrides of the classes that can be behind them, including calls a base class makes to its own abstract methods.
- Type arguments narrow the target: `OrderHandler<RefundDto>` leads to the handler of `RefundDto`, and `IRepository<Order>` to the repository of `Order`, instead of to every implementation.
- An injected abstract class is expanded to the classes derived from it in the dependency graph and in *code it depends on*, like an interface.
- Viewer: no longer stops with `SecurityError` on `history.replaceState` when opened in a sandboxed preview (OneDrive, SharePoint, Teams); the tab is just not kept in the URL there.

## [2.0.0] - 2026-12-06

### Removed

- Removed snapshot comparison: `-Compare` in `footprint.ps1`, the **Comparison** tab and **Compare snapshot…** button in `src/viewer.html`, and `examples/compare/`. Generate separate reports to compare codebases or revisions.

### Changed

- Regenerated `examples/layered/report` and `examples/slices/report` with Footprint 2.0.0.

## [1.1.1] - 2026-12-05

### Fixed

- Viewer: fixed a runtime crash in **Code Metrics** (`showTypeDetail`) on any class with dependencies, and restored implementation details in **Dependencies** (`showEdgeDetail`).
- Viewer: fixed layered module graph arrow routing for same-layer and shared-module back edges, cleared the detail box when unfocusing a node, deduplicated shared back-edge target names, disambiguated same-commit comparisons, and added a fallback message when opening `src/viewer.html` directly.
- Wrapper (`footprint.ps1`): made `git` optional when missing from `PATH` or when a repository has no commits, gave `-Model` priority over config `charsPerToken`, defaulted missing `root` to `.`, normalized renamed git paths (`src/{Sub => }/Foo.cs`), guarded missing `git.since` and empty PR stats in `-Compare`, and added `ConsumeAsync` to starter config message handlers.
- Analyzer (`src/Footprint.cs`): excluded properties from module method counts so module sums match `totals.methods`, handled undeclared or duplicate module IDs safely, rejected rooted cross-drive relative paths, warned when a configured `solution` file is missing, and matched type-less files against project/path module rules.
- Removed duplicated sections in `README.md` and restored the `dispatchMethods` / `handlerMethods` regex defaults.
- Regenerated `examples/` reports and added regression checks in `tests/run.ps1`.

## [1.1.0] - 2026-12-05

### Added

- **Context cost per entry point is back**, now on the semantic call graph: **Needed** (the methods the entry point runs plus the data types they use), **Opened** (the whole files on its call path) and **Reachable** (the whole files of everything wired in through dependencies), in lines and tokens. Data types are now found through `var`, lambdas, return values and generic arguments, which the syntax-only analyzer of 0.4.0 missed; injected classes count as services, not data types.
- Token estimates per model again: `"model"` / `"charsPerToken"` in the config, `-Model`, `-ListModels`, and `meta.tokens` in `graph.json`. Starter configs name `claude-opus-5-5` again.
- `reachEntries` per class (how many entry points reach it) and a "Classes reached by the most entry points" table in `report.md`.
- Viewer: a context cost block on **Summary**, Needed / Opened / Reachable columns and bars on **Entry Points** (with the share of the model's context window, the data types used and the files opened), and context cost rows and cards in **Comparison**. `-Compare` adds median Needed / Opened / Reachable rows.
- **Compile errors are reported**: `totals.compileErrors` and `diagnostics` (per project, with sample messages) in `graph.json`, a console warning, and a warning in `report.md` and the viewer, because unresolved code drops out of call trees, dependencies and metrics.
- **Message bus calls are followed**: `bus.Send(new XCommand(...))` (SlimMessageBus, MediatR, Wolverine) now leads into the handler of `XCommand`, so an endpoint that only sends a command is charged for the feature behind it. Configurable with `dispatchMethods` and `handlerMethods`; on by default. Entries get `dispatches`.
- Dependency graph: a shared module that uses other modules is drawn in orange and named in the hint: shared code that knows about features is a hidden cycle. Modules are ordered cycle group by cycle group, so only arrows that close a cycle point up.
- `-Restore` (`--restore` for `src/Footprint.cs`) to let `dotnet restore` use your configured package sources.
- **Guide tab** in the viewer: what every number means, with a worked example and what good and bad look like. "What is this?" links open the right section. It replaces the hover tooltips, which are gone.
- **Layered module dependency graph**, replacing the circle: modules that use others at the top, arrows pointing down. Dependencies that close a cycle point up (dashed red); the order is chosen so they weigh as little as possible (exact for up to 16 modules). Long arrows route around boxes. Click a module to see only its arrows, counts and neighbours.

### Changed

- **Module dependencies follow the source code**: a dependency through an interface now counts toward the interface's module, not the module that implements it (Robert C. Martin's definition). Dependency inversion (a shared module declaring an interface that feature modules implement) no longer shows up as a module cycle. The module matrix, cycles, Ca / Ce / Instability and crossings change accordingly; the class graph and *code it depends on* still follow the implementations.
- The context cost measures have plain names everywhere they are shown: **Code it runs** (Needed), **Code you read** (Opened) and **Code it depends on** (Reachable). `graph.json` keeps the keys `needed`, `opened` and `reachable`. The summary leads with one sentence: "To change a typical feature you read N lines in M files…".
- The README says which example architecture is better and why.
- Fixed: the first panel of every tab sat flush against the tab bar (the page's top padding was overridden).
- Compile errors no longer count warnings promoted by `TreatWarningsAsErrors`, such as nullable warnings: they do not affect the analysis.
- **Offline by default:** a project without `obj/project.assets.json` is restored from the local NuGet cache only, instead of from the network. 1.0.0 ran a plain `dotnet restore`.
- Assembly rows rolled up from partly included projects are marked `approximate` (≈ in `report.md` and the viewer), and the report says the codebase MI is the average of the assemblies' MI. The README no longer claims "100% Visual Studio Enterprise" numbers for these roll-ups.
- `tests/shop` uses the real `Microsoft.EntityFrameworkCore` 9.0.20 package instead of a stub `DbContext`.
- Regenerated `examples/`.

## [1.0.0] - 2026-12-05

### Changed

- **Standardized on 100% Visual Studio Enterprise Code Metrics:** Replaced the syntax-only analyzer with a single-file `.NET 10+` C# script (`src/Footprint.cs`) powered by Roslyn `MSBuildWorkspace`, `SemanticModel`, and Microsoft's official `Microsoft.CodeAnalysis.AnalyzerUtilities` (`CodeAnalysisMetricData.ComputeAsync`).
- Computes exact **Maintainability Index (0–100)**, **Cyclomatic Complexity**, **Class Coupling**, **Depth of Inheritance**, **Source Lines**, and **Executable Lines** at assembly, module, class, and method level, with standard Green / Yellow / Red thresholds.
- Added **Robert C. Martin module metrics** (`Ca`, `Ce`, `Instability`) and **Circular Dependency Detection** (module cycles and class cycles).
- Added **Git Refactoring Hotspots** (per-file commit churn combined with Cyclomatic Complexity) alongside merged PR spread.
- Simplified `footprint.ps1` into a thin PowerShell wrapper around `dotnet run src/Footprint.cs`.
- Redesigned `src/viewer.html` as a clean engineering dashboard: **Summary**, **Code Metrics** (Visual Studio-style `Module → Class → Method` tree + flat views), **Dependencies** (interactive SVG module graph, module metrics, matrix, class inspector), **Entry Points** (exact semantic call trees with per-method `CC` and `MI`), **Git History**, and **Comparison**.
- Updated `tests/shop` to compile cleanly with MSBuild, rewrote `tests/run.ps1` for standard metrics, and regenerated `examples/`.

### Removed

- Removed custom `Needed`, `Opened`, and `Reachable` (`a / b / c`) size metrics.
- Removed AI token estimates, `charsPerToken`, `-Model`, `-ListModels`, and the hardcoded AI model list.
- Removed `src/findings.ps1` and generated prose commentary from `report.md` and the viewer.

## [0.4.0] - 2026-12-04

### Added

- One-command run: `-Repo <folder>` (or passing a folder directly) creates a starter config if none exists, runs the analysis, and opens the viewer with `-Open`.
- Snapshot comparison: `-Compare <before> <after>` prints a Markdown diff table (and writes `compare.md` and a pre-loaded comparison `index.html` when `-OutDir` is given).
- In-viewer comparison: click **Compare snapshot…** in the viewer header to load any other `graph.json` from disk and view side-by-side before/after bars, deltas and entry point changes (with Swap and Clear).
- Built-in OpenAI (`gpt-5`, `gpt-4.1`, `o3`) and Gemini (`gemini-2.5-pro`, `gemini-2.5-flash`) models, plus `-ListModels` to list all built-in models.
- Coverage and sanity diagnostics: console summary of entry points by kind, plus a warning in console output and Findings when 20% or more (at least 2) entry points have call depth 1.
- Pre-generated layered-vs-slices comparison in `examples/compare/`.

### Changed

- Viewer upgrades:
  - Headline summary strip at the top of **Findings** with clickable cards for Codebase, Read per entry point (median), AI tokens per entry point (median) and Dependencies across modules.
  - Replaced the overlapping nested bar with three aligned bars on one shared scale (**Needed**, **Opened**, **Reachable**) showing multipliers against Needed and extra unrelated lines inside Opened.
  - **Theme: Auto / Light / Dark** switcher in the header, persisted in `localStorage`.
  - **Entry points** and **Classes** auto-select the top row, support `/` to focus search and `Esc` to clear, and make call tree classes, class dependencies, high-leverage files and module mapping chips clickable.
  - Cross-module calls inside the call tree are badged by module.
  - Clicking any cell in the **Module matrix** lists the exact class-to-class dependencies with links to **Classes**.
- Replaced "feature" with "entry point" across findings and viewer labels so every tab and card uses one consistent term.
- Reordered `README.md` to show the layered-vs-slices comparison before configuration details; removed old `A / B / C` labels from user-facing tables in `README.md` and `report.md`.
- Regenerated `examples/layered/report` and `examples/slices/report` with Footprint 0.4.0.

### Fixed

- **Module matrix** in the viewer no longer colors shared-module dependencies as crossings or counts them in the outgoing crossings total; shared columns are marked with a `shared` badge.
- **Hotspots** finding now sorts by Opened lines (matching the displayed unit) instead of tokens, fixing unsorted-looking rows in `examples/slices`.
- Fixed singular/plural grammar (`1 class`, `1 line`, `1 file`, `1 entry point`, `1 dependency`) in findings and the viewer call tree.
- `report.md` now omits empty rows/columns (such as `Unassigned` when 0) from the module dependency matrix and marks shared columns as `*(shared)*`.

## [0.3.0] - 2026-12-04

### Added

- `examples/layered` and `examples/slices`: the same shop written in layers and in vertical slices, with their configs and reports, and a comparison in the README. Both build with `dotnet build`. The tests check that the comparison holds.
- Shared modules: `"shared": true` on a module means every module may use it, so dependencies into it don't count as crossing a module boundary.

### Changed

- `graph.json` records `root` as the config gives it, not as an absolute path, so a snapshot doesn't reveal where the code was on disk.
- The AI-agent finding says "less than 1%" of the context window rather than 0%, and the modules finding says when nothing crosses a module boundary.
- The README's quick start shows `-Model`.

### Fixed

- In the README, the `granularity` row of the entry point table had come apart from the table.

## [0.2.0] - 2026-12-04

### Added

- `tests/run.ps1`: checks the results on a sample codebase (`tests/shop`) against values worked out by hand, including merged changes over a generated git history.
- Findings: plain-language conclusions computed from the numbers, each with why it matters and the evidence. They cover reading overhead, how far merged changes spread, the most expensive entry points, the files that most entry points read, shared classes that wire entry points to much of the codebase, module crossings, and how far to trust the numbers. They are the viewer's first tab and the first section of `report.md`, and are written to `graph.json`.
- Tokens for a model: `"model"` in the config (or `-Model`) picks how tokens are estimated, offline: about 3.1 characters per token for current Claude models, 4 for earlier ones, or `"charsPerToken"` to set it. `-Init` writes `claude-opus-5-5`. `graph.json` records it as `meta.tokens`.
- A finding for AI agents: how many tokens an agent loads to change a typical feature, the worst 10%, and the share of the model's context window the largest takes.
- The viewer's **Sizes in Lines / Tokens** switch, on Numbers, Entry points and Classes.
- `graph.json`: the size of every file (`fileSizes`), and per class its own reach (`reach`), how many entry points reach it (`reachEntries`) and whether it is an entry point.

### Changed

- The viewer is redesigned for reading and presenting. Findings come first, each with a figure: the first one draws Needed, Opened and Reachable inside each other to scale, and the others use bar lists that link to the details, with a table view for each. It uses system fonts only (Bahnschrift or DIN Alternate for headlines), one blue for data, light and dark modes, keyboard navigation, and modules shown by name rather than by colour.
- The version of Footprint appears in the viewer, in `report.md` and in `graph.json` (`meta.version`), linked to the project on GitHub (`meta.url`).
- "Co-change" is called "Merged changes" in the viewer, `report.md` and the README.
- The viewer and `report.md` use plain names: Needed, Opened and Reachable for A, B and C; typical, worst 10% and largest for median, p90 and max. The viewer shows lines next to tokens, explains each tab in one line, and links findings to the call trees and classes behind them.
- Snapshots are written next to the config file (`<date>-<commit>/`), no longer under `out/<name>/` beside it, so a config and its snapshots share one folder. `-Init` creates the config's folder.
- Each snapshot includes `config.json`, a copy of the config the run used.

### Fixed

- Merged changes (then called co-change) counted the top-level folder of each changed file as its project, so in a `src/` and `tests/` layout every change touched one or two "projects". A file now counts toward the project of the nearest `.csproj` above it.
- Static methods were never entry points, so Minimal API endpoint classes in the usual style (a static class with a static `MapX` method) gave no entry points. Static methods now count in a static class.
- Call depth depended on the order in which calls were visited when methods called each other in a cycle. It is now the longest chain of calls, with each method in a cycle counted once.
- A call on a receiver whose type name was ambiguous skipped the extension-method lookup for the other candidates once one candidate matched.

## [0.1.0] - 2026-12-03

### Added

- `footprint.ps1`: a syntax-only analysis of a C# codebase that uses constructor injection, compiled at runtime with the Roslyn that ships with PowerShell 7.4 or later.
- Context cost per entry point: A (methods reached), B (files on the call path) and C (constructor-dependency closure), in tokens, with call depth, modules and DbContexts reached, and the call tree.
- Entry point rules by class name, project, base list, source content and method name, at method or class granularity. Minimal API lambdas are supported through `lambdaDepsInvocation`.
- Module rules (by project, path, class name and namespace), the module dependency matrix, fan-in and fan-out per class, and configurable counters.
- Co-change from git: the files, projects and lines touched per merged change, with and without tests.
- Output per snapshot: `graph.json`, `report.md`, and `index.html`, a local viewer with no server and light and dark modes.
- `-Init`: writes a starter config. It classifies projects, maps one module per project, detects entry points and the git merge convention, and writes notes.

[Unreleased]: https://github.com/jozsefcsontos/footprint/compare/v2.3.0...HEAD
[2.3.0]: https://github.com/jozsefcsontos/footprint/compare/v2.2.0...v2.3.0
[2.2.0]: https://github.com/jozsefcsontos/footprint/compare/v2.1.0...v2.2.0
[2.1.0]: https://github.com/jozsefcsontos/footprint/compare/v2.0.0...v2.1.0
[2.0.0]: https://github.com/jozsefcsontos/footprint/compare/v1.1.1...v2.0.0
[1.1.1]: https://github.com/jozsefcsontos/footprint/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/jozsefcsontos/footprint/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/jozsefcsontos/footprint/compare/v0.4.0...v1.0.0
[0.4.0]: https://github.com/jozsefcsontos/footprint/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/jozsefcsontos/footprint/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/jozsefcsontos/footprint/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/jozsefcsontos/footprint/releases/tag/v0.1.0
