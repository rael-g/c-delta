using System;
using System.Runtime.CompilerServices;

[InterpolatedStringHandler]
struct Sum
{
    public int Total;

    public Sum(int literalLength, int formattedCount)
    {
        Total = literalLength * 100 + formattedCount * 10;
    }

    public bool AppendLiteral(string value)
    {
        Total += value.Bytes.Length;
        return true;
    }

    public bool AppendFormatted<T>(T value)
    {
        Total++;
        return true;
    }

    public bool AppendFormatted<T>(T value, [Comptime] ReadOnlySpan<byte> format)
    {
        Total += format.Length;
        return true;
    }
}

static class Program
{
    static int Take(ref Sum handler) => handler.Total;

    static int Main()
    {
        int x = 3;
        return Take($"ab{x}c{x:X2}") % 256;
    }
}
