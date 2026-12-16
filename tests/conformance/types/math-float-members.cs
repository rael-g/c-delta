using System.Runtime.CompilerServices;

static class Program
{
    static bool IsNaN(double value) => value != value;

    static bool IsNegative(double value) => Unsafe.BitCast<double, long>(value) < 0;

    static int Main()
    {
        int failed = 0;
        double nan = double.NaN;
        double negativeZero = -0.0;
        if (Math.Abs(-2.5) != 2.5) failed |= 1;
        if (!IsNegative(negativeZero)) failed |= 1;
        if (IsNegative(Math.Abs(negativeZero))) failed |= 1;
        if (Math.Abs(-1.5f) != 1.5f) failed |= 1;
        if (Math.Min(1.0, 2.0) != 1.0 || Math.Max(1.0, 2.0) != 2.0) failed |= 2;
        if (!IsNaN(Math.Min(1.0, nan)) || !IsNaN(Math.Min(nan, 1.0))) failed |= 4;
        if (!IsNaN(Math.Max(1.0, nan)) || !IsNaN(Math.Max(nan, 1.0))) failed |= 4;
        if (!IsNegative(Math.Min(0.0, negativeZero)) || !IsNegative(Math.Min(negativeZero, 0.0))) failed |= 8;
        if (IsNegative(Math.Max(0.0, negativeZero)) || IsNegative(Math.Max(negativeZero, 0.0))) failed |= 8;
        if (Math.Clamp(2.5, 0.0, 1.0) != 1.0 || Math.Clamp(-2.5, 0.0, 1.0) != 0.0) failed |= 16;
        if (!IsNaN(Math.Clamp(nan, 0.0, 1.0))) failed |= 16;
        if (Math.Min(2.0f, 3.0f) != 2.0f || Math.Max(2.0f, 3.0f) != 3.0f) failed |= 32;
        if (Math.Sign(-0.5) != -1 || Math.Sign(0.0) != 0 || Math.Sign(8.0) != 1) failed |= 64;
        if (MathF.Max(1.0f, 4.0f) != 4.0f || !IsNaN(MathF.Min(1.0f, float.NaN))) failed |= 128;
        return failed;
    }
}
