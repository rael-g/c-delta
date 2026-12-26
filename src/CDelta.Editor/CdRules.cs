using System.Collections.Immutable;
using CDelta.Frontend.CSharp;
using CDelta.Frontend.CSharp.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Editor;

/// <summary>The errors <c>cdc build</c> reports for a project: the compiler's, the subset analyzer's and the stored-array filters'.</summary>
internal static class CdRules
{
    private const char KeySeparator = '\0';

    /// <summary>One entry per error, as an identifier and a message, in a stable order.</summary>
    public static ImmutableArray<string> Errors(Project project)
    {
        var compilation = (CSharpCompilation)project.GetCompilationAsync().GetAwaiter().GetResult()!;
        compilation = compilation.WithOptions(compilation.Options.WithSyntaxTreeOptionsProvider(new EditorConfigOptions().Severities));
        ImmutableArray<Diagnostic> all = compilation
            .WithAnalyzers(SubsetAnalyzers.Create(), EditorConfigOptions.AnalyzerOptionsOf(compilation))
            .GetAllDiagnosticsAsync()
            .GetAwaiter()
            .GetResult();
        return
        [
            .. all
                .Where(item => item.Severity == DiagnosticSeverity.Error && !item.IsSuppressed && StoredArrayDiagnostics.Reports(compilation, item))
                .Select(item => item.Id + KeySeparator + item.GetMessage(System.Globalization.CultureInfo.InvariantCulture))
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>True when every error of <paramref name="after"/> is one of <paramref name="before"/>.</summary>
    public static bool AddsNone(ImmutableArray<string> before, ImmutableArray<string> after)
    {
        var remaining = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string error in before)
        {
            remaining[error] = remaining.GetValueOrDefault(error) + 1;
        }

        foreach (string error in after)
        {
            int left = remaining.GetValueOrDefault(error);
            if (left == 0)
            {
                return false;
            }

            remaining[error] = left - 1;
        }

        return true;
    }
}
