namespace Std;

public unsafe struct File : IReader, IWriter, IDisposable
{
    public nint Handle;

#if OS_WINDOWS || OS_FREESTANDING
    public Result<int> Read(Span<byte> buffer)
    {
        CompileError("File needs a POSIX system"u8);
        return 0;
    }

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    public void Dispose()
    {
        CompileError("File needs a POSIX system"u8);
    }
#else
    [DllImport("c")]
    private static extern nint read(int descriptor, byte* bytes, nuint count);

    [DllImport("c")]
    private static extern nint write(int descriptor, byte* bytes, nuint count);

    [DllImport("c")]
    private static extern int close(int descriptor);

    public Result<int> Read(Span<byte> buffer)
    {
        if (buffer.Length == 0)
        {
            return 0;
        }

        fixed (byte* bytes = buffer)
        {
            while (true)
            {
                nint count = read((int)Handle, bytes, (nuint)buffer.Length);
                if (count >= 0)
                {
                    return (int)count;
                }

                int code = CInterop.Errno();
                if (code != Errno.Interrupted)
                {
                    return Fail(Errno.ToError(code));
                }
            }
        }
    }

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        fixed (byte* bytes = buffer)
        {
            int written = 0;
            while (written < buffer.Length)
            {
                nint count = write((int)Handle, bytes + written, (nuint)(buffer.Length - written));
                if (count >= 0)
                {
                    written += (int)count;
                    continue;
                }

                int code = CInterop.Errno();
                if (code != Errno.Interrupted)
                {
                    return Fail(Errno.ToError(code));
                }
            }
        }

        return default;
    }

    public void Dispose()
    {
        _ = close((int)Handle);
    }
#endif

    public Result ReadExactly(Span<byte> buffer)
    {
        int filled = 0;
        while (filled < buffer.Length)
        {
            int count = Read(buffer.Slice(filled)).Try();
            if (count == 0)
            {
                return Fail(IoError.EndOfStream);
            }

            filled += count;
        }

        return default;
    }

    public Result Flush()
    {
        return default;
    }
}
