using CDelta;
using Std;
using System;

[Import("flexible.h", IncludeDirs = ["headers"], Only = ["packet"])]
static unsafe partial class F { }

static unsafe class Program
{
    static int Main()
    {
        F.packet packet = default;
        return CInterop.Flexible<F.packet, long>(&packet, 0).Length;
    }
}
