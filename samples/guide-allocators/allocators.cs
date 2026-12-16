using Std;

[InlineArray(256)]
struct Scratch
{
    public byte _e;
}

static class Program
{
    static Result<int> SumOfSquares(IAllocator allocator, int count)
    {
        Span<int> squares = Mem.AllocSpan<int>(allocator, count).Try();
        Defer(() => Mem.FreeSpan<int>(allocator, squares));
        int total = 0;
        for (int i = 0; i < squares.Length; i++)
        {
            squares[i] = i * i;
            total += squares[i];
        }

        return total;
    }

    static Result Main()
    {
        const int Count = 10;

        Console.WriteLine($"C heap {SumOfSquares(Heap.C(), Count).Try()}").Try();

        using IArena arena = Heap.Arena(Heap.Page());
        Console.WriteLine($"arena {SumOfSquares(arena, Count).Try()}").Try();

        Scratch storage = default;
        FixedBufferAllocator fixedBuffer = new(storage);
        IAllocator onStack = Interface<IAllocator>.Of(ref fixedBuffer);
        Console.WriteLine($"stack {SumOfSquares(onStack, Count).Try()}").Try();

        bool fits = !SumOfSquares(onStack, 1000).IsError;
        Console.WriteLine($"1000 squares fit on the stack: {fits}").Try();
        return default;
    }
}
