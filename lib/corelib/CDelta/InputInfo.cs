using System;

namespace CDelta;

/// <summary>A comptime description of one input file of the package.</summary>
public readonly struct InputInfo
{
    /// <summary>The path of the file.</summary>
    public readonly ReadOnlySpan<byte> Path;

    /// <summary>The bytes of the file.</summary>
    public readonly ReadOnlySpan<byte> Contents;
}
