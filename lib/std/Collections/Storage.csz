namespace Std;

internal static unsafe class Storage
{
    private const int FirstCapacity = 4;

    public static int Grown(int capacity, int wanted)
    {
        int doubled = capacity == 0 ? FirstCapacity : capacity > int.MaxValue / 2 ? int.MaxValue : capacity * 2;
        return doubled < wanted ? wanted : doubled;
    }

    public static Span<byte> Bytes<T>(Span<T> memory) =>
        MemoryMarshal.CreateSpan(ref Unsafe.As<T, byte>(ref memory[0]), memory.Length * Unsafe.SizeOf<T>());

    public static Span<T> Shrink<T>(IAllocator allocator, Span<T> memory, int length)
    {
        if (length == 0)
        {
            Mem.FreeSpan<T>(allocator, memory);
            return default(Span<T>);
        }

        nuint size = (nuint)length * (nuint)Unsafe.SizeOf<T>();
        if (!allocator.Resize(Bytes(memory), size, (nuint)TypeInfo.Of<T>().Alignment).TryGet(out Span<byte> bytes, out _))
        {
            return memory;
        }

        return MemoryMarshal.CreateSpan(ref Unsafe.As<byte, T>(ref bytes[0]), length);
    }

    public static void OutOfMemory() => throw Panic("out of memory"u8);

    public static void CheckVersion(int* current, int expected)
    {
        if (*current != expected)
        {
            Defect.Illegal("collection modified during enumeration"u8);
        }
    }
}
