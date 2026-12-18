struct Cells
{
    public int[] Items = new int[4];

    public Cells()
    {
    }

    public readonly void Write()
    {
        Items[0] = 1;
        Items[1] += 2;
        Items[2]++;
        Take(ref Items[3]);
        Span<int> span = Items;
        ref int first = ref Items[0];
    }

    static void Take(ref int value)
    {
    }
}
