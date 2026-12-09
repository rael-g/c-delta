using CDelta;
using Std;
using System;

static class Program
{
#if OS_WINDOWS
    static unsafe int Echo(IAllocator heap)
    {
        ProcessStartInfo info = default;
        info.FileName = "cmd";
        info.RedirectStandardOutput = true;
        string* arguments = stackalloc string[3];
        arguments[0] = "/c";
        arguments[1] = "echo";
        arguments[2] = "fed";
        if (!Process.Start(heap, in info, new ReadOnlySpan<string>(arguments, 3)).TryGet(out Process child, out _)) return 1;
        Defer(() => child.Dispose());
        byte* buffer = stackalloc byte[3];
        if (child.StandardOutput.ReadExactly(new Span<byte>(buffer, 3)).IsError) return 2;
        if (!Mem.Eql<byte>(new ReadOnlySpan<byte>(buffer, 3), "fed"u8)) return 3;
        if (child.WaitForExit().IsError) return 4;
        if (child.ExitCode() != 0 || child.Id() <= 0) return 5;
        arguments[1] = "exit";
        arguments[2] = "4";
        info.RedirectStandardOutput = false;
        if (!Process.Start(heap, in info, new ReadOnlySpan<string>(arguments, 3)).TryGet(out Process failing, out _)) return 6;
        Defer(() => failing.Dispose());
        if (failing.WaitForExit().IsError) return 7;
        if (failing.ExitCode() != 4) return 8;
        info.FileName = "cdelta-no-such-program";
        if (Process.Start(heap, in info, default).TryGet(out _, out IoError error) || error != IoError.NotFound) return 9;
        return 0;
    }
#endif

    static int Main()
    {
#if OS_WINDOWS
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        int echoed = Echo(Interface<IAllocator>.Of(ref debug));
        if (echoed != 0) return echoed;
        int live = debug.LiveCount();
        debug.Dispose();
        return live == 0 ? 0 : 10;
#else
        return 0;
#endif
    }
}
