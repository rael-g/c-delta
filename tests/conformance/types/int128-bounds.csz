using System;

static class Program
{
    static int Main()
    {
        Int128 max = Int128.MaxValue;
        Int128 min = Int128.MinValue;
        if (max <= (Int128)long.MaxValue || min >= (Int128)long.MinValue || unchecked(max + Int128.One) != min) return 1;
        if (Int128.NegativeOne + Int128.One != Int128.Zero) return 2;
        UInt128 pair = new UInt128(1, 2);
        if (pair != (UInt128)ulong.MaxValue + (UInt128)3) return 3;
        Int128 negative = new Int128(ulong.MaxValue, ulong.MaxValue);
        if (negative != Int128.NegativeOne) return 4;
        if (unchecked(UInt128.MaxValue + UInt128.One) != UInt128.MinValue) return 5;
        return 0;
    }
}
