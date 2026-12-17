struct Point
{
    public int X;
    public int Y;
}

static class Program
{
    static int Main()
    {
        Point a = new() { X = 1, Y = 2 };
        var b = new Point { X = 3 };
        Point c = new();
        return a.X + a.Y + b.X + c.Y == 6 ? 0 : 1;
    }
}
