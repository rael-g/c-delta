struct Cells
{
    public int[] Items = new int[4];

    public Cells()
    {
    }

    public readonly int Read()
    {
        ReadOnlySpan<int> view = Items;
        int total = Items[0] + Items.Length + view[1];
        foreach (int item in Items)
        {
            total += item;
        }

        return total;
    }

    public void Write()
    {
        Items[0] = 1;
        Span<int> span = Items;
        span[1] = 2;
    }
}

static class Program
{
    static int Read(in Cells cells)
    {
        ReadOnlySpan<int> view = cells.Items;
        return cells.Items[1] + view[0];
    }

    static void Write(ref Cells cells)
    {
        cells.Items[0] = 5;
        Span<int> span = cells.Items;
    }

    static void Constructed()
    {
        Cells local = new();
        local.Items[0] = 1;
    }
}
