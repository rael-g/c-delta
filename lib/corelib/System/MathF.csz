using System.Runtime.InteropServices;

namespace System;

/// <summary>Mathematical functions on <c>float</c>, computed by C99 <c>&lt;math.h&gt;</c>; <c>Abs</c>, <c>Min</c> and <c>Max</c> follow .NET.</summary>
public static class MathF
{
    /// <summary>The ratio of the circumference of a circle to its diameter.</summary>
    public const float PI = 3.14159265358979323846f;
    /// <summary>The base of the natural logarithm.</summary>
    public const float E = 2.7182818284590452354f;
    /// <summary>The ratio of the circumference of a circle to its radius.</summary>
    public const float Tau = 6.28318530717958647692f;

    /// <summary>Returns the angle whose cosine is <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "acosf")]
    public static extern float Acos(float x);

    /// <summary>Returns the hyperbolic arc cosine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "acoshf")]
    public static extern float Acosh(float x);

    /// <summary>Returns the angle whose sine is <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "asinf")]
    public static extern float Asin(float x);

    /// <summary>Returns the hyperbolic arc sine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "asinhf")]
    public static extern float Asinh(float x);

    /// <summary>Returns the angle whose tangent is <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "atanf")]
    public static extern float Atan(float x);

    /// <summary>Returns the hyperbolic arc tangent of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "atanhf")]
    public static extern float Atanh(float x);

    /// <summary>Returns the cube root of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "cbrtf")]
    public static extern float Cbrt(float x);

    /// <summary>Returns the smallest integer not less than <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "ceilf")]
    public static extern float Ceiling(float x);

    /// <summary>Returns the cosine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "cosf")]
    public static extern float Cos(float x);

    /// <summary>Returns the hyperbolic cosine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "coshf")]
    public static extern float Cosh(float x);

    /// <summary>Returns e raised to <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "expf")]
    public static extern float Exp(float x);

    /// <summary>Returns the largest integer not greater than <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "floorf")]
    public static extern float Floor(float x);

    /// <summary>Returns the natural logarithm of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "logf")]
    public static extern float Log(float x);

    /// <summary>Returns the base 10 logarithm of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "log10f")]
    public static extern float Log10(float x);

    /// <summary>Returns the base 2 logarithm of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "log2f")]
    public static extern float Log2(float x);

    /// <summary>Returns the nearest integer to, ties to even, <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "rintf")]
    public static extern float Round(float x);

    /// <summary>Returns the sine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "sinf")]
    public static extern float Sin(float x);

    /// <summary>Returns the hyperbolic sine of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "sinhf")]
    public static extern float Sinh(float x);

    /// <summary>Returns the square root of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "sqrtf")]
    public static extern float Sqrt(float x);

    /// <summary>Returns the tangent of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "tanf")]
    public static extern float Tan(float x);

    /// <summary>Returns the hyperbolic tangent of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "tanhf")]
    public static extern float Tanh(float x);

    /// <summary>Returns the integer part of <c>x</c>.</summary>
    [DllImport("m", EntryPoint = "truncf")]
    public static extern float Truncate(float x);

    /// <summary>Returns the angle whose tangent is the quotient of <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "atan2f")]
    public static extern float Atan2(float x, float y);

    /// <summary>Returns the first raised to the second, <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "powf")]
    public static extern float Pow(float x, float y);

    /// <summary>Returns the magnitude of the first with the sign of the second, <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "copysignf")]
    public static extern float CopySign(float x, float y);

    /// <summary>Returns the IEEE 754 remainder of the first divided by the second, <c>x</c> and <c>y</c>.</summary>
    [DllImport("m", EntryPoint = "remainderf")]
    public static extern float IEEERemainder(float x, float y);

    /// <summary>Returns the absolute value of <c>value</c>.</summary>
    [DllImport("m", EntryPoint = "fabsf")]
    public static extern float Abs(float value);

    /// <summary>Returns <c>x</c> times <c>y</c> plus <c>z</c>, rounded once.</summary>
    [DllImport("m", EntryPoint = "fmaf")]
    public static extern float FusedMultiplyAdd(float x, float y, float z);

    /// <summary>Returns <c>x</c> times 2 raised to <c>n</c>.</summary>
    [DllImport("m", EntryPoint = "scalbnf")]
    public static extern float ScaleB(float x, int n);

    /// <summary>Returns the binary exponent of <c>x</c> as an integer.</summary>
    [DllImport("m", EntryPoint = "ilogbf")]
    public static extern int ILogB(float x);

    /// <summary>Returns the smaller of <c>x</c> and <c>y</c>; a NaN gives NaN and <c>-0</c> is smaller than <c>0</c>.</summary>
    public static float Min(float x, float y) => throw null;

    /// <summary>Returns the larger of <c>x</c> and <c>y</c>; a NaN gives NaN and <c>0</c> is larger than <c>-0</c>.</summary>
    public static float Max(float x, float y) => throw null;
}
