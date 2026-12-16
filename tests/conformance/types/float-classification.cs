static class Program
{
    static int Main()
    {
        int failed = 0;
        if (!double.IsNaN(double.NaN) || double.IsNaN(1.0) || double.IsNaN(double.PositiveInfinity)) failed |= 1;
        if (!double.IsInfinity(double.PositiveInfinity) || !double.IsInfinity(double.NegativeInfinity)) failed |= 2;
        if (double.IsInfinity(1.0) || double.IsInfinity(double.NaN)) failed |= 2;
        if (!double.IsFinite(1.0) || !double.IsFinite(0.0) || double.IsFinite(double.NaN) || double.IsFinite(double.NegativeInfinity)) failed |= 4;
        if (!double.IsNegative(-1.0) || !double.IsNegative(-0.0) || double.IsNegative(0.0) || double.IsNegative(1.0)) failed |= 8;
        if (!float.IsNaN(float.NaN) || float.IsNaN(1.0f)) failed |= 16;
        if (!float.IsInfinity(float.NegativeInfinity) || float.IsInfinity(1.0f)) failed |= 32;
        if (!float.IsFinite(2.5f) || float.IsFinite(float.PositiveInfinity) || float.IsFinite(float.NaN)) failed |= 64;
        if (!float.IsNegative(-0.0f) || float.IsNegative(3.0f)) failed |= 128;
        return failed;
    }
}
