using System;

namespace CDelta;

/// <summary>Marks an imported declaration that could not be translated; using it is an error.</summary>
[AttributeUsage(AttributeTargets.All)]
public sealed class UnsupportedAttribute : Attribute
{
    /// <summary>Records <c>reason</c> as the cause.</summary>
    public UnsupportedAttribute(string reason)
    {
    }
}
