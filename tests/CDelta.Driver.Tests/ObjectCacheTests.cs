using CDelta.Core;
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

        new ObjectCache(Path.Combine(directory, "cache"), plain, "0.16.0", "cdc-test").Compile(request);
        new ObjectCache(Path.Combine(directory, "cache"), specific, "0.16.0", "cdc-test").Compile(request);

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

        new ObjectCache(Path.Combine(directory, "cache"), new ZigProvider(runner, "zig", "native"), "0.16.0", "cdc-test").Compile(request);
        new ObjectCache(Path.Combine(directory, "cache"), new ZigProvider(runner, "zig", "native"), "0.16.0", "cdc-test").Compile(request);

        Assert.Equal(1, runner.Compiles);
    }

    [Fact]
    public void ABuildOfTheSameTextAtAnotherPathTakesTheObjectFromTheCache()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        var runner = new CountingRunner();
        string cache = Path.Combine(directory, "cache");

        Compile(runner, cache, directory, "first", "int x;");
        Compile(runner, cache, directory, "second", "int x;");

        Assert.Equal(1, runner.Compiles);
        Assert.Equal(File.ReadAllBytes(Path.Combine(directory, "first.o")), File.ReadAllBytes(Path.Combine(directory, "second.o")));
    }

    [Fact]
    public void AnythingTheObjectDependsOnMakesAMiss()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        var runner = new CountingRunner();
        string cache = Path.Combine(directory, "cache");
        var variants = new Func<CompileRequest, CompileRequest>[]
        {
            request => request with { Target = "aarch64-linux-gnu" },
            request => request with { Mode = OptimizeMode.ReleaseFast },
            request => request with { Defines = ["FEATURE"] },
            request => request with { IncludeDirectories = [directory] },
            request => request with { ExtraFlags = ["-Wall"] },
            request => request with { SharedLibrary = true },
            request => request with { FramePointers = true },
        };

        Compile(runner, cache, directory, "base", "int x;");
        foreach (Func<CompileRequest, CompileRequest> change in variants)
        {
            int before = runner.Compiles;
            Compile(runner, cache, directory, "variant", "int x;", change);
            Assert.Equal(before + 1, runner.Compiles);
        }

        Compile(runner, cache, directory, "text", "int y;");
        Compile(runner, cache, directory, "identity", "int x;", compilerVersion: "cdc-other");
        Compile(runner, cache, directory, "toolchain", "int x;", toolchainVersion: "0.17.0");
        Assert.Equal(1 + variants.Length + 3, runner.Compiles);
    }

    [Fact]
    public void BuildsAtTheSameTimeIntoAnEmptyCacheAllSucceedAndLeaveIntactObjects()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        string cache = Path.Combine(directory, "cache");
        var runner = new CountingRunner(TimeSpan.FromMilliseconds(50));
        const int Builders = 8;
        const int StaggerMilliseconds = 9;

        Parallel.For(0, Builders, new ParallelOptions { MaxDegreeOfParallelism = Builders }, index =>
        {
            Thread.Sleep(index * StaggerMilliseconds);
            ToolResult result = Compile(runner, cache, directory, "parallel" + index, "int x;");
            Assert.Equal(0, result.ExitCode);
        });

        int compiles = runner.Compiles;
        Compile(runner, cache, directory, "after", "int x;");
        Assert.Equal(compiles, runner.Compiles);
        for (int index = 0; index < Builders; index++)
        {
            Assert.Equal(CountingRunner.Content, File.ReadAllText(Path.Combine(directory, "parallel" + index + ".o")));
        }

        Assert.Equal(CountingRunner.Content, File.ReadAllText(Path.Combine(directory, "after.o")));
        Assert.DoesNotContain(Directory.EnumerateFileSystemEntries(cache), entry => entry.Contains(".tmp-", StringComparison.Ordinal));
    }

    [Fact]
    public void ADamagedEntryIsCompiledAgainAndRepaired()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        var runner = new CountingRunner();
        string cache = Path.Combine(directory, "cache");
        Compile(runner, cache, directory, "first", "int x;");
        foreach (string built in Directory.EnumerateFiles(cache, "object", SearchOption.AllDirectories))
        {
            File.AppendAllText(built, "damage");
        }

        Compile(runner, cache, directory, "second", "int x;");
        Compile(runner, cache, directory, "third", "int x;");

        Assert.Equal(2, runner.Compiles);
        Assert.Equal(CountingRunner.Content, File.ReadAllText(Path.Combine(directory, "third.o")));
    }

    [Fact]
    public void EntriesUnreadForTheLimitAreEvictedAndTheCacheIsListed()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        Func<string, string?> environment = name => name == BuildPaths.CacheVariable ? directory : null;
        string cache = BuildPaths.CompiledObjects(environment);
        var runner = new CountingRunner();
        Compile(runner, cache, directory, "old", "int old;");
        Compile(runner, cache, directory, "kept", "int kept;");
        string[] entries = [.. Directory.EnumerateDirectories(cache)];
        DateTime abandoned = DateTime.UtcNow - CacheEviction.UnreadLimit - TimeSpan.FromDays(1);
        foreach (string entry in entries)
        {
            Directory.SetLastWriteTimeUtc(entry, abandoned);
            Directory.SetLastAccessTimeUtc(entry, abandoned);
        }

        Compile(runner, cache, directory, "read", "int kept;");
        CacheDirectories.EvictUnread(environment);

        Assert.Single(Directory.EnumerateDirectories(cache));
        CacheEntry listed = Assert.Single(CacheDirectories.User(environment), cache => cache.Name == "objects");
        Assert.True(listed.Cleaned);
        Assert.True(listed.Size > 0);
        CacheDirectories.Clean([listed]);
        Assert.Equal(0, listed.Size);
    }

    [Fact]
    public void ToolchainFilesAreAUserCacheThatCleanEmpties()
    {
        string directory = Path.Combine(Path.GetTempPath(), "cdelta-toolchain-cache-" + Guid.NewGuid().ToString("N"));
        Func<string, string?> environment = name => name == BuildPaths.CacheVariable ? directory : null;
        try
        {
            Directory.CreateDirectory(Path.Combine(BuildPaths.Toolchains(environment), "0123456789abcdef"));
            File.WriteAllText(Path.Combine(BuildPaths.Toolchains(environment), "0123456789abcdef", "toolchain.cmake"), "set()");

            string abandoned = Path.Combine(BuildPaths.Toolchains(environment), "fedcba9876543210");
            Directory.CreateDirectory(abandoned);
            DateTime old = DateTime.UtcNow - CacheEviction.UnreadLimit - TimeSpan.FromDays(1);
            Directory.SetLastWriteTimeUtc(abandoned, old);
            Directory.SetLastAccessTimeUtc(abandoned, old);
            CacheDirectories.EvictUnread(environment);
            Assert.False(Directory.Exists(abandoned));
            Assert.Single(Directory.EnumerateDirectories(BuildPaths.Toolchains(environment)));

            CacheEntry listed = Assert.Single(CacheDirectories.User(environment), cache => cache.Name == "toolchains");
            Assert.Equal(CacheDirectories.UserScope, listed.Scope);
            Assert.True(listed.Cleaned);
            Assert.True(listed.Size > 0);
            CacheDirectories.Clean([listed]);
            Assert.Equal(0, listed.Size);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static ToolResult Compile(CountingRunner runner, string cache, string directory, string name, string text, Func<CompileRequest, CompileRequest>? change = null, string compilerVersion = "cdc-test", string toolchainVersion = "0.16.0")
    {
        string source = Path.Combine(directory, name + ".c");
        File.WriteAllText(source, text);
        var request = new CompileRequest(source, Path.Combine(directory, name + ".o"), Triple, OptimizeMode.Debug, [], []);
        Directory.CreateDirectory(cache);
        return new ObjectCache(cache, new ZigProvider(runner, "zig", "native"), toolchainVersion, compilerVersion).Compile(change is null ? request : change(request));
    }

    private sealed class CountingRunner(TimeSpan? duration = null) : IProcessRunner
    {
        public const string Content = "object";

        private int _compiles;

        public int Compiles => _compiles;

        public ToolResult Run(string executable, IReadOnlyList<string> arguments)
        {
            Interlocked.Increment(ref _compiles);
            if (duration is { } slow)
            {
                Thread.Sleep(slow);
            }

            File.WriteAllText(arguments[^1], Content);
            return new ToolResult(0, string.Empty, string.Empty, string.Empty);
        }
    }
}
