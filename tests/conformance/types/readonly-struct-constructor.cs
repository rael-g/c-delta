readonly struct Point
{
    public readonly int X;
    public readonly int Y;

    public Point(int x, int y)
    {
        X = x;
        Y = y;
    }

    public int Sum() => X + Y;
}

static class Program
{
    static int Main()
    {
        var point = new Point(20, 22);
        return point.Sum();
    }
}
