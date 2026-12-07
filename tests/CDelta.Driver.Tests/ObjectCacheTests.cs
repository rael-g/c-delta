using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class ObjectCacheTests
{
    private const string Triple = "x86_64-linux-gnu";

    [Theory]
    [InlineData("native")]
    [InlineData("x86_64-linux-gnu.2.34")]
    public void ATargetTextZigReceivesNeverSharesAnEntryWithAnotherOne(string requested)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        string source = Path.Combine(directory, "a.c");
        File.WriteAllText(source, "int x;");
        var runner = new CountingRunner();
        var plain = new ZigProvider(runner, "zig");
        var specific = new ZigProvider(runner, "zig", requested);
        var request = new CompileRequest(source, Path.Combine(directory, "a.o"), Triple, OptimizeMode.Debug, [], []);

        new ObjectCache(Path.Combine(directory, "cache"), plain, "0.16.0").Compile(request);
        new ObjectCache(Path.Combine(directory, "cache"), specific, "0.16.0").Compile(request);

        Assert.Equal(2, runner.Compiles);
    }

    [Fact]
    public void TheSameTargetTextSharesItsEntry()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        string source = Path.Combine(directory, "a.c");
        File.WriteAllText(source, "int x;");
        var runner = new CountingRunner();
        var request = new CompileRequest(source, Path.Combine(directory, "a.o"), Triple, OptimizeMode.Debug, [], []);

        new ObjectCache(Path.Combine(directory, "cache"), new ZigProvider(runner, "zig", "native"), "0.16.0").Compile(request);
        new ObjectCache(Path.Combine(directory, "cache"), new ZigProvider(runner, "zig", "native"), "0.16.0").Compile(request);

        Assert.Equal(1, runner.Compiles);
    }

    private sealed class CountingRunner : IProcessRunner
    {
        public int Compiles { get; private set; }

        public ToolResult Run(string executable, IReadOnlyList<string> arguments)
        {
            Compiles++;
            File.WriteAllText(arguments[^1], "object");
            return new ToolResult(0, string.Empty, string.Empty, string.Empty);
        }
    }
}
