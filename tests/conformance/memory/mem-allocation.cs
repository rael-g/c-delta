using CDelta;
using Std;

static unsafe class Program
{
    struct Point
    {
        public long X;
        public int Y;
    }

    struct Failing : IAllocator
    {
        public Result<Span<byte>> Alloc(nuint size, nuint alignment) => Fail(AllocError.OutOfMemory);

        public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment) => Fail(AllocError.OutOfMemory);

        public void Free(ReadOnlySpan<byte> memory)
        {
        }
    }

    struct Bump : IAllocator
    {
        public byte* Next;
        public int Freed;

        public Result<Span<byte>> Alloc(nuint size, nuint alignment)
        {
            nuint address = ((nuint)Next + alignment - 1) / alignment * alignment;
            Next = (byte*)(address + size);
            return new Span<byte>((byte*)address, (int)size);
        }

        public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment) => Fail(AllocError.OutOfMemory);

        public void Free(ReadOnlySpan<byte> memory) => Freed += memory.Length;
    }

    static int Main()
    {
        byte* storage = stackalloc byte[256];
        var bump = new Bump { Next = storage };
        IAllocator allocator = Interface<IAllocator>.Of(ref bump);
        var failing = new Failing();
        IAllocator none = Interface<IAllocator>.Of(ref failing);
        int total = 0;
        if (Mem.Create<Point>(allocator, out Point* point).IsError) return 1;
        point->X = 20;
        total += (int)point->X;
        Mem.Destroy(allocator, point);
        int* source = stackalloc int[3];
        source[0] = 1;
        source[1] = 2;
        source[2] = 3;
        if (!Mem.Dupe(allocator, new ReadOnlySpan<int>(source, 3)).TryGet(out Span<int> copy, out _)) return 2;
        total += copy[0] + copy[1] + copy[2];
        Mem.FreeSpan<int>(allocator, copy);
        total += bump.Freed;
        total += Mem.AllocSpan<int>(none, 4).IsError ? 1 : 0;
        Result<Void, AllocError> refused = Mem.Create<Point>(none, out _);
        total += refused.IsError && refused.Error == AllocError.OutOfMemory ? 1 : 0;
        return total;
    }
}
