namespace Std;

internal static unsafe class TestScope
{
    public static DebugAllocator _allocator;
    public static bool _active;

    public static void Begin()
    {
        _allocator = DebugAllocator.Pages();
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
