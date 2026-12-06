using System.Numerics;

namespace System;

/// <summary>The <c>sbyte</c> integer type.</summary>
public struct SByte : IBinaryInteger<sbyte>
{
    /// <summary>The smallest value of <c>sbyte</c>.</summary>
    public const sbyte MinValue = -128;
    /// <summary>The largest value of <c>sbyte</c>.</summary>
    public const sbyte MaxValue = 127;

    static sbyte IAdditionOperators<sbyte,sbyte,sbyte>.operator +(sbyte left, sbyte right) => throw null;

    static sbyte ISubtractionOperators<sbyte,sbyte,sbyte>.operator -(sbyte left, sbyte right) => throw null;

    static sbyte IMultiplyOperators<sbyte,sbyte,sbyte>.operator *(sbyte left, sbyte right) => throw null;

    static sbyte IDivisionOperators<sbyte,sbyte,sbyte>.operator /(sbyte left, sbyte right) => throw null;

    static bool IEqualityOperators<sbyte, sbyte, bool>.operator ==(sbyte left, sbyte right) => throw null;

    static bool IEqualityOperators<sbyte, sbyte, bool>.operator !=(sbyte left, sbyte right) => throw null;

    static bool IComparisonOperators<sbyte, sbyte, bool>.operator <(sbyte left, sbyte right) => throw null;

    static bool IComparisonOperators<sbyte, sbyte, bool>.operator >(sbyte left, sbyte right) => throw null;

    static bool IComparisonOperators<sbyte, sbyte, bool>.operator <=(sbyte left, sbyte right) => throw null;

    static bool IComparisonOperators<sbyte, sbyte, bool>.operator >=(sbyte left, sbyte right) => throw null;

    static sbyte IAdditiveIdentity<sbyte, sbyte>.AdditiveIdentity => throw null;

    static sbyte IMultiplicativeIdentity<sbyte, sbyte>.MultiplicativeIdentity => throw null;

    static sbyte INumberBase<sbyte>.One => throw null;

    static sbyte INumberBase<sbyte>.Zero => throw null;
}
