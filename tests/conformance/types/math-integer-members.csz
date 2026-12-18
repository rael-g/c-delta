static class Program
{
    static int Main()
    {
        int failed = 0;
        if (Math.Abs(-5) != 5) failed |= 1;
        if (Math.Abs((sbyte)-7) != 7) failed |= 1;
        if (Math.Abs(-9L) != 9L) failed |= 1;
        if (Math.Min(3, -4) != -4) failed |= 2;
        if (Math.Max(3, -4) != 3) failed |= 2;
        if (Math.Min((byte)200, (byte)100) != 100) failed |= 2;
        if (Math.Max(5UL, 9UL) != 9UL) failed |= 2;
        if (Math.Clamp(15, 0, 10) != 10) failed |= 4;
        if (Math.Clamp(-15, 0, 10) != 0) failed |= 4;
        if (Math.Clamp(5, 0, 10) != 5) failed |= 4;
        if (Math.Clamp(7u, 7u, 7u) != 7u) failed |= 4;
        if (Math.Sign(-12) != -1) failed |= 8;
        if (Math.Sign(0) != 0) failed |= 8;
        if (Math.Sign(99L) != 1) failed |= 8;
        return failed;
    }
}
