using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Std;

/// <summary>State of the implementation; not part of the contract.</summary>
[InlineArray(DebugAllocator.Frames)]
public struct FailedFrames
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public nuint Element;
}

/// <summary>An allocator that passes <c>failAfter</c> allocations and resizes to its backing and returns <c>OutOfMemory</c> from then on, keeping the frames of the first call it failed; frees always pass through.</summary>
public unsafe struct FailingAllocator : IAllocator
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public IAllocator _backing;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _failAfter;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _allocations;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _failedFrameCount;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public bool _failed;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public FailedFrames _failedFrames;

    /// <summary>Makes an allocator over <c>backing</c> that fails once <c>failAfter</c> allocations have passed.</summary>
    public FailingAllocator(IAllocator backing, int failAfter)
    {
        _backing = backing;
        _failAfter = failAfter;
        _allocations = 0;
        _failedFrameCount = 0;
        _failed = false;
    }

    [StackTraceHidden]
    private void NoteFailure()
    {
        if (_failed)
        {
            return;
        }

        _failed = true;
        fixed (nuint* frames = &_failedFrames.Element)
        {
            _failedFrameCount = StackTrace.Capture(new Span<nuint>(frames, DebugAllocator.Frames));
        }
    }

    /// <summary>Returns the number of allocations and resizes that passed.</summary>
    public int Allocations() => _allocations;

    /// <summary>Allocates from the backing, or returns <c>OutOfMemory</c> when <c>failAfter</c> allocations have passed.</summary>
    [StackTraceHidden]
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        if (_allocations >= _failAfter)
        {
            NoteFailure();
            return Fail(AllocError.OutOfMemory);
        }

        if (!_backing.Alloc(size, alignment).TryGet(out Span<byte> block, out Error error))
        {
            return error;
        }

        _allocations++;
        return block;
    }

    /// <summary>Resizes through the backing; every resize counts as an allocation.</summary>
    [StackTraceHidden]
    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        if (_allocations >= _failAfter)
        {
            NoteFailure();
            return Fail(AllocError.OutOfMemory);
        }

        if (!_backing.Resize(memory, size, alignment).TryGet(out Span<byte> block, out Error error))
        {
            return error;
        }

        _allocations++;
        return block;
    }

    /// <summary>Frees through the backing.</summary>
    public void Free(ReadOnlySpan<byte> memory) => _backing.Free(memory);
}

static class FailingAllocatorTests
{
    [Test]
    static Result PassesTheGivenNumberOfAllocationsThenFails()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 2);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        Span<byte> first = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Span<byte> second = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(8, 8)).Try();
        Assert.Equal(2, failing.Allocations()).Try();
        allocator.Free(first);
        allocator.Free(second);
        return default;
    }

    [Test]
    static Result ZeroFailsTheFirstAllocation()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(8, 8)).Try();
        return Assert.Equal(0, failing.Allocations());
    }

    [Test]
    static Result AGrowingResizeCountsAndKeepsTheContents()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 2);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        Span<byte> block = Assert.Ok(allocator.Alloc(4, 8)).Try();
        Mem.Set<byte>(block, 7);
        Span<byte> grown = Assert.Ok(allocator.Resize(block, 16, 8)).Try();
        Assert.Equal(16, grown.Length).Try();
        Assert.Equal(7, grown[3]).Try();
        Assert.Equal(2, failing.Allocations()).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Resize(grown, 64, 8)).Try();
        allocator.Free(grown);
        return default;
    }

    [Test]
    static Result AShrinkingResizeCountsAndFreePassesThroughAfterTheLimit()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 2);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        Span<byte> block = Assert.Ok(allocator.Alloc(16, 8)).Try();
        Span<byte> shrunk = Assert.Ok(allocator.Resize(block, 4, 8)).Try();
        Assert.Equal(4, shrunk.Length).Try();
        Assert.Equal(2, failing.Allocations()).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Resize(shrunk, 2, 8)).Try();
        allocator.Free(shrunk);
        return default;
    }

    [Test]
    static Result ResizesReachTheFailingPointAndAllocationsReportTheCount()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 3);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        Span<byte> block = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Span<byte> shrunk = Assert.Ok(allocator.Resize(block, 4, 8)).Try();
        Assert.Equal(2, failing.Allocations()).Try();
        Span<byte> grown = Assert.Ok(allocator.Resize(shrunk, 32, 8)).Try();
        Assert.Equal(3, failing.Allocations()).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(8, 8)).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Resize(grown, 2, 8)).Try();
        Assert.Equal(3, failing.Allocations()).Try();
        allocator.Free(grown);
        return default;
    }

    [Test]
    static Result ABackingFailureIsNotCounted()
    {
        var inner = new FailingAllocator(Testing.Allocator(), 0);
        var outer = new FailingAllocator(Interface<IAllocator>.Of(ref inner), 5);
        IAllocator allocator = Interface<IAllocator>.Of(ref outer);
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(8, 8)).Try();
        return Assert.Equal(0, outer.Allocations());
    }

    [Test]
    static Result TheFramesOfTheFirstFailedCallAreKept()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        Assert.False(failing._failed).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(8, 8)).Try();
        Assert.True(failing._failed).Try();
        int kept = failing._failedFrameCount;
        nuint first = failing._failedFrames[0];
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(16, 8)).Try();
        Assert.Equal(kept, failing._failedFrameCount).Try();
        return Assert.Equal(first, failing._failedFrames[0]);
    }
}
