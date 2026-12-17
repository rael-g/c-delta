struct V
{
    public int X;

    public static V operator +(V a, V b) => new V { X = a.X + b.X };
    public static V operator -(V a) => new V { X = -a.X };
    public static bool operator <(V a, V b) => a.X < b.X;
    public static bool operator >(V a, V b) => a.X > b.X;
    public static V operator checked +(V a, V b) => new V { X = checked(a.X + b.X) };
}

static class Program
{
    static int Main()
    {
        var a = new V { X = 1 };
        var b = new V { X = 2 };
        if ((a + b).X != 3) return 1;
        if ((-a).X != -1) return 2;
        if (!(a < b) || a > b) return 4;
        return checked(a + b).X == 3 ? 0 : 5;
    }
}
