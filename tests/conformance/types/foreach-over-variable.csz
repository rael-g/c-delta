struct Counter
{
    public int Calls;

    public Steps GetEnumerator()
    {
        Calls++;
        return new Steps { Left = Calls };
    }
}

struct Steps
{
    public int Left;

    public readonly int Current
    {
        get { return Left; }
    }

    public bool MoveNext()
    {
        Left--;
        return Left >= 0;
    }
}

static class Program
{
    static int Main()
    {
        var counter = new Counter();
        int total = 0;
        foreach (int step in counter) total += step;
        foreach (int step in counter) total += step;
        return counter.Calls * 10 + total;
    }
}
