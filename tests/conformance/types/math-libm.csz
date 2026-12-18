static class Program
{
    static int Main()
    {
        int failed = 0;
        if (Math.Sqrt(2.25) != 1.5) failed |= 1;
        if (Math.Floor(-1.5) != -2.0 || Math.Ceiling(-1.5) != -1.0 || Math.Truncate(-1.5) != -1.0) failed |= 2;
        if (Math.Round(2.5) != 2.0 || Math.Round(3.5) != 4.0) failed |= 4;
        if (Math.Pow(2.0, 10.0) != 1024.0) failed |= 8;
        if (Math.Abs(Math.Sin(Math.PI)) > 1e-12 || Math.Cos(0.0) != 1.0) failed |= 16;
        if (Math.Log2(8.0) != 3.0 || Math.Log10(1000.0) != 3.0 || Math.Exp(0.0) != 1.0) failed |= 32;
        if (Math.CopySign(3.0, -1.0) != -3.0 || Math.FusedMultiplyAdd(2.0, 3.0, 1.0) != 7.0) failed |= 64;
        if (MathF.Sqrt(9.0f) != 3.0f || MathF.Floor(1.5f) != 1.0f) failed |= 128;
        return failed;
    }
}
