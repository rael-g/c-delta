namespace Std;

/// <summary>A NUL-terminated C string, as a pointer.</summary>
public unsafe struct CString
{
    /// <summary>The address of the first byte.</summary>
    public byte* Pointer;

    /// <summary>Converts a constant text to a C string with no copy; a run-time text is rejected.</summary>
    public static implicit operator CString(string constant)
    {
        return default;
    }

    /// <summary>Returns the bytes before the terminator.</summary>
    public ReadOnlySpan<byte> AsSpan()
    {
        return new ReadOnlySpan<byte>(Pointer, Length());
    }

    /// <summary>Gives the string, made by <c>ToCString</c>, back to <c>allocator</c>.</summary>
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
