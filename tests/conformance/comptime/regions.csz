static class Program
{
    static int Square(int value) => value * value;

    static int Scaled([Comptime] int factor, int value)
    {
        int offset = Comptime(() => Square(factor));
        return value + offset;
    }

    static unsafe int Sized<T>() where T : unmanaged => Comptime(() => sizeof(T) * 10);

    static int Main()
    {
        const int Base = 3;
        int first = Comptime(() => Square(Base));
        Comptime(() =>
        {
            int total = 0;
            for (int i = 0; i < 100; i++)
                total += i;
        });
        return first + Scaled(2, 1) + Sized<int>();
    }
}
