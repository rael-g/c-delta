static class Program
{
    static int Main()
    {
        int failed = 0;
        double nan = double.NaN;
        double negativeZero = -0.0;
        if (Math.Abs(-2.5) != 2.5) failed |= 1;
        if (!double.IsNegative(negativeZero)) failed |= 1;
        if (double.IsNegative(Math.Abs(negativeZero))) failed |= 1;
        if (Math.Abs(-1.5f) != 1.5f) failed |= 1;
        if (Math.Min(1.0, 2.0) != 1.0 || Math.Max(1.0, 2.0) != 2.0) failed |= 2;
        if (!double.IsNaN(Math.Min(1.0, nan)) || !double.IsNaN(Math.Min(nan, 1.0))) failed |= 4;
        if (!double.IsNaN(Math.Max(1.0, nan)) || !double.IsNaN(Math.Max(nan, 1.0))) failed |= 4;
        if (!double.IsNegative(Math.Min(0.0, negativeZero)) || !double.IsNegative(Math.Min(negativeZero, 0.0))) failed |= 8;
        if (double.IsNegative(Math.Max(0.0, negativeZero)) || double.IsNegative(Math.Max(negativeZero, 0.0))) failed |= 8;
        if (Math.Clamp(2.5, 0.0, 1.0) != 1.0 || Math.Clamp(-2.5, 0.0, 1.0) != 0.0) failed |= 16;
        if (!double.IsNaN(Math.Clamp(nan, 0.0, 1.0))) failed |= 16;
        if (Math.Min(2.0f, 3.0f) != 2.0f || Math.Max(2.0f, 3.0f) != 3.0f) failed |= 32;
        if (Math.Sign(-0.5) != -1 || Math.Sign(0.0) != 0 || Math.Sign(8.0) != 1) failed |= 64;
        if (MathF.Max(1.0f, 4.0f) != 4.0f || !float.IsNaN(MathF.Min(1.0f, float.NaN))) failed |= 128;
        return failed;
    }
}
