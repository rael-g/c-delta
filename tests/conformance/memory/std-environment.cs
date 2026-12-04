using CDelta;
using Std;
using System;

static class Program
{
    [DllImport("c")]
    private static extern unsafe int putenv(byte* assignment);

    static unsafe int Main()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        if (Environment.GetEnvironmentVariable(allocator, "CDELTA_UNSET_VARIABLE").Value.HasValue) return 1;
        _ = putenv("CDELTA_PROBE=value");
        string? found = Environment.GetEnvironmentVariable(allocator, "CDELTA_PROBE").Value;
        if (!found.HasValue || found.Value != "value") return 2;
        string held = found.Value;
        fixed (byte* start = held.Bytes)
        {
            allocator.Free(new Span<byte>(start, held.Bytes.Length));
        }

        return debug.LiveCount() == 0 ? 0 : 3;
    }
}
