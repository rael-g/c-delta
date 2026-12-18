using CDelta;

struct Names
{
    IAllocator _allocator;
}

static class Use
{
    static void Run(Names names)
    {
        _ = names._allocator.Alloc(1, 1);
    }
}
