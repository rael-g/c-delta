struct Ring
{
    public int[] Items = new int[4];
    public int Head;
}

static class Program
{
    static int Main()
    {
        Ring ring = new();
        ring.Items[1] = 5;
        ring.Items[3] = 7;
        int total = 0;
        for (int i = 0; i < ring.Items.Length; i++)
        {
            total += ring.Items[i];
        }

        return total + ring.Items.Length;
    }
}
