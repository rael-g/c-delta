using System;
using CDelta;

static class Program
{
    static int Read()
    {
        IAllocator allocator = Builtin.ComptimeAllocator;
        Span<byte> memory = allocator.Alloc(1, 1).Value;
        memory[0] = 1;
        allocator.Free(memory);
        return memory[0];
    }

    public static readonly int Value = Read();

    static int Main() => Value;
}
