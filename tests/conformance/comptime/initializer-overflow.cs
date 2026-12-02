static class Program
{
    public static int Value = Grow(int.MaxValue);

    static int Grow(int value) => checked(value + 1);

    static int Main()
    {
        return Value;
    }
}
