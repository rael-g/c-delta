using System;
using System.Diagnostics;

static unsafe class Program
{
    static int Main()
    {
        nuint* storage = stackalloc nuint[4];
        var frames = new Span<nuint>(storage, 4);
        return StackTrace.Capture(frames);
    }
}
