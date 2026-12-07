using System;
using System.Diagnostics;

static unsafe class Program
{
    static int Inner(Span<nuint> frames) => StackTrace.Capture(frames);

    static int Main()
    {
        nuint* storage = stackalloc nuint[4];
        var frames = new Span<nuint>(storage, 4);
        int whole = Inner(frames);
        int limited = StackTrace.Capture(frames.Slice(0, 1));
        if (whole < 2 || whole > 4 || limited != 1 || frames[0] == 0)
        {
            return 1;
        }

        return 0;
    }
}
