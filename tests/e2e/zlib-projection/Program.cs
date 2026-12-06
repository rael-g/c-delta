using Zlib;

[Import("zlib.h", Only = ["compress", "uncompress", "compressBound", "zlibVersion", "Z_OK", "Z_STREAM_END", "Z_NEED_DICT", "Z_ERRNO", "Z_VERSION_ERROR", "Z_MEM_ERROR", "Z_BUF_ERROR", "Z_DATA_ERROR", "Z_STREAM_ERROR"], Project = "Zlib")]
public static unsafe partial class Raw { }

static unsafe class Program
{
    private const int Size = 4096;
    private const int Capacity = 2 * Size;
    private const int Period = 7;
    private const int Success = 42;
    private const byte CorruptByte = 0xFF;

    static int Main()
    {
        byte* originalStorage = stackalloc byte[Size];
        byte* restoredStorage = stackalloc byte[Size];
        byte* packedStorage = stackalloc byte[Capacity];
        var original = new Span<byte>(originalStorage, Size);
        var restored = new Span<byte>(restoredStorage, Size);
        var packed = new Span<byte>(packedStorage, Capacity);
        for (int i = 0; i < Size; i++)
        {
            original[i] = (byte)(i % Period);
        }

        Result<Span<byte>, ZlibStatusError> compressed = Api.Compress(packed, original);
        if ((int)Api.CompressBound(new CULong((nuint)Size)).Value > Capacity || compressed.IsError)
        {
            return 1;
        }

        Result<Span<byte>, ZlibStatusError> inflated = Api.Uncompress(restored, compressed.Value);
        if (inflated.IsError || inflated.Value.Length != Size)
        {
            return 2;
        }

        for (int i = 0; i < Size; i++)
        {
            if (restored[i] != original[i])
            {
                return 3;
            }
        }

        byte* corruptStorage = stackalloc byte[Period];
        var corrupt = new Span<byte>(corruptStorage, Period);
        for (int i = 0; i < Period; i++)
        {
            corrupt[i] = CorruptByte;
        }

        Result<Span<byte>, ZlibStatusError> rejected = Api.Uncompress(restored, corrupt);
        if (!rejected.IsError || rejected.Error != ZlibStatusError.DataError)
        {
            return 5;
        }

        return Api.ZlibVersion().Bytes.Length > 0 ? Success : 4;
    }
}
