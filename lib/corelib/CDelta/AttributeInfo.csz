using System;

namespace CDelta;

/// <summary>A comptime description of one application of an attribute declared outside the corelib.</summary>
public readonly struct AttributeInfo
{
    /// <summary>The attribute class, as a type description.</summary>
    public readonly TypeInfo Type;

    /// <summary>The constructor arguments, in order.</summary>
    public readonly ReadOnlySpan<ArgumentInfo> Arguments;

    /// <summary>The fields and properties set by name.</summary>
    public readonly ReadOnlySpan<ArgumentInfo> NamedArguments;

    /// <summary>Returns whether the attribute class is <c>attributeType</c>, or a construction of it when <c>attributeType</c> is an unbound generic type.</summary>
    public bool Is(Type attributeType) => throw null;
}
