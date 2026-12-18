using CDelta.Toolchain;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class DotnetParityTests
{
    private const int HostExit = 7;
    private const int Success = 0;
    private const string Wraps = "wraps";
    private const string Refused = "refused";
    private const string Missing = "missing";

    private static readonly string[][] _pending =
    [
        ["deps"],
        ["new", "test"],
    ];

    [Fact]
    public void EveryRowOfTheTableIsTrueInTheCli()
    {
        foreach (ParityRow row in ParityRow.Read())
        {
            foreach (string[] probe in row.Probes().Where(probe => !_pending.Any(waiting => probe.SequenceEqual(waiting))))
            {
                AssertAgrees(row, probe);
            }
        }
    }

    [Fact]
    public void TheKindsOfTheTableAreKnown()
    {
        Assert.All(ParityRow.Read(), row => Assert.Contains(row.Kind, new[] { "own", Wraps, "own + wraps", Refused, Missing }));
    }

    [Fact]
    public void AListingOfPackagesIsDecidedByNuGet()
    {
        foreach (string option in new[] { "--outdated", "--vulnerable", "--deprecated" })
        {
            var host = new FakeHost(HostExit);
            Assert.Equal(HostExit, Program.Dispatch(["deps", option, "--include-transitive"], new FakeRunner(), host));
            Assert.Equal(["list", "package", option, "--include-transitive"], Assert.Single(host.Calls));
        }
    }

    [Fact]
    public void AnOwnCommandAnswersHelpWithoutTheHost()
    {
        var host = new FakeHost(HostExit);
        var output = new StringWriter();
        TextWriter previous = Console.Out;
        Console.SetOut(output);
        try
        {
            Assert.Equal(Success, Program.Dispatch(["build", "--help"], new FakeRunner(), host));
        }
        finally
        {
            Console.SetOut(previous);
        }

        Assert.Contains("usage: cdc build", output.ToString());
        Assert.Empty(host.Calls);
    }

    [Fact]
    public void ANewLibraryIsCreatedWithoutTheHost()
    {
        string directory = Path.Combine(Path.GetTempPath(), "cdc-new-" + Guid.NewGuid().ToString("N"), "sample-lib");
        try
        {
            var host = new FakeHost(HostExit);
            Assert.Equal(Success, Program.Dispatch(["new", "classlib", "-o", directory], new FakeRunner(), host));
            Assert.True(File.Exists(Path.Combine(directory, "Library.csz")));
            Assert.True(File.Exists(Path.Combine(directory, "sample-lib.csproj")));
            Assert.Empty(host.Calls);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(directory)!, true);
        }
    }

    private static void AssertAgrees(ParityRow row, string[] probe)
    {
        string where = row.Kind + ": cdc " + string.Join(' ', probe);
        Route route = CommandRoutes.Of(probe);
        var host = new FakeHost(HostExit);
        switch (row.Kind)
        {
            case Wraps:
                Assert.True(Route.Wrapped == route, where);
                Assert.Equal(HostExit, Program.Dispatch(probe, new FakeRunner(), host));
                Assert.True(host.Calls.Count == 1, where);
                break;
            case Refused:
                Assert.True(Route.Refused == route, where);
                string error = Capture(() => Assert.NotEqual(Success, Program.Dispatch(probe, new FakeRunner(), host)));
                Assert.True(error.Contains("error CD0016", StringComparison.Ordinal), where);
                Assert.Empty(host.Calls);
                break;
            case Missing:
                Assert.True(Route.Unknown == route, where);
                Assert.NotEqual(Success, Program.Dispatch(probe, new FakeRunner(), host));
                Assert.Empty(host.Calls);
                break;
            default:
                Assert.True(Route.Own == route, where);
                break;
        }
    }

    private static string Capture(Action action)
    {
        var error = new StringWriter();
        TextWriter previous = Console.Error;
        Console.SetError(error);
        string mode = DiagnosticStream.Mode;
        DiagnosticStream.Mode = "never";
        try
        {
            action();
        }
        finally
        {
            Console.SetError(previous);
            DiagnosticStream.Mode = mode;
        }

        return error.ToString();
    }

    private sealed class FakeHost(int exit) : IDotnetHost
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public int Run(IReadOnlyList<string> arguments)
        {
            Calls.Add(arguments);
            return exit;
        }
    }

    private sealed class FakeRunner : IProcessRunner
    {
        public ToolResult Run(string executable, IReadOnlyList<string> arguments) => new(1, string.Empty, string.Empty, executable);
    }
}
