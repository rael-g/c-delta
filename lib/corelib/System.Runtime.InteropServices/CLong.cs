namespace System.Runtime.InteropServices;

/// <summary>The C <c>long</c>: 32 bits where C's is, 64 bits where it is.</summary>
public struct CLong
{
    private nint _value;

    /// <summary>Makes a value from <c>value</c>.</summary>
    public CLong(int value)
    {
    }

    /// <summary>Makes a value from <c>value</c>, which must fit the size of C's <c>long</c>.</summary>
    public CLong(nint value)
    {
    }

    /// <summary>The value, widened to <c>nint</c>.</summary>
    public nint Value => _value;
}
