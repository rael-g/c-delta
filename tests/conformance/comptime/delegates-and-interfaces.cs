using System;
using CDelta;

interface IShape
{
    int Area();
}

struct Square : IShape
{
    public int Side;
    public int Area() => Side * Side;
}

[Union]
interface IMetric
{
    int Measure();
}

struct Meters : IMetric
{
    public int Value;
    public int Measure() => Value;
}

struct Feet : IMetric
{
    public int Value;
    public int Measure() => Value / 3;
}

static unsafe class Program
{
    public static readonly delegate*<int, int> Pointer = &Double;
    public static readonly delegate*<int, int> Chosen2 = PickPointer();
    public static readonly int Unions = Total();

    static delegate*<int, int> PickPointer() => &Negate;

    static int Total()
    {
        IMetric first = new Meters { Value = 4 };
        IMetric second = new Feet { Value = 9 };
        return first.Measure() + second.Measure() + PickPointer()(1);
    }

    public static readonly int Closures = ApplyBoth();
    public static readonly int Dynamic = Measure();
    public static readonly Func<int, int> Chosen = Pick(true);

    static int Double(int value) => value * 2;
    static int Negate(int value) => -value;

    static Func<int, int> Pick(bool twice) => twice ? Double : Negate;

    static int ApplyBoth()
    {
        Func<int, int> first = Pick(true);
        Func<int, int> second = value => value + 1;
        return first(10) + second(10);
    }

    static int Measure()
    {
        var square = new Square { Side = 5 };
        IShape shape = Interface<IShape>.Of(ref square);
        return shape.Area();
    }

    static int Main() => Closures != 31 ? 1 : Dynamic != 25 ? 2 : Chosen(21) != 42 ? 3 : Pointer(4) != 8 || Chosen2(4) != -4 ? 4 : Unions != 6 ? 5 : 42;
}
