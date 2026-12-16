using Std;

struct CountingAllocator : IAllocator
{
    public IAllocator Inner;
    public int Allocations;

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Allocations++;
        return Inner.Alloc(size, alignment);
    }

    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        Allocations++;
        return Inner.Resize(memory, size, alignment);
    }

    public void Free(ReadOnlySpan<byte> memory)
    {
        Inner.Free(memory);
    }
}

static class Program
{
    static Result Main()
    {
        CountingAllocator counting = new() { Inner = Heap.C() };
        IAllocator allocator = Interface<IAllocator>.Of(ref counting);

        using List<int> numbers = new(allocator);
        for (int i = 0; i < 100; i++)
        {
            numbers.Add(i);
        }

        Console.WriteLine($"100 items took {counting.Allocations} allocations").Try();

        using List<int> reserved = new(allocator);
        reserved.EnsureCapacity(100).Try();
        int before = counting.Allocations;
        for (int i = 0; i < 100; i++)
        {
            reserved.Add(i);
        }

        Console.WriteLine($"after reserving, adding allocated {counting.Allocations - before} times").Try();
        return default;
    }
}
