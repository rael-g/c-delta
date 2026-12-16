using Std;

[Union]
interface Shape
{
}

struct Square : Shape
{
    public int Side;
}

struct Rect : Shape
{
    public int Width;
    public int Height;
}

static class Program
{
    static int Area(Shape shape) => shape switch
    {
        Square square => square.Side * square.Side,
        Rect rect => rect.Width * rect.Height,
    };

    static Result Main()
    {
        ReadOnlySpan<Shape> shapes = [new Square { Side = 3 }, new Rect { Width = 2, Height = 5 }];
        int total = 0;
        foreach (Shape shape in shapes)
        {
            total += Area(shape);
        }

        Console.WriteLine($"union {total}").Try();
        return default;
    }
}
