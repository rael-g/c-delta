static class Program
{
    static uint Mix()
    {
        uint hash = 2166136261u;
        for (int i = 0; i < 64; i++)
        {
            unchecked
            {
                hash = (hash ^ (uint)i) * 16777619u;
            }
        }
        return hash;
    }

    static long Wide()
    {
        long value = 1;
        unchecked
        {
            for (int i = 0; i < 80; i++) value = value * 3 + i;
        }
        return value;
    }

    static int Signed()
    {
        int a = -17;
        int b = 5;
        return a / b * 1000 + a % b * 100 + (a >> 2) + (int)(unchecked((uint)a) >> 28);
    }

    static sbyte Narrow()
    {
        int big = 1000;
        return unchecked((sbyte)big);
    }

    static ulong Shifts()
    {
        ulong bits = 0x8000000000000001UL;
        return (bits >> 17) | (bits << 47);
    }

    static int Saturated()
    {
        double big = 1e30;
        float negative = -1e30f;
        double nan = 0.0 / 0.0;
        return unchecked((int)big / 4 + (int)negative / 8 + (int)nan);
    }

    static int Main() => 0;
}
