namespace Std;

internal static class TestOwned
{
    public static Result Equal(IAllocator allocator, string expected, string actual)
    {
        Result same = Assert.Equal(expected, actual);
        allocator.Free(actual);
        return same;
    }
}
