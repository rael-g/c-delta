namespace Std;

#if !(OS_WINDOWS || OS_FREESTANDING || OS_WASI || OS_FREEBSD)
public static unsafe partial class Directory
{
    public static Result<Enumerator, IoError> EnumerateFileSystemEntries(string path)
    {
        byte* terminated = stackalloc byte[NativePath.Capacity];
        NativePath.Terminate(path, terminated).Try();
        return Enumerator.Open(terminated);
    }

    public unsafe struct Enumerator : IDisposable
    {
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
    public static Result<Enumerator, IoError> EnumerateFileSystemEntries(string path)
    {
        CompileError("Directory enumeration needs Linux, macOS or Windows"u8);
        return default;
    }

    public unsafe struct Enumerator : IDisposable
    {
        public Result<DirectoryEntry?, IoError> Next()
        {
            CompileError("Directory enumeration needs Linux, macOS or Windows"u8);
            return default;
        }

        public void Dispose()
        {
            CompileError("Directory enumeration needs Linux, macOS or Windows"u8);
        }
    }
}
#endif
