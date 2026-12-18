static class Program
{
    static int Sum(params ReadOnlySpan<int> values)
    {
        int total = 0;
        foreach (int v in values) total += v;
        return total;
    }

    static int Main() => Sum(1, 2, 3) == 6 && Sum() == 0 ? 0 : 1;
}
