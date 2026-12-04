using CDelta;
using Std;

static unsafe class Program
{
    static int Main()
    {
        var c = new CAllocator();
        IAllocator allocator = Interface<IAllocator>.Of(ref c);
        string name = "hello";
        if (!name.ToCString(allocator).TryGet(out CString copy, out _)) return 1;
        ReadOnlySpan<byte> bytes = copy.AsSpan();
        int total = bytes.Length + (Mem.Eql(bytes, "hello"u8) ? 1 : 0);
        copy.Free(allocator);
        CInterop.Errno() = 30;
        total += CInterop.Errno();
        Debug.Assert(total == 36);
        return total;
    }
}
