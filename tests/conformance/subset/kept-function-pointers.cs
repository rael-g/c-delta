static unsafe class Program
{
    static int Twice(int x) => x * 2;

    static int Main()
    {
        delegate*<int, int> f = &Twice;
        return f(21) == 42 ? 0 : 1;
    }
}
