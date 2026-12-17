struct Cells
{
    public int[] Items = new int[4];
}

struct Outer
{
    public Cells Inner;
    public readonly int[] Fixed = new int[2];

    public Outer()
    {
    }

    public void Write(Cells cells)
    {
        Fixed[0] = 1;
        Inner.Items[0] = 1;
    }
}

static class Program
{
    public static readonly Cells Shared = new();

    static void Write()
    {
        Shared.Items[0] = 1;
    }
}
