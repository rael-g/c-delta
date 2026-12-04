namespace CDelta.Conformance.Tests;

internal static class IsolatedBuild
{
    private const string CacheVariable = "XDG_CACHE_HOME";

    public static Func<string, string?> Environment(string directory) =>
        name => name == CacheVariable ? directory : System.Environment.GetEnvironmentVariable(name);
}
