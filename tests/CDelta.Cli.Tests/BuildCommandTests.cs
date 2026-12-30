using System.Diagnostics;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class BuildCommandTests
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int Answer = 42;
    private const string Program = "static class Program { static int Main() => 42; }\n";

    [Fact]
    public void ASingleFileIsBuiltIntoTheOutputAndRuns()
    {
        using var workspace = new Workspace();
        string source = workspace.Write("answer.csz", Program);
        string binary = workspace.Join("answer");

        CliResult result = Cli.RunIn(workspace.Root, "build", source, "-o", binary, "--time", "--verbose", "--emit-c", "--dep-file", workspace.Join("answer.d"));

        Assert.True(result.Status == Success, result.Error);
        Assert.Equal(Answer, Execute(binary));
        Assert.Contains("answer.csz", File.ReadAllText(workspace.Join("answer.d")), StringComparison.Ordinal);
    }

    [Fact]
    public void RunAndTheBareSourceReturnTheStatusOfTheProgram()
    {
        using var workspace = new Workspace();
        string source = workspace.Write("answer.csz", Program);

        Assert.Equal(Answer, Cli.RunIn(workspace.Root, "run", source).Status);
        Assert.Equal(Answer, Cli.RunIn(workspace.Root, source).Status);
    }

    [Fact]
    public void ASourceWithAnErrorFailsWithItsDiagnostic()
    {
        using var workspace = new Workspace();
        string source = workspace.Write("broken.csz", "static class Program { static int Main() => missing; }\n");

        CliResult result = Cli.RunIn(workspace.Root, "build", source);

        Assert.Equal(Failure, result.Status);
        Assert.Contains("broken.csz(1,", result.Error, StringComparison.Ordinal);
        Assert.Contains("CS0103", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("lowered")]
    [InlineData("instantiated")]
    [InlineData("final")]
    public void TheIrOfAStageIsPrinted(string stage)
    {
        using var workspace = new Workspace();
        string source = workspace.Write("answer.csz", Program);

        CliResult result = Cli.RunIn(workspace.Root, "ir", source, "--stage", stage, "-o", workspace.Join("out"));

        Assert.True(result.Status == Success, result.Error);
        Assert.Contains("Main", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void AProjectBuildsItsCSourcesAndItsReferences()
    {
        using var workspace = new Workspace();
        workspace.Project("lib/lib.csproj", "<OutputType>Library</OutputType>", "<CSource Include=\"answer.c\" />");
        workspace.Write("lib/answer.c", "int answer(void) { return 42; }\n");
        workspace.Write("lib/Lib.csz", "using System.Runtime.InteropServices;\nnamespace Calc;\npublic static class Numbers { [DllImport(\"c\")] private static extern int answer(); public static int Answer() => answer(); }\n");
        workspace.Project("app/app.csproj", "<OutputType>Exe</OutputType>", "<ProjectReference Include=\"../lib/lib.csproj\" />");
        workspace.Write("app/Program.csz", "static class Program { static int Main() => Calc.Numbers.Answer(); }\n");
        string binary = workspace.Join("out", "app");

        CliResult result = Cli.RunIn(workspace.Join("app"), "build", "app.csproj", "-o", binary);

        Assert.True(result.Status == Success, result.Error);
        Assert.Equal(Answer, Execute(binary));
    }

    [Fact]
    public void AMissingProjectFailsAndAPackageOfOutputTypeNoneDoesNotRun()
    {
        using var workspace = new Workspace();
        workspace.Project("none.csproj", "<OutputType>None</OutputType>");

        CliResult missing = Cli.RunIn(workspace.Root, "build", "absent.csproj");
        CliResult run = Cli.RunIn(workspace.Root, "run", "none.csproj");

        Assert.Equal(Failure, missing.Status);
        Assert.Contains("CD", missing.Error, StringComparison.Ordinal);
        Assert.Equal(Failure, run.Status);
        Assert.Contains("OutputType None", run.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void FetchAndHostSucceedOnAProjectWithNothingToBring()
    {
        using var workspace = new Workspace();
        workspace.Project("app.csproj", "<OutputType>Exe</OutputType>");
        workspace.Write("Program.csz", Program);

        Assert.Equal(Success, Cli.RunIn(workspace.Root, "fetch").Status);
        Assert.Equal(Success, Cli.RunIn(workspace.Root, "host").Status);
    }

    [Fact]
    public void TheImportsOfAProjectAreWrittenAsStubsAndItsReferenceAssemblyIsProduced()
    {
        using var workspace = new Workspace();
        workspace.Project("lib.csproj", "<OutputType>Library</OutputType>", "<CIncludeDir Include=\"include\" />");
        workspace.Write("include/answer.h", "int answer(void);\n");
        workspace.Write("Lib.csz", "using CDelta;\nnamespace Calc;\n[Import(\"answer.h\")]\npublic static partial class Native { }\npublic static class Numbers { public static int Answer() => Native.answer(); }\n");
        string assembly = workspace.Join("lib.dll");

        CliResult imported = Cli.RunIn(workspace.Root, "cimport", "lib.csproj");
        CliResult referenced = Cli.RunIn(workspace.Root, "refasm", "lib.csproj", "-o", assembly);
        CliResult generated = Cli.RunIn(workspace.Root, "generate", "lib.csproj");

        Assert.True(imported.Status == Success, imported.Error);
        Assert.True(referenced.Status == Success, referenced.Error);
        Assert.True(generated.Status == Success, generated.Error);
        Assert.True(new FileInfo(assembly).Length > 0);
        Assert.Contains(Directory.GetFiles(workspace.Root, "*", SearchOption.AllDirectories), file => file.EndsWith(".csz", StringComparison.Ordinal) && File.ReadAllText(file).Contains("answer", StringComparison.Ordinal) && !file.EndsWith("Lib.csz", StringComparison.Ordinal));
    }

    [Fact]
    public void ADirectorySetOfProjectsIsBuiltTogether()
    {
        using var workspace = new Workspace();
        workspace.Project("one/one.csproj", "<OutputType>Exe</OutputType>");
        workspace.Write("one/Program.csz", Program);
        workspace.Project("two/two.csproj", "<OutputType>Exe</OutputType>");
        workspace.Write("two/Program.csz", Program);

        CliResult result = Cli.RunIn(workspace.Root, "build", "one/one.csproj", "two/two.csproj");

        Assert.True(result.Status == Success, result.Error);
    }

    [Fact]
    public void ATestProjectSetRunsEveryProject()
    {
        using var workspace = new Workspace();
        foreach (string name in new[] { "one", "two" })
        {
            workspace.Project(name + "/" + name + ".csproj", "<OutputType>Exe</OutputType>\n    <IsTestProject>true</IsTestProject>");
            workspace.Write(name + "/Program.csz", "using Std;\nstatic class Program { static void Main() { } [Test] static Result " + name + "Holds() => Assert.Equal(1, 1); }\n");
        }

        CliResult result = Cli.RunIn(workspace.Root, "test", "one/one.csproj", "two/two.csproj");

        Assert.True(result.Status == Success, result.Output + result.Error);
        Assert.Contains("oneHolds", result.Output, StringComparison.Ordinal);
        Assert.Contains("twoHolds", result.Output, StringComparison.Ordinal);
    }

    private static int Execute(string binary)
    {
        using Process process = Process.Start(new ProcessStartInfo(binary) { UseShellExecute = false })!;
        process.WaitForExit();
        return process.ExitCode;
    }
}
