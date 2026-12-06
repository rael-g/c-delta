namespace CDelta;

/// <summary>The C ABI a build targets.</summary>
public enum Abi
{
    /// <summary>The GNU C library ABI.</summary>
    Gnu,
    /// <summary>The musl C library ABI.</summary>
    Musl,
    /// <summary>The Microsoft Visual C++ ABI.</summary>
    Msvc,
    /// <summary>No C library ABI, as in a freestanding build.</summary>
    None,
}
