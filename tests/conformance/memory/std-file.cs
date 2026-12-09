using CDelta;
using Std;
using System;

static class Program
{
    static unsafe int Main()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        string path = "cdelta-std-file.tmp";
        if (File.Delete(path).IsError) return 1;
        if (!File.OpenRead(path).IsError) return 2;
        if (File.WriteAllBytes(path, "first, longer"u8).IsError || File.WriteAllBytes(path, "second"u8).IsError) return 3;
        if (!File.ReadAllBytes(allocator, path).TryGet(out Span<byte> bytes, out _)) return 4;
        if (!Mem.Eql<byte>(bytes, "second"u8)) return 5;
        Mem.FreeSpan<byte>(allocator, bytes);
        File file = File.OpenRead(path).Value;
        byte* head = stackalloc byte[3];
        if (file.ReadExactly(new Span<byte>(head, 3)).IsError || head[0] != 's') return 6;
        file.Dispose();
        if (File.Delete(path).IsError || File.Delete(path).IsError) return 7;
        if (!File.OpenRead("a\0b").IsError) return 8;
        int live = debug.LiveCount();
        debug.Dispose();
        return live == 0 ? 0 : 9;
    }
}
