# Allocators

In C a function that allocates calls `malloc`, so changing where its memory comes from means
changing the function. In C# the collector decides and nothing can be swapped. In CΔ a function
that allocates takes an `IAllocator`, and the caller decides.

## The allocator is a parameter

`IAllocator` has three members: `Alloc`, `Resize` and `Free`. An allocation returns a `Result`,
because memory can run out. `Mem.AllocSpan<T>` gives a typed span instead of raw bytes and panics
when memory runs out, as most programs want; `Mem.TryAllocSpan<T>` gives the `Result` instead, for
code that must survive it, as `SumOfSquares` does here.
`Defer` runs the cleanup on every exit path, as `using` does for a value.

From `samples/guide-allocators/allocators.csz`:

```csharp
using Std;

static class Program
{
    static Result<int> SumOfSquares(IAllocator allocator, int count)
    {
        Span<int> squares = Mem.TryAllocSpan<int>(allocator, count).Try();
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

        Console.WriteLine($"C heap {SumOfSquares(Heap.C(), Count).Try()}");

        using IArena arena = Heap.Arena(Heap.Page());
        Console.WriteLine($"arena {SumOfSquares(arena, Count).Try()}");

        Span<byte> storage = new byte[256];
        FixedBufferAllocator fixedBuffer = new(storage);
        IAllocator onStack = Interface<IAllocator>.Of(ref fixedBuffer);
        Console.WriteLine($"stack {SumOfSquares(onStack, Count).Try()}");

        bool fits = !SumOfSquares(onStack, 1000).IsError;
        Console.WriteLine($"1000 squares fit on the stack: {fits}");
        return default;
    }
}
```

`SumOfSquares` is written once. The C heap, an arena and a buffer of stack memory (`new byte[256]`) all run it
unchanged. The last call asks for more than the stack buffer holds, so `TryAllocSpan` returns an
error value, `Try` passes it up, and the program decides what to do. Nothing crashes and
nothing was written past the buffer.

The same code is the unit under test: a test passes an allocator that fails after n calls or
that counts, and the function needs no change. [safety-net.md](safety-net.md) shows it.

## Writing an allocator

An allocator is a struct that implements `IAllocator`. `Interface<IAllocator>.Of(ref value)`
makes the interface value to pass around, and it copies nothing: the struct stays where it is.
Here one wraps another to count the allocations of a list.

From `samples/guide-counting/counting.csz`:

```csharp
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
    static void Main()
    {
        CountingAllocator counting = new() { Inner = Heap.C() };
        IAllocator allocator = Interface<IAllocator>.Of(ref counting);

        using List<int> numbers = new(allocator);
        for (int i = 0; i < 100; i++)
        {
            numbers.Add(i);
        }

        Console.WriteLine($"100 items took {counting.Allocations} allocations");

        using List<int> reserved = new(allocator);
        reserved.EnsureCapacity(100);
        int before = counting.Allocations;
        for (int i = 0; i < 100; i++)
        {
            reserved.Add(i);
        }

        Console.WriteLine($"after reserving, adding allocated {counting.Allocations - before} times");
    }
}
```

A list that grows by doubling made six allocations for a hundred items, and none once the
capacity was reserved with `EnsureCapacity`. `Add` and `EnsureCapacity` panic when memory runs
out; `TryEnsureCapacity` returns a `Result` instead, for code that reserves first and then works
within what it reserved ([safety-net.md](safety-net.md)). The container and its call sites are the
same in both runs; only the allocator changed.

## The cost

Passing an allocator is one extra parameter, and the interface value is a pointer to the struct
and a pointer to a table, so a call is an indirect call. Code that cannot afford it takes the
allocator as a type parameter, `where TAlloc : IAllocator`, and the compiler specializes it.
Neither form allocates on its own, and neither involves a global.
