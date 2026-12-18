struct Cells
{
    public int[] Items = new int[4];
}

static class Program
{
    static void Write(in Cells cells, ref readonly Cells other)
    {
        cells.Items[0] = 1;
        other.Items[0] = 1;
    }

    static void Local(ref Cells cells)
    {
        ref readonly Cells view = ref cells;
        view.Items[1] = 2;
    }
}
