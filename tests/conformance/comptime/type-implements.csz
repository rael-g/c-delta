using CDelta;
using System;

interface IShape
{
    int Sides();

    int Doubled() => Sides() * 2;
}

interface ISolid : IShape
{
    static abstract int Faces();
}

struct Square : IShape
{
    public int Sides() => 4;
}

struct Cube : ISolid
{
    public int Sides() => 12;

    public int Doubled() => 1;

    public static int Faces() => 6;
}

struct Plain
{
}

static class P
{
    delegate int Counter();

    delegate int Method(ref Square square);

    static bool Shaped<T>() => Comptime(() => TypeInfo.Of<T>().Implements(typeof(IShape)));

    static int Faces()
    {
        Counter faces = Comptime(() => TypeInfo.Of<Cube>().Implementation(typeof(ISolid))[0].As<Counter>());
        return faces();
    }

    static int Count() => Comptime(() => TypeInfo.Of<Cube>().Implementation(typeof(IShape)).Length);

    static int Defaulted()
    {
        Method doubled = Comptime(() => TypeInfo.Of<Square>().Implementation(typeof(IShape))[1].As<Method>());
        Square square = default;
        return doubled(ref square);
    }

    public static int Main()
    {
        if (!Shaped<Square>() || !Shaped<Cube>() || Shaped<Plain>() || Shaped<int>()) return 1;
        if (Faces() != 6) return 2;
        if (Count() != 2) return 3;
        if (Defaulted() != 8) return 4;
        return 0;
    }
}
