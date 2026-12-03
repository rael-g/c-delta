using CDelta;

static class Program
{
    static int Main()
    {
        IAllocator allocator = Builtin.ComptimeAllocator;
        return allocator.Alloc(1, 1).IsError ? 1 : 0;
    }
}
