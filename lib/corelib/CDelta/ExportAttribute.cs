using System;

namespace CDelta;

/// <summary>Exports a method, struct, enum or static field with the C ABI and into the package's C header.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Field)]
public sealed class ExportAttribute : Attribute
{
    /// <summary>Exports the declaration under its own name.</summary>
    public ExportAttribute()
    {
    }

    /// <summary>Exports the declaration as <c>name</c>.</summary>
    public ExportAttribute(string name)
    {
    }
}
