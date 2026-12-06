namespace CDelta;

/// <summary>The optimization and safety mode of a build.</summary>
public enum BuildMode
{
    /// <summary>Debug information and safety checks, no optimization.</summary>
    Debug,
    /// <summary>Optimized, with safety checks.</summary>
    ReleaseSafe,
    /// <summary>Optimized, with no safety checks.</summary>
    ReleaseFast,
    /// <summary>Optimized for size, with no safety checks.</summary>
    ReleaseSmall,
}
