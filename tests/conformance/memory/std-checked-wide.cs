using System;
using Std;

static class Program
{
    static bool Overflows<T>(Result<T, MathError> result) => !result.TryGet(out _, out _);

    static int Wide()
    {
        Int128 big = (Int128)long.MaxValue;
        Int128 smallest = unchecked((Int128)1 << 127);
        Int128 largest = unchecked(smallest - (Int128)1);
        if (!Checked.Add(big, big).TryGet(out Int128 sum, out _) || sum != big + big) return 1;
        if (!Overflows(Checked.Add(largest, (Int128)1)) || !Overflows(Checked.Subtract(smallest, (Int128)1))) return 2;
        if (!Overflows(Checked.Multiply(smallest, (Int128)(-1))) || !Overflows(Checked.Multiply(largest, (Int128)2))) return 3;
        if (!Overflows(Checked.Negate(smallest)) || !Checked.Negate(big).TryGet(out Int128 negated, out _) || negated != (Int128)0 - big) return 4;
        UInt128 half = (UInt128)ulong.MaxValue;
        if (!Checked.Multiply(half, (UInt128)2).TryGet(out UInt128 doubled, out _) || doubled != half + half) return 5;
        if (!Overflows(Checked.Subtract((UInt128)1, (UInt128)2)) || !Overflows(Checked.Multiply(half * half, half))) return 6;
        return 0;
    }

    static int Conversions()
    {
        Int128 beyond = (Int128)long.MaxValue + (Int128)1;
        if (!Overflows(Checked.Convert<long, Int128>(beyond))) return 7;
        if (!Checked.Convert<ulong, Int128>(beyond).TryGet(out ulong fits, out _) || fits != 0x8000000000000000UL) return 8;
        if (!Overflows(Checked.Convert<UInt128, int>(-1)) || !Overflows(Checked.Convert<byte, Int128>((Int128)(-1)))) return 9;
        if (!Checked.Convert<sbyte, Int128>((Int128)(-128)).TryGet(out sbyte low, out _) || low != -128) return 10;
        if (!Checked.Convert<Int128, long>(-5).TryGet(out Int128 widened, out _) || widened != (Int128)(-5)) return 11;
        UInt128 top = unchecked((UInt128)(Int128)(-1));
        if (!Overflows(Checked.Convert<Int128, UInt128>(top))) return 12;
        return 0;
    }

    static int Native()
    {
        nint small = 5;
        nuint none = 0;
        if (!Checked.Add(small, small).TryGet(out nint ten, out _) || ten != 10) return 13;
        if (!Overflows(Checked.Subtract(none, (nuint)1))) return 14;
        return 0;
    }

    static int Main()
    {
        int wide = Wide();
        if (wide != 0) return wide;
        int conversions = Conversions();
        if (conversions != 0) return conversions;
        return Native();
    }
}
