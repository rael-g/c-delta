using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class PipelineTests
{
    private static BuildResult Build(string source, string target = "x86_64-linux-gnu", string toolchain = "auto")
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-driver").FullName;
        string path = Path.Combine(directory, "Program.cs");
        File.WriteAllText(path, source);
        var options = new CompilerOptions([path], target, "Debug", Path.Combine(directory, "out"), toolchain, false, null, false, false);
        return new BuildPipeline(new ProcessRunner(), Environment.GetEnvironmentVariable).Build(options);
    }

    [Fact]
    public void ABindingErrorFailsTheBuild()
    {
        BuildResult result = Build("static class P { static int Main() { return missing; } }");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CS0103", StringComparison.Ordinal));
    }

    [Fact]
    public void ANoMainProgramReportsCD0007()
    {
        BuildResult result = Build("static class P { }");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CD0007: an executable has no 'Main'", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnsupportedTargetReportsCD0006()
    {
        BuildResult result = Build("static class P { static void Main() { } }", "riscv64-linux-gnu");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CD0006", StringComparison.Ordinal));
    }

    [Fact]
    public void ABuildProducesAnExecutable()
    {
        BuildResult result = Build("static class P { static void Main() { } }");

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(result.OutputPath));
    }

    [Fact]
    public void TheClangProviderBuildsToo()
    {
        BuildResult result = Build("static class P { static int Main() { return 3; } }", toolchain: "clang");

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(result.OutputPath));
    }

    [Theory]
    [InlineData("x86_64-linux-gnu.2.34")]
    [InlineData("native")]
    public void ZigBuildsForNativeAndForAGlibcVersion(string target)
    {
        BuildResult result = Build("static class P { static int Main() { return 3; } }", target, "zig");

        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(result.OutputPath));
    }

    [Fact]
    public void ACorelibThatIsNotTheCompilersReportsCD0008()
    {
        string library = Directory.CreateTempSubdirectory("cdelta-lib").FullName;
        Directory.CreateDirectory(Path.Combine(library, "corelib"));
        File.Copy(typeof(PipelineTests).Assembly.Location, Path.Combine(library, "corelib", "CDelta.Corelib.dll"));
        string source = Path.Combine(library, "P.cs");
        File.WriteAllText(source, "static class P { static int Main() => 0; }");
        var options = new CompilerOptions([source], "x86_64-linux-gnu", "Debug", Path.Combine(library, "out"), "auto", false, null, false, false);

        BuildResult result = new BuildPipeline(new ProcessRunner(), name => name == "CDELTA_LIB" ? library : Environment.GetEnvironmentVariable(name)).Build(options);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CD0008", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUndefinedSymbolReportsCD0005()
    {
        BuildResult result = Build("using System.Runtime.InteropServices; static class P { [DllImport(\"c\")] static extern int cdelta_missing_symbol(); static int Main() => cdelta_missing_symbol(); }");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CD0005", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondImportOnAClassInOneFileReportsCD6019()
    {
        BuildResult result = Build("[Import(\"stdio.h\")] [Import(\"string.h\")] static partial class C { } static class P { static void Main() { } }");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CD6019", StringComparison.Ordinal));
    }

    [Fact]
    public void ASecondImportOnAPartialClassInAnotherFileReportsCD6019()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-driver").FullName;
        string first = Path.Combine(directory, "Program.cs");
        string second = Path.Combine(directory, "Other.cs");
        File.WriteAllText(first, "[Import(\"stdio.h\")] static partial class C { } static class P { static void Main() { } }");
        File.WriteAllText(second, "[Import(\"string.h\")] static partial class C { }");
        var options = new CompilerOptions([first, second], "x86_64-linux-gnu", "Debug", Path.Combine(directory, "out"), "auto", false, null, false, false);

        BuildResult result = new BuildPipeline(new ProcessRunner(), Environment.GetEnvironmentVariable).Build(options);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(result.Messages, m => m.Contains("error CD6019", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Messages, m => m.Contains("CD9001", StringComparison.Ordinal));
    }

    [Fact]
    public void NativeResolvesToTheHost()
    {
        Assert.NotNull(HostTarget.Resolve());
    }
}
