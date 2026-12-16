using Std;

interface IShape
{
    int Area();
}

struct Square : IShape
{
    public int Side;

    public int Area() => Side * Side;
}

struct Rect : IShape
{
    public int Width;
    public int Height;

    public int Area() => Width * Height;
}

static class Program
{
    static int Describe(IShape first, IShape second)
    {
        return first.Area() * 100 + second.Area();
    }

    static Result Main()
    {
        Square square = new() { Side = 3 };
        Rect rect = new() { Width = 2, Height = 5 };
        IShape first = Interface<IShape>.Of(ref square);
        IShape second = Interface<IShape>.Of(ref rect);
        Console.WriteLine($"mixed {Describe(first, second)} {Describe(second, first)}").Try();
        return default;
    }
}
