using System;

static class Program
{
    public static readonly Int128 Folded = Mix((Int128)(-1234567890123456789L), (Int128)987654321L);
    public static readonly UInt128 FoldedUnsigned = MixUnsigned((UInt128)ulong.MaxValue, (UInt128)3);

    static Int128 Mix(Int128 a, Int128 b)
    {
        unchecked
        {
            Int128 product = a * a * b;
            Int128 quotient = product / (Int128)(-97);
            Int128 rest = product % (Int128)(-97);
            Int128 bits = ((quotient << 7) ^ (product >> 69) | rest) & ~(Int128)5;
            Int128 negated = -bits;
            return negated + a - b + (negated < bits ? (Int128)1 : (Int128)2);
        }
    }

    static UInt128 MixUnsigned(UInt128 a, UInt128 b)
    {
        unchecked
        {
            UInt128 product = a * a * b;
            UInt128 divided = product / a + product % (a + b);
            UInt128 shifted = (divided << 70) ^ (product >> 3) ^ (product >> 64);
            return shifted - b + (shifted > divided ? (UInt128)1 : (UInt128)2);
        }
    }

    static int Main()
    {
        long first = -1234567890123456789L;
        ulong greatest = ulong.MaxValue;
        if (Mix((Int128)first, (Int128)987654321L) != Folded) return 1;
        if (MixUnsigned((UInt128)greatest, (UInt128)3) != FoldedUnsigned) return 2;

        Int128 wide = (Int128)first * (Int128)first;
        double approximate = (double)wide;
        if (approximate < 1.5e36 || approximate > 1.6e36) return 3;
        if ((double)(Int128)(-5) != -5.0 || (float)(UInt128)greatest != 18446744073709551616.0f) return 4;
        if ((Int128)(-1.5e30) >= (Int128)0 || (double)(UInt128)3.0e30 != 3.0e30) return 5;
        double huge = 1.0e60;
        if (unchecked((UInt128)huge) != ~(UInt128)0 || unchecked((Int128)(-huge)) >= (Int128)0) return 6;

        int small = -42;
        if ((int)(Int128)small != small || unchecked((long)wide) == 0) return 7;
        if (unchecked((ulong)(UInt128)(Int128)(-1)) != ulong.MaxValue) return 8;
        if (wide / (Int128)first != (Int128)first || wide % (Int128)first != (Int128)0) return 9;
        return 0;
    }
}
