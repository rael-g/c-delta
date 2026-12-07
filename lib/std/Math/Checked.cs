using System.Numerics;

namespace Std;

/// <summary>Integer arithmetic that reports overflow as an error value.</summary>
public static class Checked
{
    /// <summary>Returns <c>left</c> plus <c>right</c>, or <c>Overflow</c> when it does not fit.</summary>
    public static Result<T, MathError> Add<T>(T left, T right) where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == WideChecked.Width)
        {
            return WideChecked.Add(left, right);
        }

        if (TypeInfo.Of<T>().Signed)
        {
            long a = Integers.Signed(left);
            long b = Integers.Signed(right);
            long sum = unchecked(a + b);
            return ((a ^ sum) & (b ^ sum)) < 0 ? MathError.Overflow : Integers.FromSigned<T>(sum);
        }

        ulong first = Integers.Unsigned(left);
        ulong total = unchecked(first + Integers.Unsigned(right));
        return total < first ? MathError.Overflow : Integers.FromUnsigned<T>(total);
    }

    /// <summary>Returns <c>left</c> minus <c>right</c>, or <c>Overflow</c> when it does not fit.</summary>
    public static Result<T, MathError> Subtract<T>(T left, T right) where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == WideChecked.Width)
        {
            return WideChecked.Subtract(left, right);
        }

        if (TypeInfo.Of<T>().Signed)
        {
            long a = Integers.Signed(left);
            long b = Integers.Signed(right);
            long difference = unchecked(a - b);
            return ((a ^ b) & (a ^ difference)) < 0 ? MathError.Overflow : Integers.FromSigned<T>(difference);
        }

        ulong first = Integers.Unsigned(left);
        ulong second = Integers.Unsigned(right);
        return second > first ? MathError.Overflow : Integers.FromUnsigned<T>(unchecked(first - second));
    }

    /// <summary>Returns <c>left</c> times <c>right</c>, or <c>Overflow</c> when it does not fit.</summary>
    public static Result<T, MathError> Multiply<T>(T left, T right) where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == WideChecked.Width)
        {
            return WideChecked.Multiply(left, right);
        }

        if (TypeInfo.Of<T>().Signed)
        {
            long a = Integers.Signed(left);
            long b = Integers.Signed(right);
            if (a == 0 || b == 0)
            {
                return Integers.FromSigned<T>(0);
            }

            if (a == -1 || b == -1)
            {
                long other = a == -1 ? b : a;
                return other == long.MinValue ? MathError.Overflow : Integers.FromSigned<T>(-other);
            }

            long product = unchecked(a * b);
            return product / a != b ? MathError.Overflow : Integers.FromSigned<T>(product);
        }

        ulong first = Integers.Unsigned(left);
        ulong second = Integers.Unsigned(right);
        ulong result = unchecked(first * second);
        return first != 0 && result / first != second ? MathError.Overflow : Integers.FromUnsigned<T>(result);
    }

    /// <summary>Returns the negation of <c>value</c>, or <c>Overflow</c> when it does not fit.</summary>
    public static Result<T, MathError> Negate<T>(T value) where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == WideChecked.Width)
        {
            return WideChecked.Negate(value);
        }

        if (TypeInfo.Of<T>().Signed)
        {
            long a = Integers.Signed(value);
            return a == long.MinValue ? MathError.Overflow : Integers.FromSigned<T>(-a);
        }

        return Integers.Unsigned(value) != 0 ? MathError.Overflow : value;
    }

    /// <summary>Returns <c>value</c> as a <c>TResult</c>, or <c>Overflow</c> when it does not fit.</summary>
    public static Result<TResult, MathError> Convert<TResult, T>(T value)
        where TResult : IBinaryInteger<TResult> where T : IBinaryInteger<T>
    {
        if (Unsafe.SizeOf<T>() == WideChecked.Width || Unsafe.SizeOf<TResult>() == WideChecked.Width)
        {
            return WideChecked.Convert<TResult, T>(value);
        }

        if (TypeInfo.Of<T>().Signed)
        {
            long signed = Integers.Signed(value);
            if (TypeInfo.Of<TResult>().Signed)
            {
                return Integers.FromSigned<TResult>(signed);
            }

            return signed < 0 ? MathError.Overflow : Integers.FromUnsigned<TResult>((ulong)signed);
        }

        ulong unsigned = Integers.Unsigned(value);
        if (!TypeInfo.Of<TResult>().Signed)
        {
            return Integers.FromUnsigned<TResult>(unsigned);
        }

        return unsigned > long.MaxValue ? MathError.Overflow : Integers.FromSigned<TResult>((long)unsigned);
    }
}

static class CheckedTests
{
    [Test]
    static Result AddGivesTheExactResultOrOverflow()
    {
        Assert.Equal(5, Assert.Ok(Checked.Add(2, 3)).Try()).Try();
        Assert.Equal(int.MaxValue, Assert.Ok(Checked.Add(int.MaxValue - 1, 1)).Try()).Try();
        Assert.Equal(int.MinValue, Assert.Ok(Checked.Add(int.MinValue + 1, -1)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Add(int.MaxValue, 1)).Try();
        Assert.Error(MathError.Overflow, Checked.Add(int.MinValue, -1)).Try();
        Assert.Equal((sbyte)127, Assert.Ok(Checked.Add((sbyte)100, (sbyte)27)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Add((sbyte)100, (sbyte)28)).Try();
        Assert.Equal((byte)255, Assert.Ok(Checked.Add((byte)250, (byte)5)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Add((byte)250, (byte)6)).Try();
        Assert.Error(MathError.Overflow, Checked.Add((short)32767, (short)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Add((ushort)65535, (ushort)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Add(uint.MaxValue, 1u)).Try();
        Assert.Error(MathError.Overflow, Checked.Add(long.MaxValue, 1L)).Try();
        Assert.Error(MathError.Overflow, Checked.Add(long.MinValue, -1L)).Try();
        Assert.Equal(ulong.MaxValue, Assert.Ok(Checked.Add(ulong.MaxValue - 1, 1UL)).Try()).Try();
        return Assert.Error(MathError.Overflow, Checked.Add(ulong.MaxValue, 1UL));
    }

    [Test]
    static Result SubtractGivesTheExactResultOrOverflow()
    {
        Assert.Equal(-1, Assert.Ok(Checked.Subtract(2, 3)).Try()).Try();
        Assert.Equal(int.MinValue, Assert.Ok(Checked.Subtract(int.MinValue + 1, 1)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract(int.MinValue, 1)).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract(int.MaxValue, -1)).Try();
        Assert.Equal(0u, Assert.Ok(Checked.Subtract(5u, 5u)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract(0u, 1u)).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract((byte)3, (byte)4)).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract((sbyte)-128, (sbyte)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract(long.MinValue, 1L)).Try();
        Assert.Equal(long.MinValue, Assert.Ok(Checked.Subtract(-1L, long.MaxValue)).Try()).Try();
        return Assert.Error(MathError.Overflow, Checked.Subtract(0UL, 1UL));
    }

    [Test]
    static Result MultiplyGivesTheExactResultOrOverflow()
    {
        Assert.Equal(42, Assert.Ok(Checked.Multiply(6, 7)).Try()).Try();
        Assert.Equal(0, Assert.Ok(Checked.Multiply(0, int.MaxValue)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(-1, int.MinValue)).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(65536, 32768)).Try();
        Assert.Equal(int.MinValue, Assert.Ok(Checked.Multiply(65536, -32768)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(int.MaxValue, 2)).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply((byte)16, (byte)16)).Try();
        Assert.Equal((byte)240, Assert.Ok(Checked.Multiply((byte)16, (byte)15)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(long.MaxValue, 2L)).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(long.MinValue, -1L)).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(-1L, long.MinValue)).Try();
        Assert.Equal(long.MinValue, Assert.Ok(Checked.Multiply(1L << 62, -2L)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(ulong.MaxValue, 2UL)).Try();
        Assert.Equal(ulong.MaxValue, Assert.Ok(Checked.Multiply(ulong.MaxValue, 1UL)).Try()).Try();
        return Assert.Equal(0UL, Assert.Ok(Checked.Multiply(0UL, ulong.MaxValue)).Try());
    }

    [Test]
    static Result NegateFailsOnlyForTheMinimumAndNonZeroUnsignedValues()
    {
        Assert.Equal(-5, Assert.Ok(Checked.Negate(5)).Try()).Try();
        Assert.Equal(5, Assert.Ok(Checked.Negate(-5)).Try()).Try();
        Assert.Equal(0, Assert.Ok(Checked.Negate(0)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Negate(int.MinValue)).Try();
        Assert.Error(MathError.Overflow, Checked.Negate((sbyte)-128)).Try();
        Assert.Error(MathError.Overflow, Checked.Negate(long.MinValue)).Try();
        Assert.Equal(0u, Assert.Ok(Checked.Negate(0u)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Negate(1u)).Try();
        return Assert.Error(MathError.Overflow, Checked.Negate(1UL));
    }

    [Test]
    static Result ConvertNarrowsWidensAndChangesSignednessWhenTheValueFits()
    {
        Assert.Equal((byte)200, Assert.Ok(Checked.Convert<byte, int>(200)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<byte, int>(256)).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<byte, int>(-1)).Try();
        Assert.Equal((sbyte)-128, Assert.Ok(Checked.Convert<sbyte, int>(-128)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<sbyte, int>(128)).Try();
        Assert.Equal(-5L, Assert.Ok(Checked.Convert<long, int>(-5)).Try()).Try();
        Assert.Equal(7UL, Assert.Ok(Checked.Convert<ulong, int>(7)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<ulong, long>(-1L)).Try();
        Assert.Equal(long.MaxValue, Assert.Ok(Checked.Convert<long, ulong>((ulong)long.MaxValue)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<long, ulong>((ulong)long.MaxValue + 1)).Try();
        Assert.Equal(65535, Assert.Ok(Checked.Convert<int, ushort>((ushort)65535)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<short, ushort>((ushort)32768)).Try();
        Assert.Equal((ushort)65535, Assert.Ok(Checked.Convert<ushort, uint>(65535u)).Try()).Try();
        return Assert.Error(MathError.Overflow, Checked.Convert<uint, long>(4294967296L));
    }

    [Test]
    static Result WideIntegersAreChecked()
    {
        Assert.Equal((Int128)5, Assert.Ok(Checked.Add((Int128)2, (Int128)3)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Add(Int128.MaxValue, (Int128)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract(Int128.MinValue, (Int128)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Multiply(Int128.MaxValue, (Int128)2)).Try();
        Assert.Error(MathError.Overflow, Checked.Negate(Int128.MinValue)).Try();
        Assert.Equal((UInt128)6, Assert.Ok(Checked.Multiply((UInt128)2, (UInt128)3)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Add(UInt128.MaxValue, (UInt128)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Subtract((UInt128)0, (UInt128)1)).Try();
        Assert.Error(MathError.Overflow, Checked.Negate((UInt128)1)).Try();
        Assert.Equal((UInt128)0, Assert.Ok(Checked.Negate((UInt128)0)).Try()).Try();
        Assert.Equal((Int128)(-9), Assert.Ok(Checked.Convert<Int128, int>(-9)).Try()).Try();
        Assert.Equal(9, Assert.Ok(Checked.Convert<int, Int128>((Int128)9)).Try()).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<long, Int128>(Int128.MaxValue)).Try();
        Assert.Error(MathError.Overflow, Checked.Convert<UInt128, int>(-1)).Try();
        return Assert.Error(MathError.Overflow, Checked.Convert<Int128, UInt128>(UInt128.MaxValue));
    }
}
