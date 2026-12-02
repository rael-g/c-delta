using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class ComptimeError(DiagnosticCode code, string message, SourceSpan span) : Exception(message)
{
    public DiagnosticCode Code { get; } = code;

    public SourceSpan Span { get; } = span;
}

internal sealed class ComptimeAbort : Exception;
