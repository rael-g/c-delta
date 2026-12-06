using System;

namespace CDelta;

/// <summary>A comptime description of one parameter of a method.</summary>
public readonly struct ParameterInfo
{
    /// <summary>The name of the parameter.</summary>
    public readonly ReadOnlySpan<byte> Name;

    /// <summary>The type of the parameter; for a <c>ref int</c> it is <c>int</c>.</summary>
    public readonly TypeInfo Type;

    /// <summary>How the argument is passed.</summary>
    public readonly Passing Passing;

    /// <summary>Whether the parameter is a <c>[Comptime]</c> parameter.</summary>
    public readonly bool IsComptime;

    /// <summary>The attribute applications on the parameter.</summary>
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
