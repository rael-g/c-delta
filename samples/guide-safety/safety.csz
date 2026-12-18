using Std;

static class Squares
{
    public static Result<List<int>> Build(IAllocator allocator, int count)
    {
        List<int> squares = new(allocator);
        ErrDefer(() => squares.Dispose());
        squares.TryEnsureCapacity(count).Try();
        for (int i = 0; i < count; i++)
        {
            squares.AddWithinCapacity(i * i).Try();
        }

        return squares;
    }
}

static class SquaresTests
{
    [Test]
    static Result BuildsTheSquares()
    {
        using List<int> squares = Squares.Build(Testing.Allocator(), 5).Try();
        return Assert.Equal(16, squares[4]);
    }

    [Test]
    static Result SurvivesEveryAllocationFailure()
    {
        return Testing.CheckAllocationFailures(Work);
    }

    static Result Work(IAllocator allocator)
    {
        using List<int> squares = Squares.Build(allocator, 5).Try();
        return default;
    }

    [Test(Panics = "double free")]
    static void FreeingTwiceIsFound()
    {
        Span<byte> block = Testing.Allocator().Alloc(16, 8).Value;
        Testing.Allocator().Free(block);
        Testing.Allocator().Free(block);
    }

    [Test(Panics = "use after free")]
    static void WritingAfterFreeIsFound()
    {
        Span<byte> block = Testing.Allocator().Alloc(16, 8).Value;
        Testing.Allocator().Free(block);
        block[0] = 1;
    }
}
