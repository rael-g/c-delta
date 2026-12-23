using CDelta.Backend.C;
using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Frontend.CSharp;
using CDelta.Ir;
using CDelta.Projection;
using CDelta.Projection.CSharp;

namespace CDelta.Driver;

internal static class LanguageProjection
{
    public const string CSharp = "csharp";

    private const string SourceSuffix = ".cs";
    private const string RawSuffix = ".Raw.cs";
    private const string RefusalSuffix = ".csharp.refusals";
    private const string ShimSuffix = ".shim.c";
    private const string ShimLibrarySuffix = ".shim";

    public static readonly IReadOnlyList<string> Languages = [".csharp", ".zig"];

    private sealed record Import(ImportDeclaration Declaration, ProjectionOptions Options, ProjectionAnalysis Analysis);

    public static bool Write(
        CImportResult read,
        IReadOnlyList<CImportResult> otherTargets,
        IReadOnlyList<ImportDeclaration> declarations,
        IReadOnlyDictionary<string, (string Path, string Text)> optionFiles,
        IReadOnlyList<string> projectDefines,
        IDictionary<string, string> files,
        DiagnosticBag diagnostics)
    {
        List<ProjectionConstant> constants = Constants(read);
        List<ImportDeclaration> projected = [.. ImportProjection.Projected(declarations).OrderBy(declaration => declaration.Project, StringComparer.Ordinal)];
        HashSet<string> layouts = DifferingKeys(read, constants, otherTargets);
        var imports = new List<Import>();
        foreach (ImportDeclaration declaration in projected)
        {
            ProjectionOptions? options = OptionsOf(declaration, read, constants, optionFiles, diagnostics);
            if (options is null)
            {
                return false;
            }

            foreach (string key in layouts)
            {
                options.Unavailable[key] = ProjectionAnalyzer.ReasonLayout;
            }

            imports.Add(new Import(declaration, options, ProjectionAnalyzer.Analyze(read.Module, constants, options, declaration.Project!, declaration.Only)));
        }

        bool first = true;
        foreach (Import import in imports)
        {
            References(read.Module, declarations, imports, import);
            ProjectionAnalysis analysis = ProjectionAnalyzer.Analyze(read.Module, constants, import.Options, import.Declaration.Project!, import.Declaration.Only);
            WriteImport(read, import.Declaration, analysis, import.Options, first, projectDefines, files);
            first = false;
        }

        return true;
    }

    private static List<ProjectionConstant> Constants(CImportResult read) =>
        [.. read.Macros.Where(macro => macro.Kind == MacroKind.Integer).Select(macro => new ProjectionConstant(macro.Name, macro.Integer, macro.CType))];

    private static ProjectionOptions? OptionsOf(
        ImportDeclaration declaration,
        CImportResult read,
        List<ProjectionConstant> constants,
        IReadOnlyDictionary<string, (string Path, string Text)> optionFiles,
        DiagnosticBag diagnostics)
    {
        (string Path, string Text) shared = optionFiles.GetValueOrDefault(declaration.Project!, (string.Empty, string.Empty));
        (string Path, string Text) own = optionFiles.GetValueOrDefault(declaration.Project + "." + CSharp, (string.Empty, string.Empty));
        ProjectionOptions options = ProjectionOptionsParser.ParseForLanguage(shared, own, read.Module, constants, declaration.Only, diagnostics);
        if (options.Library.Length == 0 && !diagnostics.HasError)
        {
            diagnostics.Add(DiagnosticCode.CD6018, new Location(declaration.SourcePath, 0, 0), new Note(null, "the import of " + declaration.Project + " has no library in " + declaration.Project + "." + CSharp + ".projection"));
        }

        return diagnostics.HasError ? null : options;
    }

    private static HashSet<string> DifferingKeys(CImportResult read, List<ProjectionConstant> constants, IReadOnlyList<CImportResult> otherTargets)
    {
        var differing = new HashSet<string>(StringComparer.Ordinal);
        Dictionary<string, string> own = TargetSpellings.Of(read.Module, constants);
        foreach (CImportResult other in otherTargets)
        {
            foreach ((string key, string spelling) in TargetSpellings.Of(other.Module, Constants(other)))
            {
                if (own.TryGetValue(key, out string? mine) && mine != spelling)
                {
                    differing.Add(key);
                }
            }
        }

        return differing;
    }

    private static bool Keeps(ImportDeclaration declaration, string key) =>
        declaration.Only.Count == 0 || declaration.Only.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));

    private static void References(Module module, IReadOnlyList<ImportDeclaration> declarations, List<Import> imports, Import import)
    {
        foreach (string key in module.StructsByKey.Keys.Concat(module.EnumsByKey.Keys))
        {
            if (Keeps(import.Declaration, key))
            {
                continue;
            }

            ImportDeclaration? keeper = declarations.FirstOrDefault(other => other != import.Declaration && Keeps(other, key));
            if (keeper is null)
            {
                continue;
            }

            Import? owner = imports.FirstOrDefault(candidate => candidate.Declaration == keeper);
            if (owner is null)
            {
                import.Options.Unavailable[key] = ProjectionAnalyzer.ReasonForeign;
            }
            else if (owner.Analysis.StructOf(key) is var structure and >= 0)
            {
                import.Options.Types[key] = new ProjectedType(keeper.Project + "." + owner.Analysis.Structs[structure].Name, string.Empty, 0);
            }
            else if (owner.Analysis.Enums.Contains(key))
            {
                import.Options.ExternalEnums[key] = keeper.Project + "." + owner.Analysis.TypeName(key);
            }
        }
    }

    private static void WriteImport(
        CImportResult read,
        ImportDeclaration declaration,
        ProjectionAnalysis analysis,
        ProjectionOptions options,
        bool first,
        IReadOnlyList<string> projectDefines,
        IDictionary<string, string> files)
    {
        string name = declaration.Project!;
        List<(string Name, TypeId Type)> addresses = [.. read.Macros.Where(macro => macro.Kind == MacroKind.Address).Select(macro => (macro.Name, macro.Type))];
        List<ShimDeclaration> shim = ShimAnalysis.Find(read.Module, addresses, declaration.Only);
        List<StubMacro> macros = [.. read.Macros.Select(macro => new StubMacro(macro.Name, (StubMacroKind)(int)macro.Kind, macro.CType, macro.Integer, macro.Float, macro.Text, macro.Type))];
        var dotnet = new DotNetRawOptions(options.Library, name + ShimLibrarySuffix, first, declaration.IsPublic, shim);
        files[name + RawSuffix] = StubWriter.Write(read.Module, macros, read.Unsupported, new StubOptions(declaration.Namespace, declaration.ClassName, declaration.Only, dotnet));
        string raw = declaration.Namespace.Length > 0 ? declaration.Namespace + "." + declaration.ClassName : declaration.ClassName;
        DotNetProjectionOutput output = ProjectionWriter.WriteDotNet(analysis, new ProjectionWriterOptions(raw, declaration.IsPublic ? ProjectionAccessibility.Public : ProjectionAccessibility.Internal));
        files[name + SourceSuffix] = output.Source;
        files[name + RefusalSuffix] = output.Refusals;
        if (shim.Count > 0)
        {
            List<CShimEntry> entries = [.. shim.Select(entry => new CShimEntry(entry.Name, ShimAnalysis.NamePrefix + entry.Name, (CShimKind)(int)entry.Kind, entry.Type))];
            files[name + ShimSuffix] = CShim.Write(read.Module, name, declaration.Headers, [.. projectDefines.Concat(declaration.Defines).Distinct(StringComparer.Ordinal)], entries);
        }
    }
}
