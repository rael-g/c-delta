namespace Std;

#if !(OS_WINDOWS || OS_FREESTANDING || OS_WASI || OS_FREEBSD)
public static unsafe partial class Directory
{
    /// <summary>Opens the entries of the directory at <c>path</c>.</summary>
    public static Result<Enumerator, IoError> EnumerateFileSystemEntries(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        return Enumerator.Open(terminated);
    }

    /// <summary>The entries of a directory, read one by one with <c>Next</c>; it is not a <c>foreach</c> enumerator.</summary>
    public unsafe struct Enumerator : IDisposable
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public void* _stream;

#if OS_MACOS
        private const int TypeOffset = 20;
        private const int NameOffset = 21;
#else
        private const int TypeOffset = 18;
        private const int NameOffset = 19;
#endif
        private const byte UnknownType = 0;
        private const byte DirectoryType = 4;
        private const byte RegularType = 8;
        private const byte LinkType = 10;
        private const byte Dot = (byte)'.';

        [DllImport("c")]
        private static extern void* opendir(byte* path);

#if OS_MACOS && ARCH_X86_64
        [DllImport("c", EntryPoint = "readdir$INODE64")]
        private static extern byte* readdir(void* stream);
#else
        [DllImport("c")]
        private static extern byte* readdir(void* stream);
#endif

        [DllImport("c")]
        private static extern int closedir(void* stream);

        [DllImport("c")]
        private static extern int dirfd(void* stream);

        /// <summary>Opens the entries of the directory at the NUL-terminated <c>path</c>.</summary>
        public static Result<Enumerator, IoError> Open(byte* path)
        {
            void* stream = opendir(path);
            if (stream == null)
            {
                return Errno.ToError(CInterop.Errno());
            }

            Enumerator entries = default;
            entries._stream = stream;
            return entries;
        }

        /// <summary>Returns the next entry, or null at the end, skipping <c>.</c> and <c>..</c>; the name is valid until the next call.</summary>
        public Result<DirectoryEntry?, IoError> Next()
        {
            while (true)
            {
                CInterop.Errno() = 0;
                byte* record = readdir(_stream);
                if (record == null)
                {
                    int code = CInterop.Errno();
                    if (code != 0)
                    {
                        return Errno.ToError(code);
                    }

                    DirectoryEntry? end = null;
                    return end;
                }

                var name = new CString { Pointer = record + NameOffset };
                ReadOnlySpan<byte> bytes = name.AsSpan();
                if (bytes[0] == Dot && (bytes.Length == 1 || (bytes.Length == 2 && bytes[1] == Dot)))
                {
                    continue;
                }

                DirectoryEntry? entry = new DirectoryEntry { Name = Utf8.Trusted(new Span<byte>(name.Pointer, bytes.Length)), Kind = KindOf(record[TypeOffset], name.Pointer) };
                return entry;
            }
        }

        /// <summary>Closes the directory.</summary>
        public void Dispose()
        {
            _ = closedir(_stream);
        }

        private FileKind KindOf(byte type, byte* name)
        {
            if (type == RegularType) return FileKind.File;
            if (type == DirectoryType) return FileKind.Directory;
            if (type == LinkType) return FileKind.SymbolicLink;
            if (type != UnknownType) return FileKind.Other;
            NativeStatus status = default;
            return NativeStat.Relative(dirfd(_stream), name, &status) ? NativeStat.Kind(status.Mode) : FileKind.Other;
        }
    }
}
#elif !OS_WINDOWS
public static unsafe partial class Directory
{
    /// <summary>Opens the entries of the directory at <c>path</c>.</summary>
    public static Result<Enumerator, IoError> EnumerateFileSystemEntries(string path)
    {
        CompileError("Directory enumeration needs Linux, macOS or Windows"u8);
        return default;
    }

    /// <summary>The entries of a directory, read one by one with <c>Next</c>; it is not a <c>foreach</c> enumerator.</summary>
    public unsafe struct Enumerator : IDisposable
    {
        /// <summary>Returns the next entry, or null at the end, skipping <c>.</c> and <c>..</c>; the name is valid until the next call.</summary>
        public Result<DirectoryEntry?, IoError> Next()
        {
            CompileError("Directory enumeration needs Linux, macOS or Windows"u8);
            return default;
        }

        /// <summary>Closes the directory.</summary>
        public void Dispose()
        {
            CompileError("Directory enumeration needs Linux, macOS or Windows"u8);
        }
    }
}
#endif

static unsafe class DirectoryEnumeratorTests
{
    [DllImport("c")]
    private static extern int symlink(byte* target, byte* link);

#if !OS_WINDOWS
    [Test]
    static Result NextGivesEveryEntryOnceThenNull()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "enum-all").Try();
        string file = TestDir.Child(b, dir, "file.txt").Try();
        File.WriteAllText(file, "x").Try();
        byte* c = stackalloc byte[TestDir.Capacity];
        Directory.CreateDirectory(TestDir.Child(c, dir, "sub").Try()).Try();
        Directory.Enumerator entries = Assert.Ok(Directory.EnumerateFileSystemEntries(dir)).Try();
        int files = 0;
        int directories = 0;
        int total = 0;
        while (entries.Next().Try() is { } entry)
        {
            total++;
            if (entry.Kind == FileKind.File)
            {
                Assert.Equal("file.txt", entry.Name).Try();
                files++;
            }
            else if (entry.Kind == FileKind.Directory)
            {
                Assert.Equal("sub", entry.Name).Try();
                directories++;
            }
        }

        Assert.Equal(2, total).Try();
        Assert.Equal(1, files).Try();
        Assert.Equal(1, directories).Try();
        Assert.True(entries.Next().Try() is null).Try();
        entries.Dispose();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result AnEmptyDirectoryHasNoEntries()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "enum-empty").Try();
        Directory.Enumerator entries = Assert.Ok(Directory.EnumerateFileSystemEntries(dir)).Try();
        Assert.True(entries.Next().Try() is null).Try();
        entries.Dispose();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result ALinkIsSeenAsASymbolicLinkWithoutBeingFollowed()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "enum-link").Try();
        string link = TestDir.Child(b, dir, "dangling").Try();
        byte* targetPath = stackalloc byte[NativePath.Capacity];
        byte* linkPath = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate("/tmp/cdelta-stdtest-nowhere", targetPath).Try();
        NativePath.Terminate(link, linkPath).Try();
        Assert.Equal(0, symlink(targetPath, linkPath)).Try();
        Directory.Enumerator entries = Assert.Ok(Directory.EnumerateFileSystemEntries(dir)).Try();
        DirectoryEntry? entry = entries.Next().Try();
        Assert.True(entry is not null).Try();
        Assert.Equal(FileKind.SymbolicLink, entry.Value.Kind).Try();
        Assert.Equal("dangling", entry.Value.Name).Try();
        entries.Dispose();
        TestDir.Remove(dir);
        return default;
    }
#endif

#if !OS_WINDOWS
    [Test]
    static Result EnumeratingAMissingDirectoryOrAFileFails()
    {
        byte* a = stackalloc byte[TestDir.Capacity];
        byte* b = stackalloc byte[TestDir.Capacity];
        string dir = TestDir.Fresh(a, "enum-errors").Try();
        string file = TestDir.Child(b, dir, "f").Try();
        File.WriteAllText(file, "x").Try();
        Assert.Error(IoError.NotFound, Directory.EnumerateFileSystemEntries("/tmp/cdelta-stdtest-absent")).Try();
        Assert.Error(IoError.NotDirectory, Directory.EnumerateFileSystemEntries(file)).Try();
        Assert.Error(IoError.InvalidName, Directory.EnumerateFileSystemEntries("a\0b")).Try();
        TestDir.Remove(dir);
        return default;
    }
#endif
}
