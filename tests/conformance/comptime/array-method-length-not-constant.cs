static class Tables
{
    public static readonly int[] Table = Make(true);

    static int[] Make(bool wide)
    {
        if (wide)
        {
            return new int[8];
        }

        return new int[4];
    }
}

static class Program
{
    static int Main()
    {
        return Tables.Table.Length;
    }
}
