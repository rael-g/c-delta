using System;

namespace CDelta;

public readonly struct MethodInfo
{
    public readonly ReadOnlySpan<byte> Name;

    public readonly SourceLocation Location;

    public readonly bool IsStatic;

    public readonly TypeInfo ReturnType;

    public readonly ReadOnlySpan<ParameterInfo> Parameters;

    public readonly ReadOnlySpan<AttributeInfo> Attributes;

    public TDelegate As<TDelegate>() => throw null;
}
