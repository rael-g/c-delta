using Std;

[Union]
interface IShape
{
}

struct Square : IShape
{
    public int Side;
}

struct Rect : IShape
{
    public int Width;
    public int Height;
}

static class Program
{
    static int Area(IShape shape) => shape switch
    {
        Square square => square.Side * square.Side,
        Rect rect => rect.Width * rect.Height,
    };

    static Result Main()
    {
        ReadOnlySpan<IShape> shapes = [new Square { Side = 3 }, new Rect { Width = 2, Height = 5 }];
        int total = 0;
        foreach (IShape shape in shapes)
        {
            total += Area(shape);
        }

        Console.WriteLine($"union {total}").Try();
        return default;
    }
}
