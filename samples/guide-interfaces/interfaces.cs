using Std;

interface IShape
{
    int Area();
}

struct Square : IShape
{
    public int Side;

    public readonly int Area() => Side * Side;
}

struct Rect : IShape
{
    public int Width;
    public int Height;

    public readonly int Area() => Width * Height;
}

static class Program
{
    static int TotalArea(ReadOnlySpan<IShape> shapes)
    {
        int total = 0;
        foreach (IShape shape in shapes)
        {
            total += shape.Area();
        }

        return total;
    }

    static Result Main()
    {
        Square square = new() { Side = 3 };
        Rect rect = new() { Width = 2, Height = 5 };
        ReadOnlySpan<IShape> shapes = [Interface<IShape>.Of(ref square), Interface<IShape>.Of(ref rect)];
        Console.WriteLine($"mixed {TotalArea(shapes)}").Try();
        return default;
    }
}
