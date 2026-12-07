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

static unsafe class DirectoryTests
{
#if !OS_WINDOWS
    [Test]
    static Result CreateDirectoryCreatesMissingParentsAndAcceptsExistingOnes()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "dir-create").Try();
        string nested = string.Format(new Span<byte>(b, TestDir.Capacity), $"{dir}/one/two/three").Try();
        Assert.False(Directory.CreateDirectory(nested).IsError).Try();
        Assert.True(Directory.Exists(nested)).Try();
        Assert.False(Directory.CreateDirectory(nested).IsError).Try();
        Assert.False(Directory.CreateDirectory(dir).IsError).Try();
        Assert.False(Directory.CreateDirectory("/").IsError).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result CreateDirectoryOverAFileFails()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "dir-overfile").Try();
        string file = TestDir.Child(b, dir, "f").Try();
        File.WriteAllText(file, "x").Try();
        Assert.True(Directory.CreateDirectory(file).IsError).Try();
        byte* c = stackalloc byte[TestDir.Capacity];
        string below = string.Format(new Span<byte>(c, TestDir.Capacity), $"{file}/child").Try();
        Assert.True(Directory.CreateDirectory(below).IsError).Try();
        Assert.Error(IoError.InvalidName, Directory.CreateDirectory("a\0b")).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result ExistsIsTrueOnlyForDirectories()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "dir-exists").Try();
        string file = TestDir.Child(b, dir, "f").Try();
        File.WriteAllText(file, "x").Try();
        Assert.True(Directory.Exists(dir)).Try();
        Assert.False(Directory.Exists(file)).Try();
        Assert.False(Directory.Exists("/tmp/cdelta-stdtest-absent")).Try();
        Assert.False(Directory.Exists("a\0b")).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result CurrentDirectoryCanBeReadAndChangedAndRestored()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "dir-cwd").Try();
        byte* storage = stackalloc byte[8192];
        var backing = new TestAllocator(storage, 8192);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string before = Assert.Ok(Directory.GetCurrentDirectory(allocator)).Try();
        Assert.False(Directory.SetCurrentDirectory(dir).IsError).Try();
        string inside = Assert.Ok(Directory.GetCurrentDirectory(allocator)).Try();
        Assert.True(inside.EndsWith("cdelta-stdtest-dir-cwd")).Try();
        Assert.False(Directory.SetCurrentDirectory(before).IsError).Try();
        Assert.Equal(before, Assert.Ok(Directory.GetCurrentDirectory(allocator)).Try()).Try();
        allocator.Free(before);
        allocator.Free(inside);
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result SetCurrentDirectoryErrors()
    {
        Assert.Error(IoError.NotFound, Directory.SetCurrentDirectory("/tmp/cdelta-stdtest-absent")).Try();
        return Assert.Error(IoError.InvalidName, Directory.SetCurrentDirectory("a\0b"));
    }
#endif

    [Test]
    static Result GetCurrentDirectoryReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[2];
        var backing = new TestAllocator(storage, 2);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        return Assert.Error(IoError.OutOfMemory, Directory.GetCurrentDirectory(allocator));
    }
}
