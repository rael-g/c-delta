using CDelta.Core;

namespace CDelta.Driver;

public sealed record CacheEntry(string Scope, string Name, IReadOnlyList<string> Paths, bool Cleaned)
{
    public long Size => Paths.Sum(CacheDirectories.SizeOf);
}

public static class CacheDirectories
{
    public const string UserScope = "user";
    public const string ProjectScope = "project";

    private const int ZigEntryDepth = 1;

    public static IReadOnlyList<CacheEntry> User(Func<string, string?> environment) =>
    [
        new(UserScope, "comptime", [BuildPaths.ComptimeResults(environment)], true),
        new(UserScope, "objects", [BuildPaths.CompiledObjects(environment)], true),
        new(UserScope, "verdicts", [BuildPaths.DependencyVerdicts(environment)], true),
        new(UserScope, "files", [BuildPaths.FilesRoot(environment)], true),
        new(UserScope, "zig", [BuildPaths.ZigGlobal(environment)], true),
        new(UserScope, "toolchains", [BuildPaths.Toolchains(environment)], true),
        new(UserScope, "sources", [BuildPaths.FetchedSources(environment)], false),
    ];

    public static IReadOnlyList<CacheEntry> Project(ProjectPlan plan)
    {
        string root = BuildPaths.ProjectIntermediate(plan);
        List<string> owners = [root];
        string packages = Path.Combine(root, BuildPaths.PackagesDirectory);
        if (Directory.Exists(packages))
        {
            owners.AddRange(Directory.EnumerateDirectories(packages));
        }

        CacheEntry Of(string name) =>
            new(ProjectScope, name, [.. owners.Select(owner => Path.Combine(owner, name))], true);

        return
        [
            Of(BuildPaths.ImportsCacheDirectory),
            Of(BuildPaths.HooksDirectory),
            Of(BuildPaths.ZigLocalDirectory),
        ];
    }

    public static void EvictUnread(Func<string, string?> environment)
    {
        CacheEviction.Run(BuildPaths.FilesRoot(environment));
        CacheEviction.Run(BuildPaths.CompiledObjects(environment));
        CacheEviction.Run(BuildPaths.DependencyVerdicts(environment));
        CacheEviction.Run(BuildPaths.ZigGlobal(environment), ZigEntryDepth);
        CacheEviction.Run(BuildPaths.Toolchains(environment));
    }

    public static void Clean(IEnumerable<CacheEntry> caches)
    {
        foreach (CacheEntry cache in caches.Where(cache => cache.Cleaned))
        {
            foreach (string path in cache.Paths)
            {
                Empty(path);
                Empty(CacheUse.ManifestsOf(path));
            }
        }
    }

    internal static long SizeOf(string path)
    {
        try
        {
            return Directory.Exists(path)
                ? new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length)
                : 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private static void Empty(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return;
            }

            foreach (string entry in Directory.EnumerateFileSystemEntries(path))
            {
                if (Directory.Exists(entry))
                {
                    Directory.Delete(entry, true);
                }
                else
                {
                    File.Delete(entry);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }
}
