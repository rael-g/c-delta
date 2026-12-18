using System;
using System.Numerics;

static class Program
{
    static T Sum<T>(T a, T b) where T : IBinaryInteger<T> => a + b;

    static bool Arithmetic()
    {
        UInt128 big = ulong.MaxValue;
        big++;
        UInt128 doubled = big * 2;
        if (doubled >> 65 != 1) return false;
        if ((ulong)(doubled / 4) != 0x8000000000000000UL) return false;
        if (Sum<UInt128>(big, 1) - big != 1) return false;
        Int128 negative = -5;
        Int128 product = negative * long.MaxValue;
        if (product >= 0) return false;
        if (-(product / negative) != -(Int128)long.MaxValue) return false;
        return (int)(negative % 3) == -2 && (UInt128)7 > 6 && ((UInt128)6 & 3) == 2;
    }

    static bool Compound()
    {
        UInt128 value = 1;
        value <<= 100;
        value |= 3;
        value -= 1;
        return unchecked((uint)value) == 2 && (ulong)(value >> 64) == (1UL << 36);
    }

    static int Main()
    {
        if (!Arithmetic()) return 1;
        if (!Compound()) return 2;
        return 0;
    }
}
