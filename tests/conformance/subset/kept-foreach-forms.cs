struct Counter
{
    public int Index;
    public int Limit;

    public int Current => Index;

    public bool MoveNext()
    {
        Index++;
        return Index <= Limit;
    }

    public Counter GetEnumerator() => this;
}

static class Program
{
    public static readonly int[] Table = [1, 2, 3];

    static int Main()
    {
        int total = 0;
        foreach (int i in 0..4) total += i;
        foreach (int t in Table) total += t;
        ReadOnlySpan<int> span = Table;
        foreach (int s in span) total += s;
        foreach (int c in new Counter { Limit = 3 }) total += c;
        return total == 24 ? 0 : 1;
    }
}
