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

        open.Remove(path);
        ProjectPlan resolved = plan with { References = [.. references] };
        loaded.Add(path, resolved);
        ordered.Add(resolved);
        return resolved;
    }

    private static void Report(DiagnosticBag diagnostics, string path, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, note));
}
