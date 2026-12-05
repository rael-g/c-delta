using System;

static class Program
{
    class OnAttribute<T> : Attribute
    {
    }

    static int Main()
    {
        Comptime(() =>
        {
            Type open = typeof(OnAttribute<>);
        });
        return 0;
    }
}
