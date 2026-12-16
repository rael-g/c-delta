using Std;

static class Services
{
    public static IAllocator Allocator;

    public static IAllocator Resolve() => Allocator;
}

static class Hidden
{
    public static Result<int> TotalLength(string text)
    {
        IAllocator allocator = Services.Resolve();
        string upper = text.ToUpper(allocator).Try();
        Defer(() => allocator.Free(upper));
        return upper.Bytes.Length;
    }
}

static class Explicit
{
    public static Result<int> TotalLength(IAllocator allocator, string text)
    {
        string upper = text.ToUpper(allocator).Try();
        Defer(() => allocator.Free(upper));
        return upper.Bytes.Length;
    }
}

static class Program
{
    static Result Main()
    {
        Services.Allocator = Heap.C();
        Console.WriteLine($"hidden {Hidden.TotalLength("abc").Try()}").Try();
        Console.WriteLine($"explicit {Explicit.TotalLength(Heap.C(), "abc").Try()}").Try();
        return default;
    }
}
