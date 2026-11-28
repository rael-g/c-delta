using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Struct | AttributeTargets.Field)]
public sealed class AlignAttribute : Attribute
{
    public AlignAttribute(int bytes)
    {
    }
}
