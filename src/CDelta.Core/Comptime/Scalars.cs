using System.Numerics;

namespace CDelta.Core.Comptime;

internal static class Scalars
{
    private const int Int128Bits = 128;
    private const int WordBytes = 8;
    private const int ByteBits = 8;
    private const int WordBits = WordBytes * ByteBits;

    private static readonly Value _false = Value.Of([0]);
    private static readonly Value _true = Value.Of([1]);

    public static BigInteger Decode(Value value, int offset, int size, bool signed)
    {
        if (size == 0)
        {
            return BigInteger.Zero;
        }

        if (size > WordBytes)
        {
            return new BigInteger(new ReadOnlySpan<byte>(value.Bytes, offset, size), isUnsigned: !signed, isBigEndian: false);
        }

        ulong bits = 0;
        for (int i = size - 1; i >= 0; i--)
        {
            bits = bits << ByteBits | value.Bytes[offset + i];
        }

        int unused = WordBits - size * ByteBits;
        return signed ? new BigInteger((long)(bits << unused) >> unused) : new BigInteger(bits);
    }

    public static long Narrow(byte[] value, bool signed)
    {
        ulong bits = 0;
        for (int i = value.Length - 1; i >= 0; i--)
        {
            bits = bits << ByteBits | value[i];
        }

        int unused = WordBits - value.Length * ByteBits;
        return signed ? (long)(bits << unused) >> unused : (long)bits;
    }

    public static Value Truncate(long value, int size)
    {
        byte[] result = new byte[size];
        Write(result, value);
        return Value.Of(result);
    }

    public static void Write(byte[] destination, long value)
    {
        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = (byte)(value >> (i * ByteBits));
        }
    }

    public static Value Flag(bool value) => value ? _true : _false;

    public static Value Encode(BigInteger value, int size)
    {
        byte[] result = new byte[size];
        if (size <= WordBytes && value >= long.MinValue && value <= ulong.MaxValue)
        {
            ulong bits = value.Sign < 0 ? unchecked((ulong)(long)value) : (ulong)value;
            for (int i = 0; i < size; i++)
            {
                result[i] = (byte)(bits >> (i * ByteBits));
            }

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
        if (bits < WordBits)
        {
            long limit = 1L << (signed ? bits - 1 : bits);
            return value < limit && value >= (signed ? -limit : 0);
        }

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
