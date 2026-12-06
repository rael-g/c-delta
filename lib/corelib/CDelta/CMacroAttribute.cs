using System;

namespace CDelta;

/// <summary>Marks an extern method as a call to a C function-like macro, or a static field as an object-like macro.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field)]
public sealed class CMacroAttribute : Attribute
{
    /// <summary>Uses the macro named like the method or field.</summary>
    public CMacroAttribute()
    {
    }

    /// <summary>Expands <c>template</c>, with <c>{0}</c> and so on for the arguments and <c>{T}</c> for the type argument, in place of a call.</summary>
    public CMacroAttribute(string template)
    {
    }
}
