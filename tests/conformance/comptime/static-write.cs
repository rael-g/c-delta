static class Program
{
    public static int Counter;
    public static readonly int Value = Next();

    static int Next()
    {
        Counter = Counter + 1;
        return Counter;
    }

    static int Main() => Value;
}
