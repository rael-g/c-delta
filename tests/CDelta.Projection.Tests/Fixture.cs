using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;

namespace CDelta.Projection.Tests;

internal sealed record Fixture(string Name, string Namespace, string[] Headers, string[] Only, string Manifest, string Options, string[]? IncludeDirs = null, string Extra = "")
{
    public CImportResult Import()
    {
        CImportResult result = Imports.Read(Headers, Only, Manifest, IncludeDirs);
        return result;
    }

    public ProjectionAnalysis Analyze(CImportResult result)
    {
        var diagnostics = new DiagnosticBag();
        List<ProjectionConstant> constants = Imports.Constants(result);
        ProjectionOptions options = ProjectionOptionsParser.Parse(Name + ".projection", Options, result.Module, constants, [], diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        return ProjectionAnalyzer.Analyze(result.Module, constants, options, Namespace, Only);
    }
}
