using Std;

static class Program
{
    static int Main()
    {
        IAllocator allocator = Heap.C();
        List<int> list = new(allocator);
        int capacity = list.TryEnsureCapacity(8).Value;
        if (!Mem.TryAllocSpan<int>(allocator, 4).TryGet(out Span<int> span, out _))
        {
            return 1;
        }

        Mem.FreeSpan<int>(allocator, span);
        return list.AddWithinCapacity(1).IsError ? capacity : 0;
    }
}
