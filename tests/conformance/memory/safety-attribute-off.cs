using CDelta;

static class Program
{
    [Safety(false)]
    static int Wrapped(int a, int b) => a + b;

    static int Main()
    {
        return Wrapped(int.MaxValue, 1) == int.MinValue ? 0 : 1;
    }
}
