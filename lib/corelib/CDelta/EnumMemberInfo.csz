using System;

namespace CDelta;

/// <summary>A comptime description of one member of an enum.</summary>
public readonly struct EnumMemberInfo
{
    /// <summary>The name of the member.</summary>
    public readonly ReadOnlySpan<byte> Name;

    /// <summary>The value of the member converted to <c>long</c>; a <c>ulong</c> above <c>long.MaxValue</c> reads as its bits.</summary>
    public readonly long Value;

    /// <summary>The attribute applications on the member.</summary>
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
