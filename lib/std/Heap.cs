using System.Diagnostics;
using System.Runtime.CompilerServices;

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

    [DllImport("kernel32")]
    private static extern int VirtualProtect(void* address, nuint size, uint protection, uint* previous);

    internal static nuint PageSize()
    {
        SystemInfo system;
        GetSystemInfo(&system);
        return system.PageSize;
    }

    internal static void Deny(byte* start, nuint size)
    {
        uint previous;
        _ = VirtualProtect(start, size, NoAccess, &previous);
    }

    internal static byte* Map(nuint size, nuint alignment)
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

    internal static void Unmap(byte* start, nuint size)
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

    [DllImport("c")]
    private static extern int mprotect(void* address, nuint length, int protection);

    internal static nuint PageSize() => (nuint)(nint)sysconf(PageSizeName).Value;

    internal static void Deny(byte* start, nuint size) => _ = mprotect(start, size, 0);

    internal static byte* Map(nuint size, nuint alignment)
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

    internal static void Unmap(byte* start, nuint size) => _ = munmap(start, size);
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
    private byte* _start;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private nuint _capacity;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private nuint _used;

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
    internal const int BlockAlignment = 16;

    /// <summary>State of the implementation; not part of the contract.</summary>
    internal IAllocator _backing;
    /// <summary>State of the implementation; not part of the contract.</summary>
    internal void* _newest;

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

/// <summary>An allocator that frees everything allocated at once, by <c>Reset</c> or <c>Dispose</c>.</summary>
public interface IArena : IAllocator, IDisposable
{
    /// <summary>Frees everything allocated and keeps the arena ready for more.</summary>
    void Reset();
}

internal unsafe struct HeapArena : IArena
{
    internal ArenaAllocator _arena;
    internal void* _first;
    internal nuint _used;

    public Result<Span<byte>> Alloc(nuint size, nuint alignment) => _arena.Alloc(size, alignment);

    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment) => _arena.Resize(memory, size, alignment);

    public void Free(ReadOnlySpan<byte> memory)
    {
    }

    public void Reset()
    {
        ArenaBlock* block = (ArenaBlock*)_arena._newest;
        while (block != (ArenaBlock*)_first)
        {
            ArenaBlock* previous = block->Previous;
            _arena._backing.Free(Raw.Bytes((byte*)block, block->Length));
            block = previous;
        }

        _arena._newest = _first;
        ((ArenaBlock*)_first)->Used = _used;
    }

    public void Dispose()
    {
        Reset();
        IAllocator backing = _arena._backing;
        ArenaBlock* first = (ArenaBlock*)_first;
        backing.Free(Raw.Bytes((byte*)first, first->Length));
    }
}

internal static class HeapStatics
{
    internal static CAllocator _c;
    internal static PageAllocator _page;
}

/// <summary>The general-purpose allocators as interface values, and the arena that needs no variable to hold it.</summary>
public static unsafe class Heap
{
    private const int FirstBlock = 4096;
    private const int BlockAlignment = 16;

    /// <summary>Returns the allocator of the C library, valid for the whole program.</summary>
    public static IAllocator C() => Interface<IAllocator>.Of(ref HeapStatics._c);

    /// <summary>Returns the allocator that maps whole pages from the operating system, valid for the whole program.</summary>
    public static IAllocator Page() => Interface<IAllocator>.Of(ref HeapStatics._page);

    /// <summary>Returns an arena over <c>backing</c> whose state is at the start of its first block, which it takes at once and panics with <c>out of memory</c> when <c>backing</c> has none.</summary>
    public static IArena Arena(IAllocator backing)
    {
        if (!backing.Alloc(FirstBlock, BlockAlignment).TryGet(out Span<byte> bytes, out Error _))
        {
            throw Panic("out of memory"u8);
        }

        ArenaBlock* block = (ArenaBlock*)Raw.Start(bytes);
        nuint stateOffset = Raw.AlignUp((nuint)sizeof(ArenaBlock), BlockAlignment);
        ref HeapArena state = ref Unsafe.AsRef<HeapArena>((byte*)block + stateOffset);
        block->Previous = null;
        block->Length = FirstBlock;
        block->Used = stateOffset + (nuint)Unsafe.SizeOf<HeapArena>();
        state._arena = new ArenaAllocator(backing);
        state._arena._newest = block;
        state._first = block;
        state._used = block->Used;
        return Interface<IArena>.Of(ref state);
    }
}

internal unsafe struct DebugBlock
{
    public DebugBlock* Previous;
    public DebugBlock* Next;
    public byte* Start;
    public nuint Length;
    public nuint Size;
    public nuint Mark;
    public byte* Data;
    public nuint After;
    public nuint DataLength;
    public int FrameCount;
    public int FreedFrameCount;
    public bool Freed;
}

/// <summary>An allocator that finds the misuses of memory made through it: it marks and guards each block, keeps freed blocks filled in quarantine until <c>Dispose</c>, and records where each block was allocated and freed.</summary>
public unsafe partial struct DebugAllocator : IAllocator, IDisposable
{
    /// <summary>The number of return addresses kept for the allocation and for the free of each block.</summary>
    public const int Frames = 8;

    internal const int Guard = 16;
    private const int BlockAlignment = 16;
    private const int SizeMessageRoom = 96;
    private const nuint MarkSeed = 0xDB6A110C;
    internal const byte GuardFill = 0xFD;
    internal const byte AllocatedFill = 0xAA;
    internal const byte FreedFill = 0xDD;
    private const int NoChange = 0;
    private const int ChangedBeforeStart = 1;
    private const int ChangedPastEnd = 2;
    private const int ChangedAfterFree = 3;

    /// <summary>State of the implementation; not part of the contract.</summary>
    private IAllocator _backing;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private void* _newest;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private int _liveCount;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private nuint _liveBytes;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private nuint _peakBytes;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private void* _pages;

    /// <summary>Makes an allocator over <c>backing</c>.</summary>
    public DebugAllocator(IAllocator backing)
    {
        _backing = backing;
        _pages = null;
        _newest = null;
        _liveCount = 0;
        _liveBytes = 0;
        _peakBytes = 0;
    }

    private DebugBlock* Newest() => _pages != null ? ((DebugPages*)_pages)->Newest : (DebugBlock*)_newest;

    internal static nuint HeaderSize() => Raw.AlignUp((nuint)sizeof(DebugBlock) + 2 * Frames * (nuint)sizeof(nuint), BlockAlignment);

    private static nuint MarkOf(DebugBlock* header) => MarkSeed ^ (nuint)header;

    internal static nuint* AllocatedFramesOf(DebugBlock* header) => (nuint*)(header + 1);

    private static nuint* FreedFramesOf(DebugBlock* header) => AllocatedFramesOf(header) + Frames;

    private static byte* DataOf(DebugBlock* header) => header->Data;

    private static DebugBlock* HeaderOf(byte* data) => (DebugBlock*)(data - Guard - HeaderSize());

    /// <summary>Allocates <c>size</c> bytes aligned to <c>alignment</c> and filled with <c>0xAA</c>, or returns <c>OutOfMemory</c>.</summary>
    [StackTraceHidden]
    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        Raw.RequirePowerOfTwo(alignment);
        if (size == 0)
        {
            return default(Span<byte>);
        }

        if (_pages != null)
        {
            return AllocPaged(size, alignment);
        }

        nuint aligned = alignment < BlockAlignment ? BlockAlignment : alignment;
        nuint length = HeaderSize() + Guard + aligned + size + Guard;
        if (!_backing.Alloc(length, BlockAlignment).TryGet(out Span<byte> bytes, out Error error))
        {
            return error;
        }

        byte* start = Raw.Start(bytes);
        byte* data = (byte*)Raw.AlignUp((nuint)start + HeaderSize() + Guard, aligned);
        DebugBlock* header = HeaderOf(data);
        header->Previous = Newest();
        header->Next = null;
        header->Start = start;
        header->Length = length;
        header->Data = data;
        header->After = Guard;
        header->DataLength = 0;
        header->Size = size;
        header->Mark = MarkOf(header);
        header->Freed = false;
        header->FreedFrameCount = 0;
        header->FrameCount = StackTrace.Capture(new Span<nuint>(AllocatedFramesOf(header), Frames));
        if (_newest != null)
        {
            Newest()->Next = header;
        }

        _newest = header;
        _liveCount++;
        _liveBytes += size;
        if (_liveBytes > _peakBytes)
        {
            _peakBytes = _liveBytes;
        }

        Fill(data - Guard, Guard, GuardFill);
        Fill(data, size, AllocatedFill);
        Fill(data + size, Guard, GuardFill);
        return Raw.Bytes(data, size);
    }

    /// <summary>Returns <c>memory</c> moved to a new block of <c>size</c> bytes at <c>alignment</c>, keeping its contents up to the smaller length, and frees the old block as <c>Free</c> does, or returns <c>OutOfMemory</c>.</summary>
    [StackTraceHidden]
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
    public int LiveCount() => _pages != null ? ((DebugPages*)_pages)->LiveCount : _liveCount;

    /// <summary>Returns the bytes asked for by the blocks handed out and not freed.</summary>
    public nuint LiveBytes() => _pages != null ? ((DebugPages*)_pages)->LiveBytes : _liveBytes;

    /// <summary>Returns the most bytes that were live at once.</summary>
    public nuint PeakBytes() => _pages != null ? ((DebugPages*)_pages)->PeakBytes : _peakBytes;

    /// <summary>Checks <c>memory</c>, which must be exactly the span <c>Alloc</c> or <c>Resize</c> returned, panics when it was not given by this allocator, was freed, has another size, or has a changed guard zone, then fills it with <c>0xDD</c> and keeps it in quarantine until <c>Dispose</c>.</summary>
    [StackTraceHidden]
    public void Free(ReadOnlySpan<byte> memory)
    {
        if (memory.Length == 0)
        {
            return;
        }

        byte* data = Raw.Start(memory);
        DebugBlock* header = _pages != null ? FindPaged(data) : HeaderOf(data);
        if (header == null || _pages == null && header->Mark != MarkOf(header))
        {
            throw Panic("free of memory this allocator did not give"u8);
        }

        if (header->Freed)
        {
            PrintAllocated(header);
            PrintFreed(header, "first freed at:\n"u8);
            throw Panic("double free"u8);
        }

        if (header->Size != (nuint)memory.Length)
        {
            PrintAllocated(header);
            byte* room = stackalloc byte[SizeMessageRoom];
            if (!string.Format(new Span<byte>(room, SizeMessageRoom), $"free of a different size: {header->Size} bytes given, {memory.Length} freed").TryGet(out string text, out Error _))
            {
                throw Panic("free of a different size"u8);
            }

            throw Panic(text);
        }

        int changed = GuardChange(header);
        if (changed != NoChange)
        {
            PrintAllocated(header);
            throw Panic(MessageOf(changed));
        }

        Fill(data, header->Size, FreedFill);
        header->Freed = true;
        header->FreedFrameCount = StackTrace.Capture(new Span<nuint>(FreedFramesOf(header), Frames));
        if (_pages != null)
        {
            DebugPages* state = (DebugPages*)_pages;
            state->LiveCount--;
            state->LiveBytes -= header->Size;
            PageAllocator.Deny(header->Start, header->DataLength);
            return;
        }

        _liveCount--;
        _liveBytes -= header->Size;
    }

    /// <summary>Writes <c>leak: &lt;size&gt; bytes</c> and the frames of its <c>Alloc</c> to standard error for each live block, and returns the number of live blocks.</summary>
    public int CheckLeaks()
    {
        for (DebugBlock* header = Newest(); header != null; header = header->Previous)
        {
            if (!header->Freed)
            {
                Debug.Print($"leak: {header->Size} bytes\n");
                PrintFrames(AllocatedFramesOf(header), header->FrameCount);
            }
        }

        return LiveCount();
    }

    /// <summary>Checks the guard zones of every block and the fill of every freed block, reporting each change it finds, then panics if there was one and gives every block back to the backing allocator.</summary>
    public void Dispose()
    {
        int first = NoChange;
        for (DebugBlock* header = Newest(); header != null; header = header->Previous)
        {
            int changed = _pages != null && header->Freed ? NoChange : GuardChange(header);
            if (changed == NoChange && _pages == null && header->Freed && !Filled(DataOf(header), header->Size, FreedFill))
            {
                changed = ChangedAfterFree;
            }

            if (changed == NoChange)
            {
                continue;
            }

            Debug.Print(MessageOf(changed));
            Debug.Print("\n"u8);
            PrintAllocated(header);
            if (changed == ChangedAfterFree)
            {
                PrintFreed(header, "freed at:\n"u8);
            }

            if (first == NoChange)
            {
                first = changed;
            }
        }

        if (first != NoChange)
        {
            throw Panic(MessageOf(first));
        }

        if (_pages != null)
        {
            ReleasePages();
            return;
        }

        while (_newest != null)
        {
            DebugBlock* header = Newest();
            _newest = header->Previous;
            _backing.Free(Raw.Bytes(header->Start, header->Length));
        }

        _liveCount = 0;
        _liveBytes = 0;
    }

    private static ReadOnlySpan<byte> MessageOf(int changed)
    {
        if (changed == ChangedBeforeStart)
        {
            return "write before the start of a block"u8;
        }

        if (changed == ChangedPastEnd)
        {
            return "write past the end of a block"u8;
        }

        return "write after free"u8;
    }

    internal static void Fill(byte* start, nuint count, byte value)
    {
        for (nuint i = 0; i < count; i++)
        {
            start[i] = value;
        }
    }

    private static bool Filled(byte* start, nuint count, byte value)
    {
        for (nuint i = 0; i < count; i++)
        {
            if (start[i] != value)
            {
                return false;
            }
        }

        return true;
    }

    private static int GuardChange(DebugBlock* header)
    {
        byte* data = DataOf(header);
        if (!Filled(data - Guard, Guard, GuardFill))
        {
            return ChangedBeforeStart;
        }

        if (!Filled(data + header->Size, header->After, GuardFill))
        {
            return ChangedPastEnd;
        }

        return NoChange;
    }

    internal static void PrintAllocated(DebugBlock* header)
    {
        if (header->FrameCount == 0)
        {
            return;
        }

        Debug.Print("allocated at:\n"u8);
        PrintFrames(AllocatedFramesOf(header), header->FrameCount);
    }

    internal static void PrintFreed(DebugBlock* header, ReadOnlySpan<byte> title)
    {
        if (header->FreedFrameCount == 0)
        {
            return;
        }

        Debug.Print(title);
        PrintFrames(FreedFramesOf(header), header->FreedFrameCount);
    }

    internal static void PrintFrames(nuint* frames, int count)
    {
        if (count == 0)
        {
            return;
        }

        Debug.Print($"stack {StackTrace.BuildId():x32}:\n");
        for (int i = 0; i < count; i++)
        {
            Debug.Print($"  #{i} +0x{frames[i]:x}\n");
        }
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
        var arena = new ArenaAllocator(Testing.Allocator());
        Exercise(Interface<IAllocator>.Of(ref arena)).Try();
        arena.Dispose();
        return default;
    }

    [Test]
    static Result ArenaAllocatorTakesBlocksFromTheBackingAndResetReturnsThem()
    {
        var counting = new FailingAllocator(Testing.Allocator(), int.MaxValue);
        var arena = new ArenaAllocator(Interface<IAllocator>.Of(ref counting));
        IAllocator allocator = Interface<IAllocator>.Of(ref arena);
        Assert.Ok(allocator.Alloc(16, 8)).Try();
        Assert.Ok(allocator.Alloc(16, 8)).Try();
        Assert.Equal(1, counting.Allocations()).Try();
        Assert.Ok(allocator.Alloc(6000, 8)).Try();
        Assert.Equal(2, counting.Allocations()).Try();
        arena.Reset();
        Assert.Ok(allocator.Alloc(16, 8)).Try();
        Assert.Equal(3, counting.Allocations()).Try();
        arena.Dispose();
        return default;
    }

    [Test]
    static Result ArenaAllocatorReportsTheBackingFailure()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        var arena = new ArenaAllocator(Interface<IAllocator>.Of(ref failing));
        IAllocator allocator = Interface<IAllocator>.Of(ref arena);
        return Assert.Error(Fail(AllocError.OutOfMemory), allocator.Alloc(16, 8));
    }

    [Test]
    static Result DebugAllocatorAllocatesResizesAndFrees()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Exercise(Interface<IAllocator>.Of(ref debug)).Try();
        Assert.Equal(0, debug.LiveCount()).Try();
        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorCountsLiveBlocks()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> first = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Span<byte> second = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Span<byte> third = Assert.Ok(allocator.Alloc(8, 8)).Try();
        Assert.Equal(3, debug.LiveCount()).Try();
        allocator.Free(second);
        Assert.Equal(2, debug.LiveCount()).Try();
        allocator.Free(third);
        allocator.Free(first);
        Assert.Equal(0, debug.LiveCount()).Try();
        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorDisposeFreesLeakedBlocksToTheBacking()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Assert.Ok(allocator.Alloc(8, 8)).Try();
        Assert.Ok(allocator.Alloc(8, 8)).Try();
        debug.Dispose();
        return Assert.Equal(0, debug.LiveCount());
    }

    [Test]
    static Result DebugAllocatorReportsTheBackingFailure()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref failing));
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

    private static Span<byte> Take(ref DebugAllocator debug, nuint size)
    {
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> block;
        _ = allocator.Alloc(size, 8).TryGet(out block, out Error _);
        return block;
    }

    [Test]
    static Result DebugAllocatorFillsNewBlocksWithTheUninitializedPattern()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 20);
        for (int i = 0; i < block.Length; i++)
        {
            Assert.Equal(0xAA, (int)block[i]).Try();
        }

        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorGuardsBothEndsOfABlock()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 20);
        byte* start = Raw.Start(block);
        for (int i = 1; i <= 16; i++)
        {
            Assert.Equal(0xFD, (int)start[-i]).Try();
            Assert.Equal(0xFD, (int)start[block.Length + i - 1]).Try();
        }

        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorFillsFreedBlocksWithTheFreedPattern()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 20);
        byte* start = Raw.Start(block);
        debug.Free(block);
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(0xDD, (int)start[i]).Try();
        }

        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorKeepsFreedBlocksUntilDispose()
    {
        var counting = new FailingAllocator(Testing.Allocator(), int.MaxValue);
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref counting));
        Span<byte> first = Take(ref debug, 32);
        byte* firstStart = Raw.Start(first);
        debug.Free(first);
        for (int i = 0; i < 4; i++)
        {
            Span<byte> next = Take(ref debug, 32);
            Assert.True(Raw.Start(next) != firstStart).Try();
            debug.Free(next);
        }

        Assert.Equal(5, counting.Allocations()).Try();
        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorResizeMovesTheBlock()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> block = Take(ref debug, 16);
        byte* start = Raw.Start(block);
        block[0] = 7;
        Span<byte> shrunk = Assert.Ok(allocator.Resize(block, 8, 8)).Try();
        Assert.True(Raw.Start(shrunk) != start).Try();
        Assert.Equal(7, (int)shrunk[0]).Try();
        Assert.Equal(1, debug.LiveCount()).Try();
        Assert.Equal(0xDD, (int)start[0]).Try();
        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorAlignsBlocks()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        Span<byte> block = Assert.Ok(allocator.Alloc(10, 256)).Try();
        Assert.Equal(0, (int)((nuint)Raw.Start(block) % 256)).Try();
        allocator.Free(block);
        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorCheckLeaksReturnsTheLiveBlocks()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Assert.Equal(0, debug.CheckLeaks()).Try();
        Span<byte> first = Take(ref debug, 10);
        _ = Take(ref debug, 20);
        Assert.Equal(2, debug.CheckLeaks()).Try();
        debug.Free(first);
        Assert.Equal(1, debug.CheckLeaks()).Try();
        debug.Dispose();
        return default;
    }

    [Test]
    static Result DebugAllocatorCountsLiveAndPeakBytes()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> first = Take(ref debug, 100);
        Span<byte> second = Take(ref debug, 50);
        Assert.Equal(150, (int)debug.LiveBytes()).Try();
        debug.Free(first);
        Assert.Equal(50, (int)debug.LiveBytes()).Try();
        Assert.Equal(150, (int)debug.PeakBytes()).Try();
        debug.Free(second);
        Assert.Equal(0, (int)debug.LiveBytes()).Try();
        Assert.Equal(150, (int)debug.PeakBytes()).Try();
        debug.Dispose();
        return default;
    }

    [Test(Panics = "write past the end of a block")]
    static void DisposeReportsEveryChangeBeforePanicking()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> first = Take(ref debug, 16);
        Span<byte> second = Take(ref debug, 16);
        Raw.Start(first)[-1] = 0;
        Raw.Start(second)[16] = 0;
        debug.Dispose();
    }

    [Test(Panics = "free of a different size: 16 bytes given, 8 freed")]
    static void FreeingWithAnotherSizeNamesBothSizes()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        debug.Free(block.Slice(0, 8));
    }

    [Test(Panics = "double free")]
    static void FreeingABlockTwicePanics()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        debug.Free(block);
        debug.Free(block);
    }

    [Test(Panics = "free of memory this allocator did not give")]
    static void FreeingForeignMemoryPanics()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        byte* foreign = stackalloc byte[256];
        debug.Free(new Span<byte>(foreign + 128, 16));
    }

    [Test(Panics = "free of a different size")]
    static void FreeingWithAnotherSizePanics()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        debug.Free(block.Slice(0, 8));
    }

    [Test(Panics = "write before the start of a block")]
    static void WritingBeforeABlockPanicsAtFree()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        Raw.Start(block)[-1] = 0;
        debug.Free(block);
    }

    [Test(Panics = "write past the end of a block")]
    static void WritingPastABlockPanicsAtFree()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        Raw.Start(block)[16] = 0;
        debug.Free(block);
    }

    [Test(Panics = "write past the end of a block")]
    static void WritingPastALiveBlockPanicsAtDispose()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        Raw.Start(block)[16] = 0;
        debug.Dispose();
    }

    [Test(Panics = "write after free")]
    static void WritingAfterFreePanicsAtDispose()
    {
        var debug = new DebugAllocator(Testing.Allocator());
        Span<byte> block = Take(ref debug, 16);
        debug.Free(block);
        block[3] = 1;
        debug.Dispose();
    }

    private static int Fill(IAllocator allocator, int blocks, nuint size)
    {
        int made = 0;
        for (int i = 0; i < blocks; i++)
        {
            if (allocator.Alloc(size, 8).IsError)
            {
                return made;
            }

            made++;
        }

        return made;
    }

    private static int UseArenaInAScope()
    {
        using IArena memory = Heap.Arena(Testing.Allocator());
        return Fill(memory, 20, 1000);
    }

    [Test]
    static Result HeapCAndPageGiveWorkingAllocators()
    {
        Span<byte> fromC = Assert.Ok(Heap.C().Alloc(32, 8)).Try();
        Assert.Equal(32, fromC.Length).Try();
        Heap.C().Free(fromC);
        Span<byte> fromPage = Assert.Ok(Heap.Page().Alloc(32, 8)).Try();
        Assert.Equal(32, fromPage.Length).Try();
        Heap.Page().Free(fromPage);
        return default;
    }

    [Test]
    static Result ArenaGivesEverythingBackOnDispose()
    {
        var counting = new FailingAllocator(Testing.Allocator(), int.MaxValue);
        IArena arena = Heap.Arena(Interface<IAllocator>.Of(ref counting));
        Assert.Equal(1, counting.Allocations()).Try();
        Assert.Equal(30, Fill(arena, 30, 1000)).Try();
        Assert.True(counting.Allocations() > 1).Try();
        arena.Dispose();
        return default;
    }

    [Test]
    static Result ArenaResetKeepsOnlyItsFirstBlock()
    {
        var counting = new FailingAllocator(Testing.Allocator(), int.MaxValue);
        IArena arena = Heap.Arena(Interface<IAllocator>.Of(ref counting));
        Fill(arena, 30, 1000);
        int blocks = counting.Allocations();
        arena.Reset();
        Assert.Equal(3, Fill(arena, 3, 100)).Try();
        Assert.Equal(blocks, counting.Allocations()).Try();
        arena.Reset();
        Fill(arena, 30, 1000);
        Assert.Equal(2 * blocks - 1, counting.Allocations()).Try();
        arena.Dispose();
        return default;
    }

    [Test]
    static Result ArenaUsedWithUsingNeedsNoVariable()
    {
        return Assert.Equal(20, UseArenaInAScope());
    }

    [Test(Panics = "out of memory")]
    static void ArenaPanicsWhenTheBackingHasNoFirstBlock()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        _ = Heap.Arena(Interface<IAllocator>.Of(ref failing));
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
