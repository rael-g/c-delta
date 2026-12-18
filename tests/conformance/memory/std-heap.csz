using CDelta;
using Std;

static unsafe class Program
{
    static int Main()
    {
        var c = new CAllocator();
        IAllocator system = Interface<IAllocator>.Of(ref c);
        if (!system.Alloc(8, 64).TryGet(out Span<byte> first, out _)) return 1;
        if (first.Length != 8) return 2;
        Mem.Set<byte>(first, 3);
        if (!system.Resize(first, 10000, 64).TryGet(out Span<byte> grown, out _)) return 3;
        int total = grown[0] + grown[7];
        system.Free(grown);

        byte* storage = stackalloc byte[64];
        var buffer = new FixedBufferAllocator(new Span<byte>(storage, 64));
        total += buffer.Alloc(32, 1).IsError ? 0 : 1;
        total += buffer.Alloc(64, 1).IsError ? 2 : 0;
        buffer.Reset();
        total += buffer.Alloc(64, 1).IsError ? 0 : 4;

        var debug = new DebugAllocator(system);
        IAllocator counted = Interface<IAllocator>.Of(ref debug);
        if (!counted.Alloc(16, 8).TryGet(out Span<byte> a, out _)) return 4;
        if (!counted.Alloc(16, 8).TryGet(out Span<byte> b, out _)) return 5;
        if (!counted.Alloc(16, 8).TryGet(out Span<byte> d, out _)) return 6;
        counted.Free(b);
        total += debug.LiveCount() * 8;
        counted.Free(d);
        total += debug.LiveCount() * 16;
        debug.Dispose();
        total += debug.LiveCount();

        var arena = new ArenaAllocator(system);
        IAllocator region = Interface<IAllocator>.Of(ref arena);
        for (int i = 0; i < 100; i++)
        {
            if (!region.Alloc(100, 16).TryGet(out Span<byte> piece, out _)) return 7;
            piece[99] = (byte)i;
        }

        arena.Dispose();

        var pages = new PageAllocator();
        IAllocator mapped = Interface<IAllocator>.Of(ref pages);
        if (!mapped.Alloc(100000, 4096).TryGet(out Span<byte> large, out _)) return 8;
        large[99999] = 1;
        if (!mapped.Resize(large, 200000, 8).TryGet(out Span<byte> larger, out _)) return 9;
        total += larger[99999];
        mapped.Free(larger);
        if (!mapped.Alloc(64, 1048576).TryGet(out Span<byte> distant, out _)) return 10;
        fixed (byte* start = distant)
        {
            if ((nuint)start % 1048576 != 0) return 11;
        }

        distant[63] = 1;
        mapped.Free(distant);
        return total;
    }
}
