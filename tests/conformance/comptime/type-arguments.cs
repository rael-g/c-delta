using CDelta;

struct Pair<TFirst, TSecond>
    where TFirst : unmanaged
    where TSecond : unmanaged
{
    public TFirst First;
    public TSecond Second;
}

static class Program
{
    public static readonly int Sizes = SumArguments<Pair<byte, long>>();
    public static readonly int Count = TypeInfo.Of<int>().TypeArguments.Length;
    public static readonly int Letters = TypeInfo.Of<Pair<int, int>>().Name.Length;

    static int SumArguments<T>()
    {
        int total = 0;
        foreach (var argument in TypeInfo.Of<T>().TypeArguments)
            total += argument.Size;
        return total;
    }

    static int AtRunTime() => SumArguments<Pair<short, int>>();

    static int Main() => Sizes != 9 ? 1 : Count != 0 ? 2 : Letters != 4 ? 3 : AtRunTime() != 6 ? 4 : 42;
}
