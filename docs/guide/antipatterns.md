# Antipatterns

Four habits from C and from C# that CΔ code does better without. Each example runs both forms and
prints the same result: the difference is in what the code hides.

## A hidden global allocator, or a service locator

In C this is `malloc` called anywhere. In C# it is the collector, or a static `Services.Get<T>()`.
In CΔ it is a static field that holds an `IAllocator`, and any function that reads it.

From `samples/guide-globals/globals.cs`:

```csharp
using Std;

static class Services
{
    public static IAllocator Allocator;

    public static IAllocator Resolve() => Allocator;
}

static class Hidden
{
    public static Result<int> TotalLength(string text)
    {
        IAllocator allocator = Services.Resolve();
        string upper = text.ToUpper(allocator).Try();
        Defer(() => allocator.Free(upper));
        return upper.Bytes.Length;
    }
}

static class Explicit
{
    public static Result<int> TotalLength(IAllocator allocator, string text)
    {
        string upper = text.ToUpper(allocator).Try();
        Defer(() => allocator.Free(upper));
        return upper.Bytes.Length;
    }
}

static class Program
{
    static Result Main()
    {
        Services.Allocator = Heap.C();
        Console.WriteLine($"hidden {Hidden.TotalLength("abc").Try()}").Try();
        Console.WriteLine($"explicit {Explicit.TotalLength(Heap.C(), "abc").Try()}").Try();
        return default;
    }
}
```

`Hidden.TotalLength` allocates, and its signature does not say so: nothing tells a caller that
it needs `Services.Allocator` set, which allocator it gets, or that a test cannot replace it
without changing global state. `Explicit.TotalLength` takes the allocator, so a test passes the
checked one ([safety-net.md](safety-net.md)), a phase passes its arena
([memory.md](memory.md)), and the call site shows that the function allocates.

## Raw pointers in a public API

In C a pointer and a count are two parameters that must agree. A CΔ API that takes `int*` and an
`int` has the same flaw and gains nothing.

From `samples/guide-rawapi/rawapi.cs`:

```csharp
using Std;

static unsafe class Raw
{
    public static int Sum(int* values, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            total += values[i];
        }

        return total;
    }
}

static class Safe
{
    public static int Sum(ReadOnlySpan<int> values)
    {
        int total = 0;
        foreach (int value in values)
        {
            total += value;
        }

        return total;
    }
}

static unsafe class Program
{
    static Result Main()
    {
        ReadOnlySpan<int> numbers = [1, 2, 3, 4];
        fixed (int* start = numbers)
        {
            Console.WriteLine($"raw {Raw.Sum(start, numbers.Length)}").Try();
        }

        Console.WriteLine($"safe {Safe.Sum(numbers)}").Try();
        return default;
    }
}
```

`Raw.Sum` trusts its caller: a wrong count reads past the array, and the compiler cannot help.
`Safe.Sum` takes the span, which carries its own length, is bounds-checked, and slices without
copying. The caller needs no `fixed` and no `unsafe`. Where a pointer is truly needed, keep it
inside, as in [pointers.md](pointers.md).

## Freeing one by one where an arena fits

In C that is a loop of `free`, with an error path that must repeat it. In C# the collector hides
it.

From `samples/guide-freeing/freeing.cs`:

```csharp
using Std;

static class OneByOne
{
    public static Result<int> TotalLength(IAllocator allocator, ReadOnlySpan<string> words)
    {
        int total = 0;
        foreach (string word in words)
        {
            string upper = word.ToUpper(allocator).Try();
            total += upper.Bytes.Length;
            allocator.Free(upper);
        }

        return total;
    }
}

static class Phase
{
    public static Result<int> TotalLength(IAllocator allocator, ReadOnlySpan<string> words)
    {
        using IArena memory = Heap.Arena(allocator);
        int total = 0;
        foreach (string word in words)
        {
            total += word.ToUpper(memory).Try().Bytes.Length;
        }

        return total;
    }
}

static class Program
{
    static Result Main()
    {
        ReadOnlySpan<string> words = ["one", "three", "five"];
        Console.WriteLine($"one by one {OneByOne.TotalLength(Heap.C(), words).Try()}").Try();
        Console.WriteLine($"one phase {Phase.TotalLength(Heap.C(), words).Try()}").Try();
        return default;
    }
}
```

`OneByOne` must free every string on every path: one early `Try` and a block leaks. `Phase`
allocates from an arena that its `using` returns in one call, so the function has no `free` to
forget, and the allocations are pointer bumps instead of calls to the C heap. Use one-by-one
frees only when blocks really live for different times.

## Why these four

They share a cause: the code hides who owns what. A global, a locator, a raw pointer and an
unmatched `Free` each ask the reader to trust something the signature does not say. CΔ prefers
that the allocator, the length and the lifetime appear in the type or the parameter list, where
the compiler and the tests can check them.
