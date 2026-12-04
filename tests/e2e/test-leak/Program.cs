using CDelta;
using Std;

namespace Sample;

public static class Allocations
{
    private const nuint Bytes = 16;

    [Test]
    public static Result Frees()
    {
        IAllocator allocator = Testing.Allocator();
        var memory = allocator.Alloc(Bytes, 1).Try();
        allocator.Free(memory);
        return default;
    }

    [Test]
    public static Result Leaks()
    {
        IAllocator allocator = Testing.Allocator();
        _ = allocator.Alloc(Bytes, 1).Try();
        _ = allocator.Alloc(Bytes, 1).Try();
        return default;
    }

    [Test]
    public static void LeaksWithoutResult()
    {
        _ = Testing.Allocator().Alloc(Bytes, 1);
    }

    [Test]
    public static Result LeaksAndFails()
    {
        _ = Testing.Allocator().Alloc(Bytes, 1);
        return Assert.True(false);
    }

    [Test]
    public static void StartsClean()
    {
        _ = Frees();
    }
}
