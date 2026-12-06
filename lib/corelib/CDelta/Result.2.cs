namespace CDelta;

using System;

/// <summary>A <c>T</c> or an error of the set <c>E</c>, stored as the payload and a <c>uint16_t</c> code.</summary>
public struct Result<T, E> where E : struct, Enum
{
    private T _value;
    private ushort _code;

    /// <summary>Whether the value is an error.</summary>
    public bool IsError => throw null;

    /// <summary>The payload; reading it when the value is an error is illegal behavior.</summary>
    public T Value => throw null;

    /// <summary>The error; reading it when the value is not an error is illegal behavior.</summary>
    public E Error => throw null;

    /// <summary>Returns whether the value is a payload, and sets <c>value</c> or <c>error</c> accordingly.</summary>
    public bool TryGet(out T value, out E error) => throw null;

    /// <summary>Converts a payload or a member of <c>E</c> to a result.</summary>
    public static implicit operator Result<T, E>(T value) => throw null;

    /// <summary>Converts a payload or a member of <c>E</c> to a result.</summary>
    public static implicit operator Result<T, E>(E error) => throw null;
}
