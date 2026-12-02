static class Program
{
    static int Main()
    {
        int runtime = 3;
        return Comptime(() => runtime + 1);
    }
}
