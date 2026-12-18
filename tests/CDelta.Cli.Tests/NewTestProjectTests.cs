using CDelta.Toolchain;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class NewTestProjectTests
{
    private const int HostExit = 7;
    private const int Success = 0;
    private const int Failure = 1;

    [Fact]
    public void ATestProjectReferencesTheProjectUnderTestAndHoldsOnePassingTest()
    {
        using var sample = new Sample();
        Directory.CreateDirectory(Path.Combine(sample.Directory, "lib"));
        File.WriteAllText(Path.Combine(sample.Directory, "lib", "lib.csproj"), "<Project />");

        Assert.Equal(Success, Run(sample.Directory, "new", "test", "-o", "checks", "--project", "lib"));

        string project = File.ReadAllText(Path.Combine(sample.Directory, "checks", "checks.csproj"));
        Assert.Contains("<IsTestProject>true</IsTestProject>", project, StringComparison.Ordinal);
        Assert.Contains("<ProjectReference Include=\"../lib/lib.csproj\" />", project, StringComparison.Ordinal);
        string tests = File.ReadAllText(Path.Combine(sample.Directory, "checks", "Tests.csz"));
        Assert.Equal(1, tests.Split("[Test]").Length - 1);
    }

    [Fact]
    public void TheProjectFileIsNamedAfterTheNameWhenGiven()
    {
        using var sample = new Sample();

        Assert.Equal(Success, Run(sample.Directory, "new", "test", "-n", "Checks"));

        Assert.True(File.Exists(Path.Combine(sample.Directory, "Checks.csproj")));
        Assert.DoesNotContain("ProjectReference", File.ReadAllText(Path.Combine(sample.Directory, "Checks.csproj")), StringComparison.Ordinal);
    }

    [Fact]
    public void ADirectoryThatHoldsAProjectFileIsAnError()
    {
        using var sample = new Sample();
        File.WriteAllText(Path.Combine(sample.Directory, "existing.csproj"), "<Project />");
        var error = new StringWriter();
        TextWriter previous = Console.Error;
        string mode = DiagnosticStream.Mode;
        Console.SetError(error);
        DiagnosticStream.Mode = "never";
        try
        {
            Assert.Equal(Failure, Run(sample.Directory, "new", "test"));
        }
        finally
        {
            Console.SetError(previous);
            DiagnosticStream.Mode = mode;
        }

        Assert.Contains("error CD0001", error.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(sample.Directory, "Tests.csz")));
    }

    private static int Run(string directory, params string[] args)
    {
        string previous = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(directory);
        try
        {
            return Program.Dispatch(args, new ProcessRunner(), new RefusingHost());
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }
    }

    private sealed class RefusingHost : IDotnetHost
    {
        public int Run(IReadOnlyList<string> arguments) => HostExit;
    }

    private sealed class Sample : IDisposable
    {
        public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("cdc-new-test").FullName;

        public void Dispose() => System.IO.Directory.Delete(Directory, true);
    }
}
