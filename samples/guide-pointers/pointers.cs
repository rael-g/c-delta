using Std;

struct Bump
{
    public Span<byte> _memory;
    public int _used;

    public Bump(Span<byte> memory)
    {
        _memory = memory;
        _used = 0;
    }

    public Result<Span<T>> Take<T>(int count) where T : unmanaged
    {
        int alignment = Unsafe.SizeOf<T>();
        int start = (_used + alignment - 1) / alignment * alignment;
        int end = start + count * alignment;
        if (end > _memory.Length)
        {
            return Fail(AllocError.OutOfMemory);
        }

        _used = end;
        return View<T>(_memory.Slice(start, end - start));
    }

    private static unsafe Span<T> View<T>(Span<byte> bytes) where T : unmanaged
    {
        fixed (byte* start = bytes)
        {
            return new Span<T>((T*)start, bytes.Length / sizeof(T));
        }
    }
}

[Align(8)]
[InlineArray(64)]
struct Storage
{
    public byte _e;
}

static class Program
{
    static Result Main()
    {
        Storage storage = default;
        Bump bump = new(storage);
        Span<int> numbers = bump.Take<int>(4).Try();
        Span<long> wide = bump.Take<long>(2).Try();
        numbers[0] = 7;
        wide[1] = 35;
        Console.WriteLine($"{numbers[0] + wide[1]}").Try();
        Console.WriteLine($"full {bump.Take<long>(8).IsError}").Try();
        return default;
    }
}
