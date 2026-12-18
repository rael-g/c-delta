namespace CDelta;

using System;

/// <summary>A <c>T</c> or any error of the program, stored as the payload and a <c>uint16_t</c> code.</summary>
public struct Result<T>
{
    private T _value;
    private ushort _code;

    /// <summary>Whether the value is an error.</summary>
    public bool IsError => throw null;

    /// <summary>The payload; reading it when the value is an error is illegal behavior.</summary>
    public T Value => throw null;

    /// <summary>The error; reading it when the value is not an error is illegal behavior.</summary>
    public Error Error => throw null;

    /// <summary>Returns whether the value is a payload, and sets <c>value</c> or <c>error</c> accordingly.</summary>
    public bool TryGet(out T value, out Error error) => throw null;

    /// <summary>Converts a payload or an <c>Error</c> to a result.</summary>
    public static implicit operator Result<T>(T value) => throw null;

    /// <summary>Converts a payload or an <c>Error</c> to a result.</summary>
    public static implicit operator Result<T>(Error error) => throw null;
}
