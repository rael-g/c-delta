namespace Std;

internal static unsafe class TestScope
{
    public static CAllocator _backing;
    public static DebugAllocator _allocator;
    public static bool _active;

    public static void Begin()
    {
        _backing = new CAllocator();
        _allocator = new DebugAllocator(Interface<IAllocator>.Of(ref _backing));
        _active = true;
    }

    public static nuint End()
    {
        nuint blocks = (nuint)_allocator.CheckLeaks();
        _allocator.Dispose();
        _active = false;
        return blocks;
    }
}
