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
        Shape first = new Square { Side = 3 };
        Shape second = new Rect { Width = 2, Height = 5 };
        Console.WriteLine($"union {Area(first)} {Area(second)}").Try();
        return default;
    }
}
