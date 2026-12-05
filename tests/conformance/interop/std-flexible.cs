using CDelta;
using Std;
using System;

[Import("flexible.h", IncludeDirs = ["headers"], Only = ["packet", "bytes", "packet_offset", "bytes_offset", "packet_sum"])]
static unsafe partial class F { }

static unsafe class Program
{
    private const int Storage = 64;
    private const int Values = 3;

    static int Main()
    {
        byte* memory = stackalloc byte[Storage];
        var packet = (F.packet*)memory;
        packet->count = Values;
        Span<int> values = CInterop.Flexible<F.packet, int>(packet, Values);
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = i + 1;
        }

        if (F.packet_sum(packet) != 6) return 1;
        int offset = Comptime(() => TypeInfo.Of<F.packet>().Fields[2].Offset);
        bool described = Comptime(() => TypeInfo.Of<F.packet>().Fields.Length == 3 && TypeInfo.Of<F.packet>().Fields[2].Type.Length == 0);
        if (!described || (nuint)offset != F.packet_offset()) return 2;
        if (Comptime(() => TypeInfo.Of<F.packet>().Size) != sizeof(F.packet)) return 3;
        var bytes = (F.bytes*)memory;
        Span<byte> data = CInterop.Flexible<F.bytes, byte>(bytes, 1);
        fixed (byte* first = data)
        {
            return (nuint)(first - memory) == F.bytes_offset() ? 0 : 4;
        }
    }
}
