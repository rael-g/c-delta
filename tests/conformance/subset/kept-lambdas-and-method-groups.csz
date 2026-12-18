static class Program
{
    static int Inc(int x) => x + 1;

    static int Apply(Func<int, int> f, int v) => f(v);

    static int Main()
    {
        int k = 10;
        if (Apply(x => x + k, 1) != 11) return 1;
        if (Apply(Inc, 1) != 2) return 2;
        Func<int, int> anon = delegate (int x) { return x * 2; };
        return anon(4) == 8 ? 0 : 3;
    }
}
