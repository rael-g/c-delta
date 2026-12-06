namespace CDelta.Conformance.Tests;

internal static class IsolatedBuild
{
    private const string CacheVariable = "XDG_CACHE_HOME";
    private const string WindowsCacheVariable = "LOCALAPPDATA";
    private const string CompilerCache = "cdelta";
    private const string ComptimeResults = "comptime";

    private static readonly Lazy<string> _shared = new(CreateShared);

    public static Func<string, string?> Environment(string directory)
    {
        string cache = Directory.CreateDirectory(Path.Combine(directory, CompilerCache)).FullName;
        string link = Path.Combine(cache, ComptimeResults);
        if (!Directory.Exists(link))
        {
            Directory.CreateSymbolicLink(link, _shared.Value);
        }

        return name => name is CacheVariable or WindowsCacheVariable ? directory : System.Environment.GetEnvironmentVariable(name);
    }

    private static string CreateShared()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-comptime").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(directory, true);
        return directory;
    }
}
