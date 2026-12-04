using System.Numerics;

struct Saturating : IAdditionOperators<Saturating, Saturating, Saturating>
{
    public byte Value;
    public bool Strict;

    public static Saturating operator +(Saturating a, Saturating b) => new Saturating { Value = unchecked((byte)(a.Value + b.Value)) };

    public static Saturating operator checked +(Saturating a, Saturating b) => new Saturating { Value = a.Value, Strict = true };
}

struct Meters : IAdditionOperators<Meters, Meters, Meters>
{
    public int Value;

    public static Meters operator +(Meters a, Meters b) => new Meters { Value = a.Value + b.Value };
}

static class P
{
    static T Wrapping<T>(T a, T b) where T : IAdditionOperators<T, T, T> => unchecked(a + b);

    static T Trapping<T>(T a, T b) where T : IAdditionOperators<T, T, T> => checked(a + b);

    static T Product<T>(T a, T b) where T : INumber<T> => unchecked(a * b - a);

    public static int Main()
    {
        if (Wrapping(int.MaxValue, 1) != int.MinValue) return 1;
        if (Trapping(20, 22) != 42) return 2;
        if (Product(65536, 65536) != -65536) return 3;
        Saturating a = new Saturating { Value = 3 };
        if (!Trapping(a, a).Strict || Wrapping(a, a).Value != 6) return 4;
        Meters m = new Meters { Value = 2 };
        if (Trapping(m, m).Value != 4) return 5;
        Meters total = m;
        total += m;
        if (total.Value != 4) return 6;
        _ = Trapping(int.MaxValue, 1);
        return 7;
    }
}
