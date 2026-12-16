using Std;

enum ParseError { Empty, NotADigit }
enum ConfigError { Empty, NotADigit, TooLarge }

static class Program
{
    private const int Limit = 100;

    static Result<int, ParseError> Parse(string text)
    {
        if (text == "")
        {
            return ParseError.Empty;
        }

        if (!int.Parse(text).TryGet(out int value, out _))
        {
            return ParseError.NotADigit;
        }

        return value;
    }

    static Result<int, ConfigError> Port(string text)
    {
        int value = Parse(text).Try();
        if (value > Limit)
        {
            return ConfigError.TooLarge;
        }

        return value;
    }

    static Result<Span<byte>> Reserve(IAllocator allocator, string text)
    {
        Span<byte> block = allocator.Alloc(16, 8).Try();
        ErrDefer(() => allocator.Free(block));
        block[0] = (byte)Port(text).Try();
        return block;
    }

    static Result Main()
    {
        Console.WriteLine($"ok {Port("80").Catch(-1)}").Try();
        Console.WriteLine($"too large {Port("500").Catch(-1)}").Try();
        Console.WriteLine($"empty {Port("").Catch(-1)}").Try();

        if (!Port("x1").TryGet(out int port, out ConfigError error))
        {
            Console.WriteLine($"error {error}").Try();
        }

        IAllocator allocator = Heap.C();
        Span<byte> block = Reserve(allocator, "80").Try();
        Console.WriteLine($"reserved for port {block[0]}").Try();
        allocator.Free(block);
        Console.WriteLine($"rejected {Reserve(allocator, "500").IsError}").Try();
        return default;
    }
}
