# The safety net

A language without a collector needs another way to find memory mistakes. CΔ finds them in the
tests: every test runs over a debugging allocator that reports leaks, double frees and use after
free, and a program in production pays for none of it. The code under test already takes its
allocator as a parameter ([allocators.md](allocators.md)), so the test only has to pass a
different one.

## Every test gets a checked allocator

In C you reach for a sanitizer or a tool outside the build. In C# a leak is not a concept. In CΔ
`Testing.Allocator()` is the allocator of the current test: it is made before the test and
disposed after it, whether the test passed or not, and it fails the test for every block still
live.

From `samples/guide-safety/safety.csz`:

```csharp
using Std;

static class Squares
{
    public static Result<List<int>> Build(IAllocator allocator, int count)
    {
        List<int> squares = new(allocator);
        ErrDefer(() => squares.Dispose());
        squares.TryEnsureCapacity(count).Try();
        for (int i = 0; i < count; i++)
        {
            squares.AddWithinCapacity(i * i).Try();
        }

        return squares;
    }
}

static class SquaresTests
{
    [Test]
    static Result BuildsTheSquares()
    {
        using List<int> squares = Squares.Build(Testing.Allocator(), 5).Try();
        return Assert.Equal(16, squares[4]);
    }

    [Test]
    static Result SurvivesEveryAllocationFailure()
    {
        return Testing.CheckAllocationFailures(Work);
    }

    static Result Work(IAllocator allocator)
    {
        using List<int> squares = Squares.Build(allocator, 5).Try();
        return default;
    }

    [Test(Panics = "double free")]
    static void FreeingTwiceIsFound()
    {
        Span<byte> block = Testing.Allocator().Alloc(16, 8).Value;
        Testing.Allocator().Free(block);
        Testing.Allocator().Free(block);
    }

    [Test(Panics = "use after free")]
    static void WritingAfterFreeIsFound()
    {
        Span<byte> block = Testing.Allocator().Alloc(16, 8).Value;
        Testing.Allocator().Free(block);
        block[0] = 1;
    }
}
```

`cdc test` runs each test in its own process and prints one line per test:

```
ok SquaresTests.BuildsTheSquares
ok SquaresTests.FreeingTwiceIsFound
ok SquaresTests.SurvivesEveryAllocationFailure
ok SquaresTests.WritingAfterFreeIsFound
4 passed, 0 failed
```

`BuildsTheSquares` frees what it allocates with `using`, so it passes. The two `Panics` tests show
the net: freeing a block twice, and writing to a block after it was freed, stop the test at the
instruction that does it, with the stack of the allocation and of the free.

## A leak fails the test

A test that forgets to free:

From `samples/guide-leak/leak.csz`:

```csharp
using Std;

static class LeakTests
{
    [Test]
    static Result ForgetsToFree()
    {
        Span<byte> block = Testing.Allocator().Alloc(16, 8).Try();
        block[0] = 1;
        return default;
    }
}
```

reports the block and where it was allocated, and fails:

```
fail LeakTests.ForgetsToFree
leak: 16 bytes
stack ce03b858c687ac17daef65be720c06d8:
 #3 leak.csz:8 in LeakTests.ForgetsToFree
0 passed, 1 failed
```

The identifier after `stack` changes from build to build; the lines that matter are the size and
the line of the allocation.

## Every allocation may fail

`Squares.Build` reserves its memory with `TryEnsureCapacity` and fills it with `AddWithinCapacity`,
so running out of memory is a `Result`, and `ErrDefer` disposes the list on that path. The members
without `Try` in their name panic instead, which is what most code wants; the ones with it are for
code that must survive running out.
`Testing.CheckAllocationFailures(Work)` runs `Work` once to count its allocations, then again for
each of them, making that one fail. A run that leaks, or that swallows the failure and succeeds,
fails the test. The error paths of a program, which are the paths nobody runs by hand, are run
once each.

## What it costs

Nothing outside tests: `Testing.Allocator()` panics when called outside a test, and a normal
build links none of this. The debug allocator in page mode costs two pages of address space per
block, which is why it belongs in tests and not in a release build.
