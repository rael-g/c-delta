using System;

namespace CDelta;

/// <summary>A comptime description of one argument of an attribute application.</summary>
public readonly struct ArgumentInfo
{
    /// <summary>The name of the field or property the argument sets, or empty for a constructor argument.</summary>
    public readonly ReadOnlySpan<byte> Name;

    /// <summary>The type of the argument's constant: <c>ReadOnlySpan&lt;byte&gt;</c> for a string, <c>ReadOnlySpan&lt;E&gt;</c> for an array, <c>TypeInfo</c> for a <c>typeof</c>.</summary>
    public readonly TypeInfo Type;

    /// <summary>Reads the argument as <c>T</c>, which must match its type, at comptime.</summary>
    public T Value<T>() => throw null;
}
