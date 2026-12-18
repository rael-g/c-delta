namespace CDelta;

using System;

/// <summary>Success or any error of the program, stored as a <c>uint16_t</c> code; <c>default</c> is success.</summary>
public struct Result
{
    private ushort _code;

    /// <summary>Whether the value is an error.</summary>
    public bool IsError => throw null;

    /// <summary>The error; reading it when the value is not an error is illegal behavior.</summary>
    public Error Error => throw null;

    /// <summary>Converts an <c>Error</c> to a result.</summary>
    public static implicit operator Result(Error error) => throw null;
}
