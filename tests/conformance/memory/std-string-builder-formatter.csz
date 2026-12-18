using CDelta;
using Std;
using System;

enum LabelError { Unreadable }

struct Label : IFormattable
{
    public Result Format(IWriter writer, ReadOnlySpan<byte> format) => Fail(LabelError.Unreadable);

    public static bool IsValidFormat(ReadOnlySpan<byte> format) => format.Length == 0;
}

static class Program
{
    static void Main()
    {
        var heap = new CAllocator();
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref heap));
        builder.Append($"{new Label()}");
    }
}
