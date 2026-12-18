using System.Collections.Concurrent;
using System.Collections.Immutable;
using CDelta.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Frontend.CSharp;

/// <summary>The <c>.editorconfig</c> options of the sources of a compilation, as the compiler and the analyzers read them.</summary>
internal sealed class EditorConfigOptions
{
    private const string WarningId = "CD0015";
    private const string Category = "CDelta";
    private const string OptionPlaceholder = "<option>";
    private const string KeptSeverity = "error";
    private const string DefaultSeverity = "default";
    private const string CategorySeverityPrefix = "dotnet_analyzer_diagnostic.";

#pragma warning disable RS2008
    private static readonly DiagnosticDescriptor _lowered = new(
        WarningId,
        DiagnosticRegistry.Messages[DiagnosticCode.CD0015].Replace("{", "{{").Replace("}", "}}").Replace(OptionPlaceholder, "{0}"),
        DiagnosticRegistry.Messages[DiagnosticCode.CD0015].Replace("{", "{{").Replace("}", "}}").Replace(OptionPlaceholder, "{0}"),
        Category,
        DiagnosticSeverity.Warning,
        true);
#pragma warning restore RS2008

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

    /// <summary>A warning for each option of the sources that names an error of CΔ and would lower it.</summary>
    public static ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> Warnings(Compilation compilation)
    {
        if (compilation.Options.SyntaxTreeOptionsProvider is not SeverityProvider provider)
        {
            return [];
        }

        var found = new Dictionary<(string Path, int Line), Microsoft.CodeAnalysis.Diagnostic>();
        foreach (string file in compilation.SyntaxTrees.Select(tree => tree.FilePath).Where(path => !string.IsNullOrEmpty(path)))
        {
            foreach ((string key, string value) in provider.Owner.Of(file))
            {
                if (!IsOptionOfAnError(key, value) || EditorConfigs.Locate(file, key) is not { } where || found.ContainsKey(where))
                {
                    continue;
                }

                var position = new LinePosition(where.Line - 1, 0);
                found.Add(where, Microsoft.CodeAnalysis.Diagnostic.Create(_lowered, Microsoft.CodeAnalysis.Location.Create(where.Path, default, new LinePositionSpan(position, position)), key));
            }
        }

        return [.. found.Values];
    }

    private static bool IsOptionOfAnError(string key, string value)
    {
        string trimmed = value.Trim();
        return IsErrorOfCDelta(key.Split('.') is ["dotnet_diagnostic", { } id, "severity"] ? id.ToUpperInvariant() : string.Empty)
            && !trimmed.Equals(KeptSeverity, StringComparison.OrdinalIgnoreCase)
            && !trimmed.Equals(DefaultSeverity, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsErrorOfCDelta(string id) =>
        id.StartsWith("CD", StringComparison.Ordinal)
        && Enum.TryParse(id, out DiagnosticCode code)
        && Enum.IsDefined(code)
        && code != DiagnosticCode.CD0015;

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
            if (!IsErrorOfCDelta(diagnosticId) && Owner.Of(tree.FilePath).TryGetValue(EditorConfigs.SeverityKey(diagnosticId), out string? value) && Severity(value) is { } found)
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

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => new Options(WithoutCategories(owner.Of(tree.FilePath)));

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => new Options(WithoutCategories(owner.Of(textFile.Path)));

        private static Dictionary<string, string> WithoutCategories(IReadOnlyDictionary<string, string> values) =>
            values.Where(pair => !pair.Key.StartsWith(CategorySeverityPrefix, StringComparison.OrdinalIgnoreCase)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    }

    private sealed class Options(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);

        public override IEnumerable<string> Keys => values.Keys;
    }
}
