using System.Numerics;

namespace System;

/// <summary>The <c>nint</c> integer type.</summary>
public struct IntPtr : IBinaryInteger<nint>
{
    static nint IAdditionOperators<nint,nint,nint>.operator +(nint left, nint right) => throw null;

    static nint ISubtractionOperators<nint,nint,nint>.operator -(nint left, nint right) => throw null;

    static nint IMultiplyOperators<nint,nint,nint>.operator *(nint left, nint right) => throw null;

    static nint IDivisionOperators<nint,nint,nint>.operator /(nint left, nint right) => throw null;

    static bool IEqualityOperators<nint, nint, bool>.operator ==(nint left, nint right) => throw null;

    static bool IEqualityOperators<nint, nint, bool>.operator !=(nint left, nint right) => throw null;

    static bool IComparisonOperators<nint, nint, bool>.operator <(nint left, nint right) => throw null;

    static bool IComparisonOperators<nint, nint, bool>.operator >(nint left, nint right) => throw null;

    static bool IComparisonOperators<nint, nint, bool>.operator <=(nint left, nint right) => throw null;

    static bool IComparisonOperators<nint, nint, bool>.operator >=(nint left, nint right) => throw null;

    static nint IAdditiveIdentity<nint, nint>.AdditiveIdentity => throw null;

    static nint IMultiplicativeIdentity<nint, nint>.MultiplicativeIdentity => throw null;

    static nint INumberBase<nint>.One => throw null;

    static nint INumberBase<nint>.Zero => throw null;
}
