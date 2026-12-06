namespace Std;

/// <summary>Operations on directories.</summary>
public static unsafe partial class Directory
{
#if OS_FREESTANDING
    /// <summary>Creates the directory and its missing parents; an existing directory is accepted.</summary>
    public static Result<Void, IoError> CreateDirectory(string path)
    {
        CompileError("Directory needs a POSIX system"u8);
        return default;
    }

    /// <summary>Returns the current directory as text from <c>allocator</c>.</summary>
    public static Result<string, IoError> GetCurrentDirectory(IAllocator allocator)
    {
        CompileError("Directory needs a POSIX system"u8);
        return default;
    }

    /// <summary>Makes <c>path</c> the current directory.</summary>
    public static Result<Void, IoError> SetCurrentDirectory(string path)
    {
        CompileError("Directory needs a POSIX system"u8);
        return default;
    }
#elif !OS_WINDOWS
    private const uint NewDirectoryPermissions = 0x1FF;
    private const byte Separator = (byte)'/';

    [DllImport("c")]
    private static extern int mkdir(byte* path, uint permissions);

    [DllImport("c")]
    private static extern void* opendir(byte* path);

    [DllImport("c")]
    private static extern int closedir(void* directory);

    [DllImport("c")]
    private static extern int chdir(byte* path);

    [DllImport("c")]
    private static extern byte* getcwd(byte* buffer, nuint size);

    /// <summary>Creates the directory and its missing parents; an existing directory is accepted.</summary>
    public static Result<Void, IoError> CreateDirectory(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        ReadOnlySpan<byte> bytes = path;
        for (int i = 1; i < bytes.Length; i++)
        {
            if (terminated[i] == Separator && terminated[i - 1] != Separator)
            {
                terminated[i] = 0;
                Result<Void, IoError> parent = Make(terminated);
                terminated[i] = Separator;
                _ = parent.Try();
            }
        }

        return Make(terminated);
    }

    /// <summary>Returns the current directory as text from <c>allocator</c>.</summary>
    public static Result<string, IoError> GetCurrentDirectory(IAllocator allocator)
    {
        byte* buffer = stackalloc byte[NativePath.Capacity];
        if (getcwd(buffer, (nuint)NativePath.Capacity) == null)
        {
            return Errno.ToError(CInterop.Errno());
        }

        var held = new CString { Pointer = buffer };
        if (!Mem.Dupe<byte>(allocator, held.AsSpan()).TryGet(out Span<byte> copy, out _))
        {
            return IoError.OutOfMemory;
        }

        return Utf8.Trusted(copy);
    }

    /// <summary>Makes <c>path</c> the current directory.</summary>
    public static Result<Void, IoError> SetCurrentDirectory(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        if (chdir(terminated) != 0)
        {
            return Errno.ToError(CInterop.Errno());
        }

        return default;
    }

    private static Result<Void, IoError> Make(byte* path)
    {
        if (mkdir(path, NewDirectoryPermissions) == 0)
        {
            return default;
        }

        int code = CInterop.Errno();
        void* existing = opendir(path);
        if (existing == null)
        {
            return Errno.ToError(code);
        }

        _ = closedir(existing);
        return default;
    }
#endif
}
