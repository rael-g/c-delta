using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Field)]
public sealed class CMacroAttribute : Attribute
{
    public CMacroAttribute()
    {
    }

    public CMacroAttribute(string template)
    {
    }
}
