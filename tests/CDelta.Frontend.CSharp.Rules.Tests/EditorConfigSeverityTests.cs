using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Frontend.CSharp.Rules.Tests;

public sealed class EditorConfigSeverityTests : IDisposable
{
    private const string TryRule = "CD1010";
    private const string Program = "static class P\n{\n    static void M()\n    {\n        try\n        {\n        }\n        finally\n        {\n        }\n    }\n}\n";

    private readonly string _directory = Directory.CreateTempSubdirectory("cdelta-severity").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    private bool Reports(string config, string fileName)
    {
        File.WriteAllText(Path.Combine(_directory, ".editorconfig"), "root = true\n" + config);
        string path = Path.Combine(_directory, fileName);
        CSharpCompilation compilation = CompilationFactory.Create(
            [new SourceInput(path, fileName, Program)],
            MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "CDelta.Corelib.dll")),
            "Severity",
            [],
            []);

        string[] errors = [.. CSharpProject.ErrorsOf(compilation, SubsetAnalyzers.Create())];
        return errors.Any(error => error.Contains(TryRule, StringComparison.Ordinal));
    }

    [Fact]
    public void ARuleIsReportedWithoutAConfiguration() => Assert.True(Reports(string.Empty, "A.csz"));

    [Fact]
    public void ASeverityUnderCsTakesEffectOnACszFile() =>
        Assert.False(Reports("[*.cs]\ndotnet_diagnostic." + TryRule + ".severity = none\n", "A.csz"));

    [Fact]
    public void ASeverityUnderCszOverridesCs() =>
        Assert.True(Reports("[*.cs]\ndotnet_diagnostic." + TryRule + ".severity = none\n[*.csz]\ndotnet_diagnostic." + TryRule + ".severity = error\n", "A.csz"));
}
