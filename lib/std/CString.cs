namespace Std;

public unsafe struct CString
{
    public byte* Pointer;

    public static implicit operator CString(string constant)
    {
        return default;
    }

    public ReadOnlySpan<byte> AsSpan()
    {
        return new ReadOnlySpan<byte>(Pointer, Length());
    }

    public void Free(IAllocator allocator)
    {
        allocator.Free(new Span<byte>(Pointer, Length() + 1));
    }

    private int Length()
    {
        int length = 0;
        while (Pointer[length] != 0)
        {
            length++;
        }

        return length;
    }
}
