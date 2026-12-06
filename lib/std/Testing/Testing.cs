namespace Std;

/// <summary>Support for tests.</summary>
public static class Testing
{
    /// <summary>Returns the allocator of the running test; a block still live when the test ends fails it, and outside a test it panics.</summary>
    public static IAllocator Allocator()
    {
        if (!TestScope._active)
        {
            throw Panic("Testing.Allocator() outside a test"u8);
        }

        return Interface<IAllocator>.Of(ref TestScope._allocator);
    }
}
