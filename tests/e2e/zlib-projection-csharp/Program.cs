using System;
using System.Runtime.InteropServices;
using Zlib;

static class Program
{
    private const int Size = 4096;
    private const int Capacity = 2 * Size;
    private const int Period = 7;
    private const int Success = 42;
    private const byte CorruptByte = 0xFF;

    static int Main()
    {
        byte[] original = new byte[Size];
        byte[] restored = new byte[Size];
        byte[] packed = new byte[Capacity];
        for (int i = 0; i < Size; i++)
        {
            original[i] = (byte)(i % Period);
        }

        Span<byte> compressed = Api.Compress(packed, original);
        if ((int)Api.CompressBound(new CULong(Size)).Value > Capacity || compressed.Length >= Size)
        {
            return 1;
        }

        Span<byte> inflated = Api.Uncompress(restored, compressed);
        if (inflated.Length != Size || !inflated.SequenceEqual(original))
        {
            return 2;
        }

        byte[] corrupt = new byte[Period];
        Array.Fill(corrupt, CorruptByte);
        try
        {
            Api.Uncompress(restored, corrupt);
            return 3;
        }
        catch (ZlibStatusException exception) when (exception.Error == ZlibStatusError.DataError)
        {
        }

        return Api.ZlibVersion().StartsWith('1') ? Success : 4;
    }
}
