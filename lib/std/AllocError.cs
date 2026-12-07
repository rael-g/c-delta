namespace Std;

/// <summary>The error of an operation whose only failure is running out of memory.</summary>
public enum AllocError
{
    /// <summary>The allocator has no memory left to give.</summary>
    OutOfMemory,
}

static class AllocErrorTests
{
    [Test]
    static Result TheSetHasOutOfMemory()
    {
        Assert.Equal(0, (int)AllocError.OutOfMemory).Try();
        return Assert.Equal("OutOfMemory", Utf8.Trusted(Fail(AllocError.OutOfMemory).Name));
    }
}
