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
    static int TotalArea<T>(ReadOnlySpan<T> shapes) where T : IShape
    {
        int total = 0;
        foreach (T shape in shapes)
        {
            total += shape.Area();
        }

        return total;
    }

    static Result Main()
    {
        ReadOnlySpan<Square> squares = [new Square { Side = 2 }, new Square { Side = 3 }];
        ReadOnlySpan<Rect> rects = [new Rect { Width = 2, Height = 5 }];
        Console.WriteLine($"squares {TotalArea(squares)}").Try();
        Console.WriteLine($"rects {TotalArea(rects)}").Try();
        return default;
    }
}
