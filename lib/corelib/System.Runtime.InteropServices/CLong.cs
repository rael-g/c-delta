namespace System.Runtime.InteropServices;

public struct CLong
{
    private nint _value;

    public CLong(int value)
    {
    }

    public CLong(nint value)
    {
    }

    public nint Value => _value;
}
