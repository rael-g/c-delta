using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

internal static class PrebuiltLibraries
{
    private const string IncludeDirectory = "include";
    private const string LibraryDirectory = "lib";
    private const string WindowsLibraryDirectory = "bin";
    private const string PkgConfigDirectory = "pkgconfig";
    private const string StaticLinkage = "Static";
    private const string NativeTarget = "native";

    public static ProjectPlan? Apply(IProcessRunner runner, ProjectPlan plan, string target, Func<string, string?> environment, DiagnosticBag diagnostics)
    {
        if (plan.PrebuiltLibraries is not { Count: > 0 } declared)
        {
            return plan;
        }

        string resolved = TargetTriples.WithoutGlibcVersion(target == NativeTarget ? HostTarget.Resolve() ?? target : target);
        List<string> includes = [.. plan.IncludeDirectories];
        List<string> directories = [.. plan.LibraryDirectories];
        List<string> pkgConfigs = [.. plan.PkgConfigPaths ?? []];
        List<(string Name, bool Static, string? PkgConfig)> libraries = [.. plan.Libraries];
        List<(string Name, string Linkage)> linkages = [.. plan.NativeLinkages ?? []];
        List<PrebuiltLibrary> chosen = [];
        foreach (IGrouping<string, PrebuiltLibrary> group in declared.GroupBy(item => item.Name, StringComparer.Ordinal))
        {
            PrebuiltLibrary[] matching = [.. group.Where(item => item.Targets.Any(listed => TargetTriples.WithoutGlibcVersion(listed) == resolved))];
            if (matching.Length == 0)
            {
                if (group.Any(item => item.Optional))
                {
                    continue;
                }

                Report(diagnostics, plan, "the PrebuiltLibrary " + group.Key + " has no item for the target " + resolved);
                return null;
            }

            if (matching.Length > 1)
            {
                Report(diagnostics, plan, "the PrebuiltLibrary " + group.Key + " has several items for the target " + resolved);
                return null;
            }

            PrebuiltLibrary item = matching[0];
            if (item.Url is null)
            {
                Report(diagnostics, plan, "the PrebuiltLibrary " + item.Name + " has no Url");
                return null;
            }

            var reference = new SourceReference(item.Name, item.Url, null, null, null, null, null, item.Linkage, item.Hash);
            if (SourceCache.Fetch(runner, reference, plan.ProjectPath, environment, diagnostics) is not { } prefix)
            {
                return null;
            }

            AddIfExists(includes, Path.Combine(prefix, IncludeDirectory));
            AddIfExists(directories, Path.Combine(prefix, LibraryDirectory));
            AddIfExists(directories, Path.Combine(prefix, WindowsLibraryDirectory));
            AddIfExists(pkgConfigs, Path.Combine(prefix, LibraryDirectory, PkgConfigDirectory));
            libraries.Add((item.Name, string.Equals(item.Linkage, StaticLinkage, StringComparison.OrdinalIgnoreCase), null));
            linkages.Add((item.Name, item.Linkage ?? string.Empty));
            chosen.Add(item);
        }

        return plan with
        {
            IncludeDirectories = includes,
            LibraryDirectories = directories,
            PkgConfigPaths = pkgConfigs,
            Libraries = libraries,
            NativeLinkages = linkages,
            PrebuiltLibraries = chosen,
        };
    }

    private static void AddIfExists(List<string> directories, string directory)
    {
        if (Directory.Exists(directory))
        {
            directories.Add(directory);
        }
    }

    private static void Report(DiagnosticBag diagnostics, ProjectPlan plan, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(plan.ProjectPath, 0, 0), new Note(null, note));
}
