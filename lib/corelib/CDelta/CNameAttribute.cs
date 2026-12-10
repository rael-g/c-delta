using System;

namespace CDelta;

/// <summary>Gives a declaration the C name it has in the C library, when it differs from its name here.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Enum)]
public sealed class CNameAttribute : Attribute
{
    /// <summary>Sets the C name to <c>name</c>.</summary>
    public CNameAttribute(string name)
    {
    }
}
