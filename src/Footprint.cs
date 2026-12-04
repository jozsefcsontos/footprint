// Dependency and context-cost analysis for C# codebases that use constructor injection.
// Syntax only (no build needed): names are resolved through usings, aliases and namespaces.
// Compiled at runtime by footprint.ps1 (Add-Type, with the Roslyn that ships with PowerShell 7).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Footprint
{
    public class FileCtx
    {
        public string Path;
        public string Project;
        public int Chars;
        public int Lines;
        public List<string> Usings = new List<string>();
        public Dictionary<string, string> Aliases = new Dictionary<string, string>();
    }

    public class TypeEntry
    {
        public string FullName;      // Container.Name plus `arity
        public string PlainName;     // Container.Name
        public string Name;
        public string Container;     // namespace, or namespace plus outer types
        public string Namespace;
        public int Arity;
        public string Kind;          // class, record, struct, interface, enum
        public string Project;
        public bool IsPublic, IsStatic, IsAbstract, IsDbContext;
        public List<BaseTypeDeclarationSyntax> Decls = new List<BaseTypeDeclarationSyntax>();
        public List<FileCtx> Ctxs = new List<FileCtx>();
        public HashSet<string> Files = new HashSet<string>();
        public int Lines, Chars;
        public string Module = "unassigned";
        public List<TypeEntry> BaseClasses = new List<TypeEntry>();
        public List<TypeEntry> Interfaces = new List<TypeEntry>();
        public HashSet<TypeEntry> AllInterfaces;
        public List<Dep> Deps = new List<Dep>();
        public Dictionary<string, List<MethodRef>> Methods = new Dictionary<string, List<MethodRef>>();
        public Dictionary<string, Sym> Members = new Dictionary<string, Sym>();
        public bool IsClassLike { get { return Kind == "class" || Kind == "record" || Kind == "struct"; } }
        public bool HasCtorDeps { get { return Deps.Any(d => d.Kind == "ctor"); } }
    }

    public class Sym { public TypeSyntax Type; public FileCtx Ctx; public TypeEntry Owner; }
    public class MethodRef { public TypeEntry Owner; public MethodDeclarationSyntax Decl; public FileCtx Ctx; }
    public class Dep { public TypeEntry Target; public string Kind; }
    public class Edge { public TypeEntry From, To, Via; public string Kind; }

    public class EntryRule
    {
        public string Kind, Name, Project, BaseList, Contains, Methods = ".*", Granularity = "method";
        public bool NonPublic;
    }

    public class ModuleRule { public string Module, Project, Path, Name, Namespace; }

    public class Counter { public string Label, TypeName, TextMatches, DependsOn; public bool IncludeInterfaces; }

    public class Analyzer
    {
        string root;
        List<Regex> include = new List<Regex>(), exclude = new List<Regex>();
        HashSet<string> unwrap = new HashSet<string>();
        Regex lambdaInvocation;
        List<ModuleRule> moduleRules = new List<ModuleRule>();
        List<EntryRule> entryRules = new List<EntryRule>();
        List<Counter> counters = new List<Counter>();
        List<KeyValuePair<string, string>> modules = new List<KeyValuePair<string, string>>();
        // modules every other module may use, such as shared infrastructure: depending on them is not a crossing
        HashSet<string> sharedModules = new HashSet<string>();

        Dictionary<string, TypeEntry> types = new Dictionary<string, TypeEntry>();
        Dictionary<string, List<TypeEntry>> byName = new Dictionary<string, List<TypeEntry>>();
        Dictionary<string, FileCtx> files = new Dictionary<string, FileCtx>();
        Dictionary<string, HashSet<string>> projectGlobals = new Dictionary<string, HashSet<string>>();
        Dictionary<string, List<MethodRef>> extensions = new Dictionary<string, List<MethodRef>>();
        Dictionary<TypeEntry, List<TypeEntry>> implCache = new Dictionary<TypeEntry, List<TypeEntry>>();
        Dictionary<SyntaxNode, List<TypeEntry>> resolveCache = new Dictionary<SyntaxNode, List<TypeEntry>>();
        Dictionary<string, HashSet<string>> ambiguities = new Dictionary<string, HashSet<string>>();
        List<Edge> edges = new List<Edge>();
        Dictionary<TypeEntry, List<Edge>> outEdges = new Dictionary<TypeEntry, List<Edge>>();

        static readonly CSharpParseOptions ParseOptions = new CSharpParseOptions(LanguageVersion.Preview);

        // characters per token: footprint.ps1 picks it for the model in the config (4 when none is named)
        double charsPerToken = 4;
        long Tok(long chars) { return (long)Math.Floor(chars / charsPerToken); }

        public static string Run(string configPath, double charsPerToken)
        {
            var a = new Analyzer();
            a.charsPerToken = charsPerToken > 0 ? charsPerToken : 4;
            a.LoadConfig(File.ReadAllText(configPath), Path.GetDirectoryName(Path.GetFullPath(configPath)));
            a.Parse();
            a.ResolveTypes();
            a.AssignModules();
            a.BuildEdges();
            return a.Output();
        }

        // ---------- configuration ----------

        static string Str(JsonElement e, string name, string def = null)
        {
            JsonElement v;
            return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.String ? v.GetString() : def;
        }

        static bool Bool(JsonElement e, string name)
        {
            JsonElement v;
            return e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.True;
        }

        static IEnumerable<JsonElement> Arr(JsonElement e, string name)
        {
            JsonElement v;
            if (e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.Array)
                foreach (var x in v.EnumerateArray()) yield return x;
        }

        void LoadConfig(string json, string configDir)
        {
            var c = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement;
            root = Path.GetFullPath(Str(c, "root"), configDir);
            foreach (var x in Arr(c, "include")) include.Add(new Regex(x.GetString(), RegexOptions.IgnoreCase));
            foreach (var x in Arr(c, "exclude")) exclude.Add(new Regex(x.GetString(), RegexOptions.IgnoreCase));
            foreach (var x in Arr(c, "unwrapGenerics")) unwrap.Add(x.GetString());
            var li = Str(c, "lambdaDepsInvocation");
            if (li != null) lambdaInvocation = new Regex(li);
            foreach (var m in Arr(c, "modules"))
            {
                modules.Add(new KeyValuePair<string, string>(Str(m, "id"), Str(m, "name")));
                if (Bool(m, "shared")) sharedModules.Add(Str(m, "id"));
            }
            foreach (var r in Arr(c, "moduleRules"))
                moduleRules.Add(new ModuleRule { Module = Str(r, "module"), Project = Str(r, "project"), Path = Str(r, "path"), Name = Str(r, "name"), Namespace = Str(r, "namespace") });
            foreach (var r in Arr(c, "entryPoints"))
                entryRules.Add(new EntryRule
                {
                    Kind = Str(r, "kind"), Name = Str(r, "name"), Project = Str(r, "project"), BaseList = Str(r, "baseList"), Contains = Str(r, "contains"),
                    Methods = Str(r, "methods", ".*"), Granularity = Str(r, "granularity", "method"), NonPublic = Bool(r, "nonPublic")
                });
            foreach (var r in Arr(c, "counters"))
                counters.Add(new Counter { Label = Str(r, "label"), TypeName = Str(r, "typeName"), TextMatches = Str(r, "textMatches"), DependsOn = Str(r, "dependsOn"), IncludeInterfaces = Bool(r, "includeInterfaces") });
        }

        static bool Match(string pattern, string value)
        {
            return pattern == null || (value != null && Regex.IsMatch(value, pattern));
        }

        // ---------- parsing ----------

        Dictionary<string, string> projectOfDir = new Dictionary<string, string>();

        string ProjectOf(string dir)
        {
            string p;
            if (projectOfDir.TryGetValue(dir, out p)) return p;
            var proj = Directory.GetFiles(dir, "*.csproj").FirstOrDefault();
            if (proj != null) p = Path.GetFileNameWithoutExtension(proj);
            else
            {
                var parent = Path.GetDirectoryName(dir);
                p = parent == null || parent.Length < root.Length ? "(none)" : ProjectOf(parent);
            }
            projectOfDir[dir] = p;
            if (proj != null) ReadProjectUsings(proj, p);
            return p;
        }

        void ReadProjectUsings(string csproj, string project)
        {
            var set = Globals(project);
            var dir = Path.GetDirectoryName(csproj);
            var sources = new List<string> { csproj };
            while (dir != null && dir.Length >= root.Length)
            {
                var props = Path.Combine(dir, "Directory.Build.props");
                if (File.Exists(props)) sources.Add(props);
                dir = Path.GetDirectoryName(dir);
            }
            foreach (var s in sources)
                foreach (Match m in Regex.Matches(File.ReadAllText(s), "<Using\\s+Include=\"([^\"]+)\"(?![^>]*Alias)"))
                    set.Add(m.Groups[1].Value);
        }

        HashSet<string> Globals(string project)
        {
            HashSet<string> set;
            if (!projectGlobals.TryGetValue(project, out set)) projectGlobals[project] = set = new HashSet<string>();
            return set;
        }

        void Parse()
        {
            foreach (var full in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, full).Replace('\\', '/');
                if (Regex.IsMatch(rel, "(^|/)(bin|obj|node_modules)/")) continue;
                if (include.Count > 0 && !include.Any(r => r.IsMatch(rel))) continue;
                if (exclude.Any(r => r.IsMatch(rel))) continue;

                var text = File.ReadAllText(full);
                var tree = CSharpSyntaxTree.ParseText(text, ParseOptions, rel);
                var rootNode = tree.GetCompilationUnitRoot();
                var ctx = new FileCtx
                {
                    Path = rel,
                    Project = ProjectOf(Path.GetDirectoryName(full)),
                    Chars = text.Length,
                    Lines = text.Count(ch => ch == '\n') + 1
                };
                files[rel] = ctx;

                foreach (var u in rootNode.DescendantNodes().OfType<UsingDirectiveSyntax>())
                {
                    var target = u.NamespaceOrType != null ? u.NamespaceOrType.ToString() : null;
                    if (target == null) continue;
                    target = target.Replace("global::", "");
                    if (u.Alias != null) ctx.Aliases[u.Alias.Name.Identifier.Text] = target;
                    else if (u.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword)) Globals(ctx.Project).Add(target);
                    else ctx.Usings.Add(target);
                }

                foreach (var decl in rootNode.DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                    AddType(decl, ctx);
            }
        }

        void AddType(BaseTypeDeclarationSyntax decl, FileCtx ctx)
        {
            var ns = string.Join(".", decl.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));
            var outer = decl.Ancestors().OfType<BaseTypeDeclarationSyntax>().Reverse().Select(t => t.Identifier.Text).ToList();
            var container = string.Join(".", new[] { ns }.Concat(outer).Where(s => s.Length > 0));
            var tds = decl as TypeDeclarationSyntax;
            var arity = tds != null && tds.TypeParameterList != null ? tds.TypeParameterList.Parameters.Count : 0;
            var name = decl.Identifier.Text;
            var plain = container.Length > 0 ? container + "." + name : name;
            var fullName = arity > 0 ? plain + "`" + arity : plain;

            TypeEntry e;
            if (!types.TryGetValue(fullName, out e))
            {
                string kind = decl is InterfaceDeclarationSyntax ? "interface"
                    : decl is EnumDeclarationSyntax ? "enum"
                    : decl is RecordDeclarationSyntax ? (((RecordDeclarationSyntax)decl).ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) ? "struct" : "record")
                    : decl is StructDeclarationSyntax ? "struct" : "class";
                e = new TypeEntry { FullName = fullName, PlainName = plain, Name = name, Container = container, Namespace = ns, Arity = arity, Kind = kind, Project = ctx.Project };
                types[fullName] = e;
                List<TypeEntry> list;
                if (!byName.TryGetValue(name, out list)) byName[name] = list = new List<TypeEntry>();
                list.Add(e);
            }
            var mods = decl.Modifiers.Select(m => m.Text).ToList();
            if (mods.Contains("public")) e.IsPublic = true;
            if (mods.Contains("static")) e.IsStatic = true;
            if (mods.Contains("abstract")) e.IsAbstract = true;
            e.Decls.Add(decl);
            e.Ctxs.Add(ctx);
            e.Files.Add(ctx.Path);
            var span = decl.GetLocation().GetLineSpan();
            e.Lines += span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
            e.Chars += decl.Span.Length;
        }

        // ---------- name resolution ----------

        void Ambiguous(string name, FileCtx ctx, IEnumerable<TypeEntry> cands)
        {
            HashSet<string> set;
            var key = name + " in " + ctx.Path;
            if (!ambiguities.TryGetValue(key, out set)) ambiguities[key] = set = new HashSet<string>();
            foreach (var c in cands) set.Add(c.FullName);
        }

        HashSet<string> Scope(FileCtx ctx, TypeEntry context)
        {
            var s = new HashSet<string>(ctx.Usings);
            HashSet<string> g;
            if (projectGlobals.TryGetValue(ctx.Project, out g)) s.UnionWith(g);
            if (context != null)
            {
                var parts = context.PlainName.Split('.');
                for (int i = 1; i <= parts.Length; i++) s.Add(string.Join(".", parts.Take(i)));
            }
            s.Add("");
            return s;
        }

        List<TypeEntry> Lookup(string name, int arity, string qualifier, FileCtx ctx, TypeEntry context)
        {
            var none = new List<TypeEntry>();
            string alias;
            if (qualifier == null && arity == 0 && ctx.Aliases.TryGetValue(name, out alias))
            {
                var plain = Regex.Replace(alias, "<.*$", "");
                return types.Values.Where(t => t.PlainName == plain).ToList();
            }
            List<TypeEntry> cands;
            if (!byName.TryGetValue(name, out cands)) return none;
            cands = cands.Where(t => t.Arity == arity).ToList();
            if (qualifier != null)
            {
                qualifier = qualifier.Replace("global::", "");
                if (ctx.Aliases.ContainsKey(qualifier)) qualifier = ctx.Aliases[qualifier];
                return cands.Where(t => t.Container == qualifier || t.Container.EndsWith("." + qualifier)).ToList();
            }
            var scope = Scope(ctx, context);
            var visible = cands.Where(t => scope.Contains(t.Container)).ToList();
            if (visible.Count > 1)
            {
                // prefer the innermost: same container as the context, then the context's own namespace
                var inner = context == null ? null : visible.Where(t => context.PlainName.StartsWith(t.Container + ".") || t.Container == context.Container).ToList();
                if (inner != null && inner.Count == 1) return inner;
                Ambiguous(name, ctx, visible);
            }
            return visible;
        }

        List<TypeEntry> Resolve(TypeSyntax t, FileCtx ctx, TypeEntry context, bool unwrapGenerics)
        {
            if (t == null) return new List<TypeEntry>();
            List<TypeEntry> r;
            if (unwrapGenerics && resolveCache.TryGetValue(t, out r)) return r;
            r = ResolveInner(t, ctx, context, unwrapGenerics);
            if (unwrapGenerics) resolveCache[t] = r;
            return r;
        }

        List<TypeEntry> ResolveInner(TypeSyntax t, FileCtx ctx, TypeEntry context, bool unwrapGenerics)
        {
            var nullable = t as NullableTypeSyntax;
            if (nullable != null) return Resolve(nullable.ElementType, ctx, context, unwrapGenerics);
            var array = t as ArrayTypeSyntax;
            if (array != null) return Resolve(array.ElementType, ctx, context, unwrapGenerics);
            var generic = t as GenericNameSyntax;
            if (generic != null)
            {
                var args = generic.TypeArgumentList.Arguments;
                if (unwrapGenerics && unwrap.Contains(generic.Identifier.Text) && args.Count > 0)
                    return Resolve(args[args.Count - 1], ctx, context, true);
                return Lookup(generic.Identifier.Text, args.Count, null, ctx, context);
            }
            var id = t as IdentifierNameSyntax;
            if (id != null) return Lookup(id.Identifier.Text, 0, null, ctx, context);
            var q = t as QualifiedNameSyntax;
            if (q != null)
            {
                var right = q.Right;
                var g = right as GenericNameSyntax;
                return Lookup(right.Identifier.Text, g != null ? g.TypeArgumentList.Arguments.Count : 0, q.Left.ToString(), ctx, context);
            }
            var aq = t as AliasQualifiedNameSyntax;
            if (aq != null) return Resolve(aq.Name, ctx, context, unwrapGenerics);
            return new List<TypeEntry>();
        }

        // ---------- types, members, dependencies ----------

        void ResolveTypes()
        {
            var pendingCtor = new List<Tuple<TypeEntry, TypeEntry>>();
            foreach (var e in types.Values)
            {
                for (int i = 0; i < e.Decls.Count; i++)
                {
                    var decl = e.Decls[i];
                    var ctx = e.Ctxs[i];
                    if (decl.BaseList != null)
                        foreach (var b in decl.BaseList.Types)
                        {
                            var bt = b.Type.ToString();
                            if (Regex.IsMatch(bt, "(^|\\.)(Identity)?DbContext(<.*>)?$")) e.IsDbContext = true;
                            foreach (var r in Resolve(b.Type, ctx, e, false))
                            {
                                if (r == e) continue;
                                if (r.Kind == "interface") { if (!e.Interfaces.Contains(r)) e.Interfaces.Add(r); }
                                else if (!e.BaseClasses.Contains(r)) e.BaseClasses.Add(r);
                            }
                        }

                    var tds = decl as TypeDeclarationSyntax;
                    if (tds == null) continue;

                    if (tds.ParameterList != null)
                        foreach (var p in tds.ParameterList.Parameters)
                            if (p.Type != null) e.Members[p.Identifier.Text] = new Sym { Type = p.Type, Ctx = ctx, Owner = e };

                    foreach (var member in tds.Members)
                    {
                        var f = member as FieldDeclarationSyntax;
                        if (f != null)
                            foreach (var v in f.Declaration.Variables)
                                e.Members[v.Identifier.Text] = new Sym { Type = f.Declaration.Type, Ctx = ctx, Owner = e };
                        var p = member as PropertyDeclarationSyntax;
                        if (p != null) e.Members[p.Identifier.Text] = new Sym { Type = p.Type, Ctx = ctx, Owner = e };
                        var m = member as MethodDeclarationSyntax;
                        if (m != null)
                        {
                            var key = m.Identifier.Text;
                            List<MethodRef> list;
                            if (!e.Methods.TryGetValue(key, out list)) e.Methods[key] = list = new List<MethodRef>();
                            var mr = new MethodRef { Owner = e, Decl = m, Ctx = ctx };
                            list.Add(mr);
                            if (e.IsStatic && m.ParameterList.Parameters.Count > 0 && m.ParameterList.Parameters[0].Modifiers.Any(x => x.IsKind(SyntaxKind.ThisKeyword)))
                            {
                                List<MethodRef> ext;
                                if (!extensions.TryGetValue(key, out ext)) extensions[key] = ext = new List<MethodRef>();
                                ext.Add(mr);
                            }
                        }
                    }

                    // constructor dependencies: the primary constructor, or the constructor with most parameters
                    var ctorParams = new List<ParameterSyntax>();
                    if (tds.ParameterList != null && e.Kind == "class") ctorParams.AddRange(tds.ParameterList.Parameters);
                    var ctor = tds.Members.OfType<ConstructorDeclarationSyntax>()
                        .Where(c => !c.Modifiers.Any(x => x.IsKind(SyntaxKind.StaticKeyword)))
                        .OrderByDescending(c => c.ParameterList.Parameters.Count).FirstOrDefault();
                    if (ctor != null) ctorParams.AddRange(ctor.ParameterList.Parameters);
                    foreach (var p in ctorParams)
                        foreach (var r in Resolve(p.Type, ctx, e, true))
                            pendingCtor.Add(Tuple.Create(e, r));
                }
            }

            // methods of all types are known only now
            foreach (var p in pendingCtor)
                if (IsInjectable(p.Item2)) AddDep(p.Item1, p.Item2, "ctor");

            // inheritance counts only between services, not between DTOs
            foreach (var e in types.Values)
                foreach (var b in e.BaseClasses)
                    if (e.HasCtorDeps || b.HasCtorDeps || b.IsDbContext) AddDep(e, b, "inherits");

            // DbContext through a base class
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var e in types.Values)
                    if (!e.IsDbContext && e.BaseClasses.Any(b => b.IsDbContext)) { e.IsDbContext = true; changed = true; }
            }

            foreach (var e in types.Values) AllInterfacesOf(e, new HashSet<TypeEntry>());

            // dependencies taken as parameters of lambdas passed to e.g. app.MapGet(...)
            if (lambdaInvocation != null)
                foreach (var e in types.Values.Where(t => t.IsClassLike))
                    for (int i = 0; i < e.Decls.Count; i++)
                        foreach (var inv in e.Decls[i].DescendantNodes().OfType<InvocationExpressionSyntax>())
                        {
                            var name = InvokedName(inv);
                            if (name == null || !lambdaInvocation.IsMatch(name)) continue;
                            foreach (var lambda in inv.ArgumentList.Arguments.Select(a => a.Expression).OfType<ParenthesizedLambdaExpressionSyntax>())
                                foreach (var p in lambda.ParameterList.Parameters.Where(p => p.Type != null))
                                    foreach (var r in Resolve(p.Type, e.Ctxs[i], e, true))
                                        if (IsService(r)) AddDep(e, r, "lambda");
                        }
        }

        // a constructor parameter is a dependency if it can be a service: an interface, a DbContext or a class
        // with methods (data-only classes, records and structs passed to a constructor are values, not services)
        static bool IsInjectable(TypeEntry t)
        {
            if (t.Kind == "interface") return true;
            return t.Kind == "class" && (t.IsDbContext || t.Methods.Count > 0);
        }

        static void AddDep(TypeEntry from, TypeEntry to, string kind)
        {
            if (from == to || from.Deps.Any(d => d.Target == to && d.Kind == kind)) return;
            from.Deps.Add(new Dep { Target = to, Kind = kind });
        }

        bool IsService(TypeEntry t)
        {
            if (t.Kind == "interface") return Implementations(t).Count > 0;
            return t.Kind == "class" && (t.HasCtorDeps || t.IsDbContext);
        }

        HashSet<TypeEntry> AllInterfacesOf(TypeEntry e, HashSet<TypeEntry> visiting)
        {
            if (e.AllInterfaces != null) return e.AllInterfaces;
            if (!visiting.Add(e)) return new HashSet<TypeEntry>();
            var set = new HashSet<TypeEntry>();
            foreach (var i in e.Interfaces) { set.Add(i); set.UnionWith(AllInterfacesOf(i, visiting)); }
            foreach (var b in e.BaseClasses) set.UnionWith(AllInterfacesOf(b, visiting));
            e.AllInterfaces = set;
            return set;
        }

        List<TypeEntry> Implementations(TypeEntry iface)
        {
            List<TypeEntry> r;
            if (implCache.TryGetValue(iface, out r)) return r;
            var all = types.Values.Where(t => t.IsClassLike && t.AllInterfaces != null && t.AllInterfaces.Contains(iface)).ToList();
            r = all.Where(t => !t.IsAbstract).ToList();
            if (r.Count == 0) r = all;
            implCache[iface] = r;
            return r;
        }

        void AssignModules()
        {
            foreach (var e in types.Values)
                foreach (var r in moduleRules)
                {
                    if (Match(r.Project, e.Project) && Match(r.Name, e.Name) && Match(r.Namespace, e.Namespace) && (r.Path == null || e.Files.Any(f => Regex.IsMatch(f, r.Path))))
                    {
                        e.Module = r.Module;
                        break;
                    }
                }
        }

        void BuildEdges()
        {
            foreach (var e in types.Values)
            {
                var list = new List<Edge>();
                foreach (var d in e.Deps)
                {
                    if (d.Target.Kind == "interface")
                    {
                        var impls = Implementations(d.Target);
                        if (impls.Count == 0) list.Add(new Edge { From = e, To = d.Target, Kind = d.Kind });
                        foreach (var impl in impls)
                            if (impl != e) list.Add(new Edge { From = e, To = impl, Via = d.Target, Kind = d.Kind });
                    }
                    else list.Add(new Edge { From = e, To = d.Target, Kind = d.Kind });
                }
                outEdges[e] = list;
                edges.AddRange(list);
            }
        }

        // ---------- call graph from entry points ----------

        static string InvokedName(InvocationExpressionSyntax inv)
        {
            var ex = inv.Expression;
            var ma = ex as MemberAccessExpressionSyntax;
            if (ma != null) return ma.Name.Identifier.Text;
            var mb = ex as MemberBindingExpressionSyntax;
            if (mb != null) return mb.Name.Identifier.Text;
            var sn = ex as SimpleNameSyntax;
            if (sn != null) return sn.Identifier.Text;
            return null;
        }

        class Walk
        {
            public HashSet<string> Groups = new HashSet<string>();
            public List<string[]> Calls = new List<string[]>();
            public HashSet<TypeEntry> Owners = new HashSet<TypeEntry>();
            public HashSet<TypeEntry> Ifaces = new HashSet<TypeEntry>();
            public HashSet<TypeEntry> Refs = new HashSet<TypeEntry>();
            public HashSet<TypeEntry> Db = new HashSet<TypeEntry>();
            public int MethodChars;
            public int MethodLines;
        }

        public class MethodInfo { public string Type, Name, Module, File; public int Line, Lines, Chars; }
        Dictionary<string, MethodInfo> methodTable = new Dictionary<string, MethodInfo>();

        static string GroupKey(TypeEntry t, string name) { return t.FullName + "::" + name; }

        // finds a method group by name on the type or its base classes
        TypeEntry FindOwner(TypeEntry t, string name, HashSet<TypeEntry> seen)
        {
            if (t.Methods.ContainsKey(name)) return t;
            if (!seen.Add(t)) return null;
            foreach (var b in t.BaseClasses)
            {
                var o = FindOwner(b, name, seen);
                if (o != null) return o;
            }
            return null;
        }

        Dictionary<string, Sym> BuildScope(TypeEntry owner, MethodRef m)
        {
            var scope = new Dictionary<string, Sym>();
            var chain = new List<TypeEntry>();
            CollectBases(owner, chain, new HashSet<TypeEntry>());
            chain.Reverse();
            foreach (var t in chain)
                foreach (var kv in t.Members) scope[kv.Key] = kv.Value;

            foreach (var p in m.Decl.ParameterList.Parameters)
                if (p.Type != null) scope[p.Identifier.Text] = new Sym { Type = p.Type, Ctx = m.Ctx, Owner = owner };

            foreach (var n in m.Decl.DescendantNodes())
            {
                var vd = n as VariableDeclarationSyntax;
                if (vd != null)
                {
                    foreach (var v in vd.Variables)
                    {
                        TypeSyntax ts = vd.Type.IsVar ? null : vd.Type;
                        if (ts == null && v.Initializer != null)
                        {
                            var oc = v.Initializer.Value as ObjectCreationExpressionSyntax;
                            if (oc != null) ts = oc.Type;
                        }
                        if (ts != null) scope[v.Identifier.Text] = new Sym { Type = ts, Ctx = m.Ctx, Owner = owner };
                    }
                    continue;
                }
                var fe = n as ForEachStatementSyntax;
                if (fe != null)
                {
                    TypeSyntax ts = fe.Type.IsVar ? null : fe.Type;
                    if (ts == null)
                    {
                        var src = fe.Expression as IdentifierNameSyntax;
                        Sym s;
                        if (src != null && scope.TryGetValue(src.Identifier.Text, out s))
                        {
                            var g = s.Type as GenericNameSyntax;
                            var arr = s.Type as ArrayTypeSyntax;
                            if (g != null && g.TypeArgumentList.Arguments.Count > 0) ts = g.TypeArgumentList.Arguments.Last();
                            else if (arr != null) ts = arr.ElementType;
                            if (ts != null) { scope[fe.Identifier.Text] = new Sym { Type = ts, Ctx = s.Ctx, Owner = s.Owner }; continue; }
                        }
                    }
                    if (ts != null) scope[fe.Identifier.Text] = new Sym { Type = ts, Ctx = m.Ctx, Owner = owner };
                    continue;
                }
                var lp = n as ParameterSyntax;
                if (lp != null && lp.Type != null && lp.Parent != null && lp.Parent.Parent is LambdaExpressionSyntax)
                {
                    scope[lp.Identifier.Text] = new Sym { Type = lp.Type, Ctx = m.Ctx, Owner = owner };
                    continue;
                }
                var dp = n as DeclarationPatternSyntax;
                if (dp != null)
                {
                    var des = dp.Designation as SingleVariableDesignationSyntax;
                    if (des != null) scope[des.Identifier.Text] = new Sym { Type = dp.Type, Ctx = m.Ctx, Owner = owner };
                }
            }
            return scope;
        }

        void CollectBases(TypeEntry t, List<TypeEntry> chain, HashSet<TypeEntry> seen)
        {
            if (!seen.Add(t)) return;
            chain.Add(t);
            foreach (var b in t.BaseClasses) CollectBases(b, chain, seen);
        }

        List<TypeEntry> ResolveSym(Sym s) { return Resolve(s.Type, s.Ctx, s.Owner, true); }

        // the method groups an invocation can reach: (owner type, method name, interface crossed)
        List<Tuple<TypeEntry, string, TypeEntry>> Targets(InvocationExpressionSyntax inv, TypeEntry owner, MethodRef m, Dictionary<string, Sym> scope, Walk w)
        {
            var result = new List<Tuple<TypeEntry, string, TypeEntry>>();
            var name = InvokedName(inv);
            if (name == null) return result;

            ExpressionSyntax receiver = null;
            bool bare = false;
            var ma = inv.Expression as MemberAccessExpressionSyntax;
            if (ma != null) receiver = ma.Expression;
            else if (inv.Expression is MemberBindingExpressionSyntax)
            {
                var ca = inv.Ancestors().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault();
                if (ca != null) receiver = ca.Expression;
            }
            else bare = true;

            List<TypeEntry> recvTypes = null;
            if (bare || receiver is ThisExpressionSyntax || receiver is BaseExpressionSyntax)
                recvTypes = new List<TypeEntry> { owner };
            else
            {
                var maRecv = receiver as MemberAccessExpressionSyntax;
                if (maRecv != null && maRecv.Expression is ThisExpressionSyntax) receiver = maRecv.Name;
                var id = receiver as IdentifierNameSyntax;
                if (id != null)
                {
                    Sym s;
                    if (scope.TryGetValue(id.Identifier.Text, out s)) recvTypes = ResolveSym(s);
                    else
                    {
                        var st = Lookup(id.Identifier.Text, 0, null, m.Ctx, owner);   // static call on a type
                        if (st.Count > 0) recvTypes = st;
                    }
                }
            }

            bool found = false;
            if (recvTypes != null)
                foreach (var rt in recvTypes)
                {
                    if (rt.IsDbContext) { w.Db.Add(rt); found = true; continue; }
                    // per receiver type: an ambiguous receiver may resolve to a method on one type and an extension on another
                    bool foundHere = false;
                    var targets = rt.Kind == "interface" ? Implementations(rt) : new List<TypeEntry> { rt };
                    foreach (var t in targets)
                    {
                        var o = FindOwner(t, name, new HashSet<TypeEntry>());
                        if (o != null) { result.Add(Tuple.Create(o, name, rt.Kind == "interface" ? rt : null)); foundHere = true; }
                    }
                    if (!foundHere)
                    {
                        // extension method on a codebase type
                        List<MethodRef> ext;
                        if (extensions.TryGetValue(name, out ext))
                        {
                            var family = new HashSet<TypeEntry>(rt.AllInterfaces ?? new HashSet<TypeEntry>());
                            family.Add(rt);
                            foreach (var x in ext)
                            {
                                var first = x.Decl.ParameterList.Parameters[0].Type;
                                if (Resolve(first, x.Ctx, x.Owner, false).Any(family.Contains))
                                {
                                    result.Add(Tuple.Create(x.Owner, name, (TypeEntry)null));
                                    foundHere = true;
                                }
                            }
                        }
                    }
                    found |= foundHere;
                }

            if (!found && !bare)
            {
                // receiver of unknown type: an extension method whose name is unique in the codebase
                List<MethodRef> ext;
                if (extensions.TryGetValue(name, out ext))
                {
                    var owners = ext.Select(x => x.Owner).Distinct().ToList();
                    if (owners.Count == 1) result.Add(Tuple.Create(owners[0], name, (TypeEntry)null));
                }
            }
            return result;
        }

        // collects the method groups reached from owner.name and the calls between them
        void Visit(TypeEntry owner, string name, Walk w)
        {
            var key = GroupKey(owner, name);
            if (!w.Groups.Add(key)) return;
            w.Owners.Add(owner);

            List<MethodRef> overloads;
            if (owner.Methods.TryGetValue(name, out overloads))
            {
                MethodInfo info;
                if (!methodTable.TryGetValue(key, out info))
                {
                    var first = overloads[0];
                    info = new MethodInfo
                    {
                        Type = owner.FullName, Name = name, Module = owner.Module, File = first.Ctx.Path,
                        Line = first.Decl.GetLocation().GetLineSpan().StartLinePosition.Line + 1
                    };
                    foreach (var o in overloads)
                    {
                        var sp = o.Decl.GetLocation().GetLineSpan();
                        info.Lines += sp.EndLinePosition.Line - sp.StartLinePosition.Line + 1;
                        info.Chars += o.Decl.Span.Length;
                    }
                    methodTable[key] = info;
                }
                w.MethodChars += info.Chars;
                w.MethodLines += info.Lines;

                foreach (var m in overloads)
                {
                    var scope = BuildScope(owner, m);
                    CollectRefs(m, owner, scope, w);
                    foreach (var inv in m.Decl.DescendantNodes().OfType<InvocationExpressionSyntax>())
                        foreach (var t in Targets(inv, owner, m, scope, w))
                        {
                            if (t.Item3 != null) w.Ifaces.Add(t.Item3);
                            var childKey = GroupKey(t.Item1, t.Item2);
                            if (childKey == key) continue;
                            w.Calls.Add(new[] { key, childKey });
                            Visit(t.Item1, t.Item2, w);
                        }
                }
            }
        }

        // the longest chain of calls from the roots, counting each method group once. Groups that call each other
        // in a cycle (a strongly connected component) count once each, so the depth does not depend on the order
        // in which the calls were visited.
        static int CallDepth(Walk w, IEnumerable<string> roots)
        {
            var next = w.Groups.ToDictionary(k => k, k => new HashSet<string>());
            foreach (var c in w.Calls) next[c[0]].Add(c[1]);

            // Tarjan's algorithm
            var index = new Dictionary<string, int>();
            var low = new Dictionary<string, int>();
            var stack = new Stack<string>();
            var onStack = new HashSet<string>();
            var comp = new Dictionary<string, int>();
            var compSize = new List<int>();
            Action<string> strong = null;
            strong = v =>
            {
                index[v] = low[v] = index.Count;
                stack.Push(v);
                onStack.Add(v);
                foreach (var u in next[v])
                {
                    if (!index.ContainsKey(u)) { strong(u); low[v] = Math.Min(low[v], low[u]); }
                    else if (onStack.Contains(u)) low[v] = Math.Min(low[v], index[u]);
                }
                if (low[v] != index[v]) return;
                int id = compSize.Count, size = 0;
                string x;
                do { x = stack.Pop(); onStack.Remove(x); comp[x] = id; size++; } while (x != v);
                compSize.Add(size);
            };
            foreach (var k in next.Keys) if (!index.ContainsKey(k)) strong(k);

            var compNext = new Dictionary<int, HashSet<int>>();
            foreach (var kv in next)
                foreach (var u in kv.Value)
                {
                    int a = comp[kv.Key], b = comp[u];
                    if (a == b) continue;
                    HashSet<int> s;
                    if (!compNext.TryGetValue(a, out s)) compNext[a] = s = new HashSet<int>();
                    s.Add(b);
                }
            var longest = new Dictionary<int, int>();
            Func<int, int> chain = null;
            chain = c =>
            {
                int r;
                if (longest.TryGetValue(c, out r)) return r;
                r = 0;
                HashSet<int> s;
                if (compNext.TryGetValue(c, out s)) foreach (var b in s) r = Math.Max(r, chain(b));
                longest[c] = r += compSize[c];
                return r;
            };
            return roots.Where(next.ContainsKey).Select(k => chain(comp[k])).DefaultIfEmpty(0).Max();
        }

        // types a method needs to be understood: DTOs, entities, enums (not services, which are reached by calls)
        void CollectRefs(MethodRef m, TypeEntry owner, Dictionary<string, Sym> scope, Walk w)
        {
            foreach (var sn in m.Decl.DescendantNodes().OfType<SimpleNameSyntax>())
            {
                var text = sn.Identifier.Text;
                if (text.Length == 0 || !char.IsUpper(text[0])) continue;
                var parentMa = sn.Parent as MemberAccessExpressionSyntax;
                if (parentMa != null && parentMa.Name == sn) continue;
                if (sn.Parent is InvocationExpressionSyntax) continue;
                if (scope.ContainsKey(text)) continue;
                var g = sn as GenericNameSyntax;
                foreach (var t in Lookup(text, g != null ? g.TypeArgumentList.Arguments.Count : 0, null, m.Ctx, owner))
                {
                    if (t == owner || t.IsStatic || t.Kind == "interface" || t.IsDbContext) continue;
                    if (t.Kind == "class" && t.HasCtorDeps) continue;
                    w.Refs.Add(t);
                }
            }
            // DbContexts used anywhere in this method (their members are not codebase methods)
            foreach (var id in m.Decl.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                Sym s;
                if (scope.TryGetValue(id.Identifier.Text, out s))
                    foreach (var t in ResolveSym(s))
                        if (t.IsDbContext) w.Db.Add(t);
            }
        }

        int FilesChars(IEnumerable<string> paths) { return paths.Distinct().Sum(p => files[p].Chars); }
        int FilesLines(IEnumerable<string> paths) { return paths.Distinct().Sum(p => files[p].Lines); }

        HashSet<TypeEntry> Closure(TypeEntry start, HashSet<TypeEntry> ifaces)
        {
            var seen = new HashSet<TypeEntry> { start };
            var queue = new Queue<TypeEntry>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                List<Edge> list;
                if (!outEdges.TryGetValue(t, out list)) continue;
                foreach (var e in list)
                {
                    if (e.Via != null) ifaces.Add(e.Via);
                    if (seen.Add(e.To)) queue.Enqueue(e.To);
                }
            }
            return seen;
        }

        // per class: how many entry points reach it through constructor dependencies
        Dictionary<TypeEntry, int> reachEntries = new Dictionary<TypeEntry, int>();
        HashSet<TypeEntry> entryTypes = new HashSet<TypeEntry>();

        // the size of the files reachable from a class through constructor dependencies (C, for any class)
        object Reach(TypeEntry t)
        {
            var ifaces = new HashSet<TypeEntry>();
            var closure = Closure(t, ifaces);
            var paths = closure.SelectMany(x => x.Files).Concat(ifaces.SelectMany(i => i.Files)).ToList();
            return new { tokens = Tok(FilesChars(paths)), lines = FilesLines(paths) };
        }

        object EntryResult(string id, string kind, TypeEntry type, string method, List<string> methods)
        {
            entryTypes.Add(type);
            var w = new Walk();
            foreach (var m in methods) Visit(type, m, w);
            int depth = CallDepth(w, methods.Select(m => GroupKey(type, m)));

            var refChars = w.Refs.Sum(r => r.Chars);
            var refLines = w.Refs.Sum(r => r.Lines);
            var bFiles = w.Owners.SelectMany(o => o.Files)
                .Concat(w.Ifaces.SelectMany(i => i.Files))
                .Concat(w.Refs.SelectMany(r => r.Files)).Distinct().OrderBy(f => f).ToList();
            var cIfaces = new HashSet<TypeEntry>();
            var closure = Closure(type, cIfaces);
            var cFiles = closure.SelectMany(t => t.Files).Concat(cIfaces.SelectMany(i => i.Files)).Distinct().ToList();
            foreach (var t in closure)
            {
                int n;
                reachEntries.TryGetValue(t, out n);
                reachEntries[t] = n + 1;
            }

            return new
            {
                id = id,
                kind = kind,
                type = type.FullName,
                method = method,
                module = type.Module,
                depth = depth,
                methods = w.Groups.Count,
                classes = w.Owners.Count,
                interfaces = w.Ifaces.Select(i => i.FullName).OrderBy(x => x).ToList(),
                modules = w.Owners.Select(o => o.Module).Distinct().OrderBy(x => x).ToList(),
                dbContexts = w.Db.Select(d => d.Name).Distinct().OrderBy(x => x).ToList(),
                a = new { tokens = Tok(w.MethodChars + refChars), lines = w.MethodLines + refLines },
                b = new { tokens = Tok(FilesChars(bFiles)), lines = FilesLines(bFiles), files = bFiles },
                c = new { tokens = Tok(FilesChars(cFiles)), lines = FilesLines(cFiles), files = cFiles.Count, types = closure.Count, modules = closure.Select(t => t.Module).Distinct().Count() },
                roots = methods.Select(m => GroupKey(type, m)).ToList(),
                calls = w.Calls.Select(c => c[0] + "|" + c[1]).Distinct().ToList(),
                refs = w.Refs.Select(r => r.FullName).OrderBy(x => x).ToList()
            };
        }

        List<object> Entries()
        {
            var result = new List<object>();
            foreach (var t in types.Values.Where(t => t.IsClassLike && !t.IsAbstract).OrderBy(t => t.FullName))
            {
                var rule = entryRules.FirstOrDefault(r => Match(r.Name, t.Name) && Match(r.Project, t.Project)
                    && (r.BaseList == null || t.Decls.Any(d => d.BaseList != null && Regex.IsMatch(d.BaseList.ToString(), r.BaseList)))
                    && (r.Contains == null || t.Decls.Any(d => Regex.IsMatch(d.ToString(), r.Contains))));
                if (rule == null) continue;
                // static methods count only in a static class (such as a Minimal API endpoint class), not as helpers next to instance methods
                var methods = t.Methods
                    .Where(kv => Regex.IsMatch(kv.Key, rule.Methods))
                    .Where(kv => kv.Value.Any(m => (t.IsStatic || !m.Decl.Modifiers.Any(x => x.IsKind(SyntaxKind.StaticKeyword)))
                        && (rule.NonPublic || m.Decl.Modifiers.Any(x => x.IsKind(SyntaxKind.PublicKeyword)))))
                    .Select(kv => kv.Key).OrderBy(x => x).ToList();
                if (methods.Count == 0) continue;
                if (rule.Granularity == "class")
                    result.Add(EntryResult(t.Name, rule.Kind, t, null, methods));
                else
                    foreach (var m in methods)
                        result.Add(EntryResult(t.Name + "." + m, rule.Kind, t, m, new List<string> { m }));
            }
            return result;
        }

        // ---------- output ----------

        string Output()
        {
            var entries = Entries();
            var nodes = new HashSet<TypeEntry>(edges.Select(e => e.From).Concat(edges.Select(e => e.To)));
            var fanIn = edges.GroupBy(e => e.To).ToDictionary(g => g.Key, g => g.Select(e => e.From).Distinct().Count());

            var matrix = new Dictionary<string, Dictionary<string, int>>();
            foreach (var e in edges.Where(e => e.Kind != "inherits"))
            {
                Dictionary<string, int> row;
                if (!matrix.TryGetValue(e.From.Module, out row)) matrix[e.From.Module] = row = new Dictionary<string, int>();
                int n;
                row.TryGetValue(e.To.Module, out n);
                row[e.To.Module] = n + 1;
            }

            var counterResults = counters.Select(c =>
            {
                var hits = types.Values
                    .Where(t => (c.IncludeInterfaces || t.Kind != "interface") && Match(c.TypeName, t.Name))
                    .Where(t => c.TextMatches == null || t.Decls.Any(d => Regex.IsMatch(d.ToString(), c.TextMatches)))
                    .Where(t => c.DependsOn == null || t.Deps.Any(d => Regex.IsMatch(d.Target.Name, c.DependsOn)))
                    .Select(t => t.Name).OrderBy(x => x).ToList();
                return new { label = c.Label, count = hits.Count, items = hits };
            }).ToList();

            var topLevel = types.Values.Where(t => t.Decls.All(d => !(d.Parent is BaseTypeDeclarationSyntax))).ToList();

            var output = new
            {
                modules = modules.Select(m => new { id = m.Key, name = m.Value, shared = sharedModules.Contains(m.Key) }).ToList(),
                totals = new
                {
                    files = files.Count,
                    lines = files.Values.Sum(f => f.Lines),
                    tokens = Tok(files.Values.Sum(f => (long)f.Chars)),
                    unassigned = nodes.Count(t => t.Module == "unassigned"),
                    types = topLevel.Count,
                    publicTypes = topLevel.Count(t => t.IsPublic),
                    nonPublicTypes = topLevel.Count(t => !t.IsPublic),
                    interfaces = topLevel.Count(t => t.Kind == "interface"),
                    nodes = nodes.Count,
                    edges = edges.Count(e => e.Kind != "inherits"),
                    crossModuleEdges = edges.Count(e => e.Kind != "inherits" && e.From.Module != e.To.Module && !sharedModules.Contains(e.To.Module)),
                    entryPoints = entries.Count,
                    ambiguousNames = ambiguities.Count
                },
                types = nodes.OrderBy(t => t.Module).ThenBy(t => t.FullName).Select(t => new
                {
                    id = t.FullName,
                    name = t.Name,
                    kind = t.Kind,
                    module = t.Module,
                    project = t.Project,
                    files = t.Files.OrderBy(f => f).ToList(),
                    lines = t.Lines,
                    tokens = Tok(t.Chars),
                    isPublic = t.IsPublic,
                    isDbContext = t.IsDbContext,
                    fanOut = outEdges.ContainsKey(t) ? outEdges[t].Where(e => e.Kind != "inherits").Select(e => e.Via ?? e.To).Distinct().Count() : 0,
                    fanIn = fanIn.ContainsKey(t) ? fanIn[t] : 0,
                    isEntryPoint = entryTypes.Contains(t),
                    reach = Reach(t),
                    reachEntries = reachEntries.ContainsKey(t) ? reachEntries[t] : 0
                }).ToList(),
                fileSizes = files.Values.OrderBy(f => f.Path, StringComparer.Ordinal)
                    .ToDictionary(f => f.Path, f => new { tokens = Tok(f.Chars), lines = f.Lines, project = f.Project }),
                allTypes = types.Values.Where(t => t.Kind != "enum").OrderBy(t => t.Module).ThenBy(t => t.FullName)
                    .Select(t => new { id = t.FullName, name = t.Name, kind = t.Kind, module = t.Module, project = t.Project, node = nodes.Contains(t) }).ToList(),
                edges = edges.Select(e => new { from = e.From.FullName, to = e.To.FullName, via = e.Via != null ? e.Via.FullName : null, kind = e.Kind }).ToList(),
                matrix = matrix,
                counters = counterResults,
                entries = entries,
                methods = methodTable,
                ambiguities = ambiguities.OrderBy(kv => kv.Key).Select(kv => new { name = kv.Key, candidates = kv.Value.OrderBy(x => x).ToList() }).ToList()
            };
            return JsonSerializer.Serialize(output, new JsonSerializerOptions { IncludeFields = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        }
    }
}
