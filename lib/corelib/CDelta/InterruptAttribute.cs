using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method)]
public sealed class InterruptAttribute : Attribute
{
    public InterruptAttribute(InterruptKind kind)
    {
    }
}
