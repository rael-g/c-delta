namespace CDelta;

/// <summary>A comptime description of one place that refers to a type or method.</summary>
public readonly struct ReferenceInfo
{
    /// <summary>The type that contains the reference.</summary>
    public readonly TypeInfo Within;

    /// <summary>Where the reference is written.</summary>
    public readonly SourceLocation Location;
}
