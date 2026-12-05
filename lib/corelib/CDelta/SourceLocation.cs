using System;

namespace CDelta;

public readonly struct SourceLocation
{
    public readonly ReadOnlySpan<byte> Path;

    public readonly int Line;

    public readonly int Column;
}
