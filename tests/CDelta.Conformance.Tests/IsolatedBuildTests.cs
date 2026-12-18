using CDelta.Driver;

namespace CDelta.Conformance.Tests;

public sealed class IsolatedBuildTests
{
    [Fact]
    public void CasesShareTheirObjectsAndKeepTheirOwnFiles()
    {
        string first = Directory.CreateTempSubdirectory("cdelta-isolated").FullName;
        string second = Directory.CreateTempSubdirectory("cdelta-isolated").FullName;
        try
        {
            Func<string, string?> one = IsolatedBuild.Environment(first);
            Func<string, string?> other = IsolatedBuild.Environment(second);

            Assert.Equal(Resolved(BuildPaths.CompiledObjects(one)), Resolved(BuildPaths.CompiledObjects(other)));
            Assert.Equal(Resolved(BuildPaths.ComptimeResults(one)), Resolved(BuildPaths.ComptimeResults(other)));
            Assert.NotEqual(Resolved(BuildPaths.FilesRoot(one)), Resolved(BuildPaths.FilesRoot(other)));
        }
        finally
        {
            Directory.Delete(first, true);
            Directory.Delete(second, true);
        }
    }

    private static string Resolved(string path) =>
        Directory.Exists(path) ? Directory.ResolveLinkTarget(path, true)?.FullName ?? Path.GetFullPath(path) : Path.GetFullPath(path);
}
