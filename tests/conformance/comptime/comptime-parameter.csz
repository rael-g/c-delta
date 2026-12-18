static class Program
{
    static uint Rotate([Comptime] int bits, uint value) => (value << bits) | (value >> (32 - bits));

    static int Pick([Comptime] int which, int value)
    {
        if (which == 0)
            return value + 1;
        return value * 2;
    }

    static int Sum([Comptime] int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
            total += i;
        return total + Pick(count - 4, 1);
    }

    static int Main()
    {
        uint rotated = Rotate(4, 0x10000001u);
        return (int)rotated + Pick(0, 5) + Pick(1, 5) + Sum(4);
    }
}
