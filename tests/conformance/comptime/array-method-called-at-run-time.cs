static class Tables
{
    public static readonly uint[] Table = Make();

    public static uint[] Make()
    {
        var table = new uint[4];
        table[1] = 7;
        return table;
    }

    public static uint[] Again() => Make();
}

struct Holder
{
    public int Total = Tables.Make().Length;

    public Holder()
    {
    }
}

static class Program
{
    static int Main()
    {
        Span<uint> values = Tables.Make();
        var copy = Tables.Again();
        return values.Length;
    }
}
