using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public static class PackageGraph
{
    private const string StaticLinkage = "Static";

    public static ProjectPlan? Load(IProcessRunner runner, string projectPath, DiagnosticBag diagnostics)
    {
        var loaded = new Dictionary<string, ProjectPlan>(StringComparer.Ordinal);
        var ordered = new List<ProjectPlan>();
        var open = new HashSet<string>(StringComparer.Ordinal);
        ProjectPlan? root = Visit(runner, Path.GetFullPath(projectPath), loaded, ordered, open, diagnostics);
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

        var references = new SortedSet<string>(StringComparer.Ordinal);
        foreach ((string reference, string linkage) in plan.ProjectReferences ?? [])
        {
            if (linkage.Length > 0 && !string.Equals(linkage, StaticLinkage, StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(DiagnosticCode.CD9001, new Location(path, 0, 0), new Note(null, "Linkage " + linkage + " of a ProjectReference is not supported yet"));
                return null;
            }

            ProjectPlan? dependency = Visit(runner, reference, loaded, ordered, open, diagnostics);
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

            ProjectPlan? source = reference.Url is not null && Directory.GetFiles(root, "*.csproj") is [var project]
                ? Visit(runner, project, loaded, ordered, open, diagnostics)
                : SourceLibrary(reference, root, path, loaded, ordered, diagnostics);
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
        string? unsupported = reference.Recipe is not null ? "the Recipe of a SourceReference"
            : reference.Linkage is { } linkage && !string.Equals(linkage, StaticLinkage, StringComparison.OrdinalIgnoreCase) ? "Linkage " + linkage + " of a SourceReference"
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
        SourceReference reference,
        string root,
        string referrer,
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

        var library = new ProjectPlan(
            key,
            reference.Name,
            null,
            null,
            null,
            false,
            [],
            [.. SourceGlob.Files(root, reference.Sources).Select(file => (file, string.Empty))],
            [],
            [.. SourceGlob.Split(reference.IncludeDirs).Select(directory => Path.GetFullPath(directory, root))],
            [.. SourceGlob.Split(reference.Defines)],
            [],
            [],
            [],
            null,
            null,
            [],
            References: []);
        loaded.Add(key, library);
        ordered.Add(library);
        return library;
    }

    private static void Report(DiagnosticBag diagnostics, string path, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, note));
}
