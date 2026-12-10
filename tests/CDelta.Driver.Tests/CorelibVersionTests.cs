using System.Diagnostics;
using CDelta.Driver;

namespace CDelta.Driver.Tests;

public sealed class CorelibVersionTests
{
    private const string BuildVersion = "0.1.0-rc.3";

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CDelta.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("the repository root was not found");
    }

    [Fact]
    public void TheCorelibCarriesTheVersionOfTheBuild()
    {
        string output = Directory.CreateTempSubdirectory("cdelta-corelib-version").FullName;
        string project = Path.Combine(RepositoryRoot(), "lib", "corelib", "CDelta.Corelib.csproj");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { "build", project, $"-p:Version={BuildVersion}", $"-p:ArtifactsPath={Path.Combine(output, "artifacts")}", "-o", output, "-nologo" })
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        string log = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, log);

        string corelib = Path.Combine(output, "CDelta.Corelib.dll");

        Assert.True(LibraryLocator.CorelibMatchesCompiler(corelib, new Version(0, 1, 0, 0)));
    }
}
