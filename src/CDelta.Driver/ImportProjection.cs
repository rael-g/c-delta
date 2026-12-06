using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Frontend.CSharp;
using CDelta.Projection;
using CDelta.Projection.CSharp;

namespace CDelta.Driver;

internal static class ImportProjection
{
    public const string SourceExtension = ".cs";
    public const string SurfaceExtension = ".surface";

    public static IEnumerable<ImportDeclaration> Projected(IEnumerable<ImportDeclaration> declarations) =>
        declarations.Where(declaration => !string.IsNullOrEmpty(declaration.Project));

    public static IEnumerable<string> FileNames(IEnumerable<ImportDeclaration> declarations) =>
        Projected(declarations).SelectMany(declaration => new[] { declaration.Project + SourceExtension, declaration.Project + SurfaceExtension });

    public static bool ReadOptionFiles(ProjectPlan? plan, DiagnosticBag diagnostics, out List<(string Path, string Text)> files)
    {
        files = [];
        foreach (string path in plan?.Projections ?? [])
        {
            if (!File.Exists(path))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, "file not found"));
                return false;
            }

            files.Add((path, File.ReadAllText(path)));
        }

        return true;
    }

    public static bool Write(
        CImportResult read,
        IReadOnlyList<ImportDeclaration> declarations,
        IReadOnlyList<(string Path, string Text)> optionFiles,
        IDictionary<string, string> written,
        DiagnosticBag diagnostics)
    {
        List<ProjectionConstant> constants = [.. read.Macros.Where(m => m.Kind == MacroKind.Integer).Select(m => new ProjectionConstant(m.Name, m.Integer, m.CType))];
        string optionPath = optionFiles.Count > 0 ? optionFiles[0].Path : string.Empty;
        string optionText = string.Join("\n", optionFiles.Select(file => file.Text));
        foreach (ImportDeclaration declaration in Projected(declarations))
        {
            ProjectionOptions options = ProjectionOptionsParser.Parse(optionPath, optionText, read.Module, constants, declaration.Only, diagnostics);
            if (diagnostics.HasError)
            {
                return false;
            }

            ProjectionAnalysis analysis = ProjectionAnalyzer.Analyze(read.Module, constants, options, declaration.Project!, declaration.Only);
            string raw = declaration.Namespace.Length > 0 ? declaration.Namespace + "." + declaration.ClassName : declaration.ClassName;
            ProjectionOutput output = ProjectionWriter.Write(analysis, new ProjectionWriterOptions(raw));
            written[declaration.Project + SourceExtension] = output.Source;
            written[declaration.Project + SurfaceExtension] = output.Surface;
        }

        return true;
    }

    public static IEnumerable<string> KeyParts(IEnumerable<ImportDeclaration> declarations, IEnumerable<(string Path, string Text)> optionFiles)
    {
        if (!Projected(declarations).Any())
        {
            yield break;
        }

        foreach ((string path, string text) in optionFiles)
        {
            yield return "projection:" + path + "|" + ImportCache.Hash(System.Text.Encoding.UTF8.GetBytes(text));
        }
    }
}
