static class Program
{
    static int Total(int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
            total += i;
        return total;
    }

    static int Main()
    {
        Comptime(() =>
        {
            if (Total(10) != 40)
                CompileError("the total is wrong");
        });
        return 0;
    }
}
