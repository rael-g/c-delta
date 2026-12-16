using Std;

static class OneByOne
{
    public static Result<int> TotalLength(IAllocator allocator, ReadOnlySpan<string> words)
    {
        int total = 0;
        foreach (string word in words)
        {
            string upper = word.ToUpper(allocator).Try();
            total += upper.Bytes.Length;
            allocator.Free(upper);
        }

        return total;
    }
}

static class Phase
{
    public static Result<int> TotalLength(IAllocator allocator, ReadOnlySpan<string> words)
    {
        using IArena memory = Heap.Arena(allocator);
        int total = 0;
        foreach (string word in words)
        {
            total += word.ToUpper(memory).Try().Bytes.Length;
        }

        return total;
    }
}

static class Program
{
    static Result Main()
    {
        ReadOnlySpan<string> words = ["one", "three", "five"];
        Console.WriteLine($"one by one {OneByOne.TotalLength(Heap.C(), words).Try()}").Try();
        Console.WriteLine($"one phase {Phase.TotalLength(Heap.C(), words).Try()}").Try();
        return default;
    }
}
