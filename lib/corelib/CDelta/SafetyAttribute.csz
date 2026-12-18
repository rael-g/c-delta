using System;

namespace CDelta;

/// <summary>Turns every safety check on or off for a method, a type or a package, in every build mode.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Assembly)]
public sealed class SafetyAttribute : Attribute
{
    /// <summary>Sets whether the checks run, <c>true</c> for all on and <c>false</c> for all off.</summary>
    public SafetyAttribute(bool enabled)
    {
    }
}
