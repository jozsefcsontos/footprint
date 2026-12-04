# Footprint

How much code do you have to read to change one thing?

Footprint measures that for a C# codebase that uses constructor injection. For every entry point (a controller action, a Minimal API endpoint, a job, a hosted service, a message handler) it follows the calls and the injected dependencies, and reports how much code sits behind it: in tokens, call depth and modules crossed. It also shows how the modules depend on each other and how many projects a typical merged change touches.

Use it to take a baseline before a refactoring (to a modular monolith, vertical slices, ...) and compare later snapshots against it. It also answers a newer question: how much context an AI coding agent, or a new team member, has to load before they can safely touch a feature.

- **One PowerShell script.** It needs PowerShell 7.4 or later and nothing else: no build, no NuGet restore, no .NET SDK. It uses the Roslyn compiler that ships with PowerShell.
- **Works on code that doesn't build.** The analysis is syntax only.
- **Local only.** It writes a folder with a static HTML viewer that you open from disk. There is no server, and nothing leaves the machine.
- **Generic.** You describe a codebase in a JSON config, and `-Init` writes a starter config for you.

## Quick start

```powershell
# 1. Write a starter config for a repository
pwsh ./footprint.ps1 -Init C:/repos/my-app -Config ./out/my-app/my-app.json

# 2. Review the module rules in my-app.json (see "Modules" below), then run it
pwsh ./footprint.ps1 -Config ./out/my-app/my-app.json

# 3. Open the viewer
Invoke-Item ./out/my-app/2026-12-03-1a2b3c4/index.html
```

Each run writes a snapshot folder named after the date and the commit, next to the config file, so a codebase's config and all its snapshots share one folder:

```
out/my-app/
  my-app.json                 the config you edit
  2026-12-03-1a2b3c4/         one snapshot per run
  2027-01-15-5d6e7f8/
```

A snapshot folder holds:

| File | What it is |
|---|---|
| `index.html` | The viewer, with the data embedded. Open it from disk. |
| `report.md` | The same numbers as Markdown, for a pull request, a wiki page or a diff between snapshots. |
| `graph.json` | The raw data: classes, dependencies, entry points with call trees, the module matrix and co-change. |
| `config.json` | A copy of the config the run used, so you can tell which rules each snapshot was made with. |

Pass `-OutDir` to write a snapshot somewhere else.

Be careful about committing snapshots or configs for private code: they list your class names, method names, commit subjects and paths. This repository ignores `out/` and `*.local.json`, so you can keep private codebases under `out/` next to the script.

## What it measures

### Context cost per entry point

For each entry point, Footprint walks the calls it makes, through interfaces to their implementations, and counts three sizes. Tokens are estimated as characters / 4.

| | Name | What it counts | Reads as |
|---|---|---|---|
| **A** | Needed | The bodies of the methods reached, plus the DTO, entity and enum types they use | The least you must read to understand the call |
| **B** | Opened | Whole files of every class on the call path, the interfaces crossed and the types used | What you actually open in practice |
| **C** | Reachable | Whole files of everything reachable through constructor dependencies | What a reader, or an agent, pulls in by following every injected dependency |

It also reports, per entry point:
- the **call depth**: the longest chain of calls, counting each method once. Methods that call each other in a cycle all count, once each.
- the **modules** on the path
- the **DbContexts** reached
- the full **call tree**, which you can drill into in the viewer

A large gap between A and C usually means wide classes: managers or services with many dependencies that each call uses only a little of.

### Structure

- **Classes:** each injectable class with its fan-out (dependencies) and fan-in (dependents).
- **Module matrix:** how many dependencies run from each module to each other module.
- **Counters:** counts you define, such as "repositories that call `SaveChanges`" or "classes that depend on `IUnitOfWork`".

### Co-change, from git

For every merged change since a date, Footprint counts the files, projects and lines touched, with and without tests, and reports the median, p90 and max. That tells you whether a "small" change in the codebase really stays small.

## The viewer

`index.html` opens on **Findings**: what the numbers say, in sentences you can show to a team or a manager without explaining the tool first. Each finding says why it matters and shows its evidence, linked to the details. The findings cover:
- how much more code a developer reads than a feature uses (Opened against Needed)
- how many projects a typical merged change touches
- the entry points that are most expensive to change
- the files that the most entry points read: where refactoring pays off most
- the shared classes that wire entry points to a large part of the codebase
- how many dependencies cross modules, and the largest flows
- how far to trust the numbers

`report.md` starts with the same findings. The other tabs hold the details:
- **Numbers:** the totals, the counters, and the context cost (typical, worst 10% and largest).
- **Entry points:** a sortable list. Click an entry point to see its call tree.
- **Classes:** a sortable list. Click a class to see its dependencies and dependents.
- **Module matrix:** the dependencies between modules.
- **Module mapping:** which class landed in which module. Use it to review your rules.
- **Co-change:** the git numbers and the list of changes.

It follows the system's light or dark mode.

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
    { "id": "shared", "name": "Shared" }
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

Static methods count only in a static class, such as a Minimal API endpoint class with a `MapX(this IEndpointRouteBuilder app)` method. In other classes they are taken as helpers.
| `granularity` | `method` (the default) gives one entry per method. `class` gives one entry per class, with all its matching methods together. |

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

Leave out `git` to skip co-change.

### What `-Init` detects

- **Projects:** every `.csproj`. It leaves out tests, Aspire hosts and service defaults, build projects (Nuke, Cake) and Blazor WebAssembly.
- **Modules:** one module per project, named without the common prefix. A `.PublicApi`, `.Contracts` or `.Abstractions` project joins its module.
- **Entry points:** controllers, Minimal API endpoint classes, `*Job` classes, hosted services, and message or event handlers (MediatR, MassTransit, NServiceBus, Rebus and `I*EventHandler`).
- **Git:** the merge convention, from the last 200 first-parent commits, and the test project folders. It counts changes from six months back.
- **Notes:** it writes what it found and what it left out into `_notes` in the config.

It doesn't overwrite an existing config unless you pass `-Force`. You can name the snapshot with `-Name`.

## How it works and what it misses

Footprint parses every included file with Roslyn and builds a type index across files and partial classes. It resolves names through usings, global usings (in code and in `<Using Include>` in project files), aliases and namespaces. Then:

1. **Dependencies** are constructor parameters (primary constructors included) whose type is a class or interface in the codebase. Plain data types are left out.
2. **Calls** are resolved from the receiver's type: a field, parameter, local variable, `this`, a static class or an extension method. A call through an interface goes to every implementation of it.
3. **Sizes** are the characters of the method bodies (A) and of the files (B, C).

Because it doesn't use a compiler's semantic model, it can't see some things:
- **Variables whose type it can't see,** such as `var x = GetSomething()`, and chained calls such as `a.B.C()`. A call on one of those is only followed when it is an extension method whose name is unique in the codebase.
- **Calls through events and delegates,** and framework code.
- **Overloads.** These are matched by name only.
- **Dependencies from a service locator** (`GetService<T>()`), reflection or source generators.
- **Razor and Blazor `@inject`.** Those projects are left out.
- **Newer C# syntax.** Language versions newer than PowerShell's Roslyn understands may not parse. PowerShell 7.7 ships Roslyn 5.9.

When a type name matches more than one type in scope, the report lists it under *Ambiguous names*.

The numbers are for comparing snapshots of the same codebase, and codebases with each other. They are not a precise token count for a specific model.

## Requirements

- [PowerShell](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) 7.4 or later, on Windows, Linux or macOS.
- `git` on the `PATH`, for the commit stamp and co-change. Both are optional.

The first run in a session compiles `src/Footprint.cs` with `Add-Type`, which takes a few seconds. A codebase of about 900 files takes about 15 seconds to analyse.

## Tests

```powershell
pwsh ./tests/run.ps1
```

It runs Footprint on a small sample codebase in [`tests/shop`](tests/shop), with the config in [`tests/shop.json`](tests/shop.json), and checks the results against values worked out by hand. These include the dependencies, the module matrix, the counters, each entry point's call tree and its A, B and C sizes, and co-change over a git history that the script builds in a temporary folder. Pass `-Keep` to keep that folder and look at the snapshot. The sample also works as a small example to try the viewer on.

## License

[MIT](LICENSE)
