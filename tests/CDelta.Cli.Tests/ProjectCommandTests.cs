namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class ProjectCommandTests
{
    private const int Success = 0;
    private const int Failure = 1;
    private const string Project = "projection-probe.csproj";

    [Fact]
    public void TheCommittedSurfacesAreCheckedAndAChangedOneIsShownAsADifference()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("projection-probe");
        string surface = Path.Combine(directory, "Probe.surface");

        CliResult committed = Cli.RunIn(directory, "project", Project, "--check");
        File.WriteAllText(surface, "stale\n");
        CliResult stale = Cli.RunIn(directory, "project", Project, "--check");
        CliResult written = Cli.RunIn(directory, "project", Project, "--surface");
        CliResult again = Cli.RunIn(directory, "project", Project, "--check");

        Assert.True(committed.Status == Success, committed.Error);
        Assert.Equal(Failure, stale.Status);
        Assert.Contains("Probe.surface differs from the one the build projects", stale.Error, StringComparison.Ordinal);
        Assert.Contains("- stale\n", stale.Error, StringComparison.Ordinal);
        Assert.Equal(Success, written.Status);
        Assert.True(again.Status == Success, again.Error);
    }

    [Theory]
    [InlineData("csharp", "Probe.cs", "Probe.Raw.cs")]
    [InlineData("zig", "probe.zig", "probe.raw.zig")]
    public void TheLanguageFilesAreWrittenCheckedAndKeptInStep(string language, string source, string raw)
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("projection-probe");
        string output = workspace.Join("generated");
        string[] arguments = ["project", Project, "--lang", language, "--out", output];

        CliResult missing = Cli.RunIn(directory, [.. arguments, "--check"]);
        CliResult written = Cli.RunIn(directory, arguments);
        CliResult checkedAfter = Cli.RunIn(directory, [.. arguments, "--check"]);
        File.AppendAllText(Path.Combine(output, source), "changed\n");
        CliResult changed = Cli.RunIn(directory, [.. arguments, "--check"]);

        Assert.Equal(Failure, missing.Status);
        Assert.Contains(source + " is missing", missing.Error, StringComparison.Ordinal);
        Assert.True(written.Status == Success, written.Error);
        Assert.All([source, raw, ProjectionDirectory.IndexName], name => Assert.True(File.Exists(Path.Combine(output, name)), name));
        Assert.True(checkedAfter.Status == Success, checkedAfter.Error);
        Assert.Equal(Failure, changed.Status);
        Assert.Contains(source + " differs from the one this run writes", changed.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void AFileTheIndexHoldsAndTheRunNoLongerWritesIsRemovedButNotOneOutsideTheDirectory()
    {
        using var workspace = new Workspace();
        string output = Directory.CreateDirectory(workspace.Join("generated")).FullName;
        string stale = workspace.Write("generated/stale.cs", "old\n");
        string outside = workspace.Write("outside.cs", "keep\n");
        workspace.Write("generated/" + ProjectionDirectory.IndexName, "stale.cs\n../outside.cs\n");
        var files = new Dictionary<string, string> { ["new.cs"] = "new\n" };

        int checking = ProjectionDirectory.Run(output, files, true);
        int writing = ProjectionDirectory.Run(output, files, false);

        Assert.Equal(Failure, checking);
        Assert.Equal(Success, writing);
        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(outside));
        Assert.Equal("new.cs\n", File.ReadAllText(Path.Combine(output, ProjectionDirectory.IndexName)));
    }

    [Fact]
    public void ARefusalThatIsNewIsNamedByTheCheck()
    {
        using var workspace = new Workspace();
        workspace.Write("out/Lib.csharp.refusals", "skip one: layout\n");
        var files = new Dictionary<string, string> { ["Lib.csharp.refusals"] = "skip one: layout\nskip two: ann.text\n" };
        TextWriter previous = Console.Error;
        using var error = new StringWriter();
        Console.SetError(error);
        try
        {
            Assert.Equal(Failure, ProjectionDirectory.Run(workspace.Join("out"), files, true));
        }
        finally
        {
            Console.SetError(previous);
        }

        Assert.Contains("  refused now: two: ann.text\n", error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("refused now: one", error.ToString(), StringComparison.Ordinal);
    }
}
