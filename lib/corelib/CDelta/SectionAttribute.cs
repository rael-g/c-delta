using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field)]
public sealed class SectionAttribute : Attribute
{
    public SectionAttribute(string name)
    {
    }
}
