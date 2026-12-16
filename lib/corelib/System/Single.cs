using System.Numerics;

namespace System;

/// <summary>The <c>float</c> type, a 32-bit IEEE 754 float.</summary>
public struct Single : INumber<float>
{
    /// <summary>Not a number.</summary>
    public const float NaN = 0.0f / 0.0f;
    /// <summary>Positive infinity.</summary>
    public const float PositiveInfinity = 1.0f / 0.0f;
    /// <summary>Negative infinity.</summary>
    public const float NegativeInfinity = -1.0f / 0.0f;

    /// <summary>Returns whether <c>value</c> is not a number.</summary>
    public static bool IsNaN(float value) => throw null;

    /// <summary>Returns whether <c>value</c> is positive or negative infinity.</summary>
    public static bool IsInfinity(float value) => throw null;

    /// <summary>Returns whether <c>value</c> is neither infinite nor not a number.</summary>
    public static bool IsFinite(float value) => throw null;

    /// <summary>Returns whether the sign bit of <c>value</c> is set, which is true for <c>-0</c>.</summary>
    public static bool IsNegative(float value) => throw null;

    static float IAdditionOperators<float,float,float>.operator +(float left, float right) => throw null;

    static float ISubtractionOperators<float,float,float>.operator -(float left, float right) => throw null;

    static float IMultiplyOperators<float,float,float>.operator *(float left, float right) => throw null;

    static float IDivisionOperators<float,float,float>.operator /(float left, float right) => throw null;

    static bool IEqualityOperators<float, float, bool>.operator ==(float left, float right) => throw null;

    static bool IEqualityOperators<float, float, bool>.operator !=(float left, float right) => throw null;

    static bool IComparisonOperators<float, float, bool>.operator <(float left, float right) => throw null;

    static bool IComparisonOperators<float, float, bool>.operator >(float left, float right) => throw null;

    static bool IComparisonOperators<float, float, bool>.operator <=(float left, float right) => throw null;

    static bool IComparisonOperators<float, float, bool>.operator >=(float left, float right) => throw null;

    static float IAdditiveIdentity<float, float>.AdditiveIdentity => throw null;

    static float IMultiplicativeIdentity<float, float>.MultiplicativeIdentity => throw null;

    static float INumberBase<float>.One => throw null;

    static float INumberBase<float>.Zero => throw null;
}
