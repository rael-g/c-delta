namespace System;

/// <summary>Restricts the declarations an attribute class may be applied to.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true)]
public sealed class AttributeUsageAttribute : Attribute
{
    /// <summary>Allows the attribute on the declarations in <c>validOn</c>.</summary>
    public AttributeUsageAttribute(AttributeTargets validOn)
    {
    }

    /// <summary>Whether the attribute may be applied more than once to one declaration.</summary>
    public bool AllowMultiple { get; set; }

    /// <summary>Whether derived declarations inherit the attribute.</summary>
    public bool Inherited { get; set; }
}
