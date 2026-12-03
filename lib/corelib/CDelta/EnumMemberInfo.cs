using System;

namespace CDelta;

public readonly struct EnumMemberInfo
{
    public readonly ReadOnlySpan<byte> Name;

    public readonly long Value;

    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
