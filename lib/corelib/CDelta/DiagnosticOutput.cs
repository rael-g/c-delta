using System;

namespace CDelta;

public struct DiagnosticOutput
{
    public void Report(ReadOnlySpan<byte> id, Severity severity, SourceLocation location, ReadOnlySpan<byte> message) => throw null;
}
