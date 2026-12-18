using System;
using Std;

static class Program
{
    static Result Run()
    {
        UInt128 big = ulong.MaxValue;
        big++;
        Int128 negative = -42;
        Console.WriteLine($"{big}");
        Console.WriteLine($"{big:x32}");
        Console.WriteLine($"{negative} {negative:X} {(UInt128)5:B8}");
        return default;
    }

    static int Main() => Run().IsError ? 1 : 0;
}
