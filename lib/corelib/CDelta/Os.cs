namespace CDelta;

/// <summary>The operating system a build targets.</summary>
public enum Os
{
    /// <summary>Linux.</summary>
    Linux,
    /// <summary>Windows.</summary>
    Windows,
    /// <summary>macOS.</summary>
    MacOs,
    /// <summary>FreeBSD.</summary>
    FreeBsd,
    /// <summary>WASI.</summary>
    Wasi,
    /// <summary>No operating system.</summary>
    Freestanding,
}
