using System.Security.Cryptography;
using System.Text;
using CDelta.Toolchain;

namespace CDelta.Driver;

public static class BuildPaths
{
    public const string CacheVariable = "CDELTA_CACHE_DIR";

    private const string CacheName = "cdelta";
    private const string ObjectDirectory = "obj";
    private const string BinaryDirectory = "bin";
    private const string IntermediateDirectory = "cdelta";
    private const char PivotSeparator = '_';
    private const string FilesDirectory = "files";
    private const string ComptimeDirectory = "comptime";
    private const string ObjectsDirectory = "objects";
    private const string VerdictsDirectory = "verdicts";
    public const string ImportsCacheDirectory = "imports-cache";
    public const string HooksDirectory = "hooks";
    public const string ZigLocalDirectory = "zig-local";
    public const string PackagesDirectory = "packages";

    private const string ToolchainsDirectory = "toolchains";
    private const string SourcesDirectory = "sources";
    private const string ZigDirectory = "zig";
    private const string ProbePrefix = "cdelta-zig-local-";
    private const int IdLength = 16;

    public static Func<string, string?> WithCache(Func<string, string?> environment, string? cacheDirectory) =>
        cacheDirectory is null ? environment : name => name == CacheVariable ? cacheDirectory : environment(name);

    public static string ProjectIntermediate(ProjectPlan plan) =>
        plan.ArtifactsPath is { } artifacts
            ? Path.Combine(artifacts, ObjectDirectory, Path.GetFileNameWithoutExtension(plan.ProjectPath), IntermediateDirectory)
            : Path.Combine(plan.Directory, ObjectDirectory, IntermediateDirectory);

    public static string ProjectOutputDirectory(ProjectPlan plan, string configuration, string target) =>
        plan.ArtifactsPath is { } artifacts
            ? Path.Combine(artifacts, BinaryDirectory, Path.GetFileNameWithoutExtension(plan.ProjectPath), configuration.ToLowerInvariant() + PivotSeparator + target)
            : Path.Combine(plan.Directory, BinaryDirectory, configuration, target);

    public static string CacheRoot(Func<string, string?> environment)
    {
        if (environment(CacheVariable) is { Length: > 0 } configured)
        {
            return Path.GetFullPath(configured);
        }

        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(environment("LOCALAPPDATA") ?? Path.GetTempPath(), CacheName);
        }

        string? xdg = environment("XDG_CACHE_HOME");
        if (!string.IsNullOrEmpty(xdg))
        {
            return Path.Combine(xdg, CacheName);
        }

        return Path.Combine(environment("HOME") ?? Path.GetTempPath(), ".cache", CacheName);
    }

    public static string ZigGlobal(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), ZigDirectory);

    public static ZigCaches ZigFor(Func<string, string?> environment, string intermediate) =>
        new(Path.Combine(intermediate, ZigLocalDirectory), ZigGlobal(environment));

    public static ZigCaches ZigForProbe(Func<string, string?> environment) =>
        new(Path.Combine(Path.GetTempPath(), ProbePrefix + Guid.NewGuid().ToString("N")), ZigGlobal(environment));

    public static string Toolchains(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), ToolchainsDirectory);

    public static string FilesRoot(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), FilesDirectory);

    public static string FetchedSources(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), SourcesDirectory);

    public static string CompiledObjects(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), ObjectsDirectory);

    public static string DependencyVerdicts(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), VerdictsDirectory);

    public static string ComptimeResults(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), ComptimeDirectory);

    public static string IntermediateForFiles(Func<string, string?> environment, IReadOnlyList<string> fullPaths)
    {
        var sorted = new List<string>(fullPaths);
        sorted.Sort(StringComparer.Ordinal);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', sorted)));
        string id = Convert.ToHexString(hash).ToLowerInvariant()[..IdLength];
        return Path.Combine(FilesRoot(environment), id);
    }
}
