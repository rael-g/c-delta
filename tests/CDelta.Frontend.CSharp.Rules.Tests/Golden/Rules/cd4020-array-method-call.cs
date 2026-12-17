static class Tables
{
    public static readonly uint[] Table = Make();

    public static uint[] Make() => [1, 2];

    static uint[] Chain() => Make();

    static int Run() => Make().Length;
}

struct Holder
{
    public int Total = Tables.Make().Length;

    public Holder()
    {
    }
}
