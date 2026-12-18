struct Cells
{
    public int[] Items = new int[4];
}

struct Outer
{
    public Cells Inner;
}

static class Program
{
    static void Write(in Outer outer)
    {
        outer.Inner.Items[2] = 3;
        Span<int> span = outer.Inner.Items;
    }
}
