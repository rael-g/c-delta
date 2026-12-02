static class Program
{
    static int Twice([Comptime] int value)
    {
        value = 4;
        return value;
    }

    static int Main()
    {
        return Twice(2);
    }
}
