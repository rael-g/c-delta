using System;

namespace CDelta;

/// <summary>Makes an integer field a C bit-field.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class BitsAttribute : Attribute
{
    /// <summary>Gives the bit-field <c>width</c> bits.</summary>
    public BitsAttribute(int width)
    {
    }
}
