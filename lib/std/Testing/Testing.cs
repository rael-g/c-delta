namespace Std;

public static class Testing
{
    public static IAllocator Allocator()
    {
        if (!TestScope._active)
        {
            throw Panic("Testing.Allocator() outside a test"u8);
        }

        return Interface<IAllocator>.Of(ref TestScope._allocator);
    }
}
