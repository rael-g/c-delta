static class Program
{
    [ThreadStatic]
    public static int Counter;

    static int Main()
    {
        Counter = 5;
        Counter++;
        return Counter == 6 ? 0 : 1;
    }
}
