using Std;

namespace Sample;

static unsafe class Program
{
    static int Main()
    {
        var debug = DebugAllocator.Pages();
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> block;
        _ = allocator.Alloc(64, 8).TryGet(out block, out Error _);
        byte* start = Raw(block);
        if (Process.Args()[1] == "after-free")
        {
            allocator.Free(block);
            Debug.Print($"{start[3]}\n");
        }
        else
        {
            start[64] = 1;
        }

        return 0;
    }

    static byte* Raw(Span<byte> block)
    {
        fixed (byte* start = block)
        {
            return start;
        }
    }
}
