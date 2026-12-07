namespace Std;

internal unsafe struct TestAllocator : IAllocator
{
    public byte* Start;
    public nuint Capacity;
    public nuint Used;
    public int Live;
    public int Allocations;
    public int FailAfter;

    public TestAllocator(byte* buffer, int length)
    {
        Start = buffer;
        Capacity = (nuint)length;
        Used = 0;
        Live = 0;
        Allocations = 0;
        FailAfter = -1;
    }

    public Result<Span<byte>> Alloc(nuint size, nuint alignment)
    {
        if (FailAfter >= 0 && Allocations >= FailAfter)
        {
            return Fail(AllocError.OutOfMemory);
        }

        nuint offset = ((nuint)Start + Used + alignment - 1) / alignment * alignment - (nuint)Start;
        if (offset > Capacity || size > Capacity - offset)
        {
            return Fail(AllocError.OutOfMemory);
        }

        Used = offset + size;
        Allocations++;
        Live++;
        return new Span<byte>(Start + offset, (int)size);
    }

    public Result<Span<byte>> Resize(Span<byte> memory, nuint size, nuint alignment)
    {
        if (!Alloc(size, alignment).TryGet(out Span<byte> grown, out Error error))
        {
            return error;
        }

        Live--;
        int kept = memory.Length < grown.Length ? memory.Length : grown.Length;
        for (int i = 0; i < kept; i++)
        {
            grown[i] = memory[i];
        }

        return grown;
    }

    public void Free(ReadOnlySpan<byte> memory)
    {
        Live--;
    }
}
