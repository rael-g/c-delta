using System;
using System.Diagnostics;
using Std;

namespace Sample;

static unsafe class Program
{
    const int Capacity = 8;

    static void Inner()
    {
        nuint* storage = stackalloc nuint[Capacity];
        var frames = new Span<nuint>(storage, Capacity);
        int count = StackTrace.Capture(frames);
        Std.Debug.Print($"stack {StackTrace.BuildId():x32}:\n");
        for (var i = 0; i < count; i++)
        {
            Std.Debug.Print($"  #{i} +0x{frames[i]:x}\n");
        }
    }

    static int Main()
    {
        Inner();
        return 0;
    }
}
