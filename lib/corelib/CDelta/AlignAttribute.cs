using System;

namespace CDelta;

/// <summary>Sets the minimum alignment, in bytes, of a struct or field; the C output carries it as <c>_Alignas</c>.</summary>
[AttributeUsage(AttributeTargets.Struct | AttributeTargets.Field)]
public sealed class AlignAttribute : Attribute
{
    /// <summary>Sets the minimum alignment to <c>bytes</c>, a power of two.</summary>
    public AlignAttribute(int bytes)
    {
    }
}
