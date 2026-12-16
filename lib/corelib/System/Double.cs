using System.Numerics;

namespace System;

/// <summary>The <c>double</c> type, a 64-bit IEEE 754 float.</summary>
public struct Double : INumber<double>
{
    /// <summary>Not a number.</summary>
    public const double NaN = 0.0 / 0.0;
    /// <summary>Positive infinity.</summary>
    public const double PositiveInfinity = 1.0 / 0.0;
    /// <summary>Negative infinity.</summary>
    public const double NegativeInfinity = -1.0 / 0.0;

    /// <summary>Returns whether <c>value</c> is not a number.</summary>
    public static bool IsNaN(double value) => throw null;

    /// <summary>Returns whether <c>value</c> is positive or negative infinity.</summary>
    public static bool IsInfinity(double value) => throw null;

    /// <summary>Returns whether <c>value</c> is neither infinite nor not a number.</summary>
    public static bool IsFinite(double value) => throw null;

    /// <summary>Returns whether the sign bit of <c>value</c> is set, which is true for <c>-0</c>.</summary>
    public static bool IsNegative(double value) => throw null;

    static double IAdditionOperators<double,double,double>.operator +(double left, double right) => throw null;

    static double ISubtractionOperators<double,double,double>.operator -(double left, double right) => throw null;

    static double IMultiplyOperators<double,double,double>.operator *(double left, double right) => throw null;

    static double IDivisionOperators<double,double,double>.operator /(double left, double right) => throw null;

    static bool IEqualityOperators<double, double, bool>.operator ==(double left, double right) => throw null;

    static bool IEqualityOperators<double, double, bool>.operator !=(double left, double right) => throw null;

    static bool IComparisonOperators<double, double, bool>.operator <(double left, double right) => throw null;

    static bool IComparisonOperators<double, double, bool>.operator >(double left, double right) => throw null;

    static bool IComparisonOperators<double, double, bool>.operator <=(double left, double right) => throw null;

    static bool IComparisonOperators<double, double, bool>.operator >=(double left, double right) => throw null;

    static double IAdditiveIdentity<double, double>.AdditiveIdentity => throw null;

    static double IMultiplicativeIdentity<double, double>.MultiplicativeIdentity => throw null;

    static double INumberBase<double>.One => throw null;

    static double INumberBase<double>.Zero => throw null;
}
