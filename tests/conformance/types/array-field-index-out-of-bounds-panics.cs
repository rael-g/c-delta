struct Ring
{
    public int[] Items = new int[4];

    public Ring()
    {
    }
}

static class Program
{
    static int Main()
    {
        Ring ring = new();
        int at = 4;
        return ring.Items[at];
    }
}
