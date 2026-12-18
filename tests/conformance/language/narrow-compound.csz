static class Program
{
    static int Run()
    {
        byte small = 200;
        small += 55;
        sbyte negative = -100;
        negative -= 28;
        short half = -3;
        half *= 5;
        ushort wide = 1;
        wide <<= 17;
        wide |= 9;
        unchecked
        {
            small += 5;
            negative -= 1;
        }

        return small == 4 && negative == 127 && wide == 9 && half == -15 ? 21 : 1;
    }

    public static readonly int Folded = Run();

    static int Main() => Folded + Run();
}
