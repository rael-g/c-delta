using System.Buffers.Binary;
using System.Text;

namespace CDelta.Driver;

internal static class MachImage
{
    private const uint Magic64 = 0xFEEDFACF;
    private const uint Segment64 = 0x19;
    private const int HeaderBytes = 32;
    private const int CommandCountOffset = 16;
    private const int CommandHeaderBytes = 8;
    private const int SegmentNameOffset = 8;
    private const int SegmentNameBytes = 16;
    private const int SegmentAddressOffset = 24;
    private const string TextSegment = "__TEXT";

    public static ulong? Base(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using FileStream file = File.OpenRead(path);
        byte[] header = new byte[HeaderBytes];
        if (file.ReadAtLeast(header, header.Length, false) < header.Length || BinaryPrimitives.ReadUInt32LittleEndian(header) != Magic64)
        {
            return null;
        }

        uint count = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(CommandCountOffset));
        byte[] command = new byte[SegmentAddressOffset + sizeof(ulong)];
        long position = HeaderBytes;
        for (uint i = 0; i < count; i++)
        {
            file.Position = position;
            if (file.ReadAtLeast(command, CommandHeaderBytes, false) < CommandHeaderBytes)
            {
                return null;
            }

            uint kind = BinaryPrimitives.ReadUInt32LittleEndian(command);
            uint size = BinaryPrimitives.ReadUInt32LittleEndian(command.AsSpan(sizeof(uint)));
            if (kind == Segment64)
            {
                file.Position = position;
                file.ReadExactly(command);
                string name = Encoding.ASCII.GetString(command, SegmentNameOffset, SegmentNameBytes).TrimEnd('\0');
                if (name == TextSegment)
                {
                    return BinaryPrimitives.ReadUInt64LittleEndian(command.AsSpan(SegmentAddressOffset));
                }
            }

            if (size == 0)
            {
                return null;
            }

            position += size;
        }

        return null;
    }
}
