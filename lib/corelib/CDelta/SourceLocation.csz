using System;

namespace CDelta;

/// <summary>A position in a source file, as known at comptime; an empty location means none.</summary>
public readonly struct SourceLocation
{
    /// <summary>The path of the file.</summary>
    public readonly ReadOnlySpan<byte> Path;

    /// <summary>The line, from 1.</summary>
    public readonly int Line;

    /// <summary>The column, from 1.</summary>
    public readonly int Column;
}
