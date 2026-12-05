using CDelta;
using Std;
using System;
using System.Text;

static class Program
{
    static unsafe int Main()
    {
        byte* storage = stackalloc byte[128];
        var fixedBuffer = new FixedBufferAllocator(new Span<byte>(storage, 128));
        IAllocator allocator = Interface<IAllocator>.Of(ref fixedBuffer);
        if (!"ação ɐ ß".ToUpper(allocator).TryGet(out string upper, out _))
        {
            return 1;
        }

        if (!"AÇÃO Ɐ".ToLower(allocator).TryGet(out string lower, out _))
        {
            return 2;
        }

        if (!Mem.Eql<byte>(upper, "AÇÃO Ɐ ß") || !Mem.Eql<byte>(lower, "ação ɐ"))
        {
            return 3;
        }

        if (!"Ωmega µ".EqualsIgnoreCase("ωMEGA Μ") || "a".EqualsIgnoreCase("ab") || "ab".EqualsIgnoreCase("a"))
        {
            return 4;
        }

        if ("ı".EqualsIgnoreCase("I") || "İ".EqualsIgnoreCase("i"))
        {
            return 5;
        }

        return 42;
    }
}
