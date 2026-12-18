using System.Text.Json.Nodes;

namespace CDelta.Cli.Tests;

public sealed class LensCommandRunnerTests
{
    private const int TestExit = 3;
    private const string Project = "/work/app/app.csproj";

    private static (JsonObject Result, List<string> Lines, List<(string[] Arguments, string Directory)> Starts) Execute(string command, params string[] arguments)
    {
        var starts = new List<(string[], string)>();
        var lines = new List<string>();
        var runner = new LensCommandRunner((started, directory, output) =>
        {
            starts.Add(([.. started], directory));
            output("first");
            output("second");
            return TestExit;
        });
        return (runner.Execute(command, new JsonArray([.. arguments.Select(argument => (JsonNode)argument)]), lines.Add), lines, starts);
    }

    [Fact]
    public void RunStartsCdcRunOnTheProjectAndReturnsItsExitCode()
    {
        (JsonObject result, List<string> lines, List<(string[] Arguments, string Directory)> starts) = Execute("cdelta.run", Project);

        Assert.Equal(TestExit, result["exitCode"]!.GetValue<int>());
        Assert.Equal(["run", Project], starts.Single().Arguments);
        Assert.Equal("/work/app", starts.Single().Directory);
        Assert.Equal(["first", "second"], lines);
    }

    [Fact]
    public void TestStartsCdcTestFilteredByTheExactName()
    {
        (JsonObject result, _, List<(string[] Arguments, string Directory)> starts) = Execute("cdelta.test", Project, "Sample.Parse.Plain");

        Assert.Equal(TestExit, result["exitCode"]!.GetValue<int>());
        Assert.Equal(["test", Project, "--filter", "Sample.Parse.Plain"], starts.Single().Arguments);
    }

    [Fact]
    public void DebugAsksTheClientForASessionAndStartsNothing()
    {
        (JsonObject program, _, List<(string[] Arguments, string Directory)> first) = Execute("cdelta.debug", Project);
        (JsonObject test, _, List<(string[] Arguments, string Directory)> second) = Execute("cdelta.debugTest", Project, "Sample.Parse.Plain");

        Assert.Equal(Project, program["debug"]!["program"]!.GetValue<string>());
        Assert.Null(program["debug"]!["test"]);
        Assert.Equal("Sample.Parse.Plain", test["debug"]!["test"]!.GetValue<string>());
        Assert.Empty(first);
        Assert.Empty(second);
    }

    [Fact]
    public void ATestCommandWithoutANameIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Execute("cdelta.test", Project));
        Assert.Throws<ArgumentException>(() => Execute("cdelta.run"));
    }
}
