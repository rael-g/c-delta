using System;

namespace CDelta;

/// <summary>A comptime description of one field of a type.</summary>
public readonly struct FieldInfo
{
    /// <summary>The name of the field.</summary>
    public readonly ReadOnlySpan<byte> Name;

    /// <summary>Where the field's name is written.</summary>
    public readonly SourceLocation Location;

    /// <summary>The offset of the field from the start of its type, in bytes.</summary>
    public readonly int Offset;

    /// <summary>The type of the field.</summary>
    public readonly TypeInfo Type;

    /// <summary>The attribute applications on the field.</summary>
    public readonly ReadOnlySpan<AttributeInfo> Attributes;
}
