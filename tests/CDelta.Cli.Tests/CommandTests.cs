namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class CommandTests
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int InvalidInvocation = 2;

    [Fact]
    public void WithoutArgumentsTheUsageNamesEveryCommandAndTheStatusIsTwo()
    {
        CliResult result = Cli.Run();

        Assert.Equal(InvalidInvocation, result.Status);
        Assert.All(["build", "ir", "cache", "targets", "run", "test", "symbolize", "generate", "project", "lsp", "cimport", "refasm", "init", "toolchain", "version", "add", "remove", "recipe", "publish"], command => Assert.Contains("cdc " + command, result.Error, StringComparison.Ordinal));
    }

    [Fact]
    public void FetchIsAnUnknownCommand()
    {
        CliResult result = Cli.Run("fetch");

        Assert.Equal(Route.Unknown, CommandRoutes.Of(["fetch"]));
        Assert.Equal(InvalidInvocation, result.Status);
        Assert.DoesNotContain("cdc fetch", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("build", "--help")]
    public void HelpPrintsTheUsage(params string[] args)
    {
        CliResult result = Cli.Run(args);

        Assert.Equal(Success, result.Status);
        Assert.StartsWith("usage: cdc build", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("build", "--nonsense", "a.csz")]
    [InlineData("ir", "a.csz")]
    [InlineData("publish", "a.csproj")]
    [InlineData("project", "a.csproj")]
    [InlineData("project", "a.csproj", "--lang", "cobol", "--out", "d")]
    [InlineData("build", "a.csz", "--option", "novalue")]
    [InlineData("build", "a.csz", "-p:novalue")]
    [InlineData("add", "--linkage", "Sideways", "x")]
    [InlineData("add")]
    [InlineData("fmt", "--nonsense")]
    [InlineData("symbolize", "report")]
    public void AnInvalidInvocationIsStatusTwo(params string[] args) => Assert.Equal(InvalidInvocation, Cli.Run(args).Status);

    [Fact]
    public void TheVersionNamesEveryComponent()
    {
        CliResult result = Cli.Run("version");

        Assert.Equal(Success, result.Status);
        Assert.Equal(["cdc", "corelib", "roslyn", "libclang", "toolchain"], result.Output.TrimEnd('\n').Split('\n').Select(line => line[..line.IndexOf(' ', StringComparison.Ordinal)]));
    }

    [Fact]
    public void InfoPrintsTheVersionWithoutAskingDotnet()
    {
        var host = new RecordingHost();

        CliResult result = Cli.Run(host, "--info");

        Assert.Equal(Success, result.Status);
        Assert.StartsWith("cdc ", result.Output, StringComparison.Ordinal);
        Assert.Empty(host.Invocations);
    }

    [Theory]
    [InlineData("deps", "--outdated", "list package --outdated")]
    [InlineData("sln", "list", "sln list")]
    [InlineData("new", "gitignore", "new gitignore")]
    public void AWrappedCommandGoesToDotnet(string first, string second, string expected)
    {
        var host = new RecordingHost();

        CliResult result = Cli.Run(host, first, second);

        Assert.Equal(RecordingHost.ExitCode, result.Status);
        Assert.Equal(expected, string.Join(' ', Assert.Single(host.Invocations)));
    }

    [Theory]
    [InlineData("tool", "list")]
    [InlineData("msbuild", "-version")]
    [InlineData("sdk", "check")]
    public void ACommandThatOnlyRanDotnetIsUnknown(string first, string second)
    {
        var host = new RecordingHost();

        CliResult result = Cli.Run(host, first, second);

        Assert.Equal(Route.Unknown, CommandRoutes.Of([first, second]));
        Assert.Equal(InvalidInvocation, result.Status);
        Assert.Empty(host.Invocations);
    }

    [Theory]
    [InlineData("workload")]
    [InlineData("new", "webapi")]
    public void ARefusedCommandIsReportedWithItsReason(params string[] args)
    {
        CliResult result = Cli.Run(args);

        Assert.Equal(InvalidInvocation, result.Status);
        Assert.Contains("CD0016", result.Error, StringComparison.Ordinal);
        Assert.Contains("dotnet " + args[0], result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TargetsListsEveryTripleWithItsTier()
    {
        CliResult result = Cli.Run("targets");

        Assert.Equal(Success, result.Status);
        Assert.Contains("x86_64-linux-gnu tier 1\n", result.Output, StringComparison.Ordinal);
        Assert.Contains("x86_64-linux-musl tier 2\n", result.Output, StringComparison.Ordinal);
        Assert.Contains("thumbv6m-none-eabi tier 3\n", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void CMakeNamesThePackageDirectory()
    {
        CliResult result = Cli.Run("cmake");

        Assert.Equal(Success, result.Status);
        Assert.True(Directory.Exists(result.Output.Trim()), result.Output);
    }

    [Fact]
    public void TheToolchainOfATargetIsPrintedAsTextOrJson()
    {
        CliResult text = Cli.Run("toolchain", "--target", "x86_64-linux-gnu");
        CliResult json = Cli.Run("toolchain", "--target", "x86_64-linux-gnu.2.34", "--json");
        CliResult unknown = Cli.Run("toolchain", "--target", "riscv64-linux-gnu");

        Assert.Equal(Success, text.Status);
        Assert.StartsWith("target: x86_64-linux-gnu\n", text.Output, StringComparison.Ordinal);
        Assert.Contains("\nexecutable: ", text.Output, StringComparison.Ordinal);
        Assert.Contains("\"target\":\"x86_64-linux-gnu\"", json.Output.Replace(" ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(Failure, unknown.Status);
        Assert.Contains("CD0006", unknown.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCMakeToolchainFileIsWrittenAndNamed()
    {
        CliResult result = Cli.Run("toolchain", "--cmake");

        Assert.Equal(Success, result.Status);
        Assert.True(File.Exists(result.Output.Trim()), result.Output);
    }

    [Fact]
    public void InitWritesAProgramThatRefusesToBeInitializedTwice()
    {
        using var workspace = new Workspace();
        string directory = Directory.CreateDirectory(workspace.Join("fresh")).FullName;

        CliResult first = Cli.RunIn(directory, "init");
        CliResult again = Cli.RunIn(directory, "init");

        Assert.Equal(Success, first.Status);
        Assert.All(["fresh.csproj", "Program.csz", ".gitignore", Path.Combine(".vscode", "launch.json")], file => Assert.True(File.Exists(Path.Combine(directory, file)), file));
        Assert.Equal(Failure, again.Status);
        Assert.Contains("CD0001", again.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void InitOfALibraryNamesItsClassAfterTheDirectory()
    {
        using var workspace = new Workspace();
        string directory = Directory.CreateDirectory(workspace.Join("my-lib.core")).FullName;
        string digit = Directory.CreateDirectory(workspace.Join("2d")).FullName;

        Assert.Equal(Success, Cli.RunIn(directory, "init", "--lib").Status);
        Assert.Contains("public static class MyLibCore", File.ReadAllText(Path.Combine(directory, "Library.csz")), StringComparison.Ordinal);
        Assert.Equal(Failure, Cli.RunIn(digit, "init", "--lib").Status);
        Assert.False(File.Exists(Path.Combine(digit, "2d.csproj")));
    }

    [Fact]
    public void EveryDependencyAddedIsRemovedAgain()
    {
        using var workspace = new Workspace();
        string application = workspace.Project("app/app.csproj", "<OutputType>Exe</OutputType>");
        string original = File.ReadAllText(application);
        workspace.Project("lib/lib.csproj", "<OutputType>Library</OutputType>");
        workspace.Write("app/native/one.c", "int one(void) { return 1; }\n");
        workspace.Write("app/headers/one.h", "int one(void);\n");
        workspace.Write("app/vendored/shapes.c", "int shapes(void) { return 1; }\n");
        string directory = workspace.Join("app");

        foreach (string[] dependency in new string[][] { ["native/one.c"], ["native/*.s"], ["headers"], ["../lib"], ["vendored", "--name", "local"], ["--system", "zlib", "--linkage", "Dynamic"] })
        {
            Assert.Equal(Success, Cli.RunIn(directory, ["add", .. dependency]).Status);
        }

        string added = File.ReadAllText(application);
        Assert.All(
            ["<CSource Include=\"native/one.c\" />", "<AsmSource Include=\"native/*.s\" />", "<CIncludeDir Include=\"headers\" />", "<ProjectReference Include=\"../lib/lib.csproj\" />", "<SourceReference Include=\"local\" Path=\"vendored\" />", "<NativeLibrary Include=\"zlib\" PkgConfig=\"zlib\" Linkage=\"Dynamic\" />"],
            item => Assert.Contains(item, added, StringComparison.Ordinal));
        CliResult missing = Cli.RunIn(directory, "add", "--system", "cdelta-no-such-package");
        Assert.Equal(Failure, missing.Status);
        Assert.Contains("CD0001", missing.Error, StringComparison.Ordinal);

        foreach (string name in new[] { "native/one.c", "native/*.s", "headers", "../lib/lib.csproj", "local", "zlib" })
        {
            Assert.Equal(Success, Cli.RunIn(directory, "remove", name).Status);
        }

        Assert.Equal(original, File.ReadAllText(application));
    }

    [Fact]
    public void DependenciesOfASingleFileAreDirectivesThatRemoveRestores()
    {
        using var workspace = new Workspace();
        const string Original = "#!/usr/bin/env cdc\nusing Std;\n";
        string tool = workspace.Write("tool.csz", Original);
        workspace.Write("native/one.c", "int one(void) { return 1; }\n");
        workspace.Write("headers/one.h", "int one(void);\n");

        foreach (string dependency in new[] { "native/one.c", "headers", "Some.Package@1.2.3" })
        {
            Assert.Equal(Success, Cli.RunIn(workspace.Root, "add", "--file", "tool.csz", dependency).Status);
        }

        Assert.Equal(Success, Cli.RunIn(workspace.Root, "add", "--file", "tool.csz", "--system", "zlib").Status);
        string added = File.ReadAllText(tool);
        Assert.All(["#:property CSource=native/one.c\n", "#:property CIncludeDir=headers\n", "#:package Some.Package@1.2.3\n", "#:property NativePkgConfig=zlib\n"], line => Assert.Contains(line, added, StringComparison.Ordinal));

        foreach (string name in new[] { "native/one.c", "headers", "Some.Package", "zlib" })
        {
            Assert.Equal(Success, Cli.RunIn(workspace.Root, "remove", "--file", "tool.csz", name).Status);
        }

        Assert.Equal(Original, File.ReadAllText(tool));
    }

    [Fact]
    public void ARecipeOfAnUnknownNameIsAnError()
    {
        using var workspace = new Workspace();

        CliResult result = Cli.RunIn(workspace.Root, "recipe", "cdelta-no-such-recipe");

        Assert.Equal(Failure, result.Status);
        Assert.Contains("error", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCacheListsItsSizesAndCleanKeepsTheSources()
    {
        using var workspace = new Workspace();
        string cache = workspace.Join("cache");
        workspace.Write("cache/cdelta/sources/fetched/file", "data\n");
        workspace.Write("cache/cdelta/objects/entry", "data\n");
        string? previous = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
        Environment.SetEnvironmentVariable("XDG_CACHE_HOME", cache);
        try
        {
            CliResult listing = Cli.RunIn(workspace.Root, "cache");
            CliResult cleaned = Cli.RunIn(workspace.Root, "cache", "clean");

            Assert.Contains("user objects: 5 B\n", listing.Output, StringComparison.Ordinal);
            Assert.Contains("user sources: 5 B (kept)\n", listing.Output, StringComparison.Ordinal);
            Assert.Contains("user objects: 0 B\n", cleaned.Output, StringComparison.Ordinal);
            Assert.Contains("user sources: 5 B (kept)\n", cleaned.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("project ", listing.Output, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("XDG_CACHE_HOME", previous);
        }
    }
}
