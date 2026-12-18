namespace System.Runtime.CompilerServices;

/// <summary>Marks a declaration that only a compiler supporting the named feature may use.</summary>
[AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
public sealed class CompilerFeatureRequiredAttribute : Attribute
{
    /// <summary>The feature name for <c>ref struct</c> types.</summary>
    public const string RefStructs = nameof(RefStructs);

    /// <summary>The feature name for <c>required</c> members.</summary>
    public const string RequiredMembers = nameof(RequiredMembers);

    /// <summary>Requires the feature called <c>featureName</c>.</summary>
    public CompilerFeatureRequiredAttribute(string featureName)
    {
        FeatureName = featureName;
    }

    /// <summary>The name of the required feature.</summary>
    public string FeatureName { get; }

    /// <summary>Whether a compiler may ignore the feature when it does not know it.</summary>
    public bool IsOptional { get; init; }
}
