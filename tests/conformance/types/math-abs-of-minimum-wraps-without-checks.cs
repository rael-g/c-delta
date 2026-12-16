static class Program
{
    static int Magnitude(int value)
    {
        return Math.Abs(value);
    }

    static int Main()
    {
        return Magnitude(int.MinValue) == int.MinValue ? 7 : 1;
    }
}
