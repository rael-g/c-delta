static unsafe class Program
{
    static int Main()
    {
        int* storage = stackalloc int[3];
        Span<int> list = new Span<int>(storage, 3);
        list[2] = 4;
        if (list is not [0, 0, 4]) return 1;
        if (list is not [_, .., 4]) return 2;
        return 0;
    }
}
