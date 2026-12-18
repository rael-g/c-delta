struct Three
{
    public int[] Items = new int[3];
}

static class Program
{
    static int Main()
    {
        int total = 0;
        foreach (int i in 0..4)
        {
            total += i;
        }

        Three three = default;
        three.Items[0] = 4;
        three.Items[2] = 1;
        foreach (int value in three.Items)
        {
            total += value;
        }

        return total;
    }
}
