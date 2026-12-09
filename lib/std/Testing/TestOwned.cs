namespace Std;

internal static class TestOwned
{
    public static Result Equal(IAllocator allocator, string expected, Result<string, AllocError> actual)
    {
        string text = Assert.Ok(actual).Try();
        Result same = Assert.Equal(expected, text);
        allocator.Free(text);
        return same;
    }
}
