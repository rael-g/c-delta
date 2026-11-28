/// <summary>A point in the plane.</summary>
[Export]
public struct Point
{
    public int X;
    public int Y;
}

[Export("geo_mode")]
public enum Mode : byte
{
    Fast = 1,
    Slow = 2,
}

static class Geometry
{
    [Export("geo_limit")]
    public static int Limit = 4;

    /// <summary>The squared distance between two points.</summary>
    [Export("geo_distance2")]
    public static int Distance2(Point a, Point b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    [Export]
    public static int Clamp(int value, int low, int high) => value < low ? low : value > high ? high : value;

    static int Hidden(int value) => value * 2;

    [Export("geo_twice")]
    public static int Twice(int value) => Hidden(value);

    [Export("geo_scale")]
    public static Point Scale(Point point, Mode mode)
    {
        int factor = mode == Mode.Fast ? 2 : 1;
        return new Point { X = point.X * factor, Y = point.Y * factor };
    }
}
