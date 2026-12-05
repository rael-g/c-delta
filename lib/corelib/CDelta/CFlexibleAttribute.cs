using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Struct)]
public sealed class CFlexibleAttribute : Attribute
{
    public CFlexibleAttribute(string name, Type element)
    {
    }
}
