using CDelta;
using Std;
using System;

static class Program
{
    static unsafe int Feed(IAllocator heap)
    {
        ProcessStartInfo info = default;
        info.FileName = "sh";
        info.WorkingDirectory = "/";
        info.RedirectStandardInput = true;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        string* arguments = stackalloc string[2];
        arguments[0] = "-c";
        arguments[1] = "cat; pwd; echo oops >&2; exit 4";
        if (!Process.Start(heap, in info, new ReadOnlySpan<string>(arguments, 2)).TryGet(out Process child, out _)) return 1;
        Defer(() => child.Dispose());
        if (child.StandardInput.Write("fed\n"u8).IsError) return 2;
        child.StandardInput.Dispose();
        child.StandardInput = default;
        byte* buffer = stackalloc byte[64];
        if (child.StandardOutput.ReadExactly(new Span<byte>(buffer, 6)).IsError) return 3;
        if (!Mem.Eql<byte>(new ReadOnlySpan<byte>(buffer, 6), "fed\n/\n"u8)) return 4;
        if (child.StandardError.ReadExactly(new Span<byte>(buffer, 5)).IsError) return 5;
        if (!Mem.Eql<byte>(new ReadOnlySpan<byte>(buffer, 5), "oops\n"u8)) return 6;
        if (child.WaitForExit().IsError || child.WaitForExit().IsError) return 7;
        return child.ExitCode() == 4 && child.Id() > 0 ? 0 : 8;
    }

    static unsafe int Fail(IAllocator heap)
    {
        ProcessStartInfo info = default;
        info.FileName = "cdelta-no-such-program";
        if (Process.Start(heap, in info, default).TryGet(out _, out IoError error) || error != IoError.NotFound) return 9;
        info.FileName = "sleep";
        string* arguments = stackalloc string[1];
        arguments[0] = "30";
        if (!Process.Start(heap, in info, new ReadOnlySpan<string>(arguments, 1)).TryGet(out Process sleeper, out _)) return 10;
        Defer(() => sleeper.Dispose());
        if (sleeper.Kill().IsError || sleeper.WaitForExit().IsError) return 11;
        return sleeper.ExitCode() == 137 ? 0 : 12;
    }

    static int Main()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator heap = Interface<IAllocator>.Of(ref debug);
        int fed = Feed(heap);
        if (fed != 0) return fed;
        int failed = Fail(heap);
        if (failed != 0) return failed;
        int live = debug.LiveCount();
        debug.Dispose();
        return live == 0 ? 0 : 13;
    }
}
