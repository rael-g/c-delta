using CDelta;
using Std;

static unsafe class Program
{
    static int Check()
    {
        Span<byte> memory = Builtin.ComptimeAllocator.Alloc(4, 1).Value;
        Mem.Set(memory, 7);
        Mem.Copy(memory.Slice(0, 2), "ab"u8);
        int total = Mem.Eql(memory, "ab\u0007\u0007"u8) ? 40 : 0;
        total += Mem.Eql(memory.Slice(0, 2), "ac"u8) ? 0 : 2;
        return total;
    }

    public static readonly int Checked = Check();

    static int Main() => Checked == 42 && Check42() ? 42 : 1;

    static bool Check42()
    {
        byte* raw = stackalloc byte[3];
        var bytes = new Span<byte>(raw, 3);
        Mem.Set(bytes, 65);
        Mem.Copy(bytes.Slice(1, 2), "BC"u8);
        return Mem.Eql(bytes, "ABC"u8);
    }
}
