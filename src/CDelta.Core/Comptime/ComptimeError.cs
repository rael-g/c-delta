using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class ComptimeError(DiagnosticCode code, string message, SourceSpan span) : Exception(message)
{
    public DiagnosticCode Code { get; } = code;

    public SourceSpan Span { get; } = span;

    public SourceSpan? Origin { get; init; }

    public Location? Target { get; init; }

    public List<SourceSpan> Chain { get; } = [];
}

internal sealed class ComptimeAbort : Exception;
