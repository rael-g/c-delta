using System;
using CDelta;

delegate void Plain(int value);

struct Enemy
{
    public static void Heal([Comptime] int value)
    {
    }
}

static class Program
{
    static int Main()
    {
        foreach (var method in TypeInfo.Of<Enemy>().Methods)
            method.As<Plain>()(1);
        return 0;
    }
}
