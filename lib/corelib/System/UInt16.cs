using System.Numerics;

namespace System;

/// <summary>The <c>ushort</c> integer type.</summary>
public struct UInt16 : IBinaryInteger<ushort>
{
    /// <summary>The smallest value of <c>ushort</c>.</summary>
    public const ushort MinValue = 0;
    /// <summary>The largest value of <c>ushort</c>.</summary>
    public const ushort MaxValue = 65535;

    static ushort IAdditionOperators<ushort,ushort,ushort>.operator +(ushort left, ushort right) => throw null;

    static ushort ISubtractionOperators<ushort,ushort,ushort>.operator -(ushort left, ushort right) => throw null;

    static ushort IMultiplyOperators<ushort,ushort,ushort>.operator *(ushort left, ushort right) => throw null;

    static ushort IDivisionOperators<ushort,ushort,ushort>.operator /(ushort left, ushort right) => throw null;

    static bool IEqualityOperators<ushort, ushort, bool>.operator ==(ushort left, ushort right) => throw null;

    static bool IEqualityOperators<ushort, ushort, bool>.operator !=(ushort left, ushort right) => throw null;

    static bool IComparisonOperators<ushort, ushort, bool>.operator <(ushort left, ushort right) => throw null;

    static bool IComparisonOperators<ushort, ushort, bool>.operator >(ushort left, ushort right) => throw null;

    static bool IComparisonOperators<ushort, ushort, bool>.operator <=(ushort left, ushort right) => throw null;

    static bool IComparisonOperators<ushort, ushort, bool>.operator >=(ushort left, ushort right) => throw null;

    static ushort IAdditiveIdentity<ushort, ushort>.AdditiveIdentity => throw null;

    static ushort IMultiplicativeIdentity<ushort, ushort>.MultiplicativeIdentity => throw null;

    static ushort INumberBase<ushort>.One => throw null;

    static ushort INumberBase<ushort>.Zero => throw null;
}
