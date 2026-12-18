namespace Std;

internal static unsafe class FloatText
{
    private const int Capacity = 1100;
    private const int Radix = 10;
    private const int Halfway = 5;
    private const int TwosPerStep = 30;
    private const int FivesPerStep = 13;
    private const ulong FiveToTheStep = 1220703125;
    private const int BoundaryShift = 2;
    private const ulong ValueScale = 4;
    private const ulong WideGap = 2;
    private const ulong NarrowGap = 1;
    private const int LowestPositional = -5;
    private const int GeneralExponentDigits = 2;
    private const int ScientificExponentDigits = 3;
    private const int DefaultFixedDigits = 2;
    private const int DefaultScientificDigits = 6;

    public static void Write(ref _FmtSink sink, ulong bits, int mantissaBits, int exponentBits, int positionalLimit, byte letter, int precision, bool precise)
    {
        ulong fraction = bits & ((1UL << mantissaBits) - 1);
        int special = (1 << exponentBits) - 1;
        int biased = (int)(bits >> mantissaBits) & special;
        bool negative = (bits >> (mantissaBits + exponentBits)) != 0;
        if (biased == special)
        {
            sink.Append(fraction != 0 ? "NaN"u8 : negative ? "-Infinity"u8 : "Infinity"u8);
            return;
        }

        ulong mantissa = biased == 0 ? fraction : fraction | (1UL << mantissaBits);
        int bias = special >> 1;
        int exponent = (biased == 0 ? 1 : biased) - bias - mantissaBits - BoundaryShift;
        byte* value = stackalloc byte[Capacity];
        byte* low = stackalloc byte[Capacity];
        byte* high = stackalloc byte[Capacity];
        ulong gap = fraction == 0 && biased > 1 ? NarrowGap : WideGap;
        int highLength = Expand(mantissa * ValueScale + WideGap, exponent, high);
        int length = highLength + 1;
        Align(mantissa * ValueScale, exponent, value, length);
        Align(mantissa * ValueScale - (mantissa == 0 ? 0 : gap), exponent, low, length);
        Align(mantissa * ValueScale + WideGap, exponent, high, length);
        int scale = exponent < 0 ? exponent : 0;
        if (negative)
        {
            sink.Append("-"u8);
        }

        if (letter == (byte)'F')
        {
            WriteFixed(ref sink, value, length, scale, precise ? precision : DefaultFixedDigits);
        }
        else if (letter != 0)
        {
            WriteScientific(ref sink, value, length, scale, precise ? precision : DefaultScientificDigits, letter);
        }
        else if (mantissa == 0)
        {
            sink.Append("0"u8);
        }
        else
        {
            WriteShortest(ref sink, value, low, high, length, scale, (mantissa & 1) == 0, positionalLimit);
        }
    }

    private static int Expand(ulong number, int exponent, byte* digits)
    {
        int length = 0;
        while (number != 0)
        {
            digits[length++] = (byte)(number % Radix);
            number /= Radix;
        }

        int remaining = exponent < 0 ? -exponent : exponent;
        int step = exponent < 0 ? FivesPerStep : TwosPerStep;
        while (remaining >= step)
        {
            length = Multiply(digits, length, exponent < 0 ? FiveToTheStep : 1UL << TwosPerStep);
            remaining -= step;
        }

        while (remaining > 0)
        {
            length = Multiply(digits, length, exponent < 0 ? 5UL : 2UL);
            remaining--;
        }

        return length;
    }

    private static int Multiply(byte* digits, int length, ulong factor)
    {
        ulong carry = 0;
        for (int i = 0; i < length; i++)
        {
            ulong product = digits[i] * factor + carry;
            digits[i] = (byte)(product % Radix);
            carry = product / Radix;
        }

        while (carry != 0)
        {
            digits[length++] = (byte)(carry % Radix);
            carry /= Radix;
        }

        return length;
    }

    private static void Align(ulong number, int exponent, byte* digits, int length)
    {
        int used = Expand(number, exponent, digits);
        for (int i = used; i < length; i++)
        {
            digits[i] = 0;
        }

        for (int i = 0; i < length / 2; i++)
        {
            byte swapped = digits[i];
            digits[i] = digits[length - 1 - i];
            digits[length - 1 - i] = swapped;
        }
    }

    private static int FirstSignificant(byte* digits, int length)
    {
        int first = 0;
        while (first < length - 1 && digits[first] == 0)
        {
            first++;
        }

        return first;
    }

    private static void Truncate(byte* source, int kept, int length, byte* result)
    {
        for (int i = 0; i < length; i++)
        {
            result[i] = i < kept ? source[i] : (byte)0;
        }
    }

    private static void Increment(byte* digits, int kept)
    {
        for (int i = kept - 1; i >= 0; i--)
        {
            if (digits[i] != Radix - 1)
            {
                digits[i]++;
                return;
            }

            digits[i] = 0;
        }
    }

    private static int Compare(byte* left, byte* right, int length)
    {
        for (int i = 0; i < length; i++)
        {
            if (left[i] != right[i])
            {
                return left[i] - right[i];
            }
        }

        return 0;
    }

    private static bool Within(byte* candidate, byte* low, byte* high, int length, bool inclusive)
    {
        int above = Compare(candidate, low, length);
        int below = Compare(high, candidate, length);
        return inclusive ? above >= 0 && below >= 0 : above > 0 && below > 0;
    }

    private static int RemainderAgainstHalf(byte* digits, int kept, int length)
    {
        if (kept >= length || digits[kept] < Halfway)
        {
            return -1;
        }

        if (digits[kept] > Halfway)
        {
            return 1;
        }

        for (int i = kept + 1; i < length; i++)
        {
            if (digits[i] != 0)
            {
                return 1;
            }
        }

        return 0;
    }

    private static void WriteShortest(ref _FmtSink sink, byte* value, byte* low, byte* high, int length, int scale, bool inclusive, int positionalLimit)
    {
        byte* down = stackalloc byte[Capacity];
        byte* up = stackalloc byte[Capacity];
        byte* chosen = down;
        for (int kept = FirstSignificant(value, length) + 1; kept <= length; kept++)
        {
            Truncate(value, kept, length, down);
            Truncate(value, kept, length, up);
            Increment(up, kept);
            bool lower = Within(down, low, high, length, inclusive);
            bool upper = Within(up, low, high, length, inclusive);
            if (lower || upper)
            {
                int half = RemainderAgainstHalf(value, kept, length);
                bool nearerUp = half > 0 || (half == 0 && (value[kept - 1] & 1) != 0);
                chosen = upper && (!lower || nearerUp) ? up : down;
                break;
            }
        }

        int first = FirstSignificant(chosen, length);
        int last = length - 1;
        while (last > first && chosen[last] == 0)
        {
            last--;
        }

        int power = length - 1 - first + scale;
        int count = last - first + 1;
        if (power >= LowestPositional && power < positionalLimit)
        {
            if (power < 0)
            {
                sink.Append("0."u8);
                sink.Repeat((byte)'0', -power - 1);
                AppendDigits(ref sink, chosen + first, count);
            }
            else if (count <= power + 1)
            {
                AppendDigits(ref sink, chosen + first, count);
                sink.Repeat((byte)'0', power + 1 - count);
            }
            else
            {
                AppendDigits(ref sink, chosen + first, power + 1);
                sink.Append("."u8);
                AppendDigits(ref sink, chosen + first + power + 1, count - power - 1);
            }
        }
        else
        {
            AppendDigits(ref sink, chosen + first, 1);
            if (count > 1)
            {
                sink.Append("."u8);
                AppendDigits(ref sink, chosen + first + 1, count - 1);
            }

            AppendExponent(ref sink, (byte)'E', power, GeneralExponentDigits);
        }
    }

    private static void WriteFixed(ref _FmtSink sink, byte* value, int length, int scale, int precision)
    {
        byte* rounded = stackalloc byte[Capacity];
        int units = length + scale;
        int kept = units + precision < length ? units + precision : length;
        Truncate(value, kept < 0 ? 0 : kept, length, rounded);
        if (kept >= 0 && kept < length && value[kept] >= Halfway)
        {
            Increment(rounded, kept);
        }

        int first = FirstSignificant(rounded, length);
        if (first < units)
        {
            AppendDigits(ref sink, rounded + first, units - first);
        }
        else
        {
            sink.Append("0"u8);
        }

        if (scale > 0)
        {
            sink.Repeat((byte)'0', scale);
        }

        if (precision > 0)
        {
            sink.Append("."u8);
            for (int i = units; i < units + precision; i++)
            {
                int digit = i >= 0 && i < length ? rounded[i] : 0;
                sink.Repeat((byte)('0' + digit), 1);
            }
        }
    }

    private static void WriteScientific(ref _FmtSink sink, byte* value, int length, int scale, int precision, byte letter)
    {
        byte* rounded = stackalloc byte[Capacity];
        int start = FirstSignificant(value, length);
        int kept = start + 1 + precision < length ? start + 1 + precision : length;
        Truncate(value, kept, length, rounded);
        if (kept < length && value[kept] >= Halfway)
        {
            Increment(rounded, kept);
        }

        int first = FirstSignificant(rounded, length);
        bool zero = rounded[first] == 0;
        AppendDigits(ref sink, rounded + first, 1);
        if (precision > 0)
        {
            sink.Append("."u8);
            for (int i = first + 1; i <= first + precision; i++)
            {
                int digit = i < length ? rounded[i] : 0;
                sink.Repeat((byte)('0' + digit), 1);
            }
        }

        AppendExponent(ref sink, letter, zero ? 0 : length - 1 - first + scale, ScientificExponentDigits);
    }

    private static void AppendDigits(ref _FmtSink sink, byte* digits, int count)
    {
        for (int i = 0; i < count; i++)
        {
            sink.Repeat((byte)('0' + digits[i]), 1);
        }
    }

    private static void AppendExponent(ref _FmtSink sink, byte letter, int power, int width)
    {
        sink.Repeat(letter, 1);
        sink.Repeat((byte)(power < 0 ? '-' : '+'), 1);
        int magnitude = power < 0 ? -power : power;
        byte* digits = stackalloc byte[Radix];
        int count = 0;
        do
        {
            digits[count++] = (byte)(magnitude % Radix);
            magnitude /= Radix;
        }
        while (magnitude != 0 || count < width);

        while (count > 0)
        {
            sink.Repeat((byte)('0' + digits[--count]), 1);
        }
    }
}

static unsafe class FloatTextTests
{
    private const int Room = 512;

    [Test]
    static Result DoublesWriteTheShortestRoundTrippingDigits()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("0", Assert.Ok(string.Format(buffer, $"{0.0}")).Try()).Try();
        Assert.Equal("-0", Assert.Ok(string.Format(buffer, $"{-0.0}")).Try()).Try();
        Assert.Equal("1", Assert.Ok(string.Format(buffer, $"{1.0}")).Try()).Try();
        Assert.Equal("1.5", Assert.Ok(string.Format(buffer, $"{1.5}")).Try()).Try();
        Assert.Equal("-2.25", Assert.Ok(string.Format(buffer, $"{-2.25}")).Try()).Try();
        Assert.Equal("0.1", Assert.Ok(string.Format(buffer, $"{0.1}")).Try()).Try();
        Assert.Equal("0.30000000000000004", Assert.Ok(string.Format(buffer, $"{0.1 + 0.2}")).Try()).Try();
        Assert.Equal("123456789012345", Assert.Ok(string.Format(buffer, $"{123456789012345.0}")).Try()).Try();
        Assert.Equal("0.0001", Assert.Ok(string.Format(buffer, $"{0.0001}")).Try()).Try();
        Assert.Equal("0.00001", Assert.Ok(string.Format(buffer, $"{0.00001}")).Try()).Try();
        Assert.Equal("1E-06", Assert.Ok(string.Format(buffer, $"{0.000001}")).Try()).Try();
        Assert.Equal("1E+15", Assert.Ok(string.Format(buffer, $"{1e15}")).Try()).Try();
        Assert.Equal("1.5E+15", Assert.Ok(string.Format(buffer, $"{1.5e15}")).Try()).Try();
        Assert.Equal("1.7976931348623157E+308", Assert.Ok(string.Format(buffer, $"{1.7976931348623157e308}")).Try()).Try();
        Assert.Equal("5E-324", Assert.Ok(string.Format(buffer, $"{4.9e-324}")).Try()).Try();
        Assert.Equal("Infinity", Assert.Ok(string.Format(buffer, $"{double.PositiveInfinity}")).Try()).Try();
        Assert.Equal("-Infinity", Assert.Ok(string.Format(buffer, $"{double.NegativeInfinity}")).Try()).Try();
        return Assert.Equal("NaN", Assert.Ok(string.Format(buffer, $"{double.NaN}")).Try());
    }

    [Test]
    static Result SinglesSwitchToScientificNotationAtSevenDigits()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("0.1", Assert.Ok(string.Format(buffer, $"{0.1f}")).Try()).Try();
        Assert.Equal("1234567", Assert.Ok(string.Format(buffer, $"{1234567f}")).Try()).Try();
        Assert.Equal("1E+07", Assert.Ok(string.Format(buffer, $"{1e7f}")).Try()).Try();
        Assert.Equal("3.4028235E+38", Assert.Ok(string.Format(buffer, $"{3.4028235e38f}")).Try()).Try();
        Assert.Equal("-Infinity", Assert.Ok(string.Format(buffer, $"{float.NegativeInfinity}")).Try()).Try();
        return Assert.Equal("NaN", Assert.Ok(string.Format(buffer, $"{float.NaN}")).Try());
    }

    [Test]
    static Result FixedPointRoundsTiesAwayFromZero()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        double pi = 3.14159265358979;
        Assert.Equal("3.14", Assert.Ok(string.Format(buffer, $"{pi:F2}")).Try()).Try();
        Assert.Equal("3", Assert.Ok(string.Format(buffer, $"{pi:F0}")).Try()).Try();
        Assert.Equal("3.1416", Assert.Ok(string.Format(buffer, $"{pi:F4}")).Try()).Try();
        Assert.Equal("3", Assert.Ok(string.Format(buffer, $"{2.5:F0}")).Try()).Try();
        Assert.Equal("4", Assert.Ok(string.Format(buffer, $"{3.5:F0}")).Try()).Try();
        Assert.Equal("-3", Assert.Ok(string.Format(buffer, $"{-2.5:F0}")).Try()).Try();
        Assert.Equal("0.13", Assert.Ok(string.Format(buffer, $"{0.125:F2}")).Try()).Try();
        Assert.Equal("1.000", Assert.Ok(string.Format(buffer, $"{1.0:F3}")).Try()).Try();
        Assert.Equal("10", Assert.Ok(string.Format(buffer, $"{9.99:F0}")).Try()).Try();
        Assert.Equal("0.00", Assert.Ok(string.Format(buffer, $"{0.001:F2}")).Try()).Try();
        Assert.Equal("1.50", Assert.Ok(string.Format(buffer, $"{1.5f:F2}")).Try()).Try();
        return Assert.Equal("Infinity", Assert.Ok(string.Format(buffer, $"{double.PositiveInfinity:F2}")).Try());
    }

    [Test]
    static Result ScientificSpecifiersWriteDigitsAndExponent()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        Assert.Equal("1.235E+004", Assert.Ok(string.Format(buffer, $"{12345.678:E3}")).Try()).Try();
        Assert.Equal("1.235e+004", Assert.Ok(string.Format(buffer, $"{12345.678:e3}")).Try()).Try();
        Assert.Equal("1.000000E+000", Assert.Ok(string.Format(buffer, $"{1.0:E}")).Try()).Try();
        Assert.Equal("1.5E-003", Assert.Ok(string.Format(buffer, $"{0.0015:E1}")).Try()).Try();
        return Assert.Equal("-1E+002", Assert.Ok(string.Format(buffer, $"{-100.0:E0}")).Try());
    }

    [Test]
    static Result ParsingGivesBackWhatFormattingWrote()
    {
        byte* storage = stackalloc byte[Room];
        var buffer = new Span<byte>(storage, Room);
        double* values = stackalloc double[] { 0.1, 1.0 / 3.0, 123456.789, 1e-7, 6.02214076e23, 4.9e-324, 1.7976931348623157e308 };
        for (int i = 0; i < 7; i++)
        {
            double value = values[i];
            string text = Assert.Ok(string.Format(buffer, $"{value}")).Try();
            Assert.Equal(value, Assert.Ok(double.Parse(text)).Try()).Try();
        }

        float single = 16777216.5f;
        string singleText = Assert.Ok(string.Format(buffer, $"{single}")).Try();
        return Assert.Equal(single, Assert.Ok(float.Parse(singleText)).Try());
    }
}
