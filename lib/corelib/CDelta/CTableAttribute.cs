using System;

namespace CDelta;

/// <summary>Marks an interface projected from a C table of function pointers.</summary>
[AttributeUsage(AttributeTargets.Interface)]
public sealed class CTableAttribute : Attribute
{
    /// <summary>Names the struct <c>table</c>, its <c>form</c>, and the class <c>bridge</c> that calls its slots.</summary>
    public CTableAttribute(Type table, CTableForm form, Type bridge)
    {
    }
}
