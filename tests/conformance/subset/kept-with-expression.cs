struct Point
{
    public int X;
    public int Y;
}

static class Program
{
    static int Main()
    {
        var a = new Point { X = 1, Y = 2 };
        var b = a with { Y = 5 };
        return a.Y == 2 && b.X == 1 && b.Y == 5 ? 0 : 1;
    }
}
