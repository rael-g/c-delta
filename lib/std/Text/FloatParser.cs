using System;

namespace Std;

internal static unsafe class FloatParser
{
    private const int Radix = 10;
    private const int Halfway = 5;
    private const int Capacity = 800;
    private const int MaximumShift = 60;
    private const int FullStep = 27;
    private const int StepTableSize = 9;
    private const int LargestPoint = 310;
    private const int SmallestPoint = -330;
    private const int ExponentLimit = 100000;
    private const int IntegerDigitsLimit = 20;

    public static Result<ulong, TextError> Bits(string s, int mantissaBits, int exponentBits)
    {
        ReadOnlySpan<byte> text = Numbers.Trimmed(s);
        ulong special = (1UL << exponentBits) - 1;
        ulong sign = 1UL << (mantissaBits + exponentBits);
        if (Ascii.EqualsIgnoreCase(text, "infinity"u8))
        {
            return special << mantissaBits;
        }

        if (Ascii.EqualsIgnoreCase(text, "-infinity"u8))
        {
            return sign | (special << mantissaBits);
        }

        if (Ascii.EqualsIgnoreCase(text, "nan"u8))
        {
            return sign | (special << mantissaBits) | (1UL << (mantissaBits - 1));
        }

        byte* digits = stackalloc byte[Capacity];
        var number = new Decimal { Digits = digits };
        bool negative = false;
        if (!number.Read(text, ref negative))
        {
            return TextError.InvalidFormat;
        }

        ulong magnitude = Binary(ref number, mantissaBits, exponentBits);
        return negative ? sign | magnitude : magnitude;
    }

    private static ulong Binary(ref Decimal number, int mantissaBits, int exponentBits)
    {
        int special = (1 << exponentBits) - 1;
        ulong infinity = (ulong)special << mantissaBits;
        if (number.Count == 0 || number.Point < SmallestPoint)
        {
            return 0;
        }

        if (number.Point > LargestPoint)
        {
            return infinity;
        }

        int bias = -(special >> 1);
        int exponent = 0;
        while (number.Point > 0)
        {
            int step = Step(number.Point);
            number.Shift(-step);
            exponent += step;
        }

        while (number.Count > 0 && (number.Point < 0 || (number.Point == 0 && number.Digits[0] < Halfway)))
        {
            int step = Step(-number.Point);
            number.Shift(step);
            exponent -= step;
        }

        exponent--;
        if (exponent < bias + 1)
        {
            int step = bias + 1 - exponent;
            number.Shift(-step);
            exponent += step;
        }

        if (exponent - bias >= special)
        {
            return infinity;
        }

        number.Shift(1 + mantissaBits);
        ulong mantissa = number.Rounded();
        if (mantissa == 2UL << mantissaBits)
        {
            mantissa >>= 1;
            exponent++;
            if (exponent - bias >= special)
            {
                return infinity;
            }
        }

        if ((mantissa & (1UL << mantissaBits)) == 0)
        {
            exponent = bias;
        }

        return (mantissa & ((1UL << mantissaBits) - 1)) | ((ulong)(exponent - bias) << mantissaBits);
    }

    private static int Step(int point)
    {
        if (point >= StepTableSize)
        {
            return FullStep;
        }

        ReadOnlySpan<byte> steps = [1, 3, 6, 9, 13, 16, 19, 23, 26];
        return steps[point];
    }

    private struct Decimal
    {
        public byte* Digits;
        public int Count;
        public int Point;
        public bool Truncated;

        public bool Read(ReadOnlySpan<byte> text, ref bool negative)
        {
            int at = 0;
            if (at < text.Length && (text[at] == (byte)'+' || text[at] == (byte)'-'))
            {
                negative = text[at] == (byte)'-';
                at++;
            }

            bool any = false;
            bool fraction = false;
            while (at < text.Length)
            {
                byte next = text[at];
                if (Numbers.IsDigit(next))
                {
                    any = true;
                    Take(next - (byte)'0', fraction);
                }
                else if (next == (byte)',' && any && !fraction)
                {
                }
                else if (next == (byte)'.' && !fraction)
                {
                    fraction = true;
                }
                else
                {
                    break;
                }

                at++;
            }

            if (!any)
            {
                return false;
            }

            if (at < text.Length && (text[at] == (byte)'e' || text[at] == (byte)'E'))
            {
                at++;
                bool down = false;
                if (at < text.Length && (text[at] == (byte)'+' || text[at] == (byte)'-'))
                {
                    down = text[at] == (byte)'-';
                    at++;
                }

                int power = 0;
                int first = at;
                while (at < text.Length && Numbers.IsDigit(text[at]))
                {
                    if (power < ExponentLimit)
                    {
                        power = power * Radix + (text[at] - (byte)'0');
                    }

                    at++;
                }

                if (at == first)
                {
                    return false;
                }

                Point += down ? -power : power;
            }

            Trim();
            return at == text.Length;
        }

        public void Shift(int bits)
        {
            while (bits > MaximumShift)
            {
                Left(MaximumShift);
                bits -= MaximumShift;
            }

            while (bits < -MaximumShift)
            {
                Right(MaximumShift);
                bits += MaximumShift;
            }

            if (bits > 0)
            {
                Left(bits);
            }
            else if (bits < 0)
            {
                Right(-bits);
            }
        }

        public ulong Rounded()
        {
            if (Point > IntegerDigitsLimit)
            {
                return ulong.MaxValue;
            }

            ulong whole = 0;
            for (int i = 0; i < Point; i++)
            {
                whole = whole * Radix + (ulong)(i < Count ? Digits[i] : (byte)0);
            }

            if (Point < 0 || Point >= Count)
            {
                return whole;
            }

            bool up = Digits[Point] >= Halfway;
            if (Digits[Point] == Halfway && Point + 1 == Count)
            {
                up = Truncated || (whole & 1) != 0;
            }

            return up ? whole + 1 : whole;
        }

        private void Take(int digit, bool fraction)
        {
            if (digit == 0 && Count == 0)
            {
                if (fraction)
                {
                    Point--;
                }

                return;
            }

            if (Count < Capacity)
            {
                Digits[Count++] = (byte)digit;
            }
            else if (digit != 0)
            {
                Truncated = true;
            }

            if (!fraction)
            {
                Point++;
            }
        }

        private void Trim()
        {
            while (Count > 0 && Digits[Count - 1] == 0)
            {
                Count--;
            }

            if (Count == 0)
            {
                Point = 0;
            }
        }

        private void Left(int bits)
        {
            ulong carry = 0;
            for (int i = Count - 1; i >= 0; i--)
            {
                ulong value = ((ulong)Digits[i] << bits) + carry;
                Digits[i] = (byte)(value % Radix);
                carry = value / Radix;
            }

            int added = 0;
            for (ulong rest = carry; rest != 0; rest /= Radix)
            {
                added++;
            }

            for (int i = Count - 1; i >= 0; i--)
            {
                if (i + added < Capacity)
                {
                    Digits[i + added] = Digits[i];
                }
                else if (Digits[i] != 0)
                {
                    Truncated = true;
                }
            }

            for (int i = added - 1; i >= 0; i--)
            {
                Digits[i] = (byte)(carry % Radix);
                carry /= Radix;
            }

            Count = Count + added < Capacity ? Count + added : Capacity;
            Point += added;
            Trim();
        }

        private void Right(int bits)
        {
            int read = 0;
            ulong pending = 0;
            while (pending >> bits == 0)
            {
                if (read >= Count)
                {
                    if (pending == 0)
                    {
                        Count = 0;
                        Point = 0;
                        return;
                    }

                    while (pending >> bits == 0)
                    {
                        pending *= Radix;
                        read++;
                    }

                    break;
                }

                pending = pending * Radix + Digits[read];
                read++;
            }

            Point -= read - 1;
            ulong mask = (1UL << bits) - 1;
            int written = 0;
            while (read < Count)
            {
                ulong digit = pending >> bits;
                pending &= mask;
                Digits[written++] = (byte)digit;
                pending = pending * Radix + Digits[read++];
            }

            while (pending > 0)
            {
                ulong digit = pending >> bits;
                pending &= mask;
                if (written < Capacity)
                {
                    Digits[written++] = (byte)digit;
                }
                else if (digit > 0)
                {
                    Truncated = true;
                }

                pending *= Radix;
            }

            Count = written;
            Trim();
        }
    }
}

static class FloatParserTests
{
    private const int SingleMantissa = 23;
    private const int SingleExponent = 8;
    private const int DoubleMantissa = 52;
    private const int DoubleExponent = 11;

    [Test]
    static Result BitsOfDoublesMatchTheirIeeeEncoding()
    {
        Assert.Equal(0x3FF0000000000000UL, Assert.Ok(FloatParser.Bits("1", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0xBFF8000000000000UL, Assert.Ok(FloatParser.Bits("-1.5", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0x7FF0000000000000UL, Assert.Ok(FloatParser.Bits("Infinity", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0xFFF0000000000000UL, Assert.Ok(FloatParser.Bits("-infinity", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0UL, Assert.Ok(FloatParser.Bits("0", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0x8000000000000000UL, Assert.Ok(FloatParser.Bits("-0", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(1UL, Assert.Ok(FloatParser.Bits("4.9406564584124654e-324", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0x7FF0000000000000UL, Assert.Ok(FloatParser.Bits("1e400", DoubleMantissa, DoubleExponent)).Try()).Try();
        return Assert.Equal(0UL, Assert.Ok(FloatParser.Bits("1e-400", DoubleMantissa, DoubleExponent)).Try());
    }

    [Test]
    static Result BitsOfSinglesMatchTheirIeeeEncoding()
    {
        Assert.Equal(0x3F800000UL, Assert.Ok(FloatParser.Bits("1", SingleMantissa, SingleExponent)).Try()).Try();
        Assert.Equal(0x3DCCCCCDUL, Assert.Ok(FloatParser.Bits("0.1", SingleMantissa, SingleExponent)).Try()).Try();
        Assert.Equal(0x7F800000UL, Assert.Ok(FloatParser.Bits("1e39", SingleMantissa, SingleExponent)).Try()).Try();
        return Assert.Equal(0xFFC00000UL, Assert.Ok(FloatParser.Bits("NaN", SingleMantissa, SingleExponent)).Try());
    }

    [Test]
    static Result BitsRoundToNearestEvenAtHalfwayPoints()
    {
        Assert.Equal(0x3FF0000000000000UL, Assert.Ok(FloatParser.Bits("1.00000000000000011102230246251565404236316680908203125", DoubleMantissa, DoubleExponent)).Try()).Try();
        Assert.Equal(0x3FF0000000000002UL, Assert.Ok(FloatParser.Bits("1.00000000000000033306690738754696212708950042724609375", DoubleMantissa, DoubleExponent)).Try()).Try();
        return Assert.Equal(0x3FF0000000000001UL, Assert.Ok(FloatParser.Bits("1.0000000000000002", DoubleMantissa, DoubleExponent)).Try());
    }

    [Test]
    static Result BitsRejectMalformedText()
    {
        Assert.Error(TextError.InvalidFormat, FloatParser.Bits("", DoubleMantissa, DoubleExponent)).Try();
        Assert.Error(TextError.InvalidFormat, FloatParser.Bits("1e", DoubleMantissa, DoubleExponent)).Try();
        return Assert.Error(TextError.InvalidFormat, FloatParser.Bits("--1", DoubleMantissa, DoubleExponent));
    }
}
