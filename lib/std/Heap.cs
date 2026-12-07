namespace Std;

internal static unsafe class Raw
{
    public static void RequirePowerOfTwo(nuint alignment)
    {
        if (alignment == 0 || (alignment & (alignment - 1)) != 0)
        {
            throw Panic("alignment is not a power of two"u8);
        }
    }

    public static nuint AlignUp(nuint value, nuint alignment) => (value + alignment - 1) / alignment * alignment;

    public static Span<byte> Bytes(byte* start, nuint length) => new Span<byte>(start, (int)length);

    public static byte* Start(ReadOnlySpan<byte> memory)
    {
        fixed (byte* start = memory)
        {
            return start;
        }
    }

    public static void Move(byte* source, byte* destination, nuint count)
    {
        if (destination <= source)
        {
            for (nuint i = 0; i < count; i++)
            {
                destination[i] = source[i];
            }
        }
        else
        {
            for (nuint i = count; i > 0; i--)
            {
                destination[i - 1] = source[i - 1];
            }
        }
    }
}

/// <summary>An allocator that maps whole pages from the operating system; it holds no state.</summary>
public unsafe struct PageAllocator : IAllocator
{
#if OS_WINDOWS
    private const uint Commit = 0x1000;
    private const uint Reserve = 0x2000;
    private const uint ReleaseRegion = 0x8000;
    private const uint NoAccess = 1;
    private const uint ReadWrite = 4;

    private struct SystemInfo
    {
        public uint OemId;
        public uint PageSize;
        public void* MinimumAddress;
        public void* MaximumAddress;
        public nuint ProcessorMask;
        public uint ProcessorCount;
        public uint ProcessorType;
        public uint AllocationGranularity;
        public ushort ProcessorLevel;
        public ushort ProcessorRevision;
    }

    private struct RegionInfo
    {
        public void* BaseAddress;
        public void* AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Kind;
    }

    [DllImport("kernel32")]
    private static extern void GetSystemInfo(SystemInfo* info);

    [DllImport("kernel32")]
    private static extern void* VirtualAlloc(void* address, nuint size, uint kind, uint protection);

    [DllImport("kernel32")]
    private static extern nuint VirtualQuery(void* address, RegionInfo* info, nuint length);

    [DllImport("kernel32")]
    private static extern int VirtualFree(void* address, nuint size, uint kind);

    private static byte* Map(nuint size, nuint alignment)
    {
        SystemInfo system;
        GetSystemInfo(&system);
        if (alignment <= system.AllocationGranularity)
        {
            return (byte*)VirtualAlloc(null, size, Commit | Reserve, ReadWrite);
        }

        byte* reserved = (byte*)VirtualAlloc(null, size + alignment, Reserve, NoAccess);
        if (reserved == null)
        {
            return null;
        }

        void* committed = VirtualAlloc((void*)Raw.AlignUp((nuint)reserved, alignment), size, Commit, ReadWrite);
        if (committed == null)
        {
            _ = VirtualFree(reserved, 0, ReleaseRegion);
        }

        return (byte*)committed;
    }

    private static void Unmap(byte* start, nuint size)
    {
        RegionInfo region;
        if (VirtualQuery(start, &region, (nuint)sizeof(RegionInfo)) != 0)
        {
            _ = VirtualFree(region.AllocationBase, 0, ReleaseRegion);
        }
    }
#else
    private const int ReadWrite = 3;
#if OS_MACOS
    private const int PrivateAnonymous = 0x1002;
    private const int PageSizeName = 29;
#else
    private const int PrivateAnonymous = 0x22;
    private const int PageSizeName = 30;
#endif
    private const int NoFile = -1;
    private const nint Failed = -1;

    [DllImport("c")]
    private static extern void* mmap(void* address, nuint length, int protection, int flags, int descriptor, nint offset);

    [DllImport("c")]
    private static extern int munmap(void* address, nuint length);

    [DllImport("c")]
    private static extern CLong sysconf(int name);

    private static byte* Map(nuint size, nuint alignment)
    {
        nuint page = (nuint)(nint)sysconf(PageSizeName).Value;
        nuint length = alignment <= page ? size : size + alignment;
        void* mapped = mmap(null, length, ReadWrite, PrivateAnonymous, NoFile, 0);
        if ((nint)mapped == Failed)
        {
            return null;
        }

        if (alignment <= page)
        {
            return (byte*)mapped;
        }

        nuint start = (nuint)mapped;
        nuint aligned = Raw.AlignUp(start, alignment);
        nuint end = Raw.AlignUp(start + length, page);
        nuint tail = Raw.AlignUp(aligned + size, page);
        if (aligned > start)
        {
            _ = munmap(mapped, aligned - start);
        }

        if (end > tail)
        {
            _ = munmap((void*)tail, end - tail);
        }

        return (byte*)aligned;
    }

    private static void Unmap(byte* start, nuint size) => _ = munmap(start, size);
#endif

    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c>, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (size == 0)
        {
            return default(Span<byte>);
        }

        if (size > int.MaxValue)
        {
            return Fail(AllocError.OutOfMemory);
        }

        byte* start = Map(size, alignment);
        if (start == null)
        {
            return Fail(AllocError.OutOfMemory);
        }

        return Raw.Bytes(start, size);
    }

    /// <summary>Returns <c>memory</c> resized to <c>size</c> bytes at <c>alignment</c>, keeping its contents up to the smaller length, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        Mem.Copy<byte>(memory.Slice(0, kept), grown);
        Free(memory);
        return grown;
    }

    /// <summary>Unmaps <c>memory</c>, which must be exactly the span <c>Alloc</c> or <c>Resize</c> returned.</summary>
    public void Free(ReadOnlySpan<byte> memory)
    {
        if (memory.Length > 0)
        {
            Unmap(Raw.Start(memory), (nuint)memory.Length);
        }
    }
}

/// <summary>An allocator over the C library's <c>malloc</c>, <c>realloc</c> and <c>free</c>; it holds no state.</summary>
public unsafe struct CAllocator : IAllocator
{
    [DllImport("c")]
    private static extern void* malloc(nuint size);

    [DllImport("c")]
    private static extern void* realloc(void* block, nuint size);

    [DllImport("c")]
    private static extern void free(void* block);

    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c>, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (size == 0)
        {
            return default(Span<byte>);
        }

        if (size > int.MaxValue)
        {
            return Fail(AllocError.OutOfMemory);
        }

        byte* block = (byte*)malloc(size + alignment + (nuint)sizeof(nuint));
        if (block == null)
        {
            return Fail(AllocError.OutOfMemory);
        }

        byte* data = Place(block, alignment);
        return Raw.Bytes(data, size);
    }

    /// <summary>Returns <c>memory</c> resized to <c>size</c> bytes at <c>alignment</c>, keeping its contents up to the smaller length, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (memory.Length == 0)
        {
            return Alloc(size, alignment);
        }

        if (size == 0)
        {
            Free(memory);
            return default(Span<byte>);
        }

        if (size > int.MaxValue)
        {
            return Fail(AllocError.OutOfMemory);
        }

        byte* data = Raw.Start(memory);
        byte* old = BlockOf(data);
        nuint offset = (nuint)data - (nuint)old;
        nuint kept = (nuint)memory.Length < size ? (nuint)memory.Length : size;
        nuint total = size + alignment + (nuint)sizeof(nuint);
        if (total < offset + kept)
        {
            total = offset + kept;
        }

        byte* block = (byte*)realloc(old, total);
        if (block == null)
        {
            return Fail(AllocError.OutOfMemory);
        }

        byte* moved = (byte*)Raw.AlignUp((nuint)block + (nuint)sizeof(nuint), alignment);
        if (moved != block + offset)
        {
            Raw.Move(block + offset, moved, kept);
        }

        *(byte**)(moved - sizeof(nuint)) = block;
        return Raw.Bytes(moved, size);
    }

    /// <summary>Frees <c>memory</c> with <c>free</c>, which must be exactly the span <c>Alloc</c> or <c>Resize</c> returned.</summary>
    public void Free(ReadOnlySpan<byte> memory)
    {
        if (memory.Length > 0)
        {
            free(BlockOf(Raw.Start(memory)));
        }
    }

    private static byte* Place(byte* block, nuint alignment)
    {
        byte* data = (byte*)Raw.AlignUp((nuint)block + (nuint)sizeof(nuint), alignment);
        *(byte**)(data - sizeof(nuint)) = block;
        return data;
    }

    private static byte* BlockOf(byte* data) => *(byte**)(data - sizeof(nuint));
}

/// <summary>An allocator that hands out memory from a buffer the caller owns and frees nothing until <c>Reset</c>.</summary>
public unsafe struct FixedBufferAllocator : IAllocator
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public byte* _start;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public nuint _capacity;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public nuint _used;

    /// <summary>Makes an allocator over <c>buffer</c>.</summary>
    public FixedBufferAllocator(Span<byte> buffer)
    {
        _start = Raw.Start(buffer);
        _capacity = (nuint)buffer.Length;
        _used = 0;
    }

    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c>, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (size == 0)
        {
            return default(Span<byte>);
        }

        nuint offset = Raw.AlignUp((nuint)_start + _used, alignment) - (nuint)_start;
        if (offset > _capacity || size > _capacity - offset)
        {
            return Fail(AllocError.OutOfMemory);
        }

        _used = offset + size;
        return Raw.Bytes(_start + offset, size);
    }

    /// <summary>Returns <c>memory</c> resized to <c>size</c> bytes at <c>alignment</c>, keeping its contents up to the smaller length, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        Mem.Copy<byte>(memory.Slice(0, kept), grown);
        return grown;
    }

    /// <summary>Frees nothing; <c>Reset</c> frees everything.</summary>
    public void Free(ReadOnlySpan<byte> memory)
    {
    }

    /// <summary>Frees everything allocated at once.</summary>
    public void Reset() => _used = 0;
}

internal unsafe struct ArenaBlock
{
    public ArenaBlock* Previous;
    public nuint Length;
    public nuint Used;
}

/// <summary>An allocator that takes memory from a backing allocator and frees all of it at once by <c>Reset</c> or <c>Dispose</c>.</summary>
public unsafe struct ArenaAllocator : IAllocator, IDisposable
{
    private const int MinimumBlock = 4096;
    private const int BlockAlignment = 16;

    /// <summary>State of the implementation; not part of the contract.</summary>
    public IAllocator _backing;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public void* _newest;

    /// <summary>Makes an arena that takes memory from <c>backing</c>.</summary>
    public ArenaAllocator(IAllocator backing)
    {
        _backing = backing;
        _newest = null;
    }

    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c>, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (size == 0)
        {
            return default(Span<byte>);
        }

        ArenaBlock* block = (ArenaBlock*)_newest;
        if (block == null || Offset(block, alignment) + size > block->Length)
        {
            nuint needed = (nuint)sizeof(ArenaBlock) + alignment + size;
            nuint length = needed < MinimumBlock ? MinimumBlock : needed;
            if (!_backing.Alloc(length, BlockAlignment).TryGet(out Span<byte> bytes, out Error error))
            {
                return error;
            }

            block = (ArenaBlock*)Raw.Start(bytes);
            block->Previous = (ArenaBlock*)_newest;
            block->Length = length;
            block->Used = (nuint)sizeof(ArenaBlock);
            _newest = block;
        }

        nuint offset = Offset(block, alignment);
        block->Used = offset + size;
        return Raw.Bytes((byte*)block + offset, size);
    }

    /// <summary>Returns <c>memory</c> resized to <c>size</c> bytes at <c>alignment</c>, keeping its contents up to the smaller length, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        Mem.Copy<byte>(memory.Slice(0, kept), grown);
        return grown;
    }

    /// <summary>Frees nothing; the memory is given back by <c>Reset</c> or <c>Dispose</c>.</summary>
    public void Free(ReadOnlySpan<byte> memory)
    {
    }

    /// <summary>Frees everything allocated at once and gives the memory back to the backing allocator.</summary>
    public void Reset()
    {
        ArenaBlock* block = (ArenaBlock*)_newest;
        while (block != null)
        {
            ArenaBlock* previous = block->Previous;
            _backing.Free(Raw.Bytes((byte*)block, block->Length));
            block = previous;
        }

        _newest = null;
    }

    /// <summary>Frees everything allocated and gives the memory back to the backing allocator.</summary>
    public void Dispose() => Reset();

    private static nuint Offset(ArenaBlock* block, nuint alignment) => Raw.AlignUp((nuint)block + block->Used, alignment) - (nuint)block;
}

internal unsafe struct DebugBlock
{
    public DebugBlock* Previous;
    public DebugBlock* Next;
    public byte* Start;
    public nuint Length;
}

/// <summary>An allocator that counts the blocks it has handed out and not had back, and gives the rest to its backing allocator on <c>Dispose</c>.</summary>
public unsafe struct DebugAllocator : IAllocator, IDisposable
{
    private const int HeaderAlignment = 16;

    /// <summary>State of the implementation; not part of the contract.</summary>
    public IAllocator _backing;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public void* _newest;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _liveCount;

    /// <summary>Makes an allocator over <c>backing</c>.</summary>
    public DebugAllocator(IAllocator backing)
    {
        _backing = backing;
        _newest = null;
        _liveCount = 0;
    }

    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c>, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (size == 0)
        {
            return default(Span<byte>);
        }

        nuint length = (nuint)sizeof(DebugBlock) + alignment + size;
        if (!_backing.Alloc(length, HeaderAlignment).TryGet(out Span<byte> bytes, out Error error))
        {
            return error;
        }

        byte* start = Raw.Start(bytes);
        byte* data = (byte*)Raw.AlignUp((nuint)start + (nuint)sizeof(DebugBlock), alignment);
        DebugBlock* header = (DebugBlock*)(data - sizeof(DebugBlock));
        header->Previous = (DebugBlock*)_newest;
        header->Next = null;
        header->Start = start;
        header->Length = length;
        if (_newest != null)
        {
            ((DebugBlock*)_newest)->Next = header;
        }

        _newest = header;
        _liveCount++;
        return Raw.Bytes(data, size);
    }

    /// <summary>Returns <c>memory</c> resized to <c>size</c> bytes at <c>alignment</c>, keeping its contents up to the smaller length, or returns <c>OutOfMemory</c>.</summary>
    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        Mem.Copy<byte>(memory.Slice(0, kept), grown);
        Free(memory);
        return grown;
    }

    /// <summary>Returns the number of blocks handed out and not freed.</summary>
    public int LiveCount() => _liveCount;

    /// <summary>Gives <c>memory</c>, which must be exactly the span <c>Alloc</c> or <c>Resize</c> returned, back to the backing allocator and counts it as freed.</summary>
    public void Free(ReadOnlySpan<byte> memory)
    {
        if (memory.Length > 0)
        {
            Release((DebugBlock*)(Raw.Start(memory) - sizeof(DebugBlock)));
        }
    }

    /// <summary>Gives the blocks still live back to the backing allocator.</summary>
    public void Dispose()
    {
        while (_newest != null)
        {
            Release((DebugBlock*)_newest);
        }
    }

    private void Release(DebugBlock* header)
    {
        if (header->Previous != null)
        {
            header->Previous->Next = header->Next;
        }

        if (header->Next != null)
        {
            header->Next->Previous = header->Previous;
        }
        else
        {
            _newest = header->Previous;
        }

        _liveCount--;
        _backing.Free(Raw.Bytes(header->Start, header->Length));
    }
}

static unsafe class HeapTests
{
    private const int BackingSize = 16384;
    private const int FillStep = 3;
    private const nuint Huge = (nuint)int.MaxValue + 1;

    private static Result Exercise(IAllocator allocator)
    {
        Span<byte> block = Assert.Ok(allocator.Alloc(100, 64)).Try();
        Assert.Equal(100, block.Length).Try();
        Assert.Equal(0, (int)((nuint)Raw.Start(block) % 64)).Try();
        for (int i = 0; i < block.Length; i++)
        {
            block[i] = (byte)(i % 80 * FillStep);
        }

        Span<byte> grown = Assert.Ok(allocator.Resize(block, 5000, 16)).Try();
        Assert.Equal(5000, grown.Length).Try();
        Assert.Equal(0, (int)((nuint)Raw.Start(grown) % 16)).Try();
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal((byte)(i % 80 * FillStep), grown[i]).Try();
        }

        Span<byte> shrunk = Assert.Ok(allocator.Resize(grown, 10, 16)).Try();
        Assert.Equal(10, shrunk.Length).Try();
        for (int i = 0; i < 10; i++)
        {
            Assert.Equal((byte)(i % 80 * FillStep), shrunk[i]).Try();
        }

        allocator.Free(shrunk);
        Span<byte> empty = Assert.Ok(allocator.Alloc(0, 8)).Try();
        Assert.Equal(0, empty.Length).Try();
        allocator.Free(empty);
        return default;
    }

    [Test]
    static Result PageAllocatorAllocatesResizesAndFrees()
    {
        var pages = new PageAllocator();
        return Exercise(Interface<IAllocator>.Of(ref pages));
    }

    [Test]
    static Result PageAllocatorHonorsAlignmentLargerThanAPage()
    {
        var pages = new PageAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref pages);
        Span<byte> block = Assert.Ok(allocator.Alloc(64, 1 << 20)).Try();
        Assert.Equal(0, (int)((nuint)Raw.Start(block) % (1 << 20))).Try();
        Assert.Equal(64, block.Length).Try();
        block[63] = 1;
        allocator.Free(block);
        return default;
    }

    [Test]
    static Result PageAllocatorReportsOutOfMemory()
    {
        var pages = new PageAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref pages);
        return Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(Huge, 16));
    }

    [Test]
    static Result CAllocatorAllocatesResizesAndFrees()
    {
        var c = new CAllocator();
        return Exercise(Interface<IAllocator>.Of(ref c));
    }

    [Test]
    static Result CAllocatorResizeOfEmptyMemoryAllocatesAndOfZeroSizeFrees()
    {
        var c = new CAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref c);
        Span<byte> block = Assert.Ok(allocator.Resize(default(Span<byte>), 32, 8)).Try();
        Assert.Equal(32, block.Length).Try();
        Span<byte> none = Assert.Ok(allocator.Resize(block, 0, 8)).Try();
        return Assert.Equal(0, none.Length);
    }

    [Test]
    static Result CAllocatorReportsOutOfMemory()
    {
        var c = new CAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref c);
        return Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(Huge, 16));
    }

    [Test]
    static Result FixedBufferAllocatorAllocatesResizesAndFrees()
    {
        byte* storage = stackalloc byte[BackingSize];
        var fixedBuffer = new FixedBufferAllocator(new Span<byte>(storage, BackingSize));
        return Exercise(Interface<IAllocator>.Of(ref fixedBuffer));
    }

    [Test]
    static Result FixedBufferAllocatorRunsOutAndResetStartsOver()
    {
        byte* storage = stackalloc byte[64];
        var fixedBuffer = new FixedBufferAllocator(new Span<byte>(storage, 64));
        IAllocator allocator = Interface<IAllocator>.Of(ref fixedBuffer);
        Assert.Ok(allocator.Alloc(40, 1)).Try();
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(40, 1)).Try();
        allocator.Free(default(Span<byte>));
        fixedBuffer.Reset();
        Span<byte> again = Assert.Ok(allocator.Alloc(64, 1)).Try();
        Assert.Equal(64, again.Length).Try();
        return Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(1, 1));
    }

    [Test]
    static Result FixedBufferAllocatorAlignsWithinTheBuffer()
    {
        byte* storage = stackalloc byte[256];
        var fixedBuffer = new FixedBufferAllocator(new Span<byte>(storage, 256));
        IAllocator allocator = Interface<IAllocator>.Of(ref fixedBuffer);
        Assert.Ok(allocator.Alloc(1, 1)).Try();
        Span<byte> aligned = Assert.Ok(allocator.Alloc(8, 32)).Try();
        return Assert.Equal(0, (int)((nuint)Raw.Start(aligned) % 32));
    }

    [Test]
    static Result ArenaAllocatorAllocatesResizesAndFrees()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new TestAllocator(storage, BackingSize);
        var arena = new ArenaAllocator(Interface<IAllocator>.Of(ref backing));
        Exercise(Interface<IAllocator>.Of(ref arena)).Try();
        arena.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result ArenaAllocatorTakesBlocksFromTheBackingAndResetReturnsThem()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new TestAllocator(storage, BackingSize);
        var arena = new ArenaAllocator(Interface<IAllocator>.Of(ref backing));
        IAllocator allocator = Interface<IAllocator>.Of(ref arena);
        Assert.Ok(allocator.Alloc(16, 8)).Try();
        Assert.Ok(allocator.Alloc(16, 8)).Try();
        Assert.Equal(1, backing.Live).Try();
        Assert.Ok(allocator.Alloc(6000, 8)).Try();
        Assert.Equal(2, backing.Live).Try();
        arena.Reset();
        Assert.Equal(0, backing.Live).Try();
        Assert.Ok(allocator.Alloc(16, 8)).Try();
        arena.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result ArenaAllocatorReportsTheBackingFailure()
    {
        byte* storage = stackalloc byte[64];
        var backing = new TestAllocator(storage, 64);
        var arena = new ArenaAllocator(Interface<IAllocator>.Of(ref backing));
        IAllocator allocator = Interface<IAllocator>.Of(ref arena);
        return Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(16, 8));
    }

    [Test]
    static Result DebugAllocatorAllocatesResizesAndFrees()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new TestAllocator(storage, BackingSize);
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref backing));
        Exercise(Interface<IAllocator>.Of(ref debug)).Try();
        Assert.Equal(0, debug.LiveCount()).Try();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result DebugAllocatorCountsLiveBlocks()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new TestAllocator(storage, BackingSize);
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref backing));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> first = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Span<byte> second = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Span<byte> third = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Assert.Equal(3, debug.LiveCount()).Try();
        allocator.Free(second);
        Assert.Equal(2, debug.LiveCount()).Try();
        allocator.Free(third);
        allocator.Free(first);
        return Assert.Equal(0, debug.LiveCount());
    }

    [Test]
    static Result DebugAllocatorDisposeFreesLeakedBlocksToTheBacking()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new TestAllocator(storage, BackingSize);
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref backing));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Assert.Ok(allocator.Alloc(8, 8)).Try();
        Assert.Ok(allocator.Alloc(8, 8)).Try();
        debug.Dispose();
        Assert.Equal(0, backing.Live).Try();
        return Assert.Equal(0, debug.LiveCount());
    }

    [Test]
    static Result DebugAllocatorReportsTheBackingFailure()
    {
        byte* storage = stackalloc byte[16];
        var backing = new TestAllocator(storage, 16);
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref backing));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(64, 8)).Try();
        return Assert.Equal(0, debug.LiveCount());
    }

    [Test]
    static Result TestingAllocatorIsADebugAllocatorOfTheRunningTest()
    {
        IAllocator allocator = Testing.Allocator();
        Span<byte> block = Assert.Ok(allocator.Alloc(24, 8)).Try();
        Assert.Equal(24, block.Length).Try();
        allocator.Free(block);
        return default;
    }

    [Test(Panics = "alignment is not a power of two")]
    static void AllocWithANonPowerOfTwoAlignmentPanics()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new FixedBufferAllocator(new Span<byte>(storage, BackingSize));
        _ = backing.Alloc(8, 3);
    }

    [Test(Panics = "alignment is not a power of two")]
    static void AllocWithAZeroAlignmentPanics()
    {
        byte* storage = stackalloc byte[BackingSize];
        var backing = new FixedBufferAllocator(new Span<byte>(storage, BackingSize));
        _ = backing.Alloc(8, 0);
    }
}
