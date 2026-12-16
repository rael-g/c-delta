using System.Runtime.InteropServices;

namespace System;

/// <summary>Mathematical functions, computed by C99 <c>&lt;math.h&gt;</c>, and the integer and float forms of <c>Abs</c>, <c>Min</c>, <c>Max</c>, <c>Clamp</c> and <c>Sign</c>.</summary>
public static class Math
{
    /// <summary>The ratio of the circumference of a circle to its diameter.</summary>
    public const double PI = 3.14159265358979323846;
    /// <summary>The base of the natural logarithm.</summary>
    public const double E = 2.7182818284590452354;
    /// <summary>The ratio of the circumference of a circle to its radius.</summary>
    public const double Tau = 6.28318530717958647692;

    /// <summary>Returns the angle whose cosine is <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "acos")]
    public static extern double Acos(double x);

    /// <summary>Returns the hyperbolic arc cosine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "acosh")]
    public static extern double Acosh(double x);

    /// <summary>Returns the angle whose sine is <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "asin")]
    public static extern double Asin(double x);

    /// <summary>Returns the hyperbolic arc sine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "asinh")]
    public static extern double Asinh(double x);

    /// <summary>Returns the angle whose tangent is <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "atan")]
    public static extern double Atan(double x);

    /// <summary>Returns the hyperbolic arc tangent of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "atanh")]
    public static extern double Atanh(double x);

    /// <summary>Returns the cube root of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "cbrt")]
    public static extern double Cbrt(double x);

    /// <summary>Returns the smallest integer not less than <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "ceil")]
    public static extern double Ceiling(double x);

    /// <summary>Returns the cosine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "cos")]
    public static extern double Cos(double x);

    /// <summary>Returns the hyperbolic cosine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "cosh")]
    public static extern double Cosh(double x);

    /// <summary>Returns e raised to <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "exp")]
    public static extern double Exp(double x);

    /// <summary>Returns the largest integer not greater than <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "floor")]
    public static extern double Floor(double x);

    /// <summary>Returns the natural logarithm of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "log")]
    public static extern double Log(double x);

    /// <summary>Returns the base 10 logarithm of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "log10")]
    public static extern double Log10(double x);

    /// <summary>Returns the base 2 logarithm of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "log2")]
    public static extern double Log2(double x);

    /// <summary>Returns the nearest integer to, ties to even, <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "rint")]
    public static extern double Round(double x);

    /// <summary>Returns the sine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "sin")]
    public static extern double Sin(double x);

    /// <summary>Returns the hyperbolic sine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "sinh")]
    public static extern double Sinh(double x);

    /// <summary>Returns the square root of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "sqrt")]
    public static extern double Sqrt(double x);

    /// <summary>Returns the tangent of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "tan")]
    public static extern double Tan(double x);

    /// <summary>Returns the hyperbolic tangent of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "tanh")]
    public static extern double Tanh(double x);

    /// <summary>Returns the integer part of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "trunc")]
    public static extern double Truncate(double x);

    /// <summary>Returns the angle whose tangent is the quotient of <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "atan2")]
    public static extern double Atan2(double x, double y);

    /// <summary>Returns the first raised to the second, <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "pow")]
    public static extern double Pow(double x, double y);

    /// <summary>Returns the magnitude of the first with the sign of the second, <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "copysign")]
    public static extern double CopySign(double x, double y);

    /// <summary>Returns the IEEE 754 remainder of the first divided by the second, <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "remainder")]
    public static extern double IEEERemainder(double x, double y);

    /// <summary>Returns the absolute value of <c>value</c>.</summary>
    [DllImport("m", EntryPoint = "fabs")]
    public static extern double Abs(double value);

    /// <summary>Returns the absolute value of <c>value</c>.</summary>
    [DllImport("m", EntryPoint = "fabsf")]
    public static extern float Abs(float value);

    /// <summary>Returns the absolute value of <c>value</c>; the minimum of the type overflows as the arithmetic of the context does.</summary>
    public static sbyte Abs(sbyte value) => throw null;

    /// <summary>Returns the absolute value of <c>value</c>; the minimum of the type overflows as the arithmetic of the context does.</summary>
    public static short Abs(short value) => throw null;

    /// <summary>Returns the absolute value of <c>value</c>; the minimum of the type overflows as the arithmetic of the context does.</summary>
    public static int Abs(int value) => throw null;

    /// <summary>Returns the absolute value of <c>value</c>; the minimum of the type overflows as the arithmetic of the context does.</summary>
    public static long Abs(long value) => throw null;

    /// <summary>Returns the absolute value of <c>value</c>; the minimum of the type overflows as the arithmetic of the context does.</summary>
    public static nint Abs(nint value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>.</summary>
    public static int Sign(sbyte value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>.</summary>
    public static int Sign(short value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>.</summary>
    public static int Sign(int value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>.</summary>
    public static int Sign(long value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>.</summary>
    public static int Sign(nint value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>; a NaN is a panic.</summary>
    public static int Sign(float value) => throw null;

    /// <summary>Returns -1, 0 or 1 for a negative, zero or positive <c>value</c>; a NaN is a panic.</summary>
    public static int Sign(double value) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static sbyte Min(sbyte x, sbyte y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static sbyte Max(sbyte x, sbyte y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static sbyte Clamp(sbyte value, sbyte min, sbyte max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static short Min(short x, short y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static short Max(short x, short y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static short Clamp(short value, short min, short max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static int Min(int x, int y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static int Max(int x, int y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static int Clamp(int value, int min, int max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static long Min(long x, long y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static long Max(long x, long y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static long Clamp(long value, long min, long max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static nint Min(nint x, nint y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static nint Max(nint x, nint y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static nint Clamp(nint value, nint min, nint max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static byte Min(byte x, byte y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static byte Max(byte x, byte y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static byte Clamp(byte value, byte min, byte max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static ushort Min(ushort x, ushort y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static ushort Max(ushort x, ushort y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static ushort Clamp(ushort value, ushort min, ushort max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static uint Min(uint x, uint y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static uint Max(uint x, uint y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static uint Clamp(uint value, uint min, uint max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static ulong Min(ulong x, ulong y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static ulong Max(ulong x, ulong y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static ulong Clamp(ulong value, ulong min, ulong max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static nuint Min(nuint x, nuint y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static nuint Max(nuint x, nuint y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static nuint Clamp(nuint value, nuint min, nuint max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static float Min(float x, float y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static float Max(float x, float y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static float Clamp(float value, float min, float max) => throw null;

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static double Min(double x, double y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; for floats a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static double Max(double x, double y) => throw null;

    /// <summary>Returns <c>value</c> limited to <c>min</c> and <c>max</c>; a <c>min</c> above <c>max</c> is a panic.</summary>
    public static double Clamp(double value, double min, double max) => throw null;

    /// <summary>Returns <c>x</c> times <c>y</c> plus <c>z</c>, rounded once.</summary>
    [DllImport("m", EntryPoint = "fma")]
    public static extern double FusedMultiplyAdd(double x, double y, double z);

    /// <summary>Returns <c>x</c> times 2 raised to <c>n</c>.</summary>
    [DllImport("m", EntryPoint = "scalbn")]
    public static extern double ScaleB(double x, int n);

    /// <summary>Returns the binary exponent of <c>x</c> as an integer.</summary>
    [DllImport("m", EntryPoint = "ilogb")]
    public static extern int ILogB(double x);

}
