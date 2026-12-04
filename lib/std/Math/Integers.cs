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
        return Signed(narrowed) != value ? MathError.Overflow : narrowed;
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
