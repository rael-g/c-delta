namespace CDelta.Conformance.Tests;

internal static class IsolatedBuild
{
    private const string CacheVariable = "XDG_CACHE_HOME";
    private const string WindowsCacheVariable = "LOCALAPPDATA";
    private const string CompilerCache = "cdelta";
    private const string ComptimeResults = "comptime";
    private const string CompiledObjects = "objects";
    private const string ZigGlobal = "zig";

    private static readonly Lazy<string> _sharedResults = new(() => CreateShared("cdelta-comptime"));
    private static readonly Lazy<string> _sharedObjects = new(() => CreateShared("cdelta-objects"));
    private static readonly Lazy<string> _sharedZig = new(() => CreateShared("cdelta-zig"));

    public static Func<string, string?> Environment(string directory)
    {
        string cache = Directory.CreateDirectory(Path.Combine(directory, CompilerCache)).FullName;
        Share(cache, ComptimeResults, _sharedResults.Value);
        Share(cache, CompiledObjects, _sharedObjects.Value);
        Share(cache, ZigGlobal, _sharedZig.Value);

        return name => name is CacheVariable or WindowsCacheVariable ? directory : System.Environment.GetEnvironmentVariable(name);
    }

    private static void Share(string cache, string name, string target)
    {
        string link = Path.Combine(cache, name);
        if (!Directory.Exists(link))
        {
            Directory.CreateSymbolicLink(link, target);
        }
    }

    private static string CreateShared(string prefix)
    {
        string directory = Directory.CreateTempSubdirectory(prefix).FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(directory, true);
        return directory;
    }
}
