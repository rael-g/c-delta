using System;

namespace CDelta;

/// <summary>A comptime description of one method of a type.</summary>
public readonly struct MethodInfo
{
    /// <summary>The name of the method.</summary>
    public readonly ReadOnlySpan<byte> Name;

    /// <summary>Where the method's name is written.</summary>
    public readonly SourceLocation Location;

    /// <summary>Whether the method is static.</summary>
    public readonly bool IsStatic;

    /// <summary>The return type of the method.</summary>
    public readonly TypeInfo ReturnType;

    /// <summary>The parameters of the method, in order.</summary>
    public readonly ReadOnlySpan<ParameterInfo> Parameters;

    /// <summary>The attribute applications on the method.</summary>
    public readonly ReadOnlySpan<AttributeInfo> Attributes;

    /// <summary>Binds the method to the delegate type <c>TDelegate</c>, whose signature must agree, and returns a context-free delegate that may be stored at run time.</summary>
    public TDelegate As<TDelegate>() => throw null;
}
