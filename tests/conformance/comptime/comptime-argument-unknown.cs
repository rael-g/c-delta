static class Program
{
    static int Twice([Comptime] int value) => value * 2;

    static int Main()
    {
        int runtime = 3;
        return Twice(runtime);
    }
}
