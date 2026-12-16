using Std;

static unsafe class Program
{
    static int Main()
    {
        IAllocator allocator = Heap.C();
        List<int> list = new(allocator);
        Span<int> span = Mem.AllocSpan<int>(allocator, 4);
        string joined = Path.Combine(allocator, "a", "b");
        string upper = "a".ToUpper(allocator);
        int capacity = list.EnsureCapacity(8);
        Span<int> copy = Mem.Dupe<int>(allocator, span);
        int* one = Mem.Create<int>(allocator);
        CString text = "a".ToCString(allocator);
        string formatted = string.Format(allocator, $"{capacity}");
        string both = string.Concat(allocator, joined, upper);
        string? home = Environment.GetEnvironmentVariable(allocator, "HOME");
        return copy.Length + *one + text.AsSpan().Length + formatted.Bytes.Length + both.Bytes.Length + (home.HasValue ? 1 : 0);
    }
}
