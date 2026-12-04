# Footprint

How much code do you have to read to change one thing?

Footprint measures that for a C# codebase that uses constructor injection. For every entry point (a controller action, a Minimal API endpoint, a job, a hosted service, a message handler) it follows the calls and the injected dependencies, and reports how much code sits behind it: in lines, AI tokens, call depth and modules crossed. It also shows how the modules depend on each other and how many projects a typical merged change touches.

Use it to take a baseline before a refactoring (to a modular monolith, vertical slices, ...) and compare later snapshots against it. It also answers a newer question: how much context an AI coding agent, or a new team member, has to load before they can safely touch a feature.

- **One PowerShell script.** It needs PowerShell 7.4 or later and nothing else: no build, no NuGet restore, no .NET SDK. It uses the Roslyn compiler that ships with PowerShell.
- **Works on code that doesn't build.** The analysis is syntax only.
- **Local only.** It writes a folder with a static HTML viewer that you open from disk. There is no server, and nothing leaves the machine.
- **Built-in comparison.** Compare any two snapshots in the terminal or directly inside the HTML viewer.

## Example: layered vs. vertical slices

[`examples/`](examples/) holds the same small shop twice: 13 HTTP endpoints and a nightly job, with the same behaviour, written in two styles that both build.
- [`layered`](examples/layered/): controllers call large `ProductManager`, `OrderManager` and `CustomerManager` classes with 5 to 10 injected services each, over repositories and shared services such as notifications and pricing.
- [`slices`](examples/slices/): vertical slices. Each feature is one file with its endpoint, request, response and handler, and the handler gets only what that feature uses.

What Footprint measures for them, per feature (typical, and the worst 10% in brackets):

| Measure | Layered | Vertical slices | Change |
|---|---:|---:|---:|
| Code | 44 files, 1,079 lines | 26 files, 853 lines | -21% lines |
| Needed: the code the feature runs | 101 lines | 40 lines | -60% |
| Opened: what you read to follow it | 444 lines in 18 files (595) | 122 lines in 5 files (187) | -73% |
| Reachable through its dependencies | 483 lines | 109 lines | -77% |
| Tokens an AI agent loads | 5,023 (6,577) | 1,279 (1,912) | -75% |
| Modules it touches | 3 | 2 | -33% |
| Cross-module dependencies | 6 | 0 | -100% |

To change one feature in the layered version you read about 3.5 times as much code, an agent loads about 4 times as many tokens, and a typical feature is wired to about half of the codebase instead of an eighth.

Each example has its config and report: [`layered/report/report.md`](examples/layered/report/report.md), [`slices/report/report.md`](examples/slices/report/report.md) and [`examples/compare/compare.md`](examples/compare/compare.md). To open the interactive comparison viewer from a clone, open `examples/compare/index.html`.

## Quick start

Run Footprint on any C# repository in one command:

```powershell
# Creates a starter config under out/my-app/my-app.json if none exists, runs the analysis, and opens the viewer
pwsh ./footprint.ps1 -Repo C:/repos/my-app -Open
```

Or try it right away on the built-in example without another repository:

```powershell
pwsh ./footprint.ps1 -Config examples/layered/layered.json -OutDir ./out/demo-layered -Open
```

When you want to edit the module rules first (see [Modules](#modules)), split init and run:

```powershell
# 1. Write a starter config
pwsh ./footprint.ps1 -Init C:/repos/my-app -Config ./out/my-app/my-app.json

# 2. Review the module rules in my-app.json, then run it
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Open
```

Each run writes a snapshot folder named after the date and commit next to the config file, so a codebase's config and all its snapshots share one folder:

```
out/my-app/
  my-app.json                 the config you edit
  2026-12-03-1a2b3c4/         one snapshot per run
  2027-01-15-5d6e7f8/
```

A snapshot folder holds:

| File | What it is |
|---|---|
| `index.html` | The interactive viewer, with the data embedded. Open it from disk. |
| `report.md` | The same numbers as Markdown, for a pull request, wiki page or diff. |
| `graph.json` | The raw data: classes, dependencies, entry points with call trees, module matrix and merged changes. |
| `config.json` | A copy of the config the run used, so you can tell which rules each snapshot was made with. |

Pass `-OutDir` to write a snapshot somewhere else.

Be careful about committing snapshots or configs for private code: they list your class names, method names, commit subjects and paths. This repository ignores `out/` and `*.local.json`, so you can keep private codebases under `out/` next to the script.

## Comparing snapshots

Compare any two snapshots (folders or `graph.json` files) from the command line:

```powershell
# Prints a Markdown comparison table to the terminal
pwsh ./footprint.ps1 -Compare examples/layered/report examples/slices/report

# Also writes compare.md and an interactive comparison index.html
pwsh ./footprint.ps1 -Compare ./out/my-app/2026-12-03-1a2b3c4 ./out/my-app/2027-01-15-5d6e7f8 -OutDir ./out/my-app/diff -Open
```

You can also open any `index.html` snapshot and click **Compare snapshot…** in the top bar to pick another snapshot's `graph.json` from disk. Nothing leaves your machine.

## What it measures

### Context cost per entry point

For each entry point, Footprint walks the calls it makes, through interfaces to their implementations, and counts three sizes, in lines and in tokens (see [Tokens](#tokens)):

```
OrdersController.Place  (layered example)
├─ Needed      182 lines   only the methods actually called + the DTOs/entities they use
├─ Opened      698 lines   all 30 files opened to read those classes, interfaces and types
└─ Reachable   628 lines   all injected services & interfaces reachable from constructors
```

| Measure | What it counts | Reads as |
|---|---|---|
| **Needed** | The bodies of the methods reached, plus the DTO, entity and enum types they use | The least you must read to understand the call |
| **Opened** | Whole files of every class on the call path, the interfaces crossed and the types used | What you actually open in practice |
| **Reachable** | Whole files of injected service classes and interfaces reachable through constructor dependencies | Everything wired in through DI that a change could touch |

> **Note:** Reachable counts injected services and interfaces only, not data types (DTOs, entities, enums) or static helpers. In small vertical slices where classes are tiny, Opened can therefore be slightly larger than Reachable. In `graph.json`, Needed, Opened and Reachable are stored under the keys `a`, `b` and `c`.

It also reports, per entry point:
- the **call depth**: the longest chain of calls, counting each method once. Methods that call each other in a cycle all count, once each.
- the **modules** on the path
- the **DbContexts** reached
- the full **call tree**, which you can drill into in the viewer

A large gap between Needed and Opened (or Reachable) usually means wide classes: managers or services with many dependencies that each call uses only a little of.

### Tokens

Tokens are how much an AI coding agent has to load. Footprint estimates them offline from characters, for the model named in the config:

```json
"model": "claude-opus-5-5"
```

Pass `-Model` on the command line to override the config for a run, or `-ListModels` to see all built-in models (Claude, OpenAI and Gemini):

```powershell
pwsh ./footprint.ps1 -ListModels
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json -Model gpt-5
```

Current Claude models (Opus 4.7+, Sonnet 5+, Haiku 5.5, Fable) use a tokenizer that counts about 30% more tokens for the same text than earlier ones, so Footprint uses 3.1 characters per token for them and 4.0 for earlier Claude, OpenAI and Gemini models. You can also set `"charsPerToken"` yourself. With no model, tokens are characters / 4. `-Init` and `-Repo` write `claude-opus-5-5`.

Nothing is sent anywhere: these are estimates, close enough to compare entry points and snapshots, not an exact count.

### Structure

- **Classes:** each injectable class with its fan-out (dependencies) and fan-in (dependents).
- **Module matrix:** how many dependencies run from each module to each other module.
- **Counters:** counts you define, such as "repositories that call `SaveChanges`" or "classes that depend on `IUnitOfWork`".

### Merged changes, from git

For every merged change since a date, Footprint counts the files, projects and lines touched, with and without tests, and reports the median, p90 and max. That tells you whether a "small" change in the codebase really stays small.

## The viewer

`index.html` opens on **Findings**: headline summary cards and plain-language conclusions you can show to a team or manager without explaining the tool first. Each finding says why it matters and links straight to the details.

The tabs hold the details:
- **Comparison** *(when comparing snapshots)*: side-by-side before/after bars, delta table and entry point changes.
- **Findings:** plain-language conclusions for reading overhead, AI tokens, merged changes, hotspots, high-leverage files, shared dependency knots, module crossings and trust notes.
- **Numbers:** totals, counters and context cost (typical, worst 10% and largest).
- **Entry points:** sortable list with search (`/`), file filter and interactive call tree (cross-module calls are badged, and class names jump straight to **Classes**).
- **Classes:** sortable list with clickable **Depends on** and **Used by** links to walk the dependency graph.
- **Module matrix:** heatmap of cross-module dependencies. Shared modules are marked and excluded from crossings. Click any cell to list the exact class-to-class dependencies.
- **Module mapping:** clickable classes grouped by module and project to review your rules.
- **Merged changes:** how many files and projects each merged change touched, and the list of changes.

On Numbers, Entry points and Classes, **Sizes in Lines / Tokens** switches between lines (for people) and tokens (for AI agents). The top bar includes a **Compare snapshot…** button and a **Theme: Auto / Light / Dark** switch.

## Configuration

A config is JSON; comments and trailing commas are allowed. Relative paths, including `root`, are resolved from the config file's folder. All patterns are .NET regular expressions. In a JSON string you must write `\\b`, not `\b`, because `\b` means a backspace character.

```json
{
  "name": "shop",
  "root": "../shop",
  "include": ["^src/"],
  "exclude": ["/Migrations/", "\\.Designer\\.cs$", "\\.g\\.cs$"],
  "unwrapGenerics": ["Lazy", "IEnumerable", "IReadOnlyList", "IList", "List", "Func"],
  "lambdaDepsInvocation": "^Map(Get|Post|Put|Patch|Delete|Methods)?$",
  "modules": [
    { "id": "catalog", "name": "Catalog" },
    { "id": "ordering", "name": "Ordering" },
    { "id": "shared", "name": "Shared", "shared": true }
  ],
  "moduleRules": [
    { "module": "catalog", "project": "^Shop\\.Catalog" },
    { "module": "ordering", "name": "Order|Basket|Checkout" },
    { "module": "shared", "project": "^Shop\\." }
  ],
  "entryPoints": [
    { "kind": "controller", "name": "Controller$", "methods": ".*" },
    { "kind": "job", "name": "Job$", "methods": ".*", "nonPublic": true, "granularity": "class" }
  ],
  "counters": [
    { "label": "Repositories", "typeName": "Repository$" }
  ],
  "git": {
    "since": "2026-06-01",
    "messagePattern": "^Merge pull request #",
    "testPathPattern": "^tests/"
  }
}
```

[`examples/shop.json`](examples/shop.json) is a fuller example that uses every field.

### Sources

| Field | Meaning |
|---|---|
| `name` | The snapshot name, used for the output folder. |
| `root` | The repository root. |
| `include` / `exclude` | Patterns matched against each `.cs` path relative to `root`, with forward slashes. A file is analysed if it matches some `include` pattern and no `exclude` pattern. |
| `unwrapGenerics` | Wrappers to look through, so a `Lazy<IFoo>` or `IEnumerable<IFoo>` dependency counts as `IFoo`. |
| `lambdaDepsInvocation` | For Minimal APIs: parameters of lambdas passed to calls with a matching name (`MapGet`, ...) count as injected dependencies of the class. |

### Modules

`modules` lists the modules with an `id` and a display `name`. Each class goes to the first rule in `moduleRules` that matches it. A rule may set any of `project` (the nearest `.csproj` name), `path`, `name` (the class name) and `namespace`; when a rule sets several, all of them must match. A class that no rule matches is reported as *Unassigned*.

Mark a module `"shared": true` when every module may use it, such as shared infrastructure or a shared kernel. Dependencies into it still show in the matrix, but they don't count as crossing a module boundary.

The rules are where your judgement goes. Map classes to the modules you *want*, not just the projects you have, and the matrix shows how far the code is from that.

### Entry points

Each rule in `entryPoints` picks classes, and the methods that count as entry points:

| Field | Meaning |
|---|---|
| `kind` | A label, such as `controller`, `job` or `endpoint`. |
| `name`, `project` | Patterns for the class name and its project. |
| `baseList` | A pattern for the base class and interface list, such as `\\b(BackgroundService\|IHostedService)\\b`. |
| `contains` | A pattern the class source must contain, such as `\\.MapGet\\(`. |
| `methods` | A pattern for method names. The default is `.*`. |
| `nonPublic` | Also count non-public methods. Use it for jobs and hosted services. |
| `granularity` | `method` (the default) gives one entry per method. `class` gives one entry per class, with all its matching methods together. |

Static methods count only in a static class, such as a Minimal API endpoint class with a `MapX(this IEndpointRouteBuilder app)` method. In other classes they are taken as helpers.

### Counters

Each counter counts classes that match all of its fields:
- `typeName`: a pattern for the class name
- `textMatches`: a pattern the source must contain
- `dependsOn`: a pattern for the name of a direct dependency
- `includeInterfaces`: also count interfaces

### Git

| Field | Meaning |
|---|---|
| `since` | Count changes from this date. |
| `messagePattern` | Which first-parent commits count as changes, such as `^Merged PR \d+` (Azure DevOps) or `^Merge pull request #` (GitHub). Without it, every first-parent commit counts. |
| `testPathPattern` | Paths that are tests. The "production" numbers leave them out. |
| `productionPathPattern` | Optional: count only these paths as production code. |

A changed file counts toward the project of the nearest `.csproj` above it. A file outside every project counts toward its top-level folder (`docs/`), or `(root)`. The patterns match paths relative to the top of the git repository, which is not always `root`.

Leave out `git` to skip the merged changes.

### What `-Init` and `-Repo` detect

- **Projects:** every `.csproj`. It leaves out tests, Aspire hosts and service defaults, build projects (Nuke, Cake) and Blazor WebAssembly.
- **Modules:** one module per project, named without the common prefix. A `.PublicApi`, `.Contracts` or `.Abstractions` project joins its module.
- **Entry points:** controllers, Minimal API endpoint classes, `*Job` classes, hosted services, and message or event handlers (MediatR, MassTransit, NServiceBus, Rebus and `I*EventHandler`).
- **Git:** the merge convention, from the last 200 first-parent commits, and the test project folders. It counts changes from six months back.
- **Notes:** it writes what it found and what it left out into `_notes` in the config.

Neither overwrites an existing config unless you pass `-Force`. You can name the snapshot with `-Name`.

## How it works and what it misses

Footprint parses every included file with Roslyn and builds a type index across files and partial classes. It resolves names through usings, global usings (in code and in `<Using Include>` in project files), aliases and namespaces. Then:

1. **Dependencies** are constructor parameters (primary constructors included) whose type is a class or interface in the codebase. Plain data types are left out.
2. **Calls** are resolved from the receiver's type: a field, parameter, local variable, `this`, a static class or an extension method. A call through an interface goes to every implementation of it.
3. **Sizes** are the characters of the method bodies (Needed) and of the files (Opened, Reachable).

Because it doesn't use a compiler's semantic model, it can't see some things:
- **Variables whose type it can't see,** such as `var x = GetSomething()`, and chained calls such as `a.B.C()`. A call on one of those is only followed when it is an extension method whose name is unique in the codebase.
- **Calls through events and delegates,** and framework code.
- **Overloads.** These are matched by name only.
- **Dependencies from a service locator** (`GetService<T>()`), reflection or source generators.
- **Razor and Blazor `@inject`.** Those projects are left out.
- **Newer C# syntax.** Language versions newer than PowerShell's Roslyn understands may not parse. PowerShell 7.7 ships Roslyn 5.9.

When a type name matches more than one type in scope, the report lists it under *Ambiguous names*. When many entry points have call depth 1 (no followed calls), the console output and the trust section flag it so you can check for unfollowed patterns such as MediatR `Send()`.

The numbers are for comparing snapshots of the same codebase, and codebases with each other. Tokens are estimated from characters for the configured model, not counted with its tokenizer.

## Requirements

- [PowerShell](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) 7.4 or later, on Windows, Linux or macOS.
- `git` on the `PATH`, for the commit stamp and the merged changes. Both are optional.

The first run in a session compiles `src/Footprint.cs` with `Add-Type`, which takes a few seconds. A codebase of about 900 files takes about 15 seconds to analyse.

## Tests

```powershell
pwsh ./tests/run.ps1
```

It runs Footprint on a small sample codebase in [`tests/shop`](tests/shop), with the config in [`tests/shop.json`](tests/shop.json), and checks the results against values worked out by hand. These include the dependencies, the module matrix, the counters, each entry point's call tree and its Needed, Opened and Reachable sizes, merged changes over a generated git history, the one-command `-Repo` flow, `-Compare`, `-ListModels` and both examples. Pass `-Keep` to keep the temporary folder and open a snapshot that includes the **Merged changes** tab.

## License

[MIT](LICENSE)
