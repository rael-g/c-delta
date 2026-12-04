struct Meters
{
    public int Value;

    public static explicit operator int(Meters meters) => meters.Value * 2;
}

static class Program
{
    static int Main()
    {
        Meters? distance = new Meters { Value = 4 };
        int doubled = (int)distance;
        return doubled;
    }
}
