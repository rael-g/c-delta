namespace Std;

public unsafe partial struct File
{
#if OS_WASI
    private const int AppendFlag = 1;
    private const int ReadWriteAccess = 0x14000000;
    private const int ReadOnlyAccess = 0x04000000;
    private const int WriteOnlyAccess = 0x10000000;
    private const int CreateFlag = 0x1000;
    private const int ExclusiveFlag = 0x4000;
    private const int TruncateFlag = 0x8000;
    private const int CloseOnExecFlag = 0;
#elif OS_MACOS
    private const int AppendFlag = 8;
    private const int ReadWriteAccess = 2;
    private const int ReadOnlyAccess = 0;
    private const int WriteOnlyAccess = 1;
    private const int CreateFlag = 0x200;
    private const int ExclusiveFlag = 0x800;
    private const int TruncateFlag = 0x400;
    private const int CloseOnExecFlag = 0x1000000;
#elif OS_FREEBSD
    private const int AppendFlag = 8;
    private const int ReadWriteAccess = 2;
    private const int ReadOnlyAccess = 0;
    private const int WriteOnlyAccess = 1;
    private const int CreateFlag = 0x200;
    private const int ExclusiveFlag = 0x800;
    private const int TruncateFlag = 0x400;
    private const int CloseOnExecFlag = 0x100000;
#else
    private const int AppendFlag = 0x400;
    private const int ReadWriteAccess = 2;
    private const int ReadOnlyAccess = 0;
    private const int WriteOnlyAccess = 1;
    private const int CreateFlag = 0x40;
    private const int ExclusiveFlag = 0x80;
    private const int TruncateFlag = 0x200;
    private const int CloseOnExecFlag = 0x80000;
#endif
    private const int NewFilePermissions = 0x1B6;
    private const int CopyBufferSize = 4096;
    private const int MarkLength = 3;

#if OS_FREESTANDING
    /// <summary>Opens <c>path</c> in <c>mode</c> with <c>access</c>; a combination the modes exclude, such as <c>Append</c> with read access, is illegal behavior.</summary>
    public static Result<File, IoError> Open(string path, FileMode mode, FileAccess access)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Moves the position and returns the new one; before the start is <c>InvalidSeek</c> and a pipe or terminal is <c>Unseekable</c>.</summary>
    public Result<long, IoError> Seek(long offset, SeekOrigin origin)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Returns the length of the file in bytes.</summary>
    public Result<long, IoError> Length()
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Opens <c>path</c> for reading.</summary>
    public static Result<File, IoError> OpenRead(string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Creates or truncates <c>path</c> for writing.</summary>
    public static Result<File, IoError> Create(string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Deletes the file; a missing file succeeds.</summary>
    public static Result<Void, IoError> Delete(string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Reads the whole file into memory from <c>allocator</c>.</summary>
    public static Result<Span<byte>, IoError> ReadAllBytes(IAllocator allocator, string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Reads the whole file as text into memory from <c>allocator</c>, leaving out a UTF-8 byte order mark; bytes that are not UTF-8 are <c>InvalidUtf8</c>.</summary>
    public static Result<string, IoError> ReadAllText(IAllocator allocator, string path)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }

    /// <summary>Creates or truncates <c>path</c> and writes <c>bytes</c>.</summary>
    public static Result<Void, IoError> WriteAllBytes(string path, ReadOnlySpan<byte> bytes)
    {
        CompileError("File needs a POSIX system"u8);
        return default;
    }
#elif !OS_WINDOWS
    [DllImport("c")]
    private static extern int open(byte* path, int flags, __arglist);

    [DllImport("c")]
    private static extern int unlink(byte* path);

    [DllImport("c")]
    private static extern long lseek(int descriptor, long offset, int origin);

    /// <summary>Opens <c>path</c> in <c>mode</c> with <c>access</c>; a combination the modes exclude, such as <c>Append</c> with read access, is illegal behavior.</summary>
    public static Result<File, IoError> Open(string path, FileMode mode, FileAccess access)
    {
        RequireCompatible(mode, access);
        int flags = AccessFlags(access) | ModeFlags(mode);
        return OpenWith(path, flags);
    }

    /// <summary>Moves the position and returns the new one; before the start is <c>InvalidSeek</c> and a pipe or terminal is <c>Unseekable</c>.</summary>
    public Result<long, IoError> Seek(long offset, SeekOrigin origin)
    {
        if ((uint)origin > (uint)SeekOrigin.End)
        {
            Defect.Illegal("seek origin is not a member of SeekOrigin"u8);
        }

        long position = lseek((int)Handle, offset, (int)origin);
        if (position < 0)
        {
            return Errno.ToSeekError(CInterop.Errno());
        }

        return position;
    }

    private static int AccessFlags(FileAccess access) =>
        access == FileAccess.Read ? ReadOnlyAccess : access == FileAccess.Write ? WriteOnlyAccess : ReadWriteAccess;

    private static int ModeFlags(FileMode mode)
    {
        if (mode == FileMode.CreateNew) return CreateFlag | ExclusiveFlag;
        if (mode == FileMode.Create) return CreateFlag | TruncateFlag;
        if (mode == FileMode.Truncate) return TruncateFlag;
        if (mode == FileMode.OpenOrCreate) return CreateFlag;
        if (mode == FileMode.Append) return CreateFlag | AppendFlag;
        return 0;
    }

    /// <summary>Opens <c>path</c> for reading.</summary>
    public static Result<File, IoError> OpenRead(string path)
    {
        return OpenWith(path, ReadOnlyAccess);
    }

    /// <summary>Creates or truncates <c>path</c> for writing.</summary>
    public static Result<File, IoError> Create(string path)
    {
        return OpenWith(path, WriteOnlyAccess | CreateFlag | TruncateFlag);
    }

    /// <summary>Deletes the file; a missing file succeeds.</summary>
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

#if !OS_FREESTANDING
    /// <summary>Returns the length of the file in bytes.</summary>
    public Result<long, IoError> Length()
    {
        long position = Seek(0, SeekOrigin.Current).Try();
        long length = Seek(0, SeekOrigin.End).Try();
        _ = Seek(position, SeekOrigin.Begin).Try();
        return length;
    }

    private static void RequireCompatible(FileMode mode, FileAccess access)
    {
        if (mode < FileMode.CreateNew || mode > FileMode.Append || access < FileAccess.Read || access > FileAccess.ReadWrite)
        {
            Defect.Illegal("file mode or access is not a member of its enum"u8);
        }

        bool writes = access != FileAccess.Read;
        bool needsWrite = mode != FileMode.Open && mode != FileMode.OpenOrCreate;
        if (needsWrite && !writes)
        {
            Defect.Illegal("this file mode needs write access"u8);
        }

        if (mode == FileMode.Append && access != FileAccess.Write)
        {
            Defect.Illegal("append mode excludes read access"u8);
        }
    }

    /// <summary>Reads the whole file into memory from <c>allocator</c>.</summary>
    public static Result<Span<byte>, IoError> ReadAllBytes(IAllocator allocator, string path)
    {
        File file = OpenRead(path).Try();
        Defer(() => file.Dispose());
        long length = file.Length().Try();
        return file.ReadRest(allocator, length);
    }

    /// <summary>Reads the whole file as text into memory from <c>allocator</c>, leaving out a UTF-8 byte order mark; bytes that are not UTF-8 are <c>InvalidUtf8</c>.</summary>
    public static Result<string, IoError> ReadAllText(IAllocator allocator, string path)
    {
        File file = OpenRead(path).Try();
        Defer(() => file.Dispose());
        long length = file.Length().Try();
        if (length >= MarkLength)
        {
            byte* head = stackalloc byte[MarkLength];
            file.Fill(new Span<byte>(head, MarkLength)).Try();
            if (new ReadOnlySpan<byte>(head, MarkLength).StartsWith("\uFEFF"u8))
            {
                length -= MarkLength;
            }
            else
            {
                _ = file.Seek(0, SeekOrigin.Begin).Try();
            }
        }

        Span<byte> bytes = file.ReadRest(allocator, length).Try();
        if (!Text.FromUtf8(bytes).TryGet(out string text, out _))
        {
            Mem.FreeSpan<byte>(allocator, bytes);
            return IoError.InvalidUtf8;
        }

        return text;
    }

    private Result<Span<byte>, IoError> ReadRest(IAllocator allocator, long length)
    {
        if (length > int.MaxValue)
        {
            return IoError.OutOfMemory;
        }

        if (!Mem.AllocSpan<byte>(allocator, (int)length).TryGet(out Span<byte> bytes, out _))
        {
            return IoError.OutOfMemory;
        }

        if (!Fill(bytes).TryGet(out _, out IoError failure))
        {
            Mem.FreeSpan<byte>(allocator, bytes);
            return failure;
        }

        return bytes;
    }

    private Result<Void, IoError> Fill(Span<byte> bytes)
    {
        int filled = 0;
        while (filled < bytes.Length)
        {
            int count = Receive(bytes.Slice(filled)).Try();
            if (count == 0)
            {
                return IoError.EndOfStream;
            }

            filled += count;
        }

        return default;
    }

    /// <summary>Creates or truncates <c>path</c> and writes <c>bytes</c>.</summary>
    public static Result<Void, IoError> WriteAllBytes(string path, ReadOnlySpan<byte> bytes)
    {
        File file = Create(path).Try();
        Defer(() => file.Dispose());
        return file.Send(bytes);
    }
#endif

    /// <summary>Creates or truncates <c>path</c> and writes <c>contents</c>, with no byte order mark.</summary>
    public static Result<Void, IoError> WriteAllText(string path, string contents) => WriteAllBytes(path, contents);
}

static unsafe class FileSystemTests
{
    private const int Room = 4096;

    [Test]
    static Result CreateWriteSeekAndReadBack()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "data.bin").Try();
        File file = Assert.Ok(File.Open(path, FileMode.Create, FileAccess.ReadWrite)).Try();
        Assert.Ok(file.Write("hello world"u8)).Try();
        Assert.Equal(11L, Assert.Ok(file.Length()).Try()).Try();
        Assert.Equal(6L, Assert.Ok(file.Seek(6, SeekOrigin.Begin)).Try()).Try();
        byte* out1 = stackalloc byte[16];
        Assert.Equal(5, Assert.Ok(file.Read(new Span<byte>(out1, 16))).Try()).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(out1, 5), "world"u8)).Try();
        Assert.Equal(0, Assert.Ok(file.Read(new Span<byte>(out1, 16))).Try()).Try();
        Assert.Equal(2L, Assert.Ok(file.Seek(-9, SeekOrigin.End)).Try()).Try();
        Assert.Equal(5L, Assert.Ok(file.Seek(3, SeekOrigin.Current)).Try()).Try();
        file.Dispose();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result SeekBeforeTheStartIsInvalidSeek()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        File file = Assert.Ok(File.Create(path)).Try();
        Assert.Error(IoError.InvalidSeek, file.Seek(-1, SeekOrigin.Begin)).Try();
        file.Dispose();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result OpenModesBehaveAsInDotNet()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        Assert.Error(IoError.NotFound, File.Open(path, FileMode.Open, FileAccess.Read)).Try();
        Assert.Error(IoError.NotFound, File.Open(path, FileMode.Truncate, FileAccess.Write)).Try();
        File.Open(path, FileMode.CreateNew, FileAccess.Write).Try().Dispose();
        Assert.Error(IoError.AlreadyExists, File.Open(path, FileMode.CreateNew, FileAccess.Write)).Try();
        File.WriteAllText(path, "abc").Try();
        File.Open(path, FileMode.OpenOrCreate, FileAccess.Read).Try().Dispose();
        Assert.Equal(3L, Assert.Ok(File.GetStatus(path)).Try().Length).Try();
        File.Open(path, FileMode.Create, FileAccess.Write).Try().Dispose();
        Assert.Equal(0L, Assert.Ok(File.GetStatus(path)).Try().Length).Try();
        File.WriteAllText(path, "abcdef").Try();
        File.Open(path, FileMode.Truncate, FileAccess.Write).Try().Dispose();
        Assert.Equal(0L, Assert.Ok(File.GetStatus(path)).Try().Length).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result AppendWritesAtTheEndWhateverTheSeek()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        File.WriteAllText(path, "abc").Try();
        File file = Assert.Ok(File.Open(path, FileMode.Append, FileAccess.Write)).Try();
        Assert.Equal(0L, Assert.Ok(file.Seek(0, SeekOrigin.Begin)).Try()).Try();
        Assert.Ok(file.Write("def"u8)).Try();
        file.Dispose();
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Equal("abcdef", Assert.Ok(File.ReadAllText(allocator, path)).Try()).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result OpenReadAndCreate()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        Assert.Error(IoError.NotFound, File.OpenRead(path)).Try();
        File.Create(path).Try().Dispose();
        File.WriteAllText(path, "xyz").Try();
        File file = Assert.Ok(File.OpenRead(path)).Try();
        byte* out1 = stackalloc byte[3];
        Assert.Ok(file.ReadExactly(new Span<byte>(out1, 3))).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(out1, 3), "xyz"u8)).Try();
        Assert.Error(Fail(IoError.EndOfStream), file.ReadExactly(new Span<byte>(out1, 1))).Try();
        Assert.Ok(file.Flush()).Try();
        file.Dispose();
        File.Create(path).Try().Dispose();
        Assert.Equal(0L, Assert.Ok(File.GetStatus(path)).Try().Length).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result OpenOnADirectoryFailsToWrite()
    {
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
#if OS_WINDOWS
        Assert.Error(IoError.AccessDenied, File.Open(dir, FileMode.Open, FileAccess.Write)).Try();
#else
        Assert.Error(IoError.IsDirectory, File.Open(dir, FileMode.Open, FileAccess.Write)).Try();
#endif
        temp.Dispose();
        return default;
    }

    [Test]
    static Result DeleteOfAMissingFileSucceeds()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        Assert.Ok(File.Delete(path)).Try();
        File.WriteAllText(path, "x").Try();
        Assert.True(File.Exists(path)).Try();
        Assert.Ok(File.Delete(path)).Try();
        Assert.False(File.Exists(path)).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result ReadAllBytesAndWriteAllBytesRoundTrip()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        byte* data = stackalloc byte[] { 0, 1, 2, 255, 254 };
        File.WriteAllBytes(path, new ReadOnlySpan<byte>(data, 5)).Try();
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Span<byte> read = Assert.Ok(File.ReadAllBytes(allocator, path)).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(data, 5), read)).Try();
        Mem.FreeSpan<byte>(allocator, read);
        Assert.Equal(0, backing.Live).Try();
        File.WriteAllBytes(path, default(ReadOnlySpan<byte>)).Try();
        Span<byte> empty = Assert.Ok(File.ReadAllBytes(allocator, path)).Try();
        Assert.Equal(0, empty.Length).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result ReadAllBytesOfAMissingFileFailsWithoutAllocating()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Error(IoError.NotFound, File.ReadAllBytes(allocator, "cdelta-stdtest-missing/nothing")).Try();
        return Assert.Equal(0, backing.Allocations);
    }

    [Test]
    static Result ReadAllBytesReportsOutOfMemory()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        File.WriteAllText(path, "some content").Try();
        byte* storage = stackalloc byte[4];
        var backing = new TestAllocator(storage, 4);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        Assert.Error(IoError.OutOfMemory, File.ReadAllBytes(allocator, path)).Try();
        Assert.Error(IoError.OutOfMemory, File.ReadAllText(allocator, path)).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result ReadAllTextLeavesOutAByteOrderMarkAndRejectsInvalidUtf8()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        File.WriteAllText(path, "﻿café").Try();
        string text = Assert.Ok(File.ReadAllText(allocator, path)).Try();
        Assert.Equal("café", text).Try();
        ReadOnlySpan<byte> bytes = text;
        Assert.Equal(5, bytes.Length).Try();
        Assert.Equal(1, backing.Live).Try();
        File.WriteAllText(path, "ab").Try();
        Assert.Equal("ab", Assert.Ok(File.ReadAllText(allocator, path)).Try()).Try();
        File.WriteAllText(path, "").Try();
        Assert.Equal("", Assert.Ok(File.ReadAllText(allocator, path)).Try()).Try();
        byte* bad = stackalloc byte[] { 0x61, 0xFF, 0x62, 0x63 };
        File.WriteAllBytes(path, new ReadOnlySpan<byte>(bad, 4)).Try();
        int live = backing.Live;
        Assert.Error(IoError.InvalidUtf8, File.ReadAllText(allocator, path)).Try();
        Assert.Equal(live, backing.Live).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result WriteAllTextWritesNoMarkAndReplacesTheContent()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        File.WriteAllText(path, "long content").Try();
        File.WriteAllText(path, "ab").Try();
        Assert.Equal(2L, Assert.Ok(File.GetStatus(path)).Try().Length).Try();
        temp.Dispose();
        return default;
    }

    [Test]
    static Result PathsWithNulOrTooLongAreRejected()
    {
        Assert.Error(IoError.InvalidName, File.OpenRead("a\0b")).Try();
        Assert.Error(IoError.InvalidName, File.Create("a\0b")).Try();
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
#if OS_WINDOWS
        const int LongLength = WideText.Capacity;
#else
        const int LongLength = NativePath.Capacity;
#endif
        byte* longPath = stackalloc byte[LongLength + 1];
        for (int i = 0; i < LongLength; i++)
        {
            longPath[i] = (byte)'a';
        }

        string tooLong = Utf8.Trusted(new ReadOnlySpan<byte>(longPath, LongLength));
        return Assert.Error(IoError.NameTooLong, File.OpenRead(tooLong));
    }

    [Test]
    static Result HandleIsADescriptorAndLengthOfAnOpenFileIsItsSize()
    {
        byte* b = stackalloc byte[TestPath.Capacity];
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        string dir = temp.Path();
        string path = TestPath.Child(b, dir, "f").Try();
        File.WriteAllText(path, "12345").Try();
        File file = Assert.Ok(File.OpenRead(path)).Try();
        Assert.True(file.Handle > 2).Try();
        Assert.Equal(5L, Assert.Ok(file.Length()).Try()).Try();
        file.Dispose();
        temp.Dispose();
        return default;
    }

    [Test(Panics = "this file mode needs write access")]
    static void OpenCreateWithReadAccessPanics()
    {
        _ = File.Open("unused", FileMode.Create, FileAccess.Read);
    }

    [Test(Panics = "append mode excludes read access")]
    static void OpenAppendWithReadWritePanics()
    {
        _ = File.Open("unused", FileMode.Append, FileAccess.ReadWrite);
    }

    [Test(Panics = "not a member of its enum")]
    static void OpenWithAnUnknownModePanics()
    {
        _ = File.Open("unused", (FileMode)99, FileAccess.Read);
    }

    [Test(Panics = "not a member of its enum")]
    static void OpenWithAnUnknownAccessPanics()
    {
        _ = File.Open("unused", FileMode.Open, (FileAccess)99);
    }

    [Test(Panics = "seek origin is not a member")]
    static void SeekWithAnUnknownOriginPanics()
    {
        File file = default;
        _ = file.Seek(0, (SeekOrigin)7);
    }

    [Test]
    static Result ReadIntoAnEmptyBufferReadsNothing()
    {
        TempDir temp = Assert.Ok(TempDir.Create()).Try();
        byte* b = stackalloc byte[TestPath.Capacity];
        string path = TestPath.Child(b, temp.Path(), "f").Try();
        File.WriteAllText(path, "abc").Try();
        File file = Assert.Ok(File.OpenRead(path)).Try();
        Assert.Equal(0, Assert.Ok(file.Read(default(Span<byte>))).Try()).Try();
        file.Dispose();
        temp.Dispose();
        return default;
    }
}
