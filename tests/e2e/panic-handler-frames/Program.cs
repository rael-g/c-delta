using System;
using System.Runtime.InteropServices;
using Std;

namespace Sample;

static class Program
{
    [DllImport("c")]
    static extern void exit(int code);

    [PanicHandler]
    static void OnPanic(ReadOnlySpan<byte> message, ReadOnlySpan<byte> file, int line, ReadOnlySpan<nuint> returnAddresses)
    {
        for (var i = 0; i < returnAddresses.Length; i++)
        {
            Debug.Print($"  #{i} +0x{returnAddresses[i]:x}\n");
        }

        Debug.Print($"frames {returnAddresses.Length > 2}\n");
        exit(3);
        throw Unreachable();
    }

    static void Inner(int x)
    {
        if (x > 0) throw Panic("boom"u8);
    }

    static int Main()
    {
        Inner(1);
        return 0;
    }
}
