namespace System.Runtime.InteropServices;

public struct CULong
{
    private nuint _value;

    public CULong(uint value)
    {
    }

    public CULong(nuint value)
    {
    }

    public nuint Value => _value;
}
