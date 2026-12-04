using CDelta;
using Std;
using System;

static class Program
{
    struct Chunks : IReader
    {
        public ReadOnlySpan<byte> Rest;

        public Result<int> Read(Span<byte> buffer)
        {
            int count = Rest.Length;
            if (count > 3) count = 3;
            if (count > buffer.Length) count = buffer.Length;
            Mem.Copy<byte>(Rest.Slice(0, count), buffer.Slice(0, count));
            Rest = Rest.Slice(count);
            return count;
        }
    }

    static unsafe BufferedReader<Chunks> Over(ReadOnlySpan<byte> text, byte* storage, int size) =>
        new BufferedReader<Chunks>(new Chunks { Rest = text }, new Span<byte>(storage, size));

    static bool Next(ref BufferedReader<Chunks> reader, string expected)
    {
        if (!reader.ReadLine().TryGet(out string? line, out _)) return false;
        return line.HasValue && line.Value == expected;
    }

    static bool End(ref BufferedReader<Chunks> reader) => reader.ReadLine().TryGet(out string? line, out _) && !line.HasValue;

    static bool Fails(ref BufferedReader<Chunks> reader, ReadOnlySpan<byte> name) =>
        !reader.ReadLine().TryGet(out _, out Error error) && Mem.Eql<byte>(error.Name, name);

    static unsafe int Main()
    {
        byte* storage = stackalloc byte[8];
        var lines = Over("one\r\ntwo\n\nlast\r"u8, storage, 8);
        if (!Next(ref lines, "one") || !Next(ref lines, "two") || !Next(ref lines, "")) return 1;
        if (!Next(ref lines, "last\r") || !End(ref lines) || !End(ref lines)) return 2;

        var longest = Over("1234567\n123456\r\n12345678\n"u8, storage, 8);
        if (!Next(ref longest, "1234567") || !Next(ref longest, "123456")) return 3;
        if (!Fails(ref longest, "StreamTooLong"u8)) return 4;
        byte* head = stackalloc byte[8];
        if (!longest.Read(new Span<byte>(head, 8)).TryGet(out int count, out _) || count != 8 || head[0] != (byte)'1') return 5;
        if (!Next(ref longest, "") || !End(ref longest)) return 6;

        var filled = Over("12345678"u8, storage, 8);
        if (!Fails(ref filled, "StreamTooLong"u8)) return 7;

        byte* invalid = stackalloc byte[5];
        invalid[0] = 0xFF;
        invalid[1] = (byte)'\n';
        invalid[2] = (byte)'o';
        invalid[3] = (byte)'k';
        invalid[4] = (byte)'\n';
        var broken = Over(new ReadOnlySpan<byte>(invalid, 5), storage, 8);
        if (!Fails(ref broken, "InvalidUtf8"u8) || !Next(ref broken, "ok")) return 8;
        return 0;
    }
}
