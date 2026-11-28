static unsafe class Program
{
    [Section(".cd.table")]
    public static readonly int Limit = 7;

    [Section(".cd.text")]
    static int Twice(int value) => value * 2;

    static int Main() => Twice(Limit) == 14 ? 0 : 1;
}
