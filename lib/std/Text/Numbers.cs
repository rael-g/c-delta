using System;
using System.Numerics;

namespace Std;

internal static class Numbers
{
    private const ulong Radix = 10;
    private const int WideSignBit = 127;
    private const byte FirstControl = 0x09;
    private const byte LastControl = 0x0D;
    private const byte Space = 0x20;

    public static ReadOnlySpan<byte> Trimmed(ReadOnlySpan<byte> text)
    {
        int start = 0;
        int end = text.Length;
        while (start < end && IsBlank(text[start]))
        {
            start++;
        }

        while (end > start && IsBlank(text[end - 1]))
        {
            end--;
        }

        return text.Slice(start, end - start);
    }

    public static bool IsDigit(byte value) => value >= (byte)'0' && value <= (byte)'9';

    public static Result<bool, TextError> Boolean(string value)
    {
        ReadOnlySpan<byte> text = Trimmed(value);
        if (Ascii.EqualsIgnoreCase(text, "true"u8))
        {
            return true;
        }

        if (Ascii.EqualsIgnoreCase(text, "false"u8))
        {
            return false;
        }

        return TextError.InvalidFormat;
    }

    private const int SingleMantissaBits = 23;
    private const int SingleExponentBits = 8;
    private const int DoubleMantissaBits = 52;
    private const int DoubleExponentBits = 11;

    public static Result<T, TextError> IntegerAs<TInteger, T>(string s) where TInteger : IBinaryInteger<TInteger>
    {
        Result<TInteger, TextError> parsed = Integer<TInteger>(s);
        return Unsafe.As<Result<TInteger, TextError>, Result<T, TextError>>(ref parsed);
    }

    public static Result<T, TextError> Single<T>(string s)
    {
        uint bits = (uint)FloatParser.Bits(s, SingleMantissaBits, SingleExponentBits).Try();
        return Unsafe.As<uint, T>(ref bits);
    }

    public static Result<T, TextError> Double<T>(string s)
    {
        ulong bits = (ulong)FloatParser.Bits(s, DoubleMantissaBits, DoubleExponentBits).Try();
        return Unsafe.As<ulong, T>(ref bits);
    }

    public static Result<T, TextError> Integer<T>(string s) where T : IBinaryInteger<T>
    {
        ReadOnlySpan<byte> text = Trimmed(s);
        bool negative = text.Length > 0 && text[0] == (byte)'-';
        if (negative || (text.Length > 0 && text[0] == (byte)'+'))
        {
            text = text.Slice(1);
        }

        if (text.Length == 0)
        {
            return TextError.InvalidFormat;
        }

        for (int i = 0; i < text.Length; i++)
        {
            if (!IsDigit(text[i]))
            {
                return TextError.InvalidFormat;
            }
        }

        if (Unsafe.SizeOf<T>() == WideChecked.Width)
        {
            return Wide<T>(text, negative);
        }

        return Narrow<T>(text, negative);
    }

    private static bool IsBlank(byte value) => value == Space || (value >= FirstControl && value <= LastControl);

    private static Result<T, TextError> Narrow<T>(ReadOnlySpan<byte> digits, bool negative) where T : IBinaryInteger<T>
    {
        ulong magnitude = 0;
        for (int i = 0; i < digits.Length; i++)
        {
            ulong digit = (ulong)(digits[i] - (byte)'0');
            if (magnitude > (ulong.MaxValue - digit) / Radix)
            {
                return TextError.Overflow;
            }

            magnitude = magnitude * Radix + digit;
        }

        if (!negative || magnitude == 0)
        {
            return Fitted(Integers.FromUnsigned<T>(magnitude));
        }

        if (magnitude > (ulong)long.MaxValue + 1)
        {
            return TextError.Overflow;
        }

        if (!TypeInfo.Of<T>().Signed)
        {
            return TextError.Overflow;
        }

        return Fitted(Integers.FromSigned<T>(unchecked((long)(0UL - magnitude))));
    }

    private static Result<T, TextError> Wide<T>(ReadOnlySpan<byte> digits, bool negative) where T : IBinaryInteger<T>
    {
        UInt128 magnitude = (UInt128)0;
        UInt128 radix = (UInt128)Radix;
        for (int i = 0; i < digits.Length; i++)
        {
            UInt128 digit = (UInt128)(ulong)(digits[i] - (byte)'0');
            if (magnitude > (UInt128.MaxValue - digit) / radix)
            {
                return TextError.Overflow;
            }

            magnitude = magnitude * radix + digit;
        }

        if (!negative || magnitude == (UInt128)0)
        {
            return Fitted(WideChecked.Convert<T, UInt128>(magnitude));
        }

        if (!TypeInfo.Of<T>().Signed || magnitude > unchecked((UInt128)1 << WideSignBit))
        {
            return TextError.Overflow;
        }

        return Fitted(WideChecked.Convert<T, Int128>(unchecked((Int128)((UInt128)0 - magnitude))));
    }

    private static Result<T, TextError> Fitted<T>(Result<T, MathError> converted) where T : IBinaryInteger<T>
    {
        if (!converted.TryGet(out T value, out _))
        {
            return TextError.Overflow;
        }

        return value;
    }
}

static class NumbersTests
{
    [Test]
    static Result TrimmedRemovesBlanksAtBothEnds()
    {
        Assert.True(Mem.Eql(Numbers.Trimmed(" \t12\r\n"u8), "12"u8)).Try();
        Assert.Equal(0, Numbers.Trimmed("   "u8).Length).Try();
        Assert.Equal(0, Numbers.Trimmed(default(ReadOnlySpan<byte>)).Length).Try();
        return Assert.True(Mem.Eql(Numbers.Trimmed("a b"u8), "a b"u8));
    }

    [Test]
    static Result IsDigitAcceptsOnlyAsciiDigits()
    {
        Assert.True(Numbers.IsDigit((byte)'0')).Try();
        Assert.True(Numbers.IsDigit((byte)'9')).Try();
        Assert.False(Numbers.IsDigit((byte)'/')).Try();
        Assert.False(Numbers.IsDigit((byte)':')).Try();
        return Assert.False(Numbers.IsDigit((byte)'a'));
    }

    [Test]
    static Result BooleanParsesTrueAndFalse()
    {
        Assert.True(Assert.Ok(Numbers.Boolean("TRUE")).Try()).Try();
        Assert.False(Assert.Ok(Numbers.Boolean(" False ")).Try()).Try();
        return Assert.Error(TextError.InvalidFormat, Numbers.Boolean("maybe"));
    }
}
