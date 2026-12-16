using Std;

static class LeakTests
{
    [Test]
    static Result ForgetsToFree()
    {
        Span<byte> block = Testing.Allocator().Alloc(16, 8).Try();
        block[0] = 1;
        return default;
    }
}
