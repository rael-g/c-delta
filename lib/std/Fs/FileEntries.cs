namespace Std;

public unsafe partial struct File
{
#if OS_FREESTANDING || OS_WASI || OS_FREEBSD
    /// <summary>Returns whether <c>path</c> names an existing entry that is not a directory, following links; false on any error.</summary>
    public static bool Exists(string path)
    {
        CompileError("File.Exists needs Linux or macOS"u8);
        return false;
    }

    /// <summary>Moves the file <c>sourceFileName</c> to <c>destFileName</c>.</summary>
    public static Result<Void, IoError> Move(string sourceFileName, string destFileName)
    {
        CompileError("File.Move needs Linux or macOS"u8);
        return default;
    }

    /// <summary>Copies the file <c>sourceFileName</c> to <c>destFileName</c>.</summary>
    public static Result<Void, IoError> Copy(string sourceFileName, string destFileName)
    {
        CompileError("File.Copy needs Linux or macOS"u8);
        return default;
    }

    /// <summary>Returns the status of <c>path</c>, following links; a link to a missing target is <c>NotFound</c>.</summary>
    public static Result<FileStatus, IoError> GetStatus(string path)
    {
        CompileError("File.GetStatus needs Linux, macOS or Windows"u8);
        return default;
    }

    /// <summary>Returns the status of the open file.</summary>
    public Result<FileStatus, IoError> GetStatus()
    {
        CompileError("File.GetStatus needs Linux or macOS"u8);
        return default;
    }
#elif !OS_WINDOWS
    private const int PermissionMask = 0x1FF;
    private const int TimesPerFile = 2;
    private const int PartsPerTime = 2;
#if OS_MACOS
    private const long LeaveUnchanged = -2;
#else
    private const long LeaveUnchanged = 0x3FFFFFFE;
#endif

    [DllImport("c")]
    private static extern int link(byte* existing, byte* added);

    [DllImport("c")]
    private static extern int rename(byte* source, byte* target);

    [DllImport("c")]
    private static extern int fchmod(int descriptor, uint permissions);

    [DllImport("c")]
    private static extern int futimens(int descriptor, long* times);

    /// <summary>Returns whether <c>path</c> names an existing entry that is not a directory, following links; false on any error.</summary>
    public static bool Exists(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        if (NativePath.Terminate(path, terminated).IsError)
        {
            return false;
        }

        NativeStatus status = default;
        return NativeStat.At(terminated, true, &status) && NativeStat.Kind(status.Mode) != FileKind.Directory;
    }

    /// <summary>Returns the status of <c>path</c>, following links; a link to a missing target is <c>NotFound</c>.</summary>
    public static Result<FileStatus, IoError> GetStatus(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        NativeStatus status = default;
        if (!NativeStat.At(terminated, true, &status))
        {
            return Errno.ToError(CInterop.Errno());
        }

        return NativeStat.Public(status);
    }

    /// <summary>Moves the file <c>sourceFileName</c> to <c>destFileName</c>.</summary>
    public static Result<Void, IoError> Move(string sourceFileName, string destFileName)
    {
        byte* source = stackalloc byte[NativePath.Capacity];
        byte* target = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(sourceFileName, source).Try();
        NativePath.Terminate(destFileName, target).Try();
        NativeStatus status = default;
        if (!NativeStat.At(source, false, &status) || NativeStat.Kind(status.Mode) == FileKind.Directory)
        {
            return IoError.NotFound;
        }

        bool plain = NativeStat.Kind(status.Mode) == FileKind.File;
        if (plain && link(source, target) == 0)
        {
            return Delete(sourceFileName);
        }

        if (NativeStat.At(target, false, &status))
        {
            if (Mem.Eql<byte>(sourceFileName, destFileName))
            {
                return default;
            }

            return IoError.AlreadyExists;
        }

        if (rename(source, target) == 0)
        {
            return default;
        }

        int code = CInterop.Errno();
        if (code != Errno.CrossDevice)
        {
            return Errno.ToError(code);
        }

        Copy(sourceFileName, destFileName).Try();
        return Delete(sourceFileName);
    }

    /// <summary>Copies the file <c>sourceFileName</c> to <c>destFileName</c>.</summary>
    public static Result<Void, IoError> Copy(string sourceFileName, string destFileName)
    {
        File source = OpenRead(sourceFileName).Try();
        Defer(() => source.Dispose());
        NativeStatus status = default;
        if (!NativeStat.Of((int)source.Handle, &status))
        {
            return Errno.ToError(CInterop.Errno());
        }

        if (NativeStat.Kind(status.Mode) == FileKind.Directory)
        {
            return IoError.IsDirectory;
        }

        File target = Open(destFileName, FileMode.CreateNew, FileAccess.Write).Try();
        Result<Void, IoError> copied = Transfer(source, target, status);
        target.Dispose();
        if (copied.IsError)
        {
            _ = Delete(destFileName);
        }

        return copied;
    }

    /// <summary>Returns the status of the open file.</summary>
    public Result<FileStatus, IoError> GetStatus()
    {
        NativeStatus status = default;
        if (!NativeStat.Of((int)Handle, &status))
        {
            return Errno.ToError(CInterop.Errno());
        }

        return NativeStat.Public(status);
    }

    private static Result<Void, IoError> Transfer(File source, File target, NativeStatus status)
    {
        byte* chunk = stackalloc byte[CopyBufferSize];
        while (true)
        {
            int count = source.Receive(new Span<byte>(chunk, CopyBufferSize)).Try();
            if (count == 0)
            {
                break;
            }

            target.Send(new ReadOnlySpan<byte>(chunk, count)).Try();
        }

        long* times = stackalloc long[TimesPerFile * PartsPerTime];
        times[0] = 0;
        times[1] = LeaveUnchanged;
        times[PartsPerTime] = status.Seconds;
        times[PartsPerTime + 1] = status.Nanoseconds;
        if (fchmod((int)target.Handle, (uint)(status.Mode & PermissionMask)) != 0 || futimens((int)target.Handle, times) != 0)
        {
            return Errno.ToError(CInterop.Errno());
        }

        return default;
    }
#endif
}
