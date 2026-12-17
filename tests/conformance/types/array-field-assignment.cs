struct Ring
{
    public int[] Items = new int[4];

    public Ring()
    {
    }

    public void Reset(in Ring other)
    {
        Items = other.Items;
    }
}

static class Program
{
    static void Fill<T>(ref T item)
    {
    }

    static void Main()
    {
        Ring ring = new();
        ring.Items = default;
        Fill(ref ring.Items);
    }
}
