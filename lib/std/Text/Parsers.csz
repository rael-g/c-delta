using System;
using System.Numerics;

namespace Std;

/// <summary>Operations on text and its conversions.</summary>
public static partial class Text
{
    extension<T>(T) where T : INumber<T>
    {
        /// <summary>Parses <c>s</c> as the integer or float type <c>T</c> in the invariant culture; <c>InvalidFormat</c> for any other text and <c>Overflow</c> for an integer out of range; any other <c>T</c> is a compile error.</summary>
        [CompileErrorAtCaller]
        public static Result<T, TextError> Parse(string s)
        {
            if (TypeInfo.Of<T>().Kind == TypeKind.Int)
            {
                if (TypeInfo.Of<T>().Signed)
                {
                    if (TypeInfo.Of<T>().Size == 1) return Numbers.IntegerAs<sbyte, T>(s);
                    if (TypeInfo.Of<T>().Size == 2) return Numbers.IntegerAs<short, T>(s);
                    if (TypeInfo.Of<T>().Size == 4) return Numbers.IntegerAs<int, T>(s);
                    if (TypeInfo.Of<T>().Size == 8) return Numbers.IntegerAs<long, T>(s);
                    return Numbers.IntegerAs<Int128, T>(s);
                }

                if (TypeInfo.Of<T>().Size == 1) return Numbers.IntegerAs<byte, T>(s);
                if (TypeInfo.Of<T>().Size == 2) return Numbers.IntegerAs<ushort, T>(s);
                if (TypeInfo.Of<T>().Size == 4) return Numbers.IntegerAs<uint, T>(s);
                if (TypeInfo.Of<T>().Size == 8) return Numbers.IntegerAs<ulong, T>(s);
                return Numbers.IntegerAs<UInt128, T>(s);
            }
            else if (TypeInfo.Of<T>() == TypeInfo.Of<float>())
            {
                return Numbers.Single<T>(s);
            }
            else if (TypeInfo.Of<T>() == TypeInfo.Of<double>())
            {
                return Numbers.Double<T>(s);
            }
            else
            {
                Intrinsics.CompileError("Parse takes an integer or float type"u8);
                return default;
            }
        }
    }

    extension(bool)
    {
        /// <summary>Parses <c>value</c> as <c>True</c> or <c>False</c>, ignoring ASCII case and surrounding white space.</summary>
        public static Result<bool, TextError> Parse(string value) => Numbers.Boolean(value);
    }
}

static class ParserTests
{
    private static bool Same(double left, double right) => left == right;

    [Test]
    static Result IntegersParseWithSignAndSurroundingWhiteSpace()
    {
        Assert.Equal(42, Assert.Ok(int.Parse("42")).Try()).Try();
        Assert.Equal(-42, Assert.Ok(int.Parse("-42")).Try()).Try();
        Assert.Equal(42, Assert.Ok(int.Parse("+42")).Try()).Try();
        Assert.Equal(7, Assert.Ok(int.Parse(" \t\r\n\u000b\u000c7 \n")).Try()).Try();
        Assert.Equal(0, Assert.Ok(int.Parse("0")).Try()).Try();
        Assert.Equal(0, Assert.Ok(int.Parse("-0")).Try()).Try();
        Assert.Equal(12, Assert.Ok(int.Parse("0012")).Try()).Try();
        Assert.Equal(long.MaxValue, Assert.Ok(long.Parse("9223372036854775807")).Try()).Try();
        Assert.Equal(long.MinValue, Assert.Ok(long.Parse("-9223372036854775808")).Try()).Try();
        Assert.Equal(ulong.MaxValue, Assert.Ok(ulong.Parse("18446744073709551615")).Try()).Try();
        Assert.Equal((byte)255, Assert.Ok(byte.Parse("255")).Try()).Try();
        Assert.Equal((sbyte)-128, Assert.Ok(sbyte.Parse("-128")).Try()).Try();
        Assert.Equal((short)-300, Assert.Ok(short.Parse("-300")).Try()).Try();
        Assert.Equal((ushort)65535, Assert.Ok(ushort.Parse("65535")).Try()).Try();
        Assert.Equal(uint.MaxValue, Assert.Ok(uint.Parse("4294967295")).Try()).Try();
        return Assert.Equal(int.MinValue, Assert.Ok(int.Parse("-2147483648")).Try());
    }

    [Test]
    static Result IntegersReportOverflowAtTheEdgesOfTheirRange()
    {
        Assert.Error(TextError.Overflow, int.Parse("2147483648")).Try();
        Assert.Error(TextError.Overflow, int.Parse("-2147483649")).Try();
        Assert.Error(TextError.Overflow, sbyte.Parse("128")).Try();
        Assert.Error(TextError.Overflow, sbyte.Parse("-129")).Try();
        Assert.Error(TextError.Overflow, byte.Parse("256")).Try();
        Assert.Error(TextError.Overflow, ushort.Parse("65536")).Try();
        Assert.Error(TextError.Overflow, uint.Parse("4294967296")).Try();
        Assert.Error(TextError.Overflow, long.Parse("9223372036854775808")).Try();
        Assert.Error(TextError.Overflow, ulong.Parse("18446744073709551616")).Try();
        return Assert.Error(TextError.Overflow, uint.Parse("-1"));
    }

    [Test]
    static Result IntegersReportInvalidFormat()
    {
        Assert.Error(TextError.InvalidFormat, int.Parse("")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("   ")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("-")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("+")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("1 2")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("1,000")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("12x")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("x12")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("1.5")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("--1")).Try();
        Assert.Error(TextError.InvalidFormat, int.Parse("0x10")).Try();
        return Assert.Error(TextError.InvalidFormat, int.Parse("\u0663"));
    }

    [Test]
    static Result Int128AndUInt128Parse()
    {
        Assert.Equal((Int128)(-5), Assert.Ok(Int128.Parse("-5")).Try()).Try();
        Assert.Equal((UInt128)5, Assert.Ok(UInt128.Parse("5")).Try()).Try();
        Assert.Error(TextError.Overflow, UInt128.Parse("340282366920938463463374607431768211456")).Try();
        return Assert.Error(TextError.InvalidFormat, Int128.Parse("x"));
    }

    [Test]
    static Result DoublesParseDecimalsExponentsAndThousands()
    {
        Assert.Equal(1.5, Assert.Ok(double.Parse("1.5")).Try()).Try();
        Assert.Equal(-0.25, Assert.Ok(double.Parse(" -0.25 ")).Try()).Try();
        Assert.Equal(1500.0, Assert.Ok(double.Parse("1.5e3")).Try()).Try();
        Assert.Equal(0.015, Assert.Ok(double.Parse("1.5E-2")).Try()).Try();
        Assert.Equal(1234567.0, Assert.Ok(double.Parse("1,234,567")).Try()).Try();
        Assert.Equal(3.0, Assert.Ok(double.Parse("+3")).Try()).Try();
        Assert.Equal(0.1, Assert.Ok(double.Parse(".1")).Try()).Try();
        Assert.Equal(5.0, Assert.Ok(double.Parse("5.")).Try()).Try();
        Assert.Equal(0.1 + 0.2, Assert.Ok(double.Parse("0.30000000000000004")).Try()).Try();
        Assert.Equal(1.7976931348623157e308, Assert.Ok(double.Parse("1.7976931348623157e308")).Try()).Try();
        Assert.Equal(5e-324, Assert.Ok(double.Parse("5e-324")).Try()).Try();
        return Assert.Equal(0.0, Assert.Ok(double.Parse("1e-400")).Try());
    }

    [Test]
    static Result FloatsParseAtSinglePrecision()
    {
        Assert.Equal(1.5f, Assert.Ok(float.Parse("1.5")).Try()).Try();
        Assert.Equal(0.1f, Assert.Ok(float.Parse("0.1")).Try()).Try();
        Assert.Equal(3.4028235e38f, Assert.Ok(float.Parse("3.4028235e38")).Try()).Try();
        Assert.Equal(float.PositiveInfinity, Assert.Ok(float.Parse("1e39")).Try()).Try();
        return Assert.Equal(-2.0f, Assert.Ok(float.Parse("-2")).Try());
    }

    [Test]
    static Result FloatsParseInfinityAndNaNIgnoringAsciiCase()
    {
        Assert.Equal(double.PositiveInfinity, Assert.Ok(double.Parse("Infinity")).Try()).Try();
        Assert.Equal(double.NegativeInfinity, Assert.Ok(double.Parse("-INFINITY")).Try()).Try();
        double nan = Assert.Ok(double.Parse(" nan ")).Try();
        Assert.False(Same(nan, nan)).Try();
        Assert.Equal(double.PositiveInfinity, Assert.Ok(double.Parse("1e999")).Try()).Try();
        return Assert.Equal(double.NegativeInfinity, Assert.Ok(double.Parse("-1e999")).Try());
    }

    [Test]
    static Result FloatsReportInvalidFormat()
    {
        Assert.Error(TextError.InvalidFormat, double.Parse("")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse(".")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("-")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("e5")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("1e")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("1e+")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("1.2.3")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("abc")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("1 2")).Try();
        Assert.Error(TextError.InvalidFormat, double.Parse("inf")).Try();
        return Assert.Error(TextError.InvalidFormat, float.Parse("+-1"));
    }

    [Test]
    static Result BooleansParseIgnoringAsciiCaseAndWhiteSpace()
    {
        Assert.True(Assert.Ok(bool.Parse("True")).Try()).Try();
        Assert.True(Assert.Ok(bool.Parse(" true\n")).Try()).Try();
        Assert.False(Assert.Ok(bool.Parse("FALSE")).Try()).Try();
        Assert.False(Assert.Ok(bool.Parse("\tfAlSe")).Try()).Try();
        Assert.Error(TextError.InvalidFormat, bool.Parse("")).Try();
        Assert.Error(TextError.InvalidFormat, bool.Parse("yes")).Try();
        Assert.Error(TextError.InvalidFormat, bool.Parse("1")).Try();
        return Assert.Error(TextError.InvalidFormat, bool.Parse("tru"));
    }
}
