struct Cells
{
    public int[] Items = new int[4];

    public Cells()
    {
    }

    public void Reset(in Cells other)
    {
        Items = other.Items;
        Items ??= other.Items;
        Items[0] = 1;
    }

    static void Take<T>(ref T value)
    {
    }

    static void Use(Cells cells)
    {
        cells.Items = default;
        Take(ref cells.Items);
    }
}
