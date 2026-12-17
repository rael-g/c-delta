struct Pair
{
    public int A;
    public int B;
}

static unsafe class Program
{
    static int Main()
    {
        int size = sizeof(Pair);
        int wide = sizeof(long);
        string name = nameof(Pair.A);
        Pair zero = default(Pair);
        zero.A = 1;
        if (size != 8 || wide != 8) return 1;
        if (name.Bytes.Length != 1) return 2;
        return default(Pair).B == 0 && zero.A == 1 ? 0 : 3;
    }
}
