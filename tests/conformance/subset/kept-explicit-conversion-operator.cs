struct Meters
{
    public int Value;

    public static explicit operator int(Meters m) => m.Value;
}

static class Program
{
    static int Main()
    {
        var m = new Meters { Value = 7 };
        return (int)m == 7 ? 0 : 1;
    }
}
