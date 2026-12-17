using System.Security.Cryptography;
using System.Text;
using CDelta.Toolchain;

namespace CDelta.Driver;

public static class BuildPaths
{
    private const string CacheName = "cdelta";
    private const string FilesDirectory = "files";
    private const string ComptimeDirectory = "comptime";
    public const string ImportsCacheDirectory = "imports-cache";
    public const string ObjectCacheDirectory = "object-cache";
    public const string HooksDirectory = "hooks";
    public const string ZigLocalDirectory = "zig-local";
    public const string PackagesDirectory = "packages";

    private const string SourcesDirectory = "sources";
    private const string ZigDirectory = "zig";
    private const string ProbePrefix = "cdelta-zig-local-";
    private const int IdLength = 16;

    public static string CacheRoot(Func<string, string?> environment)
    {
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

    public static string FilesRoot(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), FilesDirectory);

    public static string FetchedSources(Func<string, string?> environment) => Path.Combine(CacheRoot(environment), SourcesDirectory);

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
