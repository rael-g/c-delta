using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public static class PackageGraph
{
    private const string StaticLinkage = "Static";
    private const string DynamicLinkage = "Dynamic";
    private const string TargetProperty = "CDeltaTarget";
    private const string SystemLinkage = "System";
    private const string SourceKey = ProjectLoader.SourceKey;
    private const string ProjectKind = "project";
    private const string PackageKind = "package";
    private const string SourceKind = "source";
    private const string NativeKind = "native";
    private const string StdKind = "std";
    private const string ProjectReferenceItem = "ProjectReference";
    private const string PackageReferenceItem = "PackageReference";
    private const string SourceReferenceItem = "SourceReference";
    private const string NativeLibraryItem = "NativeLibrary";
    private const string PrebuiltLibraryItem = "PrebuiltLibrary";
    private const string NoVersion = "-";
    private const char HashSeparator = '-';
    private const int VersionDigits = 12;
    private const string HostKindName = "host";
    private const string HostConfiguration = "Release";

    public static ProjectPlan? Load(IProcessRunner runner, string projectPath, DiagnosticBag diagnostics, string? target = null, string? configuration = null, IReadOnlyDictionary<string, string>? globalProperties = null, ProjectPreparation? preparation = null) =>
        Resolve(runner, [projectPath], diagnostics, target, configuration, globalProperties, preparation, [], out _) is { } plans ? plans[0] : null;

    public static ProjectPlan? LoadHostTools(IProcessRunner runner, string projectPath, DiagnosticBag diagnostics, string? target = null, IReadOnlyDictionary<string, string>? globalProperties = null, ProjectPreparation? preparation = null)
    {
        string rootPath = Path.GetFullPath(projectPath);
        Selection build = Selected([rootPath], target, null, globalProperties, preparation);
        if (!LoadRoot(runner, rootPath, build, [], diagnostics))
        {
            return null;
        }

        ProjectPlan root = build.Loaded[rootPath];
        return Hosts(runner, root, build, [rootPath], diagnostics) is { } tools ? root with { HostTools = tools } : null;
    }

    public static ProjectSetPlan LoadSet(IProcessRunner runner, IReadOnlyList<string> projectPaths, DiagnosticBag diagnostics, string? target = null, string? configuration = null, IReadOnlyDictionary<string, string>? globalProperties = null, ProjectPreparation? preparation = null)
    {
        List<string> paths = [.. projectPaths.Select(Path.GetFullPath).Distinct(StringComparer.Ordinal)];
        var together = new DiagnosticBag();
        if (Resolve(runner, paths, together, target, configuration, globalProperties, preparation, [], out _) is { } all)
        {
            return new ProjectSetPlan(all, []);
        }

        var alone = new List<ProjectPlan>();
        var failed = new List<string>();
        foreach (string path in paths)
        {
            if (Resolve(runner, [path], diagnostics, target, configuration, globalProperties, preparation, [], out _) is { } plans)
            {
                alone.Add(plans[0]);
            }
            else
            {
                failed.Add(path);
            }
        }

        if (failed.Count == 0)
        {
            foreach (Diagnostic conflict in together.Items)
            {
                diagnostics.Add(conflict);
            }

            return new ProjectSetPlan([], paths);
        }

        if (alone.Count < 2)
        {
            return new ProjectSetPlan(alone, failed);
        }

        ProjectSetPlan rest = LoadSet(runner, [.. alone.Select(plan => plan.ProjectPath)], diagnostics, target, configuration, globalProperties, preparation);
        return new ProjectSetPlan(rest.Plans, [.. failed, .. rest.Failed]);
    }

    public static IReadOnlyList<ResolvedDependency>? Describe(IProcessRunner runner, string projectPath, DiagnosticBag diagnostics) =>
        Resolve(runner, [projectPath], diagnostics, null, null, null, null, [], out Selection? build) is [var root] ? WithHosts(Rows(build!, root), build!, root.PackageName) : null;

    private static List<ResolvedDependency> WithHosts(List<ResolvedDependency> rows, Selection build, string owner)
    {
        rows.AddRange(HostRows(build, [owner]));
        rows.Sort(CompareRows);
        return rows;
    }

    private static int CompareRows(ResolvedDependency left, ResolvedDependency right) =>
        string.CompareOrdinal(left.Name, right.Name) is var byName and not 0 ? byName : string.CompareOrdinal(left.Kind, right.Kind);

    private static IEnumerable<ResolvedDependency> HostRows(Selection build, IReadOnlyList<string> via)
    {
        foreach (HostGraph host in build.Hosts)
        {
            string name = host.Plan?.PackageName ?? host.Reference.Name;
            string version = host.Reference.Kind == HostKind.Package && build.PackageVersions.TryGetValue(host.Reference.Name, out string? known) ? known : NoVersion;
            IReadOnlyList<string> chain = [.. via, name];
            yield return new ResolvedDependency(name, version, HostKindName, StaticLinkage, host.Origin, chain);
            if (host.Graph is null || host.Plan is null)
            {
                continue;
            }

            foreach (ResolvedDependency row in Rows(host.Graph, host.Plan, false))
            {
                yield return row with { Kind = HostKindName, Via = [.. via, .. row.Via] };
            }

            foreach (ResolvedDependency nested in HostRows(host.Graph, chain))
            {
                yield return nested;
            }
        }
    }

    private static List<ProjectPlan>? Resolve(IProcessRunner runner, IReadOnlyList<string> projectPaths, DiagnosticBag diagnostics, string? target, string? configuration, IReadOnlyDictionary<string, string>? globalProperties, ProjectPreparation? preparation, IReadOnlyList<string> hosting, out Selection? selection)
    {
        List<string> rootPaths = [.. projectPaths.Select(Path.GetFullPath)];
        Selection build = Selected(rootPaths, target, configuration, globalProperties, preparation);
        selection = build;
        var loading = new HashSet<string>(StringComparer.Ordinal);
        foreach (string rootPath in rootPaths)
        {
            if (!LoadRoot(runner, rootPath, build, loading, diagnostics))
            {
                return null;
            }
        }

        if (!Choose(runner, rootPaths, build, diagnostics))
        {
            return null;
        }

        var plans = new List<ProjectPlan>();
        foreach (string rootPath in rootPaths)
        {
            if (Plan(runner, rootPath, build, hosting, diagnostics) is not { } plan)
            {
                return null;
            }

            plans.Add(plan);
        }

        return plans;
    }

    private static Selection Selected(IReadOnlyList<string> rootPaths, string? target, string? configuration, IReadOnlyDictionary<string, string>? globalProperties, ProjectPreparation? preparation)
    {
        Dictionary<string, string>? targeted = target is null ? null : new(StringComparer.OrdinalIgnoreCase) { [TargetProperty] = target };
        Dictionary<string, string>? rootProperties = globalProperties is null && targeted is null ? null : new(StringComparer.OrdinalIgnoreCase);
        foreach ((string name, string value) in (globalProperties ?? new Dictionary<string, string>()).Concat(targeted ?? []))
        {
            rootProperties![name] = value;
        }

        return new Selection { Target = target, Configuration = configuration, GlobalProperties = rootProperties, DependencyProperties = targeted, Roots = new HashSet<string>(rootPaths, StringComparer.Ordinal), Preparation = preparation, FirstRoot = rootPaths[0] };
    }

    private static ProjectPlan? Plan(IProcessRunner runner, string rootPath, Selection build, IReadOnlyList<string> hosting, DiagnosticBag diagnostics)
    {
        var loaded = new Dictionary<string, ProjectPlan>(StringComparer.Ordinal);
        var ordered = new List<ProjectPlan>();
        var open = new HashSet<string>(StringComparer.Ordinal);
        build.TestNames.Clear();
        build.NormalNames.Clear();
        ProjectPlan? root = Visit(runner, rootPath, build, loaded, ordered, open, diagnostics, true);
        if (root is null)
        {
            return null;
        }

        ordered.Remove(root);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!LibraryLocator.IsStdProject(rootPath, Environment.GetEnvironmentVariable))
        {
            names.Add(LibraryLocator.StdPackage);
        }

        foreach (ProjectPlan package in ordered.Append(root))
        {
            if (!names.Add(package.PackageName))
            {
                Report(diagnostics, package.ProjectPath, "another package of the build is named " + package.PackageName + ", ignoring case");
                return null;
            }
        }

        List<HostTool>? tools = Hosts(runner, root, build, [.. hosting, rootPath], diagnostics);
        if (tools is null)
        {
            return null;
        }

        return root with { Dependencies = ordered, TestPackages = [.. build.TestNames.Except(build.NormalNames, StringComparer.OrdinalIgnoreCase)], HostTools = tools };
    }

    private static List<HostTool>? Hosts(IProcessRunner runner, ProjectPlan root, Selection build, IReadOnlyList<string> hosting, DiagnosticBag diagnostics)
    {
        var tools = new List<HostTool>();
        foreach (HostReference reference in root.HostReferences ?? [])
        {
            (string item, Func<string, bool> include) = reference.Kind switch
            {
                HostKind.Project => (ProjectReferenceItem, (Func<string, bool>)(written => string.Equals(Path.GetFullPath(written.Replace('\\', '/'), root.Directory), reference.Path, StringComparison.Ordinal))),
                HostKind.Package => (PackageReferenceItem, written => string.Equals(written, reference.Name, StringComparison.OrdinalIgnoreCase)),
                HostKind.Source => (SourceReferenceItem, written => string.Equals(written, reference.Name, StringComparison.Ordinal)),
                _ => (NativeLibraryItem, written => string.Equals(written, reference.Name, StringComparison.Ordinal)),
            };
            DependencyOrigin origin = build.Locate(root.ProjectPath, item, include);
            string? path = reference.Kind switch
            {
                HostKind.Project => reference.Path,
                HostKind.Package => build.CarriedPath(reference.Name),
                HostKind.Source => HostSourceProject(runner, reference.Source!, root.ProjectPath, build, diagnostics),
                _ => null,
            };
            if (diagnostics.HasError)
            {
                return null;
            }

            if (reference.Kind == HostKind.Package && path is null)
            {
                Report(diagnostics, root.ProjectPath, "the host package " + reference.Name + " is not a restored CΔ package");
                return null;
            }

            if (path is null)
            {
                build.Hosts.Add(new HostGraph(reference, origin, null, null));
                tools.Add(new HostTool(reference.Name, null));
                continue;
            }

            if (hosting.Contains(path, StringComparer.Ordinal))
            {
                Report(diagnostics, root.ProjectPath, "the host references form a cycle through " + reference.Name);
                return null;
            }

            if (Resolve(runner, [path], diagnostics, HostTarget.Resolve(), HostConfiguration, null, reference.Kind == HostKind.Project ? build.Preparation?.ForHosts() : null, hosting, out Selection? graph) is not [var plan])
            {
                return null;
            }

            build.Hosts.Add(new HostGraph(reference, origin, graph, plan));
            tools.Add(new HostTool(plan.PackageName, plan));
        }

        return tools;
    }

    private static string? HostSourceProject(IProcessRunner runner, SourceReference reference, string referrer, Selection build, DiagnosticBag diagnostics)
    {
        if (SourceRoot(runner, reference, referrer, build, diagnostics) is not { } root)
        {
            return null;
        }

        return reference.Url is not null && Directory.GetFiles(root, "*.csproj") is [var project] ? project : null;
    }

    private static ProjectPlan? Visit(
        IProcessRunner runner,
        string path,
        Selection build,
        Dictionary<string, ProjectPlan> loaded,
        List<ProjectPlan> ordered,
        HashSet<string> open,
        DiagnosticBag diagnostics,
        bool isRoot = false)
    {
        if (loaded.TryGetValue(path, out ProjectPlan? known))
        {
            return known;
        }

        if (!open.Add(path))
        {
            Report(diagnostics, path, "the project references form a cycle");
            return null;
        }

        ProjectPlan? plan = Evaluate(runner, path, build, diagnostics);
        if (plan is null)
        {
            return null;
        }

        var references = new SortedSet<string>(StringComparer.Ordinal);
        foreach ((string reference, _) in plan.ProjectReferences ?? [])
        {
            bool test = plan.TestReferences?.Contains(reference) == true;
            if (test && !isRoot)
            {
                continue;
            }

            ProjectPlan? dependency = Visit(runner, reference, build, loaded, ordered, open, diagnostics);
            if (dependency is null)
            {
                return null;
            }

            references.Add(dependency.PackageName);
            references.UnionWith(dependency.References ?? []);
            if (isRoot)
            {
                build.Note(test, dependency);
            }
        }

        if (!VisitSources(runner, plan.SourceReferences, references, build, loaded, ordered, open, diagnostics, plan, isRoot))
        {
            return null;
        }

        open.Remove(path);
        string linkage = isRoot ? StaticLinkage : build.LinkageOf(path);
        if (Linked(plan with { References = [.. references], Linkage = linkage }, diagnostics) is not { } resolved)
        {
            return null;
        }

        loaded.Add(path, resolved);
        ordered.Add(resolved);
        return resolved;
    }

    private static bool VisitSources(
        IProcessRunner runner,
        IReadOnlyList<SourceReference>? declared,
        SortedSet<string> references,
        Selection build,
        Dictionary<string, ProjectPlan> loaded,
        List<ProjectPlan> ordered,
        HashSet<string> open,
        DiagnosticBag diagnostics,
        ProjectPlan? owner = null,
        bool isRoot = false)
    {
        foreach (SourceReference item in declared ?? [])
        {
            bool test = owner?.TestReferences?.Contains(SourceKey + item.Name) == true;
            if (test && !isRoot)
            {
                continue;
            }

            (SourceReference reference, string referrer, _) = build.Chosen[item.Name];
            if (SourceRoot(runner, reference, referrer, build, diagnostics) is not { } root)
            {
                return false;
            }

            ProjectPlan? source = reference.Url is not null && Directory.GetFiles(root, "*.csproj") is [var project]
                ? Visit(runner, project, build, loaded, ordered, open, diagnostics)
                : SourceLibrary(runner, reference with { Linkage = build.LinkageOf(SourceKey + reference.Name) }, root, referrer, build, loaded, ordered, open, diagnostics);
            if (source is null)
            {
                return false;
            }

            references.Add(source.PackageName);
            references.UnionWith(source.References ?? []);
            if (isRoot)
            {
                build.Note(test, source);
            }
        }

        return true;
    }

    private static bool Choose(IProcessRunner runner, IReadOnlyList<string> rootPaths, Selection build, DiagnosticBag diagnostics)
    {
        var seen = new HashSet<string>(rootPaths, StringComparer.Ordinal);
        List<string> level = [.. rootPaths];
        for (int distance = 1; level.Count > 0; distance++)
        {
            var next = new List<string>();
            var added = new List<string>();
            foreach (string path in level)
            {
                if (Evaluate(runner, path, build, diagnostics) is not { } plan)
                {
                    return false;
                }

                bool isRoot = build.Roots.Contains(path);
                bool carried = !isRoot && Is(build.LinkageOf(path), DynamicLinkage);
                IReadOnlyList<string> via = isRoot ? [path] : build.Decisions[path].Via;
                foreach ((string reference, string linkage) in plan.ProjectReferences ?? [])
                {
                    if (!isRoot && plan.TestReferences?.Contains(reference) == true)
                    {
                        continue;
                    }

                    string? package = build.PackageIdOf(reference);
                    DependencyOrigin item = package is null
                        ? build.Locate(path, ProjectReferenceItem, include => string.Equals(Path.GetFullPath(include.Replace('\\', '/'), Path.GetDirectoryName(path)!), reference, StringComparison.Ordinal))
                        : build.Locate(path, PackageReferenceItem, include => string.Equals(include, package, StringComparison.OrdinalIgnoreCase));
                    var found = new Found(package is null ? ProjectKind : PackageKind, item, [.. via, reference]);
                    if (!Decide(build, reference, linkage, null, carried, distance, path, found, diagnostics))
                    {
                        return false;
                    }

                    next.Add(reference);
                }

                foreach (SourceReference reference in plan.SourceReferences ?? [])
                {
                    if (!isRoot && plan.TestReferences?.Contains(SourceKey + reference.Name) == true)
                    {
                        continue;
                    }

                    DependencyOrigin item = build.Locate(path, SourceReferenceItem, include => string.Equals(include, reference.Name, StringComparison.Ordinal));
                    var found = new Found(SourceKind, item, [.. via, SourceKey + reference.Name]);
                    if (!Decide(build, SourceKey + reference.Name, reference.Linkage, reference.Hash, carried, distance, path, found, diagnostics))
                    {
                        return false;
                    }

                    if (build.Chosen.TryAdd(reference.Name, (reference, path, distance)))
                    {
                        added.Add(reference.Name);
                    }
                }

                if (isRoot || !Is(build.LinkageOf(path), SystemLinkage))
                {
                    foreach ((string library, _, _) in plan.Libraries)
                    {
                        if (!isRoot && plan.TestReferences?.Contains(ProjectLoader.NativeKey + library) == true)
                        {
                            continue;
                        }

                        PrebuiltLibrary? prebuilt = plan.PrebuiltLibraries?.FirstOrDefault(item => item.Name == library);
                        DependencyOrigin item = build.Locate(path, prebuilt is null ? NativeLibraryItem : PrebuiltLibraryItem, include => string.Equals(include, library, StringComparison.Ordinal));
                        string declared = plan.NativeLinkages?.FirstOrDefault(native => native.Name == library).Linkage ?? string.Empty;
                        build.Natives.TryAdd(library, new Decision(ProjectLoader.NativeKey + library, declared, prebuilt?.Hash, distance, new Found(NativeKind, item, [.. via, ProjectLoader.NativeKey + library])));
                    }
                }
            }

            foreach (string name in added)
            {
                (SourceReference reference, string referrer, _) = build.Chosen[name];
                if (reference.Url is null && reference.Recipe is null)
                {
                    continue;
                }

                if (SourceRoot(runner, reference, referrer, build, diagnostics) is not { } root)
                {
                    return false;
                }

                if (Directory.GetFiles(root, "*.csproj") is [var project])
                {
                    build.Decisions.TryAdd(project, build.Decisions[SourceKey + name]);
                    next.Add(project);
                }
                else if (reference.Recipe is { } recipe && !Is(build.LinkageOf(SourceKey + name), SystemLinkage))
                {
                    string written = Path.GetFullPath(recipe, Path.GetDirectoryName(referrer)!);
                    if (RecipeLoader.Load(runner, written, root, name, build.Target!, referrer, diagnostics) is not { } held)
                    {
                        return false;
                    }

                    build.Recipes[name] = held;
                    if (build.Evaluated.TryAdd(written, held with { ProjectPath = written, ProjectReferences = [] }))
                    {
                        build.Decisions.TryAdd(written, build.Decisions[SourceKey + name]);
                        next.Add(written);
                    }
                }
            }

            level = [.. next.Where(seen.Add)];
        }

        return true;
    }

    private static List<ResolvedDependency> Rows(Selection build, ProjectPlan root, bool withStd = true)
    {
        string NameOf(string key) =>
            key.StartsWith(SourceKey, StringComparison.Ordinal) ? key[SourceKey.Length..]
            : key.StartsWith(ProjectLoader.NativeKey, StringComparison.Ordinal) ? key[ProjectLoader.NativeKey.Length..]
            : build.PackageIdOf(key) ?? build.Evaluated[key].PackageName;

        List<ResolvedDependency> rows = [];
        foreach (Decision decision in build.Decisions.Values.Distinct().Concat(build.Natives.Values))
        {
            rows.Add(new ResolvedDependency(
                NameOf(decision.Key),
                VersionOf(build, decision),
                decision.Found.Kind,
                LinkageOf(decision.Linkage),
                decision.Found.Item,
                [.. decision.Via.Select(NameOf)]));
        }

        if (withStd && !LibraryLocator.IsStdProject(root.ProjectPath, Environment.GetEnvironmentVariable))
        {
            rows.Add(new ResolvedDependency(LibraryLocator.StdPackage, NoVersion, StdKind, StaticLinkage, new DependencyOrigin(root.ProjectPath, 0), [root.PackageName, LibraryLocator.StdPackage]));
        }

        rows.Sort(CompareRows);
        return rows;
    }

    private static string VersionOf(Selection build, Decision decision)
    {
        if (decision.Found.Kind == PackageKind)
        {
            return build.PackageVersions[build.PackageIdOf(decision.Key)!];
        }

        if (decision.Found.Kind == NativeKind)
        {
            return decision.Hash is { } prebuilt ? prebuilt[(prebuilt.IndexOf(HashSeparator, StringComparison.Ordinal) + 1)..][..VersionDigits] : NoVersion;
        }

        if (decision.Found.Kind != SourceKind)
        {
            return NoVersion;
        }

        SourceReference reference = build.Chosen[decision.Key[SourceKey.Length..]].Reference;
        string hash = reference.Url is not null && reference.Hash is { } declared ? declared : ContentHash.Of(reference.Path!);
        return hash[(hash.IndexOf(HashSeparator, StringComparison.Ordinal) + 1)..][..VersionDigits];
    }

    private static string LinkageOf(string linkage) =>
        new[] { StaticLinkage, DynamicLinkage, SystemLinkage }.FirstOrDefault(known => Is(linkage, known)) ?? (linkage.Length == 0 ? NoVersion : linkage);

    private static bool Decide(Selection build, string key, string? declared, string? hash, bool carried, int distance, string referrer, Found found, DiagnosticBag diagnostics)
    {
        string wanted = declared is { Length: > 0 } ? declared : StaticLinkage;
        string linkage = carried && !Is(wanted, SystemLinkage) ? DynamicLinkage : wanted;
        if (!build.Decisions.TryGetValue(key, out Decision? decided))
        {
            build.Decisions.Add(key, new Decision(key, linkage, hash, distance, found));
            return true;
        }

        string name = key.StartsWith(SourceKey, StringComparison.Ordinal) ? key[SourceKey.Length..] : Path.GetFileNameWithoutExtension(key);
        if (decided.Distance == distance && (!Is(decided.Linkage, linkage) || !string.Equals(decided.Hash, hash, StringComparison.Ordinal)))
        {
            Report(diagnostics, referrer, "two references to " + name + " at the same distance from the root disagree on a hash or a linkage");
            return false;
        }

        if (carried && Is(linkage, DynamicLinkage) && Is(decided.Linkage, StaticLinkage))
        {
            Report(diagnostics, referrer, name + " is a dependency of a Dynamic package and a nearer reference makes it Static");
            return false;
        }

        return true;
    }

    private static ProjectPlan? Linked(ProjectPlan plan, DiagnosticBag diagnostics)
    {
        if (!Is(plan.Linkage, SystemLinkage))
        {
            return plan;
        }

        if (plan.PkgConfig is not { Length: > 0 } package)
        {
            Report(diagnostics, plan.ProjectPath, "the package " + plan.PackageName + " has Linkage System and no PkgConfig");
            return null;
        }

        return plan with
        {
            CSources = [],
            CppSources = [],
            AsmSources = [],
            ConfigHeaders = [],
            IncludeDirectories = [],
            Defines = [],
            LibraryDirectories = [],
            Libraries = [(plan.PackageName, false, package)],
        };
    }

    private static bool Is(string? linkage, string expected) => string.Equals(linkage, expected, StringComparison.OrdinalIgnoreCase);

    private static ProjectPlan? Evaluate(IProcessRunner runner, string path, Selection build, DiagnosticBag diagnostics)
    {
        if (!build.Evaluated.TryGetValue(path, out ProjectPlan? plan))
        {
            if (!build.Loaded.Remove(path, out plan))
            {
                plan = ProjectLoader.Load(runner, path, diagnostics, build.Configuration, build.DependencyProperties);
                if (plan is null)
                {
                    return null;
                }

                build.Target ??= plan.Target ?? HostTarget.Resolve() ?? string.Empty;
                if (build.Declared.Contains(path))
                {
                    if (Prepared(runner, plan, build, build.DependencyProperties, diagnostics) is not { } prepared)
                    {
                        return null;
                    }

                    plan = prepared;
                }
            }

            if (PrebuiltLibraries.Apply(runner, plan, build.Target!, BuildPaths.WithCache(Environment.GetEnvironmentVariable, build.CacheDirectory), diagnostics) is not { } prebuilt)
            {
                return null;
            }

            plan = prebuilt;

            if (build.ForeignReference(plan) is { } foreign)
            {
                Report(diagnostics, path, "the package " + foreign + " is not a CΔ package");
                return null;
            }

            IEnumerable<(string, string)> declared = LibraryLocator.IsStdProject(path, Environment.GetEnvironmentVariable)
                ? (plan.ProjectReferences ?? []).Where(reference => !LibraryLocator.IsCorelibProject(reference.Item1))
                : plan.ProjectReferences ?? [];
            build.Declared.UnionWith(declared.Select(reference => reference.Item1));
            plan = plan with
            {
                ProjectReferences = [.. declared, .. build.CarriedBy(plan)],
                TestReferences = [.. plan.TestReferences ?? [], .. build.CarriedTestPaths(plan)],
            };
            build.Evaluated.Add(path, plan);
        }

        return plan;
    }

    private static bool LoadRoot(IProcessRunner runner, string path, Selection build, HashSet<string> loading, DiagnosticBag diagnostics)
    {
        if (!loading.Add(path))
        {
            return true;
        }

        if (ProjectLoader.Load(runner, path, diagnostics, build.Configuration, build.GlobalProperties) is not { } plan)
        {
            return false;
        }

        if (build.Preparation is not null)
        {
            foreach ((string reference, _) in plan.ProjectReferences ?? [])
            {
                if (build.Roots.Contains(reference) && !LoadRoot(runner, reference, build, loading, diagnostics))
                {
                    return false;
                }
            }

            if (Prepared(runner, plan, build, build.GlobalProperties, diagnostics) is not { } prepared)
            {
                return false;
            }

            plan = prepared;
        }

        build.Target ??= plan.Target ?? HostTarget.Resolve() ?? string.Empty;
        if (path == build.FirstRoot)
        {
            build.CacheDirectory = plan.CacheDirectory;
        }

        build.Loaded.Add(path, plan);
        return build.Carry(plan, diagnostics);
    }

    private static ProjectPlan? Prepared(IProcessRunner runner, ProjectPlan plan, Selection build, IReadOnlyDictionary<string, string>? properties, DiagnosticBag diagnostics) =>
        build.Preparation?.Run(runner, plan, properties, build.Configuration, diagnostics) switch
        {
            null when build.Preparation is not null => null,
            true => ProjectLoader.Load(runner, plan.ProjectPath, diagnostics, build.Configuration, properties),
            _ => plan,
        };

    private static string? SourceRoot(IProcessRunner runner, SourceReference reference, string referrer, Selection build, DiagnosticBag diagnostics)
    {
        if (reference.Url is not null)
        {
            if (reference.Path is not null)
            {
                Report(diagnostics, referrer, "the SourceReference " + reference.Name + " has both Url and Path");
                return null;
            }

            return SourceCache.Fetch(runner, reference, referrer, BuildPaths.WithCache(Environment.GetEnvironmentVariable, build.CacheDirectory), diagnostics);
        }

        if (reference.Path is not { } root || !Directory.Exists(root))
        {
            Report(diagnostics, referrer, "the SourceReference " + reference.Name + " names no directory");
            return null;
        }

        if (Directory.EnumerateFiles(root, "*.csproj").Any())
        {
            Report(diagnostics, referrer, "the Path of the SourceReference " + reference.Name + " holds a project file; use a ProjectReference");
            return null;
        }

        return root;
    }

    private static ProjectPlan? SourceLibrary(
        IProcessRunner runner,
        SourceReference reference,
        string root,
        string referrer,
        Selection build,
        Dictionary<string, ProjectPlan> loaded,
        List<ProjectPlan> ordered,
        HashSet<string> open,
        DiagnosticBag diagnostics)
    {
        if (!PackageNames.IsValid(reference.Name))
        {
            Report(diagnostics, referrer, "the SourceReference " + reference.Name + " is not a package name");
            return null;
        }

        string key = Path.Combine(root, reference.Name);
        if (loaded.TryGetValue(key, out ProjectPlan? known))
        {
            return known;
        }

        bool system = IsSystem(reference);
        if (system && reference.PkgConfig is null)
        {
            Report(diagnostics, referrer, "the SourceReference " + reference.Name + " has Linkage System and no PkgConfig");
            return null;
        }

        var library = new ProjectPlan(
            key,
            reference.Name,
            null,
            null,
            null,
            false,
            [],
            system ? [] : [.. SourceGlob.Files(root, reference.Sources).Select(file => (file, string.Empty))],
            [],
            system ? [] : [.. SourceGlob.Split(reference.IncludeDirs).Select(directory => Path.GetFullPath(directory, root))],
            system ? [] : [.. SourceGlob.Split(reference.Defines)],
            system ? [(reference.Name, false, reference.PkgConfig)] : [],
            [],
            [],
            null,
            null,
            [],
            References: [],
            Linkage: reference.Linkage);
        if (reference.Recipe is not null && !system)
        {
            ProjectPlan held = build.Recipes[reference.Name];
            if (!open.Add(key))
            {
                Report(diagnostics, referrer, "the recipes of " + reference.Name + " depend on each other in a cycle");
                return null;
            }

            var references = new SortedSet<string>(StringComparer.Ordinal);
            if (!VisitSources(runner, held.SourceReferences, references, build, loaded, ordered, open, diagnostics))
            {
                return null;
            }

            open.Remove(key);
            library = library with
            {
                CSources = [.. library.CSources, .. held.CSources],
                CppSources = held.CppSources,
                AsmSources = held.AsmSources,
                IncludeDirectories = [.. library.IncludeDirectories, .. held.IncludeDirectories],
                Defines = [.. library.Defines, .. held.Defines],
                Libraries = held.Libraries,
                LibraryDirectories = held.LibraryDirectories,
                ConfigHeaders = held.ConfigHeaders,
                References = [.. references],
            };
        }

        loaded.Add(key, library);
        ordered.Add(library);
        return library;
    }

    private static bool IsSystem(SourceReference reference) => Is(reference.Linkage, SystemLinkage);

    private sealed record HostGraph(HostReference Reference, DependencyOrigin Origin, Selection? Graph, ProjectPlan? Plan);

    private sealed record Found(string Kind, DependencyOrigin Item, IReadOnlyList<string> Via);

    private sealed record Decision(string Key, string Linkage, string? Hash, int Distance, Found Found)
    {
        public IReadOnlyList<string> Via => Found.Via;
    }

    private sealed class Selection
    {
        public string? Target { get; set; }

        public string? Configuration { get; init; }

        public IReadOnlyDictionary<string, string>? GlobalProperties { get; init; }
        public IReadOnlyDictionary<string, string>? DependencyProperties { get; init; }

        public required HashSet<string> Roots { get; init; }

        public required string FirstRoot { get; init; }

        public ProjectPreparation? Preparation { get; init; }

        public HashSet<string> Declared { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, ProjectPlan> Loaded { get; } = new(StringComparer.Ordinal);

        public string? CacheDirectory { get; set; }

        public Dictionary<string, ProjectPlan> Evaluated { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, ProjectPlan> Recipes { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, Decision> Decisions { get; } = new(StringComparer.Ordinal);

        public List<HostGraph> Hosts { get; } = [];

        public string? CarriedPath(string package) => Packages.GetValueOrDefault(package);

        private CarriedPackages Carried { get; } = new();

        public Dictionary<string, Decision> Natives { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> PackageVersions => Carried.Versions;

        public string? PackageIdOf(string project) => Packages.Where(package => package.Value == project).Select(package => package.Key).FirstOrDefault();

        public DependencyOrigin Locate(string file, string item, Func<string, bool> include) => new(file, ItemLines.Of(file, item, include));

        public string LinkageOf(string key) => Decisions.TryGetValue(key, out Decision? decision) ? decision.Linkage : StaticLinkage;

        public Dictionary<string, (SourceReference Reference, string Referrer, int Distance)> Chosen { get; } = new(StringComparer.OrdinalIgnoreCase);

        private Dictionary<string, string> Packages => Carried.Paths;

        private HashSet<string> Foreign { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? ForeignReference(ProjectPlan plan) =>
            (plan.PackageReferences ?? []).Select(reference => reference.Name).FirstOrDefault(Foreign.Contains);

        public bool Carry(ProjectPlan root, DiagnosticBag diagnostics)
        {
            IEnumerable<string> direct = [.. (root.PackageReferences ?? []).Select(reference => reference.Name), .. (root.HostReferences ?? []).Where(reference => reference.Kind == HostKind.Package).Select(reference => reference.Name)];
            if (!direct.Any() || root.AssetsFile is not { } assets || !File.Exists(assets))
            {
                return true;
            }

            IReadOnlyDictionary<string, int> distances = PackageAssets.Distances(assets, direct);
            IReadOnlyList<string> carried = root.CarriedPackages ?? [];
            foreach ((string id, PackageAsset package) in PackageAssets.Read(assets))
            {
                if (!package.IsCDelta && !package.IsBuildOnly)
                {
                    Foreign.Add(id);
                }

                if (carried.FirstOrDefault(project => project.StartsWith(package.Directory, StringComparison.Ordinal)) is { } project
                    && Carried.Offer(id, project, package.Version, distances.GetValueOrDefault(id, int.MaxValue)) is { } conflict)
                {
                    Report(diagnostics, root.ProjectPath, "two references to the package " + conflict);
                    return false;
                }
            }

            return true;
        }

        public HashSet<string> TestNames { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> NormalNames { get; } = new(StringComparer.OrdinalIgnoreCase);

        public void Note(bool test, ProjectPlan dependency)
        {
            HashSet<string> names = test ? TestNames : NormalNames;
            names.Add(dependency.PackageName);
            names.UnionWith(dependency.References ?? []);
        }

        public IEnumerable<string> CarriedTestPaths(ProjectPlan plan) =>
            from reference in plan.PackageReferences ?? []
            where Packages.ContainsKey(reference.Name) && plan.TestReferences?.Contains(ProjectLoader.PackageKey + reference.Name) == true
            select Packages[reference.Name];

        public IEnumerable<(string Path, string Linkage)> CarriedBy(ProjectPlan plan) =>
            from reference in plan.PackageReferences ?? []
            where Packages.ContainsKey(reference.Name)
            select (Packages[reference.Name], reference.Linkage);
    }

    private static void Report(DiagnosticBag diagnostics, string path, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, note));
}
