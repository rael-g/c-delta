namespace Std;

public unsafe partial struct File
{
#if OS_WASI
    private const int ReadOnlyAccess = 0x04000000;
    private const int WriteOnlyAccess = 0x10000000;
    private const int CreateFlag = 0x1000;
    private const int ExclusiveFlag = 0x4000;
    private const int TruncateFlag = 0x8000;
    private const int CloseOnExecFlag = 0;
#elif OS_MACOS
    private const int ReadOnlyAccess = 0;
    private const int WriteOnlyAccess = 1;
    private const int CreateFlag = 0x200;
    private const int ExclusiveFlag = 0x800;
    private const int TruncateFlag = 0x400;
    private const int CloseOnExecFlag = 0x1000000;
#elif OS_FREEBSD
    private const int ReadOnlyAccess = 0;
    private const int WriteOnlyAccess = 1;
    private const int CreateFlag = 0x200;
    private const int ExclusiveFlag = 0x800;
    private const int TruncateFlag = 0x400;
    private const int CloseOnExecFlag = 0x100000;
#else
    private const int ReadOnlyAccess = 0;
    private const int WriteOnlyAccess = 1;
    private const int CreateFlag = 0x40;
    private const int ExclusiveFlag = 0x80;
    private const int TruncateFlag = 0x200;
    private const int CloseOnExecFlag = 0x80000;
#endif
    private const int NewFilePermissions = 0x1B6;
    private const int FromEnd = 2;
    private const int FromStart = 0;
    private const int CopyBufferSize = 4096;

#if OS_WINDOWS || OS_FREESTANDING
    public static Result<File, IoError> OpenRead(string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    public static Result<File, IoError> Create(string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    public static Result<Void, IoError> Delete(string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    public static Result<Span<byte>, IoError> ReadAllBytes(IAllocator allocator, string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    public static Result<Void, IoError> WriteAllBytes(string path, ReadOnlySpan<byte> bytes)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }
#else
    [DllImport("c")]
    private static extern int open(byte* path, int flags, __arglist);

    [DllImport("c")]
    private static extern int unlink(byte* path);

    [DllImport("c")]
    private static extern long lseek(int descriptor, long offset, int origin);

    public static Result<File, IoError> OpenRead(string path)
    {
        return OpenWith(path, ReadOnlyAccess);
    }

    public static Result<File, IoError> Create(string path)
    {
        return OpenWith(path, WriteOnlyAccess | CreateFlag | TruncateFlag);
    }

    public static Result<Void, IoError> Delete(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        if (unlink(terminated) != 0)
        {
            IoError error = Errno.ToError(CInterop.Errno());
            if (error != IoError.NotFound)
            {
                return error;
            }
        }

        return default;
    }

    public static Result<Span<byte>, IoError> ReadAllBytes(IAllocator allocator, string path)
    {
        File file = OpenRead(path).Try();
        Defer(() => file.Dispose());
        long length = lseek((int)file.Handle, 0, FromEnd);
        if (length < 0 || lseek((int)file.Handle, 0, FromStart) < 0)
        {
            return Errno.ToError(CInterop.Errno());
        }

        if (length > int.MaxValue)
        {
            return IoError.OutOfMemory;
        }

        if (!Mem.AllocSpan<byte>(allocator, (int)length).TryGet(out Span<byte> bytes, out _))
        {
            return IoError.OutOfMemory;
        }

        int filled = 0;
        while (filled < bytes.Length)
        {
            if (!file.Receive(bytes.Slice(filled)).TryGet(out int count, out IoError error))
            {
                Mem.FreeSpan<byte>(allocator, bytes);
                return error;
            }

            if (count == 0)
            {
                Mem.FreeSpan<byte>(allocator, bytes);
                return IoError.EndOfStream;
            }

            filled += count;
        }

        return bytes;
    }

    public static Result<Void, IoError> WriteAllBytes(string path, ReadOnlySpan<byte> bytes)
    {
        File file = Create(path).Try();
        Defer(() => file.Dispose());
        return file.Send(bytes);
    }

    private static Result<File, IoError> OpenWith(string path, int flags)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        while (true)
        {
            int descriptor = open(terminated, flags | CloseOnExecFlag, __arglist(NewFilePermissions));
            if (descriptor >= 0)
            {
                return new File { Handle = descriptor };
            }

            int code = CInterop.Errno();
            if (code != Errno.Interrupted)
            {
                return Errno.ToError(code);
            }
        }
    }
#endif
}
