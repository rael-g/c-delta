using System;

namespace CDelta;

/// <summary>Marks a <c>static void</c> method without parameters as an interrupt handler.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class InterruptAttribute : Attribute
{
    /// <summary>Gives the handler the target's attribute for <c>kind</c>.</summary>
    public InterruptAttribute(InterruptKind kind)
    {
    }
}
