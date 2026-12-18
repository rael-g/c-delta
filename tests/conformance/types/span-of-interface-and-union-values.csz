interface IShape { int Area(); }
struct Square : IShape { public int Side; public int Area() => Side * Side; }
struct Rect : IShape { public int Width; public int Height; public int Area() => Width * Height; }

[Union]
interface Shape { }
struct Disc : Shape { public int Radius; }
struct Box : Shape { public int Width; }

static class Program
{
    static int Total(ReadOnlySpan<IShape> shapes)
    {
        int total = 0;
        foreach (IShape shape in shapes) total += shape.Area();
        return total;
    }

    static int Sum(ReadOnlySpan<Shape> shapes)
    {
        int total = 0;
        foreach (Shape shape in shapes) total += shape switch { Disc d => d.Radius, Box b => b.Width };
        return total;
    }

    static int Main()
    {
        Span<Square> squares = [new Square { Side = 3 }];
        Span<Rect> rects = [new Rect { Width = 2, Height = 5 }];
        ReadOnlySpan<IShape> mixed = [Interface<IShape>.Of(ref squares[0]), Interface<IShape>.Of(ref rects[0])];
        ReadOnlySpan<Shape> closed = [new Disc { Radius = 4 }, new Box { Width = 6 }];
        return Total(mixed) + Sum(closed) - 29;
    }
}
