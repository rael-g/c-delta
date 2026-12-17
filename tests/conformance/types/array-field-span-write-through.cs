struct Ring
{
    public int[] Items = new int[4];
    public int Head;

    public Ring()
    {
    }

    public int Sum()
    {
        int total = 0;
        foreach (int item in Items)
        {
            total += item;
        }

        return total;
    }

    public readonly int First() => ReadOnlyFirst(Items);

    static int ReadOnlyFirst(ReadOnlySpan<int> items) => items[0];
}

static class Program
{
    static void Fill(Span<int> items)
    {
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = i + 1;
        }
    }

    static int Main()
    {
        Ring ring = new();
        Fill(ring.Items);
        Span<int> tail = ring.Items;
        tail = tail.Slice(2);
        tail[0] = 30;
        ReadOnlySpan<int> view = ring.Items;
        int sum = ring.Sum();
        return sum == 1 + 2 + 30 + 4 && view[2] == 30 && ring.First() == 1 && tail.Length == 2 ? 42 : 1;
    }
}
