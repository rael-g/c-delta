using CDelta;
using Std;
using System;

static class Program
{
    static unsafe int Main()
    {
        byte* storage = stackalloc byte[16];
        _ = string.Format(new Span<byte>(storage, 16), $"{1:Q}");
        return 0;
    }
}
