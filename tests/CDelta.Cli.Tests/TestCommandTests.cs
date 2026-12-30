using System.Text.Json;
using System.Xml.Linq;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class TestCommandTests
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int Listed = 12;

    [Fact]
    public void EveryTestIsReportedWithItsOutcomeAndTheTotals()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("test");

        CliResult result = Cli.RunIn(directory, "test", "test.csproj");

        Assert.Equal(Failure, result.Status);
        Assert.Contains("ok Sample.Asserts.Holds\n", result.Output, StringComparison.Ordinal);
        Assert.Contains("fail Sample.Asserts.Unequal\n", result.Output, StringComparison.Ordinal);
        Assert.Contains("assertion failed: expected a value other than 5", result.Output, StringComparison.Ordinal);
        Assert.Contains("panic: boom", result.Output, StringComparison.Ordinal);
        Assert.EndsWith("5 passed, 7 failed\n", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFilterSelectsTestsByName()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("test");

        CliResult one = Cli.RunIn(directory, "test", "test.csproj", "--filter", "Parsing.Pass");
        CliResult none = Cli.RunIn(directory, "test", "test.csproj", "--filter", "Nothing");

        Assert.Equal(Success, one.Status);
        Assert.Equal("ok Sample.Program.Parsing.Passes\n1 passed, 0 failed\n", one.Output);
        Assert.Equal("0 passed, 0 failed\n", none.Output);
    }

    [Fact]
    public void TheListGivesTheFileAndLineOfEveryTest()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("test");

        CliResult text = Cli.RunIn(directory, "test", "test.csproj", "--list");
        CliResult json = Cli.RunIn(directory, "test", "test.csproj", "--list", "--json");

        Assert.Equal(Success, text.Status);
        string[] lines = text.Output.TrimEnd('\n').Split('\n');
        Assert.Equal(Listed, lines.Length);
        Assert.EndsWith("Asserts.csz\t8", lines[0], StringComparison.Ordinal);
        using var first = JsonDocument.Parse(json.Output.Split('\n')[0]);
        Assert.Equal("Sample.Asserts.Holds", first.RootElement.GetProperty("name").GetString());
        Assert.Equal(8, first.RootElement.GetProperty("line").GetInt32());
    }

    [Fact]
    public void TheEventsAreJsonAndTheJunitReportCountsTheFailures()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("test");
        string report = workspace.Join("report.xml");

        CliResult result = Cli.RunIn(directory, "test", "test.csproj", "--json", "--report", "junit", report);

        Assert.Equal(Failure, result.Status);
        Assert.All(result.Output.TrimEnd('\n').Split('\n'), line => JsonDocument.Parse(line).Dispose());
        var document = XDocument.Load(report);
        XElement suite = document.Descendants("testsuite").Single();
        Assert.Equal("12", suite.Attribute("tests")!.Value);
        Assert.Equal("7", suite.Attribute("failures")!.Value);
        Assert.Equal(7, document.Descendants("failure").Count());
    }
}
