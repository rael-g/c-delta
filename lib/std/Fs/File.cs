namespace Std;

/// <summary>An unbuffered open file, a reader and a writer; it must be disposed.</summary>
public unsafe partial struct File : IReader, IWriter, IDisposable
{
    /// <summary>The file descriptor or the Win32 handle.</summary>
    public nint Handle;

#if OS_FREESTANDING
    /// <summary>Reads up to <c>buffer.Length</c> bytes and returns the count, 0 only at the end of the file or for an empty buffer.</summary>
    public Result<int> Read(Span<byte> buffer)
    {
        CompileError("File needs a POSIX system"u8);
        return 0;
    }

    /// <summary>Writes the whole buffer or fails.</summary>
    public Result Write(ReadOnlySpan<byte> buffer)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Closes the file and drops the error of closing.</summary>
    public void Dispose()
    {
        CompileError("File needs a POSIX system"u8);
    }
#elif !OS_WINDOWS
    [DllImport("c")]
    private static extern nint read(int descriptor, byte* bytes, nuint count);

    [DllImport("c")]
    private static extern nint write(int descriptor, byte* bytes, nuint count);

    [DllImport("c")]
    private static extern int close(int descriptor);

    private Result<int, IoError> Receive(Span<byte> buffer)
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
                    return Errno.ToError(code);
                }
            }
        }
    }

    private Result<Void, IoError> Send(ReadOnlySpan<byte> buffer)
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
                    return Errno.ToError(code);
                }
            }
        }

        return default;
    }

    /// <summary>Closes the file and drops the error of closing.</summary>
    public void Dispose()
    {
        _ = close((int)Handle);
    }
#endif

#if !OS_FREESTANDING
    /// <summary>Reads up to <c>buffer.Length</c> bytes and returns the count, 0 only at the end of the file or for an empty buffer.</summary>
    public Result<int> Read(Span<byte> buffer)
    {
        return Receive(buffer).Try();
    }

    /// <summary>Writes the whole buffer or fails.</summary>
    public Result Write(ReadOnlySpan<byte> buffer)
    {
        Send(buffer).Try();
        return default;
    }
#endif

    /// <summary>Reads until the buffer is full, or fails with <c>EndOfStream</c> before that.</summary>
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

    /// <summary>Does nothing; a file is unbuffered.</summary>
    public Result Flush()
    {
        return default;
    }
}
