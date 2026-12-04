using System.Buffers.Binary;

namespace CDelta.Driver;

internal static class ElfImage
{
    private const uint Magic = 0x464C457F;
    private const int ClassOffset = 4;
    private const byte Class64 = 2;
    private const int HeaderBytes = 64;
    private const uint LoadSegment = 1;

    private const int TableOffset64 = 32;
    private const int EntrySizeOffset64 = 54;
    private const int EntryCountOffset64 = 56;
    private const int AddressOffset64 = 16;

    private const int TableOffset32 = 28;
    private const int EntrySizeOffset32 = 42;
    private const int EntryCountOffset32 = 44;
    private const int AddressOffset32 = 8;

    public static ulong? Base(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using FileStream file = File.OpenRead(path);
        byte[] header = new byte[HeaderBytes];
        if (file.ReadAtLeast(header, header.Length, false) < header.Length || BinaryPrimitives.ReadUInt32LittleEndian(header) != Magic)
        {
            return null;
        }

        bool wide = header[ClassOffset] == Class64;
        long table = (long)Word(header.AsSpan(wide ? TableOffset64 : TableOffset32), wide);
        int size = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(wide ? EntrySizeOffset64 : EntrySizeOffset32));
        int count = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(wide ? EntryCountOffset64 : EntryCountOffset32));
        byte[] entry = new byte[size];
        ulong? lowest = null;
        for (int i = 0; i < count; i++)
        {
            file.Position = table + (long)i * size;
            file.ReadExactly(entry);
            if (BinaryPrimitives.ReadUInt32LittleEndian(entry) != LoadSegment)
            {
                continue;
            }

            ulong address = Word(entry.AsSpan(wide ? AddressOffset64 : AddressOffset32), wide);
            lowest = lowest is { } known ? Math.Min(known, address) : address;
        }

        return lowest;
    }

    private static ulong Word(ReadOnlySpan<byte> bytes, bool wide) =>
        wide ? BinaryPrimitives.ReadUInt64LittleEndian(bytes) : BinaryPrimitives.ReadUInt32LittleEndian(bytes);
}
