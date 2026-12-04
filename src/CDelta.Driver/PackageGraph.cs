using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public static class PackageGraph
{
    private const string StaticLinkage = "Static";
    private const string SystemLinkage = "System";

    public static ProjectPlan? Load(IProcessRunner runner, string projectPath, DiagnosticBag diagnostics, string? target = null)
    {
        var build = new Selection { Target = target };
        var loaded = new Dictionary<string, ProjectPlan>(StringComparer.Ordinal);
        var ordered = new List<ProjectPlan>();
        var open = new HashSet<string>(StringComparer.Ordinal);
        ProjectPlan? root = Visit(runner, Path.GetFullPath(projectPath), build, loaded, ordered, open, diagnostics);
        if (root is null)
        {
            return null;
        }

        ordered.Remove(root);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LibraryLocator.StdPackage };
        foreach (ProjectPlan package in ordered.Append(root))
        {
            if (!names.Add(package.PackageName))
            {
                Report(diagnostics, package.ProjectPath, "another package of the build is named " + package.PackageName + ", ignoring case");
                return null;
            }
        }

        return root with { Dependencies = ordered };
    }

    private static ProjectPlan? Visit(
        IProcessRunner runner,
        string path,
        Selection build,
        Dictionary<string, ProjectPlan> loaded,
        List<ProjectPlan> ordered,
        HashSet<string> open,
        DiagnosticBag diagnostics)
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

        ProjectPlan? plan = ProjectLoader.Load(runner, path, diagnostics);
        if (plan is null)
        {
            return null;
        }

        build.Target ??= plan.Target ?? HostTarget.Resolve() ?? string.Empty;
        var references = new SortedSet<string>(StringComparer.Ordinal);
        foreach ((string reference, string linkage) in plan.ProjectReferences ?? [])
        {
            if (linkage.Length > 0 && !string.Equals(linkage, StaticLinkage, StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(DiagnosticCode.CD9001, new Location(path, 0, 0), new Note(null, "Linkage " + linkage + " of a ProjectReference is not supported yet"));
                return null;
            }

            ProjectPlan? dependency = Visit(runner, reference, build, loaded, ordered, open, diagnostics);
            if (dependency is null)
            {
                return null;
            }

            references.Add(dependency.PackageName);
            references.UnionWith(dependency.References ?? []);
        }

        foreach (SourceReference reference in plan.SourceReferences ?? [])
        {
            string? root = SourceRoot(runner, reference, path, diagnostics);
            if (root is null)
            {
                return null;
            }

            bool packaged = reference.Url is not null && Directory.GetFiles(root, "*.csproj").Length > 0;
            if (packaged && IsSystem(reference))
            {
                diagnostics.Add(DiagnosticCode.CD9001, new Location(path, 0, 0), new Note(null, "Linkage System of a CΔ package is not supported yet"));
                return null;
            }

            ProjectPlan? source = reference.Url is not null && Directory.GetFiles(root, "*.csproj") is [var project]
                ? Visit(runner, project, build, loaded, ordered, open, diagnostics)
                : SourceLibrary(runner, reference, root, path, build.Target, loaded, ordered, diagnostics);
            if (source is null)
            {
                return null;
            }

            references.Add(source.PackageName);
            references.UnionWith(source.References ?? []);
        }

        open.Remove(path);
        ProjectPlan resolved = plan with { References = [.. references] };
        loaded.Add(path, resolved);
        ordered.Add(resolved);
        return resolved;
    }

    private static string? SourceRoot(IProcessRunner runner, SourceReference reference, string referrer, DiagnosticBag diagnostics)
    {
        string? unsupported = reference.Linkage is { } linkage && !string.Equals(linkage, StaticLinkage, StringComparison.OrdinalIgnoreCase) && !IsSystem(reference) ? "Linkage " + linkage + " of a SourceReference"
            : null;
        if (unsupported is not null)
        {
            diagnostics.Add(DiagnosticCode.CD9001, new Location(referrer, 0, 0), new Note(null, unsupported + " is not supported yet"));
            return null;
        }

        if (reference.Url is not null)
        {
            if (reference.Path is not null)
            {
                Report(diagnostics, referrer, "the SourceReference " + reference.Name + " has both Url and Path");
                return null;
            }

            return SourceCache.Fetch(runner, reference, referrer, Environment.GetEnvironmentVariable, diagnostics);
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
        string target,
        Dictionary<string, ProjectPlan> loaded,
        List<ProjectPlan> ordered,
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
            References: []);
        if (reference.Recipe is { } recipe && !system)
        {
            string written = Path.GetFullPath(recipe, Path.GetDirectoryName(referrer)!);
            if (RecipeLoader.Load(runner, written, root, reference.Name, target, referrer, diagnostics) is not { } held)
            {
                return null;
            }

            library = library with
            {
                CSources = [.. library.CSources, .. held.CSources],
                CppSources = held.CppSources,
                AsmSources = held.AsmSources,
                IncludeDirectories = [.. library.IncludeDirectories, .. held.IncludeDirectories],
                Defines = [.. library.Defines, .. held.Defines],
                Libraries = held.Libraries,
                LibraryDirectories = held.LibraryDirectories,
            };
        }

        loaded.Add(key, library);
        ordered.Add(library);
        return library;
    }

    private static bool IsSystem(SourceReference reference) =>
        string.Equals(reference.Linkage, SystemLinkage, StringComparison.OrdinalIgnoreCase);

    private sealed class Selection
    {
        public string? Target { get; set; }
    }

    private static void Report(DiagnosticBag diagnostics, string path, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, note));
}
