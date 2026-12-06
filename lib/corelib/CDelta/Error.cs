namespace CDelta;

using System;

/// <summary>Any error of the program, as a value that names the member it came from.</summary>
public struct Error
{
    private ushort _code;

    /// <summary>The name of the error member as UTF-8 text.</summary>
    public ReadOnlySpan<byte> Name => throw null;
}
