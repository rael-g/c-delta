using System.Numerics;

namespace Std;

internal static class Integers
{
    private const int ByteWidth = 1;
    private const int ShortWidth = 2;
    private const int IntWidth = 4;

    public static long Signed<T>(T value) where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == ByteWidth)
        {
            return Unsafe.As<T, sbyte>(ref value);
        }

        if (Unsafe.SizeOf<T>() == ShortWidth)
        {
            return Unsafe.As<T, short>(ref value);
        }

        if (Unsafe.SizeOf<T>() == IntWidth)
        {
            return Unsafe.As<T, int>(ref value);
        }

        return Unsafe.As<T, long>(ref value);
    }

    public static ulong Unsigned<T>(T value) where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == ByteWidth)
        {
            return Unsafe.As<T, byte>(ref value);
        }

        if (Unsafe.SizeOf<T>() == ShortWidth)
        {
            return Unsafe.As<T, ushort>(ref value);
        }

        if (Unsafe.SizeOf<T>() == IntWidth)
        {
            return Unsafe.As<T, uint>(ref value);
        }

        return Unsafe.As<T, ulong>(ref value);
    }

    public static Result<T, MathError> FromSigned<T>(long value) where T : IBinaryInteger<T>
    {
        T narrowed = Truncate<T>(unchecked((ulong)value));
        bool fits = TypeInfo.Of<T>().Signed
            ? Signed(narrowed) == value
            : value >= 0 && Unsigned(narrowed) == unchecked((ulong)value);
        return fits ? narrowed : MathError.Overflow;
    }

    public static Result<T, MathError> FromUnsigned<T>(ulong value) where T : IBinaryInteger<T>
    {
        T narrowed = Truncate<T>(value);
        bool fits = TypeInfo.Of<T>().Signed
            ? Signed(narrowed) >= 0 && unchecked((ulong)Signed(narrowed)) == value
            : Unsigned(narrowed) == value;
        return fits ? narrowed : MathError.Overflow;
    }

    private static T Truncate<T>(ulong bits) where T : IBinaryInteger<T>
    {
        T result = default;
        if (Unsafe.SizeOf<T>() == ByteWidth)
        {
            Unsafe.As<T, byte>(ref result) = unchecked((byte)bits);
        }
        else if (Unsafe.SizeOf<T>() == ShortWidth)
        {
            Unsafe.As<T, ushort>(ref result) = unchecked((ushort)bits);
        }
        else if (Unsafe.SizeOf<T>() == IntWidth)
        {
            Unsafe.As<T, uint>(ref result) = unchecked((uint)bits);
        }
        else
        {
            Unsafe.As<T, ulong>(ref result) = bits;
        }

        return result;
    }
}

static class IntegersTests
{
    [Test]
    static Result SignedAndUnsignedReadTheValueAtItsWidth()
    {
        Assert.Equal(-1L, Integers.Signed((sbyte)-1)).Try();
        Assert.Equal(255UL, Integers.Unsigned((byte)255)).Try();
        Assert.Equal(-2L, Integers.Signed((short)-2)).Try();
        Assert.Equal(65534UL, Integers.Unsigned((ushort)65534)).Try();
        Assert.Equal(-3L, Integers.Signed(-3)).Try();
        Assert.Equal(4294967293UL, Integers.Unsigned(4294967293u)).Try();
        Assert.Equal(long.MinValue, Integers.Signed(long.MinValue)).Try();
        return Assert.Equal(ulong.MaxValue, Integers.Unsigned(ulong.MaxValue));
    }

    [Test]
    static Result FromSignedAndFromUnsignedNarrowOnlyWhenTheValueFits()
    {
        Assert.Equal((sbyte)-128, Assert.Ok(Integers.FromSigned<sbyte>(-128)).Try()).Try();
        Assert.Error(MathError.Overflow, Integers.FromSigned<sbyte>(128)).Try();
        Assert.Equal((short)-5, Assert.Ok(Integers.FromSigned<short>(-5)).Try()).Try();
        Assert.Error(MathError.Overflow, Integers.FromSigned<short>(40000)).Try();
        Assert.Error(MathError.Overflow, Integers.FromSigned<byte>(-1)).Try();
        Assert.Error(MathError.Overflow, Integers.FromSigned<byte>(256)).Try();
        Assert.Equal((byte)255, Assert.Ok(Integers.FromSigned<byte>(255)).Try()).Try();
        Assert.Error(MathError.Overflow, Integers.FromSigned<ulong>(-1)).Try();
        Assert.Equal(7UL, Assert.Ok(Integers.FromSigned<ulong>(7)).Try()).Try();
        Assert.Equal((ushort)65535, Assert.Ok(Integers.FromUnsigned<ushort>(65535UL)).Try()).Try();
        Assert.Error(MathError.Overflow, Integers.FromUnsigned<ushort>(65536UL)).Try();
        Assert.Equal((sbyte)127, Assert.Ok(Integers.FromUnsigned<sbyte>(127UL)).Try()).Try();
        Assert.Error(MathError.Overflow, Integers.FromUnsigned<sbyte>(128UL)).Try();
        Assert.Error(MathError.Overflow, Integers.FromUnsigned<long>(ulong.MaxValue)).Try();
        Assert.Equal(long.MaxValue, Assert.Ok(Integers.FromUnsigned<long>((ulong)long.MaxValue)).Try()).Try();
        return Assert.Equal(ulong.MaxValue, Assert.Ok(Integers.FromUnsigned<ulong>(ulong.MaxValue)).Try());
    }
}
