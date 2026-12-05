using System;

namespace CDelta;

public readonly struct FieldInfo
{
    public readonly ReadOnlySpan<byte> Name;

    public readonly SourceLocation Location;

    public readonly int Offset;

    public readonly TypeInfo Type;

    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
