namespace Std;

internal static unsafe class NativePath
{
#if OS_MACOS || OS_FREEBSD
    public const int Capacity = 1024;
#else
    public const int Capacity = 4096;
#endif

    public static Result<Void, IoError> Terminate(string path, byte* buffer)
    {
        ReadOnlySpan<byte> bytes = path;
        if (bytes.IndexOf((byte)0) >= 0)
        {
            return IoError.InvalidName;
        }

        if (bytes.Length >= Capacity)
        {
            return IoError.NameTooLong;
        }

        Mem.Copy(bytes, new Span<byte>(buffer, bytes.Length));
        buffer[bytes.Length] = 0;
        return default;
    }
}

static unsafe class NativePathTests
{
    [Test]
    static Result TerminateCopiesThePathWithANulTerminator()
    {
        byte* buffer = stackalloc byte[NativePath.Capacity];
        buffer[3] = 0x7F;
        Assert.False(NativePath.Terminate("abc", buffer).IsError).Try();
        Assert.Equal((int)'a', (int)buffer[0]).Try();
        Assert.Equal((int)'c', (int)buffer[2]).Try();
        Assert.Equal(0, (int)buffer[3]).Try();
        Assert.False(NativePath.Terminate("", buffer).IsError).Try();
        return Assert.Equal(0, (int)buffer[0]);
    }

    [Test]
    static Result TerminateRejectsNulBytesAndPathsThatDoNotFit()
    {
        byte* buffer = stackalloc byte[NativePath.Capacity];
        Assert.Error(IoError.InvalidName, NativePath.Terminate("a\0b", buffer)).Try();
        byte* longPath = stackalloc byte[NativePath.Capacity + 1];
        for (int i = 0; i < NativePath.Capacity; i++)
        {
            longPath[i] = (byte)'a';
        }

        string atLimit = Utf8.Trusted(new ReadOnlySpan<byte>(longPath, NativePath.Capacity - 1));
        Assert.False(NativePath.Terminate(atLimit, buffer).IsError).Try();
        string overLimit = Utf8.Trusted(new ReadOnlySpan<byte>(longPath, NativePath.Capacity));
        return Assert.Error(IoError.NameTooLong, NativePath.Terminate(overLimit, buffer));
    }
}
