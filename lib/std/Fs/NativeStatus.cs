namespace Std;

internal struct NativeStatus
{
    public int Mode;
    public long Length;
    public long Seconds;
    public long Nanoseconds;
}

internal static unsafe class NativeStat
{
    private const int TypeMask = 0xF000;
    private const int DirectoryType = 0x4000;
    private const int RegularType = 0x8000;
    private const int LinkType = 0xA000;
    private const long NanosecondsPerSecond = 1_000_000_000;

    public static FileKind Kind(int mode)
    {
        int type = mode & TypeMask;
        if (type == RegularType) return FileKind.File;
        if (type == DirectoryType) return FileKind.Directory;
        if (type == LinkType) return FileKind.SymbolicLink;
        return FileKind.Other;
    }

    public static FileStatus Public(in NativeStatus status) => new FileStatus
    {
        Kind = Kind(status.Mode),
        Length = status.Length,
        LastWriteTimeUnixNanoseconds = status.Seconds * NanosecondsPerSecond + status.Nanoseconds,
    };

#if OS_WINDOWS || OS_FREESTANDING || OS_WASI || OS_FREEBSD
    public static bool At(byte* path, bool follow, NativeStatus* status)
    {
        CompileError("file status needs Linux or macOS"u8);
        return false;
    }

    public static bool Relative(int directory, byte* name, NativeStatus* status)
    {
        CompileError("file status needs Linux or macOS"u8);
        return false;
    }

    public static bool Of(int descriptor, NativeStatus* status)
    {
        CompileError("file status needs Linux or macOS"u8);
        return false;
    }
#elif OS_MACOS
    private const int CurrentDirectory = -2;
    private const int NoFollow = 0x20;
    private const int RecordSize = 144;
    private const int ModeOffset = 4;
    private const int SecondsOffset = 48;
    private const int NanosecondsOffset = 56;
    private const int LengthOffset = 96;

#if ARCH_X86_64
    [DllImport("c", EntryPoint = "fstatat$INODE64")]
    private static extern int fstatat(int directory, byte* path, byte* record, int flags);

    [DllImport("c", EntryPoint = "fstat$INODE64")]
    private static extern int fstat(int descriptor, byte* record);
#else
    [DllImport("c")]
    private static extern int fstatat(int directory, byte* path, byte* record, int flags);

    [DllImport("c")]
    private static extern int fstat(int descriptor, byte* record);
#endif

    public static bool At(byte* path, bool follow, NativeStatus* status) =>
        Query(CurrentDirectory, path, follow ? 0 : NoFollow, status);

    public static bool Relative(int directory, byte* name, NativeStatus* status) => Query(directory, name, NoFollow, status);

    private static bool Query(int directory, byte* path, int flags, NativeStatus* status)
    {
        long* record = stackalloc long[RecordSize / sizeof(long)];
        if (fstatat(directory, path, (byte*)record, flags) != 0)
        {
            return false;
        }

        Decode((byte*)record, status);
        return true;
    }

    public static bool Of(int descriptor, NativeStatus* status)
    {
        long* record = stackalloc long[RecordSize / sizeof(long)];
        if (fstat(descriptor, (byte*)record) != 0)
        {
            return false;
        }

        Decode((byte*)record, status);
        return true;
    }

    private static void Decode(byte* record, NativeStatus* status)
    {
        status->Mode = *(ushort*)(record + ModeOffset);
        status->Length = *(long*)(record + LengthOffset);
        status->Seconds = *(long*)(record + SecondsOffset);
        status->Nanoseconds = *(long*)(record + NanosecondsOffset);
    }
#else
    private const int CurrentDirectory = -100;
    private const int NoFollow = 0x100;
    private const int DescriptorItself = 0x1000;
    private const uint BasicFields = 0x7FF;
    private const int RecordSize = 256;
    private const int ModeOffset = 28;
    private const int LengthOffset = 40;
    private const int SecondsOffset = 112;
    private const int NanosecondsOffset = 120;

    [DllImport("c")]
    private static extern int statx(int directory, byte* path, int flags, uint fields, byte* record);

    public static bool At(byte* path, bool follow, NativeStatus* status) =>
        Query(CurrentDirectory, path, follow ? 0 : NoFollow, status);

    public static bool Relative(int directory, byte* name, NativeStatus* status) => Query(directory, name, NoFollow, status);

    public static bool Of(int descriptor, NativeStatus* status)
    {
        byte empty = 0;
        return Query(descriptor, &empty, DescriptorItself, status);
    }

    private static bool Query(int directory, byte* path, int flags, NativeStatus* status)
    {
        long* record = stackalloc long[RecordSize / sizeof(long)];
        byte* bytes = (byte*)record;
        if (statx(directory, path, flags, BasicFields, bytes) != 0)
        {
            return false;
        }

        status->Mode = *(ushort*)(bytes + ModeOffset);
        status->Length = *(long*)(bytes + LengthOffset);
        status->Seconds = *(long*)(bytes + SecondsOffset);
        status->Nanoseconds = *(uint*)(bytes + NanosecondsOffset);
        return true;
    }
#endif
}

static class NativeStatusTests
{
    [Test]
    static Result KindIsDecodedFromTheTypeBits()
    {
        Assert.Equal(FileKind.File, NativeStat.Kind(0x81A4)).Try();
        Assert.Equal(FileKind.Directory, NativeStat.Kind(0x41ED)).Try();
        Assert.Equal(FileKind.SymbolicLink, NativeStat.Kind(0xA1FF)).Try();
        Assert.Equal(FileKind.Other, NativeStat.Kind(0x1000)).Try();
        Assert.Equal(FileKind.Other, NativeStat.Kind(0x2000)).Try();
        return Assert.Equal(FileKind.Other, NativeStat.Kind(0xC000));
    }

    [Test]
    static Result PublicConvertsSecondsAndNanosecondsToNanoseconds()
    {
        var native = new NativeStatus { Mode = 0x81A4, Length = 12, Seconds = 3, Nanoseconds = 450 };
        FileStatus status = NativeStat.Public(native);
        Assert.Equal(FileKind.File, status.Kind).Try();
        Assert.Equal(12L, status.Length).Try();
        return Assert.Equal(3_000_000_450L, status.LastWriteTimeUnixNanoseconds);
    }
}
