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

static unsafe class CStringTests
{
    [Test]
    static Result ToCStringCopiesTheBytesWithATerminator()
    {
        byte* storage = stackalloc byte[64];
        var backing = new TestAllocator(storage, 64);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        CString text = Assert.Ok("hello".ToCString(allocator)).Try();
        Assert.Equal(5, text.AsSpan().Length).Try();
        Assert.True(Mem.Eql(text.AsSpan(), "hello"u8)).Try();
        Assert.Equal(0, (int)text.Pointer[5]).Try();
        Assert.Equal(1, backing.Live).Try();
        text.Free(allocator);
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result AnEmptyStringGivesAnEmptyCString()
    {
        byte* storage = stackalloc byte[64];
        var backing = new TestAllocator(storage, 64);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        CString text = Assert.Ok("".ToCString(allocator)).Try();
        Assert.Equal(0, text.AsSpan().Length).Try();
        Assert.Equal(0, (int)text.Pointer[0]).Try();
        text.Free(allocator);
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result AConstantStringConvertsToACString()
    {
        CString text = "constant";
        Assert.True(Mem.Eql(text.AsSpan(), "constant"u8)).Try();
        Assert.Equal(0, (int)text.Pointer[8]).Try();
        return default;
    }

    [Test]
    static Result ToCStringReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[2];
        var backing = new TestAllocator(storage, 2);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        return Assert.Error(AllocError.OutOfMemory, "too long".ToCString(allocator));
    }

    [Test]
    static Result AsSpanStopsAtTheFirstNul()
    {
        byte* bytes = stackalloc byte[] { 0x61, 0x62, 0, 0x63 };
        var text = new CString { Pointer = bytes };
        return Assert.Equal(2, text.AsSpan().Length);
    }
}
