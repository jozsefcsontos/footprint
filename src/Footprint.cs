#:property PublishAot=false
#:package Microsoft.Build.Locator@1.10.12
#:package Microsoft.CodeAnalysis.Workspaces.MSBuild@5.6.0
#:package Microsoft.CodeAnalysis.CSharp.Workspaces@5.6.0
#:package Microsoft.CodeAnalysis.AnalyzerUtilities@5.6.0

// Footprint 1.1.1 — how much code you have to read to change one thing, plus standard C# code metrics.
// Uses Roslyn MSBuildWorkspace / SemanticModel for exact dependencies, call trees and the context cost of each
// entry point (Needed / Opened / Reachable), and Microsoft's CodeAnalysisMetricData for Visual Studio Code Metrics.
//
// Usage:
//   dotnet run src/Footprint.cs -- <config.json> [out.json] [--chars-per-token <n>] [--restore]
//
// Offline by default: projects that were never restored are restored from the local NuGet cache only.
// --restore lets `dotnet restore` use the configured (network) package sources.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeMetrics;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;

var positional = new List<string>();
double charsPerToken = 4;
bool onlineRestore = false;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--restore") onlineRestore = true;
    else if (args[i] == "--chars-per-token" && i + 1 < args.Length)
        charsPerToken = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
    else positional.Add(args[i]);
}
if (positional.Count < 1 || charsPerToken <= 0)
{
    Console.Error.WriteLine("Usage: dotnet run src/Footprint.cs -- <config.json> [out.json] [--chars-per-token <n>] [--restore]");
    return 1;
}

string configPath = Path.GetFullPath(positional[0]);
string? outJsonPath = positional.Count >= 2 ? Path.GetFullPath(positional[1]) : null;

MSBuildLocator.RegisterDefaults();
var analyzer = new FootprintAnalyzer(charsPerToken, onlineRestore);
string json = await analyzer.RunAsync(configPath);

if (outJsonPath != null)
{
    Directory.CreateDirectory(Path.GetDirectoryName(outJsonPath)!);
    await File.WriteAllTextAsync(outJsonPath, json);
}
else
{
    Console.WriteLine(json);
}

return 0;

// -------------------- data models --------------------

sealed class EntryRule
{
    public string Kind = "";
    public string? Name, Project, BaseList, Contains;
    public string Methods = ".*";
    public string Granularity = "method";
    public bool NonPublic;
}

sealed class ModuleRule
{
    public string Module = "unassigned";
    public string? Project, Path, Name, Namespace;
}

sealed class CounterRule
{
    public string Label = "";
    public string? TypeName, TextMatches, DependsOn;
    public bool IncludeInterfaces;
}

sealed class TypeNode
{
    public string Id = "";               // full metadata name
    public string Name = "";
    public string Namespace = "";
    public string Kind = "class";        // class, record, struct, interface, enum
    public string Project = "";
    public string Module = "unassigned";
    public bool IsPublic, IsStatic, IsAbstract, IsDbContext;
    public HashSet<string> Files = new(StringComparer.OrdinalIgnoreCase);
    public INamedTypeSymbol Symbol = null!;

    // Exact Visual Studio Enterprise Code Metrics
    public int Mi = 100;
    public int Cc = 1;
    public int Coupling;
    public int Dit;
    public long SourceLines;
    public long ExecutableLines;
    public HashSet<string> CoupledTypeNames = new(StringComparer.Ordinal);

    // Size of the declaration text (for Needed: the data types a method uses)
    public int Chars;
    public int Lines;

    // Dependency graph
    public List<DepLink> Deps = new();
    public bool HasCtorDeps => Deps.Any(d => d.Kind == "ctor");
    public bool IsClassLike => Kind is "class" or "record" or "struct";
}

sealed class MethodMetricNode
{
    public string Id = "";               // FullType::MethodName (or +overloads)
    public string Key = "";              // FullType::MethodName (method group key for call graph)
    public string TypeId = "";
    public string TypeName = "";
    public string Name = "";
    public string Signature = "";
    public string Kind = "method";       // method, ctor, property
    public string Project = "";
    public string Module = "unassigned";
    public string File = "";
    public int Line;
    public bool IsPublic, IsStatic;

    // Exact Visual Studio Enterprise Code Metrics
    public int Mi = 100;
    public int Cc = 1;
    public int Coupling;
    public long SourceLines;
    public long ExecutableLines;

    // Size of the declaration text, attributes included (for Needed)
    public int Chars;
    public int Lines;

    public IMethodSymbol? MethodSymbol;
}

sealed class DepLink
{
    public TypeNode Target = null!;
    public string Kind = "ctor";
}

sealed class DepEdge
{
    public TypeNode From = null!;
    public TypeNode To = null!;
    public TypeNode? Via;
    public string Kind = "ctor";
}

sealed class FileMetricNode
{
    public string Path = "";
    public string Project = "";
    public string Module = "unassigned";
    public long SourceLines;
    public int Chars;
    public long ExecutableLines;
    public int SumCc;
    public int MaxCc;
    public int MinMi = 100;
    public int MethodCount;
    public int TypeCount;
}

sealed class AssemblyMetricNode
{
    public string Project = "";
    public int Mi = 100;
    public int Cc;
    public int Coupling;
    public int Dit;
    public long SourceLines;
    public long ExecutableLines;
    // true when include/exclude rules leave out some of the project's files: the row is then rolled up from the
    // included types and is not the number Visual Studio shows for the whole assembly
    public bool Approximate;
}

sealed class ProjectDiagnostics
{
    public string Project = "";
    public int Errors;
    public List<string> Samples = new();
}

// -------------------- analyzer --------------------

sealed class FootprintAnalyzer(double charsPerToken, bool onlineRestore)
{
    long Tok(long chars) => (long)Math.Floor(chars / charsPerToken);

    string root = "";
    string? solutionPath;
    readonly List<Regex> include = new();
    readonly List<Regex> exclude = new();
    readonly HashSet<string> unwrap = new(StringComparer.Ordinal);
    Regex? lambdaInvocation;
    // Message bus calls (bus.Send(new XCommand(...))): a call to a method with one of these names that resolves to no
    // method in the codebase counts as a call to the handlers of its message. A handler is a method named
    // handlerMethods whose first parameter is the message type (IRequestHandler<T>.Handle, OnHandle, Consume, ...).
    Regex? dispatchMethods = new("^(Send|SendAsync|InvokeAsync|Request|RequestAsync)$");
    Regex handlerMethods = new("^(Handle|HandleAsync|OnHandle|Consume|ConsumeAsync)$");
    Dictionary<TypeNode, List<MethodMetricNode>>? handlersByMessage;
    readonly List<ModuleRule> moduleRules = new();
    readonly List<EntryRule> entryRules = new();
    readonly List<CounterRule> counters = new();
    readonly List<(string Id, string Name)> modules = new();
    readonly HashSet<string> sharedModules = new(StringComparer.Ordinal);

    readonly Dictionary<string, TypeNode> types = new(StringComparer.Ordinal);
    readonly Dictionary<INamedTypeSymbol, TypeNode> bySymbol = new(SymbolEqualityComparer.Default);
    readonly List<MethodMetricNode> allMethods = new();
    readonly Dictionary<string, List<MethodMetricNode>> methodsByGroup = new(StringComparer.Ordinal);
    readonly Dictionary<IMethodSymbol, MethodMetricNode> methodBySymbol = new(SymbolEqualityComparer.Default);
    readonly Dictionary<string, FileMetricNode> fileMetrics = new(StringComparer.OrdinalIgnoreCase);
    readonly List<AssemblyMetricNode> assemblyMetrics = new();
    readonly List<Project> loadedProjects = new();
    readonly Dictionary<ProjectId, Compilation> compilations = new();
    readonly Dictionary<SyntaxTree, SemanticModel> semanticModels = new();
    readonly Dictionary<string, List<TypeNode>> implCache = new(StringComparer.Ordinal);

    readonly List<DepEdge> edges = new();
    readonly Dictionary<TypeNode, List<DepEdge>> outEdges = new();
    readonly HashSet<TypeNode> entryTypes = new();
    readonly List<string> workspaceWarnings = new();
    readonly List<ProjectDiagnostics> projectDiagnostics = new();
    readonly Dictionary<TypeNode, int> reachEntries = new();
    // classes other classes get injected (constructor or endpoint lambda): services, not data types
    readonly HashSet<TypeNode> injected = new();

    public async Task<string> RunAsync(string configPath)
    {
        LoadConfig(await File.ReadAllTextAsync(configPath), Path.GetDirectoryName(Path.GetFullPath(configPath))!);
        await LoadWorkspaceAsync();
        await ComputeMetricsAsync();
        AssignModules();
        BuildDependencies();
        BuildEdges();
        return BuildJson();
    }

    // ---------- config ----------

    static string? Str(JsonElement e, string name, string? def = null)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : def;

    static bool Bool(JsonElement e, string name)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    static IEnumerable<JsonElement> Arr(JsonElement e, string name)
    {
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array)
            foreach (var x in v.EnumerateArray()) yield return x;
    }

    void LoadConfig(string json, string configDir)
    {
        var c = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement;
        root = Path.GetFullPath(Str(c, "root", ".")!, configDir);
        var sln = Str(c, "solution");
        if (!string.IsNullOrWhiteSpace(sln)) solutionPath = Path.GetFullPath(sln, configDir);
        foreach (var x in Arr(c, "include")) include.Add(new Regex(x.GetString()!, RegexOptions.IgnoreCase));
        foreach (var x in Arr(c, "exclude")) exclude.Add(new Regex(x.GetString()!, RegexOptions.IgnoreCase));
        foreach (var x in Arr(c, "unwrapGenerics")) unwrap.Add(x.GetString()!);
        var li = Str(c, "lambdaDepsInvocation");
        if (li != null) lambdaInvocation = new Regex(li);
        if (c.TryGetProperty("dispatchMethods", out var dm))
            dispatchMethods = dm.ValueKind == JsonValueKind.String && dm.GetString() is { Length: > 0 } dms ? new Regex(dms) : null;
        var hm = Str(c, "handlerMethods");
        if (!string.IsNullOrWhiteSpace(hm)) handlerMethods = new Regex(hm);
        foreach (var m in Arr(c, "modules"))
        {
            var id = Str(m, "id")!;
            modules.Add((id, Str(m, "name", id)!));
            if (Bool(m, "shared")) sharedModules.Add(id);
        }
        foreach (var r in Arr(c, "moduleRules"))
            moduleRules.Add(new ModuleRule
            {
                Module = Str(r, "module", "unassigned")!,
                Project = Str(r, "project"),
                Path = Str(r, "path"),
                Name = Str(r, "name"),
                Namespace = Str(r, "namespace")
            });
        foreach (var r in Arr(c, "entryPoints"))
            entryRules.Add(new EntryRule
            {
                Kind = Str(r, "kind", "entry")!,
                Name = Str(r, "name"),
                Project = Str(r, "project"),
                BaseList = Str(r, "baseList"),
                Contains = Str(r, "contains"),
                Methods = Str(r, "methods", ".*")!,
                Granularity = Str(r, "granularity", "method")!,
                NonPublic = Bool(r, "nonPublic")
            });
        foreach (var r in Arr(c, "counters"))
            counters.Add(new CounterRule
            {
                Label = Str(r, "label", "")!,
                TypeName = Str(r, "typeName"),
                TextMatches = Str(r, "textMatches"),
                DependsOn = Str(r, "dependsOn"),
                IncludeInterfaces = Bool(r, "includeInterfaces")
            });
    }

    static bool Match(string? pattern, string? value)
        => pattern == null || (value != null && Regex.IsMatch(value, pattern));

    string RelPath(string fullPath)
        => Path.GetRelativePath(root, fullPath).Replace('\\', '/');

    bool IsIncludedPath(string fullPath)
    {
        if (string.IsNullOrEmpty(fullPath)) return false;
        var rel = RelPath(fullPath);
        if (rel == ".." || rel.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(rel)) return false;
        if (Regex.IsMatch(rel, "(^|/)(bin|obj|node_modules)/", RegexOptions.IgnoreCase)) return false;
        if (include.Count > 0 && !include.Any(r => r.IsMatch(rel))) return false;
        if (exclude.Any(r => r.IsMatch(rel))) return false;
        return true;
    }

    // ---------- MSBuildWorkspace loading ----------

    List<string> DiscoverProjects()
    {
        var allCsprojs = Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
            .Where(p => !Regex.IsMatch(RelPath(p), "(^|/)(bin|obj|node_modules)/", RegexOptions.IgnoreCase))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var selected = new List<string>();
        foreach (var csproj in allCsprojs)
        {
            var dir = Path.GetDirectoryName(csproj)!;
            var hasIncludedCs = Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
                .Any(IsIncludedPath);
            if (hasIncludedCs) selected.Add(csproj);
        }
        return selected;
    }

    static (int ExitCode, string Output) RunDotnet(params string[] arguments)
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var a in arguments) psi.ArgumentList.Add(a);
        using var proc = Process.Start(psi)!;
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        proc.WaitForExit();
        return (proc.ExitCode, (stdout.Result + "\n" + stderr.Result).Trim());
    }

    // The NuGet global packages folder, used as the only package source for an offline restore.
    static string? GlobalPackagesFolder()
    {
        var env = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env)) return env;
        var (code, output) = RunDotnet("nuget", "locals", "global-packages", "--list");
        if (code == 0)
        {
            var m = Regex.Match(output, @"global-packages:\s*(.+)$", RegexOptions.Multiline);
            if (m.Success && Directory.Exists(m.Groups[1].Value.Trim())) return m.Groups[1].Value.Trim();
        }
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        return Directory.Exists(home) ? home : null;
    }

    // Projects without obj/project.assets.json cannot be compiled. By default they are restored from the local
    // NuGet cache only, so nothing goes over the network; with --restore, from the configured package sources.
    void EnsureRestored(List<string> csprojs)
    {
        var needRestore = csprojs
            .Where(p => !File.Exists(Path.Combine(Path.GetDirectoryName(p)!, "obj", "project.assets.json")))
            .ToList();
        if (needRestore.Count == 0) return;

        string? cache = onlineRestore ? null : GlobalPackagesFolder();
        foreach (var csproj in needRestore)
        {
            // an earlier restore may have restored this one as a project reference
            if (File.Exists(Path.Combine(Path.GetDirectoryName(csproj)!, "obj", "project.assets.json"))) continue;
            var name = Path.GetFileName(csproj);
            if (!onlineRestore && cache == null)
            {
                Warn($"{name} is not restored and no local NuGet cache was found. Run `dotnet restore` or pass -Restore.");
                continue;
            }
            Console.Error.WriteLine(onlineRestore ? $"Restoring {name}..." : $"Restoring {name} from the local NuGet cache (offline)...");
            var args = new List<string> { "restore", csproj, "--nologo", "-v", "quiet" };
            if (!onlineRestore) args.AddRange(new[] { "--source", cache! });
            var (code, output) = RunDotnet(args.ToArray());
            if (code != 0)
            {
                var first = output.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)) ?? output;
                Warn(onlineRestore
                    ? $"restore failed for {name}: {first}"
                    : $"offline restore failed for {name} (packages missing from the local NuGet cache?): {first} Run `dotnet restore` yourself or pass -Restore to allow network access.");
            }
        }
    }

    void Warn(string message)
    {
        Console.Error.WriteLine("Warning: " + message);
        workspaceWarnings.Add(message);
    }

    async Task LoadWorkspaceAsync()
    {
        var props = new Dictionary<string, string>
        {
            ["AlwaysCompileMarkupFilesInSeparateDomain"] = "false",
            ["CheckForSystemRuntimeDependency"] = "true"
        };
        var ws = MSBuildWorkspace.Create(props);
        ws.RegisterWorkspaceFailedHandler(e =>
        {
            if (e.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
                workspaceWarnings.Add(e.Diagnostic.Message);
        });

        var selectedCsprojs = DiscoverProjects();
        var selectedSet = new HashSet<string>(selectedCsprojs.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);

        if (solutionPath != null && File.Exists(solutionPath))
        {
            EnsureRestored(selectedCsprojs);
            var sln = await ws.OpenSolutionAsync(solutionPath);
            AddUniqueProjects(sln.Projects, selectedSet);
        }
        else
        {
            if (solutionPath != null)
                Warn($"Solution file not found: {solutionPath}. Loading discovered .csproj files instead.");
            if (selectedCsprojs.Count == 0)
                throw new InvalidOperationException($"No C# projects matching include/exclude rules were found under {root}");

            EnsureRestored(selectedCsprojs);
            foreach (var csproj in selectedCsprojs)
            {
                var full = Path.GetFullPath(csproj);
                if (ws.CurrentSolution.Projects.Any(p => string.Equals(p.FilePath, full, StringComparison.OrdinalIgnoreCase)))
                    continue;
                await ws.OpenProjectAsync(full);
            }
            AddUniqueProjects(ws.CurrentSolution.Projects, selectedSet);
        }

        foreach (var proj in loadedProjects)
        {
            var comp = await proj.GetCompilationAsync();
            if (comp == null) continue;
            compilations[proj.Id] = comp;

            // Code that does not compile still gets analysed, but unresolved symbols drop out of the call trees,
            // dependencies and metrics: report it so the numbers are not taken as exact.
            // Warnings promoted by TreatWarningsAsErrors (nullable warnings, say) do not stop symbols from resolving.
            var errors = comp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && !d.IsWarningAsError).ToList();
            if (errors.Count > 0)
            {
                projectDiagnostics.Add(new ProjectDiagnostics
                {
                    Project = Path.GetFileNameWithoutExtension(proj.FilePath!),
                    Errors = errors.Count,
                    Samples = errors.Take(5).Select(d =>
                    {
                        var span = d.Location.GetLineSpan();
                        var where = d.Location.IsInSource ? $"{RelPath(span.Path)}:{span.StartLinePosition.Line + 1}: " : "";
                        return $"{where}{d.Id} {d.GetMessage()}";
                    }).ToList()
                });
            }
            foreach (var tree in comp.SyntaxTrees)
            {
                if (!string.IsNullOrEmpty(tree.FilePath) && IsIncludedPath(tree.FilePath))
                    semanticModels[tree] = comp.GetSemanticModel(tree);
            }
        }
    }

    void AddUniqueProjects(IEnumerable<Project> projects, HashSet<string> selectedSet)
    {
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var proj in projects.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrEmpty(proj.FilePath)) continue;
            var full = Path.GetFullPath(proj.FilePath);
            if (!selectedSet.Contains(full)) continue;
            if (!seenPaths.Add(full)) continue; // deduplicate multi-targeted TFMs
            loadedProjects.Add(proj);
        }
    }

    // ---------- Exact Visual Studio Code Metrics ----------

    static string FullMetaName(INamedTypeSymbol t)
    {
        var ns = t.ContainingNamespace?.IsGlobalNamespace == false ? t.ContainingNamespace.ToDisplayString() : "";
        var outer = new Stack<string>();
        var cur = t.ContainingType;
        while (cur != null)
        {
            outer.Push(cur.MetadataName);
            cur = cur.ContainingType;
        }
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(ns)) parts.Add(ns);
        parts.AddRange(outer);
        parts.Add(t.MetadataName);
        return string.Join(".", parts);
    }

    static string TypeKindOf(INamedTypeSymbol t)
    {
        if (t.TypeKind == TypeKind.Interface) return "interface";
        if (t.TypeKind == TypeKind.Enum) return "enum";
        if (t.TypeKind == TypeKind.Struct) return "struct";
        if (t.IsRecord) return "record";
        return "class";
    }

    static bool IsDbContextSymbol(INamedTypeSymbol t)
    {
        var cur = t.BaseType;
        while (cur != null)
        {
            if (cur.Name is "DbContext" or "IdentityDbContext") return true;
            cur = cur.BaseType;
        }
        return false;
    }

    async Task ComputeMetricsAsync()
    {
        foreach (var proj in loadedProjects)
        {
            if (!compilations.TryGetValue(proj.Id, out var comp)) continue;
            var projName = Path.GetFileNameWithoutExtension(proj.FilePath!);

            var asmData = await CodeAnalysisMetricData.ComputeAsync(
                comp.Assembly,
                new CodeMetricsAnalysisContext(comp, CancellationToken.None));

            var hasExcluded = proj.Documents.Any(d =>
                !string.IsNullOrEmpty(d.FilePath)
                && !Regex.IsMatch(RelPath(d.FilePath), "(^|/)(bin|obj|node_modules)/", RegexOptions.IgnoreCase)
                && !IsIncludedPath(d.FilePath));

            // Initialize file nodes for all included source files in this project
            foreach (var doc in proj.Documents)
            {
                if (string.IsNullOrEmpty(doc.FilePath) || !IsIncludedPath(doc.FilePath)) continue;
                var rel = RelPath(doc.FilePath);
                if (!fileMetrics.ContainsKey(rel))
                {
                    var text = await doc.GetTextAsync();
                    fileMetrics[rel] = new FileMetricNode
                    {
                        Path = rel,
                        Project = projName,
                        SourceLines = text.Lines.Count,
                        Chars = text.Length
                    };
                }
            }

            foreach (var nsChild in asmData.Children)
                WalkMetricNode(nsChild, projName);

            if (!hasExcluded)
            {
                assemblyMetrics.Add(new AssemblyMetricNode
                {
                    Project = projName,
                    Mi = asmData.MaintainabilityIndex,
                    Cc = asmData.CyclomaticComplexity,
                    Coupling = asmData.CoupledNamedTypes.Count,
                    Dit = asmData.DepthOfInheritance ?? 0,
                    SourceLines = asmData.SourceLines,
                    ExecutableLines = asmData.ExecutableLines
                });
            }
            else
            {
                var pTypes = types.Values.Where(t => t.Project == projName).ToList();
                assemblyMetrics.Add(new AssemblyMetricNode
                {
                    Project = projName,
                    Approximate = true,
                    Mi = pTypes.Count > 0 ? (int)Math.Round(pTypes.Average(t => t.Mi)) : 100,
                    Cc = pTypes.Sum(t => t.Cc),
                    Coupling = pTypes.SelectMany(t => t.CoupledTypeNames).Distinct(StringComparer.Ordinal).Count(),
                    Dit = pTypes.Count > 0 ? pTypes.Max(t => t.Dit) : 0,
                    SourceLines = pTypes.Sum(t => t.SourceLines),
                    ExecutableLines = pTypes.Sum(t => t.ExecutableLines)
                });
            }
        }
    }

    void WalkMetricNode(CodeAnalysisMetricData node, string projName)
    {
        if (node.Symbol is INamespaceSymbol)
        {
            foreach (var ch in node.Children) WalkMetricNode(ch, projName);
            return;
        }

        if (node.Symbol is INamedTypeSymbol namedType)
        {
            if (namedType.IsImplicitlyDeclared) return;

            var sourceFiles = namedType.Locations
                .Where(l => l.IsInSource && l.SourceTree != null && IsIncludedPath(l.SourceTree.FilePath))
                .Select(l => RelPath(l.SourceTree!.FilePath))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (sourceFiles.Count == 0) return;

            var id = FullMetaName(namedType);
            if (!types.TryGetValue(id, out var tn))
            {
                var ns = namedType.ContainingNamespace?.IsGlobalNamespace == false
                    ? namedType.ContainingNamespace.ToDisplayString()
                    : "";
                tn = new TypeNode
                {
                    Id = id,
                    Name = namedType.Name,
                    Namespace = ns,
                    Kind = TypeKindOf(namedType),
                    Project = projName,
                    IsPublic = namedType.DeclaredAccessibility == Accessibility.Public,
                    IsStatic = namedType.IsStatic,
                    IsAbstract = namedType.IsAbstract,
                    IsDbContext = IsDbContextSymbol(namedType),
                    Symbol = namedType,
                    Mi = node.MaintainabilityIndex,
                    Cc = node.CyclomaticComplexity,
                    Coupling = node.CoupledNamedTypes.Count,
                    Dit = node.DepthOfInheritance ?? 0,
                    SourceLines = node.SourceLines,
                    ExecutableLines = node.ExecutableLines
                };
                (tn.Chars, tn.Lines) = DeclSize(namedType.DeclaringSyntaxReferences);
                foreach (var ct in node.CoupledNamedTypes)
                    tn.CoupledTypeNames.Add(FullMetaName(ct));
                foreach (var f in sourceFiles)
                {
                    tn.Files.Add(f);
                    if (fileMetrics.TryGetValue(f, out var fm))
                        fm.TypeCount++;
                }
                types[id] = tn;
                bySymbol[namedType] = tn;
            }

            foreach (var ch in node.Children)
            {
                if (ch.Symbol is INamedTypeSymbol)
                {
                    WalkMetricNode(ch, projName);
                }
                else if (ch.Symbol is IMethodSymbol ms)
                {
                    AddMethodMetric(ch, ms, tn, projName);
                }
                else if (ch.Symbol is IPropertySymbol prop)
                {
                    // Properties with logic (executable lines > 0 or CC > 1) are tracked like VS Code Metrics
                    if (ch.ExecutableLines > 0 || ch.CyclomaticComplexity > 1)
                        AddPropertyMetric(ch, prop, tn, projName);
                }
            }
        }
    }

    void AddMethodMetric(CodeAnalysisMetricData ch, IMethodSymbol ms, TypeNode tn, string projName)
    {
        if (ms.IsImplicitlyDeclared) return;
        if (ms.MethodKind is MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove) return;

        var loc = ms.Locations.FirstOrDefault(l => l.IsInSource && l.SourceTree != null && IsIncludedPath(l.SourceTree.FilePath));
        if (loc == null) return;

        var file = RelPath(loc.SourceTree!.FilePath);
        var line = loc.GetLineSpan().StartLinePosition.Line + 1;
        var isCtor = ms.MethodKind is MethodKind.Constructor or MethodKind.StaticConstructor;
        var name = isCtor ? tn.Name : ms.Name;
        var sig = ms.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        var groupKey = tn.Id + "::" + name;
        var uniqueId = $"{groupKey}@{line}";

        var mm = new MethodMetricNode
        {
            Id = uniqueId,
            Key = groupKey,
            TypeId = tn.Id,
            TypeName = tn.Name,
            Name = name,
            Signature = sig,
            Kind = isCtor ? "ctor" : "method",
            Project = projName,
            File = file,
            Line = line,
            IsPublic = ms.DeclaredAccessibility == Accessibility.Public,
            IsStatic = ms.IsStatic,
            Mi = ch.MaintainabilityIndex,
            Cc = ch.CyclomaticComplexity,
            Coupling = ch.CoupledNamedTypes.Count,
            SourceLines = ch.SourceLines,
            ExecutableLines = ch.ExecutableLines,
            MethodSymbol = ms
        };
        (mm.Chars, mm.Lines) = DeclSize(ms.DeclaringSyntaxReferences, member: true);

        allMethods.Add(mm);
        methodBySymbol[ms] = mm;
        if (!methodsByGroup.TryGetValue(groupKey, out var list))
            methodsByGroup[groupKey] = list = new List<MethodMetricNode>();
        list.Add(mm);

        UpdateFileMetric(file, mm);
    }

    void AddPropertyMetric(CodeAnalysisMetricData ch, IPropertySymbol prop, TypeNode tn, string projName)
    {
        if (prop.IsImplicitlyDeclared) return;
        var loc = prop.Locations.FirstOrDefault(l => l.IsInSource && l.SourceTree != null && IsIncludedPath(l.SourceTree.FilePath));
        if (loc == null) return;

        var file = RelPath(loc.SourceTree!.FilePath);
        var line = loc.GetLineSpan().StartLinePosition.Line + 1;
        var groupKey = tn.Id + "::" + prop.Name;

        var mm = new MethodMetricNode
        {
            Id = $"{groupKey}@{line}",
            Key = groupKey,
            TypeId = tn.Id,
            TypeName = tn.Name,
            Name = prop.Name,
            Signature = prop.Name,
            Kind = "property",
            Project = projName,
            File = file,
            Line = line,
            IsPublic = prop.DeclaredAccessibility == Accessibility.Public,
            IsStatic = prop.IsStatic,
            Mi = ch.MaintainabilityIndex,
            Cc = ch.CyclomaticComplexity,
            Coupling = ch.CoupledNamedTypes.Count,
            SourceLines = ch.SourceLines,
            ExecutableLines = ch.ExecutableLines
        };

        allMethods.Add(mm);
        UpdateFileMetric(file, mm);
    }

    // Characters and lines of the declarations in included files: attributes and body, not leading comments.
    // A primary constructor's declaration is its type, which is not the constructor's own size.
    (int Chars, int Lines) DeclSize(IEnumerable<SyntaxReference> refs, bool member = false)
    {
        int chars = 0, lines = 0;
        foreach (var r in refs)
        {
            if (!IsIncludedPath(r.SyntaxTree.FilePath)) continue;
            var node = r.GetSyntax();
            if (member && node is BaseTypeDeclarationSyntax) continue;
            var span = node.GetLocation().GetLineSpan();
            chars += node.Span.Length;
            lines += span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
        }
        return (chars, lines);
    }

    void UpdateFileMetric(string file, MethodMetricNode mm)
    {
        if (!fileMetrics.TryGetValue(file, out var fm)) return;
        fm.MethodCount++;
        fm.SumCc += mm.Cc;
        fm.ExecutableLines += mm.ExecutableLines;
        if (mm.Cc > fm.MaxCc) fm.MaxCc = mm.Cc;
        if (mm.Mi < fm.MinMi) fm.MinMi = mm.Mi;
    }

    // ---------- modules ----------

    void AssignModules()
    {
        foreach (var tn in types.Values)
        {
            foreach (var r in moduleRules)
            {
                if (Match(r.Project, tn.Project)
                    && Match(r.Name, tn.Name)
                    && Match(r.Namespace, tn.Namespace)
                    && (r.Path == null || tn.Files.Any(f => Regex.IsMatch(f, r.Path))))
                {
                    tn.Module = r.Module;
                    break;
                }
            }
        }
        foreach (var mm in allMethods)
            if (types.TryGetValue(mm.TypeId, out var tn))
                mm.Module = tn.Module;

        foreach (var fm in fileMetrics.Values)
        {
            var owner = types.Values.FirstOrDefault(t => t.Files.Contains(fm.Path));
            if (owner != null)
            {
                fm.Module = owner.Module;
            }
            else
            {
                foreach (var r in moduleRules)
                {
                    if (r.Name == null && r.Namespace == null
                        && Match(r.Project, fm.Project)
                        && Match(r.Path, fm.Path))
                    {
                        fm.Module = r.Module;
                        break;
                    }
                }
            }
        }
    }

    // ---------- semantic dependencies ----------

    TypeNode? ResolveInternalType(ITypeSymbol? sym, bool unwrapGenerics)
    {
        if (sym == null) return null;
        if (sym is IArrayTypeSymbol arr) return ResolveInternalType(arr.ElementType, unwrapGenerics);
        if (sym is INamedTypeSymbol nt)
        {
            if (nt.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T && nt.TypeArguments.Length == 1)
                return ResolveInternalType(nt.TypeArguments[0], unwrapGenerics);

            if (unwrapGenerics && nt.IsGenericType && unwrap.Contains(nt.Name) && nt.TypeArguments.Length > 0)
                return ResolveInternalType(nt.TypeArguments[^1], true);

            var orig = nt.OriginalDefinition;
            if (bySymbol.TryGetValue(orig, out var tn)) return tn;
            var id = FullMetaName(orig);
            if (types.TryGetValue(id, out var byName)) return byName;
        }
        return null;
    }

    bool IsInjectable(TypeNode t)
    {
        if (t.Kind == "interface") return true;
        if (t.Kind != "class") return false;
        if (t.IsDbContext) return true;
        return t.Symbol.GetMembers().OfType<IMethodSymbol>().Any(m => m.MethodKind == MethodKind.Ordinary && !m.IsImplicitlyDeclared);
    }

    bool IsService(TypeNode t)
    {
        if (t.Kind == "interface") return Implementations(t).Count > 0;
        return t.Kind == "class" && (t.HasCtorDeps || t.IsDbContext);
    }

    static void AddDep(TypeNode from, TypeNode to, string kind)
    {
        if (from == to || from.Deps.Any(d => d.Target == to && d.Kind == kind)) return;
        from.Deps.Add(new DepLink { Target = to, Kind = kind });
    }

    List<TypeNode> Implementations(TypeNode iface)
    {
        if (implCache.TryGetValue(iface.Id, out var cached)) return cached;
        var all = types.Values
            .Where(t => t.IsClassLike && t.Symbol.AllInterfaces.Any(i => FullMetaName(i.OriginalDefinition) == iface.Id))
            .ToList();
        var concrete = all.Where(t => !t.IsAbstract).ToList();
        var res = concrete.Count > 0 ? concrete : all;
        implCache[iface.Id] = res;
        return res;
    }

    void BuildDependencies()
    {
        // 1. Constructor dependencies (primary constructor or constructor with most parameters)
        foreach (var tn in types.Values.Where(t => t.Kind == "class"))
        {
            var ctors = tn.Symbol.InstanceConstructors
                .Where(c => !c.IsImplicitlyDeclared)
                .OrderByDescending(c => c.Parameters.Length)
                .ToList();
            var ctor = ctors.FirstOrDefault();
            if (ctor == null) continue;
            foreach (var p in ctor.Parameters)
            {
                var target = ResolveInternalType(p.Type, true);
                if (target != null && IsInjectable(target))
                    AddDep(tn, target, "ctor");
            }
        }

        // 2. Inheritance between services
        foreach (var tn in types.Values.Where(t => t.IsClassLike))
        {
            var baseSym = tn.Symbol.BaseType;
            if (baseSym == null) continue;
            var baseNode = ResolveInternalType(baseSym, false);
            if (baseNode != null && (tn.HasCtorDeps || baseNode.HasCtorDeps || baseNode.IsDbContext))
                AddDep(tn, baseNode, "inherits");
        }

        // 3. Minimal API lambda dependencies (e.g. app.MapGet("/...", (IService s) => ...))
        if (lambdaInvocation != null)
        {
            foreach (var tn in types.Values.Where(t => t.IsClassLike))
            {
                foreach (var declRef in tn.Symbol.DeclaringSyntaxReferences)
                {
                    var syntax = declRef.GetSyntax();
                    if (!semanticModels.TryGetValue(syntax.SyntaxTree, out var sm)) continue;
                    foreach (var inv in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
                    {
                        var invName = InvokedName(inv);
                        if (invName == null || !lambdaInvocation.IsMatch(invName)) continue;
                        foreach (var lambda in inv.ArgumentList.Arguments.Select(a => a.Expression).OfType<ParenthesizedLambdaExpressionSyntax>())
                        {
                            foreach (var p in lambda.ParameterList.Parameters.Where(p => p.Type != null))
                            {
                                var ti = sm.GetTypeInfo(p.Type!).Type;
                                var target = ResolveInternalType(ti, true);
                                if (target != null && IsService(target))
                                    AddDep(tn, target, "lambda");
                            }
                        }
                    }
                }
            }
        }
    }

    void BuildEdges()
    {
        foreach (var tn in types.Values)
        {
            var list = new List<DepEdge>();
            foreach (var d in tn.Deps)
            {
                if (d.Target.Kind == "interface")
                {
                    var impls = Implementations(d.Target);
                    if (impls.Count == 0)
                        list.Add(new DepEdge { From = tn, To = d.Target, Kind = d.Kind });
                    foreach (var impl in impls)
                        if (impl != tn)
                            list.Add(new DepEdge { From = tn, To = impl, Via = d.Target, Kind = d.Kind });
                }
                else
                {
                    list.Add(new DepEdge { From = tn, To = d.Target, Kind = d.Kind });
                }
            }
            outEdges[tn] = list;
            edges.AddRange(list);
            foreach (var e in list.Where(e => e.Kind != "inherits")) injected.Add(e.To);
        }
    }

    static string? InvokedName(InvocationExpressionSyntax inv) => inv.Expression switch
    {
        MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
        MemberBindingExpressionSyntax mb => mb.Name.Identifier.Text,
        SimpleNameSyntax sn => sn.Identifier.Text,
        _ => null
    };

    // ---------- Tarjan SCC cycle detection ----------

    static List<List<string>> FindCycles(Dictionary<string, HashSet<string>> adj)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var low = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var cycles = new List<List<string>>();

        void Strong(string v)
        {
            index[v] = low[v] = index.Count;
            stack.Push(v);
            onStack.Add(v);
            if (adj.TryGetValue(v, out var next))
            {
                foreach (var u in next)
                {
                    if (!index.ContainsKey(u))
                    {
                        Strong(u);
                        low[v] = Math.Min(low[v], low[u]);
                    }
                    else if (onStack.Contains(u))
                    {
                        low[v] = Math.Min(low[v], index[u]);
                    }
                }
            }
            if (low[v] != index[v]) return;
            var comp = new List<string>();
            string x;
            do
            {
                x = stack.Pop();
                onStack.Remove(x);
                comp.Add(x);
            } while (x != v);

            if (comp.Count >= 2)
            {
                comp.Sort(StringComparer.Ordinal);
                cycles.Add(comp);
            }
        }

        foreach (var k in adj.Keys.OrderBy(x => x, StringComparer.Ordinal))
            if (!index.ContainsKey(k)) Strong(k);

        return cycles;
    }

    // ---------- exact semantic entry point call trees ----------

    sealed class CallWalk
    {
        public HashSet<string> Groups = new(StringComparer.Ordinal);
        public List<string[]> Calls = new();
        public HashSet<TypeNode> Owners = new();
        public HashSet<TypeNode> Ifaces = new();
        public HashSet<TypeNode> Db = new();
        public HashSet<TypeNode> Refs = new();
        public HashSet<MethodMetricNode> VisitedMethods = new();
        public HashSet<TypeNode> Handlers = new();   // handler classes reached through a message bus
        public int Dispatches;
    }

    Dictionary<TypeNode, List<MethodMetricNode>> HandlersByMessage()
    {
        if (handlersByMessage != null) return handlersByMessage;
        handlersByMessage = new();
        foreach (var mm in allMethods)
        {
            if (mm.Kind != "method" || mm.IsStatic || mm.MethodSymbol is not { Parameters.Length: > 0 } ms || !handlerMethods.IsMatch(mm.Name)) continue;
            if (!types.TryGetValue(mm.TypeId, out var owner) || !owner.IsClassLike || owner.IsAbstract) continue;
            var msg = ResolveInternalType(ms.Parameters[0].Type, false);
            if (msg == null || msg == owner || msg.Kind == "interface" && msg.Id == owner.Id) continue;
            if (!handlersByMessage.TryGetValue(msg, out var list)) handlersByMessage[msg] = list = new();
            if (!list.Contains(mm)) list.Add(mm);
        }
        return handlersByMessage;
    }

    // The handlers a bus call reaches: those of each argument's type (and its base types and interfaces).
    List<MethodMetricNode> DispatchTargets(InvocationExpressionSyntax inv, SemanticModel sm)
    {
        var res = new List<MethodMetricNode>();
        var map = HandlersByMessage();
        foreach (var arg in inv.ArgumentList.Arguments)
        {
            if (sm.GetTypeInfo(arg.Expression).Type is not INamedTypeSymbol at) continue;
            foreach (var t in new[] { at }.Concat(at.AllInterfaces).Concat(Bases(at)))
                if (ResolveInternalType(t, false) is { } tn && map.TryGetValue(tn, out var hs))
                    foreach (var h in hs) if (!res.Contains(h)) res.Add(h);
            if (res.Count > 0) break;
        }
        return res;

        static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol t) { for (var b = t.BaseType; b != null; b = b.BaseType) yield return b; }
    }

    // Data types a method needs to be understood (DTOs, entities, records, enums): every codebase type it names or
    // gets values of, through locals, parameters, fields, properties, return values and generic arguments.
    // Services are left out: they are reached through calls. So are interfaces, static helpers and DbContexts.
    void CollectRefs(SyntaxNode syntax, SemanticModel sm, CallWalk w)
    {
        foreach (var sn in syntax.DescendantNodes().OfType<SimpleNameSyntax>())
        {
            var sym = sm.GetSymbolInfo(sn).Symbol;
            ITypeSymbol? t = sym switch
            {
                ITypeSymbol ts => ts,
                ILocalSymbol l => l.Type,
                IParameterSymbol p => p.Type,
                IFieldSymbol f => f.Type,
                IPropertySymbol pr => pr.Type,
                IMethodSymbol m when m.MethodKind != MethodKind.Constructor => m.ReturnType,
                _ => null
            };
            AddRefType(t, w, 0);
        }
    }

    void AddRefType(ITypeSymbol? t, CallWalk w, int depth)
    {
        if (t == null || depth > 4) return;
        if (t is IArrayTypeSymbol arr) { AddRefType(arr.ElementType, w, depth + 1); return; }
        if (t is not INamedTypeSymbol nt) return;
        foreach (var arg in nt.TypeArguments) AddRefType(arg, w, depth + 1);
        if (!bySymbol.TryGetValue(nt.OriginalDefinition, out var tn) && !types.TryGetValue(FullMetaName(nt.OriginalDefinition), out tn)) return;
        if (tn.IsDbContext) { w.Db.Add(tn); return; }
        if (tn.Kind == "interface" || tn.IsStatic) return;
        if (tn.Kind == "class" && (tn.HasCtorDeps || injected.Contains(tn))) return;
        w.Refs.Add(tn);
    }

    // Classes reachable from a class through its dependencies (constructor, endpoint lambda, inheritance),
    // with the interfaces crossed on the way.
    HashSet<TypeNode> Closure(TypeNode start, HashSet<TypeNode> ifaces)
    {
        var seen = new HashSet<TypeNode> { start };
        var queue = new Queue<TypeNode>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var t = queue.Dequeue();
            if (!outEdges.TryGetValue(t, out var list)) continue;
            foreach (var e in list)
            {
                if (e.Via != null) ifaces.Add(e.Via);
                if (seen.Add(e.To)) queue.Enqueue(e.To);
            }
        }
        return seen;
    }

    long FilesChars(IEnumerable<string> paths) => paths.Distinct(StringComparer.OrdinalIgnoreCase).Sum(p => fileMetrics.TryGetValue(p, out var f) ? (long)f.Chars : 0);
    long FilesLines(IEnumerable<string> paths) => paths.Distinct(StringComparer.OrdinalIgnoreCase).Sum(p => fileMetrics.TryGetValue(p, out var f) ? f.SourceLines : 0);

    MethodMetricNode? ResolveMethodMetric(IMethodSymbol sym)
    {
        var orig = sym.ReducedFrom ?? sym.OriginalDefinition;
        if (methodBySymbol.TryGetValue(orig, out var mm)) return mm;
        if (methodBySymbol.TryGetValue(sym, out var mm2)) return mm2;
        if (orig.ContainingType != null)
        {
            var key = FullMetaName(orig.ContainingType.OriginalDefinition) + "::" + orig.Name;
            if (methodsByGroup.TryGetValue(key, out var list))
                return list.FirstOrDefault(m => m.MethodSymbol != null && m.MethodSymbol.Parameters.Length == orig.Parameters.Length) ?? list[0];
        }
        return null;
    }

    List<(MethodMetricNode Target, TypeNode? ViaIface)> ResolveCallTargets(InvocationExpressionSyntax inv, SemanticModel sm, CallWalk w)
    {
        var result = new List<(MethodMetricNode, TypeNode?)>();
        var info = sm.GetSymbolInfo(inv);
        var candidateSyms = info.Symbol is IMethodSymbol single
            ? new[] { single }
            : info.CandidateSymbols.OfType<IMethodSymbol>().ToArray();

        foreach (var raw in candidateSyms)
        {
            var m = raw.ReducedFrom ?? raw.OriginalDefinition;
            var ct = m.ContainingType?.OriginalDefinition;
            if (ct == null) continue;

            var ctNode = ResolveInternalType(ct, false);
            if (ctNode != null && ctNode.IsDbContext)
            {
                w.Db.Add(ctNode);
                continue;
            }

            if (ctNode != null && ctNode.Kind == "interface")
            {
                foreach (var impl in Implementations(ctNode))
                {
                    IMethodSymbol? implMethod = impl.Symbol.FindImplementationForInterfaceMember(m) as IMethodSymbol;
                    MethodMetricNode? mm = implMethod != null ? ResolveMethodMetric(implMethod) : null;
                    if (mm == null)
                    {
                        var key = impl.Id + "::" + m.Name;
                        if (methodsByGroup.TryGetValue(key, out var grp)) mm = grp[0];
                    }
                    if (mm != null) result.Add((mm, ctNode));
                }
            }
            else
            {
                var mm = ResolveMethodMetric(m);
                if (mm != null) result.Add((mm, null));
            }
        }
        return result;
    }

    void VisitMethod(MethodMetricNode mm, CallWalk w)
    {
        if (!w.VisitedMethods.Add(mm)) return;
        w.Groups.Add(mm.Key);
        if (types.TryGetValue(mm.TypeId, out var owner))
            w.Owners.Add(owner);

        if (mm.MethodSymbol == null) return;
        foreach (var declRef in mm.MethodSymbol.DeclaringSyntaxReferences)
        {
            var syntax = declRef.GetSyntax();
            if (!semanticModels.TryGetValue(syntax.SyntaxTree, out var sm)) continue;

            // Detect DbContext usage via member access (e.g. db.Orders.Add(...) or db.ChangeTracker.Clear())
            foreach (var id in syntax.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                var ti = sm.GetTypeInfo(id).Type;
                var tn = ResolveInternalType(ti, false);
                if (tn != null && tn.IsDbContext) w.Db.Add(tn);
            }
            CollectRefs(syntax, sm, w);

            foreach (var inv in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var targets = ResolveCallTargets(inv, sm, w);
                if (targets.Count == 0 && dispatchMethods != null && InvokedName(inv) is { } nm && dispatchMethods.IsMatch(nm))
                {
                    foreach (var h in DispatchTargets(inv, sm))
                    {
                        if (types.TryGetValue(h.TypeId, out var ht)) w.Handlers.Add(ht);
                        w.Dispatches++;
                        targets.Add((h, null));
                    }
                }
                foreach (var (target, via) in targets)
                {
                    if (via != null) w.Ifaces.Add(via);
                    if (target.Key != mm.Key)
                        w.Calls.Add(new[] { mm.Key, target.Key });
                    VisitMethod(target, w);
                }
            }
        }
    }

    static int CallDepth(CallWalk w, IEnumerable<string> roots)
    {
        var next = w.Groups.ToDictionary(k => k, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var c in w.Calls)
            if (next.TryGetValue(c[0], out var set)) set.Add(c[1]);

        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var low = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var comp = new Dictionary<string, int>(StringComparer.Ordinal);
        var compSize = new List<int>();

        void Strong(string v)
        {
            index[v] = low[v] = index.Count;
            stack.Push(v);
            onStack.Add(v);
            foreach (var u in next[v])
            {
                if (!index.ContainsKey(u)) { Strong(u); low[v] = Math.Min(low[v], low[u]); }
                else if (onStack.Contains(u)) low[v] = Math.Min(low[v], index[u]);
            }
            if (low[v] != index[v]) return;
            int id = compSize.Count, size = 0;
            string x;
            do { x = stack.Pop(); onStack.Remove(x); comp[x] = id; size++; } while (x != v);
            compSize.Add(size);
        }

        foreach (var k in next.Keys) if (!index.ContainsKey(k)) Strong(k);

        var compNext = new Dictionary<int, HashSet<int>>();
        foreach (var kv in next)
            foreach (var u in kv.Value)
            {
                int a = comp[kv.Key], b = comp[u];
                if (a == b) continue;
                if (!compNext.TryGetValue(a, out var s)) compNext[a] = s = new HashSet<int>();
                s.Add(b);
            }

        var longest = new Dictionary<int, int>();
        int Chain(int c)
        {
            if (longest.TryGetValue(c, out var r)) return r;
            r = 0;
            if (compNext.TryGetValue(c, out var s))
                foreach (var b in s) r = Math.Max(r, Chain(b));
            return longest[c] = r + compSize[c];
        }

        return roots.Where(next.ContainsKey).Select(k => Chain(comp[k])).DefaultIfEmpty(0).Max();
    }

    List<object> BuildEntries()
    {
        var result = new List<object>();
        foreach (var tn in types.Values.Where(t => t.IsClassLike && !t.IsAbstract).OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            var declTexts = tn.Symbol.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).ToList();
            var rule = entryRules.FirstOrDefault(r =>
                Match(r.Name, tn.Name)
                && Match(r.Project, tn.Project)
                && (r.BaseList == null || declTexts.OfType<BaseTypeDeclarationSyntax>().Any(d => d.BaseList != null && Regex.IsMatch(d.BaseList.ToString(), r.BaseList)))
                && (r.Contains == null || declTexts.Any(d => Regex.IsMatch(d.ToString(), r.Contains))));
            if (rule == null) continue;

            var classMethods = allMethods
                .Where(m => m.TypeId == tn.Id && m.Kind == "method")
                .Where(m => Regex.IsMatch(m.Name, rule.Methods))
                .Where(m => (tn.IsStatic || !m.IsStatic) && (rule.NonPublic || m.IsPublic))
                .OrderBy(m => m.Name, StringComparer.Ordinal)
                .ToList();
            if (classMethods.Count == 0) continue;

            entryTypes.Add(tn);

            if (rule.Granularity == "class")
            {
                result.Add(BuildEntryResult(tn.Name, rule.Kind, tn, null, classMethods));
            }
            else
            {
                foreach (var grp in classMethods.GroupBy(m => m.Name).OrderBy(g => g.Key, StringComparer.Ordinal))
                    result.Add(BuildEntryResult(tn.Name + "." + grp.Key, rule.Kind, tn, grp.Key, grp.ToList()));
            }
        }
        return result;
    }

    object BuildEntryResult(string id, string kind, TypeNode tn, string? methodName, List<MethodMetricNode> rootMethods)
    {
        var w = new CallWalk();
        foreach (var rm in rootMethods) VisitMethod(rm, w);
        var rootKeys = rootMethods.Select(m => m.Key).Distinct(StringComparer.Ordinal).ToList();
        int depth = CallDepth(w, rootKeys);

        int totalCc = w.VisitedMethods.Sum(m => m.Cc);
        int maxCc = w.VisitedMethods.Count > 0 ? w.VisitedMethods.Max(m => m.Cc) : 0;
        int minMi = w.VisitedMethods.Count > 0 ? w.VisitedMethods.Min(m => m.Mi) : 100;
        long srcLines = w.VisitedMethods.Sum(m => m.SourceLines);
        long execLines = w.VisitedMethods.Sum(m => m.ExecutableLines);

        // Context cost.
        // Needed: the methods the entry point runs, plus the data types they use.
        var refs = w.Refs.Where(r => !w.Owners.Contains(r)).ToList();
        long neededChars = w.VisitedMethods.Sum(m => (long)m.Chars) + refs.Sum(r => (long)r.Chars);
        long neededLines = w.VisitedMethods.Sum(m => (long)m.Lines) + refs.Sum(r => (long)r.Lines);
        // Opened: the whole files of the classes on the call path, the interfaces crossed and the types used.
        var openedFiles = w.Owners.SelectMany(o => o.Files)
            .Concat(w.Ifaces.SelectMany(i => i.Files))
            .Concat(refs.SelectMany(r => r.Files))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();
        // Reachable: the whole files of everything wired in through dependencies from the entry point's class.
        var reachIfaces = new HashSet<TypeNode>();
        var closure = Closure(tn, reachIfaces);
        foreach (var h in w.Handlers) closure.UnionWith(Closure(h, reachIfaces));
        var reachFiles = closure.SelectMany(t => t.Files).Concat(reachIfaces.SelectMany(i => i.Files))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var t in closure)
            reachEntries[t] = reachEntries.GetValueOrDefault(t) + 1;

        return new
        {
            id,
            kind,
            type = tn.Id,
            method = methodName,
            module = tn.Module,
            depth,
            methods = w.Groups.Count,
            classes = w.Owners.Count,
            totalCc,
            maxCc,
            minMi,
            sourceLines = srcLines,
            executableLines = execLines,
            interfaces = w.Ifaces.Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList(),
            modules = w.Owners.Select(o => o.Module).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList(),
            dispatches = w.Dispatches,
            dbContexts = w.Db.Select(d => d.Name).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList(),
            needed = new { lines = neededLines, tokens = Tok(neededChars) },
            opened = new { lines = FilesLines(openedFiles), tokens = Tok(FilesChars(openedFiles)), files = openedFiles },
            reachable = new
            {
                lines = FilesLines(reachFiles),
                tokens = Tok(FilesChars(reachFiles)),
                files = reachFiles.Count,
                types = closure.Count,
                modules = closure.Select(t => t.Module).Distinct(StringComparer.Ordinal).Count()
            },
            refs = refs.Select(r => r.Id).OrderBy(x => x, StringComparer.Ordinal).ToList(),
            roots = rootKeys,
            calls = w.Calls.Select(c => c[0] + "|" + c[1]).Distinct(StringComparer.Ordinal).ToList()
        };
    }

    // ---------- JSON output ----------

    string BuildJson()
    {
        var entries = BuildEntries();

        // Class dependency graph
        var serviceEdges = edges.Where(e => e.Kind != "inherits").ToList();
        var depNodes = new HashSet<TypeNode>(edges.Select(e => e.From).Concat(edges.Select(e => e.To)));
        var fanIn = serviceEdges.GroupBy(e => e.To).ToDictionary(g => g.Key, g => g.Select(e => e.From).Distinct().Count());

        // Module dependencies follow the source code, as in Robert C. Martin's metrics: a dependency through an
        // interface belongs to the interface's module, not to the module of whatever implements it. A shared module
        // that declares ITransactionParticipant does not depend on the modules whose DbContexts implement it.
        // (Code it depends on and the class graph still follow the implementations: that is the wiring at runtime.)
        var modEdges = serviceEdges.Select(e => new DepEdge { From = e.From, To = e.Via ?? e.To, Kind = e.Kind })
            .DistinctBy(e => (e.From, e.To)).ToList();

        // Module dependency matrix
        var matrix = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        foreach (var e in modEdges)
        {
            if (!matrix.TryGetValue(e.From.Module, out var row))
                matrix[e.From.Module] = row = new Dictionary<string, int>(StringComparer.Ordinal);
            row.TryGetValue(e.To.Module, out var n);
            row[e.To.Module] = n + 1;
        }

        // Cycle detection: class-level and module-level (excluding shared modules)
        var classAdj = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var e in serviceEdges)
        {
            if (!classAdj.TryGetValue(e.From.Id, out var set))
                classAdj[e.From.Id] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(e.To.Id);
        }
        var classCycles = FindCycles(classAdj);

        var modAdj = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var e in modEdges)
        {
            if (e.From.Module == e.To.Module || sharedModules.Contains(e.To.Module)) continue;
            if (!modAdj.TryGetValue(e.From.Module, out var set))
                modAdj[e.From.Module] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(e.To.Module);
        }
        var moduleCycles = FindCycles(modAdj);
        var modsInCycle = new HashSet<string>(moduleCycles.SelectMany(c => c), StringComparer.Ordinal);

        // Module metrics (exact VS rollups + Robert C. Martin Ca, Ce, Instability)
        var modNameMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var allModuleIds = new List<string>();
        var seenModIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (id, name) in modules)
        {
            modNameMap[id] = name;
            if (seenModIds.Add(id)) allModuleIds.Add(id);
        }
        foreach (var mid in types.Values.Select(t => t.Module).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
        {
            if (mid != "unassigned" && seenModIds.Add(mid))
            {
                allModuleIds.Add(mid);
                modNameMap.TryAdd(mid, mid);
            }
        }
        if (types.Values.Any(t => t.Module == "unassigned") && seenModIds.Add("unassigned"))
            allModuleIds.Add("unassigned");
        modNameMap.TryAdd("unassigned", "Unassigned");

        var moduleMetrics = new List<object>();
        foreach (var mid in allModuleIds)
        {
            var mTypes = types.Values.Where(t => t.Module == mid).ToList();
            var mMethods = allMethods.Where(m => m.Module == mid && m.Kind is "method" or "ctor").ToList();
            var caClasses = modEdges.Where(e => e.To.Module == mid && e.From.Module != mid).Select(e => e.From).Distinct().Count();
            var ceClasses = modEdges.Where(e => e.From.Module == mid && e.To.Module != mid).Select(e => e.To).Distinct().Count();
            var crossOut = modEdges.Where(e => e.From.Module == mid && e.To.Module != mid && !sharedModules.Contains(e.To.Module)).Count();
            double? instability = (caClasses + ceClasses) > 0 ? Math.Round((double)ceClasses / (caClasses + ceClasses), 2) : null;

            int avgMi = mTypes.Count > 0 ? (int)Math.Round(mTypes.Average(t => t.Mi)) : 100;
            int minMi = mMethods.Count > 0 ? mMethods.Min(m => m.Mi) : avgMi;
            int sumCc = mTypes.Sum(t => t.Cc);
            int maxMethodCc = mMethods.Count > 0 ? mMethods.Max(m => m.Cc) : 0;
            int distinctCoupling = mTypes.SelectMany(t => t.CoupledTypeNames).Distinct(StringComparer.Ordinal).Count();
            int maxDit = mTypes.Count > 0 ? mTypes.Max(t => t.Dit) : 0;
            long srcLines = mTypes.Sum(t => t.SourceLines);
            long execLines = mTypes.Sum(t => t.ExecutableLines);

            moduleMetrics.Add(new
            {
                id = mid,
                name = modNameMap.GetValueOrDefault(mid, mid),
                shared = sharedModules.Contains(mid),
                types = mTypes.Count,
                methods = mMethods.Count,
                mi = avgMi,
                minMi,
                cc = sumCc,
                maxMethodCc,
                coupling = distinctCoupling,
                dit = maxDit,
                sourceLines = srcLines,
                executableLines = execLines,
                ca = caClasses,
                ce = ceClasses,
                crossOut,
                instability,
                inCycle = modsInCycle.Contains(mid)
            });
        }

        // Counters
        var counterResults = counters.Select(c =>
        {
            var hits = types.Values
                .Where(t => (c.IncludeInterfaces || t.Kind != "interface") && Match(c.TypeName, t.Name))
                .Where(t => c.TextMatches == null || t.Symbol.DeclaringSyntaxReferences.Any(r => Regex.IsMatch(r.GetSyntax().ToString(), c.TextMatches)))
                .Where(t => c.DependsOn == null || t.Deps.Any(d => Regex.IsMatch(d.Target.Name, c.DependsOn)))
                .Select(t => t.Name)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
            return new { label = c.Label, count = hits.Count, items = hits };
        }).ToList();

        // Method group lookup for call trees
        var methodGroups = methodsByGroup.ToDictionary(
            kv => kv.Key,
            kv =>
            {
                var first = kv.Value[0];
                return new
                {
                    type = first.TypeId,
                    name = first.Name,
                    module = first.Module,
                    file = first.File,
                    line = first.Line,
                    mi = kv.Value.Min(m => m.Mi),
                    cc = kv.Value.Sum(m => m.Cc),
                    sourceLines = kv.Value.Sum(m => m.SourceLines),
                    executableLines = kv.Value.Sum(m => m.ExecutableLines)
                };
            },
            StringComparer.Ordinal);

        // Codebase summary totals
        var nonEnumTypes = types.Values.Where(t => t.Kind != "enum").ToList();
        var methodOnly = allMethods.Where(m => m.Kind is "method" or "ctor").ToList();
        int overallMi = assemblyMetrics.Count > 0 ? (int)Math.Round(assemblyMetrics.Average(a => a.Mi)) : 100;
        int totalCc = assemblyMetrics.Sum(a => a.Cc);
        int maxMethodCcAll = methodOnly.Count > 0 ? methodOnly.Max(m => m.Cc) : 0;
        int minMethodMiAll = methodOnly.Count > 0 ? methodOnly.Min(m => m.Mi) : 100;
        double avgCoupling = nonEnumTypes.Count > 0 ? Math.Round(nonEnumTypes.Average(t => t.Coupling), 1) : 0;
        int maxCoupling = nonEnumTypes.Count > 0 ? nonEnumTypes.Max(t => t.Coupling) : 0;
        int maxDitAll = nonEnumTypes.Count > 0 ? nonEnumTypes.Max(t => t.Dit) : 0;
        long totalSourceLines = assemblyMetrics.Sum(a => a.SourceLines);
        long totalExecutableLines = assemblyMetrics.Sum(a => a.ExecutableLines);

        var output = new
        {
            modules = moduleMetrics,
            assemblies = assemblyMetrics.Select(a => new
            {
                project = a.Project,
                mi = a.Mi,
                cc = a.Cc,
                coupling = a.Coupling,
                dit = a.Dit,
                sourceLines = a.SourceLines,
                executableLines = a.ExecutableLines,
                approximate = a.Approximate
            }).ToList(),
            totals = new
            {
                projects = loadedProjects.Count,
                files = fileMetrics.Count,
                lines = fileMetrics.Values.Sum(f => f.SourceLines),
                tokens = Tok(fileMetrics.Values.Sum(f => (long)f.Chars)),
                compileErrors = projectDiagnostics.Sum(d => d.Errors),
                sourceLines = totalSourceLines,
                executableLines = totalExecutableLines,
                types = types.Count,
                publicTypes = types.Values.Count(t => t.IsPublic),
                nonPublicTypes = types.Values.Count(t => !t.IsPublic),
                interfaces = types.Values.Count(t => t.Kind == "interface"),
                methods = methodOnly.Count,
                mi = overallMi,
                minMethodMi = minMethodMiAll,
                miRed = methodOnly.Count(m => m.Mi < 10),
                miYellow = methodOnly.Count(m => m.Mi >= 10 && m.Mi < 20),
                miGreen = methodOnly.Count(m => m.Mi >= 20),
                cc = totalCc,
                maxMethodCc = maxMethodCcAll,
                ccRed = methodOnly.Count(m => m.Cc > 20),
                ccYellow = methodOnly.Count(m => m.Cc >= 11 && m.Cc <= 20),
                avgCoupling,
                maxCoupling,
                couplingRed = nonEnumTypes.Count(t => t.Coupling > 30),
                couplingYellow = nonEnumTypes.Count(t => t.Coupling >= 16 && t.Coupling <= 30),
                maxDit = maxDitAll,
                ditRed = nonEnumTypes.Count(t => t.Dit >= 6),
                nodes = depNodes.Count,
                edges = serviceEdges.Count,
                crossModuleEdges = modEdges.Count(e => e.From.Module != e.To.Module && !sharedModules.Contains(e.To.Module)),
                moduleCycles = moduleCycles.Count,
                classCycles = classCycles.Count,
                unassigned = types.Values.Count(t => t.Module == "unassigned"),
                entryPoints = entries.Count
            },
            types = types.Values
                .OrderBy(t => t.Module, StringComparer.Ordinal)
                .ThenBy(t => t.Id, StringComparer.Ordinal)
                .Select(t => new
                {
                    id = t.Id,
                    name = t.Name,
                    @namespace = t.Namespace,
                    kind = t.Kind,
                    module = t.Module,
                    project = t.Project,
                    files = t.Files.OrderBy(f => f, StringComparer.Ordinal).ToList(),
                    isPublic = t.IsPublic,
                    isStatic = t.IsStatic,
                    isAbstract = t.IsAbstract,
                    isDbContext = t.IsDbContext,
                    isEntryPoint = entryTypes.Contains(t),
                    inDepGraph = depNodes.Contains(t),
                    reachEntries = reachEntries.GetValueOrDefault(t),
                    lines = t.Lines,
                    tokens = Tok(t.Chars),
                    mi = t.Mi,
                    cc = t.Cc,
                    coupling = t.Coupling,
                    dit = t.Dit,
                    sourceLines = t.SourceLines,
                    executableLines = t.ExecutableLines,
                    fanOut = outEdges.TryGetValue(t, out var oe) ? oe.Where(e => e.Kind != "inherits").Select(e => e.Via ?? e.To).Distinct().Count() : 0,
                    fanIn = fanIn.TryGetValue(t, out var fi) ? fi : 0
                }).ToList(),
            methods = allMethods
                .OrderBy(m => m.Mi)
                .ThenByDescending(m => m.Cc)
                .ThenBy(m => m.Id, StringComparer.Ordinal)
                .Select(m => new
                {
                    id = m.Id,
                    key = m.Key,
                    typeId = m.TypeId,
                    typeName = m.TypeName,
                    name = m.Name,
                    signature = m.Signature,
                    kind = m.Kind,
                    module = m.Module,
                    project = m.Project,
                    file = m.File,
                    line = m.Line,
                    mi = m.Mi,
                    cc = m.Cc,
                    coupling = m.Coupling,
                    sourceLines = m.SourceLines,
                    executableLines = m.ExecutableLines
                }).ToList(),
            methodGroups,
            files = fileMetrics.Values
                .OrderBy(f => f.Path, StringComparer.Ordinal)
                .Select(f => new
                {
                    path = f.Path,
                    project = f.Project,
                    module = f.Module,
                    sourceLines = f.SourceLines,
                    tokens = Tok(f.Chars),
                    executableLines = f.ExecutableLines,
                    sumCc = f.SumCc,
                    maxCc = f.MaxCc,
                    minMi = f.MethodCount > 0 ? f.MinMi : 100,
                    methods = f.MethodCount,
                    types = f.TypeCount
                }).ToList(),
            edges = edges.Select(e => new
            {
                from = e.From.Id,
                to = e.To.Id,
                via = e.Via?.Id,
                kind = e.Kind
            }).ToList(),
            matrix,
            cycles = new
            {
                modules = moduleCycles,
                classes = classCycles
            },
            counters = counterResults,
            entries,
            diagnostics = projectDiagnostics.Select(d => new { project = d.Project, errors = d.Errors, samples = d.Samples }).ToList(),
            warnings = workspaceWarnings.Distinct(StringComparer.Ordinal).Take(20).ToList()
        };

        return JsonSerializer.Serialize(output, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
    }
}
