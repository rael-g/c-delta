using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Frontend.CSharp.Rules.Tests;

public sealed class EditorConfigSeverityTests : IDisposable
{
    private const string TryRule = "CD1010";
    private const string LoweredWarning = "CD0015";
    private const string NeverAssigned = "CS0649";
    private const string TryProgram = "static class P\n{\n    static void M()\n    {\n        try\n        {\n        }\n        finally\n        {\n        }\n    }\n}\n";
    private const string NeverAssignedProgram = "static class P\n{\n    static int _field;\n\n    static int M() => _field;\n}\n";

    private readonly string _directory = Directory.CreateTempSubdirectory("cdelta-severity").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    private string[] Report(string config, string fileName, string program)
    {
        File.WriteAllText(Path.Combine(_directory, ".editorconfig"), "root = true\n" + config);
        string path = Path.Combine(_directory, fileName);
        CSharpCompilation compilation = CompilationFactory.Create(
            [new SourceInput(path, fileName, program)],
            MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "CDelta.Corelib.dll")),
            "Severity",
            [],
            []);

        return [.. CSharpProject.Lines(CSharpProject.Reported(compilation, SubsetAnalyzers.Create()))];
    }

    private static bool Has(string[] lines, string severity, string code) =>
        lines.Any(line => line.Contains(severity + " " + code, StringComparison.Ordinal));

    [Fact]
    public void ARuleIsReportedWithoutAConfiguration() => Assert.True(Has(Report(string.Empty, "A.csz", TryProgram), "error", TryRule));

    [Fact]
    public void ASeverityUnderCsTakesEffectOnACszFile()
    {
        string[] plain = Report(string.Empty, "A.csz", NeverAssignedProgram);
        string[] raised = Report("[*.cs]\ndotnet_diagnostic." + NeverAssigned + ".severity = error\n", "A.csz", NeverAssignedProgram);

        Assert.True(Has(plain, "warning", NeverAssigned));
        Assert.True(Has(raised, "error", NeverAssigned));
    }

    [Fact]
    public void ASeverityUnderCszOverridesCs()
    {
        string[] lines = Report("[*.cs]\ndotnet_diagnostic." + NeverAssigned + ".severity = error\n[*.csz]\ndotnet_diagnostic." + NeverAssigned + ".severity = none\n", "A.csz", NeverAssignedProgram);

        Assert.DoesNotContain(lines, line => line.Contains(NeverAssigned, StringComparison.Ordinal));
    }

    [Fact]
    public void AnOptionCannotLowerAnErrorOfCDelta()
    {
        string[] lines = Report("[*.cs]\ndotnet_diagnostic." + TryRule + ".severity = none\n", "A.csz", TryProgram);

        Assert.True(Has(lines, "error", TryRule));
        Assert.Contains(lines, line => line.Contains(".editorconfig(3,1): warning " + LoweredWarning, StringComparison.Ordinal) && line.Contains(TryRule.ToLowerInvariant(), StringComparison.Ordinal));
    }

    [Fact]
    public void AnOptionThatKeepsTheErrorIsNotWarnedAbout()
    {
        string[] lines = Report("[*.cs]\ndotnet_diagnostic." + TryRule + ".severity = error\n", "A.csz", TryProgram);

        Assert.True(Has(lines, "error", TryRule));
        Assert.DoesNotContain(lines, line => line.Contains(LoweredWarning, StringComparison.Ordinal));
    }

    [Fact]
    public void ACategoryOptionCannotSilenceTheRulesOfCDelta()
    {
        string[] lines = Report("[*.cs]\ndotnet_analyzer_diagnostic.severity = none\n", "A.csz", TryProgram);

        Assert.True(Has(lines, "error", TryRule));
    }
}
