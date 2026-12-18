using Std;

struct Bump
{
    private Span<byte> _memory;
    private int _used;

    public Bump(Span<byte> memory)
    {
        _memory = memory;
        _used = 0;
    }

    public Result<Span<T>> Take<T>(int count) where T : unmanaged
    {
        int alignment = Unsafe.SizeOf<T>();
        int start = _used + Padding(_memory[_used..], alignment);
        int end = start + count * alignment;
        if (end > _memory.Length)
        {
            return Fail(AllocError.OutOfMemory);
        }

        _used = end;
        return View<T>(_memory[start..end]);
    }

    private static unsafe int Padding(Span<byte> from, int alignment)
    {
        fixed (byte* address = from)
        {
            nuint misalignment = (nuint)address % (nuint)alignment;
            return (int)(((nuint)alignment - misalignment) % (nuint)alignment);
        }
    }

    private static unsafe Span<T> View<T>(Span<byte> bytes) where T : unmanaged
    {
        fixed (byte* start = bytes)
        {
            return new Span<T>((T*)start, bytes.Length / sizeof(T));
        }
    }
}

static class Program
{
    static Result Main()
    {
        Span<byte> storage = new byte[64];
        Bump bump = new(storage);
        Span<int> numbers = bump.Take<int>(4).Try();
        Span<long> wide = bump.Take<long>(2).Try();
        numbers[0] = 7;
        wide[1] = 35;
        Console.WriteLine($"{numbers[0] + wide[1]}");
        Console.WriteLine($"full {bump.Take<long>(8).IsError}");
        return default;
    }
}
