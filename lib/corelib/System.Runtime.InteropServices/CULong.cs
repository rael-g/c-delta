namespace System.Runtime.InteropServices;

/// <summary>The C <c>unsigned long</c>: 32 bits where C's is, 64 bits where it is.</summary>
public struct CULong
{
    private nuint _value;

    /// <summary>Makes a value from <c>value</c>.</summary>
    public CULong(uint value)
    {
    }

    /// <summary>Makes a value from <c>value</c>, which must fit the size of C's <c>unsigned long</c>.</summary>
    public CULong(nuint value)
    {
    }

    /// <summary>The value, widened to <c>nuint</c>.</summary>
    public nuint Value => _value;
}
