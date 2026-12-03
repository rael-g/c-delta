static class Program
{
    static double Series()
    {
        double sum = 0;
        for (int i = 1; i < 200; i++) sum += 1.0 / (i * (double)i);
        return sum;
    }

    static float Single()
    {
        float value = 1;
        for (int i = 0; i < 40; i++) value = value * 1.1f + 0.3f;
        return value;
    }

    static double Mixed()
    {
        float third = 1f / 3f;
        double widened = third;
        return widened * 3 - 1;
    }

    static float Infinite() => 1f / 0f;

    static long Truncated()
    {
        double value = -1234567.875;
        return (long)value;
    }

    static double FromLarge()
    {
        ulong large = ulong.MaxValue - 1024;
        return large;
    }

    static int Main() => 0;
}
