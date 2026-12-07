using System.Numerics;

namespace Std;

internal static class WideChecked
{
    public const int Width = 16;
    private const int SignBit = 127;

    public static Result<T, MathError> Add<T>(T left, T right) where T : IBinaryInteger<T>
    {
        if (TypeInfo.Of<T>().Signed)
        {
            Int128 a = Unsafe.As<T, Int128>(ref left);
            Int128 b = Unsafe.As<T, Int128>(ref right);
            Int128 sum = unchecked(a + b);
            return ((a ^ sum) & (b ^ sum)) < (Int128)0 ? MathError.Overflow : Signed<T>(sum);
        }

        UInt128 first = Unsafe.As<T, UInt128>(ref left);
        UInt128 total = unchecked(first + Unsafe.As<T, UInt128>(ref right));
        return total < first ? MathError.Overflow : Unsigned<T>(total);
    }

    public static Result<T, MathError> Subtract<T>(T left, T right) where T : IBinaryInteger<T>
    {
        if (TypeInfo.Of<T>().Signed)
        {
            Int128 a = Unsafe.As<T, Int128>(ref left);
            Int128 b = Unsafe.As<T, Int128>(ref right);
            Int128 difference = unchecked(a - b);
            return ((a ^ b) & (a ^ difference)) < (Int128)0 ? MathError.Overflow : Signed<T>(difference);
        }

        UInt128 first = Unsafe.As<T, UInt128>(ref left);
        UInt128 second = Unsafe.As<T, UInt128>(ref right);
        return second > first ? MathError.Overflow : Unsigned<T>(unchecked(first - second));
    }

    public static Result<T, MathError> Multiply<T>(T left, T right) where T : IBinaryInteger<T>
    {
        if (TypeInfo.Of<T>().Signed)
        {
            Int128 a = Unsafe.As<T, Int128>(ref left);
            Int128 b = Unsafe.As<T, Int128>(ref right);
            return Product(a, b, out Int128 product) ? Signed<T>(product) : MathError.Overflow;
        }

        UInt128 first = Unsafe.As<T, UInt128>(ref left);
        UInt128 second = Unsafe.As<T, UInt128>(ref right);
        UInt128 result = unchecked(first * second);
        return first != (UInt128)0 && result / first != second ? MathError.Overflow : Unsigned<T>(result);
    }

    public static Result<T, MathError> Negate<T>(T value) where T : IBinaryInteger<T>
    {
        if (TypeInfo.Of<T>().Signed)
        {
            Int128 signed = Unsafe.As<T, Int128>(ref value);
            return signed == Smallest() ? MathError.Overflow : Signed<T>(unchecked((Int128)0 - signed));
        }

        UInt128 unsigned = Unsafe.As<T, UInt128>(ref value);
        return unsigned != (UInt128)0 ? MathError.Overflow : Unsigned<T>(unsigned);
    }

    public static Result<TResult, MathError> Convert<TResult, T>(T value)
        where TResult : IBinaryInteger<TResult> where T : IBinaryInteger<T>
    {
        bool negative = false;
        UInt128 bits;
        if (TypeInfo.Of<T>().Signed)
        {
            Int128 signed = Unsafe.SizeOf<T>() == Width ? Unsafe.As<T, Int128>(ref value) : (Int128)Integers.Signed(value);
            negative = signed < (Int128)0;
            bits = unchecked((UInt128)signed);
        }
        else
        {
            bits = Unsafe.SizeOf<T>() == Width ? Unsafe.As<T, UInt128>(ref value) : (UInt128)Integers.Unsigned(value);
        }

        bool signedResult = TypeInfo.Of<TResult>().Signed;
        if (negative ? !signedResult : signedResult && unchecked((Int128)bits) < (Int128)0)
        {
            return MathError.Overflow;
        }

        if (Unsafe.SizeOf<TResult>() == Width)
        {
            return Unsigned<TResult>(bits);
        }

        if (negative)
        {
            Int128 wide = unchecked((Int128)bits);
            return wide < (Int128)long.MinValue ? MathError.Overflow : Integers.FromSigned<TResult>(unchecked((long)wide));
        }

        return bits > (UInt128)ulong.MaxValue ? MathError.Overflow : Integers.FromUnsigned<TResult>(unchecked((ulong)bits));
    }

    private static bool Product(Int128 a, Int128 b, out Int128 product)
    {
        product = unchecked(a * b);
        if (a == (Int128)0 || b == (Int128)0)
        {
            return true;
        }

        if (a == (Int128)(-1) || b == (Int128)(-1))
        {
            return (a == (Int128)(-1) ? b : a) != Smallest();
        }

        return product / a == b;
    }

    private static Int128 Smallest() => unchecked((Int128)1 << SignBit);

    private static T Signed<T>(Int128 value) where T : IBinaryInteger<T>
    {
        T result = default;
        Unsafe.As<T, Int128>(ref result) = value;
        return result;
    }

    private static T Unsigned<T>(UInt128 value) where T : IBinaryInteger<T>
    {
        T result = default;
        Unsafe.As<T, UInt128>(ref result) = value;
        return result;
    }
}

static class WideCheckedTests
{
    [Test]
    static Result TheWidthIsSixteenBytes()
    {
        Assert.Equal(16, WideChecked.Width).Try();
        Assert.Equal((Int128)(-4), Assert.Ok(WideChecked.Subtract((Int128)1, (Int128)5)).Try()).Try();
        Assert.Equal((Int128)(-12), Assert.Ok(WideChecked.Multiply((Int128)3, (Int128)(-4))).Try()).Try();
        Assert.Equal((Int128)7, Assert.Ok(WideChecked.Negate((Int128)(-7))).Try()).Try();
        Assert.Error(MathError.Overflow, WideChecked.Add(Int128.MinValue, (Int128)(-1))).Try();
        Assert.Error(MathError.Overflow, WideChecked.Multiply(Int128.MinValue, (Int128)(-1))).Try();
        Assert.Error(MathError.Overflow, WideChecked.Multiply(UInt128.MaxValue, (UInt128)2)).Try();
        return Assert.Equal((UInt128)10, Assert.Ok(WideChecked.Add((UInt128)4, (UInt128)6)).Try());
    }
}
