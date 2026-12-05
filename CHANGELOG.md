# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.0.0] - 2026-12-04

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

[Unreleased]: https://github.com/jozsefcsontos/footprint/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/jozsefcsontos/footprint/compare/v0.4.0...v1.0.0
[0.4.0]: https://github.com/jozsefcsontos/footprint/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/jozsefcsontos/footprint/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/jozsefcsontos/footprint/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/jozsefcsontos/footprint/releases/tag/v0.1.0
