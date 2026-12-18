struct Counter
{
    public int V;

    public void Add(int x) => V += x;

    public static void Raise(ref Counter counter, int x) => counter.V += x;
}

static class P
{
    static void Bump(ref Counter c, bool f) => c.Add(f ? 3 : 5);

    static int Main()
    {
        Counter c = default;
        Bump(ref c, true);
        c.Add(c.V > 0 ? 1 : 2);
        Counter.Raise(ref c, c.V > 0 ? 10 : 20);
        return c.V - 14;
    }
}
