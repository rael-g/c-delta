using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;
using CDelta.Toolchain;

namespace CDelta.Projection.Tests;

internal static class Imports
{
    public const string Target = "x86_64-linux-gnu";

    public static CImportResult Read(string[] headers, string[] only, string manifest, string[]? includeDirs = null)
    {
        var diagnostics = new DiagnosticBag();
        var directories = ImportDirectories.Of(new ClangProvider(new ProcessRunner(), "clang"), Target);
        var options = new ReadOptions(Target, directories.System, includeDirs ?? [], [], [new AnnotationManifest("test.ann", manifest, true)], directories.Builtin);
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(headers, [], [], only)], options, diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + i.Location.Path + ":" + i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        return result;
    }

    public static List<ProjectionConstant> Constants(CImportResult result) =>
        [.. result.Macros.Where(m => m.Kind == MacroKind.Integer).Select(m => new ProjectionConstant(m.Name, m.Integer, m.CType))];
}
