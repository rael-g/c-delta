using Std;

[InlineArray(32)]
struct LabelBuffer
{
    public byte _e;
}

static class Program
{
    static Result<string> Label(Span<byte> buffer, string name, int level)
    {
        return string.Format(buffer, $"{name}-{level:D3}");
    }

    static Result Main()
    {
        LabelBuffer storage = default;
        Span<byte> buffer = storage;
        string label = Label(buffer, "boss", 7).Try();
        Console.WriteLine($"{label}").Try();

        string tooLong = "a-name-that-does-not-fit-in-thirty-two-bytes";
        Console.WriteLine($"too long fails: {Label(buffer, tooLong, 7).IsError}").Try();

        Span<int> levels = [3, 1, 4, 1, 5];
        Console.WriteLine($"{levels[0]} {levels[levels.Length - 1]}").Try();
        return default;
    }
}
