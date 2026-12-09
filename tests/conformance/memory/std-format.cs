using CDelta;
using Std;
using System;

enum Color { Red, Green, Blue = 9 }

struct Point
{
    public int X;
    public long Y;
    public int _hidden;
}

struct Empty
{
}

struct Meters : Std.IFormattable
{
    public int Value;

    public Result Format(IWriter writer, ReadOnlySpan<byte> format) => Fmt.Write(writer, $"{Value}m");

    public static bool IsValidFormat(ReadOnlySpan<byte> format) => format.Length == 0;
}

static class Program
{
    static unsafe int Main()
    {
        byte* storage = stackalloc byte[256];
        var buffer = new Span<byte>(storage, 256);
        if (!Is(string.Format(buffer, $"{-42} {255:X} {255:x4} {5:B} {-7:D3} {(sbyte)-1:X}"), "-42 FF 00ff 101 -007 FF")) return 1;
        if (!Is(string.Format(buffer, $"{long.MinValue} {ulong.MaxValue}"), "-9223372036854775808 18446744073709551615")) return 2;
        if (!Is(string.Format(buffer, $"{true} {false} {"text"} {Color.Green} {Color.Blue:D} {(Color)4}"), "True False text Green 9 4")) return 3;
        if (!Is(string.Format(buffer, $"{new Point { X = 1, Y = -2 }} {new Empty()}"), "Point { X = 1, Y = -2 } Empty { }")) return 4;
        if (!Is(string.Format(buffer, $"{new Meters { Value = 3 }}|{new Meters { Value = 3 },4}|{7,-3}|{"é",3}|"), "3m|  3m|7  |  é|")) return 5;
        int* numbers = stackalloc int[2];
        numbers[0] = 1;
        numbers[1] = 2;
        if (!Is(string.Format(buffer, $"{new ReadOnlySpan<int>(numbers, 2)} {new ReadOnlySpan<int>(numbers, 0)}"), "[1, 2] []")) return 6;
        var small = new Span<byte>(storage, 3);
        if (!string.Format(small, $"{12345}").IsError) return 7;
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        if (!string.Format(allocator, $"{"a long piece of text that outgrows the first allocation"}{1}").TryGet(out string made, out _)) return 8;
        if (made.Bytes.Length != 56) return 9;
        allocator.Free(made);
        if (debug.LiveCount() != 0) return 10;
        debug.Dispose();
        if (Console.WriteLine($"{Color.Red} {1 + 1}").IsError) return 11;
        File output = Console.OpenStandardOutput();
        if (Fmt.Write(Interface<IWriter>.Of(ref output), $"{3}\n").IsError) return 12;
        return 0;
    }

    static bool Is(Result<string> made, string expected) => made.TryGet(out string text, out _) && text == expected;
}
