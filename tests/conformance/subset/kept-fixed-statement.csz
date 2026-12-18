static unsafe class Program
{
    static int Main()
    {
        int* storage = stackalloc int[2];
        Span<int> data = new Span<int>(storage, 2);
        data[0] = 5;
        fixed (int* p = data)
        {
            return *p == 5 ? 0 : 1;
        }
    }
}
