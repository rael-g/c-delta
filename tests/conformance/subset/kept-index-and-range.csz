static unsafe class Program
{
    static int Main()
    {
        int* storage = stackalloc int[4];
        Span<int> data = new Span<int>(storage, 4);
        data[0] = 1;
        data[3] = 4;
        if (data[^1] != 4) return 1;
        Span<int> middle = data[1..3];
        if (middle.Length != 2) return 2;
        Span<int> tail = data[2..];
        return tail.Length == 2 ? 0 : 3;
    }
}
