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
