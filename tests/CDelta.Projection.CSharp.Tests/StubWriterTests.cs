using CDelta.Projection.CSharp;
using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Tests;

namespace CDelta.Projection.CSharp.Tests;

public sealed class StubWriterTests
{
    [Fact]
    public void WritesTheStubOfASampleHeader()
    {
        GoldenFile.AssertMatches(Golden("sample.csz"), Stub([]));
    }

    [Fact]
    public void OnlyKeepsTheNamedPrefixesAndTheTypesTheyNeed()
    {
        GoldenFile.AssertMatches(Golden("sample-only.csz"), Stub(["sample_open", "SAMPLE_OK"]));
    }

    [Fact]
    public void AStaticConstArrayIsAReadOnlySpanProperty()
    {
        string stub = Stub([], "statics.h");
        Assert.Contains("[CName(\"entries\")] public static ReadOnlySpan<entry> entries { get => default; }", stub);
        Assert.Contains("public static readonly int retries;", stub);
    }

    [Fact]
    public void AnArrayFieldIsAnArrayFieldWithTheLengthOfTheCArray()
    {
        GoldenFile.AssertMatches(Golden("arrays.csz"), Stub([], "arrays.h"));
    }

    private static string Golden(string name) => Path.Combine(GoldenFile.AreaPath("CDelta.Projection.CSharp.Tests", "Stubs"), name);

    private static string Stub(string[] only, string header = "sample.h")
    {
        var diagnostics = new DiagnosticBag();
        string headers = Path.Combine(AppContext.BaseDirectory, "Headers");
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest([header], [], [], [])], new ReadOptions("x86_64-linux-gnu", [], [headers], []), diagnostics);
        Assert.False(diagnostics.HasError);
        List<StubMacro> macros = [.. result.Macros.Select(m => new StubMacro(m.Name, (StubMacroKind)(int)m.Kind, m.CType, m.Integer, m.Float, m.Text, m.Type))];
        return StubWriter.Write(result.Module, macros, result.Unsupported, new StubOptions(string.Empty, "Sample", only));
    }
}
