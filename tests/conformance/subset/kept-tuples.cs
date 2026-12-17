static class Program
{
    static (int, int) Swap((int, int) pair) => (pair.Item2, pair.Item1);

    static (int Low, int High) Bounds() => (1, 9);

    static int Main()
    {
        var swapped = Swap((1, 2));
        if (swapped.Item1 != 2) return 1;
        var (low, high) = Bounds();
        if (low != 1 || high != 9) return 2;
        var named = Bounds();
        return named.High == 9 ? 0 : 3;
    }
}
