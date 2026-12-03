using System;

namespace CDelta;

public readonly struct ParameterInfo
{
    public readonly ReadOnlySpan<byte> Name;

    public readonly TypeInfo Type;

    public readonly Passing Passing;

    public readonly bool IsComptime;

    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
