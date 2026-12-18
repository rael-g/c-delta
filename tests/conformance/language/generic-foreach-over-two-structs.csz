interface IShape { int Area(); }
struct Square : IShape { public int Side; public int Area() => Side * Side; }
struct Rect : IShape { public int Width; public int Height; public int Area() => Width * Height; }

static class Program
{
    static int Total<T>(ReadOnlySpan<T> shapes) where T : IShape
    {
        int total = 0;
        foreach (T shape in shapes) total += shape.Area();
        return total;
    }

    static int Main()
    {
        ReadOnlySpan<Square> squares = [new Square { Side = 2 }];
        ReadOnlySpan<Rect> rects = [new Rect { Width = 2, Height = 5 }];
        return Total(squares) + Total(rects) - 14;
    }
}
