using System.Diagnostics;

namespace Std;

/// <summary>Support for tests.</summary>
public static unsafe class Testing
{
    private const int Counting = -1;

    /// <summary>Returns the allocator of the running test; a block still live when the test ends fails it, and outside a test it panics.</summary>
    public static IAllocator Allocator()
    {
        if (!TestScope._active)
        {
            throw Panic("Testing.Allocator() outside a test"u8);
        }

        return Interface<IAllocator>.Of(ref TestScope._allocator);
    }

    /// <summary>Runs <c>test</c> once to count its allocations, then once for each of them, failing that one and every later one, each run over a page mode <c>DebugAllocator</c> of its own; returns <c>AssertError.Failed</c> and writes the index and the frames of the failed call when a run swallows the failure, leaks, or makes fewer calls than the first run, and any other error of <c>test</c> as it came.</summary>
    public static Result CheckAllocationFailures(Func<IAllocator, Result> test)
    {
        int calls = 0;
        Run(test, Counting, &calls).Try();
        for (int index = 0; index < calls; index++)
        {
            Run(test, index, &calls).Try();
        }

        return default;
    }

    [StackTraceHidden]
    private static Result Run(Func<IAllocator, Result> test, int index, int* calls)
    {
        DebugAllocator debug = DebugAllocator.Pages();
        var failing = new FailingAllocator(Interface<IAllocator>.Of(ref debug), index == Counting ? int.MaxValue : index);
        Result result = test(Interface<IAllocator>.Of(ref failing));
        Result verdict = Judge(result, ref debug, ref failing, index, calls);
        debug.Dispose();
        return verdict;
    }

    private static Result Judge(Result result, ref DebugAllocator debug, ref FailingAllocator failing, int index, int* calls)
    {
        if (index == Counting)
        {
            *calls = failing.Allocations();
            if (result.IsError)
            {
                return result;
            }

            return LeakedBlocks(ref debug) ? Fail(AssertError.Failed) : default;
        }

        if (!failing._failed)
        {
            Debug.Print($"allocations differ between runs: call {index} was not made\n");
            return Fail(AssertError.Failed);
        }

        if (!result.IsError)
        {
            return Failed("allocation failure swallowed"u8, ref failing, index);
        }

        if (!Mem.Eql(result.Error.Name, Fail(AllocError.OutOfMemory).Name))
        {
            return result;
        }

        return LeakedBlocks(ref debug) ? Failed("allocation failure leaked a block"u8, ref failing, index) : default;
    }

    private static bool LeakedBlocks(ref DebugAllocator debug) => debug.CheckLeaks() != 0;

    private static Result Failed(ReadOnlySpan<byte> message, ref FailingAllocator failing, int index)
    {
        Debug.Print(message);
        Debug.Print($": call {index}\n");
        if (failing._failedFrameCount != 0)
        {
            Debug.Print("failed at:\n"u8);
            fixed (nuint* frames = &failing._failedFrames.Element)
            {
                DebugAllocator.PrintFrames(frames, failing._failedFrameCount);
            }
        }

        return Fail(AssertError.Failed);
    }
}

static unsafe class CheckAllocationFailuresTests
{
    private const int FirstSize = 24;
    private const int SecondSize = 40;
    public static int _runs;

    private static Result Careful(IAllocator allocator)
    {
        Span<byte> first = Mem.TryAllocSpan<byte>(allocator, FirstSize).Try();
        if (!Mem.TryAllocSpan<byte>(allocator, SecondSize).TryGet(out Span<byte> second, out AllocError error))
        {
            allocator.Free(first);
            return Fail(error);
        }

        allocator.Free(second);
        allocator.Free(first);
        return default;
    }

    private static Result Swallowing(IAllocator allocator)
    {
        if (allocator.Alloc(FirstSize, 8).TryGet(out Span<byte> block, out Error _))
        {
            allocator.Free(block);
        }

        return default;
    }

    private static Result Leaking(IAllocator allocator)
    {
        Span<byte> first = Mem.TryAllocSpan<byte>(allocator, FirstSize).Try();
        Span<byte> second = Mem.TryAllocSpan<byte>(allocator, SecondSize).Try();
        allocator.Free(second);
        allocator.Free(first);
        return default;
    }

    private static Result Shrinking(IAllocator allocator)
    {
        _runs++;
        Span<byte> first = Mem.TryAllocSpan<byte>(allocator, FirstSize).Try();
        allocator.Free(first);
        if (_runs == 1)
        {
            Span<byte> second = Mem.TryAllocSpan<byte>(allocator, SecondSize).Try();
            allocator.Free(second);
        }

        return default;
    }

    private static Result Refusing(IAllocator allocator)
    {
        Span<byte> block = Mem.TryAllocSpan<byte>(allocator, FirstSize).Try();
        allocator.Free(block);
        return Fail(CollectionError.DuplicateKey);
    }

    [Test]
    static Result AFunctionThatCleansUpOnEveryFailurePasses() => Testing.CheckAllocationFailures(Careful);

    [Test]
    static Result AFailureThatIsSwallowedFails() => Assert.Error(Fail(AssertError.Failed), Testing.CheckAllocationFailures(Swallowing));

    [Test]
    static Result AFailureThatLeaksABlockFails() => Assert.Error(Fail(AssertError.Failed), Testing.CheckAllocationFailures(Leaking));

    [Test]
    static Result ARunThatMakesFewerCallsFails()
    {
        _runs = 0;
        return Assert.Error(Fail(AssertError.Failed), Testing.CheckAllocationFailures(Shrinking));
    }

    [Test]
    static Result AnotherErrorIsTheResult() => Assert.Error(Fail(CollectionError.DuplicateKey), Testing.CheckAllocationFailures(Refusing));
}
