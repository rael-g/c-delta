namespace Std;

internal unsafe struct DirectoryStream
{
    public void* _stream;
    public byte* _name;
    public int _length;
    public FileKind _kind;

#if !(OS_WINDOWS || OS_FREESTANDING || OS_WASI || OS_FREEBSD)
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

    public static Result<DirectoryStream, IoError> Open(byte* path)
    {
        void* stream = opendir(path);
        if (stream == null)
        {
            return Errno.ToError(CInterop.Errno());
        }

        DirectoryStream entries = default;
        entries._stream = stream;
        return entries;
    }

    public Result<bool, IoError> MoveNext()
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

                return false;
            }

            var name = new CString { Pointer = record + NameOffset };
            ReadOnlySpan<byte> bytes = name.AsSpan();
            if (bytes[0] == Dot && (bytes.Length == 1 || (bytes.Length == 2 && bytes[1] == Dot)))
            {
                continue;
            }

            _name = name.Pointer;
            _length = bytes.Length;
            _kind = KindOf(record[TypeOffset], name.Pointer);
            return true;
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
#endif
}
