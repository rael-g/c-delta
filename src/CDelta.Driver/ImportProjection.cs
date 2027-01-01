using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Frontend.CSharp;
using CDelta.Projection;
using CDelta.Ir;
using CDelta.Projection.CSharp;

namespace CDelta.Driver;

internal static class ImportProjection
{
    public const string SourceExtension = SourceFiles.Extension;
    public const string SurfaceExtension = ".surface";

    public const string ExportsExtension = ".exports";

    public static IEnumerable<ImportDeclaration> Projected(IEnumerable<ImportDeclaration> declarations) =>
        declarations.Where(declaration => !string.IsNullOrEmpty(declaration.Project));

    public static IEnumerable<string> FileNames(IEnumerable<ImportDeclaration> declarations) =>
        Projected(declarations).SelectMany(declaration => new[] { declaration.Project + SourceExtension, declaration.Project + SurfaceExtension, declaration.Project + ExportsExtension });

    public static bool CarryOneImportEach(IReadOnlyList<ImportDeclaration> declarations, DiagnosticBag diagnostics)
    {
        var classes = new HashSet<(string Namespace, string ClassName)>();
        foreach (ImportDeclaration declaration in declarations)
        {
            if (!classes.Add((declaration.Namespace, declaration.ClassName)))
            {
                diagnostics.Add(DiagnosticCode.CD6019, new Location(declaration.SourcePath, 0, 0), new Note(null, "the class " + declaration.ClassName + " carries more than one Import"));
                return false;
            }
        }

        return true;
    }

    public static bool ReadOptionFiles(ProjectPlan? plan, IReadOnlyList<ImportDeclaration> declarations, DiagnosticBag diagnostics, out Dictionary<string, (string Path, string Text)> files)
    {
        files = new Dictionary<string, (string Path, string Text)>(StringComparer.Ordinal);
        var namespaces = new HashSet<string>(StringComparer.Ordinal);
        foreach (ImportDeclaration declaration in Projected(declarations))
        {
            if (!namespaces.Add(declaration.Project!))
            {
                diagnostics.Add(DiagnosticCode.CD6018, new Location(declaration.SourcePath, 0, 0), new Note(null, "two imports project into the namespace " + declaration.Project));
                return false;
            }
        }

        foreach (string path in plan?.Projections ?? [])
        {
            string name = Path.GetFileNameWithoutExtension(path);
            if (!namespaces.Contains(NamespaceOf(name)))
            {
                diagnostics.Add(DiagnosticCode.CD6018, new Location(path, 0, 0), new Note(null, "no import projects into the namespace " + name));
                return false;
            }

            if (!File.Exists(path))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, "file not found"));
                return false;
            }

            files[name] = (path, File.ReadAllText(path));
        }

        return true;
    }

    private static string NamespaceOf(string name) =>
        LanguageProjection.Languages.Contains(Path.GetExtension(name)) ? Path.GetFileNameWithoutExtension(name) : name;

    public static bool Write(
        CImportResult read,
        IReadOnlyList<ImportDeclaration> declarations,
        IReadOnlyDictionary<string, (string Path, string Text)> optionFiles,
        IDictionary<string, string> written,
        DiagnosticBag diagnostics)
    {
        List<ProjectionConstant> constants = [.. read.Macros.Where(m => m.Kind == MacroKind.Integer).Select(m => new ProjectionConstant(m.Name, m.Integer, m.CType))];
        foreach (ImportDeclaration declaration in Projected(declarations))
        {
            (string optionPath, string optionText) = optionFiles.GetValueOrDefault(declaration.Project!, (string.Empty, string.Empty));
            ProjectionOptions options = ProjectionOptionsParser.Parse(optionPath, optionText, read.Module, constants, declaration.Only, diagnostics);
            if (diagnostics.HasError)
            {
                return false;
            }

            ProjectionAnalysis analysis = ProjectionAnalyzer.Analyze(read.Module, constants, options, declaration.Project!, declaration.Only);
            if (analysis.MisplacedDefaults.Count > 0)
            {
                foreach (MisplacedDefault misplaced in analysis.MisplacedDefaults)
                {
                    AnnotationSite? site = read.Sites?.FirstOrDefault(s => s.Owner == misplaced.Owner && s.Field == misplaced.Field && s.Parameter == misplaced.Parameter);
                    diagnostics.Add(DiagnosticCode.CD6022, site?.Where ?? new Location(declaration.SourcePath, 0, 0), new Note(null, "ann.default on a parameter of " + misplaced.Owner + (misplaced.Field.Length > 0 ? "." + misplaced.Field : string.Empty) + " is followed by the parameter " + misplaced.Following + " without one"));
                }

                return false;
            }

            string raw = declaration.Namespace.Length > 0 ? declaration.Namespace + "." + declaration.ClassName : declaration.ClassName;
            ProjectionOutput output = ProjectionWriter.Write(analysis, new ProjectionWriterOptions(raw, declaration.IsPublic ? ProjectionAccessibility.Public : ProjectionAccessibility.Internal));
            written[declaration.Project + SourceExtension] = output.Source;
            written[declaration.Project + SurfaceExtension] = output.Surface;
            written[declaration.Project + ExportsExtension] = output.Exports;
        }

        return true;
    }

    public static void CollectTypes(
        IReadOnlyList<ImportDeclaration> declarations,
        IReadOnlyDictionary<string, (string Path, string Text)> optionFiles,
        Module module,
        List<ProjectedTypeUse> uses)
    {
        foreach (ImportDeclaration declaration in Projected(declarations))
        {
            (string path, string text) = optionFiles.GetValueOrDefault(declaration.Project!, (string.Empty, string.Empty));
            ProjectionOptions options = ProjectionOptionsParser.Parse(path, text, module, [], declaration.Only, new DiagnosticBag());
            uses.AddRange(options.Types.Select(pair => new ProjectedTypeUse(pair.Key, pair.Value)));
        }
    }

    public static IEnumerable<string> KeyParts(IEnumerable<ImportDeclaration> declarations, IReadOnlyDictionary<string, (string Path, string Text)> optionFiles)
    {
        if (!Projected(declarations).Any())
        {
            yield break;
        }

        foreach ((string path, string text) in optionFiles.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value))
        {
            yield return "projection:" + path + "|" + ImportCache.Hash(System.Text.Encoding.UTF8.GetBytes(text));
        }
    }
}
