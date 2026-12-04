using CDelta;
using Std;
using System;

static class Program
{
    static bool Valid(ReadOnlySpan<byte> bytes) => !Text.FromUtf8(bytes).IsError;

    static unsafe int Main()
    {
        if (!Valid("aé€\U0001F600"u8) || !Valid(default)) return 1;
        if (Valid([0x80]) || Valid([0xC0, 0x80]) || Valid([0xC2]) || Valid([0xE0, 0x80, 0x80])) return 2;
        if (Valid([0xED, 0xA0, 0x80]) || Valid([0xF4, 0x90, 0x80, 0x80]) || Valid([0xF5, 0x80, 0x80, 0x80]) || Valid([0xC3, 0x28])) return 3;
        if (Text.FromUtf8("hi"u8).Value != "hi") return 4;

        if (!"key = value".SplitOnce(" = ").HasValue) return 5;
        var pair = "key = value".SplitOnce(" = ").Value;
        if (pair.Before != "key" || pair.After != "value") return 6;
        if ("key".SplitOnce("=").HasValue) return 7;

        var c = new CAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref c);
        if (!string.Concat(allocator, "ab", "", "cd").TryGet(out string joined, out _)) return 8;
        if (joined != "abcd") return 9;
        fixed (byte* start = joined.Bytes)
        {
            allocator.Free(new Span<byte>(start, joined.Bytes.Length));
        }
        return 0;
    }
}
