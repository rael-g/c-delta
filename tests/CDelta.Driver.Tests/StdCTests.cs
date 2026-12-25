using System.Xml.Linq;
using CDelta.Driver;
using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class StdCTests
{
    private const string SourcePattern = "**\\*.c";

    private static string Std => Path.Combine(GoldenFile.RepositoryRoot(), "lib", "std");

    private static BuildResult Build(string source)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-driver").FullName;
        string path = Path.Combine(directory, "Program.cs");
        File.WriteAllText(path, source);
        var options = new CompilerOptions([path], "native", "Debug", Path.Combine(directory, "out"), "auto", false, null, false, false);
        return new BuildPipeline(new ProcessRunner(), Environment.GetEnvironmentVariable).Build(options);
    }

    [Fact]
    public void AProgramThatHashesCarriesTheCOfTheStd()
    {
        BuildResult result = Build("using System; using Std; static unsafe class P { static void Main() { byte* storage = stackalloc byte[32]; SHA256.HashData(\"a\"u8, new Span<byte>(storage, 32)); } }");

        Assert.True(result.ExitCode == 0, string.Join("\n", result.Messages));
        Assert.True(result.CarriesStdC);
    }

    [Fact]
    public void AProgramThatDoesNotHashCarriesNone()
    {
        BuildResult result = Build("static class P { static void Main() { } }");

        Assert.True(result.ExitCode == 0, string.Join("\n", result.Messages));
        Assert.False(result.CarriesStdC);
    }

    [Theory]
    [InlineData("x86_64-linux-gnu", OptimizeMode.Debug)]
    [InlineData("x86_64-linux-gnu", OptimizeMode.ReleaseFast)]
    [InlineData("x86_64-windows-gnu", OptimizeMode.Debug)]
    [InlineData("x86_64-windows-gnu", OptimizeMode.ReleaseFast)]
    public void TheListedNamesAreThoseTheCOfTheStdDefines(string target, OptimizeMode mode)
    {
        var runner = new ProcessRunner();
        var zig = new ZigProvider(runner, Environment.GetEnvironmentVariable("CDELTA_ZIG") ?? PathSearch.Find("zig")!);
        string directory = Directory.CreateTempSubdirectory("cdelta-driver").FullName;
        List<string> objects = [];
        foreach (string source in LibraryLocator.StdCSources(Std))
        {
            string compiled = Path.Combine(directory, Path.GetFileNameWithoutExtension(source) + ".o");
            ToolResult built = zig.Compile(new CompileRequest(source, compiled, target, mode, LibraryLocator.StdCIncludeDirectories(Std), []));
            Assert.True(built.ExitCode == 0, built.StandardError);
            objects.Add(compiled);
        }

        ToolResult names = runner.Run("llvm-nm", ["--defined-only", "--extern-only", "--format=just-symbols", .. objects]);

        Assert.True(names.ExitCode == 0, names.StandardError);
        Assert.Equal(
            File.ReadAllLines(LibraryLocator.StdCSymbols(Std)),
            names.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(line => !line.EndsWith(':') && !line.StartsWith('.'))
                .Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheStdProjectListsTheCThatProgramsCompile()
    {
        var project = XElement.Load(Path.Combine(Std, "CDelta.Std.csproj"));
        string[] sources = [.. project.Descendants("CSource").Select(item => item.Attribute("Include")!.Value)];
        IEnumerable<string> includes = project.Descendants("CIncludeDir")
            .SelectMany(item => item.Attribute("Include")!.Value.Split(';'))
            .Select(directory => Path.Combine(Std, directory.Replace('\\', Path.DirectorySeparatorChar)));

        Assert.Equal(["Crypto\\" + SourcePattern], sources);
        Assert.Equal(includes, LibraryLocator.StdCIncludeDirectories(Std));
        Assert.All(LibraryLocator.StdCSources(Std), source => Assert.StartsWith(Path.Combine(Std, "Crypto"), source, StringComparison.Ordinal));
    }
}
