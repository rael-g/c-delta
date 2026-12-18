using System.Collections.Immutable;
using CDelta.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp;

/// <summary>The compilations of a package and its dependencies, kept while its documents change.</summary>
public sealed class CSharpProject
{
    private readonly ImmutableArray<DiagnosticAnalyzer> _analyzers;
    private readonly IReadOnlyList<SourcePackage> _dependencies;
    private readonly List<CSharpCompilation> _compilations = [];
    private readonly List<string> _dependencyErrors = [];
    private readonly List<SourceInput> _sources;
    private CSharpCompilation _compilation;

    internal CSharpCompilation Compilation => _compilation;

    public CSharpProject(
        IReadOnlyList<SourceInput> sources,
        string corelibPath,
        string packageName,
        IReadOnlyList<string> preprocessorSymbols,
        ImmutableArray<DiagnosticAnalyzer> analyzers,
        IReadOnlyList<SourcePackage>? dependencies = null,
        IVerdictStore? verdicts = null,
        DependencyCache? cache = null)
    {
        _analyzers = analyzers;
        _dependencies = dependencies ?? [];
        _sources = [.. sources];
        cache ??= DependencyCache.Shared;
        var built = new Dictionary<string, DependencyCache.SharedPackage>(StringComparer.Ordinal);
        foreach (SourcePackage package in _dependencies)
        {
            DependencyCache.SharedPackage dependency = cache.Get(package, corelibPath, preprocessorSymbols, [.. package.References.Select(name => built[name])]);
            built.Add(package.Name, dependency);
            _compilations.Add(dependency.Compilation);
            if (_dependencyErrors.Count == 0)
            {
                _dependencyErrors.AddRange(dependency.Errors(analyzers, verdicts));
            }
        }

        MetadataReference corelib = DependencyCache.Corelib(corelibPath, preprocessorSymbols);
        _compilation = CompilationFactory.Create(sources, corelib, packageName, preprocessorSymbols, _compilations);
    }

    /// <summary>Adds the document or replaces the text of the one with the same full path.</summary>
    public void Change(SourceInput source)
    {
        int index = _sources.FindIndex(existing => existing.FullPath == source.FullPath);
        if (index < 0)
        {
            _sources.Add(source);
        }
        else
        {
            _sources[index] = source;
        }

        _compilation = CompilationFactory.Replace(_compilation, source);
    }

    public CSharpFrontend Bind(DiagnosticBag diagnostics)
    {
        ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> reported = _dependencyErrors.Count > 0 ? [] : Reported(_compilation, _analyzers);
        List<string> errors = _dependencyErrors.Count > 0 ? _dependencyErrors : Lines(reported.Where(IsError));
        return CSharpFrontend.Over(_compilation, _compilations, errors, _sources, _dependencies, diagnostics, reported);
    }

    internal static bool IsError(Microsoft.CodeAnalysis.Diagnostic diagnostic) => diagnostic.Severity == DiagnosticSeverity.Error;

    internal static List<string> Lines(IEnumerable<Microsoft.CodeAnalysis.Diagnostic> reported) => [.. reported.Select(diagnostic => Format(diagnostic, IsError(diagnostic)))];

    internal static List<string> ErrorsOf(CSharpCompilation compilation, ImmutableArray<DiagnosticAnalyzer> analyzers) =>
        Lines(Reported(compilation, analyzers).Where(IsError));

    internal static ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> Reported(CSharpCompilation compilation, ImmutableArray<DiagnosticAnalyzer> analyzers)
    {
        ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> all = analyzers.IsDefaultOrEmpty
            ? compilation.GetDiagnostics()
            : compilation.WithAnalyzers(analyzers, EditorConfigOptions.AnalyzerOptionsOf(compilation)).GetAllDiagnosticsAsync().GetAwaiter().GetResult();
        return
        [
            .. all
                .Where(d => d.Severity >= DiagnosticSeverity.Warning && !d.IsSuppressed && StoredArrayDiagnostics.Reports(compilation, d))
                .Concat(EditorConfigOptions.Warnings(compilation))
                .OrderBy(d => d.Location.GetLineSpan().Path, StringComparer.Ordinal)
                .ThenBy(d => d.Location.SourceSpan.Start)
                .ThenBy(d => d.Id, StringComparer.Ordinal),
        ];
    }

    internal static string Format(Microsoft.CodeAnalysis.Diagnostic diagnostic, bool error)
    {
        FileLinePositionSpan span = diagnostic.Location.GetLineSpan();
        string where = diagnostic.Location.IsInSource || diagnostic.Location.Kind == LocationKind.ExternalFile
            ? span.Path + "(" + (span.StartLinePosition.Line + 1) + "," + (span.StartLinePosition.Character + 1) + ")"
            : CDelta.Diagnostics.Location.Tool;
        return where + (error ? ": error " : ": warning ") + diagnostic.Id + ": " + diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture);
    }
}
