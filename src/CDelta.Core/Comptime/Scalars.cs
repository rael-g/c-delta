using System.Numerics;

namespace CDelta.Core.Comptime;

internal static class Scalars
{
    private const int Int128Bits = 128;

    public static BigInteger Decode(Value value, int offset, int size, bool signed)
    {
        if (size == 0)
        {
            return BigInteger.Zero;
        }

        return new BigInteger(new ReadOnlySpan<byte>(value.Bytes, offset, size), isUnsigned: !signed, isBigEndian: false);
    }

    public static Value Encode(BigInteger value, int size)
    {
        byte[] result = new byte[size];
        if (size == 0)
        {
            return Value.Of(result);
        }

        BigInteger modulus = BigInteger.One << (size * 8);
        BigInteger wrapped = ((value % modulus) + modulus) % modulus;
        byte[] raw = wrapped.ToByteArray(isUnsigned: true, isBigEndian: false);
        Array.Copy(raw, result, Math.Min(raw.Length, size));
        return Value.Of(result);
    }

    public static bool Fits(BigInteger value, int bits, bool signed)
    {
        BigInteger min = signed ? -(BigInteger.One << (bits - 1)) : BigInteger.Zero;
        BigInteger max = signed ? (BigInteger.One << (bits - 1)) - 1 : (BigInteger.One << bits) - 1;
        return value >= min && value <= max;
    }

    public static Int128 ToInt128(BigInteger value)
    {
        BigInteger wrapped = value & ((BigInteger.One << Int128Bits) - 1);
        return unchecked((Int128)(UInt128)wrapped);
    }

    public static int AlignUp(int value, int alignment) => (value + alignment - 1) / alignment * alignment;
}
