namespace Sample;

static class Program
{
    static void Inner(int x)
    {
        if (x > 0) throw Panic("boom"u8);
    }

    static void Outer(int x) => Inner(x);

    static int Main()
    {
        Outer(1);
        return 0;
    }
}
