readonly struct Cells
{
    public readonly int[] Items = new int[4];

    public Cells()
    {
    }

    public void Write()
    {
        Items[0] = 1;
    }
}

struct Holder
{
    public readonly Cells Held;

    public void Write(in Holder other)
    {
        other.Held.Items[0] = 1;
    }
}
