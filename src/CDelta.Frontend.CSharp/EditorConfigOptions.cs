using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp;

/// <summary>The <c>.editorconfig</c> options of the sources of a compilation, as the compiler and the analyzers read them.</summary>
internal sealed class EditorConfigOptions
{
    private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> _byPath = new(StringComparer.Ordinal);

    public EditorConfigOptions()
    {
        Severities = new SeverityProvider(this);
        Analyzers = new AnalyzerProvider(this);
    }

    public SyntaxTreeOptionsProvider Severities { get; }

    public AnalyzerConfigOptionsProvider Analyzers { get; }

    /// <summary>The options the compilation was created with, or none for a compilation made elsewhere.</summary>
    public static AnalyzerOptions AnalyzerOptionsOf(Compilation compilation) =>
        compilation.Options.SyntaxTreeOptionsProvider is SeverityProvider provider
            ? new AnalyzerOptions([], provider.Owner.Analyzers)
            : new AnalyzerOptions([]);

    private static ReportDiagnostic? Severity(string value) => value.Trim().ToLowerInvariant() switch
    {
        "error" => ReportDiagnostic.Error,
        "warning" => ReportDiagnostic.Warn,
        "suggestion" or "info" => ReportDiagnostic.Info,
        "silent" or "hidden" => ReportDiagnostic.Hidden,
        "none" => ReportDiagnostic.Suppress,
        "default" => ReportDiagnostic.Default,
        _ => null,
    };

    private IReadOnlyDictionary<string, string> Of(string path) =>
        string.IsNullOrEmpty(path) ? new Dictionary<string, string>() : _byPath.GetOrAdd(path, EditorConfigs.Effective);

    private sealed class SeverityProvider(EditorConfigOptions owner) : SyntaxTreeOptionsProvider
    {
        public EditorConfigOptions Owner { get; } = owner;

        public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken) => GeneratedKind.Unknown;

        public override bool TryGetDiagnosticValue(SyntaxTree tree, string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            if (Owner.Of(tree.FilePath).TryGetValue(EditorConfigs.SeverityKey(diagnosticId), out string? value) && Severity(value) is { } found)
            {
                severity = found;
                return true;
            }

            severity = ReportDiagnostic.Default;
            return false;
        }

        public override bool TryGetGlobalDiagnosticValue(string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Default;
            return false;
        }

        public override bool Equals(object? obj) => obj is SeverityProvider other && ReferenceEquals(other.Owner, Owner);

        public override int GetHashCode() => Owner.GetHashCode();
    }

    private sealed class AnalyzerProvider(EditorConfigOptions owner) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new Options(new Dictionary<string, string>());

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options(owner.Of(tree.FilePath));

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options(owner.Of(textFile.Path));
    }

    private sealed class Options(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);

        public override IEnumerable<string> Keys => values.Keys;
    }
}
