using System;
using CDelta;

static class Program
{
    public struct Bag
    {
        public IAllocator Allocator;
        public Span<byte> Items;
    }

    static Bag Collect()
    {
        IAllocator allocator = Builtin.ComptimeAllocator;
        var bag = new Bag();
        bag.Allocator = allocator;
        if (allocator.Alloc(2, 1).TryGet(out var memory, out _))
        {
            memory[0] = 30;
            memory[1] = 7;
            bag.Items = memory;
        }

        return bag;
    }

    public static readonly Bag Kept = Collect();

    static int Main()
    {
        Kept.Items[0] = (byte)(Kept.Items[0] + 1);
        int total = Kept.Items[0] + Kept.Items[1];
        if (Kept.Allocator.Alloc(1, 1).IsError) total += 1;
        if (!Kept.Allocator.Resize(Kept.Items, 2, 1).IsError) total += 1;
        if (Kept.Allocator.Resize(Kept.Items, 4, 1).IsError) total += 1;
        Kept.Allocator.Free(Kept.Items);
        return total + 1;
    }
}
