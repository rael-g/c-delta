using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class SourceCacheTests
{
    private static readonly Dictionary<string, string> _tipsOnly = new()
    {
        ["GIT_CONFIG_COUNT"] = "1",
        ["GIT_CONFIG_KEY_0"] = "protocol.version",
        ["GIT_CONFIG_VALUE_0"] = "0",
    };

    [Fact]
    public void ACommitTheServerDoesNotServeByNameComesThroughTheRefs()
    {
        string repository = Directory.CreateTempSubdirectory("cdelta-repository").FullName;
        Git(repository, "init", "--quiet");
        File.WriteAllText(Path.Combine(repository, "value.c"), "int first;\n");
        Commit(repository);
        string first = Git(repository, "rev-parse", "HEAD").Trim();
        File.WriteAllText(Path.Combine(repository, "value.c"), "int second;\n");
        Commit(repository);

        string content = Add(new EnvironmentRunner(_tipsOnly), "git+" + new Uri(repository).AbsoluteUri + "#" + first);

        Assert.Equal("int first;\n", File.ReadAllText(Path.Combine(content, "value.c")));
    }

    private static string Add(IProcessRunner runner, string url)
    {
        string cache = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        string? content = SourceCache.Add(runner, url, name => name == BuildPaths.CacheVariable ? cache : null, out _, out string? failure);
        Assert.True(content is not null, failure);
        return content;
    }

    private static void Commit(string repository)
    {
        Git(repository, "add", "--all");
        Git(repository, "-c", "user.name=test", "-c", "user.email=test@localhost", "commit", "--quiet", "--message", "content");
    }

    private static string Git(string repository, params string[] arguments)
    {
        ToolResult result = new ProcessRunner().Run("git", ["-C", repository, .. arguments]);
        Assert.True(result.ExitCode == 0, result.StandardError);
        return result.StandardOutput;
    }

    private sealed class EnvironmentRunner(IReadOnlyDictionary<string, string> environment) : IProcessRunner
    {
        public ToolResult Run(string executable, IReadOnlyList<string> arguments) => new ProcessRunner().Run(executable, arguments, environment);
    }
}
