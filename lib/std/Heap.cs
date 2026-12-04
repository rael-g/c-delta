namespace Std.Heap;

internal static unsafe class Raw
{
    public static nuint AlignUp(nuint value, nuint alignment) => (value + alignment - 1) / alignment * alignment;

    public static Span<byte> Bytes(byte* start, nuint length) => new Span<byte>(start, (int)length);

    public static byte* Start(Span<byte> memory)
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

public unsafe struct PageAllocator : IAllocator
{
    private const nuint SmallestPage = 4096;

#if OS_WINDOWS
    private const uint CommitAndReserve = 0x3000;
    private const uint ReleaseRegion = 0x8000;
    private const uint ReadWrite = 4;

    [DllImport("kernel32")]
    private static extern void* VirtualAlloc(void* address, nuint size, uint kind, uint protection);

    [DllImport("kernel32")]
    private static extern int VirtualFree(void* address, nuint size, uint kind);

    private static byte* Map(nuint size) => (byte*)VirtualAlloc(null, size, CommitAndReserve, ReadWrite);

    private static void Unmap(byte* start, nuint size) => _ = VirtualFree(start, 0, ReleaseRegion);
#else
    private const int ReadWrite = 3;
#if OS_MACOS
    private const int PrivateAnonymous = 0x1002;
#else
    private const int PrivateAnonymous = 0x22;
#endif
    private const int NoFile = -1;
    private const nint Failed = -1;

    [DllImport("c")]
    private static extern void* mmap(void* address, nuint length, int protection, int flags, int descriptor, nint offset);

    [DllImport("c")]
    private static extern int munmap(void* address, nuint length);

    private static byte* Map(nuint size)
    {
        void* mapped = mmap(null, size, ReadWrite, PrivateAnonymous, NoFile, 0);
        return (nint)mapped == Failed ? null : (byte*)mapped;
    }

    private static void Unmap(byte* start, nuint size) => _ = munmap(start, size);
#endif

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        if (size == 0)
        {
            return default(Span<byte>);
        }

        if (size > int.MaxValue || alignment > SmallestPage)
        {
            return Fail(AllocError.OutOfMemory);
        }

        byte* start = Map(size);
        if (start == null)
        {
            return Fail(AllocError.OutOfMemory);
        }

        return Raw.Bytes(start, size);
    }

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

    public void Free(Span<byte> memory)
    {
        if (memory.Length > 0)
        {
            Unmap(Raw.Start(memory), (nuint)memory.Length);
        }
    }
}

public unsafe struct CAllocator : IAllocator
{
    [DllImport("c")]
    private static extern void* malloc(nuint size);

    [DllImport("c")]
    private static extern void* realloc(void* block, nuint size);

    [DllImport("c")]
    private static extern void free(void* block);

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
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

    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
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

    public void Free(Span<byte> memory)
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

public unsafe struct FixedBufferAllocator : IAllocator
{
    public byte* Start;
    public nuint Capacity;
    public nuint Used;

    public FixedBufferAllocator(Span<byte> buffer)
    {
        Start = Raw.Start(buffer);
        Capacity = (nuint)buffer.Length;
        Used = 0;
    }

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        if (size == 0)
        {
            return default(Span<byte>);
        }

        nuint offset = Raw.AlignUp((nuint)Start + Used, alignment) - (nuint)Start;
        if (offset > Capacity || size > Capacity - offset)
        {
            return Fail(AllocError.OutOfMemory);
        }

        Used = offset + size;
        return Raw.Bytes(Start + offset, size);
    }

    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        Mem.Copy<byte>(memory.Slice(0, kept), grown);
        return grown;
    }

    public void Free(Span<byte> memory)
    {
    }

    public void Reset() => Used = 0;
}

internal unsafe struct ArenaBlock
{
    public ArenaBlock* Previous;
    public nuint Length;
    public nuint Used;
}

public unsafe struct ArenaAllocator : IAllocator, IDisposable
{
    private const int MinimumBlock = 4096;
    private const int BlockAlignment = 16;

    public IAllocator Backing;
    public void* Newest;

    public ArenaAllocator(IAllocator backing)
    {
        Backing = backing;
        Newest = null;
    }

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        if (size == 0)
        {
            return default(Span<byte>);
        }

        ArenaBlock* block = (ArenaBlock*)Newest;
        if (block == null || Offset(block, alignment) + size > block->Length)
        {
            nuint needed = (nuint)sizeof(ArenaBlock) + alignment + size;
            nuint length = needed < MinimumBlock ? MinimumBlock : needed;
            if (!Backing.Alloc(length, BlockAlignment).TryGet(out Span<byte> bytes, out Error error))
            {
                return error;
            }

            block = (ArenaBlock*)Raw.Start(bytes);
            block->Previous = (ArenaBlock*)Newest;
            block->Length = length;
            block->Used = (nuint)sizeof(ArenaBlock);
            Newest = block;
        }

        nuint offset = Offset(block, alignment);
        block->Used = offset + size;
        return Raw.Bytes((byte*)block + offset, size);
    }

    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        Mem.Copy<byte>(memory.Slice(0, kept), grown);
        return grown;
    }

    public void Free(Span<byte> memory)
    {
    }

    public void Reset()
    {
        ArenaBlock* block = (ArenaBlock*)Newest;
        while (block != null)
        {
            ArenaBlock* previous = block->Previous;
            Backing.Free(Raw.Bytes((byte*)block, block->Length));
            block = previous;
        }

        Newest = null;
    }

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

public unsafe struct DebugAllocator : IAllocator, IDisposable
{
    private const int HeaderAlignment = 16;

    public IAllocator Backing;
    public void* Newest;
    public int LiveCount;

    public DebugAllocator(IAllocator backing)
    {
        Backing = backing;
        Newest = null;
        LiveCount = 0;
    }

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        if (size == 0)
        {
            return default(Span<byte>);
        }

        nuint length = (nuint)sizeof(DebugBlock) + alignment + size;
        if (!Backing.Alloc(length, HeaderAlignment).TryGet(out Span<byte> bytes, out Error error))
        {
            return error;
        }

        byte* start = Raw.Start(bytes);
        byte* data = (byte*)Raw.AlignUp((nuint)start + (nuint)sizeof(DebugBlock), alignment);
        DebugBlock* header = (DebugBlock*)(data - sizeof(DebugBlock));
        header->Previous = (DebugBlock*)Newest;
        header->Next = null;
        header->Start = start;
        header->Length = length;
        if (Newest != null)
        {
            ((DebugBlock*)Newest)->Next = header;
        }

        Newest = header;
        LiveCount++;
        return Raw.Bytes(data, size);
    }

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

    public void Free(Span<byte> memory)
    {
        if (memory.Length > 0)
        {
            Release((DebugBlock*)(Raw.Start(memory) - sizeof(DebugBlock)));
        }
    }

    public void Dispose()
    {
        while (Newest != null)
        {
            Release((DebugBlock*)Newest);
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
            Newest = header->Previous;
        }

        LiveCount--;
        Backing.Free(Raw.Bytes(header->Start, header->Length));
    }
}
