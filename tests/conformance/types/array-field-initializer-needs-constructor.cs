struct Counter
{
    public int Count = 1;
    public int[] Items = new int[4];
}

static class Program
{
    static int Main()
    {
        Counter counter = new();
        return counter.Count;
    }
}
