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

static unsafe class FileEntriesTests
{
#if !OS_WINDOWS
    [Test]
    static Result ExistsIsTrueOnlyForFilesAndFalseOnErrors()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-exists").Try();
        string path = TestDir.Child(b, dir, "f").Try();
        Assert.False(File.Exists(path)).Try();
        File.WriteAllText(path, "x").Try();
        Assert.True(File.Exists(path)).Try();
        Assert.False(File.Exists(dir)).Try();
        Assert.False(File.Exists("a\0b")).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result GetStatusDescribesKindLengthAndTime()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-status").Try();
        string path = TestDir.Child(b, dir, "f").Try();
        File.WriteAllText(path, "12345").Try();
        FileStatus file = Assert.Ok(File.GetStatus(path)).Try();
        Assert.Equal(FileKind.File, file.Kind).Try();
        Assert.Equal(5L, file.Length).Try();
        Assert.True(file.LastWriteTimeUnixNanoseconds > 1_600_000_000L * 1_000_000_000L).Try();
        FileStatus directory = Assert.Ok(File.GetStatus(dir)).Try();
        Assert.Equal(FileKind.Directory, directory.Kind).Try();
        Assert.Error(IoError.NotFound, File.GetStatus("/tmp/cdelta-stdtest-absent/none")).Try();
        Assert.Error(IoError.InvalidName, File.GetStatus("a\0b")).Try();
        File open = Assert.Ok(File.OpenRead(path)).Try();
        FileStatus viaHandle = Assert.Ok(open.GetStatus()).Try();
        Assert.Equal(5L, viaHandle.Length).Try();
        Assert.Equal(FileKind.File, viaHandle.Kind).Try();
        open.Dispose();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result MoveRenamesAndRefusesToOverwrite()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-move").Try();
        string from = TestDir.Child(b, dir, "from").Try();
        string to = TestDir.Child(c, dir, "to").Try();
        File.WriteAllText(from, "payload").Try();
        Assert.False(File.Move(from, to).IsError).Try();
        Assert.False(File.Exists(from)).Try();
        Assert.Equal(7L, Assert.Ok(File.GetStatus(to)).Try().Length).Try();
        File.WriteAllText(from, "other").Try();
        Assert.Error(IoError.AlreadyExists, File.Move(from, to)).Try();
        Assert.True(File.Exists(from)).Try();
        Assert.Equal(7L, Assert.Ok(File.GetStatus(to)).Try().Length).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result MoveOfAMissingFileOrADirectoryIsNotFound()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-movemissing").Try();
        string from = TestDir.Child(b, dir, "from").Try();
        string to = TestDir.Child(c, dir, "to").Try();
        Assert.Error(IoError.NotFound, File.Move(from, to)).Try();
        Assert.Error(IoError.NotFound, File.Move(dir, to)).Try();
        Assert.Error(IoError.InvalidName, File.Move("a\0b", to)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result MoveOntoItselfSucceedsAndKeepsTheFile()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-moveself").Try();
        string path = TestDir.Child(b, dir, "f").Try();
        File.WriteAllText(path, "keep").Try();
        Assert.False(File.Move(path, path).IsError).Try();
        Assert.True(File.Exists(path)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result CopyDuplicatesContentAndRefusesToOverwrite()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-copy").Try();
        string from = TestDir.Child(b, dir, "from").Try();
        string to = TestDir.Child(c, dir, "to").Try();
        File.WriteAllText(from, "payload").Try();
        Assert.False(File.Copy(from, to).IsError).Try();
        Assert.True(File.Exists(from)).Try();
        FileStatus source = Assert.Ok(File.GetStatus(from)).Try();
        FileStatus copy = Assert.Ok(File.GetStatus(to)).Try();
        Assert.Equal(7L, copy.Length).Try();
        Assert.Equal(source.LastWriteTimeUnixNanoseconds, copy.LastWriteTimeUnixNanoseconds).Try();
        Assert.Error(IoError.AlreadyExists, File.Copy(from, to)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result CopyOfALargeFileTransfersEverything()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-copybig").Try();
        string from = TestDir.Child(b, dir, "from").Try();
        string to = TestDir.Child(c, dir, "to").Try();
        File file = Assert.Ok(File.Create(from)).Try();
        byte* block = stackalloc byte[1000];
        for (int i = 0; i < 1000; i++)
        {
            block[i] = (byte)(i % 251);
        }

        for (int i = 0; i < 300; i++)
        {
            Assert.Ok(file.Write(new ReadOnlySpan<byte>(block, 1000))).Try();
        }

        file.Dispose();
        Assert.False(File.Copy(from, to).IsError).Try();
        Assert.Equal(300000L, Assert.Ok(File.GetStatus(to)).Try().Length).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result CopyErrors()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* c = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "entries-copyerrors").Try();
        string to = TestDir.Child(c, dir, "to").Try();
        Assert.Error(IoError.NotFound, File.Copy("/tmp/cdelta-stdtest-absent/none", to)).Try();
        Assert.Error(IoError.IsDirectory, File.Copy(dir, to)).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif
}
