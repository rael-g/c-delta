using System.Diagnostics;

namespace Std;

internal unsafe struct DebugPages
{
    public DebugPages* Previous;
    public DebugPages* Next;
    public DebugBlock* Newest;
    public byte* Slabs;
    public nuint SlabUsed;
    public nuint PageSize;
    public int LiveCount;
    public nuint LiveBytes;
    public nuint PeakBytes;
}

internal static unsafe class AccessFaults
{
    internal static DebugPages* _first;
    internal static delegate*<nuint, byte**, int> _probe;

    public static int Probe(nuint address, byte** text)
    {
        ReadOnlySpan<byte> described = Describe(address);
        *text = Raw.Start(described);
        return described.Length;
    }

    public static void Join(DebugPages* state)
    {
        state->Previous = null;
        state->Next = _first;
        if (_first != null)
        {
            _first->Previous = state;
        }

        _first = state;
    }

    public static void Leave(DebugPages* state)
    {
        if (state->Previous != null)
        {
            state->Previous->Next = state->Next;
        }
        else
        {
            _first = state->Next;
        }

        if (state->Next != null)
        {
            state->Next->Previous = state->Previous;
        }
    }

    public static ReadOnlySpan<byte> Describe(nuint address)
    {
        byte* at = (byte*)address;
        for (DebugPages* state = _first; state != null; state = state->Next)
        {
            for (DebugBlock* header = state->Newest; header != null; header = header->Previous)
            {
                if (at < header->Start || at >= header->Start + header->Length)
                {
                    continue;
                }

                if (at >= header->Start + header->DataLength)
                {
                    DebugAllocator.PrintAllocated(header);
                    return "access past the end of a block"u8;
                }

                if (header->Freed)
                {
                    DebugAllocator.PrintAllocated(header);
                    DebugAllocator.PrintFreed(header, "freed at:\n"u8);
                    return "use after free"u8;
                }
            }
        }

        return default;
    }
}

public unsafe partial struct DebugAllocator
{
    private const nuint SlabPrefix = 16;

    /// <summary>Makes an allocator whose blocks each have pages of their own from the operating system: a block ends where a page with no access begins, and a freed block loses all access until <c>Dispose</c>.</summary>
    public static DebugAllocator Pages()
    {
        nuint page = PageAllocator.PageSize();
        byte* slab = PageAllocator.Map(page, 1);
        if (slab == null)
        {
            throw Panic("out of memory"u8);
        }

        *(byte**)slab = null;
        DebugPages* state = (DebugPages*)(slab + SlabPrefix);
        state->Newest = null;
        state->Slabs = slab;
        state->SlabUsed = SlabPrefix + Raw.AlignUp((nuint)sizeof(DebugPages), BlockAlignment);
        state->PageSize = page;
        state->LiveCount = 0;
        state->LiveBytes = 0;
        state->PeakBytes = 0;
        AccessFaults._probe = &AccessFaults.Probe;
        AccessFaults.Join(state);
        var debug = new DebugAllocator(default);
        debug._pages = state;
        return debug;
    }

    private static void* Carve(DebugPages* state, nuint size)
    {
        if (state->SlabUsed + size > state->PageSize)
        {
            byte* slab = PageAllocator.Map(state->PageSize, 1);
            if (slab == null)
            {
                return null;
            }

            *(byte**)slab = state->Slabs;
            state->Slabs = slab;
            state->SlabUsed = SlabPrefix;
        }

        void* carved = state->Slabs + state->SlabUsed;
        state->SlabUsed += size;
        return carved;
    }

    [StackTraceHidden]
    private Result<Span<byte>> AllocPaged(nuint size, nuint alignment)
    {
        DebugPages* state = (DebugPages*)_pages;
        nuint page = state->PageSize;
        if (size > int.MaxValue)
        {
            return Fail(AllocError.OutOfMemory);
        }

        nuint aligned = alignment < BlockAlignment ? BlockAlignment : alignment;
        nuint slack = aligned <= page ? Raw.AlignUp(size, aligned) - size : aligned - 1;
        nuint dataLength = Raw.AlignUp(size + slack + Guard, page);
        nuint mapLength = dataLength + page;
        byte* map = PageAllocator.Map(mapLength, 1);
        if (map == null)
        {
            return Fail(AllocError.OutOfMemory);
        }

        DebugBlock* header = (DebugBlock*)Carve(state, HeaderSize());
        if (header == null)
        {
            PageAllocator.Unmap(map, mapLength);
            return Fail(AllocError.OutOfMemory);
        }

        PageAllocator.Deny(map + dataLength, page);
        byte* data = (byte*)((nuint)(map + dataLength - size) / aligned * aligned);
        header->Previous = state->Newest;
        header->Next = null;
        header->Start = map;
        header->Length = mapLength;
        header->Data = data;
        header->After = (nuint)(map + dataLength - (data + size));
        header->DataLength = dataLength;
        header->Size = size;
        header->Mark = 0;
        header->Freed = false;
        header->FreedFrameCount = 0;
        header->FrameCount = StackTrace.Capture(new Span<nuint>(AllocatedFramesOf(header), Frames));
        state->Newest = header;
        state->LiveCount++;
        state->LiveBytes += size;
        if (state->LiveBytes > state->PeakBytes)
        {
            state->PeakBytes = state->LiveBytes;
        }

        Fill(data - Guard, Guard, GuardFill);
        Fill(data, size, AllocatedFill);
        Fill(data + size, header->After, GuardFill);
        return Raw.Bytes(data, size);
    }

    private DebugBlock* FindPaged(byte* data)
    {
        DebugBlock* header = ((DebugPages*)_pages)->Newest;
        while (header != null && header->Data != data)
        {
            header = header->Previous;
        }

        return header;
    }

    private void ReleasePages()
    {
        DebugPages* state = (DebugPages*)_pages;
        AccessFaults.Leave(state);
        for (DebugBlock* header = state->Newest; header != null; header = header->Previous)
        {
            PageAllocator.Unmap(header->Start, header->Length);
        }

        nuint page = state->PageSize;
        byte* slab = state->Slabs;
        while (slab != null)
        {
            byte* previous = *(byte**)slab;
            PageAllocator.Unmap(slab, page);
            slab = previous;
        }

        _pages = null;
    }
}

static unsafe class DebugPagesTests
{
    private const nuint Small = 16;
    private const nuint Large = 20000;
    private const nuint Unaligned = 20;
    private static byte _sink;

    private static Span<byte> Take(ref DebugAllocator debug, nuint size)
    {
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> block;
        _ = allocator.Alloc(size, 8).TryGet(out block, out Error _);
        return block;
    }

    private static void Give(ref DebugAllocator debug, Span<byte> block)
    {
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        allocator.Free(block);
    }

    private static void ReadAfterFree(nuint size)
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, size);
        byte* start = Raw.Start(block);
        Give(ref debug, block);
        _sink = start[0];
        debug.Dispose();
    }

    private static void WriteAfterFree(nuint size)
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, size);
        byte* start = Raw.Start(block);
        Give(ref debug, block);
        start[size - 1] = 1;
        debug.Dispose();
    }

    private static void ReadPastTheEnd(nuint size)
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, size);
        _sink = Raw.Start(block)[size];
        debug.Dispose();
    }

    private static void WritePastTheEnd(nuint size)
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, size);
        Raw.Start(block)[size] = 1;
        debug.Dispose();
    }

    [Test(Panics = "use after free")]
    static void ReadingASmallBlockAfterFreePanics() => ReadAfterFree(Small);

    [Test(Panics = "use after free")]
    static void ReadingALargeBlockAfterFreePanics() => ReadAfterFree(Large);

    [Test(Panics = "use after free")]
    static void WritingASmallBlockAfterFreePanics() => WriteAfterFree(Small);

    [Test(Panics = "use after free")]
    static void WritingALargeBlockAfterFreePanics() => WriteAfterFree(Large);

    [Test(Panics = "access past the end of a block")]
    static void ReadingOnePastASmallBlockPanics() => ReadPastTheEnd(Small);

    [Test(Panics = "access past the end of a block")]
    static void ReadingOnePastALargeBlockPanics() => ReadPastTheEnd(Large);

    [Test(Panics = "access past the end of a block")]
    static void WritingOnePastASmallBlockPanics() => WritePastTheEnd(Small);

    [Test(Panics = "access past the end of a block")]
    static void WritingOnePastALargeBlockPanics() => WritePastTheEnd(Large);

    [Test(Panics = "write past the end of a block")]
    static void WritingIntoTheAlignmentSlackPanicsAtFree()
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, Unaligned);
        Raw.Start(block)[Unaligned] = 0;
        Give(ref debug, block);
        debug.Dispose();
    }

    [Test(Panics = "write before the start of a block")]
    static void WritingBeforeABlockPanicsAtFree()
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, Small);
        Raw.Start(block)[-1] = 0;
        Give(ref debug, block);
        debug.Dispose();
    }

    [Test(Panics = "double free")]
    static void FreeingAPagedBlockTwicePanics()
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, Small);
        Give(ref debug, block);
        Give(ref debug, block);
        debug.Dispose();
    }

    [Test(Panics = "free of memory this allocator did not give")]
    static void FreeingForeignMemoryFromAPagedAllocatorPanics()
    {
        var debug = DebugAllocator.Pages();
        byte* other = stackalloc byte[(int)Small];
        Give(ref debug, new Span<byte>(other, (int)Small));
        debug.Dispose();
    }

    [Test]
    static Result PagedBlocksHoldTheirContentsAndCountThemselves()
    {
        var debug = DebugAllocator.Pages();
        Span<byte> first = Take(ref debug, Large);
        Span<byte> second = Take(ref debug, Small);
        Assert.Equal(2, debug.LiveCount()).Try();
        Assert.Equal(Large + Small, debug.LiveBytes()).Try();
        Assert.Equal(0xAA, (int)first[(int)Large - 1]).Try();
        Mem.Set<byte>(first, 7);
        Mem.Set<byte>(second, 9);
        Assert.Equal(7, first[(int)Large - 1]).Try();
        Give(ref debug, first);
        Assert.Equal(1, debug.LiveCount()).Try();
        Assert.Equal(Small, debug.LiveBytes()).Try();
        Assert.Equal(Large + Small, debug.PeakBytes()).Try();
        Give(ref debug, second);
        debug.Dispose();
        return default;
    }

    [Test]
    static Result AllocatorsJoinTheRegistryAndLeaveItAtDispose()
    {
        DebugPages* before = AccessFaults._first;
        var debug = DebugAllocator.Pages();
        Assert.True(AccessFaults._first != before).Try();
        debug.Dispose();
        return Assert.True(AccessFaults._first == before);
    }

    [Test]
    static Result TheRegistryNamesTheBlocksOfItsAllocators()
    {
        var debug = DebugAllocator.Pages();
        Span<byte> block = Take(ref debug, Small);
        byte* start = Raw.Start(block);
        Assert.Equal(0, (int)AccessFaults.Describe((nuint)start).Length).Try();
        Assert.Equal(30, AccessFaults.Describe((nuint)(start + Small)).Length).Try();
        Give(ref debug, block);
        Assert.Equal(14, AccessFaults.Describe((nuint)start).Length).Try();
        Assert.Equal(0, (int)AccessFaults.Describe(1).Length).Try();
        debug.Dispose();
        return default;
    }

    [Test]
    static Result ABlockAlignedBeyondAPageKeepsItsAlignment()
    {
        var debug = DebugAllocator.Pages();
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> block = Assert.Ok(allocator.Alloc(100, 1 << 16)).Try();
        Assert.Equal(0, (int)((nuint)Raw.Start(block) % (1 << 16))).Try();
        Assert.Equal(0, (int)AccessFaults.Describe((nuint)(Raw.Start(block) + 100)).Length).Try();
        allocator.Free(block);
        debug.Dispose();
        return default;
    }
}
